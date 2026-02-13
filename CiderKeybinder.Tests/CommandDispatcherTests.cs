using CiderKeybinder.Models;
using CiderKeybinder.Services;
using Moq;

namespace CiderKeybinder.Tests;

public class CommandDispatcherTests
{
    private readonly Mock<ICiderApiClient> _apiMock;
    private readonly Mock<ICiderSocketClient> _socketMock;
    private readonly Mock<IChordEngine> _engineMock;
    private readonly AppSettings _settings;
    private readonly CommandDispatcher _dispatcher;

    // Capture the handler subscribed to CommandTriggered
    private Action<CiderCommand>? _commandHandler;

    public CommandDispatcherTests()
    {
        _apiMock = new Mock<ICiderApiClient>();
        _socketMock = new Mock<ICiderSocketClient>();
        _engineMock = new Mock<IChordEngine>();
        _settings = new AppSettings { VolumeStep = 0.05, SeekStep = 10.0 };

        // Capture the event subscription
        _engineMock.SetupAdd(e => e.CommandTriggered += It.IsAny<Action<CiderCommand>>())
            .Callback<Action<CiderCommand>>(handler => _commandHandler = handler);

        _dispatcher = new CommandDispatcher(_apiMock.Object, _socketMock.Object, _settings);
        _dispatcher.Start(_engineMock.Object);
    }

    private void FireCommand(CiderCommand command)
    {
        _commandHandler?.Invoke(command);
    }

    // ---- Simple pass-through commands ----

    [Fact]
    public void PlayPause_CallsApiPlayPause()
    {
        _apiMock.Setup(a => a.PlayPause()).Returns(Task.CompletedTask);
        FireCommand(CiderCommand.PlayPause);
        _apiMock.Verify(a => a.PlayPause(), Times.Once);
    }

    [Fact]
    public void Play_CallsApiPlay()
    {
        _apiMock.Setup(a => a.Play()).Returns(Task.CompletedTask);
        FireCommand(CiderCommand.Play);
        _apiMock.Verify(a => a.Play(), Times.Once);
    }

    [Fact]
    public void Pause_CallsApiPause()
    {
        _apiMock.Setup(a => a.Pause()).Returns(Task.CompletedTask);
        FireCommand(CiderCommand.Pause);
        _apiMock.Verify(a => a.Pause(), Times.Once);
    }

    [Fact]
    public void Next_CallsApiNext()
    {
        _apiMock.Setup(a => a.Next()).Returns(Task.CompletedTask);
        FireCommand(CiderCommand.Next);
        _apiMock.Verify(a => a.Next(), Times.Once);
    }

    [Fact]
    public void Previous_CallsApiPrevious()
    {
        _apiMock.Setup(a => a.Previous()).Returns(Task.CompletedTask);
        FireCommand(CiderCommand.Previous);
        _apiMock.Verify(a => a.Previous(), Times.Once);
    }

    [Fact]
    public void ToggleRepeat_CallsApiToggleRepeat()
    {
        _apiMock.Setup(a => a.ToggleRepeat()).Returns(Task.CompletedTask);
        FireCommand(CiderCommand.ToggleRepeat);
        _apiMock.Verify(a => a.ToggleRepeat(), Times.Once);
    }

    [Fact]
    public void ToggleShuffle_CallsApiToggleShuffle()
    {
        _apiMock.Setup(a => a.ToggleShuffle()).Returns(Task.CompletedTask);
        FireCommand(CiderCommand.ToggleShuffle);
        _apiMock.Verify(a => a.ToggleShuffle(), Times.Once);
    }

    [Fact]
    public void AddToLibrary_CallsApiAddToLibrary()
    {
        _apiMock.Setup(a => a.AddToLibrary()).Returns(Task.CompletedTask);
        FireCommand(CiderCommand.AddToLibrary);
        _apiMock.Verify(a => a.AddToLibrary(), Times.Once);
    }

    [Fact]
    public void Favorite_CallsSetRatingWith1()
    {
        _apiMock.Setup(a => a.SetRating(1)).Returns(Task.CompletedTask);
        FireCommand(CiderCommand.Favorite);
        _apiMock.Verify(a => a.SetRating(1), Times.Once);
    }

    [Fact]
    public void Unfavorite_CallsSetRatingWith0()
    {
        _apiMock.Setup(a => a.SetRating(0)).Returns(Task.CompletedTask);
        FireCommand(CiderCommand.Unfavorite);
        _apiMock.Verify(a => a.SetRating(0), Times.Once);
    }

    // ---- Volume commands ----

