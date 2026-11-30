using CommonHelpers;
using CommonHelpers.Modules;
using ExternalHelpers;
using Microsoft.Win32;

namespace SteamController
{
    /// <summary>
    /// Hosted version of the upstream Steam Controller application.
    /// Emulates Xbox 360 / DualShock 4 controllers (ViGEmBus) and a desktop
    /// mouse/keyboard profile from the built-in Steam Deck controls.
    /// </summary>
    public sealed class SteamControllerModule : ToolModuleBase
    {
        public const String Title_ = "Steam Controller";
        public static readonly String TitleWithVersion = Title_ + " v" + Instance.ProductVersion;

        public const int ControllerDelayAfterResumeMs = 1000;

        private readonly IReadOnlyList<ModuleOption> options;
        private Context? context;
        private System.Windows.Forms.Timer? contextStateUpdate;

        /// <summary>Host notification callback: (message, isWarning).</summary>
        public Action<string, bool>? Notify { get; set; }

        public override string Id => "SteamController";
        public override string Title => Title_;
        public override string Description => "Desktop, X360 and DS4 controller emulation with shortcuts.";
        public override string IconGlyph => "\uE7FC"; // Game controller

        public override IReadOnlyList<ModuleOption> Options => options;

        public SteamControllerModule()
        {
            options = new List<ModuleOption>()
            {
                new HeaderOption() { Label = "Controller" },
                new ToggleOption()
                {
                    Label = "Controller Emulation",
                    Description = "Disable to give the controller back to Steam or other tools",
                    Get = () => context?.RequestEnable,
                    Set = (value) => { if (context is not null) context.RequestEnable = value; }
                },
                new ChoiceOption()
                {
                    Label = "Active Profile",
                    Style = ChoiceStyle.Selector,
                    Choices = () => SelectableProfiles(),
                    Get = () => context?.CurrentProfile?.Name,
                    Set = (value) => context?.SelectProfile(value)
                },
                new InfoOption()
                {
                    Label = "Status",
                    Value = () => Status
                },
                new InfoOption()
                {
                    Label = "Warning",
                    IsVisible = () => IsSteamUsingDeckController,
                    Value = () => "Steam reads the controller directly. Use Setup below and choose X360/DS4"
                },

                new HeaderOption() { Label = "Behaviour" },
                new ChoiceOption()
                {
                    Label = "Default Profile",
                    Description = "Profile used when going back to desktop",
                    Style = ChoiceStyle.Selector,
                    Choices = () => context?.Profiles.Where((p) => p.Visible && p.Name != "").Select((p) => p.Name).ToList() ?? new List<string>(),
                    Get = () => Settings.Default.DefaultProfile,
                    Set = (value) => Settings.Default.DefaultProfile = value
                },
                new ToggleOption()
                {
                    Label = "Keep X360 Always Connected",
                    Description = "Only for games that do not like a disconnecting controller",
                    Get = () => Settings.Default.KeepX360AlwaysConnected,
                    Set = (value) => Settings.Default.KeepX360AlwaysConnected = value
                },
                new ToggleOption()
                {
                    Label = "DS4 Support",
                    Get = () => Settings.Default.EnableDS4Support,
                    Set = (value) => Settings.Default.EnableDS4Support = value
                },
                new ToggleOption()
                {
                    Label = "Treat Apps With Overlay As Games",
                    Description = "Uses RivaTuner to detect games",
                    Get = () => Settings.Default.DetectRTSSForeground,
                    Set = (value) => Settings.Default.DetectRTSSForeground = value
                },
                new ChoiceOption()
                {
                    Label = "On-Screen Keyboard",
                    Style = ChoiceStyle.Selector,
                    Choices = () => Enum.GetNames<Settings.KeyboardStyles>(),
                    Get = () => Settings.Default.KeyboardStyle.ToString(),
                    Set = (value) => Settings.Default.KeyboardStyle = Enum.Parse<Settings.KeyboardStyles>(value)
                },
                new ChoiceOption()
                {
                    Label = "Scroll Direction",
                    Style = ChoiceStyle.Selector,
                    Choices = () => Enum.GetNames<Settings.ScrollMode>(),
                    Get = () => Settings.Default.ScrollDirection.ToString(),
                    Set = (value) => Settings.Default.ScrollDirection = Enum.Parse<Settings.ScrollMode>(value)
                },

                new HeaderOption() { Label = "Setup" },
                new ActionOption()
                {
                    Label = "Configure Steam integration",
                    ButtonText = "Setup",
                    Invoke = () => SetupSteam(true)
                },
                new ActionOption()
                {
                    Label = "Back panel, haptics and advanced settings",
                    ButtonText = "Open",
                    Invoke = () => ShowAdvancedSettings()
                },
                new ActionOption()
                {
                    Label = "Controller shortcuts reference",
                    ButtonText = "Open",
                    Invoke = () => Dependencies.OpenLink(Dependencies.SDTURL + "/shortcuts.html")
                },
            };
        }

