using CommonHelpers;
using CommonHelpers.Modules;

namespace FanControl
{
    /// <summary>
    /// Hosted version of the upstream Fan Control application.
    /// Controls the Steam Deck fan through the embedded controller (VLV0100).
    /// The fan is always returned to the firmware (Default) curve on stop.
    /// </summary>
    public sealed class FanControlModule : ToolModuleBase
    {
        public const string KernelDriversOwner = "Global\\FanControlOnce";
        public static readonly String TitleWithVersion = "Steam Deck Fan Control v" + Instance.ProductVersion;

        private readonly SharedData<FanModeSetting> sharedData = SharedData<FanModeSetting>.CreateNew();
        private readonly IReadOnlyList<ModuleOption> options;

        private FanController? fanControl;
        private System.Windows.Forms.Timer? fanLoopTimer;

        public override string Id => "FanControl";
        public override string Title => "Fan Control";
        public override string Description => "Fan curves: Default, Silent, SteamOS and Max.";
        public override string IconGlyph => ""; // Frigid / fan-like glyph

        public override IReadOnlyList<ModuleOption> Options => options;

        public FanControlModule()
        {
            options = new List<ModuleOption>()
            {
                new HeaderOption() { Label = "Fan" },
                new ChoiceOption()
                {
                    Label = "Fan Mode",
                    Description = "Default uses the firmware curve, other modes are software controlled",
                    Style = ChoiceStyle.Selector,
                    Choices = () => Enum.GetNames<FanMode>(),
                    Get = () => fanControl?.Mode.ToString(),
                    Set = (value) => SetFanMode(Enum.Parse<FanMode>(value))
                },
                new ChoiceOption()
                {
                    Label = "Silent: 4000 RPM at",
                    Description = "Temperature at which the Silent curve reaches 4000 RPM",
                    Style = ChoiceStyle.Slider,
                    Choices = () => Enumerable.Range(70, 21).Select((t) => t + "°C").ToList(),
                    Get = () => Settings.Default.Silent4000RPMTemp + "°C",
                    Set = (value) =>
                    {
                        Settings.Default.Silent4000RPMTemp = int.Parse(value.TrimEnd('C', '°'));
                        RecreateController();
                    }
                },

                new HeaderOption() { Label = "Status" },
                new InfoOption()
                {
                    Label = "Fan Speed",
                    Value = () =>
                    {
                        if (fanControl is null)
                            return null;
                        if (fanControl.IsActive && fanControl.CurrentRPM.HasValue)
                            return String.Format("{0} RPM (target {1})", fanControl.CurrentRPM, fanControl.DesiredRPM);
                        return "Firmware controlled";
                    }
                },
                new InfoOption() { Label = "APU Power", Value = () => fanControl?.APUPower },
                new InfoOption() { Label = "CPU Temperature", Value = () => fanControl?.CPUTemperature },
                new InfoOption() { Label = "GPU Temperature", Value = () => fanControl?.GPUTemperature },
                new InfoOption() { Label = "SSD Temperature", Value = () => fanControl?.SSDTemperature },
                new InfoOption() { Label = "Battery Temperature", Value = () => fanControl?.BatteryTemperature },
                new InfoOption()
                {
                    Label = "Warning",
                    IsVisible = () => fanControl?.IsAnyInvalid() == true,
                    Value = () => "Some sensors are missing, fan runs at a safe speed"
                },
            };
        }

        protected override void OnStart()
        {
            Instance.Open(TitleWithVersion, true, KernelDriversOwner);

            fanControl = new FanController();
            SharedData_Update();

            fanLoopTimer = new System.Windows.Forms.Timer() { Interval = 250 };
            fanLoopTimer.Tick += FanLoopTimer_Tick;
            fanLoopTimer.Start();

            Microsoft.Win32.SystemEvents.PowerModeChanged += SystemEvents_PowerModeChanged;

            SetFanMode(Settings.Default.FanMode, AntiCheatSettings.Default.NotYet);
        }

        protected override void OnStop()
        {
            Microsoft.Win32.SystemEvents.PowerModeChanged -= SystemEvents_PowerModeChanged;

            fanLoopTimer?.Stop();
            fanLoopTimer?.Dispose();
            fanLoopTimer = null;

            // Always revert to the firmware curve when stopping
            fanControl?.SetMode(FanMode.Default);
            using (fanControl) { }
            fanControl = null;

            Instance.RequestKernelDrivers(KernelDriversOwner, false);
        }

        private void RecreateController()
        {
            if (fanControl is null)
                return;

            var mode = fanControl.Mode;
            fanControl = new FanController();
            fanControl.SetMode(mode);
        }

        private bool AckAntiCheat()
        {
            return AntiCheatSettings.Default.AckAntiCheat(
                TitleWithVersion,
                "Usage of SteamOS or Max Fan Curve might trigger anti-cheat protection in some games.",
                "Ensure that you USE DEFAULT FAN when playing games with ANTI-CHEAT PROTECTION.");
        }

        private void SetFanMode(FanMode mode, bool requireAck = true)
        {
            if (fanControl is null)
                return;

            if (mode != FanMode.Default && mode != fanControl.Mode)
            {
                if (requireAck && !AckAntiCheat())
                    return;
            }

            fanControl.SetMode(mode);
            Settings.Default.FanMode = mode;
        }

        private void SystemEvents_PowerModeChanged(object sender, Microsoft.Win32.PowerModeChangedEventArgs e)
        {
            // Restore fan mode on resume
            if (e.Mode == Microsoft.Win32.PowerModes.Resume && fanControl is not null)
            {
                Instance.HardwareComputer.Reset();
                fanControl.SetMode(fanControl.Mode);
            }
        }

        /// <summary>Exchanges fan mode with external tools through shared memory.</summary>
        private void SharedData_Update()
        {
            if (fanControl is null)
                return;

            if (sharedData.GetValue(out var value) && Enum.IsDefined<FanMode>(value.Desired))
            {
                SetFanMode((FanMode)value.Desired);
            }

            sharedData.SetValue(new FanModeSetting()
            {
                Current = fanControl.Mode,
                KernelDriversLoaded = Instance.UseKernelDrivers ? KernelDriversLoaded.Yes : KernelDriversLoaded.No
            });
        }

        private void FanLoopTimer_Tick(object? sender, EventArgs e)
        {
            if (fanControl is null || fanLoopTimer is null)
                return;

            try
            {
                fanLoopTimer.Enabled = false;
                SharedData_Update();
                fanControl.Update();
            }
            catch (Exception ex)
            {
                Log.TraceException("FanControl", "Update", ex);
            }
            finally
            {
                if (fanLoopTimer is not null)
                    fanLoopTimer.Enabled = true;
            }
        }
    }
}
