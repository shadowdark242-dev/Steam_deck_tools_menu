using CommonHelpers;
using CommonHelpers.Modules;
using ExternalHelpers;
using RTSSSharedMemoryNET;

namespace PerformanceOverlay
{
    /// <summary>
    /// Hosted version of the upstream Performance Overlay tray application.
    /// Renders sensor data through RivaTuner Statistics Server (RTSS),
    /// which is started automatically when the overlay is enabled.
    /// </summary>
    public sealed class PerformanceOverlayModule : ToolModuleBase
    {
        public const string Title_ = "Performance Overlay";
        public const string KernelDriversOwner = "Global\\PerformanceOverlay";
        public static readonly String TitleWithVersion = Title_ + " v" + Instance.ProductVersion;

        private static bool hotKeysRegistered;

        private readonly SharedData<OverlayModeSetting> sharedData = SharedData<OverlayModeSetting>.CreateNew();
        private readonly IReadOnlyList<ModuleOption> options;

        private RTSSSharedMemoryNET.OSD? osd;
        private System.Windows.Forms.Timer? osdTimer;
        private Sensors? sensors;

        public override string Id => "PerformanceOverlay";
        public override string Title => Title_;
        public override string Description => "FPS, frame time, CPU/GPU/RAM/battery overlay via RivaTuner.";
        public override string IconGlyph => ""; // Diagnostic / chart

        public override IReadOnlyList<ModuleOption> Options => options;

        public PerformanceOverlayModule()
        {
            options = new List<ModuleOption>()
            {
                new HeaderOption() { Label = "Overlay" },
                new ToggleOption()
                {
                    Label = "Show Overlay",
                    Description = "Shift+F11 toggles, Alt+Shift+F11 cycles the layout",
                    Get = () => Settings.Default.ShowOSD,
                    Set = (value) => Settings.Default.ShowOSD = value
                },
                new ChoiceOption()
                {
                    Label = "Overlay Level",
                    Style = ChoiceStyle.Slider,
                    Choices = () => Enum.GetNames<OverlayMode>(),
                    Get = () => Settings.Default.OSDMode.ToString(),
                    Set = (value) =>
                    {
                        Settings.Default.OSDMode = Enum.Parse<OverlayMode>(value);
                        Settings.Default.ShowOSD = true;
                    }
                },
                new ToggleOption()
                {
                    Label = "Full Overlay While Menu Is Open",
                    Description = "Temporarily shows all sensors while this side bar is visible",
                    Get = () => Settings.Default.EnableFullOnPowerControl,
                    Set = (value) => Settings.Default.EnableFullOnPowerControl = value
                },

                new HeaderOption() { Label = "Sensors" },
                new ToggleOption()
                {
                    Label = "Use Kernel Drivers",
                    Description = "Shows CPU power and fan data. Disable for games with anti-cheat",
                    Get = () => Instance.IsKernelDriversRequestedBy(KernelDriversOwner),
                    Set = (value) => SetKernelDrivers(value)
                },

                new HeaderOption() { Label = "RivaTuner Statistics Server" },
                new InfoOption()
                {
                    Label = "Status",
                    Value = () => RTSSStatus
                },
                new ActionOption()
                {
                    Label = "Start RivaTuner now",
                    ButtonText = "Start",
                    IsVisible = () => RTSSLauncher.IsInstalled && !RTSSLauncher.IsRunning,
                    Invoke = () => RTSSLauncher.EnsureRunning(true)
                },
                new ActionOption()
                {
                    Label = "RivaTuner is not installed",
                    ButtonText = "Download",
                    IsVisible = () => !RTSSLauncher.IsInstalled,
                    Invoke = () => Dependencies.OpenLink(Dependencies.RTSSURL)
                },
            };
        }

        private static string RTSSStatus
        {
            get
            {
                if (!RTSSLauncher.IsInstalled)
                    return "Not installed";
                try
                {
                    return "Running, v" + OSD.Version;
                }
                catch
                {
                    return RTSSLauncher.IsRunning ? "Starting…" : "Not running";
                }
            }
        }

        protected override void OnStart()
        {
            Dependencies.ValidateRTSSSharedMemoryNET(TitleWithVersion);

            SharedData_Update();
            Instance.Open(TitleWithVersion, Settings.Default.EnableKernelDrivers, KernelDriversOwner);

            sensors = new Sensors();

            osdTimer = new System.Windows.Forms.Timer();
            osdTimer.Tick += OsdTimer_Tick;
            osdTimer.Interval = 250;
            osdTimer.Enabled = true;

            RegisterHotKeys();

            Microsoft.Win32.SystemEvents.PowerModeChanged += SystemEvents_PowerModeChanged;
        }

        protected override void OnStop()
        {
            Microsoft.Win32.SystemEvents.PowerModeChanged -= SystemEvents_PowerModeChanged;

            osdTimer?.Stop();
            osdTimer?.Dispose();
            osdTimer = null;

            osdClose();

            using (sensors) { }
            sensors = null;

            Instance.RequestKernelDrivers(KernelDriversOwner, false);
        }

        private void RegisterHotKeys()
        {
            // Global hot keys cannot be unregistered individually,
            // so register them once and check the module state.
            if (hotKeysRegistered)
                return;
            hotKeysRegistered = true;

            if (Settings.Default.ShowOSDShortcut != "")
            {
                GlobalHotKey.RegisterHotKey(Settings.Default.ShowOSDShortcut, () =>
                {
                    if (IsRunning)
                        Settings.Default.ShowOSD = !Settings.Default.ShowOSD;
                });
            }

            if (Settings.Default.CycleOSDShortcut != "")
            {
                GlobalHotKey.RegisterHotKey(Settings.Default.CycleOSDShortcut, () =>
                {
                    if (!IsRunning)
                        return;

                    var values = Enum.GetValues<OverlayMode>().ToList();
                    int index = values.IndexOf(Settings.Default.OSDMode);
                    Settings.Default.OSDMode = values[(index + 1) % values.Count];
                    Settings.Default.ShowOSD = true;
                });
            }
        }