        private static DateTime steamCheckAt;
        private static bool steamUsesDeck;

        /// <summary>
        /// True when Steam is running and reads the built-in controller directly
        /// (Steam Input). Steam then reacts to buttons even while the menu is open.
        /// The fix is "Use X360/DS4 Controller with Steam" in the Steam setup.
        /// Cached for a few seconds: it reads Steam's configuration file.
        /// </summary>
        public static bool IsSteamUsingDeckController
        {
            get
            {
                if (DateTime.UtcNow < steamCheckAt)
                    return steamUsesDeck;
                steamCheckAt = DateTime.UtcNow.AddSeconds(5);

                try
                {
                    steamUsesDeck = Helpers.SteamConfiguration.IsRunning &&
                        Helpers.SteamConfiguration.IsControllerBlacklisted(
                            Devices.SteamController.VendorID, Devices.SteamController.ProductID) == false;
                }
                catch
                {
                    steamUsesDeck = false;
                }
                return steamUsesDeck;
            }
        }

        private string Status
        {
            get
            {
                if (context is null)
                    return "Stopped";
                if (!context.KeyboardMouseValid)
                    return "Cannot send input";
                if (!context.X360.Valid || !context.DS4.Valid)
                    return "ViGEmBus driver missing?";
                var profile = context.CurrentProfile;
                if (profile is null)
                    return "Disabled";
                return String.Format("{0}, {1} updates/s", profile.FullName, context.UpdatesPerSec);
            }
        }

        private IReadOnlyList<string> SelectableProfiles()
        {
            if (context is null)
                return new List<string>();

            return context.Profiles.
                Where((profile) => profile.Name != "" && (profile.Selected(context) || profile.Visible)).
                Select((profile) => profile.Name).
                ToList();
        }

        protected override void OnStart()
        {
            Dependencies.ValidateHidapi(TitleWithVersion);

            context = CreateContext();

            // Set available profiles
            ProfilesSettings.Helpers.ProfileStringConverter.Profiles = context.Profiles;

            contextStateUpdate = new System.Windows.Forms.Timer() { Interval = 250 };
            contextStateUpdate.Tick += delegate { context?.Tick(); };
            contextStateUpdate.Start();

            var ctx = context;
            ctx.SelectDefault = () =>
            {
                if (!ctx.SelectProfile(Settings.Default.DefaultProfile, true))
                    ctx.SelectProfile(ctx.Profiles.First().Name, true);
            };
            ctx.BackToDefault();

            SetupSteam(false);

            ctx.Start();

            SystemEvents.PowerModeChanged += SystemEvents_PowerModeChanged;
        }

        protected override void OnStop()
        {
            SystemEvents.PowerModeChanged -= SystemEvents_PowerModeChanged;

            contextStateUpdate?.Stop();
            contextStateUpdate?.Dispose();
            contextStateUpdate = null;

            context?.Stop();
            using (context) { }
            context = null;
        }

        public override void OnPanelVisibilityChanged(bool visible)
        {
            if (context is not null)
                context.InputSuspended = visible;
        }

