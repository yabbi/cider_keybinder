using System.IO;
using System.Text.Json;
using CiderKeybinder.Models;
using Serilog;
using KeyBinding = CiderKeybinder.Models.KeyBinding;

namespace CiderKeybinder.Services;

public interface IBindingStore
{
    List<KeyBinding> Load();
    void Save(List<KeyBinding> bindings);
    string FilePath { get; }
}

public class BindingStore : IBindingStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public string FilePath { get; }

    public BindingStore()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var dir = Path.Combine(appData, "CiderKeybinder");
        Directory.CreateDirectory(dir);
        FilePath = Path.Combine(dir, "keybindings.json");
    }

    public List<KeyBinding> Load()
    {
        if (!File.Exists(FilePath))
        {
            Log.Information("Bindings file not found at {Path}, returning defaults", FilePath);
            return [];
        }

        try
        {
            var json = File.ReadAllText(FilePath);
            var bindings = JsonSerializer.Deserialize<List<KeyBinding>>(json, JsonOptions) ?? [];
            Log.Information("Loaded {Count} binding(s) from {Path}", bindings.Count, FilePath);
            return bindings;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to load bindings from {Path}, returning defaults", FilePath);
            return [];
        }
    }

    public void Save(List<KeyBinding> bindings)
    {
        var json = JsonSerializer.Serialize(bindings, JsonOptions);
        File.WriteAllText(FilePath, json);
        Log.Information("Saved {Count} binding(s) to {Path}", bindings.Count, FilePath);
    }
}

public interface ISettingsStore
{
    AppSettings Load();
    void Save(AppSettings settings);
}

public class SettingsStore : ISettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _filePath;

    public SettingsStore()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var dir = Path.Combine(appData, "CiderKeybinder");
        Directory.CreateDirectory(dir);
        _filePath = Path.Combine(dir, "settings.json");
    }

    public AppSettings Load()
    {
        if (!File.Exists(_filePath))
        {
            Log.Information("Settings file not found at {Path}, returning defaults", _filePath);
            return new AppSettings();
        }

        try
        {
            var json = File.ReadAllText(_filePath);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
            Log.Information("Loaded settings from {Path}", _filePath);
            return settings;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to load settings from {Path}, returning defaults", _filePath);
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        var json = JsonSerializer.Serialize(settings, JsonOptions);
        File.WriteAllText(_filePath, json);
        Log.Information("Saved settings to {Path}", _filePath);
    }
}