        private void SystemEvents_PowerModeChanged(object sender, Microsoft.Win32.PowerModeChangedEventArgs e)
        {
            if (e.Mode == Microsoft.Win32.PowerModes.Resume)
            {
                Instance.HardwareComputer.Reset();
            }
        }

        private bool AckAntiCheat()
        {
            return AntiCheatSettings.Default.AckAntiCheat(
                TitleWithVersion,
                "Usage of OSD Kernel Drivers might trigger anti-cheat protection in some games.",
                "Ensure that you set it to DISABLED when playing games with ANTI-CHEAT PROTECTION."
            );
        }

        private void SetKernelDrivers(bool value)
        {
            if (value && AckAntiCheat())
            {
                Instance.RequestKernelDrivers(KernelDriversOwner, true);
                Settings.Default.EnableKernelDrivers = true;
            }
            else
            {
                Instance.RequestKernelDrivers(KernelDriversOwner, false);
                Settings.Default.EnableKernelDrivers = false;
            }
        }

        /// <summary>
        /// Exchanges state with Power Control (and external tools) through shared memory.
        /// </summary>
        private void SharedData_Update()
        {
            if (sharedData.GetValue(out var value))
            {
                if (Enum.IsDefined<OverlayMode>(value.Desired))
                {
                    Settings.Default.OSDMode = (OverlayMode)value.Desired;
                    Settings.Default.ShowOSD = true;
                }

                if (Enum.IsDefined<OverlayEnabled>(value.DesiredEnabled))
                {
                    Settings.Default.ShowOSD = (OverlayEnabled)value.DesiredEnabled == OverlayEnabled.Yes;
                }

                if (Enum.IsDefined<KernelDriversLoaded>(value.DesiredKernelDriversLoaded))
                {
                    SetKernelDrivers((KernelDriversLoaded)value.DesiredKernelDriversLoaded == KernelDriversLoaded.Yes);
                }
            }

            sharedData.SetValue(new OverlayModeSetting()
            {
                Current = Settings.Default.OSDMode,
                CurrentEnabled = Settings.Default.ShowOSD ? OverlayEnabled.Yes : OverlayEnabled.No,
                KernelDriversLoaded = Instance.UseKernelDrivers ? KernelDriversLoaded.Yes : KernelDriversLoaded.No
            });
        }

        private void OsdTimer_Tick(object? sender, EventArgs e)
        {
            if (osdTimer is null || sensors is null)
                return;

            try
            {
                osdTimer.Enabled = false;
                SharedData_Update();
            }
            finally
            {
                osdTimer.Enabled = true;
            }

            if (!Settings.Default.ShowOSD)
            {
                osdTimer.Interval = 1000;
                osdReset();
                return;
            }

            // The overlay needs RTSS: start it when it is not running yet.
            RTSSLauncher.EnsureRunning();

            try
            {
                _ = OSD.Version;
            }
            catch
            {
                osdReset();
                return;
            }

            osdTimer.Interval = 250;

            sensors.Update();

            var osdMode = Settings.Default.OSDMode;

            // If the side bar is visible use temporarily full OSD
            if (Settings.Default.EnableFullOnPowerControl)
            {
                if (SharedData<PowerControlSetting>.GetExistingValue(out var value) && value.Current == PowerControlVisible.Yes)
                    osdMode = OverlayMode.Full;
            }

            var osdOverlay = Overlays.GetOSD(osdMode, sensors);

            try
            {
                // recreate OSD if not index 0
                if (OSDHelpers.OSDIndex("PerformanceOverlay") != 0)
                    osdClose();
                if (osd == null)
                    osd = new OSD("PerformanceOverlay");

                uint offset = 0;
                osdEmbedGraph(ref offset, ref osdOverlay, "[OBJ_FT_SMALL]", -8, -1, 1, 0, 50000.0f, EMBEDDED_OBJECT_GRAPH.FLAG_FRAMETIME);
                osdEmbedGraph(ref offset, ref osdOverlay, "[OBJ_FT_LARGE]", -32, -2, 1, 0, 50000.0f, EMBEDDED_OBJECT_GRAPH.FLAG_FRAMETIME);

                osd.Update(osdOverlay);
            }
            catch (SystemException)
            {
            }
        }

        private void osdReset()
        {
            try
            {
                if (osd != null)
                    osd.Update("");
            }
            catch (SystemException)
            {
            }
        }

        private void osdClose()
        {
            try
            {
                if (osd != null)
                    osd.Dispose();
                osd = null;
            }
            catch (SystemException)
            {
            }
        }

        private uint osdEmbedGraph(ref uint offset, ref String osdOverlay, String name, int dwWidth, int dwHeight, int dwMargin, float fltMin, float fltMax, EMBEDDED_OBJECT_GRAPH dwFlags)
        {
            if (osd is null)
                return 0;

            uint size = osd.EmbedGraph(offset, new float[0], 0, dwWidth, dwHeight, dwMargin, fltMin, fltMax, dwFlags);
            if (size > 0)
                osdOverlay = osdOverlay.Replace(name, "<OBJ=" + offset.ToString("X") + ">");
            offset += size;
            return size;
        }
    }
}
