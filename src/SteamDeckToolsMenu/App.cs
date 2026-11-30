using CommonHelpers;
using CommonHelpers.Modules;
using ExternalHelpers;
using SteamDeckToolsMenu.Input;
using SteamDeckToolsMenu.UI;
using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;

namespace SteamDeckToolsMenu
{
    internal static class Program
    {
        private const string MutexName = "Global\\SteamDeckToolsMenu";

        /// <summary>Upstream executables that would fight over the same hardware.</summary>
        private static readonly string[] ConflictingProcesses =
        {
            "PowerControl", "PerformanceOverlay", "FanControl", "SteamController"
        };

        [STAThread]
        private static int Main()
        {
            Instance.IsHosted = true;

            using var mutex = new Mutex(true, MutexName, out bool createdNew);
            if (!createdNew)
            {
                MessageBox.Show("Steam Deck Tools Menu is already running.\n\nPress \"...\" (Quick Access) or Alt+F11 to open it.",
                    App.TitleWithVersion, MessageBoxButton.OK, MessageBoxImage.Information);
                return 1;
            }

            Log.CleanupLogFiles(DateTime.UtcNow.AddDays(-7));
            Log.LogToFile = true;

            System.Windows.Forms.Application.EnableVisualStyles();
            System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);

            if (!CheckConflictingProcesses())
                return 1;

            var app = new App();
            return app.Run();
        }

