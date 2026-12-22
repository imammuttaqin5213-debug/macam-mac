# Macam Mac

A macOS Tahoe style desktop for Windows 11, built on [Windhawk](https://windhawk.net).

![The desktop: menu bar, Dynamic Island, clock, Spotlight field, widgets and Control Center](screenshots/desktop.png)

## Install

1. Open **PowerShell** (press Start, type `powershell`, press Enter).
2. Paste this line and press Enter:

```powershell
irm https://raw.githubusercontent.com/imammuttaqin5213-debug/macam-mac/main/install.ps1 | iex
```

3. Click **Yes** when Windows asks for permission, then wait a few minutes. The desktop restarts by itself when it is done.

The installer gets [Windhawk](https://windhawk.net) from winget if you don't have it, builds the dock mod and the eight apps on your PC, and installs them. Run the same line again to update; your settings stay. The genie animation and the translucent windows need [Python](https://www.python.org/downloads/); without it the installer skips just those two.

To remove everything:

```powershell
irm https://raw.githubusercontent.com/imammuttaqin5213-debug/macam-mac/main/uninstall.ps1 | iex
```

**Cara pasang (Bahasa Indonesia):** buka PowerShell, tempel baris pertama di atas, tekan Enter, lalu klik **Yes**. Tunggu beberapa menit sampai desktop muncul lagi. Untuk menghapus, pakai baris kedua.

## Screenshots

| | |
|---|---|
| ![Dock with app names on hover](screenshots/dock.png) | ![Minimizing into the Dock with the genie](screenshots/genie-minimize.png) |
| Dock: app names on hover | Minimize into the Dock |
| ![Appearance in Dark mode](screenshots/settings-appearance.png) | ![Appearance in Light mode](screenshots/settings-appearance-light.png) |
| System Settings: Appearance, dark | Appearance, light |
| ![Desktop and Dock settings](screenshots/settings-dock.png) | ![Dynamic Island settings](screenshots/settings-dynamic-island.png) |
| Desktop and Dock | Dynamic Island |
| ![Control Center and menu bar settings](screenshots/settings-control-center.png) | ![Separate Spotlight and Siri switches](screenshots/settings-siri.png) |
| Control Center | Apple Intelligence and Siri: Spotlight and Siri switches |
| ![Spotlight settings](screenshots/settings-spotlight.png) | ![Transparency and effects](screenshots/settings-effects.png) |
| Spotlight | Transparency and effects |
| ![Wallpaper](screenshots/settings-wallpaper.png) | ![Activity Monitor](screenshots/activity-monitor.png) |
| Wallpaper | Activity Monitor |
| ![Calculator](screenshots/calculator.png) | ![Scientific calculator](screenshots/calculator-scientific.png) |
| Calculator | Scientific |
| ![Calendar month](screenshots/calendar-month.png) | ![Calendar week](screenshots/calendar-week.png) |
| Calendar: month | Week |
| ![World clock](screenshots/clock-world.png) | ![Timers](screenshots/clock-timers.png) |
| Clock: world clock | Timers |
| ![Reminders](screenshots/reminders.png) | ![Notes](screenshots/notes.png) |
| Reminders | Notes |

The app pictures come from each app's self-check (`--shots`), which shows sample data. The Wi-Fi name in the desktop pictures is pixelated.

## What is here

| Folder | What it holds |
|---|---|
| `mods/macos-tahoe-dock.wh.cpp` | The Windhawk mod: Liquid Glass dock, menu bar, notch, Control Center, Spotlight, desktop clock and widgets. Also sent to [windhawk-mods#8465](https://github.com/ramensoftware/windhawk-mods/pull/8465). |
| `apps/` | Eight WPF apps in the Mac style: Finder, System Settings, Calculator, Notes, Reminders, Calendar, Clock and Activity Monitor. |
| `mods/third-party/` | Changes to two catalog mods, MacOS Minimize Animation and Translucent Windows, and the scripts that apply them to the newest official source. |
| `voice/` | The dock's voice helper (speech to text, then a command or an answer). |
| `icons/`, `sounds/` | The scripts that draw the icons and make the sounds, with their output. |
| `install/` | The install scripts used on the author's PC. |

## Build the apps

```powershell
.\apps\build.ps1
```

It uses the C# compiler that comes with Windows (.NET Framework 4.8). The apps go to `apps\out`. Each app checks itself with `--shots=<folder>`: it saves pictures of its screens there and prints `errors 0` when every check passes.

## The two catalog mods

The copies get their own ids (`local@macos-minimize-animation-macam`, `local@translucent-windows-macam`), so a catalog update never replaces them. To take a new official version:

```powershell
.\mods\third-party\perbarui.ps1
```

It downloads both official sources, applies `tambalan.py`, builds for 64-bit and 32-bit apps and installs them (it asks for administrator permission). If a new version moved a spot the changes need, it stops and installs nothing.

The changes:

- **MacOS Minimize Animation:** windows marked `MacamMacApp` get the genie although they draw their own title bar, and the dock mod's window buttons show in the animated picture.
- **Translucent Windows:** in Light mode the blur gets a pale blend, so dark text stays readable, and it changes with the theme.

## Voice helper

`voice/dock_voice.py` reads a Gemini API key from `voice/gemini-key.txt`, which is not in this repository. Put your own key there.

## License

GPL-3.0 for this repository's own code. MacOS Minimize Animation is MIT; Translucent Windows keeps its author's terms.
