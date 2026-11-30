using CommonHelpers;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace SteamDeckToolsMenu.Input
{
    /// <summary>
    /// While the menu is open, swallows keyboard input that the Steam Deck
    /// controller produces through "lizard mode" or Steam's desktop layout
    /// (arrows, Enter, Escape...), so it does not also move the selection in
    /// Explorer, Steam or the game. Shortcuts with Ctrl/Alt/Win (including the
    /// menu shortcut), modifier keys, volume and media keys still pass through.
    /// </summary>
    internal sealed class KeyboardBlocker : IDisposable
    {
        private const int WH_KEYBOARD_LL = 13;
        private const int VK_SHIFT = 0x10, VK_CONTROL = 0x11, VK_MENU = 0x12;
        private const int VK_LWIN = 0x5B, VK_RWIN = 0x5C;
        private const int VK_LSHIFT = 0xA0, VK_RMENU = 0xA5;
        private const int VK_VOLUME_MUTE = 0xAD, VK_LAUNCH_APP2 = 0xB7;
        private const int VK_SNAPSHOT = 0x2C;

        private readonly LowLevelKeyboardProc proc;
        private IntPtr hook = IntPtr.Zero;

        public KeyboardBlocker()
        {
            // Keep a reference: the delegate must not be garbage collected while hooked
            proc = HookCallback;
        }

        public bool IsActive => hook != IntPtr.Zero;

        public void Start()
        {
            if (hook != IntPtr.Zero)
                return;

            using var module = Process.GetCurrentProcess().MainModule;
            hook = SetWindowsHookEx(WH_KEYBOARD_LL, proc, GetModuleHandle(module?.ModuleName), 0);
            if (hook == IntPtr.Zero)
                Log.TraceLine("KeyboardBlocker: SetWindowsHookEx failed: {0}", Marshal.GetLastWin32Error());
        }

        public void Stop()
        {
            if (hook == IntPtr.Zero)
                return;
            UnhookWindowsHookEx(hook);
            hook = IntPtr.Zero;
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int vk = Marshal.ReadInt32(lParam);
                if (ShouldBlock(vk))
                    return new IntPtr(1);
            }
            return CallNextHookEx(hook, nCode, wParam, lParam);
        }

        private static bool ShouldBlock(int vk)
        {
            // Modifier keys themselves
            if (vk is VK_SHIFT or VK_CONTROL or VK_MENU or VK_LWIN or VK_RWIN)
                return false;
            if (vk >= VK_LSHIFT && vk <= VK_RMENU)
                return false;

            // Volume, media and launch keys (Steam Deck volume buttons are keys)
            if (vk >= VK_VOLUME_MUTE && vk <= VK_LAUNCH_APP2)
                return false;

            if (vk == VK_SNAPSHOT)
                return false;

            // Shortcuts (menu hot key, Alt+Tab, Ctrl+Alt+Del...) keep working
            if (IsDown(VK_CONTROL) || IsDown(VK_MENU) || IsDown(VK_LWIN) || IsDown(VK_RWIN))
                return false;

            return true;
        }

        private static bool IsDown(int vk)
        {
            return (GetAsyncKeyState(vk) & 0x8000) != 0;
        }

        public void Dispose()
        {
            Stop();
        }

        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandle(string? lpModuleName);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);
    }
}
