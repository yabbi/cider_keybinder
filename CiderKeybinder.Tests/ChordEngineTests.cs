using System.Windows.Input;
using System.Windows.Threading;
using CiderKeybinder.Models;
using CiderKeybinder.Services;
using Moq;
using KeyBinding = CiderKeybinder.Models.KeyBinding;

namespace CiderKeybinder.Tests;

public class ChordEngineTests
{
    private readonly Mock<IGlobalKeyboardHook> _hookMock;
    private Action<Key, ModifierKeys, bool>? _keyEventHandler;

    public ChordEngineTests()
    {
        _hookMock = new Mock<IGlobalKeyboardHook>();
        _hookMock.SetupAdd(h => h.KeyEvent += It.IsAny<Action<Key, ModifierKeys, bool>>())
            .Callback<Action<Key, ModifierKeys, bool>>(handler => _keyEventHandler = handler);
    }

    /// <summary>
    /// Runs the given action on an STA thread with a WPF Dispatcher, required for DispatcherTimer.
    /// </summary>
    private static void RunOnStaThread(Action action)
    {
        Exception? caught = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                caught = ex;
            }
            finally
            {
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join(TimeSpan.FromSeconds(5));
        if (caught is not null)
            throw new Exception("Test failed on STA thread", caught);
    }

    private ChordEngine CreateEngine()
    {
        return new ChordEngine(_hookMock.Object);
    }

    private void SimulateKeyDown(Key key, ModifierKeys modifiers = ModifierKeys.None)
    {
        _keyEventHandler?.Invoke(key, modifiers, true);
    }

    private void SimulateKeyUp(Key key, ModifierKeys modifiers = ModifierKeys.None)
    {
        _keyEventHandler?.Invoke(key, modifiers, false);
    }

    // ---- Single chord tests ----

    [Fact]
    public void SingleChord_FiresCommand_OnMatch()
    {
        RunOnStaThread(() =>
        {
            var engine = CreateEngine();
            engine.SetBindings([new KeyBinding(CiderCommand.PlayPause, new KeyChord(Key.Space, ModifierKeys.Control))]);

            CiderCommand? fired = null;
            engine.CommandTriggered += cmd => fired = cmd;

            SimulateKeyDown(Key.Space, ModifierKeys.Control);

            Assert.Equal(CiderCommand.PlayPause, fired);
        });
    }

    [Fact]
    public void SingleChord_DoesNotFire_OnWrongKey()
    {
        RunOnStaThread(() =>
        {
            var engine = CreateEngine();
            engine.SetBindings([new KeyBinding(CiderCommand.PlayPause, new KeyChord(Key.Space, ModifierKeys.Control))]);

            CiderCommand? fired = null;
            engine.CommandTriggered += cmd => fired = cmd;

            SimulateKeyDown(Key.A, ModifierKeys.Control);

            Assert.Null(fired);
        });
    }

    [Fact]
    public void SingleChord_DoesNotFire_OnWrongModifiers()
    {
        RunOnStaThread(() =>
        {
            var engine = CreateEngine();
            engine.SetBindings([new KeyBinding(CiderCommand.PlayPause, new KeyChord(Key.Space, ModifierKeys.Control))]);

            CiderCommand? fired = null;
            engine.CommandTriggered += cmd => fired = cmd;

            SimulateKeyDown(Key.Space, ModifierKeys.Alt);

            Assert.Null(fired);
        });
    }

    [Fact]
    public void SingleChord_DoesNotFire_OnNoModifiersWhenExpected()
    {
        RunOnStaThread(() =>
        {
            var engine = CreateEngine();
            engine.SetBindings([new KeyBinding(CiderCommand.PlayPause, new KeyChord(Key.Space, ModifierKeys.Control))]);

            CiderCommand? fired = null;
            engine.CommandTriggered += cmd => fired = cmd;

            SimulateKeyDown(Key.Space, ModifierKeys.None);

            Assert.Null(fired);
        });
    }

    // ---- Two-chord sequence tests ----

