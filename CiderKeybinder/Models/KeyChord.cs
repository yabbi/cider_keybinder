using System.Text.Json.Serialization;
using System.Windows.Input;

namespace CiderKeybinder.Models;

public class KeyChord : IEquatable<KeyChord>
{
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public Key Key { get; set; }

    public ModifierKeys Modifiers { get; set; }

    public KeyChord() { }

    public KeyChord(Key key, ModifierKeys modifiers = ModifierKeys.None)
    {
        Key = key;
        Modifiers = modifiers;
    }

    public bool Matches(Key key, ModifierKeys modifiers)
    {
        return Key == key && Modifiers == modifiers;
    }

    public bool Equals(KeyChord? other)
    {
        if (other is null) return false;
        return Key == other.Key && Modifiers == other.Modifiers;
    }

    public override bool Equals(object? obj) => Equals(obj as KeyChord);
    public override int GetHashCode() => HashCode.Combine(Key, Modifiers);

    public override string ToString()
    {
        var parts = new List<string>();
        if (Modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        if (Modifiers.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
        parts.Add(Key.ToString());
        return string.Join(" + ", parts);
    }
}
