# Macam Mac

A macOS Tahoe style desktop for Windows 11, built on [Windhawk](https://windhawk.net).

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