    [Fact]
    public void TwoChordBinding_FiresCommand_WhenBothChordsMatch()
    {
        RunOnStaThread(() =>
        {
            var engine = CreateEngine();
            engine.SetBindings([new KeyBinding(CiderCommand.Next,
                new KeyChord(Key.K, ModifierKeys.Control),
                new KeyChord(Key.N, ModifierKeys.None))]);

            CiderCommand? fired = null;
            engine.CommandTriggered += cmd => fired = cmd;

            SimulateKeyDown(Key.K, ModifierKeys.Control);
            Assert.Null(fired);

            SimulateKeyDown(Key.N, ModifierKeys.None);
            Assert.Equal(CiderCommand.Next, fired);
        });
    }

    [Fact]
    public void TwoChordBinding_DoesNotFire_WhenSecondChordIsWrong()
    {
        RunOnStaThread(() =>
        {
            var engine = CreateEngine();
            engine.SetBindings([new KeyBinding(CiderCommand.Next,
                new KeyChord(Key.K, ModifierKeys.Control),
                new KeyChord(Key.N, ModifierKeys.None))]);

            CiderCommand? fired = null;
            engine.CommandTriggered += cmd => fired = cmd;

            SimulateKeyDown(Key.K, ModifierKeys.Control);
            SimulateKeyDown(Key.X, ModifierKeys.None);

            Assert.Null(fired);
        });
    }

