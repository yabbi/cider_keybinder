using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Serilog;

namespace CiderKeybinder.Services;

public interface ICiderApiClient
{
    Task PlayPause();
    Task Play();
    Task Pause();
    Task Next();
    Task Previous();
    Task ToggleRepeat();
    Task ToggleShuffle();
    Task AddToLibrary();
    Task SetRating(int rating);
    Task SetVolume(double volume);
    Task Seek(double position);
    Task<JsonObject?> GetNowPlaying();
    Task<double> GetVolume();
    Task<int> GetRepeatMode();
    Task<int> GetShuffleMode();
}

public class CiderApiClient : ICiderApiClient
{
    private readonly HttpClient _http;

    public CiderApiClient(string baseUrl, string appToken)
    {
        _http = new HttpClient { BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/") };
        _http.DefaultRequestHeaders.Add("apptoken", appToken);
    }

    public Task PlayPause() => Post("playback/playpause");
    public Task Play() => Post("playback/play");
    public Task Pause() => Post("playback/pause");
    public Task Next() => Post("playback/next");
    public Task Previous() => Post("playback/previous");
    public Task ToggleRepeat() => Post("playback/toggle-repeat");
    public Task ToggleShuffle() => Post("playback/toggle-shuffle");
    public Task AddToLibrary() => Post("playback/add-to-library");

    public Task SetRating(int rating) =>
        Post("playback/set-rating", new { rating });

    public Task SetVolume(double volume) =>
        Post("playback/volume", new { volume });

    public Task Seek(double position) =>
        Post("playback/seek", new { position });

    public async Task<JsonObject?> GetNowPlaying()
    {
        Log.Debug("GET playback/now-playing");
        try
        {
            var response = await _http.GetAsync("playback/now-playing");
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<JsonObject>();
        }
        catch (HttpRequestException ex)
        {
            Log.Error(ex, "GET playback/now-playing failed");
            throw;
        }
    }

    public async Task<double> GetVolume()
    {
        var json = await GetJson("playback/volume");
        return json?["volume"]?.GetValue<double>() ?? 0;
    }

    public async Task<int> GetRepeatMode()
    {
        var json = await GetJson("playback/repeat");
        return json?["repeat"]?.GetValue<int>() ?? 0;
    }

    public async Task<int> GetShuffleMode()
    {
        var json = await GetJson("playback/shuffle");
        return json?["shuffle"]?.GetValue<int>() ?? 0;
    }

    private async Task Post(string endpoint, object? body = null)
    {
        Log.Debug("POST {Endpoint}", endpoint);
        HttpContent? content = body is not null
            ? JsonContent.Create(body)
            : null;
        try
        {
            var response = await _http.PostAsync(endpoint, content);
            response.EnsureSuccessStatusCode();
        }
        catch (HttpRequestException ex)
        {
            Log.Error(ex, "POST {Endpoint} failed", endpoint);
            throw;
        }
    }

    private async Task<JsonObject?> GetJson(string endpoint)
    {
        Log.Debug("GET {Endpoint}", endpoint);
        try
        {
            var response = await _http.GetAsync(endpoint);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<JsonObject>();
        }
        catch (HttpRequestException ex)
        {
            Log.Error(ex, "GET {Endpoint} failed", endpoint);
            throw;
        }
    }
}
