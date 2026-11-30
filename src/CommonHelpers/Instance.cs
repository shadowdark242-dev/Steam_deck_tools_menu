using System.Security.Principal;
using System.Security.AccessControl;
using Microsoft.Win32;
using System.Diagnostics;
using System.Reflection;

namespace CommonHelpers
{
    public static class Instance
    {
        public static LibreHardwareMonitor.Hardware.Computer HardwareComputer = new LibreHardwareMonitor.Hardware.Computer
        {
            IsCpuEnabled = true,
            IsGpuEnabled = true,
            IsMemoryEnabled = true,
            IsStorageEnabled = true,
            IsBatteryEnabled = true
        };

        private static Mutex? runOnceMutex;
        private static Mutex? globalLockMutex;
        private static bool useKernelDrivers;
        private static readonly HashSet<string> kernelDriverOwners = new HashSet<string>();

        /// <summary>
        /// Set by the Steam Deck Tools Menu host. When true, all modules live in a
        /// single process: per-module single-instance mutexes are skipped and
        /// fatal errors are raised as exceptions instead of terminating the process.
        /// </summary>
        public static bool IsHosted { get; set; }

        private const String GLOBAL_MUTEX_NAME = "Global\\SteamDeckToolsCommonHelpers";
        private const int GLOBAL_DEFAULT_TIMEOUT = 10000;

        public static bool WantsRunOnStartup
        {
            get { return Environment.GetCommandLineArgs().Contains("-run-on-startup"); }
        }

        public static bool Uninstall
        {
            get { return Environment.GetCommandLineArgs().Contains("-uninstall"); }
        }

        public static bool IsDEBUG
        {
            get
            {
#if DEBUG
                return true;
#else
                return false;
#endif
            }
        }

        public static bool IsProductionBuild
        {
            get
            {
#if PRODUCTION_BUILD
                return true;
#else
                return false;
#endif
            }
        }

        public static void OnUninstall(Action action)
        {
            if (Uninstall)
            {
                action();
                Environment.Exit(0);
            }
        }

        public static bool UseKernelDrivers
        {
            get { return useKernelDrivers; }
            set
            {
                if (useKernelDrivers == value)
                    return;

                useKernelDrivers = value;

                if (value)
                    Vlv0100.Instance.Open();
                else
                    Vlv0100.Instance.Close();

                // CPU requires reading RyzenSMU
                HardwareComputer.IsCpuEnabled = value;
                HardwareComputer.Reset();
            }
        }

        /// <summary>
        /// Kernel drivers are shared by several modules hosted in one process.
        /// Each module requests them under its own name, and the drivers stay
        /// loaded while at least one module needs them.
        /// </summary>
        public static void RequestKernelDrivers(string owner, bool enabled)
        {
            lock (kernelDriverOwners)
            {
                if (enabled)
                    kernelDriverOwners.Add(owner);
                else
                    kernelDriverOwners.Remove(owner);

                UseKernelDrivers = kernelDriverOwners.Count > 0;
            }
        }

        public static bool IsKernelDriversRequestedBy(string owner)
        {
            lock (kernelDriverOwners)
                return kernelDriverOwners.Contains(owner);
        }

        public static Mutex? WaitGlobalMutex(int timeoutMs)
        {
            if (globalLockMutex == null)
                globalLockMutex = TryCreateOrOpenExistingMutex(GLOBAL_MUTEX_NAME);

            try
            {
                if (globalLockMutex.WaitOne(timeoutMs))
                    return globalLockMutex;
                return null;
            }
            catch (AbandonedMutexException)
            {
                return globalLockMutex;
            }
        }

        public static T? WithGlobalMutex<T>(int timeoutMs, Func<T?> func)
        {
            var mutex = WaitGlobalMutex(timeoutMs);
            if (mutex is null)
                return default(T);

            try
            {
                return func();
            }
            finally
            {
                mutex.ReleaseMutex();
            }
        }

