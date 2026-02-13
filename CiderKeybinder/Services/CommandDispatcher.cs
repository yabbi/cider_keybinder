using CiderKeybinder.Models;
using Serilog;

namespace CiderKeybinder.Services;

public interface ICommandDispatcher
{
    void Start(IChordEngine engine);
    void Stop();
}

public class CommandDispatcher : ICommandDispatcher
{
    private readonly ICiderApiClient _api;
    private readonly ICiderSocketClient _socket;
    private readonly AppSettings _settings;
    private IChordEngine? _engine;

    public CommandDispatcher(ICiderApiClient api, ICiderSocketClient socket, AppSettings settings)
    {
        _api = api;
        _socket = socket;
        _settings = settings;
    }

    public void Start(IChordEngine engine)
    {
        _engine = engine;
        _engine.CommandTriggered += OnCommandTriggered;
        Log.Information("Command dispatcher started");
    }

    public void Stop()
    {
        if (_engine is not null)
        {
            _engine.CommandTriggered -= OnCommandTriggered;
            _engine = null;
            Log.Information("Command dispatcher stopped");
        }
    }

    private async void OnCommandTriggered(CiderCommand command)
    {
        try
        {
            Log.Debug("Dispatching command {Command}", command);
            await DispatchAsync(command);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to dispatch command {Command}", command);
        }
    }

    private Task DispatchAsync(CiderCommand command) => command switch
    {
        CiderCommand.PlayPause => _api.PlayPause(),
        CiderCommand.Play => _api.Play(),
        CiderCommand.Pause => _api.Pause(),
        CiderCommand.Next => _api.Next(),
        CiderCommand.Previous => _api.Previous(),
        CiderCommand.ToggleRepeat => _api.ToggleRepeat(),
        CiderCommand.ToggleShuffle => _api.ToggleShuffle(),
        CiderCommand.AddToLibrary => _api.AddToLibrary(),
        CiderCommand.Favorite => _api.SetRating(1),
        CiderCommand.Unfavorite => _api.SetRating(0),
        CiderCommand.ToggleFavorite => ToggleFavoriteAsync(),
        CiderCommand.VolumeUp => AdjustVolumeAsync(_settings.VolumeStep),
        CiderCommand.VolumeDown => AdjustVolumeAsync(-_settings.VolumeStep),
        CiderCommand.Mute => MuteAsync(),
        CiderCommand.SeekForward => SeekAsync(_settings.SeekStep),
        CiderCommand.SeekBackward => SeekAsync(-_settings.SeekStep),
        _ => Task.CompletedTask
    };

    private async Task ToggleFavoriteAsync()
    {
        var newRating = _socket.InFavorites ? 0 : 1;
        await _api.SetRating(newRating);
        _socket.InFavorites = newRating == 1;
        _socket.NotifyStateChanged();
    }

    private async Task MuteAsync()
    {
        await _api.SetVolume(0);
        _socket.Volume = 0;
        _socket.NotifyStateChanged();
    }

    private async Task SeekAsync(double delta)
    {
        var target = Math.Max(0, _socket.CurrentPlaybackTime + delta);
        _socket.CurrentPlaybackTime = target;
        await _api.Seek(target);
    }

    private async Task AdjustVolumeAsync(double delta)
    {
        var current = await _api.GetVolume();
        var target = Math.Clamp(current + delta, 0, 1);
        await _api.SetVolume(target);
        _socket.Volume = target;
        _socket.NotifyStateChanged();
    }
}
