using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using CiderKeybinder.Models;
using CiderKeybinder.Services;
using Serilog.Events;
using KeyBinding = CiderKeybinder.Models.KeyBinding;

namespace CiderKeybinder.ViewModels;

public class MainViewModel : INotifyPropertyChanged
{
    private readonly ObservableSink _logSink;

    public ObservableCollection<KeyBinding> Bindings { get; } = [];
    public ObservableSink LogSink => _logSink;

    public ICommand AddBindingCommand { get; }
    public ICommand EditBindingCommand { get; }
    public ICommand DeleteBindingCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand ExportCommand { get; }
    public ICommand ImportCommand { get; }
    public ICommand ClearLogCommand { get; }
    public ICommand CopyLogCommand { get; }

    private bool _isConnected;
    public bool IsConnected
    {
        get => _isConnected;
        set => SetField(ref _isConnected, value);
    }

    private string _currentSong = "Not playing";
    public string CurrentSong
    {
        get => _currentSong;
        set
        {
            if (SetField(ref _currentSong, value))
                OnPropertyChanged(nameof(HasTrackInfo));
        }
    }

    /// <summary>True when we have actual song data (not just the default placeholder).</summary>
    public bool HasTrackInfo => _currentSong != "Not playing";

    private string _connectionStatus = "Disconnected";
    public string ConnectionStatus
    {
        get => _connectionStatus;
        set => SetField(ref _connectionStatus, value);
    }

    private bool _isPlaying;
    public bool IsPlaying
    {
        get => _isPlaying;
        set
        {
            if (SetField(ref _isPlaying, value))
                OnPropertyChanged(nameof(PlaybackStatus));
        }
    }

    public string PlaybackStatus => _isPlaying ? "\u25B6" : "\u23F8"; // ▶ or ⏸

    private double _currentVolume;
    public double CurrentVolume
    {
        get => _currentVolume;
        set
        {
            if (SetField(ref _currentVolume, value))
                OnPropertyChanged(nameof(VolumeDisplay));
        }
    }

    public string VolumeDisplay => $"{_currentVolume * 100:0}%";

    private double _currentPlaybackTime;
    public double CurrentPlaybackTime
    {
        get => _currentPlaybackTime;
        set
        {
            if (SetField(ref _currentPlaybackTime, value))
                OnPropertyChanged(nameof(TrackTimeDisplay));
        }
    }

    private double _durationInMillis;
    public double DurationInMillis
    {
        get => _durationInMillis;
        set
        {
            if (SetField(ref _durationInMillis, value))
                OnPropertyChanged(nameof(TrackTimeDisplay));
        }
    }

    public string TrackTimeDisplay
    {
        get
        {
            if (_durationInMillis <= 0) return string.Empty;
            var current = TimeSpan.FromSeconds(_currentPlaybackTime);
            var total = TimeSpan.FromMilliseconds(_durationInMillis);
            return $"{current:m\\:ss} / {total:m\\:ss}";
        }
    }

    private string _ciderBaseUrl = "http://localhost:10767/api/v1";
    public string CiderBaseUrl
    {
        get => _ciderBaseUrl;
        set => SetField(ref _ciderBaseUrl, value);
    }

    private string _appToken = string.Empty;
    public string AppToken
    {
        get => _appToken;
        set => SetField(ref _appToken, value);
    }

    private double _volumeStep = 5;
    public double VolumeStep
    {
        get => _volumeStep;
        set => SetField(ref _volumeStep, value);
    }

    private double _seekStep = 10;
    public double SeekStep
    {
        get => _seekStep;
        set => SetField(ref _seekStep, value);
    }

    private bool _runOnStartup;
    public bool RunOnStartup
    {
        get => _runOnStartup;
        set => SetField(ref _runOnStartup, value);
    }

    private bool _minimizeToTray = true;
    public bool MinimizeToTray
    {
        get => _minimizeToTray;
        set => SetField(ref _minimizeToTray, value);
    }

