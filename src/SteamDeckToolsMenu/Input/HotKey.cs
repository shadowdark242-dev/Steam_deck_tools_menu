using CommonHelpers;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;

namespace SteamDeckToolsMenu.Input
{
    /// <summary>
    /// A single global keyboard shortcut that can be changed at runtime
    /// (unlike ExternalHelpers.GlobalHotKey, which cannot unregister keys).
    /// </summary>
    internal sealed class HotKey : IDisposable
    {
        public const string Disabled = "Disabled";

        /// <summary>Shortcuts offered in Settings. The first one is the default.</summary>
        public static readonly string[] Presets =
        {
            "Alt+F11",
            "Ctrl+Alt+S",
            "Ctrl+Alt+M",
            "Ctrl+Shift+F12",
            "Ctrl+Alt+Home",
            "Windows+Alt+M",
            Disabled
        };

        private const int HotKeyId = 0x5344; // "SD"
        private const int WM_HOTKEY = 0x0312;
        private const uint MOD_NOREPEAT = 0x4000;

        private readonly HwndSource window;
        private readonly Action action;
        private bool registered;

        public string Current { get; private set; } = Disabled;

        public HotKey(Action action)
        {
            this.action = action;

            // Message-only window that receives WM_HOTKEY
            window = new HwndSource(new HwndSourceParameters("SteamDeckToolsMenuHotKey")
            {
                ParentWindow = new IntPtr(-3), // HWND_MESSAGE
                Width = 0,
                Height = 0,
                WindowStyle = 0
            });
            window.AddHook(WndProc);
        }

        /// <summary>Registers the shortcut, e.g. "Alt+F11". Returns false when it is taken by another application.</summary>
        public bool Set(string gesture)
        {
            Unregister();
            Current = gesture;

            if (string.IsNullOrWhiteSpace(gesture) || gesture == Disabled)
                return true;

            try
            {
                var keyGesture = (KeyGesture?)new KeyGestureConverter().ConvertFromInvariantString(gesture);
                if (keyGesture is null)
                    return false;

                uint modifiers = (uint)keyGesture.Modifiers | MOD_NOREPEAT;
                uint key = (uint)KeyInterop.VirtualKeyFromKey(keyGesture.Key);

                registered = RegisterHotKey(window.Handle, HotKeyId, modifiers, key);
                if (!registered)
                    Log.TraceLine("HotKey: {0} is already used by another application", gesture);
                return registered;
            }
            catch (Exception e)
            {
                Log.TraceException("HotKey", gesture, e);
                return false;
            }
        }

        private void Unregister()
        {
            if (!registered)
                return;
            UnregisterHotKey(window.Handle, HotKeyId);
            registered = false;
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY && wParam.ToInt32() == HotKeyId)
            {
                handled = true;
                action();
            }
            return IntPtr.Zero;
        }

        public void Dispose()
        {
            Unregister();
            window.RemoveHook(WndProc);
            window.Dispose();
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    }
}
