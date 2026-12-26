# Lunar Wall

A free, lightweight live wallpaper app for Windows 11, with moving scenes, weather, a clock and a calendar behind your desktop icons.

![The Lunar Wall settings window](docs/preview.png)

## Features

- Six painted scenes: Lunar Eclipse, Snowfield, Sakura Hill, Rainy City, Misty Forest, Sunny Meadow
- Weather you can mix: sun, mist, fog, rain, lightning, snow, petals, wind
- Your own videos, GIFs and photos, with trim, crop, speed and color controls
- Enhance mode that cleans, upscales and sharpens your media without changing the file
- Saved wallpapers that keep their own edits, weather and widgets
- Automatic changes: every so often, or at set times of day
- Music visualizer that moves with your PC's sound: ring, bars, mirror, wave or your own PNG
- Stream mode that hides widgets and freezes the wallpaper, by shortcut or when OBS opens
- Foggy window effect with drops, which you can wipe with the mouse
- Now playing card with the cover, live waveform and play, pause and skip buttons
- To-do list, focus timer and app shortcuts that work right on the desktop
- Performance check that shows what Lunar Wall itself uses
- Clock, calendar and PC monitor widgets with color themes and 21 fonts, plus the fonts on your PC
- Pauses behind maximized windows and full-screen games

## Install it

Download `LunarWall-Setup` from [Releases](https://github.com/NEKORINA91/LunarWall/releases) and run it. It installs for your account only and doesn't need administrator rights. Windows may warn about an unknown publisher, because the app isn't signed.

## Run it from this repo

1. Download or clone the repo.
2. Double-click `rebuild.bat`. It uses the C# compiler that comes with Windows, then starts the app.
3. Look for the crescent moon icon near the clock. Left-click for settings, right-click for quick changes.

It needs Windows 11 (64-bit) and the Edge WebView2 Runtime, which Windows 11 normally includes.

`Ctrl+Alt+F9` freezes or unfreezes the wallpaper, and `Ctrl+Alt+F10` turns stream mode on or off. Settings and `log.txt` are in `%LOCALAPPDATA%\LunarWall`.

To remove it, turn off **Start with Windows**, choose **Exit**, then delete this folder and `%LOCALAPPDATA%\LunarWall`.

## Where things are

| File | What it does |
| --- | --- |
| `src/Media.cs` | Now playing |
| `src/Desk.cs` | To-do list, focus timer, shortcuts, performance check |
| `src/Sound.cs` | Sound levels for the music visualizer |
| `src/LunarWall.cs` | The Windows part: desktop layer, tray menu, pausing. Run `rebuild.bat` after editing anything in `src`. |
| `web/scenes.js` | The painted scenes |
| `web/weather.js` | Rain, snow, fog and the rest |
| `web/visualizer.js` | Drawing the music visualizer |
| `web/widgets.js` | The widgets with buttons |
| `web/glass.js` | The foggy window and drops |
| `web/enhance.js` | Photo, GIF and video enhancing |
| `web/wallpaper.js` | Clock, calendar, video playback |
| `web/settings.js` | The settings window |
| `web/shared.js` | Default settings and color themes |

## Make the installer

In GitHub, open **Actions > release > Run workflow**, then download the installer from the finished run. Pushing a tag like `v0.6.0` also adds it to a GitHub Release.

## Privacy and security

Lunar Wall has no account, ads or tracking, and its wallpaper is blocked from going online. The visualizer measures the sound your PC plays, but never records it and never uses the microphone. Read more: [Privacy](PRIVACY.md) and [Security](SECURITY.md).

## Why it exists

It's a fun project by NEKORINA91, made because the usual wallpaper tools weren't for me. It's independent and not affiliated with Microsoft or any other wallpaper app.

## License

MIT, see [LICENSE](LICENSE). Provided "as is", without warranty of any kind.

## Third-party parts

Microsoft WebView2 libraries and 21 fonts under the SIL Open Font License. Their licenses are in `licenses/`.
