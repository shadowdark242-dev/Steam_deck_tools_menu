using CommonHelpers;

namespace SteamDeckToolsMenu
{
    /// <summary>Controller button that opens and closes the menu.</summary>
    public enum GamepadToggle
    {
        /// <summary>Short press of the "..." (Quick Access) button, like in SteamOS. Default.</summary>
        QuickAccess,
        /// <summary>Hold "..." for a moment.</summary>
        QuickAccessHold,
        /// <summary>Hold "..." and press R1.</summary>
        QuickAccessR1,
        /// <summary>Back buttons.</summary>
        L4,
        R4,
        L5,
        R5,
        /// <summary>Press L4 and R4 together.</summary>
        L4R4,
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

        public bool AlwaysOnTop
        {
            get { return Get<bool>("AlwaysOnTop", true); }
            set { Set("AlwaysOnTop", value); }
        }

        public UILanguage Language
        {
            get { return Get<UILanguage>("Language", Loc.SystemDefault); }
            set { Set("Language", value); }
        }

        /// <summary>Folder with the settings file and game profiles.</summary>
        public string SettingsFolder
        {
            get { return Path.GetDirectoryName(ConfigFile) ?? AppContext.BaseDirectory; }
        }

        public bool AutoStartRTSS
        {
            get { return Get<bool>("AutoStartRTSS", true); }
            set { Set("AutoStartRTSS", value); }
        }

        public bool BlockKeyboardWhileOpen
        {
            get { return Get<bool>("BlockKeyboardWhileOpen", true); }
            set { Set("BlockKeyboardWhileOpen", value); }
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
