using CommonHelpers;

namespace SteamDeckToolsMenu
{
    public enum GamepadToggle
    {
        /// <summary>Short press of the "..." (Quick Access) button, like in SteamOS.</summary>
        QuickAccess,
        /// <summary>Hold "..." and press R1.</summary>
        QuickAccessR1,
        Disabled
    }

    /// <summary>Settings of the host application (stored in the [Host] section).</summary>
    internal sealed class HostSettings : BaseSettings
    {
        public static readonly HostSettings Default = new HostSettings();

        private HostSettings() : base("Host")
        {
            TouchSettings = true;
        }

        public bool IsModuleEnabled(string moduleId, bool defaultValue = true)
        {
            return Get<bool>("Module." + moduleId, defaultValue);
        }

        public void SetModuleEnabled(string moduleId, bool value)
        {
            Set("Module." + moduleId, value);
        }

        public string ToggleHotKey
        {
            get { return Get<string>("ToggleHotKey", "Alt+F11"); }
            set { Set("ToggleHotKey", value); }
        }

        public GamepadToggle GamepadToggle
        {
            get { return Get<GamepadToggle>("GamepadToggle", GamepadToggle.QuickAccess); }
            set { Set("GamepadToggle", value); }
        }

        public bool AutoStartRTSS
        {
            get { return Get<bool>("AutoStartRTSS", true); }
            set { Set("AutoStartRTSS", value); }
        }

        public bool HideOnClickOutside
        {
            get { return Get<bool>("HideOnClickOutside", true); }
            set { Set("HideOnClickOutside", value); }
        }

        public string LastPage
        {
            get { return Get<string>("LastPage", "PowerControl"); }
            set { Set("LastPage", value); }
        }

        public bool FirstRunCompleted
        {
            get { return Get<bool>("FirstRunCompleted", false); }
            set { Set("FirstRunCompleted", value); }
        }
    }
}
