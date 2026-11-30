# Notice of changes

This project is based on
[ayufan/steam-deck-tools](https://github.com/ayufan/steam-deck-tools),
commit [`deee7fa`](https://github.com/ayufan/steam-deck-tools/commit/deee7fa887c2864ee3b54eba2c32b2f58b547349)
(June 2025), © Kamil Trzciński, licensed under CC BY-NC-SA 4.0.

As required by the license, this file lists the changes made to the original work.

## Structure

- The four stand-alone tray applications (**Power Control**, **Performance
  Overlay**, **Fan Control**, **Steam Controller**) were turned into class
  libraries and are hosted by one new application, `SteamDeckToolsMenu`
  (`src/SteamDeckToolsMenu`).
- The new host provides a SteamOS-style side bar (Quick Access menu) with one
  page per tool. Each tool can be enabled or disabled at runtime.
- Each tool exposes its options through a new interface, `IToolModule`
  (`src/CommonHelpers/Modules`), implemented by:
  - `PowerControl/PowerControlModule.cs` (replaces `Controller.cs` and `Program.cs`)
  - `PerformanceOverlay/PerformanceOverlayModule.cs` (replaces `Controller.cs` and `Program.cs`)
  - `FanControl/FanControlModule.cs` (replaces `FanControlForm*` and `Program.cs`)
  - `SteamController/SteamControllerModule.cs` (replaces `Controller.cs` and `Program.cs`;
    the Steam setup dialog and the advanced settings window are kept)
- The `Updater` project, NSIS installer scripts and documentation site were not taken over.

## Behaviour

- **Single process.** `CommonHelpers.Instance` got a hosted mode
  (`Instance.IsHosted`): per-tool single-instance mutexes are skipped and fatal
  errors raise `ModuleFatalException` (the host disables only the failing
  tool) instead of terminating the process.
- **Shared kernel drivers.** Fan Control and Performance Overlay used to toggle
  the kernel drivers independently in separate processes. They now request them
  through `Instance.RequestKernelDrivers(owner, enabled)`; the drivers stay
  loaded while at least one tool needs them.
- **Settings.** All tools store settings in one `SteamDeckToolsMenu.dll.ini`
  file, each in its own section (`[PowerControl]`, `[PerformanceOverlay]`,
  `[FanControl]`, `[SteamController]`, `[SteamControllerDebug]`, `[Host]`)
  instead of `[Settings]` in separate files.
- **RivaTuner auto-start.** New `CommonHelpers/RTSSLauncher.cs` starts RTSS
  when the overlay is enabled or an FPS limit is applied.
- **Steam Controller.** New `Context.InputSuspended`: while the side bar is
  open, the controller only drives the menu and no input reaches the game.
- **Power Control.** The RTSS-based on-screen menu, its keyboard shortcuts and
  the volume-key handling are replaced by the side bar. Menu entries
  (`Options/*`) and per-game profiles are unchanged.
- **Fan Control.** The property grid window is replaced by a status section in
  the side bar.
- **Privacy.** The auto-update check (`Instance.RunUpdater`) and Sentry.io
  crash reporting were removed. The `Sentry` and `Autoupdater.NET` packages are
  no longer referenced.
- **Logs** are written to `Documents\SteamDeckToolsMenu\Logs`.

## Platform

- Retargeted from .NET 6 to .NET 8 (`net8.0-windows`), with shared settings in
  `Directory.Build.props` / `Directory.Build.targets`.
- `Vlv0100.SetRampRate`: explicit `(short)` cast to keep the original
  `BitConverter.GetBytes` overload on .NET 8.
