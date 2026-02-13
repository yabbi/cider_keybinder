using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using CiderKeybinder.Models;
using KeyBinding = CiderKeybinder.Models.KeyBinding;

namespace CiderKeybinder.ViewModels;

public class KeyCaptureViewModel : INotifyPropertyChanged
{
    public ObservableCollection<KeyChord> Chords { get; } = [];

    public Array CommandValues => Enum.GetValues(typeof(CiderCommand));

    private CiderCommand _selectedCommand;
    public CiderCommand SelectedCommand
    {
        get => _selectedCommand;
        set => SetField(ref _selectedCommand, value);
    }

    private bool _isCapturing;
    public bool IsCapturing
    {
        get => _isCapturing;
        set
        {
            if (SetField(ref _isCapturing, value))
                OnPropertyChanged(nameof(CaptureStatusText));
        }
    }

    public string CaptureStatusText => IsCapturing ? "Press keys now..." : "Click 'Capture' to start";

    public string CapturedDisplay => Chords.Count == 0
        ? "No keys captured"
        : string.Join("  ,  ", Chords.Select(c => c.ToString()));

    public ICommand StartCaptureCommand { get; }
    public ICommand ClearCommand { get; }
    public ICommand OkCommand { get; }
    public ICommand CancelCommand { get; }

    public KeyCaptureViewModel()
    {
        StartCaptureCommand = new RelayCommand(_ => StartCapture());
        ClearCommand = new RelayCommand(_ => Clear());
        OkCommand = new RelayCommand(_ => { });
        CancelCommand = new RelayCommand(_ => { });
    }

    public KeyCaptureViewModel(KeyBinding existing) : this()
    {
        SelectedCommand = existing.Command;
        foreach (var chord in existing.Chords)
            Chords.Add(chord);
        OnPropertyChanged(nameof(CapturedDisplay));
    }

    private void StartCapture()
    {
        IsCapturing = true;
    }

    public void HandleKeyDown(Key key, ModifierKeys modifiers)
    {
        if (!IsCapturing) return;

        // Ignore modifier-only keys
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin or Key.System)
            return;

        var chord = new KeyChord(key, modifiers);
        Chords.Add(chord);
        IsCapturing = false;
        OnPropertyChanged(nameof(CapturedDisplay));
    }

    private void Clear()
    {
        Chords.Clear();
        IsCapturing = false;
        OnPropertyChanged(nameof(CapturedDisplay));
    }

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
