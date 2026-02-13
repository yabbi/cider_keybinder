using System.Windows.Input;
using System.Windows.Threading;
using CiderKeybinder.Models;
using Serilog;
using KeyBinding = CiderKeybinder.Models.KeyBinding;

namespace CiderKeybinder.Services;

public interface IChordEngine
{
    void SetBindings(IReadOnlyList<KeyBinding> bindings);
    event Action<CiderCommand>? CommandTriggered;
}

public class ChordEngine : IChordEngine
{
    private IReadOnlyList<KeyBinding> _bindings = [];
    private List<KeyBinding> _pending = [];
    private DispatcherTimer? _timer;
    private bool _waitingForNext;

    public event Action<CiderCommand>? CommandTriggered;

    public ChordEngine(IGlobalKeyboardHook hook)
    {
        hook.KeyEvent += OnKeyEvent;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _timer.Tick += (_, _) =>
        {
            Log.Debug("Chord timed out, resetting state");
            ResetState();
        };
    }

    public void SetBindings(IReadOnlyList<KeyBinding> bindings)
    {
        _bindings = bindings;
        ResetState();
        Log.Information("Chord engine loaded {Count} binding(s)", bindings.Count);
    }

    private void OnKeyEvent(Key key, ModifierKeys modifiers, bool isKeyDown)
    {
        if (!isKeyDown) return;

        if (_waitingForNext)
        {
            HandleSecondChord(key, modifiers);
        }
        else
        {
            HandleFirstChord(key, modifiers);
        }
    }

    private void HandleFirstChord(Key key, ModifierKeys modifiers)
    {
        var singleMatch = new List<KeyBinding>();
        var multiMatch = new List<KeyBinding>();

        foreach (var binding in _bindings)
        {
            if (binding.Chords.Count == 0) continue;
            if (!binding.Chords[0].Matches(key, modifiers)) continue;

            if (binding.Chords.Count == 1)
                singleMatch.Add(binding);
            else
                multiMatch.Add(binding);
        }

        if (multiMatch.Count > 0)
        {
            _pending = multiMatch;
            _waitingForNext = true;
            _timer!.Start();
            Log.Debug("Chord started, waiting for second key ({CandidateCount} candidate(s))", multiMatch.Count);
            return;
        }

        if (singleMatch.Count > 0)
        {
            Log.Information("Single-chord match, triggering {Command}", singleMatch[0].Command);
            CommandTriggered?.Invoke(singleMatch[0].Command);
        }
    }

    private void HandleSecondChord(Key key, ModifierKeys modifiers)
    {
        foreach (var binding in _pending)
        {
            if (binding.Chords.Count >= 2 && binding.Chords[1].Matches(key, modifiers))
            {
                Log.Debug("Chord completed, triggering {Command}", binding.Command);
                ResetState();
                CommandTriggered?.Invoke(binding.Command);
                return;
            }
        }

        Log.Debug("Second chord {Key}+{Modifiers} did not match any pending binding", key, modifiers);
        ResetState();
    }

    private void ResetState()
    {
        _waitingForNext = false;
        _pending.Clear();
        _timer?.Stop();
    }
}