        private static Context CreateContext()
        {
            return new Context()
            {
                Profiles = {
                    new Profiles.Predefined.DesktopProfile() { Name = "Desktop" },
                    new Profiles.Predefined.SteamProfile() { Name = "Steam", Visible = false },
                    new Profiles.Predefined.SteamWithShorcutsProfile() { Name = "Steam with Shortcuts", Visible = false },
                    new Profiles.Predefined.X360HapticProfile() { Name = "X360", EmulateTouchPads = true },
                    new Profiles.Predefined.DS4HapticProfile() { Name = "DS4" },
                },
                Managers = {
                    new Managers.ProcessManager(),
                    new Managers.SteamManager(),
                    new Managers.RTSSManager(),
                    new Managers.ProfileSwitcher(),
                    new Managers.SteamConfigsManager(),
                    new Managers.SharedDataManager(),
                    new Managers.SASManager()
                }
            };
        }

        private void SystemEvents_PowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            Log.TraceLine("SystemEvents_PowerModeChanged: {0}", e.Mode);

            switch (e.Mode)
            {
                case PowerModes.Suspend:
                    context?.Stop();
                    break;

                case PowerModes.Resume:
                    context?.Start(ControllerDelayAfterResumeMs);
                    break;
            }
        }

        public void SetupSteam(bool always)
        {
            var blacklistedSteamController = Helpers.SteamConfiguration.IsControllerBlacklisted(
                Devices.SteamController.VendorID,
                Devices.SteamController.ProductID
            );
            var blacklistedX360Controller = Helpers.SteamConfiguration.IsControllerBlacklisted(
                Devices.Xbox360Controller.VendorID,
                Devices.Xbox360Controller.ProductID
            );
            var blacklistedDS4Controller = Helpers.SteamConfiguration.IsControllerBlacklisted(
                Devices.DS4Controller.VendorID,
                Devices.DS4Controller.ProductID
            );

            if (blacklistedSteamController is null || blacklistedX360Controller is null || blacklistedDS4Controller is null)
            {
                // Appears that Steam is not installed
                if (always)
                {
                    MessageBox.Show("Steam appears not to be installed.", TitleWithVersion, MessageBoxButtons.OK);
                }
                return;
            }

            Application.DoEvents();

            var page = new TaskDialogPage();
            page.Caption = TitleWithVersion;
            page.AllowCancel = true;

            var useXInputController = page.RadioButtons.Add("Use &X360/DS4 Controller with Steam (preferred)");
            useXInputController.Text += "\n- Will always use X360 or DS4 controller.";
            useXInputController.Checked = Settings.Default.EnableSteamDetection == true &&
                blacklistedSteamController == true &&
                blacklistedX360Controller == false &&
                blacklistedDS4Controller == false;

            var useSteamInput = page.RadioButtons.Add("Use &Steam Input with Steam (requires configuration)");
            useSteamInput.Text += "\n- Will try to use Steam controls.";
            useSteamInput.Text += "\n- Does REQUIRE disabling DESKTOP MODE shortcuts in Steam.";
            useSteamInput.Text += "\n- Click Help for more information.";
            useSteamInput.Checked = Settings.Default.EnableSteamDetection == true &&
                blacklistedSteamController == false &&
                blacklistedX360Controller == true &&
                blacklistedDS4Controller == true;

            var ignoreSteam = page.RadioButtons.Add("&Ignore Steam (only if you know why you need it)");
            ignoreSteam.Text += "\n- Will revert all previously made changes.";
            ignoreSteam.Checked = Settings.Default.EnableSteamDetection == false;

            bool valid = ignoreSteam.Checked || useXInputController.Checked || useSteamInput.Checked;

            // If everything is OK, on subsequent runs nothing to configure
            if (valid && !always)
                return;

            if (valid || Settings.Default.EnableSteamDetection == null)
            {
                page.Heading = "Steam Controller Setup";
                page.Text = "To use Steam Controller with Steam you need to configure it first.";
                page.Icon = TaskDialogIcon.ShieldBlueBar;
            }
            else
            {
                page.Heading = "Steam Controller Setup - Configuration Lost";
                page.Text = "Configure your Steam Controller again.";
                page.Icon = TaskDialogIcon.ShieldWarningYellowBar;
            }

            var continueButton = new TaskDialogButton("Continue") { ShowShieldIcon = true };

            page.Buttons.Add(continueButton);
            page.Buttons.Add(TaskDialogButton.Cancel);
            page.Buttons.Add(TaskDialogButton.Help);

            page.Footnote = new TaskDialogFootnote();
            page.Footnote.Text = "This will change Steam configuration. ";
            page.Footnote.Text += "Close Steam before confirming as otherwise Steam will be forcefully closed.";
            page.Footnote.Icon = TaskDialogIcon.Warning;

            page.HelpRequest += delegate { Dependencies.OpenLink(Dependencies.SDTURL + "/steam-controller"); };

            var result = TaskDialog.ShowDialog(new Form { TopMost = true }, page, TaskDialogStartupLocation.CenterScreen);
            if (result != continueButton)
                return;

            Helpers.SteamConfiguration.KillSteam();
            Helpers.SteamConfiguration.WaitForSteamClose(5000);
            Helpers.SteamConfiguration.BackupSteamConfig();

            var steamControllerUpdate = Helpers.SteamConfiguration.UpdateControllerBlacklist(
                Devices.SteamController.VendorID,
                Devices.SteamController.ProductID,
                useXInputController.Checked
            );
            var x360ControllerUpdate = Helpers.SteamConfiguration.UpdateControllerBlacklist(
                Devices.Xbox360Controller.VendorID,
                Devices.Xbox360Controller.ProductID,
                useSteamInput.Checked
            );
            var ds4ControllerUpdate = Helpers.SteamConfiguration.UpdateControllerBlacklist(
                Devices.DS4Controller.VendorID,
                Devices.DS4Controller.ProductID,
                useSteamInput.Checked
            );
            Settings.Default.EnableSteamDetection = useSteamInput.Checked || useXInputController.Checked;

            if (steamControllerUpdate && x360ControllerUpdate && ds4ControllerUpdate)
            {
                Notify?.Invoke("Steam configuration changed. You can start Steam now.", false);
            }
            else
            {
                Notify?.Invoke("Steam configuration was not updated. Maybe Steam is open?", true);
            }
        }

