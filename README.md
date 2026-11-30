# Steam Deck Tools Menu

[![Latest release](https://img.shields.io/github/v/release/shadowdark242-dev/Steam_deck_tools_menu?include_prereleases&style=flat-square)](https://github.com/shadowdark242-dev/Steam_deck_tools_menu/releases/latest)
[![Build](https://img.shields.io/github/actions/workflow/status/shadowdark242-dev/Steam_deck_tools_menu/build.yml?style=flat-square)](https://github.com/shadowdark242-dev/Steam_deck_tools_menu/actions/workflows/build.yml)
[![License: CC BY-NC-SA 4.0](https://img.shields.io/badge/license-CC%20BY--NC--SA%204.0-lightgrey?style=flat-square)](LICENSE.md)

**All [Steam Deck Tools](https://github.com/ayufan/steam-deck-tools) in one app, with a
SteamOS-style Quick Access side bar for Windows on the Steam Deck.**

Press the **`···` (Quick Access)** button on the Steam Deck and a side bar slides in
from the right, like in SteamOS. Each icon on the left is one tool. Its options are
listed on the right. Every tool can be switched on or off on its own.

<p>
  <img src="docs/images/en_fan.png" width="32%" alt="Fan Control page"/>
  <img src="docs/images/ru_power.png" width="32%" alt="Power Control page (Russian)"/>
  <img src="docs/images/ru_settings.png" width="32%" alt="Settings page (Russian)"/>
</p>

*Design preview at 1280×800, rendered from the layout values in the code. Real screenshots
from a Steam Deck will replace them.*

> **Status: early preview (v0.1.0).** The first release has been built, but not yet
> tested widely on real hardware. Please report problems in
> [Issues](https://github.com/shadowdark242-dev/Steam_deck_tools_menu/issues).

> **This software is provided on a best-effort basis.** It changes TDP, clocks and fan
> speed through kernel-level access. Read [Risks and anti-cheat](#risks-and-anti-cheat)
> before you use it.

## Tools

| Icon | Tool | What it does |
|------|------|--------------|
| ⚡ | **Power Control** | TDP limit, GPU and CPU clocks, SMT, brightness, volume, resolution, refresh rate, FPS limit, GPU scaling, colors, battery charge limit, per-game profiles |
| 📈 | **Performance Overlay** | FPS, frame time graph, CPU/GPU/RAM/battery overlay through RivaTuner, with 6 levels from FPS only to Full |
| ❄ | **Fan Control** | Fan curves: Default (firmware), Silent, SteamOS, Max. Shows live temperatures and RPM |
| 🎮 | **Steam Controller** | Use the built-in controls as Xbox 360 or DualShock 4 controller (ViGEmBus), or as mouse and keyboard on the desktop, with shortcuts |
| ⚙ | **Settings** | Windows startup, always on top, language (English/Russian), settings folder, menu buttons, tools on/off, RivaTuner auto-start |

**RivaTuner Statistics Server** is started automatically when the overlay is on or an
FPS limit is set. You can turn this off in Settings.

## Controls

| Input | Action |
|-------|--------|
| `···` (Quick Access), short press | Open or close the menu (default, can be changed) |
| `Alt+F11` | Open or close the menu from the keyboard (default, can be changed) |
| D-pad up/down, left stick | Move between options (or between tools when the tool icons are focused) |
| D-pad left/right | Change the value of a slider or selector |
| D-pad left (on other options) | Move to the tool icons on the left, like in SteamOS; right or `A` goes back |
| `A` | Toggle or select |
| `B` | Close the menu |
| `L1` / `R1` | Previous / next tool |
| Touch screen or mouse | Tap any option, drag sliders, drag the list or use the mouse wheel to scroll, tap outside the menu to close it |
| `Shift+F11` / `Alt+Shift+F11` | Show/hide the overlay, cycle the overlay level |

### Changing the menu button

In **Settings → Menu** you can choose:

- **Open With Controller**: `···` press (default), `···` hold, `···` + `R1`, back
  buttons `L4`, `R4`, `L5`, `R5`, `L4` + `R4` together, or disabled.
- **Keyboard Shortcut**: `Alt+F11` (default), `Ctrl+Alt+S`, `Ctrl+Alt+M`,
  `Ctrl+Shift+F12`, `Ctrl+Alt+Home`, `Win+Alt+M`, or disabled. A custom shortcut can
  be set with `ToggleHotKey` in the `[Host]` section of the settings file.

Changes apply immediately.

### Steam Big Picture also uses the `···` button

If Steam reads the Steam Deck controller directly (Steam Input), Steam Big Picture
opens **its own** Quick Access menu on `···` at the same time as this menu, and both
react to the buttons. Steam reads the controller itself, so another application
cannot take the button away from it. Use one of these:

1. **Recommended:** open **Steam Controller → Configure Steam integration** and choose
   *Use X360/DS4 Controller with Steam*. Steam then sees only the virtual Xbox 360 /
   DualShock 4 controller, which has no `···` button, so only this menu opens. The
   Steam button still opens Steam (it is sent as the Xbox Guide button).
   - This closes Steam once to change its configuration.
   - Per-game Steam Input layouts are not used; games get a standard controller.
   - Keep the **Steam Controller** tool enabled.
2. Keep Steam Input and choose another button in **Settings → Menu → Open With
   Controller**, for example `L4` + `R4` or a single back button, which Steam does not
   use by default.

The menu shows a warning in **Settings → Menu** when Steam reads the controller directly.

### General settings

In **Settings → General**:

- **Run On Windows Startup**
- **Always On Top**: the menu stays above all windows and games (on by default)
- **Language**: English or Russian (Русский). The default follows the Windows language.
  A few dialogs inherited from the original tools (anti-cheat warning, Steam setup,
  advanced controller settings) are in English only.
- **Open settings folder**: opens the folder with `SteamDeckToolsMenu.dll.ini` and game profiles

While the menu is open, the controller input goes only to the menu, not to the game:

- controller emulation (X360/DS4/desktop) is paused;
- keys the controller produces (arrows, Enter, Escape) are blocked for other windows
  (**Settings → Menu → Block Other Input While Open**);
- **Steam** must not read the built-in controller directly, otherwise Steam Big Picture
  also reacts to the buttons. Open **Steam Controller → Configure Steam integration** and
  choose *Use X360/DS4 Controller with Steam*. The menu shows a warning when this is needed.
The menu never takes focus from the game, so the game is not minimized or paused.

## Requirements

- Steam Deck (LCD or OLED) running **Windows 10 or 11**
- [.NET Desktop Runtime 8.0 (x64)](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Microsoft Visual C++ Redistributable (x64)](https://aka.ms/vs/17/release/vc_redist.x64.exe)
- [ViGEmBus](https://github.com/ViGEm/ViGEmBus/releases), for the Steam Controller tool
- [RivaTuner Statistics Server](https://www.guru3d.com/files-details/rtss-rivatuner-statistics-server-download.html), for the overlay, the FPS limit and per-game profiles

## Install

1. Install the requirements above.
2. Download `SteamDeckToolsMenu-<version>.zip` from the
   [latest release](https://github.com/shadowdark242-dev/Steam_deck_tools_menu/releases/latest).
3. Unpack it to a folder of your choice, for example `C:\Tools\SteamDeckToolsMenu`.
4. Close the original Steam Deck Tools applications if you use them. The menu offers
   to close them on the first start.
5. Run `SteamDeckToolsMenu.exe`. It needs administrator rights.
6. Open the menu with `···`, go to **Settings** and turn on **Run On Windows Startup**.

## Settings and files

| What | Where |
|------|-------|
| All settings | `SteamDeckToolsMenu.dll.ini` next to the executable, one section per tool |
| Per-game profiles (Power Control) | `GameProfiles\` next to the executable |
| Logs | `Documents\SteamDeckToolsMenu\Logs` |

## Risks and anti-cheat

- TDP, GPU/CPU clock, fan control and the overlay kernel sensors need **kernel access**.
  Games with anti-cheat may kick or ban you when these are used. Use the defaults
  (Default fan, overlay kernel drivers off) when you play such games. The app warns
  before such features are used; you can turn the warnings off in Settings.
- The menu is a normal top-most window. It shows over games in **borderless/windowed**
  mode. Over **exclusive full-screen** games it may not be visible. Use borderless
  mode in that case. The overlay itself (RivaTuner) works in all modes.
- When the app exits or Fan Control is switched off, the fan always goes back to the
  firmware (Default) curve.

## Build from source

You need the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
git clone https://github.com/shadowdark242-dev/Steam_deck_tools_menu.git
cd Steam_deck_tools_menu
dotnet build SteamDeckToolsMenu.sln -c Release
```

The application is in `src/SteamDeckToolsMenu/bin/Release/net8.0-windows/win-x64/`.
The projects also build on Linux and macOS (for CI checks). The application itself
runs on Windows only.

### Making a release

Releases are built by GitHub Actions on Windows
([Build workflow](https://github.com/shadowdark242-dev/Steam_deck_tools_menu/actions/workflows/build.yml)):

- **Run workflow** with `release_tag` set (for example `v0.2.0`) builds the zip and
  publishes a GitHub release with that tag.
- **Run workflow** with an empty `release_tag` makes a test build; the zip is kept as a
  run artifact for 7 days.
- Pushing a `v*` tag or to `main` also starts a build.

Update [CHANGELOG.md](CHANGELOG.md) and the `VERSION` file before a release.

See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) for how the tools are hosted and how
to add options or a new tool.

## Credits

### Contributors

- **[@shadowdark242-dev](https://github.com/shadowdark242-dev)**: project author, idea and design
  of the combined menu, testing on Steam Deck

### Original project

This project is based on **[Steam Deck Tools](https://github.com/ayufan/steam-deck-tools)
by Kamil Trzciński (ayufan)**. All the hardware control code (TDP, clocks, fan curves,
sensors, controller emulation) is his work. Consider
[supporting the original author](https://github.com/ayufan/steam-deck-tools#help-this-project).

The list of changes to the original code is in [NOTICE.md](NOTICE.md).

Steam Deck Tools Menu is not affiliated with Valve, Steam, or any of their partners.

## License

[Creative Commons Attribution-NonCommercial-ShareAlike 4.0 (CC BY-NC-SA 4.0)](http://creativecommons.org/licenses/by-nc-sa/4.0/),
same as the original project. Free for personal, non-commercial use. See [LICENSE.md](LICENSE.md).
