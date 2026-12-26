# Lunar Wall privacy statement

Effective: 26 December 2026. Applies to Lunar Wall 0.4 and later.

## Short version

Lunar Wall runs only on your PC. It has no account, no cloud, no ads, no analytics and no telemetry. Nothing about you is sent to me or to anyone else.

## What it saves, on your PC only

Everything is in `%LOCALAPPDATA%\LunarWall`:

- **Settings:** your options, saved wallpapers and their names, small preview pictures, and the locations of the videos and pictures you chose. A file's location can include your Windows user name.
- **`log.txt`:** technical errors, at most about 200 KB. It can include file locations, so look through it before you share it.
- **`web` folder:** working files of Microsoft WebView2, the part of Windows that draws the wallpaper.

If you turn on **Start with Windows**, it also adds one entry named `LunarWall` to your own account's startup list.

## What it looks at, but never saves or sends

- **Mouse position:** to move the scene and wipe the foggy glass.
- **Window sizes and types:** to pause when something covers the wallpaper. It doesn't read window titles or what is inside them.
- **Sound level:** only while the music visualizer is on. It listens to what your PC is *playing*, turns each moment into 48 bar heights and discards it. This includes any sound playing, such as a call. It never opens the microphone and never records.
- **Whether OBS is running:** only if you turn on that stream mode option.
- **Processor, memory and battery level:** only while the PC monitor widget is on.
- **Names of installed fonts:** to list them in settings.

It doesn't read your keyboard. Windows only tells it when its own two shortcuts are pressed.

## What leaves your PC

Lunar Wall sends nothing. Its web engine is started with internet addresses switched off, and anything that isn't a local file is refused.

If you click a link on the About page, your normal browser opens that website, and that site's own privacy policy applies. Windows and WebView2 are Microsoft products with their own diagnostic settings, which you control in Windows under **Settings > Privacy & security**.

## Deleting your data

Turn off **Start with Windows**, choose **Exit** from the tray icon, then delete the app's folder and `%LOCALAPPDATA%\LunarWall`. Your own videos and pictures are never changed or deleted.

## Children

Lunar Wall collects no personal information from anyone, including children.

## Changes and contact

Changes are published in this file with a new date. For questions, open an issue at https://github.com/NEKORINA91/LunarWall/issues. Please report security problems privately, as described in [SECURITY.md](SECURITY.md).
