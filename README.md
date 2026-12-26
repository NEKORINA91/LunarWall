# Lunar Wall

A free, lightweight live wallpaper app for Windows 11, with moving scenes, weather, a clock and a calendar behind your desktop icons.

![The Lunar Wall settings window](docs/preview.png)

## Features

- Six painted scenes: Lunar Eclipse, Snowfield, Sakura Hill, Rainy City, Misty Forest, Sunny Meadow
- Weather you can mix: sun, mist, fog, rain, lightning, snow, petals, wind
- Your own videos, GIFs and photos, with trim, crop, speed and color controls
- Enhance mode that cleans, upscales and sharpens your media without changing the file
- Clock, calendar and PC monitor widgets with color themes
- Pauses behind maximized windows and full-screen games

## Run it from this repo

1. Download or clone the repo.
2. Double-click `rebuild.bat`. It uses the C# compiler that comes with Windows, then starts the app.
3. Look for the crescent moon icon near the clock. Left-click for settings, right-click for quick changes.

It needs Windows 11 (64-bit) and the Edge WebView2 Runtime, which Windows 11 normally includes.

`Ctrl+Alt+F9` freezes or unfreezes the wallpaper. Settings and `log.txt` are in `%LOCALAPPDATA%\LunarWall`.

To remove it, turn off **Start with Windows**, choose **Exit**, then delete this folder and `%LOCALAPPDATA%\LunarWall`.

## Where things are

| File | What it does |
| --- | --- |
| `src/LunarWall.cs` | The Windows part: desktop layer, tray menu, pausing. Run `rebuild.bat` after editing it. |
| `web/scenes.js` | The painted scenes |
| `web/weather.js` | Rain, snow, fog and the rest |
| `web/enhance.js` | Photo, GIF and video enhancing |
| `web/wallpaper.js` | Clock, calendar, video playback |
| `web/settings.js` | The settings window |
| `web/shared.js` | Default settings and color themes |

## Third-party parts

Microsoft WebView2 libraries and five fonts under the SIL Open Font License. Their licenses are in `licenses/`.
