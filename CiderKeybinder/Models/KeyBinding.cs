using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace CiderKeybinder.Models;

public class KeyBinding : INotifyPropertyChanged
{
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public CiderCommand Command { get; set; }

    public List<KeyChord> Chords { get; set; } = [];

    private bool _isFlashing;

    [JsonIgnore]
    public bool IsFlashing
    {
        get => _isFlashing;
        set
        {
            if (_isFlashing == value) return;
            _isFlashing = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsFlashing)));
        }
    }

    public KeyBinding() { }

    public KeyBinding(CiderCommand command, params KeyChord[] chords)
    {
        Command = command;
        Chords = [.. chords];
    }

    public string DisplayString => string.Join(", ", Chords.Select(c => c.ToString()));

    public event PropertyChangedEventHandler? PropertyChanged;
}
