using CommonHelpers;
using CommonHelpers.Modules;
using Microsoft.Win32;
using PowerControl.Helpers;
using PowerControl.Helpers.AMD;
using PowerControl.Menu;

namespace PowerControl
{
    /// <summary>
    /// Hosted version of the upstream Power Control tray application.
    /// The RTSS on-screen menu is replaced by the side bar of the host:
    /// every upstream menu entry is exposed as a <see cref="ModuleOption"/>.
    /// </summary>
    public sealed class PowerControlModule : ToolModuleBase
    {
        private const int MaxGPURetries = 3;
        // Reading hardware state (WMI brightness, display modes, ADL) is slow,
        // so do it rarely; values the user changes are shown immediately anyway.
        private const int RefreshIntervalMs = 3000;

        // Accessed lazily for the same reason as Options.
        private static MenuRoot rootMenu => MenuStack.Root;
        private IReadOnlyList<ModuleOption>? options;

        private ProfilesController? profilesController;
        private System.Windows.Forms.Timer? refreshTimer;
        private bool wasInternalDisplayConnected;
        private bool initialized;
        private bool panelVisible;

        public override string Id => "PowerControl";
        public override string Title => "Power Control";
        public override string Description => "TDP, GPU/CPU clocks, display, FPS limit and per-game profiles.";
        public override string IconGlyph => ""; // Lightning bolt

        // Built lazily: menu entries evaluate hardware support in their static
        // initializers, which must happen after GPU detection in OnStart().
        public override IReadOnlyList<ModuleOption> Options => options ??= BuildOptions();

        private List<ModuleOption> BuildOptions()
        {
            return new List<ModuleOption>()
            {
                new HeaderOption() { Label = "Game Profile" },
                FromMenu(PowerControl.Options.Profiles.Instance, "Per-game profile of the foreground game", ChoiceStyle.Selector),

                new HeaderOption() { Label = "Screen & Sound" },
                FromMenu(PowerControl.Options.Brightness.Instance, null, ChoiceStyle.Slider),
                FromMenu(PowerControl.Options.Volume.Instance, null, ChoiceStyle.Slider),

                new HeaderOption() { Label = "Display" },
                FromMenu(PowerControl.Options.Resolution.Instance, null, ChoiceStyle.Selector),
                FromMenu(PowerControl.Options.RefreshRate.Instance, null, ChoiceStyle.Slider),
                FromMenu(PowerControl.Options.FPSLimit.Instance, "Uses RivaTuner Statistics Server", ChoiceStyle.Slider),
                FromMenu(PowerControl.Options.GPUScalingItem.Instance, null, ChoiceStyle.Selector),
#if DEBUG
                FromMenu(PowerControl.Options.Sharpening.Instance, null, ChoiceStyle.Selector),
#endif
                FromMenu(PowerControl.Options.GPUColors.Instance, null, ChoiceStyle.Selector),

                new HeaderOption() { Label = "Performance" },
                FromMenu(PowerControl.Options.TDP.Instance, "Thermal Power (TDP) Limit", ChoiceStyle.Slider),
                FromMenu(PowerControl.Options.GPUFrequency.Instance, "Fixed GPU clock", ChoiceStyle.Slider),
                FromMenu(PowerControl.Options.CPUFrequency.Instance, "Maximum CPU clock", ChoiceStyle.Slider),
                FromMenu(PowerControl.Options.SMT.Instance, "Simultaneous multithreading for the foreground game", ChoiceStyle.Toggle),

                new HeaderOption() { Label = "Battery" },
                FromMenu(PowerControl.Options.BatteryChargeLimit.Instance, null, ChoiceStyle.Slider),

                new HeaderOption() { Label = "Maintenance" },
                new ActionOption()
                {
                    Label = "Reset settings to defaults",
                    ButtonText = "Reset",
                    Invoke = () => rootMenu.Reset()
                },
                new ActionOption()
                {
                    Label = "Reset display resolution",
                    ButtonText = "Reset",
                    Invoke = () => DisplayResolutionController.ResetCurrentResolution()
                },
                new ActionOption()
                {
                    Label = "Open game profiles folder",
                    ButtonText = "Open",
                    Invoke = () => Dependencies.OpenLink(Helper.ProfileSettings.UserProfilesPath)
                },
            };
        }

        /// <summary>Maps an upstream menu entry onto the host option model.</summary>
        private static ChoiceOption FromMenu(MenuItemWithOptions item, string? description, ChoiceStyle style)
        {
            return new ChoiceOption()
            {
                Label = item.Name,
                Description = description,
                Style = style,
                IsVisible = () => item.Visible && item.Options.Count > 0,
                Choices = () => item.Options.ToList(),
                Get = () => item.SelectedOption ?? item.ActiveOption,
                Set = (value) => item.Set(value, false, true),
                Hint = () =>
                {
                    if (item.SelectedOption is not null && item.SelectedOption != item.ActiveOption)
                        return "applying…";
                    if (item.ProfileOption is not null)
                    {
                        var current = item.SelectedOption ?? item.ActiveOption;
                        return item.ProfileOption == current ? "profile" : "profile: " + item.ProfileOption;
                    }
                    return null;
                }
            };
        }

        protected override void OnStart()
        {
            DetectGPU();

            if (!initialized)
            {
                rootMenu.Init();
                initialized = true;
            }

            rootMenu.Visible = false;
            rootMenu.Update();

            profilesController = new ProfilesController();

            refreshTimer = new System.Windows.Forms.Timer() { Interval = RefreshIntervalMs };
            refreshTimer.Tick += delegate
            {
                if (panelVisible)
                    rootMenu.Update();
            };
            refreshTimer.Start();

            wasInternalDisplayConnected = ExternalHelpers.DisplayConfig.IsInternalConnected.GetValueOrDefault(false);
            SystemEvents.DisplaySettingsChanged += SystemEvents_DisplaySettingsChanged;
        }

        protected override void OnStop()
        {
            SystemEvents.DisplaySettingsChanged -= SystemEvents_DisplaySettingsChanged;

            refreshTimer?.Stop();
            refreshTimer?.Dispose();
            refreshTimer = null;

            using (profilesController) { }
            profilesController = null;

            panelVisible = false;
        }

        public override void OnPanelVisibilityChanged(bool visible)
        {
            panelVisible = visible && IsRunning;
            rootMenu.Visible = panelVisible;
            if (panelVisible)
                rootMenu.Update();
        }

        private static void DetectGPU()
        {
            for (int i = 0; !VangoghGPU.IsSupported && i < MaxGPURetries; i++)
            {
                var status = Instance.WithGlobalMutex(1000, () => VangoghGPU.Detect());
                if (status != VangoghGPU.DetectionStatus.Retryable)
                    break;

                Thread.Sleep(300);
            }
        }

        private void SystemEvents_DisplaySettingsChanged(object? sender, EventArgs e)
        {
            var isInternalDisplayConnected = ExternalHelpers.DisplayConfig.IsInternalConnected.GetValueOrDefault(false);
            if (wasInternalDisplayConnected == isInternalDisplayConnected)
                return;

            Log.TraceLine("SystemEvents_DisplaySettingsChanged: wasConnected={0}, isConnected={1}",
                wasInternalDisplayConnected, isInternalDisplayConnected);

            wasInternalDisplayConnected = isInternalDisplayConnected;
            System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
                new Action(() =>
                {
                    PowerControl.Options.RefreshRate.Instance?.Reset();
                    PowerControl.Options.FPSLimit.Instance?.Reset();

                    rootMenu.Update();
                })
            );
        }
    }
}
