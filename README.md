# Lanx RPC

Set your own **Discord Rich Presence**: any app name, text, images, buttons and an elapsed timer, with a live 1:1 preview of how other people see your profile.

- **One small exe.** No installer, no runtime to download. Fonts and icons are built in.
- **Smooth.** It's drawn in compiled C# and synced to your monitor's refresh rate (60, 144 or 240 Hz). When nothing moves it uses no CPU, and the animated background pauses while you're in a game.
- **Configs.** Save as many presences as you like, switch between them from the app or the tray, and share them with a code or a file.
- **Finds Discord on its own.** It detects Discord, PTB and Canary, connects as soon as Discord opens, and loads your name and avatar for the preview.
- **Runs in the background.** It can start with Windows into the tray and keep your presence on all the time.
- **Source available.** You can read every line and build it yourself with the compiler that already ships with Windows (see [LICENSE](LICENSE)).

## Download

Get **`Lanx RPC.exe`** from the [Releases](../../releases) page and run it. It needs Windows 10 or 11 and the Discord desktop app (not the browser version).

You can also build it yourself, see [Build](#build).

## Set up your presence

1. Open the [Discord Developer Portal](https://discord.com/developers/applications) and click **New Application**. The name you give it is what your profile shows after "Playing".
2. Copy its **Application ID** and paste it into Lanx RPC. Streaming? Click the eye next to it to blur it on screen.
3. Fill in the text, images and buttons, then press **Update presence**.

For images you can paste any `https://` image link, or upload images under **Rich Presence → Art Assets** in the Developer Portal and type the asset's name.

Buttons appear for other people only. Discord never shows your own buttons to you.

## Configs and sharing

The **Configs** tab keeps all your presences. You can:

- **New**: save what's on the Presence tab as a new config.
- **Use this config**: load a config into the editor. If you're live, your profile updates right away.
- **Copy code**: copy a share code that starts with `LANX:`. Paste it in Discord, a GitHub issue, anywhere. It never contains your Application ID.
- **Export file**: save a `.lanx.json` file.
- **Import**: paste a share code or a link (GitHub file, raw link or gist), or choose a file.

### Share configs on GitHub

Put your exported `.lanx.json` in the [`configs/`](configs) folder with a pull request, or post it as a gist. Anyone can import it by pasting the link into **Configs → Import**.

The format is plain JSON:

```json
{
  "lanx": 1,
  "name": "Late night coding",
  "presence": {
    "type": "playing",
    "details": "Working on something cool",
    "state": "Do not disturb",
    "largeImage": "https://example.com/image.png",
    "largeText": "Hover text",
    "smallImage": "",
    "smallText": "",
    "timer": true,
    "buttons": [ { "label": "My site", "url": "https://example.com" } ]
  }
}
```

`type` is `playing`, `listening`, `watching` or `competing`. Shared configs never include an Application ID: when you import one, Lanx fills in your own, so it shows under your app's name. `https://` image links work for everyone; art asset names only work if your app has assets with the same names.

## Security

Lanx has no servers and no accounts. Everything from outside (shared configs, links, images) goes through one checking gate before it is used. See [SECURITY.md](SECURITY.md), including how to check that your download is genuine.

## Privacy

Lanx RPC talks to:

- **The Discord app on your PC**, through its local pipe. This is how every game sets Rich Presence.
- **discord.com and cdn.discordapp.com**, for the preview only: your app's name, icon and art assets, and your avatar.
- **Image and config links you type in yourself.**

Your settings and configs stay in `%APPDATA%\LanxRPC`. Nothing is collected or sent anywhere else. Full text: [PRIVACY.md](PRIVACY.md) and [TERMS.md](TERMS.md).

## Build

You don't need to install anything. Windows already includes the .NET Framework C# compiler.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

The exe is written to `dist\Lanx RPC.exe`.

To test without opening a window, run `"Lanx RPC.exe" -Snapshot out`. It renders every tab to `out-<tab>.png` and writes frame timings to `out-bench.txt`.

| File | What it does |
| --- | --- |
| `src/core/Guard.cs` | Backend: the gate that checks every link, image, text and config |
| `src/core/Presence.cs` | Backend: turns a config into the activity sent to Discord |
| `src/core/Legal.cs` | Backend: the terms and privacy text shown in the app |
| `src/ui/Program.cs` | Starts the app, keeps it to a single copy, handles `-Minimized` and `-Snapshot` |
| `src/ui/MainForm.cs` | Window, render loop, input, actions, tray icon |
| `src/ui/Pages.cs` | Drawing for every tab, the widgets and the Discord preview |
| `src/core/Discord.cs` | Discord pipe protocol and Discord detection (background thread) |
| `src/ui/Smoke.cs` | Animated smoke background (background threads) |
| `src/core/Store.cs` | Settings, configs, share codes |
| `src/core/Web.cs` | Image and app-info downloads for the preview |
| `src/ui/TextField.cs` | The custom text boxes |
| `src/ui/Gfx.cs` | Drawing helpers, theme, fonts, animation easing |

## License

Source available, view only: you can read and build it for yourself, but not modify or redistribute it. See [LICENSE](LICENSE). Inter font © The Inter Project Authors, under the SIL Open Font License ([assets/fonts/Inter-LICENSE.txt](assets/fonts/Inter-LICENSE.txt)).

Lanx RPC isn't affiliated with Discord.