    [Fact]
    public async Task VolumeUp_AddsStepToCurrentVolume()
    {
        _apiMock.Setup(a => a.GetVolume()).ReturnsAsync(0.5);
        _apiMock.Setup(a => a.SetVolume(It.IsAny<double>())).Returns(Task.CompletedTask);

        FireCommand(CiderCommand.VolumeUp);
        await Task.Delay(100);

        _apiMock.Verify(a => a.GetVolume(), Times.Once);
        _apiMock.Verify(a => a.SetVolume(It.Is<double>(v => Math.Abs(v - 0.55) < 0.001)), Times.Once);
    }

    [Fact]
    public async Task VolumeUp_ClampsTo1()
    {
        _apiMock.Setup(a => a.GetVolume()).ReturnsAsync(0.98);
        _apiMock.Setup(a => a.SetVolume(It.IsAny<double>())).Returns(Task.CompletedTask);

        FireCommand(CiderCommand.VolumeUp);
        await Task.Delay(100);

        _apiMock.Verify(a => a.SetVolume(1.0), Times.Once);
    }

    [Fact]
    public async Task VolumeDown_SubtractsStepFromCurrentVolume()
    {
        _apiMock.Setup(a => a.GetVolume()).ReturnsAsync(0.5);
        _apiMock.Setup(a => a.SetVolume(It.IsAny<double>())).Returns(Task.CompletedTask);

        FireCommand(CiderCommand.VolumeDown);
        await Task.Delay(100);

        _apiMock.Verify(a => a.GetVolume(), Times.Once);
        _apiMock.Verify(a => a.SetVolume(It.Is<double>(v => Math.Abs(v - 0.45) < 0.001)), Times.Once);
    }

    [Fact]
    public async Task VolumeDown_ClampsTo0()
    {
        _apiMock.Setup(a => a.GetVolume()).ReturnsAsync(0.02);
        _apiMock.Setup(a => a.SetVolume(It.IsAny<double>())).Returns(Task.CompletedTask);

        FireCommand(CiderCommand.VolumeDown);
        await Task.Delay(100);

        _apiMock.Verify(a => a.SetVolume(0.0), Times.Once);
    }

    [Fact]
    public void Mute_SetsVolumeTo0()
    {
        _apiMock.Setup(a => a.SetVolume(0.0)).Returns(Task.CompletedTask);

        FireCommand(CiderCommand.Mute);

        _apiMock.Verify(a => a.SetVolume(0.0), Times.Once);
    }

    // ---- ToggleFavorite ----

    [Fact]
    public void ToggleFavorite_SendsRating1_WhenNotInFavorites()
    {
        _socketMock.SetupGet(s => s.InFavorites).Returns(false);
        _apiMock.Setup(a => a.SetRating(It.IsAny<int>())).Returns(Task.CompletedTask);

        FireCommand(CiderCommand.ToggleFavorite);

        _apiMock.Verify(a => a.SetRating(1), Times.Once);
    }

    [Fact]
    public void ToggleFavorite_SendsRating0_WhenAlreadyInFavorites()
    {
        _socketMock.SetupGet(s => s.InFavorites).Returns(true);
        _apiMock.Setup(a => a.SetRating(It.IsAny<int>())).Returns(Task.CompletedTask);

        FireCommand(CiderCommand.ToggleFavorite);

        _apiMock.Verify(a => a.SetRating(0), Times.Once);
    }

    // ---- Seek commands ----

    [Fact]
    public void SeekForward_AddsSeekStep()
    {
        _socketMock.SetupGet(s => s.CurrentPlaybackTime).Returns(30.0);
        _apiMock.Setup(a => a.Seek(It.IsAny<double>())).Returns(Task.CompletedTask);

        FireCommand(CiderCommand.SeekForward);

        _apiMock.Verify(a => a.Seek(40.0), Times.Once);
    }

    [Fact]
    public void SeekBackward_SubtractsSeekStep()
    {
        _socketMock.SetupGet(s => s.CurrentPlaybackTime).Returns(30.0);
        _apiMock.Setup(a => a.Seek(It.IsAny<double>())).Returns(Task.CompletedTask);

        FireCommand(CiderCommand.SeekBackward);

        _apiMock.Verify(a => a.Seek(20.0), Times.Once);
    }

    [Fact]
    public void SeekBackward_ClampsTo0()
    {
        _socketMock.SetupGet(s => s.CurrentPlaybackTime).Returns(3.0);
        _apiMock.Setup(a => a.Seek(It.IsAny<double>())).Returns(Task.CompletedTask);

        FireCommand(CiderCommand.SeekBackward);

        _apiMock.Verify(a => a.Seek(0.0), Times.Once);
    }

    // ---- Stop unsubscribes ----

    [Fact]
    public void Stop_UnsubscribesFromEngine()
    {
        _dispatcher.Stop();
        _engineMock.VerifyRemove(e => e.CommandTriggered -= It.IsAny<Action<CiderCommand>>(), Times.Once);
    }
}
