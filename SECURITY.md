# Security policy

## Reporting a problem

**Please don't open a public issue for security problems.** Use the repository's **Security** tab and choose **Report a vulnerability**. If that button isn't there, open an issue that only asks for a private way to get in touch, without the details.

Only the latest version gets security fixes.

## How Lunar Wall works

It is two parts. A small Windows program (`src/`) finds the layer between your wallpaper and your icons and places a window there. Inside that window, Microsoft WebView2 shows local pages from the `web/` folder. It doesn't change or inject code into other programs, install a driver or service, or ask for administrator rights.

## What it protects against

| Risk | What Lunar Wall does |
| --- | --- |
| The wallpaper going online | The web engine can't look up any internet address, and every request that isn't a local file is refused |
| A page being swapped for another | The web engine may only open the app's own two pages. Pop-ups and downloads are refused |
| Unwanted access | Camera, microphone, location and all other web permissions are always denied |
| A tampered settings file | Media must be on a local drive. Internet and network-share addresses are ignored |
| The page misusing the Windows part | It accepts a short fixed list of messages, only from the app's own pages. It can only open the fixed links and documents on the About page, and a YouTube search for a song already in your lists, which it names by number |
| A page opening programs | Shortcuts can only open files you picked yourself in Windows' file window. Pages can ask for a shortcut by its number, but can't supply or change its location |
| Song titles or tasks containing code | They are always shown as plain text |
| The Discord link | Off until you turn it on. It uses only the local channel of the Discord app on this PC, never an internet address, and sends only the title, artist and timing. It holds no Discord login or token |
| Crash reports | WebView2 is told not to send crash reports for this app to Microsoft |

## What it can't protect against

- **Harmful programs already on your PC.** Anything running as you can change this app's files, as with any app in a normal folder.
- **Harmful media files.** Videos and pictures are decoded by WebView2, so keep Windows and Edge updated and use files from places you trust.
- **Copies from elsewhere.** The app isn't code-signed. Get it only from this repository, or build it yourself with `rebuild.bat`.

## For contributors

- Never add anything that sends data off the PC without a clear opt-in and an update to `PRIVACY.md`.
- Keep user text out of `innerHTML`. Use `textContent`.
- Don't add new message types without checking what a hostile page could do with them.