        public void ShowAdvancedSettings()
        {
            var form = new Form()
            {
                Text = TitleWithVersion + " Settings",
                StartPosition = FormStartPosition.CenterScreen,
                Size = new Size(400, 500),
                AutoScaleMode = AutoScaleMode.Font,
                AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F)
            };

            var propertyGrid = new PropertyGrid()
            {
                Dock = DockStyle.Fill,
                ToolbarVisible = false,
                LargeButtons = true,
                SelectedObject = new
                {
                    DesktopShortcuts = ProfilesSettings.DesktopPanelSettings.Default,
                    X360Shortcuts = ProfilesSettings.X360BackPanelSettings.Default,
                    X360Haptic = ProfilesSettings.HapticSettings.X360,
                    DS4Shortcuts = ProfilesSettings.DS4BackPanelSettings.Default,
                    DS4Haptic = ProfilesSettings.HapticSettings.DS4,
                    Application = Settings.Default,
                    DEBUG = SettingsDebug.Default
                }
            };

            var helpLabel = new Label()
            {
                Cursor = Cursors.Hand,
                Dock = DockStyle.Top,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold | FontStyle.Underline),
                ForeColor = SystemColors.HotTrack,
                Text = Dependencies.SDTURL,
                TextAlign = ContentAlignment.MiddleCenter
            };

            var donateLabel = new Label()
            {
                Cursor = Cursors.Hand,
                Dock = DockStyle.Top,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Text = String.Join("\n",
                    "Consider donating if you are happy with this project."
                ),
                TextAlign = ContentAlignment.MiddleLeft,
                Height = 100
            };

            helpLabel.Click += delegate { Dependencies.OpenLink(Dependencies.SDTURL); };
            donateLabel.Click += delegate { Dependencies.OpenLink(Dependencies.SDTURL + "/#help-this-project"); };
            propertyGrid.ExpandAllGridItems();

            form.Controls.Add(propertyGrid);
            form.Controls.Add(donateLabel);
            form.Controls.Add(helpLabel);
            form.ShowDialog();
        }
    }
}
