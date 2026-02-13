# Cider Keybinder

Global hotkey manager for [Cider](https://cider.sh) (Apple Music client) with chord support. Configure system-wide keyboard shortcuts to control playback, volume, favorites, and more via Cider's local API.

## Features

- **Global hotkeys** — works from any application using a low-level keyboard hook
- **Chord sequences** — bind two-key combos (e.g. `Ctrl+K` then `Ctrl+N` for next track) with a 500ms timeout between chords
- **16 commands** — play/pause, next, previous, volume up/down, mute, seek forward/backward, favorite/unfavorite, add to library, toggle repeat, toggle shuffle
- **Real-time status** — live now-playing info, playback state, and volume via Socket.IO
- **System tray** — runs quietly in the background with optional minimize-to-tray on close
- **Persistent config** — keybindings and settings saved as JSON in `%AppData%/CiderKeybinder/`

## Requirements

- Windows 10/11
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Cider](https://cider.sh) running locally (v3.x)

## Getting Started

```bash
git clone https://github.com/yabbi/cider_keybinder.git
cd cider_keybinder
dotnet build CiderKeybinder.sln
dotnet run --project CiderKeybinder
```

Make sure Cider is running before launching. The app will auto-connect to Cider's local API at `http://localhost:10767`.

### Getting your API token

1. Open Cider and go to **Settings**
2. Navigate to the **Connectivity** tab
3. Under **Manage External Application Access to Cider**, click the **Manage** button
4. Click **+ Create New** to generate a new app token
5. Copy the token and paste it into the **App Token** field in Cider Keybinder's settings

## Configuration

Open the settings panel in the app to configure:

| Setting | Description | Default |
|---------|-------------|---------|
| Base URL | Cider API base URL | `http://localhost:10767` |
| App Token | Authentication token for Cider API | (empty) |
| Volume Step | Volume increment per keypress | 5% |
| Seek Step | Seconds to skip forward/backward | 10s |
| Run on startup | Launch with Windows | Off |
| Minimize to tray | Hide to tray on window close | On |

## Architecture

```
GlobalKeyboardHook --> ChordEngine --> CommandDispatcher --> CiderApiClient / CiderSocketClient
     (Win32)          (state machine)     (maps enum)          (HTTP + Socket.IO)
```

## Running Tests

```bash
dotnet test CiderKeybinder.Tests
```

## License

MIT