    private bool _isSettingsExpanded;
    public bool IsSettingsExpanded
    {
        get => _isSettingsExpanded;
        set => SetField(ref _isSettingsExpanded, value);
    }

    private bool _isLogExpanded;
    public bool IsLogExpanded
    {
        get => _isLogExpanded;
        set => SetField(ref _isLogExpanded, value);
    }

    public LogEventLevel[] LogLevels { get; } =
    [
        LogEventLevel.Verbose,
        LogEventLevel.Debug,
        LogEventLevel.Information,
        LogEventLevel.Warning,
        LogEventLevel.Error
    ];

    private LogEventLevel _selectedLogLevel = LogEventLevel.Information;
    public LogEventLevel SelectedLogLevel
    {
        get => _selectedLogLevel;
        set
        {
            if (SetField(ref _selectedLogLevel, value))
                _logSink.MinimumLevel = value;
        }
    }

    public MainViewModel(ObservableSink logSink)
    {
        _logSink = logSink;
        AddBindingCommand = new RelayCommand(_ => AddBinding());
        EditBindingCommand = new RelayCommand(param => EditBinding(param as KeyBinding));
        DeleteBindingCommand = new RelayCommand(param => DeleteBinding(param as KeyBinding));
        SaveCommand = new RelayCommand(_ => Save());
        ExportCommand = new RelayCommand(_ => ExportRequested?.Invoke(this, EventArgs.Empty));
        ImportCommand = new RelayCommand(_ => ImportRequested?.Invoke(this, EventArgs.Empty));
        ClearLogCommand = new RelayCommand(_ => _logSink.Clear());
        CopyLogCommand = new RelayCommand(_ =>
        {
            if (!string.IsNullOrEmpty(_logSink.LogText))
                System.Windows.Clipboard.SetText(_logSink.LogText);
        });
    }

    private void AddBinding()
    {
        var dialog = new Views.KeyCaptureDialog();
        dialog.Owner = System.Windows.Application.Current.MainWindow;
        if (dialog.ShowDialog() == true)
        {
            var vm = (KeyCaptureViewModel)dialog.DataContext;
            var binding = new KeyBinding(vm.SelectedCommand, [.. vm.Chords]);
            Bindings.Add(binding);
        }
    }

    private void EditBinding(KeyBinding? binding)
    {
        if (binding is null) return;
        var index = Bindings.IndexOf(binding);
        if (index < 0) return;

        var dialog = new Views.KeyCaptureDialog(binding);
        dialog.Owner = System.Windows.Application.Current.MainWindow;
        if (dialog.ShowDialog() == true)
        {
            var vm = (KeyCaptureViewModel)dialog.DataContext;
            Bindings[index] = new KeyBinding(vm.SelectedCommand, [.. vm.Chords]);
        }
    }

    private void DeleteBinding(KeyBinding? binding)
    {
        if (binding is not null)
            Bindings.Remove(binding);
    }

    private void Save()
    {
        // Will be wired to IBindingStore by App.xaml.cs
        SaveRequested?.Invoke(this, EventArgs.Empty);
    }

    public void FlashCommand(CiderCommand command)
    {
        foreach (var binding in Bindings)
        {
            if (binding.Command == command)
            {
                binding.IsFlashing = true;
                var timer = new System.Windows.Threading.DispatcherTimer
                {
                    Interval = TimeSpan.FromMilliseconds(400)
                };
                timer.Tick += (_, _) =>
                {
                    binding.IsFlashing = false;
                    timer.Stop();
                };
                timer.Start();
            }
        }
    }

    public event EventHandler? SaveRequested;
    public event EventHandler? ExportRequested;
    public event EventHandler? ImportRequested;

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    protected bool SetField<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }
}

public class RelayCommand : ICommand
{
    private readonly Action<object?> _execute;
    private readonly Func<object?, bool>? _canExecute;

    public RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => _canExecute?.Invoke(parameter) ?? true;
    public void Execute(object? parameter) => _execute(parameter);
}
