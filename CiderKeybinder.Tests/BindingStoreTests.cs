using System.IO;
using System.Text.Json;
using System.Windows.Input;
using CiderKeybinder.Models;
using CiderKeybinder.Services;
using KeyBinding = CiderKeybinder.Models.KeyBinding;

namespace CiderKeybinder.Tests;

/// <summary>
/// Tests for BindingStore. Uses the real BindingStore against its AppData path.
/// Each test saves/restores the file to avoid polluting state.
/// </summary>
public class BindingStoreTests : IDisposable
{
    private readonly BindingStore _store;
    private readonly string? _backupContent;

    public BindingStoreTests()
    {
        _store = new BindingStore();

        // Backup existing file if present
        if (File.Exists(_store.FilePath))
            _backupContent = File.ReadAllText(_store.FilePath);
        else
            _backupContent = null;

        // Start clean
        if (File.Exists(_store.FilePath))
            File.Delete(_store.FilePath);
    }

    public void Dispose()
    {
        // Restore original file
        if (_backupContent is not null)
            File.WriteAllText(_store.FilePath, _backupContent);
        else if (File.Exists(_store.FilePath))
            File.Delete(_store.FilePath);
    }

    [Fact]
    public void Load_ReturnsEmptyList_WhenFileDoesNotExist()
    {
        // File was deleted in constructor
        var bindings = _store.Load();

        Assert.NotNull(bindings);
        Assert.Empty(bindings);
    }

    [Fact]
    public void SaveAndLoad_RoundTrips_SingleBinding()
    {
        var bindings = new List<KeyBinding>
        {
            new(CiderCommand.PlayPause, new KeyChord(Key.Space, ModifierKeys.Control))
        };

        _store.Save(bindings);
        var loaded = _store.Load();

        Assert.Single(loaded);
        Assert.Equal(CiderCommand.PlayPause, loaded[0].Command);
        Assert.Single(loaded[0].Chords);
        Assert.Equal(Key.Space, loaded[0].Chords[0].Key);
        Assert.Equal(ModifierKeys.Control, loaded[0].Chords[0].Modifiers);
    }

    [Fact]
    public void SaveAndLoad_RoundTrips_MultipleBindings()
    {
        var bindings = new List<KeyBinding>
        {
            new(CiderCommand.PlayPause, new KeyChord(Key.Space, ModifierKeys.Control)),
            new(CiderCommand.Next, new KeyChord(Key.Right, ModifierKeys.Control | ModifierKeys.Alt)),
            new(CiderCommand.VolumeUp, new KeyChord(Key.Up, ModifierKeys.Control)),
        };

        _store.Save(bindings);
        var loaded = _store.Load();

        Assert.Equal(3, loaded.Count);
        Assert.Equal(CiderCommand.Next, loaded[1].Command);
        Assert.Equal(ModifierKeys.Control | ModifierKeys.Alt, loaded[1].Chords[0].Modifiers);
    }

    [Fact]
    public void SaveAndLoad_RoundTrips_TwoChordBinding()
    {
        var bindings = new List<KeyBinding>
        {
            new(CiderCommand.ToggleFavorite,
                new KeyChord(Key.K, ModifierKeys.Control),
                new KeyChord(Key.F, ModifierKeys.None))
        };

        _store.Save(bindings);
        var loaded = _store.Load();

        Assert.Single(loaded);
        Assert.Equal(2, loaded[0].Chords.Count);
        Assert.Equal(Key.K, loaded[0].Chords[0].Key);
        Assert.Equal(Key.F, loaded[0].Chords[1].Key);
    }

    [Fact]
    public void Load_ReturnsEmptyList_OnCorruptJson()
    {
        var dir = Path.GetDirectoryName(_store.FilePath)!;
        Directory.CreateDirectory(dir);
        File.WriteAllText(_store.FilePath, "{{{{not valid json at all!!");

        var loaded = _store.Load();

        Assert.NotNull(loaded);
        Assert.Empty(loaded);
    }

    [Fact]
    public void Load_ReturnsEmptyList_OnEmptyFile()
    {
        var dir = Path.GetDirectoryName(_store.FilePath)!;
        Directory.CreateDirectory(dir);
        File.WriteAllText(_store.FilePath, "");

        var loaded = _store.Load();

        Assert.NotNull(loaded);
        Assert.Empty(loaded);
    }

    [Fact]
    public void FilePath_ContainsExpectedFilename()
    {
        Assert.EndsWith("keybindings.json", _store.FilePath);
        Assert.Contains("CiderKeybinder", _store.FilePath);
    }

    [Fact]
    public void Save_OverwritesPreviousFile()
    {
        var first = new List<KeyBinding>
        {
            new(CiderCommand.PlayPause, new KeyChord(Key.Space, ModifierKeys.Control))
        };
        _store.Save(first);

        var second = new List<KeyBinding>
        {
            new(CiderCommand.Next, new KeyChord(Key.N, ModifierKeys.Control))
        };
        _store.Save(second);

        var loaded = _store.Load();
        Assert.Single(loaded);
        Assert.Equal(CiderCommand.Next, loaded[0].Command);
    }

    [Fact]
    public void SaveAndLoad_RoundTrips_AllCommandTypes()
    {
        var bindings = Enum.GetValues<CiderCommand>()
            .Select((cmd, i) => new KeyBinding(cmd, new KeyChord(Key.A + i, ModifierKeys.Control)))
            .ToList();

        _store.Save(bindings);
        var loaded = _store.Load();

        Assert.Equal(bindings.Count, loaded.Count);
        for (int i = 0; i < bindings.Count; i++)
        {
            Assert.Equal(bindings[i].Command, loaded[i].Command);
        }
    }
}
