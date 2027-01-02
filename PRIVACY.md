# Lunar Wall privacy statement

Effective: 2 January 2027. Applies to Lunar Wall 0.10 and later.

## Short version

Lunar Wall runs only on your PC. It has no account, no cloud, no ads, no analytics and no telemetry. Nothing about you is sent to me. The only thing it can share is the song you are playing, with your own Discord app, and only if you turn that on.

## What it saves, on your PC only

Everything is in `%LOCALAPPDATA%\LunarWall`:

- **Settings:** your options, saved wallpapers and their names, small preview pictures, your to-do list, where you put the pinned player and the moon button, your Discord choice, your shortcuts, and the locations of the files you chose. A file's location can include your Windows user name.
- **`songs.json`:** the title and artist of songs you gave a heart. If you turn on **Notice what I play a lot**, also the titles and artists of what you play, with the days, for the last 7 days. That is off until you turn it on, and **Forget what I played** clears it. Windows doesn't say whether something is a song, so other short videos can be included.
- **`dimmed.json`:** only while soft dimming is in use. It holds your screen's normal colors, so they can be put back if the app is closed by force.
- **`log.txt`:** technical errors, at most about 200 KB. It can include file locations, so look through it before you share it.
- **`web` folder:** working files of Microsoft WebView2, the part of Windows that draws the wallpaper.

If you turn on **Start with Windows**, it also adds one entry named `LunarWall` to your own account's startup list.

## What it looks at, but never saves or sends

- **Mouse position:** to move the scene, wipe the foggy glass and make water ripples.
- **Left mouse clicks:** only while a widget with buttons is showing, and it only acts on clicks on the empty desktop.
- **What is playing:** only while the now playing card, the pinned player, **Notice what I play a lot** or **Show my music on Discord** is on, or once when you press Ctrl+Alt+F8. Windows shares the song or video title, artist, cover and position, the same as in its volume pop-up. This can include videos in your browser. Nothing is kept, except the songs described above, and nothing is sent, except to Discord if you choose that (see below).
- **Window sizes and types:** to pause when something covers the wallpaper, and to hide the pinned player and the moon button over games. To tell which windows are games, it also looks at program names and at Windows' own list of games. It never opens or touches the game itself. It doesn't read window titles or what is inside them.
- **Sound level:** only while the music visualizer or the now playing card is on. It listens to what your PC is *playing*, turns each moment into 48 bar heights and discards it. This includes any sound playing, such as a call. It never opens the microphone and never records.
- **Whether OBS is running:** only if you turn on that stream mode option.
- **Processor, memory and battery level:** only while the PC monitor widget is on. The performance check measures only Lunar Wall's own use.
- **Screen brightness and volume:** only while the moon button is on, to show and change them.
- **Your music app's volume:** only while the volume slider in the pinned player is open. To find the right app, it compares the names of programs that have sound open.
- **Names of installed fonts:** to list them in settings.

It doesn't read your keyboard. Windows only tells it when its own five shortcuts are pressed.

## What leaves your PC

Unless you turn on **Show my music on Discord**, Lunar Wall sends nothing. Its web engine is started with internet addresses switched off, and anything that isn't a local file is refused.

**Show my music on Discord** is off until you turn it on. While it is on, Lunar Wall gives the title, artist and timing of what is playing to the Discord app on your PC. Discord then sends that to its servers and shows it to the people who can see your profile, under Discord's own privacy policy. Windows doesn't say whether something is a song, so short browser videos can be shown too. Nothing is shown while paused, or for livestreams and anything longer than 15 minutes. Covers are not shared. Turning it off removes it from your profile.

If you click a link on the About page, your normal browser opens that website, and that site's own privacy policy applies. If you click a song in one of your lists, your browser opens a YouTube search for its title and artist. Windows and WebView2 are Microsoft products with their own diagnostic settings, which you control in Windows under **Settings > Privacy & security**.

## Deleting your data

Turn off **Start with Windows**, choose **Exit** from the tray icon, then delete the app's folder and `%LOCALAPPDATA%\LunarWall`. If you used the installer, uninstall it from Windows Settings, which asks whether to delete your settings too. Your own videos and pictures are never changed or deleted.

## Children

Lunar Wall collects no personal information from anyone, including children.

## Changes and contact

Changes are published in this file with a new date. For questions, open an issue at https://github.com/NEKORINA91/LunarWall/issues. Please report security problems privately, as described in [SECURITY.md](SECURITY.md).
