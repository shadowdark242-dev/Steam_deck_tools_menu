# Architecture

Steam Deck Tools Menu runs the four original Steam Deck Tools applications as
**modules inside one process** and shows them in one side bar.

```
src/
  CommonHelpers/        shared code from upstream + module contract (Modules/)
  ExternalHelpers/      native helpers (HID, RTSS, display, volume...)
  PowerControl/         module: TDP, clocks, display, profiles
  PerformanceOverlay/   module: RTSS overlay
  FanControl/           module: fan curves
  SteamController/      module: controller emulation
  SteamDeckToolsMenu/   WPF host application (side bar, tray, gamepad input)
```

## Module contract

Every tool implements `CommonHelpers.Modules.IToolModule` (most extend
`ToolModuleBase`):

| Member | Purpose |
|--------|---------|
| `Id`, `Title`, `Description`, `IconGlyph` | Identity and side bar icon (Segoe Fluent Icons glyph) |
| `Start()` / `Stop()` | Called on the UI thread when the user enables or disables the tool. `Stop()` must put the hardware back into a safe state |
| `Options` | The list of entries shown on the tool page |
| `OnPanelVisibilityChanged(bool)` | Lets a tool react to the menu being opened or closed |

Options are UI-agnostic descriptions (`Modules/ModuleOption.cs`):

| Option | Rendered as |
|--------|-------------|
| `HeaderOption` | Section title |
| `ToggleOption` | Switch |
| `ChoiceOption` with `ChoiceStyle.Slider` | Slider with stops (tick labels when there are 8 stops or fewer) |
| `ChoiceOption` with `ChoiceStyle.Selector` | `‹ value ›` selector |
| `ChoiceOption` with `ChoiceStyle.Toggle` / two-state values | Switch |
| `ActionOption` | Button |
| `InfoOption` | Read-only value |

The host polls the `Get`/`Value` delegates every 500 ms while the menu is
visible, so options do not need change notifications. An option is hidden when
its `IsVisible` returns `false` or when an `InfoOption` returns `null`.

## Host

- `App.cs`: single instance, module start-up, pages, Settings page, exit.
- `ModuleManager.cs`: starts and stops modules. A failing module is disabled
  alone, and the error is shown on its page.
- `Input/GamepadInput.cs`: reads the Steam Deck controller (HID `28DE:1205`)
  on a background thread. It produces the toggle (`···`) and navigation
  commands. While the menu is open it turns off "lizard" button emulation, so
  the D-pad does not also send arrow keys.
- `UI/SidebarWindow.cs`: top-most, **non-activating** window (`WS_EX_NOACTIVATE`),
  so the game keeps focus. It closes when the user taps outside.
- `UI/Rows.cs`: row controls (switch, slider, selector, button, info).
- `UI/TrayIcon.cs`: notification area icon.

## Communication between modules

The original applications talked to each other through named shared memory
(`SharedData<T>`): for example, the per-game profiles in Power Control can set
the fan mode, overlay level and controller profile. This still works unchanged
inside one process, and external tools can still use it.

## Adding an option

Add an entry to the `Options` list of the module, for example:

```csharp
new ToggleOption()
{
    Label = "My Feature",
    Description = "What it does",
    Get = () => Settings.Default.MyFeature,
    Set = (value) => Settings.Default.MyFeature = value
}
```

## Adding a tool

1. Create a class library in `src/`, reference `CommonHelpers`.
2. Implement `IToolModule` (extend `ToolModuleBase`).
3. Reference the project from `SteamDeckToolsMenu.csproj` and add the module to
   the list in `App.OnStartup`.
