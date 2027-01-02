# Macam Mac

A macOS Tahoe style desktop for Windows 11, with 37 Mac style apps, built on [Windhawk](https://windhawk.net).

![Macam Mac on a laptop](screenshots/hero.jpg)

## Install

**The easy way**

1. [Download the ZIP](https://github.com/imammuttaqin5213-debug/macam-mac/archive/refs/heads/main.zip) and open it.
2. Double-click **Install.cmd**. If Windows shows "Windows protected your PC", that is because the file is not signed: click **More info**, then **Run anyway**.
3. Click **Yes** when Windows asks for permission, then wait a few minutes. The desktop restarts by itself when it is done.

**Or with one line** in PowerShell:

```powershell
irm https://raw.githubusercontent.com/imammuttaqin5213-debug/macam-mac/main/install.ps1 | iex
```

The installer gets [Windhawk](https://windhawk.net) from winget if you don't have it, builds everything on your PC and installs it. Run it again to update; your settings stay. The genie animation and the translucent windows need [Python](https://www.python.org/downloads/); without it the installer skips just those two.

To remove everything, double-click **Uninstall.cmd**, or run:

```powershell
irm https://raw.githubusercontent.com/imammuttaqin5213-debug/macam-mac/main/uninstall.ps1 | iex
```

### Cara pasang (Bahasa Indonesia)

1. [Unduh ZIP](https://github.com/imammuttaqin5213-debug/macam-mac/archive/refs/heads/main.zip), lalu buka.
2. Klik dua kali **Install.cmd**. Kalau muncul "Windows protected your PC", klik **More info**, lalu **Run anyway**.
3. Klik **Yes**, lalu tunggu beberapa menit sampai desktop muncul lagi.

Untuk menghapus, klik dua kali **Uninstall.cmd**.

## Features

- Dock, menu bar, Dynamic Island, Control Center, Spotlight, Launchpad, desktop clock and widgets.
- Make your own widgets: 26 kinds in up to 8 sizes (square, wide, tall, circle, capsule). Click + in the menu bar, or open System Settings > Widgets. Each widget has its own color, brightness, transparency, blur, corners, shape, font, scale and times to show. Widgets keep their place on the screen they are on and stay inside its work area, also with two monitors or a changed resolution. Drag a widget near a screen edge or another widget and it snaps to it. Right-click > Reset Position, or double-click a widget, puts it back in its first place. Control Center, Spotlight and the other panels can be dragged while they are open.
- Four looks to choose from in System Settings > Appearance: Golden Gate, Tahoe, Sequoia and Leopard. The dock, menu bar, menus, Control Center, Spotlight, app windows and the boxes of Windows all follow it, together with light or dark and the Default, Dark, Clear or Tinted style. The Dock icons keep their own colors in every style, and two sliders in Transparency & Effects set how clear the widgets and Spotlight are.
- 37 apps that work with the real PC: your files, processes, disks, fonts, printers, sound devices and settings.
- From macOS 27, in every look: a Siri app with your conversations, Safari with vertical tabs and tab groups by topic, and Shortcuts, where one sentence becomes a shortcut or an automation. Screen recordings take the sound of the PC along, QuickTime Player writes subtitles, Photos extends a picture, and Calendar and Reminders understand a plain sentence.
- Safari has a start page you can arrange, profiles, private windows, a reader, tab overview, a tracker report and its own settings. Every website gets its real logo, also when you add one yourself with Edit > "Add Favorite…". Pages scale with the window, so words stay sharp and fit in a small one. Search suggestions send what you type to the search engine (switch: Settings > Search); looking up a logo sends only the name of the website to Google or DuckDuckGo. History keeps revisits, in-page moves and changed titles up to date, shows each address once with its newest visit first, and the address bar suggests from Google, DuckDuckGo, Bing and Ecosia.
- Siri keeps your chats in a grid or a list, takes photos and files, and lets you mark a part of the screen to ask about it. It shows sources when Google Search helped.
- Window buttons are clear glass drops with an effect, in every app and every look.
- Only in the Golden Gate look: the battery number inside its icon, music and timers in the menu bar, menu bar icons that hide behind an arrow, and Spotlight as "Search or Ask", with your apps, recent files, actions and copied text (Ctrl+1 to Ctrl+4). Click the desktop search field and its apps, files, actions and copied text show at once; type to look through apps and files (recent ones and those in Desktop, Documents and Downloads). Spotlight keeps its shape when clicked or moved, and stays inside the work area of the screen it is on.
- Weather follows the location of the PC it runs on, and Clock follows its time zone.
- Music shows covers everywhere. Full songs play on its own page, with YouTube Music, adverts included, as the source of the sound.
- Face ID opens App Lock with the webcam. Its recognition model is a 261 MB download during installation. The face data stays on the PC. A webcam sees no depth, so a good photo, or a close lookalike, can fool it: it is a convenience, not strong security. The Windows sign-in keeps its password. Once a face is taught, the desktop is locked too after signing in, unlocking or waking up: only the face or the App Lock password opens it. Shortcuts, the Windows key, Alt+Tab and Task Manager's keys do nothing until then, and every screen is covered. Forgot the password? Start Windows in Safe Mode and delete `%APPDATA%\Macam Mac\faces.dat`. It is not meant to stop an administrator who knows their way around.
- Open and upload dialogs show Finder.
- The boxes that Windows shows itself (volume, quick settings, notifications, menus) take the colours of the widgets and change with them. The emoji and clipboard panel keeps its own look.
- App Lock, window buttons on the left, the genie animation and translucent windows.
- Every window that is made smaller goes to the middle of the screen as a rectangle of 960 x 640 points and keeps your own size when it already lies down. With the mod Rounder Windows all four corners are as round as in macOS; menus keep their small ones.
- Notifications of Windows come as the logo of their app: it rises from behind the Dock, hops with a red glow and a badge, and shows the message on a glass card. Click it to open the app.

![The desktop with Photos and Music](screenshots/desktop-apps.png)

## The desktop

![Menu bar, Dynamic Island, clock, Spotlight, widgets, Control Center and Dock](screenshots/desktop.png)

![The Dock](screenshots/dock.png)

| | | |
|---|---|---|
| ![Control Center and the menu bar](screenshots/control-center.png) | ![Spotlight](screenshots/spotlight.png) | ![Clock and widgets](screenshots/widgets.png) |
| Control Center and the menu bar | Spotlight | Clock and widgets |
| ![Calendar panel](screenshots/calendar-panel.png) | ![Volume, in the colours of the widgets](screenshots/volume.png) | ![Face ID setup, out of the Dynamic Island](screenshots/face-id-setup.png) |
| Calendar panel | Volume, in the colours of the widgets | Face ID setup, out of the Dynamic Island |

## The 37 apps

| | | |
|---|---|---|
| ![Finder](screenshots/finder.png) | ![System Settings](screenshots/settings-appearance.png) | ![Calculator](screenshots/calculator.png) |
| Finder | System Settings | Calculator |
| ![Calendar](screenshots/calendar-month.png) | ![Clock](screenshots/clock-world.png) | ![Reminders](screenshots/reminders.png) |
| Calendar | Clock | Reminders |
| ![Notes](screenshots/notes.png) | ![Activity Monitor](screenshots/activity-monitor.png) | ![Weather](screenshots/weather.png) |
| Notes | Activity Monitor | Weather |
| ![Photos](screenshots/photos.png) | ![Music](screenshots/music.png) | ![Journal](screenshots/journal.png) |
| Photos | Music | Journal |
| ![Freeform](screenshots/freeform.png) | ![Preview](screenshots/preview.png) | ![QuickTime Player](screenshots/quicktime-player.png) |
| Freeform | Preview | QuickTime Player |
| ![Photo Booth](screenshots/photo-booth.png) | ![Image Capture](screenshots/image-capture.png) | ![Voice Memos](screenshots/voice-memos.png) |
| Photo Booth | Image Capture | Voice Memos |
| ![TextEdit](screenshots/textedit.png) | ![Stickies](screenshots/stickies.png) | ![Contacts](screenshots/contacts.png) |
| TextEdit | Stickies | Contacts |
| ![Chess](screenshots/chess.png) | ![Grapher](screenshots/grapher.png) | ![Digital Color Meter](screenshots/digital-color-meter.png) |
| Chess | Grapher | Digital Color Meter |
| ![ColorSync Utility](screenshots/colorsync-utility.png) | ![Font Book](screenshots/font-book.png) | ![Audio MIDI Setup](screenshots/audio-midi-setup.png) |
| ColorSync Utility | Font Book | Audio MIDI Setup |
| ![Disk Utility](screenshots/disk-utility.png) | ![System Information](screenshots/system-information.png) | ![Console](screenshots/console.png) |
| Disk Utility | System Information | Console |
| ![Script Editor](screenshots/script-editor.png) | ![Print Center](screenshots/print-center.png) | ![Screenshot](screenshots/screenshot.png) |
| Script Editor | Print Center | Screenshot |
| ![Face ID](screenshots/face-id.png) | ![Siri](screenshots/siri.png) | ![Safari](screenshots/safari.png) |
| Face ID | Siri | Safari |
| ![Shortcuts](screenshots/shortcuts.png) |   |   |
| Shortcuts |   |   |

## More pictures

| | | |
|---|---|---|
| ![Desktop and Dock settings](screenshots/settings-dock.png) | ![Dynamic Island settings](screenshots/settings-dynamic-island.png) | ![Control Center settings](screenshots/settings-control-center.png) |
| Desktop and Dock settings | Dynamic Island settings | Control Center settings |
| ![Spotlight settings](screenshots/settings-spotlight.png) | ![Transparency and effects](screenshots/settings-effects.png) | ![Weather map](screenshots/weather-map.png) |
| Spotlight settings | Transparency and effects | Weather map |
| ![One photo](screenshots/photos-one.png) | ![Music songs](screenshots/music-songs.png) | ![Scientific calculator](screenshots/calculator-scientific.png) |
| One photo | Music songs | Scientific calculator |
| ![Timers](screenshots/clock-timers.png) | ![Calendar week](screenshots/calendar-week.png) | ![Reminders in columns](screenshots/reminders-columns.png) |
| Timers | Calendar week | Reminders in columns |
| ![Finder as a list](screenshots/finder-list.png) | ![3D graph](screenshots/grapher-3d.png) |   |
| Finder as a list | 3D graph |   |
| ![Widgets settings](screenshots/settings-widgets.png) | ![Add Widget](screenshots/widget-gallery.png) | ![The look of one widget](screenshots/widget-editor.png) |
| Widgets settings | Add Widget | The look of one widget |

The pictures show the light theme. The app pictures come from each app's self-check (`--shots`) with sample data. Names of the PC, its Wi-Fi and its programs are replaced in the desktop, Finder, Activity Monitor and System Information pictures; the app windows and the laptop are composed into the first two pictures, and the video frame into the QuickTime picture. The photographs are CC0 (Unsplash, through [Wikimedia Commons](https://commons.wikimedia.org/)).

## Privacy

Weather asks Windows for the location. It rounds the coordinates to two decimals and sends them to [Open-Meteo](https://open-meteo.com) for the forecast and to [BigDataCloud](https://www.bigdatacloud.com) for the name of the place. If you refuse location access, it shows the city of your time zone.

Siri uses Google Gemini and works only with your own key. Google then receives what you ask, the files and the part of the screen you give it, the page you ask about in Safari, and the sentences you write for shortcuts and Safari extensions. Notify Me in Safari sends the text of the page you let it watch. The logos on Safari's start page come from the sites themselves, not from a logo service. Suggested file names and subtitles are made on the PC. Copied text in Spotlight stays in memory only, and what a password manager marks as private is left out.

## What is here

| Folder | What it holds |
|---|---|
| `mods/macos-tahoe-dock.wh.cpp` | The Windhawk mod: Liquid Glass dock, menu bar, notch, Control Center, Spotlight, desktop clock and widgets. Also sent to [windhawk-mods#8465](https://github.com/ramensoftware/windhawk-mods/pull/8465). |
| `apps/` | The 37 WPF apps. |
| `mods/finder-file-picker.wh.cpp` | The Windhawk mod that shows Finder in open and upload dialogs. |
| `mods/rounder-windows.wh.cpp` | The Windhawk mod for the large round corners. The installer leaves it out, because it works inside `dwm.exe`: paste it into Windhawk as a new mod and add `dwm.exe` to the process inclusion list in the advanced settings. Close Chrome first and open it again afterwards. |
| `mods/popup-colors.ps1` | The widget colours for the boxes of Windows, used with two styler mods by m417z from the Windhawk catalog. |
| `mods/third-party/` | Changes to two catalog mods, MacOS Minimize Animation and Translucent Windows, and the scripts that apply them to the newest official source. |
| `voice/` | The dock's voice helper (speech to text, then a command or an answer). |
| `icons/`, `sounds/` | The scripts that draw the icons and make the sounds, with their output. |
| `install/` | The install scripts used on the author's PC. |

## Build the apps

```powershell
.\apps\build.ps1
```

It uses the C# compiler that comes with Windows (.NET Framework 4.8). For Music and Safari it also downloads Microsoft's WebView2 library, a fixed version from nuget.org, and checks it. The apps go to `apps\out`. Each app checks itself with `--shots=<folder>`: it saves pictures of its screens there and prints `errors 0` when every check passes.

## The two catalog mods

The copies get their own ids (`local@macos-minimize-animation-macam`, `local@translucent-windows-macam`), so a catalog update never replaces them. To take a new official version:

```powershell
.\mods\third-party\perbarui.ps1
```

It downloads both official sources, applies `tambalan.py`, builds for 64-bit and 32-bit apps and installs them (it asks for administrator permission). If a new version moved a spot the changes need, it stops and installs nothing.

The changes:

- **MacOS Minimize Animation:** windows marked `MacamMacApp` get the genie although they draw their own title bar, and the dock mod's window buttons show in the animated picture. See-through parts no longer turn black while a window opens or closes.
- **Translucent Windows:** in Light mode the blur gets a pale blend, so dark text stays readable, and it changes with the theme.

## Siri's key and the voice helper

Siri, Shortcuts and Safari read a Gemini API key from the first line of `%APPDATA%\Macam Mac\gemini-key.txt`. `voice/dock_voice.py` reads it from `voice/gemini-key.txt`. Neither file is in this repository; put your own key there.

Subtitles need `voice/captions.py` in `%APPDATA%\Macam Mac\voice`, with a Python environment `.venv` beside it that has `faster-whisper`, `av` and `numpy`. Screen recordings need [ffmpeg](https://ffmpeg.org) (`winget install Gyan.FFmpeg`).

## License

GPL-3.0 for this repository's own code. The WebView2 library is by Microsoft (BSD licence) and is downloaded, not included. MacOS Minimize Animation is MIT; Translucent Windows keeps its author's terms. The two styler mods are GPL-3.0 by m417z and are downloaded from the official catalog.
