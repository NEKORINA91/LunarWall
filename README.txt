LUNAR WALL 0.2

START
1. Right-click the zip > Properties > tick Unblock (if shown) > OK. Then extract it.
2. Put the LunarWall folder where it can stay, for example C:\Apps\LunarWall. Keep all its files together.
3. Run LunarWall.exe. A crescent moon icon appears near the clock (maybe under the ^ arrow).
   Left-click it for settings, right-click it for quick changes.
   Windows may warn that the publisher is unknown, because the app isn't signed.

GOOD TO KNOW
- Ctrl+Alt+F9 freezes or unfreezes the wallpaper.
- Trimming, cropping and color changes never alter your video file.
- Double-click most sliders to reset them.
- Lunar Wall itself never goes online.
- Settings and log.txt are in %LOCALAPPDATA%\LunarWall

REMOVE IT
Turn off "Start with Windows", choose Exit, then delete this folder and %LOCALAPPDATA%\LunarWall.

CHANGE THE CODE
web\scenes.js     the painted scenes
web\weather.js    rain, snow, fog and the rest
web\enhance.js    photo, GIF and video enhancing
web\wallpaper.js  clock, calendar, video
web\settings.*    the settings window
src\LunarWall.cs  the Windows part. Run rebuild.bat after editing this one.

THIRD-PARTY PARTS
Microsoft WebView2 libraries (Microsoft license).
Fonts under the SIL Open Font License: Shippori Mincho, Zen Kaku Gothic New, Chakra Petch, Unica One, Nunito.
