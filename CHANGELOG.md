# Changelog

## 0.1.2 - 2026-11-30

- D-pad left moves to the tool icons like in SteamOS; up/down there switch tools,
  right or A returns to the options. Left/right still change sliders and selectors.
- Scroll the option list by dragging with touch or mouse, or with the mouse wheel.
- The menu re-asserts "always on top" while it is open, so Steam Big Picture or
  other top-most windows do not cover it.
- While the menu is open, keys produced by the controller (arrows, Enter, Escape
  from lizard mode or Steam's desktop layout) are blocked, so they no longer move
  the selection in Explorer, Steam or games. Shortcuts with Ctrl/Alt/Win, volume
  and media keys still work. Can be turned off in Settings → Menu.
- Warning (with a Setup button) when Steam reads the Steam Deck controller
  directly; Steam then reacts to buttons even while the menu is open.

## 0.1.1 - 2026-11-30

- Fixed slider labels moving and overlapping on every refresh.
- Long labels that do not fit under a slider are hidden; the value is shown above it.
- Section titles without visible options are hidden.
- Less work on the UI thread: hardware values are re-read every 3 s instead of 1 s,
  and a missing AMD display library is no longer retried (and logged) several times a second.

## 0.1.0 - 2026-11-30

- First version: Power Control, Performance Overlay, Fan Control and Steam
  Controller from Steam Deck Tools in one application.
- SteamOS-style side bar, opened with the `···` (Quick Access) button or `Alt+F11`.
- Each tool can be enabled or disabled at runtime.
- RivaTuner Statistics Server starts automatically when needed.
- .NET 8, no auto-updater and no crash telemetry.
- Selectable menu button: `···` (default), `···` hold, `···` + R1, back buttons,
  L4 + R4; selectable keyboard shortcut. Changes apply without restart.
- General settings: run on Windows startup, always on top, language
  (English/Russian), open settings folder.