        private static bool CheckConflictingProcesses()
        {
            var running = ConflictingProcesses.Where((name) =>
            {
                var processes = Process.GetProcessesByName(name);
                foreach (var p in processes) p.Dispose();
                return processes.Length > 0;
            }).ToList();

            if (running.Count == 0)
                return true;

            var result = MessageBox.Show(
                "The following Steam Deck Tools applications are running:\n\n  " +
                string.Join("\n  ", running) +
                "\n\nSteam Deck Tools Menu already contains them and they would conflict " +
                "(fan, TDP and controller would be controlled twice).\n\n" +
                "Close them now?",
                App.TitleWithVersion, MessageBoxButton.YesNoCancel, MessageBoxImage.Warning);

            if (result == MessageBoxResult.Cancel)
                return false;

            if (result == MessageBoxResult.Yes)
            {
                foreach (var name in running)
                {
                    foreach (var process in Process.GetProcessesByName(name))
                    {
                        try
                        {
                            // Graceful close first, so the fan returns to the firmware curve
                            process.CloseMainWindow();
                            if (!process.WaitForExit(3000))
                                process.Kill();
                        }
                        catch (Exception e)
                        {
                            Log.TraceException("Program", name, e);
                        }
                        finally
                        {
                            process.Dispose();
                        }
                    }
                }
            }
            return true;
        }
    }

    internal sealed class App : Application
    {
        public const string Title = "Steam Deck Tools Menu";
        public static readonly string TitleWithVersion = Title + " v" + Instance.ProductVersion;
        public const string ProjectURL = "https://github.com/shadowdark242-dev/Steam_deck_tools_menu";

        public static bool IsExiting { get; private set; }

        private ModuleManager? modules;
        private SidebarWindow? sidebar;
        private GamepadInput? gamepad;
        private TrayIcon? tray;
        private readonly StartupManager startupManager = new StartupManager(Title, "Starts Steam Deck Tools Menu on Windows startup.");

        public App()
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            DispatcherUnhandledException += App_DispatcherUnhandledException;
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            if (Environment.GetCommandLineArgs().Contains("-uninstall"))
            {
                startupManager.Startup = false;
                Shutdown();
                return;
            }

            if (Instance.WantsRunOnStartup)
                startupManager.Startup = true;

            RTSSLauncher.AutoStart = HostSettings.Default.AutoStartRTSS;

            var steamController = new SteamController.SteamControllerModule();

            modules = new ModuleManager(new IToolModule[]
            {
                new PowerControl.PowerControlModule(),
                new PerformanceOverlay.PerformanceOverlayModule(),
                new FanControl.FanControlModule(),
                steamController
            });

            sidebar = new SidebarWindow(BuildPages(), HostSettings.Default.LastPage);
            sidebar.PanelVisibilityChanged += OnPanelVisibilityChanged;

            tray = new TrayIcon(modules, sidebar);
            steamController.Notify = (message, warning) => tray.ShowBalloon(message, warning);

            modules.StartEnabled();

            gamepad = new GamepadInput(Dispatcher)
            {
                ToggleMode = HostSettings.Default.GamepadToggle
            };
            gamepad.Command += (command) => sidebar.HandleCommand(command);

            if (!GlobalHotKey.RegisterHotKey(HostSettings.Default.ToggleHotKey, () => sidebar.TogglePanel()))
                Log.TraceLine("Failed to register hot key: {0}", HostSettings.Default.ToggleHotKey);

            if (!HostSettings.Default.FirstRunCompleted)
            {
                HostSettings.Default.FirstRunCompleted = true;
                tray.ShowBalloon("Press \"...\" (Quick Access) on the Steam Deck or Alt+F11 to open the menu.", false);
            }
        }

        private void OnPanelVisibilityChanged(bool visible)
        {
            if (gamepad is not null)
            {
                gamepad.MenuActive = visible;
                // The Steam Controller module manages lizard mode on its own
                gamepad.ManageLizardMode = modules?.Find("SteamController")?.IsRunning != true;
            }
            modules?.NotifyPanelVisibility(visible);
        }

        private List<MenuPage> BuildPages()
        {
            var pages = new List<MenuPage>();

            foreach (var module in modules!.Modules)
            {
                var m = module;
                pages.Add(new MenuPage()
                {
                    Id = m.Id,
                    Title = m.Title,
                    IconGlyph = m.IconGlyph,
                    IsDimmed = () => !m.IsRunning,
                    Revision = () => m.IsRunning,
                    BuildOptions = () => ModulePageOptions(m)
                });
            }

            pages.Add(new MenuPage()
            {
                Id = "Settings",
                Title = "Settings",
                IconGlyph = "",
                BuildOptions = SettingsPageOptions
            });

            return pages;
        }

        /// <summary>Every module page starts with a switch that enables/disables the whole tool.</summary>
        private IReadOnlyList<ModuleOption> ModulePageOptions(IToolModule module)
        {
            var options = new List<ModuleOption>()
            {
                new ToggleOption()
                {
                    Label = "Enable " + module.Title,
                    Description = module.Description,
                    Get = () => module.IsRunning,
                    Set = (value) => modules!.SetEnabled(module, value)
                }
            };

            if (module.IsRunning)
            {
                options.AddRange(module.Options);
            }
            else if (module.LastError is not null)
            {
                options.Add(new InfoOption() { Label = "Error", Value = () => module.LastError });
            }

            return options;
        }

        private IReadOnlyList<ModuleOption> SettingsPageOptions()
        {
            var options = new List<ModuleOption>()
            {
                new HeaderOption() { Label = "Tools" }
            };

            foreach (var module in modules!.Modules)
            {
                var m = module;
                options.Add(new ToggleOption()
                {
                    Label = m.Title,
                    Get = () => m.IsRunning,
                    Set = (value) => modules.SetEnabled(m, value)
                });
            }

            options.AddRange(new ModuleOption[]
            {
                new HeaderOption() { Label = "Menu" },
                new ChoiceOption()
                {
                    Label = "Open With Controller",
                    Description = "QuickAccess: press \"...\". QuickAccessR1: hold \"...\" and press R1",
                    Style = ChoiceStyle.Selector,
                    Choices = () => Enum.GetNames<GamepadToggle>(),
                    Get = () => HostSettings.Default.GamepadToggle.ToString(),
                    Set = (value) =>
                    {
                        HostSettings.Default.GamepadToggle = Enum.Parse<GamepadToggle>(value);
                        if (gamepad is not null)
                            gamepad.ToggleMode = HostSettings.Default.GamepadToggle;
                    }
                },
                new InfoOption()
                {
                    Label = "Keyboard Shortcut",
                    Value = () => HostSettings.Default.ToggleHotKey
                },
                new ToggleOption()
                {
                    Label = "Close When Tapping Outside",
                    Get = () => HostSettings.Default.HideOnClickOutside,
                    Set = (value) => HostSettings.Default.HideOnClickOutside = value
                },

                new HeaderOption() { Label = "RivaTuner Statistics Server" },
                new ToggleOption()
                {
                    Label = "Start RivaTuner Automatically",
                    Description = "Starts RTSS when the overlay or the FPS limit needs it",
                    Get = () => HostSettings.Default.AutoStartRTSS,
                    Set = (value) =>
                    {
                        HostSettings.Default.AutoStartRTSS = value;
                        RTSSLauncher.AutoStart = value;
                    }
                },
                new InfoOption()
                {
                    Label = "RivaTuner",
                    Value = () => !RTSSLauncher.IsInstalled ? "Not installed" : RTSSLauncher.IsRunning ? "Running" : "Not running"
                },
                new ActionOption()
                {
                    Label = "Download RivaTuner",
                    ButtonText = "Download",
                    IsVisible = () => !RTSSLauncher.IsInstalled,
                    Invoke = () => Dependencies.OpenLink(Dependencies.RTSSURL)
                },

                new HeaderOption() { Label = "Application" },
                new ToggleOption()
                {
                    Label = "Run On Windows Startup",
                    IsVisible = () => startupManager.IsAvailable,
                    Get = () => startupManager.Startup,
                    Set = (value) => startupManager.Startup = value
                },
                new ToggleOption()
                {
                    Label = "Anti-Cheat Warnings",
                    Description = "Warn before features that need kernel access",
                    Get = () => AntiCheatSettings.Default.Acked != AntiCheatSettings.AckState.Never,
                    Set = (value) => AntiCheatSettings.Default.Acked = value ? AntiCheatSettings.AckState.Always : AntiCheatSettings.AckState.Never
                },
                new ActionOption()
                {
                    Label = "Open log files",
                    ButtonText = "Open",
                    Invoke = () => Dependencies.OpenLink(Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "SteamDeckToolsMenu", "Logs"))
                },
                new ActionOption()
                {
                    Label = "Project page",
                    ButtonText = "Open",
                    Invoke = () => Dependencies.OpenLink(ProjectURL)
                },
                new InfoOption()
                {
                    Label = "Version",
                    Value = () => Instance.ProductVersionWithSha
                },
                new ActionOption()
                {
                    Label = "Exit Steam Deck Tools Menu",
                    ButtonText = "Exit",
                    Invoke = () => ExitApplication()
                },
            });

            return options;
        }

        public void ExitApplication()
        {
            if (IsExiting)
                return;
            IsExiting = true;

            sidebar?.HidePanel();
            using (gamepad) { }
            gamepad = null;

            // Reverts fan to firmware control, stops controller emulation...
            using (modules) { }
            modules = null;

            using (tray) { }
            tray = null;

            sidebar?.Close();
            Shutdown();
        }

        protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
        {
            ExitApplication();
            base.OnSessionEnding(e);
        }

        private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            Log.TraceException("App", "Unhandled", e.Exception);

            if (e.Exception is ModuleFatalException fatal)
            {
                MessageBox.Show(fatal.Message, fatal.Title ?? TitleWithVersion, MessageBoxButton.OK, MessageBoxImage.Warning);
                e.Handled = true;
                return;
            }

            // Keep the application (and the safe fan state) alive on UI errors
            e.Handled = true;
        }
    }
}
