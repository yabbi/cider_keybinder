using System.Text.Json;
using System.Text.Json.Nodes;
using Serilog;
using SocketIOClient;

namespace CiderKeybinder.Services;

public interface ICiderSocketClient
{
    bool IsPlaying { get; }
    bool InFavorites { get; set; }
    bool InLibrary { get; }
    double Volume { get; set; }
    double CurrentPlaybackTime { get; set; }
    double DurationInMillis { get; }
    string? SongName { get; }
    string? ArtistName { get; }
    string? AlbumName { get; }
    int RepeatMode { get; }
    int ShuffleMode { get; }

    event Action? OnStateChanged;
    void NotifyStateChanged();

    Task ConnectAsync(string baseUrl, string appToken);
    Task DisconnectAsync();
}

public class CiderSocketClient : ICiderSocketClient, IDisposable
{
    private SocketIOClient.SocketIO? _socket;

    public bool IsPlaying { get; private set; }
    public bool InFavorites { get; set; }
    public bool InLibrary { get; private set; }
    public double Volume { get; set; }
    public double CurrentPlaybackTime { get; set; }
    public double DurationInMillis { get; private set; }
    public string? SongName { get; private set; }
    public string? ArtistName { get; private set; }
    public string? AlbumName { get; private set; }
    public int RepeatMode { get; private set; }
    public int ShuffleMode { get; private set; }

    public event Action? OnStateChanged;
    public void NotifyStateChanged() => OnStateChanged?.Invoke();

    public async Task ConnectAsync(string baseUrl, string appToken)
    {
        _socket = new SocketIOClient.SocketIO(new Uri(baseUrl), new SocketIOOptions
        {
            Reconnection = true,
            ExtraHeaders = new Dictionary<string, string> { ["apptoken"] = appToken }
        });

        _socket.On("API:Playback", async response =>
        {
            try
            {
                var json = response.GetValue<JsonElement>(0);
                if (json.ValueKind != JsonValueKind.Object)
                    return;
                if (!json.TryGetProperty("type", out var typeProp))
                    return;
                var type = typeProp.GetString();
                if (type == "playbackStatus.playbackTimeDidChange")
                    Log.Verbose("Socket event {EventType}", type);
                else
                    Log.Debug("Socket event {EventType}", type);

                if (!json.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object)
                {
                    OnStateChanged?.Invoke();
                    return;
                }

                switch (type)
                {
                    case "playbackStatus.playbackTimeDidChange":
                        HandlePlaybackTimeChange(data);
                        break;
                    case "playbackStatus.playbackStateDidChange":
                        HandlePlaybackStateChange(data);
                        break;
                    case "playbackStatus.nowPlayingItemDidChange":
                        HandleNowPlayingItemChange(data);
                        break;
                    case "playbackStatus.nowPlayingStatusDidChange":
                        HandleNowPlayingStatusChange(data);
                        break;
                    case "playerStatus.volumeDidChange":
                        HandleVolumeChange(data);
                        break;
                    case "playerStatus.repeatModeDidChange":
                        HandleRepeatModeChange(data);
                        break;
                    case "playerStatus.shuffleModeDidChange":
                        HandleShuffleModeChange(data);
                        break;
                }

                OnStateChanged?.Invoke();
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Error processing socket playback event");
            }
        });

        await _socket.ConnectAsync();
        Log.Information("Connected to Cider socket at {BaseUrl}", baseUrl);
    }

    public async Task DisconnectAsync()
    {
        if (_socket is not null)
        {
            await _socket.DisconnectAsync();
            Log.Information("Disconnected from Cider socket");
        }
    }

    private void HandlePlaybackStateChange(JsonElement data)
    {
        if (data.TryGetProperty("state", out var state))
            IsPlaying = state.GetString() == "playing";
    }

    private void HandleNowPlayingItemChange(JsonElement data)
    {
        SongName = data.TryGetProperty("name", out var n) ? n.GetString() : null;
        ArtistName = data.TryGetProperty("artistName", out var a) ? a.GetString() : null;
        AlbumName = data.TryGetProperty("albumName", out var al) ? al.GetString() : null;
        DurationInMillis = data.TryGetProperty("durationInMillis", out var d) ? d.GetDouble() : 0;
    }

    private void HandleNowPlayingStatusChange(JsonElement data)
    {
        if (data.TryGetProperty("inFavorites", out var f))
            InFavorites = GetBoolOrInt(f);
        if (data.TryGetProperty("inLibrary", out var l))
            InLibrary = GetBoolOrInt(l);
    }

    private void HandlePlaybackTimeChange(JsonElement data)
    {
        if (data.TryGetProperty("currentPlaybackTime", out var t))
            CurrentPlaybackTime = t.GetDouble();
        if (data.TryGetProperty("isPlaying", out var p))
            IsPlaying = p.ValueKind == JsonValueKind.True || (p.ValueKind == JsonValueKind.Number && p.GetInt32() == 1);
    }

    private void HandleVolumeChange(JsonElement data)
    {
        if (data.TryGetProperty("volume", out var v))
            Volume = v.GetDouble();
    }

    private void HandleRepeatModeChange(JsonElement data)
    {
        if (data.TryGetProperty("repeatMode", out var r))
            RepeatMode = r.GetInt32();
    }

    private void HandleShuffleModeChange(JsonElement data)
    {
        if (data.TryGetProperty("shuffleMode", out var s))
            ShuffleMode = s.GetInt32();
    }

    public void SeedFromNowPlaying(JsonElement info)
    {
        SongName = info.TryGetProperty("name", out var n) ? n.GetString() : null;
        ArtistName = info.TryGetProperty("artistName", out var a) ? a.GetString() : null;
        AlbumName = info.TryGetProperty("albumName", out var al) ? al.GetString() : null;
        DurationInMillis = info.TryGetProperty("durationInMillis", out var d) ? d.GetDouble() : 0;
        if (info.TryGetProperty("currentPlaybackTime", out var t))
            CurrentPlaybackTime = t.GetDouble();
        if (info.TryGetProperty("inFavorites", out var f))
            InFavorites = GetBoolOrInt(f);
        if (info.TryGetProperty("inLibrary", out var l))
            InLibrary = GetBoolOrInt(l);
        OnStateChanged?.Invoke();
    }

    /// <summary>
    /// Cider returns inFavorites/inLibrary as bool or int depending on version/endpoint.
    /// </summary>
    private static bool GetBoolOrInt(JsonElement el) => el.ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Number => el.GetInt32() != 0,
        _ => false
    };

    public void Dispose()
    {
        _socket?.Dispose();
    }
}
