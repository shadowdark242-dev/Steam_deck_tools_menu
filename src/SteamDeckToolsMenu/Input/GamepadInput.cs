using CommonHelpers;
using PowerControl.External;

namespace SteamDeckToolsMenu.Input
{
    public enum MenuCommand
    {
        Toggle,
        Up,
        Down,
        Left,
        Right,
        Accept,
        Back,
        PreviousPage,
        NextPage
    }

    /// <summary>
    /// Reads the built-in Steam Deck controller (Neptune HID device) directly,
    /// independent of the Steam Controller module or Steam itself. Windows
    /// delivers HID input reports to every open handle, so this works side by
    /// side with other readers.
    /// </summary>
    internal sealed class GamepadInput : IDisposable
    {
        private const ushort VendorID = 0x28DE;
        private const ushort ProductID = 0x1205;
        private const int ReadTimeoutMs = 50;
        private const int ReopenDelayMs = 2000;

        private const int RepeatDelayMs = 400;
        private const int RepeatIntervalMs = 90;
        private const int MaxQuickAccessTapMs = 600;
        private const int QuickAccessHoldMs = 600;
        private const int LizardRefreshMs = 250;
        private const short StickThreshold = 20000;

        private readonly System.Windows.Threading.Dispatcher dispatcher;
        private readonly Thread thread;
        private volatile bool running = true;

        private hidapi.HidDevice? device;

        // Button state tracking (reader thread only)
        private SDCButton0 lastButtons0;
        private bool lastQuickAccess;
        private DateTime quickAccessDownAt;
        private bool quickAccessUsedInChord;
        private bool quickAccessHoldFired;
        private BackButtons lastBack;

        [Flags]
        private enum BackButtons
        {
            L4 = 1,
            R4 = 2,
            L5 = 4,
            R5 = 8
        }
        private MenuCommand? repeatCommand;
        private DateTime nextRepeatAt;
        private DateTime nextLizardAt;
        private bool lizardOverridden;

        /// <summary>Raised on the UI thread.</summary>
        public event Action<MenuCommand>? Command;

        /// <summary>When true, navigation commands are produced (panel is visible).</summary>
        public volatile bool MenuActive;

        /// <summary>
        /// When true, this class turns "lizard" button emulation off while the menu
        /// is open, so the D-pad does not also send arrow keys. Disabled when the
        /// Steam Controller module manages the device itself.
        /// </summary>
        public volatile bool ManageLizardMode = true;

        public GamepadToggle ToggleMode { get; set; } = GamepadToggle.QuickAccess;

        public GamepadInput(System.Windows.Threading.Dispatcher dispatcher)
        {
            this.dispatcher = dispatcher;
            thread = new Thread(ThreadLoop)
            {
                IsBackground = true,
                Name = "GamepadInput"
            };
            thread.Start();
        }

        public void Dispose()
        {
            running = false;
            thread.Join(1000);
            RestoreLizardMode();
            using (device) { }
            device = null;
        }

        private void ThreadLoop()
        {
            while (running)
            {
                try
                {
                    if (device is null && !OpenDevice())
                    {
                        Thread.Sleep(ReopenDelayMs);
                        continue;
                    }

                    var data = device!.Read(ReadTimeoutMs);
                    if (data is not null && data.Length >= 0x3C)
                        Process(SDCInput.FromBuffer(data));

                    ProcessRepeat();
                    UpdateLizardMode();
                }
                catch (hidapi.HidDeviceInvalidException)
                {
                    CloseDevice();
                }
                catch (Exception e)
                {
                    Log.TraceException("GamepadInput", e);
                    CloseDevice();
                    Thread.Sleep(ReopenDelayMs);
                }
            }
        }

        private bool OpenDevice()
        {
            try
            {
                device = new hidapi.HidDevice(VendorID, ProductID, 64);
                if (device.OpenDevice())
                    return true;
            }
            catch (Exception e)
            {
                Log.TraceException("GamepadInput", "Open", e);
            }

            CloseDevice();
            return false;
        }

        private void CloseDevice()
        {
            try { using (device) { } }
            catch { }
            device = null;
            lizardOverridden = false;
        }

        private void Process(SDCInput input)
        {
            if (input.ptype != (byte)SDCPacketType.PT_INPUT)
                return;

            var buttons0 = input.buttons0;

            // Treat the left stick as a D-pad as well
            if (input.lthumb_y > StickThreshold) buttons0 |= SDCButton0.BTN_DPAD_UP;
            if (input.lthumb_y < -StickThreshold) buttons0 |= SDCButton0.BTN_DPAD_DOWN;
            if (input.lthumb_x < -StickThreshold) buttons0 |= SDCButton0.BTN_DPAD_LEFT;
            if (input.lthumb_x > StickThreshold) buttons0 |= SDCButton0.BTN_DPAD_RIGHT;

            bool quickAccess = input.buttons5.HasFlag(SDCButton5.BTN_QUICK_ACCESS);

            BackButtons back = 0;
            if (input.buttons4.HasFlag(SDCButton4.BTN_L4)) back |= BackButtons.L4;
            if (input.buttons4.HasFlag(SDCButton4.BTN_R4)) back |= BackButtons.R4;
            if (input.buttons0.HasFlag(SDCButton0.BTN_L5)) back |= BackButtons.L5;
            if (input.buttons1.HasFlag(SDCButton1.BTN_R5)) back |= BackButtons.R5;

            // L5 lives in the same field as the face buttons; keep it out of chord detection
            buttons0 &= ~SDCButton0.BTN_L5;
            var pressed = buttons0 & ~lastButtons0;

            ProcessToggle(quickAccess, buttons0, pressed, back);

            if (MenuActive)
            {
                if (pressed.HasFlag(SDCButton0.BTN_A)) Raise(MenuCommand.Accept);
                if (pressed.HasFlag(SDCButton0.BTN_B)) Raise(MenuCommand.Back);
                if (pressed.HasFlag(SDCButton0.BTN_L1)) Raise(MenuCommand.PreviousPage);
                if (pressed.HasFlag(SDCButton0.BTN_R1)) Raise(MenuCommand.NextPage);

                // Directions support auto-repeat while held
                var direction = DirectionOf(buttons0);
                if (direction != repeatCommand)
                {
                    repeatCommand = direction;
                    if (direction is not null)
                    {
                        Raise(direction.Value);
                        nextRepeatAt = DateTime.UtcNow.AddMilliseconds(RepeatDelayMs);
                    }
                }
            }
            else
            {
                repeatCommand = null;
            }

            lastButtons0 = buttons0;
            lastQuickAccess = quickAccess;
        }