    [Fact]
    public void TwoChordBinding_DoesNotFire_WhenTimeoutExpires()
    {
        RunOnStaThread(() =>
        {
            var engine = CreateEngine();
            engine.SetBindings([new KeyBinding(CiderCommand.Next,
                new KeyChord(Key.K, ModifierKeys.Control),
                new KeyChord(Key.N, ModifierKeys.None))]);

            CiderCommand? fired = null;
            engine.CommandTriggered += cmd => fired = cmd;

            SimulateKeyDown(Key.K, ModifierKeys.Control);

            // Pump the dispatcher for 600ms to let the timer fire
            var end = DateTime.UtcNow.AddMilliseconds(600);
            while (DateTime.UtcNow < end)
            {
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Background);
                Thread.Sleep(10);
            }
            // Process any remaining timer ticks
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Background);

            SimulateKeyDown(Key.N, ModifierKeys.None);

            Assert.Null(fired);
        });
    }

    [Fact]
    public void TwoChordBinding_FirstChordAlone_DoesNotFire()
    {
        RunOnStaThread(() =>
        {
            var engine = CreateEngine();
            engine.SetBindings([new KeyBinding(CiderCommand.Next,
                new KeyChord(Key.K, ModifierKeys.Control),
                new KeyChord(Key.N, ModifierKeys.None))]);

            CiderCommand? fired = null;
            engine.CommandTriggered += cmd => fired = cmd;

            SimulateKeyDown(Key.K, ModifierKeys.Control);

            Assert.Null(fired);
        });
    }

    // ---- Key-up events ----

    [Fact]
    public void KeyUpEvents_AreIgnored()
    {
        RunOnStaThread(() =>
        {
            var engine = CreateEngine();
            engine.SetBindings([new KeyBinding(CiderCommand.PlayPause, new KeyChord(Key.Space, ModifierKeys.Control))]);

            CiderCommand? fired = null;
            engine.CommandTriggered += cmd => fired = cmd;

            SimulateKeyUp(Key.Space, ModifierKeys.Control);

            Assert.Null(fired);
        });
    }

    // ---- Multiple bindings ----

    [Fact]
    public void MultipleBindings_CorrectOneFires()
    {
        RunOnStaThread(() =>
        {
            var engine = CreateEngine();
            engine.SetBindings([
                new KeyBinding(CiderCommand.PlayPause, new KeyChord(Key.Space, ModifierKeys.Control)),
                new KeyBinding(CiderCommand.Next, new KeyChord(Key.Right, ModifierKeys.Control)),
                new KeyBinding(CiderCommand.Previous, new KeyChord(Key.Left, ModifierKeys.Control)),
            ]);

            CiderCommand? fired = null;
            engine.CommandTriggered += cmd => fired = cmd;

            SimulateKeyDown(Key.Right, ModifierKeys.Control);

            Assert.Equal(CiderCommand.Next, fired);
        });
    }

    [Fact]
    public void MultipleBindings_NoMatchFiresNothing()
    {
        RunOnStaThread(() =>
        {
            var engine = CreateEngine();
            engine.SetBindings([
                new KeyBinding(CiderCommand.PlayPause, new KeyChord(Key.Space, ModifierKeys.Control)),
                new KeyBinding(CiderCommand.Next, new KeyChord(Key.Right, ModifierKeys.Control)),
            ]);

            CiderCommand? fired = null;
            engine.CommandTriggered += cmd => fired = cmd;

            SimulateKeyDown(Key.A, ModifierKeys.None);

            Assert.Null(fired);
        });
    }

    // ---- SetBindings replaces previous ----

    [Fact]
    public void SetBindings_ReplacesPreviousBindings()
    {
        RunOnStaThread(() =>
        {
            var engine = CreateEngine();
            engine.SetBindings([new KeyBinding(CiderCommand.PlayPause, new KeyChord(Key.Space, ModifierKeys.Control))]);
            engine.SetBindings([new KeyBinding(CiderCommand.Next, new KeyChord(Key.Space, ModifierKeys.Control))]);

            CiderCommand? fired = null;
            engine.CommandTriggered += cmd => fired = cmd;

            SimulateKeyDown(Key.Space, ModifierKeys.Control);

            Assert.Equal(CiderCommand.Next, fired);
        });
    }

    [Fact]
    public void SetBindings_OldBindingNoLongerFires()
    {
        RunOnStaThread(() =>
        {
            var engine = CreateEngine();
            engine.SetBindings([new KeyBinding(CiderCommand.PlayPause, new KeyChord(Key.Space, ModifierKeys.Control))]);
            engine.SetBindings([new KeyBinding(CiderCommand.Next, new KeyChord(Key.N, ModifierKeys.Control))]);

            CiderCommand? fired = null;
            engine.CommandTriggered += cmd => fired = cmd;

            SimulateKeyDown(Key.Space, ModifierKeys.Control);

            Assert.Null(fired);
        });
    }

    // ---- State reset after two-chord failure ----

    [Fact]
    public void TwoChordFailure_ResetsToIdle_AllowsNewMatch()
    {
        RunOnStaThread(() =>
        {
            var engine = CreateEngine();
            engine.SetBindings([
                new KeyBinding(CiderCommand.Next,
                    new KeyChord(Key.K, ModifierKeys.Control),
                    new KeyChord(Key.N, ModifierKeys.None)),
                new KeyBinding(CiderCommand.PlayPause, new KeyChord(Key.Space, ModifierKeys.None)),
            ]);

            CiderCommand? fired = null;
            engine.CommandTriggered += cmd => fired = cmd;

            SimulateKeyDown(Key.K, ModifierKeys.Control);
            SimulateKeyDown(Key.X, ModifierKeys.None); // Wrong, resets

            fired = null;
            SimulateKeyDown(Key.Space, ModifierKeys.None);

            Assert.Equal(CiderCommand.PlayPause, fired);
        });
    }

    [Fact]
    public void SingleChord_CanFireMultipleTimes()
    {
        RunOnStaThread(() =>
        {
            var engine = CreateEngine();
            engine.SetBindings([new KeyBinding(CiderCommand.PlayPause, new KeyChord(Key.Space, ModifierKeys.Control))]);

            var firedCount = 0;
            engine.CommandTriggered += _ => firedCount++;

            SimulateKeyDown(Key.Space, ModifierKeys.Control);
            SimulateKeyDown(Key.Space, ModifierKeys.Control);
            SimulateKeyDown(Key.Space, ModifierKeys.Control);

            Assert.Equal(3, firedCount);
        });
    }

    // ---- Multi-chord bindings take priority over single-chord when first chord matches ----

    [Fact]
    public void MultiChordBinding_TakesPriority_OverSingleChordWithSameFirstKey()
    {
        RunOnStaThread(() =>
        {
            var engine = CreateEngine();
            engine.SetBindings([
                new KeyBinding(CiderCommand.PlayPause, new KeyChord(Key.K, ModifierKeys.Control)),
                new KeyBinding(CiderCommand.Next,
                    new KeyChord(Key.K, ModifierKeys.Control),
                    new KeyChord(Key.N, ModifierKeys.None)),
            ]);

            CiderCommand? fired = null;
            engine.CommandTriggered += cmd => fired = cmd;

            SimulateKeyDown(Key.K, ModifierKeys.Control);
            // Multi-chord takes priority, so engine should be waiting
            Assert.Null(fired);

            SimulateKeyDown(Key.N, ModifierKeys.None);
            Assert.Equal(CiderCommand.Next, fired);
        });
    }
}
