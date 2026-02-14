using System.IO;
using System.Text.Json;
using System.Threading;
using System.Windows;
using CiderKeybinder.Models;
using CiderKeybinder.Services;
using CiderKeybinder.ViewModels;
using CiderKeybinder.Views;
using Hardcodet.Wpf.TaskbarNotification;
using Microsoft.Win32;
using Serilog;
using Serilog.Events;
using KeyBinding = CiderKeybinder.Models.KeyBinding;

namespace CiderKeybinder;

public partial class App : Application
{
    private Mutex? _mutex;
    private TaskbarIcon? _trayIcon;
    private MainWindow? _mainWindow;
    private MainViewModel? _viewModel;

    private AppSettings _settings = new();
    private ISettingsStore? _settingsStore;
    private IBindingStore? _bindingStore;
    private ICiderApiClient? _apiClient;
    private CiderSocketClient? _socketClient;
    private GlobalKeyboardHook? _keyboardHook;
    private IChordEngine? _chordEngine;
    private ICommandDispatcher? _dispatcher;

    private ObservableSink? _observableSink;
    private CancellationTokenSource? _retryCts;

    protected override async void OnStartup(StartupEventArgs e)
    {
        // Single instance enforcement
        _mutex = new Mutex(true, "CiderKeybinder_SingleInstance", out bool createdNew);
        if (!createdNew)
        {
            MessageBox.Show("Cider Keybinder is already running.", "Cider Keybinder",
                MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        base.OnStartup(e);

        // Configure logging
        var logDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "CiderKeybinder", "logs");
        _observableSink = new ObservableSink();
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.File(
                Path.Combine(logDir, "ciderkeybinder-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 7,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {Message:lj}{NewLine}{Exception}")
            .WriteTo.Sink(_observableSink, restrictedToMinimumLevel: LogEventLevel.Debug)
            .CreateLogger();

        Log.Information("Cider Keybinder starting up");

        // Load settings and bindings
        _settingsStore = new SettingsStore();
        _bindingStore = new BindingStore();
        _settings = _settingsStore.Load();
        var bindings = _bindingStore.Load();

        // Initialize services
        var apiBaseUrl = _settings.CiderBaseUrl.TrimEnd('/') + "/api/v1/";
        _apiClient = new CiderApiClient(apiBaseUrl, _settings.AppToken);
        _socketClient = new CiderSocketClient();
        _keyboardHook = new GlobalKeyboardHook();
        _chordEngine = new ChordEngine(_keyboardHook);
        _dispatcher = new CommandDispatcher(_apiClient, _socketClient, _settings);

        // Load bindings into engine
        _chordEngine.SetBindings(bindings);

        // Create ViewModel and bind to services
        _viewModel = new MainViewModel(_observableSink)
        {
            CiderBaseUrl = _settings.CiderBaseUrl,
            AppToken = _settings.AppToken,
            VolumeStep = _settings.VolumeStep,
            SeekStep = _settings.SeekStep,
            RunOnStartup = _settings.RunOnStartup,
            MinimizeToTray = _settings.MinimizeToTray
        };
        foreach (var b in bindings)
            _viewModel.Bindings.Add(b);

        _viewModel.SaveRequested += OnSaveRequested;
        _viewModel.ExportRequested += OnExportRequested;
        _viewModel.ImportRequested += OnImportRequested;

        // Update engine when bindings change
        _viewModel.Bindings.CollectionChanged += (_, _) =>
            _chordEngine.SetBindings([.. _viewModel.Bindings]);

        // Socket state -> ViewModel
        _socketClient.OnStateChanged += () =>
        {
            // Connection recovered — cancel any pending retries
            _retryCts?.Cancel();

            Dispatcher.Invoke(() =>
            {
                _viewModel.IsConnected = true;
                var song = _socketClient.SongName;
                var artist = _socketClient.ArtistName;
                _viewModel.CurrentSong = string.IsNullOrEmpty(song) ? "Not playing" : $"{song} - {artist}";
                _viewModel.ConnectionStatus = "Connected";
                _viewModel.IsPlaying = _socketClient.IsPlaying;
                _viewModel.CurrentPlaybackTime = _socketClient.CurrentPlaybackTime;
                _viewModel.DurationInMillis = _socketClient.DurationInMillis;
                _viewModel.CurrentVolume = _socketClient.Volume;
                UpdateTrayTooltip();
            });
        };

        // Create and show main window
        _mainWindow = new MainWindow { DataContext = _viewModel };
        _mainWindow.Show();

        // Set up system tray
        SetupTrayIcon();

        // Flash binding rows when commands trigger
        _chordEngine.CommandTriggered += cmd =>
            Dispatcher.Invoke(() => _viewModel.FlashCommand(cmd));

        // Start services
        _keyboardHook.Start();
        _dispatcher.Start(_chordEngine);

        // Connect to Cider (non-blocking)
        if (!await TryConnectAsync())
            StartConnectionRetryLoop();
    }

    private async Task<bool> TryConnectAsync()
    {
        Dispatcher.Invoke(() => _viewModel!.ConnectionStatus = "Connecting…");
        try
        {
            await _socketClient!.ConnectAsync(_settings.CiderBaseUrl, _settings.AppToken);

            // Seed initial state from API
            try
            {
                var vol = await _apiClient!.GetVolume();
                _socketClient.Volume = vol;
                Dispatcher.Invoke(() => _viewModel!.CurrentVolume = vol);
            }
            catch { /* Cider may not respond to volume query yet */ }

            try
            {
                var np = await _apiClient!.GetNowPlaying();
                if (np != null && np.ContainsKey("info"))
                {
                    var info = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(np["info"]!.ToJsonString());
                    _socketClient.SeedFromNowPlaying(info);
                }
            }
            catch { /* Cider may not have a track loaded yet */ }

            Dispatcher.Invoke(() =>
            {
                _viewModel!.IsConnected = true;
                _viewModel.ConnectionStatus = "Connected";
            });
            return true;
        }
        catch
        {
            Dispatcher.Invoke(() =>
            {
                _viewModel!.IsConnected = false;
                _viewModel.ConnectionStatus = "Failed to connect";
            });
            return false;
        }
    }

    private void StartConnectionRetryLoop()
    {
        _retryCts = new CancellationTokenSource();
        var token = _retryCts.Token;

        _ = Task.Run(async () =>
        {
            const int retrySeconds = 15;
            while (!token.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(retrySeconds), token);
                Log.Debug("Retrying Cider connection…");

                if (await TryConnectAsync())
                {
                    Log.Information("Cider connection recovered via retry");
                    return;
                }
            }
        }, token);
    }

    private void SetupTrayIcon()
    {
        _trayIcon = new TaskbarIcon
        {
            IconSource = new System.Windows.Media.Imaging.BitmapImage(
                new Uri("pack://application:,,,/Resources/app.ico")),
            ToolTipText = "Cider Keybinder",
        };

        var contextMenu = new System.Windows.Controls.ContextMenu();

        var openItem = new System.Windows.Controls.MenuItem { Header = "Open Settings" };
        openItem.Click += (_, _) => ShowMainWindow();
        contextMenu.Items.Add(openItem);

        contextMenu.Items.Add(new System.Windows.Controls.Separator());

        var exitItem = new System.Windows.Controls.MenuItem { Header = "Exit" };
        exitItem.Click += (_, _) => ExitApplication();
        contextMenu.Items.Add(exitItem);

        _trayIcon.ContextMenu = contextMenu;
        _trayIcon.TrayMouseDoubleClick += (_, _) => ShowMainWindow();
    }

    private void UpdateTrayTooltip()
    {
        if (_trayIcon is null || _viewModel is null) return;
        var status = _viewModel.IsConnected ? "Connected" : "Disconnected";
        var song = _viewModel.CurrentSong;
        var tooltip = $"Cider Keybinder - {status}\n{song}";
        // TaskbarIcon tooltip has 127 char limit
        _trayIcon.ToolTipText = tooltip.Length > 127 ? tooltip[..127] : tooltip;
    }

    private void ShowMainWindow()
    {
        if (_mainWindow is null) return;
        _mainWindow.Show();
        _mainWindow.WindowState = WindowState.Normal;
        _mainWindow.Activate();
    }

    private void OnSaveRequested(object? sender, EventArgs e)
    {
        if (_viewModel is null || _bindingStore is null || _settingsStore is null) return;

        // Save bindings
        _bindingStore.Save([.. _viewModel.Bindings]);

        // Save settings
        _settings.CiderBaseUrl = _viewModel.CiderBaseUrl;
        _settings.AppToken = _viewModel.AppToken;
        _settings.VolumeStep = _viewModel.VolumeStep;
        _settings.SeekStep = _viewModel.SeekStep;
        _settings.RunOnStartup = _viewModel.RunOnStartup;
        _settings.MinimizeToTray = _viewModel.MinimizeToTray;
        StartupManager.SetEnabled(_viewModel.RunOnStartup);
        _settingsStore.Save(_settings);
    }

    private void OnExportRequested(object? sender, EventArgs e)
    {
        if (_viewModel is null) return;

        // Save current state first so export reflects latest changes
        OnSaveRequested(null, EventArgs.Empty);

        var dialog = new SaveFileDialog
        {
            Title = "Export Settings",
            Filter = "JSON files (*.json)|*.json",
            FileName = "CiderKeybinder-export.json",
            DefaultExt = ".json"
        };

        if (dialog.ShowDialog(_mainWindow) != true) return;

        try
        {
            var export = new ExportData
            {
                Settings = _settings,
                Keybindings = [.. _viewModel.Bindings]
            };

            var json = JsonSerializer.Serialize(export, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(dialog.FileName, json);
            Log.Information("Exported settings to {Path}", dialog.FileName);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to export settings");
            MessageBox.Show($"Export failed: {ex.Message}", "Export Error",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OnImportRequested(object? sender, EventArgs e)
    {
        if (_viewModel is null || _bindingStore is null || _settingsStore is null) return;

        var dialog = new OpenFileDialog
        {
            Title = "Import Settings",
            Filter = "JSON files (*.json)|*.json",
            DefaultExt = ".json"
        };

        if (dialog.ShowDialog(_mainWindow) != true) return;

        try
        {
            var json = File.ReadAllText(dialog.FileName);
            var import = JsonSerializer.Deserialize<ExportData>(json);
            if (import is null)
            {
                MessageBox.Show("Invalid export file.", "Import Error",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // Apply settings
            if (import.Settings is not null)
            {
                _settings = import.Settings;
                _settingsStore.Save(_settings);
                _viewModel.CiderBaseUrl = _settings.CiderBaseUrl;
                _viewModel.AppToken = _settings.AppToken;
                _viewModel.VolumeStep = _settings.VolumeStep;
                _viewModel.SeekStep = _settings.SeekStep;
                _viewModel.RunOnStartup = _settings.RunOnStartup;
                _viewModel.MinimizeToTray = _settings.MinimizeToTray;
                StartupManager.SetEnabled(_settings.RunOnStartup);
            }

            // Apply keybindings
            if (import.Keybindings is not null)
            {
                _viewModel.Bindings.Clear();
                foreach (var b in import.Keybindings)
                    _viewModel.Bindings.Add(b);
                _bindingStore.Save(import.Keybindings);
            }

            Log.Information("Imported settings from {Path}", dialog.FileName);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to import settings from {Path}", dialog.FileName);
            MessageBox.Show($"Import failed: {ex.Message}", "Import Error",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void ExitApplication()
    {
        Log.Information("Cider Keybinder shutting down");

        // Graceful shutdown
        _retryCts?.Cancel();
        _retryCts?.Dispose();
        _dispatcher?.Stop();
        _keyboardHook?.Stop();
        _keyboardHook?.Dispose();

        if (_socketClient is not null)
        {
            try { await _socketClient.DisconnectAsync(); } catch { }
            _socketClient.Dispose();
        }

        // Save on exit
        OnSaveRequested(null, EventArgs.Empty);

        _trayIcon?.Dispose();
        _mutex?.ReleaseMutex();
        _mutex?.Dispose();

        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _trayIcon?.Dispose();
        _keyboardHook?.Dispose();
        _socketClient?.Dispose();
        _mutex?.Dispose();
        Log.CloseAndFlush();
        base.OnExit(e);
    }
}
