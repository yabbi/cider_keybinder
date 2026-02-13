# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Build & Test Commands

```bash
dotnet build CiderKeybinder.sln           # Build solution
dotnet build -c Release CiderKeybinder.sln # Release build
dotnet test CiderKeybinder.Tests           # Run all tests
dotnet test CiderKeybinder.Tests --filter "FullyQualifiedName~ChordEngineTests"  # Run one test class
dotnet test CiderKeybinder.Tests --filter "DisplayName~SingleChord_Fires"        # Run one test
```

## Architecture

**WPF desktop app** (.NET 10, `net10.0-windows`) that provides global hotkeys to control Cider (Apple Music client) via its local REST API and Socket.IO connection.

### Data Flow

```
GlobalKeyboardHook → ChordEngine → CommandDispatcher → CiderApiClient/CiderSocketClient
     (Win32)         (state machine)   (maps enum)        (HTTP + Socket.IO)
```

- **GlobalKeyboardHook** installs a Win32 low-level keyboard hook (`WH_KEYBOARD_LL`) to capture all keypresses system-wide
- **ChordEngine** is a state machine supporting single-key and two-key chord sequences (500ms timeout between chords). Multi-chord bindings take priority over single-chord when the first chord matches.
- **CommandDispatcher** maps `CiderCommand` enum values to API calls. Stateful commands (ToggleFavorite, Volume, Seek) read current state from `CiderSocketClient`
- **CiderApiClient** sends HTTP requests to `http://localhost:10767/api/v1/` with `apptoken` header auth
- **CiderSocketClient** maintains a Socket.IO connection, listening to `API:Playback` for real-time playback state

### App Initialization (App.xaml.cs)

Single-instance enforced via Mutex. Services are manually wired (no DI container) in this order: Serilog → SettingsStore → BindingStore → ApiClient → SocketClient → KeyboardHook → ChordEngine → CommandDispatcher → MainViewModel → MainWindow → TrayIcon. The app lives in the system tray (Hardcodet.NotifyIcon.Wpf).

### Cider REST API

Base: `http://localhost:10767/api/v1/` — requires `apptoken` header. Endpoints: `playpause`, `play`, `pause`, `next`, `previous`, `toggle-repeat`, `toggle-shuffle`, `add-to-library`, `set-rating`, `set-volume`, `seek`, `now-playing`, `volume`, `repeat`, `shuffle`. See `sample_projects/` for reference implementations (Cider-Remote iOS app, CiderDeck Stream Deck plugin).

### Persistence

JSON files in `%AppData%/CiderKeybinder/`:
- `keybindings.json` — user bindings (List of KeyBinding)
- `settings.json` — AppSettings (base URL, app token, volume/seek steps)
- `logs/` — Serilog rolling daily logs (7-day retention)

Both stores gracefully handle missing/corrupt files by returning defaults.

## Key Conventions

- **Namespace conflict**: WPF's `System.Windows.Input.KeyBinding` conflicts with `CiderKeybinder.Models.KeyBinding`. In files using both, add: `using KeyBinding = CiderKeybinder.Models.KeyBinding;`
- **MVVM pattern**: ViewModels use `INotifyPropertyChanged` with hand-rolled `RelayCommand` (no external MVVM framework)
- **File-scoped namespaces** throughout
- **Interfaces**: Services have interfaces (`ICiderApiClient`, `ICiderSocketClient`, `IBindingStore`, `ISettingsStore`) — tests use Moq against these
- **Tests require STA thread** for ChordEngine tests (DispatcherTimer needs WPF Dispatcher)

## Test Patterns

xUnit + Moq. Three test classes: `ChordEngineTests` (chord matching/timeout), `BindingStoreTests` (JSON round-trips, error cases), `CommandDispatcherTests` (all 16 commands, state-dependent behavior, clamping). Tests use temp files for store tests and Moq captures for event handler verification.
