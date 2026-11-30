using System.Diagnostics;

namespace CommonHelpers
{
    /// <summary>
    /// Starts RivaTuner Statistics Server on demand, so features that rely on it
    /// (performance overlay, FPS limiter) work without starting RTSS by hand.
    /// </summary>
    public static class RTSSLauncher
    {
        private const string RegistryKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Unwinder\RTSS";
        private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(10);
        private static DateTime nextAttempt = DateTime.MinValue;

        /// <summary>Global switch, controlled from the host settings.</summary>
        public static bool AutoStart { get; set; } = true;

        public static string? InstallDir
        {
            get
            {
                try
                {
                    return Microsoft.Win32.Registry.GetValue(RegistryKey, "InstallDir", null) as string;
                }
                catch
                {
                    return null;
                }
            }
        }

        public static string? ExecutablePath
        {
            get
            {
                var dir = InstallDir;
                if (dir is null)
                    return null;
                var path = Path.Combine(dir, "RTSS.exe");
                return File.Exists(path) ? path : null;
            }
        }

        public static bool IsInstalled
        {
            get { return ExecutablePath is not null; }
        }

        public static bool IsRunning
        {
            get
            {
                try
                {
                    var processes = Process.GetProcessesByName("RTSS");
                    foreach (var process in processes)
                        process.Dispose();
                    return processes.Length > 0;
                }
                catch
                {
                    return false;
                }
            }
        }

        /// <summary>
        /// Makes sure RTSS is running. Returns true if RTSS is (or was just) started.
        /// Attempts are throttled, so it is safe to call it from timers.
        /// </summary>
        public static bool EnsureRunning(bool force = false)
        {
            if (IsRunning)
                return true;
            if (!AutoStart && !force)
                return false;
            if (!force && DateTime.UtcNow < nextAttempt)
                return false;

            nextAttempt = DateTime.UtcNow + RetryInterval;

            var path = ExecutablePath;
            if (path is null)
                return false;

            try
            {
                Log.TraceLine("RTSSLauncher: Starting {0}", path);
                Process.Start(new ProcessStartInfo()
                {
                    FileName = path,
                    WorkingDirectory = Path.GetDirectoryName(path),
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Minimized
                })?.Dispose();
                return true;
            }
            catch (Exception e)
            {
                Log.TraceException("RTSSLauncher", e);
                return false;
            }
        }
    }
}