        private void ProcessToggle(bool quickAccess, SDCButton0 buttons0, SDCButton0 pressed, BackButtons back)
        {
            // Track "..." presses: tap, hold, and chords with other buttons
            if (quickAccess && !lastQuickAccess)
            {
                quickAccessDownAt = DateTime.UtcNow;
                // "..." pressed while holding another button (e.g. Steam + "...")
                quickAccessUsedInChord = buttons0 != 0 || back != 0;
                quickAccessHoldFired = false;
            }
            else if (quickAccess && (buttons0 != 0 || back != 0))
            {
                // "..." used together with other buttons (e.g. Steam Controller shortcuts)
                if (ToggleMode == GamepadToggle.QuickAccessR1 && pressed.HasFlag(SDCButton0.BTN_R1) && buttons0 == SDCButton0.BTN_R1)
                    Raise(MenuCommand.Toggle);
                quickAccessUsedInChord = true;
            }

            var heldFor = DateTime.UtcNow - quickAccessDownAt;
            var backPressed = back & ~lastBack;

            switch (ToggleMode)
            {
                case GamepadToggle.QuickAccess:
                    if (!quickAccess && lastQuickAccess &&
                        !quickAccessUsedInChord && heldFor.TotalMilliseconds <= MaxQuickAccessTapMs)
                        Raise(MenuCommand.Toggle);
                    break;

                case GamepadToggle.QuickAccessHold:
                    if (quickAccess && !quickAccessUsedInChord && !quickAccessHoldFired &&
                        heldFor.TotalMilliseconds >= QuickAccessHoldMs)
                    {
                        quickAccessHoldFired = true;
                        Raise(MenuCommand.Toggle);
                    }
                    break;

                case GamepadToggle.L4:
                    if (backPressed == BackButtons.L4 && back == BackButtons.L4 && !quickAccess) Raise(MenuCommand.Toggle);
                    break;
                case GamepadToggle.R4:
                    if (backPressed == BackButtons.R4 && back == BackButtons.R4 && !quickAccess) Raise(MenuCommand.Toggle);
                    break;
                case GamepadToggle.L5:
                    if (backPressed == BackButtons.L5 && back == BackButtons.L5 && !quickAccess) Raise(MenuCommand.Toggle);
                    break;
                case GamepadToggle.R5:
                    if (backPressed == BackButtons.R5 && back == BackButtons.R5 && !quickAccess) Raise(MenuCommand.Toggle);
                    break;
                case GamepadToggle.L4R4:
                    // Fires when the second of the two buttons goes down
                    if (backPressed != 0 && back == (BackButtons.L4 | BackButtons.R4)) Raise(MenuCommand.Toggle);
                    break;
            }

            lastBack = back;
        }

        private static MenuCommand? DirectionOf(SDCButton0 buttons)
        {
            if (buttons.HasFlag(SDCButton0.BTN_DPAD_UP)) return MenuCommand.Up;
            if (buttons.HasFlag(SDCButton0.BTN_DPAD_DOWN)) return MenuCommand.Down;
            if (buttons.HasFlag(SDCButton0.BTN_DPAD_LEFT)) return MenuCommand.Left;
            if (buttons.HasFlag(SDCButton0.BTN_DPAD_RIGHT)) return MenuCommand.Right;
            return null;
        }

        private void ProcessRepeat()
        {
            if (!MenuActive || repeatCommand is null)
                return;
            if (DateTime.UtcNow < nextRepeatAt)
                return;

            nextRepeatAt = DateTime.UtcNow.AddMilliseconds(RepeatIntervalMs);
            Raise(repeatCommand.Value);
        }

        /// <summary>
        /// While the menu is open, disable lizard buttons (D-pad as arrow keys,
        /// A as Enter...), otherwise every press would also reach the game.
        /// </summary>
        private void UpdateLizardMode()
        {
            if (device is null)
                return;

            if (MenuActive && ManageLizardMode)
            {
                if (DateTime.UtcNow < nextLizardAt)
                    return;
                nextLizardAt = DateTime.UtcNow.AddMilliseconds(LizardRefreshMs);
                device.RequestFeatureReport(new byte[] { 0x81, 0x00 });
                lizardOverridden = true;
            }
            else
            {
                RestoreLizardMode();
            }
        }

        private void RestoreLizardMode()
        {
            if (!lizardOverridden)
                return;

            lizardOverridden = false;
            try { device?.RequestFeatureReport(new byte[] { 0x85, 0x00 }); }
            catch { }
        }

        private void Raise(MenuCommand command)
        {
            dispatcher.BeginInvoke(() => Command?.Invoke(command));
        }
    }
}