        public static void Open(String title, bool useKernelDrivers, String? runOnce = null, int runOnceTimeout = 100)
        {
            if (runOnce is not null)
            {
                RunOnce(title, runOnce, runOnceTimeout);
            }

            var mutex = WaitGlobalMutex(GLOBAL_DEFAULT_TIMEOUT);

            if (mutex is null)
            {
                Fatal(title, "Failed to acquire global mutex.");
                return;
            }

            try
            {
                RequestKernelDrivers(runOnce ?? title, useKernelDrivers);

                if (Vlv0100.Instance.IsOpen && !Vlv0100.Instance.IsSupported)
                {
                    String message = "";
                    message += "Current device is not supported.\n";
                    message += "FirmwareVersion: " + Vlv0100.Instance.FirmwareVersion.ToString("X") + "\n";
                    message += "BoardID: " + Vlv0100.Instance.BoardID.ToString("X") + "\n";
                    message += "PDCS: " + Vlv0100.Instance.PDCS.ToString("X") + "\n";

                    Fatal(title, message);
                }

                HardwareComputer.Open();
            }
            finally
            {
                mutex.ReleaseMutex();
            }
        }

        public static void RunOnce(String? title, String mutexName, int runOnceTimeout = 1000)
        {
            // The host enforces a single instance of the whole application.
            if (IsHosted)
                return;

            runOnceMutex = TryCreateOrOpenExistingMutex(mutexName);

            try
            {
                if (!runOnceMutex.WaitOne(runOnceTimeout))
                {
                    Fatal(title, "Run many times", false);
                }
            }
            catch (AbandonedMutexException)
            {
                // it is still OK
            }
        }

        /// <summary>
        /// Crash reporting to the upstream Sentry project is intentionally removed
        /// in this fork. Kept for source compatibility with upstream code.
        /// </summary>
        public static void WithSentry(Action action, string? dsn = null)
        {
            action();
        }

        public static String ApplicationName
        {
            get { return Assembly.GetEntryAssembly()?.GetName().Name ?? "unknown"; }
        }

        public static String ProductVersion
        {
            get => Application.ProductVersion;
        }

        public static String ProductVersionWithSha
        {
            get
            {
                var releaseVersion = typeof(Instance).Assembly.GetCustomAttributes<AssemblyInformationalVersionAttribute>().FirstOrDefault();
                return releaseVersion?.InformationalVersion ?? ProductVersion;
            }
        }

        public static bool HasFile(String name)
        {
            var currentProcess = Process.GetCurrentProcess();
            var currentDir = Path.GetDirectoryName(currentProcess.MainModule?.FileName);
            if (currentDir is null)
                return false;

            var uninstallExe = Path.Combine(currentDir, name);
            return File.Exists(uninstallExe);
        }

        /// <summary>
        /// The upstream auto-updater is not used by this fork (it would install
        /// upstream builds). Updates are published as GitHub releases instead.
        /// </summary>
        public static void RunUpdater(string Title, bool user = false, int recheckIntervalHours = 24)
        {
        }

        public static void Fatal(String? title, String message, bool capture = true)
        {
            if (capture)
                Log.TraceError("FATAL: {0}", message);
            if (IsHosted)
                throw new ModuleFatalException(title, message);
            if (title is not null)
                MessageBox.Show(message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
            Environment.Exit(1);
        }

        private static Mutex TryCreateOrOpenExistingMutex(string name)
        {
            MutexSecurity mutexSecurity = new();
            SecurityIdentifier identity = new(WellKnownSidType.WorldSid, null);
            mutexSecurity.AddAccessRule(new MutexAccessRule(identity, MutexRights.Synchronize | MutexRights.Modify, AccessControlType.Allow));

            var mutex = new Mutex(false, name, out _);
            mutex.SetAccessControl(mutexSecurity);
            return mutex;
        }
    }

    /// <summary>
    /// Raised instead of terminating the process when running inside the host.
    /// The host disables the failing module and shows the message to the user.
    /// </summary>
    public class ModuleFatalException : Exception
    {
        public String? Title { get; }

        public ModuleFatalException(String? title, String message) : base(message)
        {
            Title = title;
        }
    }
}
