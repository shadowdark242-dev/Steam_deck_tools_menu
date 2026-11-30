using CommonHelpers;
using SteamDeckToolsMenu.Input;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace SteamDeckToolsMenu.UI
{
    /// <summary>
    /// The side bar, modelled after the SteamOS Quick Access menu: a rail of
    /// icons (one per tool) on the left and the options of the selected tool
    /// on the right. The window never takes focus from the running game:
    /// it is driven by the gamepad, touch screen or mouse.
    /// </summary>
    internal sealed class SidebarWindow : Window
    {
        private const double MinPanelWidth = 380;
        private const double MaxPanelWidth = 560;
        private const double PanelScreenFraction = 0.42;

        private readonly IReadOnlyList<MenuPage> pages;
        private readonly StackPanel rail = new StackPanel();
        private readonly List<Border> railButtons = new List<Border>();
        private readonly TextBlock titleText;
        private readonly StackPanel rowsPanel = new StackPanel();
        private readonly ScrollViewer scroller;
        private readonly Grid root;
        private Border footer;
        private bool alwaysOnTop = true;
        private readonly DispatcherTimer refreshTimer;
        private readonly DispatcherTimer outsideClickTimer;

        private List<RowBase> rows = new List<RowBase>();
        private int pageIndex;
        private int rowIndex = -1;
        private bool railFocused;

        // Drag-to-scroll state (mouse and touch)
        private Point? dragStart;
        private double dragStartOffset;
        private bool dragging;
        private object? pageRevision;
        private bool mouseWasDown;

        public event Action<bool>? PanelVisibilityChanged;

        public bool IsPanelVisible { get; private set; }

        public SidebarWindow(IReadOnlyList<MenuPage> pages, string initialPageId)
        {
            this.pages = pages;

            Title = "Steam Deck Tools Menu";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            Background = Theme.PanelBackground;
            FontFamily = Theme.Font;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

            root = new Grid();
            root.ColumnDefinitions.Add(new ColumnDefinition() { Width = new GridLength(Theme.RailWidth) });
            root.ColumnDefinitions.Add(new ColumnDefinition() { Width = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition() { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition() { Height = GridLength.Auto });
            Content = root;

            // Rail with one icon per page
            var railBorder = new Border() { Background = Theme.RailBackground, Child = rail };
            root.Children.Add(railBorder);
            rail.Margin = new Thickness(0, 16, 0, 0);
            for (int i = 0; i < pages.Count; i++)
                rail.Children.Add(CreateRailButton(i));

            // Page content
            var content = new DockPanel();
            Grid.SetColumn(content, 1);
            root.Children.Add(content);

            titleText = new TextBlock()
            {
                Foreground = Theme.Text,
                FontFamily = Theme.Font,
                FontSize = Theme.TitleSize,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(Theme.SidePadding, 22, Theme.SidePadding, 6)
            };
            DockPanel.SetDock(titleText, Dock.Top);
            content.Children.Add(titleText);

            scroller = new ScrollViewer()
            {
                Content = rowsPanel,
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                // Touch is promoted to mouse input and handled by the drag-to-scroll below
                PanningMode = PanningMode.None,
                Focusable = false
            };
            content.Children.Add(scroller);
            EnableDragScrolling();

            footer = CreateFooter();
            Grid.SetRow(footer, 1);
            Grid.SetColumnSpan(footer, 2);
            root.Children.Add(footer);

            refreshTimer = new DispatcherTimer() { Interval = TimeSpan.FromMilliseconds(500) };
            refreshTimer.Tick += delegate
            {
                RefreshPage();
                // Other top-most windows (Steam Big Picture, taskbar...) may have
                // moved above the menu: put it back on top while it is open.
                if (IsPanelVisible && alwaysOnTop)
                    BringToTop();
            };

            outsideClickTimer = new DispatcherTimer() { Interval = TimeSpan.FromMilliseconds(50) };
            outsideClickTimer.Tick += delegate { CheckOutsideClick(); };

            pageIndex = Math.Max(0, pages.ToList().FindIndex((p) => p.Id == initialPageId));

            SourceInitialized += delegate { MakeNonActivating(); };
            Closing += (s, e) =>
            {
                // Only hide; the application lives in the tray
                if (!App.IsExiting)
                {
                    e.Cancel = true;
                    HidePanel();
                }
            };
        }

        #region Layout helpers

        private Border CreateRailButton(int index)
        {
            var page = pages[index];
            var icon = new TextBlock()
            {
                Text = page.IconGlyph,
                FontFamily = Theme.IconFont,
                FontSize = 26,
                Foreground = Theme.TextSecondary,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            var button = new Border()
            {
                Height = 72,
                Background = Brushes.Transparent,
                Child = icon,
                Cursor = Cursors.Hand,
                ToolTip = Loc.T(page.Title)
            };
            button.MouseLeftButtonUp += delegate
            {
                railFocused = false;
                SelectPage(index);
            };
            railButtons.Add(button);
            return button;
        }

        private Border CreateFooter()
        {
            var panel = new DockPanel() { LastChildFill = false, Margin = new Thickness(20, 0, 20, 0) };

            panel.Children.Add(CreateHint("L1 R1", Loc.T("PAGE"), Dock.Left));
            panel.Children.Add(CreateHint("B", Loc.T("BACK"), Dock.Right));
            panel.Children.Add(CreateHint("A", Loc.T("SELECT"), Dock.Right));

            return new Border()
            {
                Background = Theme.FooterBackground,
                Height = 58,
                Child = panel
            };
        }

        private static FrameworkElement CreateHint(string button, string text, Dock dock)
        {
            var panel = new StackPanel()
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(dock == Dock.Right ? 22 : 0, 0, 0, 0)
            };
            DockPanel.SetDock(panel, dock);

            panel.Children.Add(new Border()
            {
                MinWidth = 30,
                Height = 30,
                CornerRadius = new CornerRadius(15),
                Background = Brushes.White,
                Padding = new Thickness(8, 0, 8, 0),
                Child = new TextBlock()
                {
                    Text = button,
                    Foreground = Brushes.Black,
                    FontWeight = FontWeights.Bold,
                    FontSize = 14,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            });
            panel.Children.Add(new TextBlock()
            {
                Text = text,
                Foreground = Theme.TextSecondary,
                FontWeight = FontWeights.SemiBold,
                FontSize = 15,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 0, 0)
            });
            return panel;
        }

        #endregion

        #region Show / hide

        public void TogglePanel()
        {
            if (IsPanelVisible)
                HidePanel();
            else
                ShowPanel();
        }

        public void ShowPanel()
        {
            if (IsPanelVisible)
                return;

            PositionWindow();
            IsPanelVisible = true;
            railFocused = false;

            // Let modules refresh their state before the rows are built
            PanelVisibilityChanged?.Invoke(true);

            BuildPage();
            Show();
            BringToTop();

            // Short slide-in, similar to SteamOS
            var slide = new TranslateTransform(40, 0);
            root.RenderTransform = slide;
            slide.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(40, 0, TimeSpan.FromMilliseconds(140)) { EasingFunction = new CubicEase() });
            root.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)));

            refreshTimer.Start();
            mouseWasDown = IsMouseButtonDown();
            outsideClickTimer.Start();
        }

        public void HidePanel()
        {
            if (!IsPanelVisible)
                return;

            IsPanelVisible = false;
            refreshTimer.Stop();
            outsideClickTimer.Stop();
            Hide();

            HostSettings.Default.LastPage = pages[pageIndex].Id;
            PanelVisibilityChanged?.Invoke(false);
        }

        private void PositionWindow()
        {
            var area = SystemParameters.WorkArea;
            double screenWidth = SystemParameters.PrimaryScreenWidth;
            double screenHeight = SystemParameters.PrimaryScreenHeight;

            Width = Math.Clamp(screenWidth * PanelScreenFraction, Math.Min(MinPanelWidth, screenWidth), MaxPanelWidth);
            Height = screenHeight;
            Left = screenWidth - Width;
            Top = 0;

            // When the taskbar is visible keep the footer above it
            if (area.Height < screenHeight && area.Top <= 0)
                Height = area.Bottom;
        }

        private void BringToTop()
        {
            var handle = new WindowInteropHelper(this).Handle;
            if (handle == IntPtr.Zero)
                return;
            SetWindowPos(handle, alwaysOnTop ? HWND_TOPMOST : HWND_TOP, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
        }

        /// <summary>
        /// Keeps the menu above all windows (default). When off, the menu opens
        /// on top but other windows may cover it later.
        /// </summary>
        public bool AlwaysOnTop
        {
            get => alwaysOnTop;
            set
            {
                alwaysOnTop = value;
                Topmost = value;
                if (IsPanelVisible)
                    BringToTop();
            }
        }

        /// <summary>Rebuilds texts after the language was changed.</summary>
        public void Relocalize()
        {
            root.Children.Remove(footer);
            footer = CreateFooter();
            Grid.SetRow(footer, 1);
            Grid.SetColumnSpan(footer, 2);
            root.Children.Add(footer);

            for (int i = 0; i < railButtons.Count; i++)
                railButtons[i].ToolTip = Loc.T(pages[i].Title);

            if (IsPanelVisible)
                BuildPage();
        }

        /// <summary>Hide when the user taps or clicks anywhere outside of the panel.</summary>
        private void CheckOutsideClick()
        {
            bool down = IsMouseButtonDown();
            bool pressed = down && !mouseWasDown;
            mouseWasDown = down;

            if (!pressed || !HostSettings.Default.HideOnClickOutside)
                return;

            var handle = new WindowInteropHelper(this).Handle;
            if (handle == IntPtr.Zero || !GetCursorPos(out var point) || !GetWindowRect(handle, out var rect))
                return;

            bool inside = point.X >= rect.Left && point.X < rect.Right && point.Y >= rect.Top && point.Y < rect.Bottom;
            if (inside)
                return;

            // A modal dialog opened from the panel (anti-cheat warning...) must not close it
            if (OwnedWindows.Count > 0 || GetForegroundWindowProcessId() == Environment.ProcessId)
                return;

            HidePanel();
        }

        private static bool IsMouseButtonDown()
        {
            return (GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0 || (GetAsyncKeyState(VK_RBUTTON) & 0x8000) != 0;
        }

        private static int GetForegroundWindowProcessId()
        {
            var foreground = GetForegroundWindow();
            if (foreground == IntPtr.Zero)
                return 0;
            GetWindowThreadProcessId(foreground, out var processId);
            return (int)processId;
        }

        private void MakeNonActivating()
        {
            var handle = new WindowInteropHelper(this).Handle;
            var style = GetWindowLongPtr(handle, GWL_EXSTYLE).ToInt64();
            style |= WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW;
            SetWindowLongPtr(handle, GWL_EXSTYLE, new IntPtr(style));
        }

        #endregion

        #region Pages and rows

        public void SelectPage(int index)
        {
            if (index < 0 || index >= pages.Count)
                return;

            pageIndex = index;
            rowIndex = -1;
            BuildPage();
        }

        /// <summary>Rebuilds all rows of the current page (e.g. after a module was enabled).</summary>
        public void BuildPage()
        {
            var page = pages[pageIndex];
            titleText.Text = Loc.T(page.Title);
            pageRevision = page.Revision?.Invoke();

            UpdateRail();

            int keepRow = rowIndex;
            rowsPanel.Children.Clear();
            rows = new List<RowBase>();

            IReadOnlyList<CommonHelpers.Modules.ModuleOption> options;
            try
            {
                options = page.BuildOptions();
            }
            catch (Exception e)
            {
                Log.TraceException("Sidebar", page.Id, e);
                options = new List<CommonHelpers.Modules.ModuleOption>();
            }

            foreach (var option in options)
            {
                RowBase row;
                try
                {
                    row = RowBase.Create(option);
                }
                catch (Exception e)
                {
                    Log.TraceException("Sidebar", option.Label, e);
                    continue;
                }

                row.Pointed += (r) =>
                {
                    SetRailFocus(false);
                    HighlightRow(rows.IndexOf(r), false);
                };
                rows.Add(row);
                rowsPanel.Children.Add(row);
            }

            // Bottom padding so the last row can scroll above the footer
            rowsPanel.Children.Add(new Border() { Height = 24 });

            RefreshRows();
            rowIndex = -1;
            if (keepRow >= 0 && keepRow < rows.Count && rows[keepRow].IsSelectable && rows[keepRow].Visibility == Visibility.Visible)
                HighlightRow(keepRow, false);
            else
                MoveSelection(1);

            if (keepRow < 0)
                scroller.ScrollToTop();

            if (railFocused && rowIndex >= 0 && rowIndex < rows.Count)
                rows[rowIndex].IsHighlighted = false;
        }

        /// <summary>
        /// Selected page in the rail. When the rail has the gamepad focus (like in
        /// SteamOS after pressing left), the selected icon is highlighted brighter
        /// and marked with an accent bar.
        /// </summary>
        private void UpdateRail()
        {
            for (int i = 0; i < railButtons.Count; i++)
            {
                bool selected = i == pageIndex;
                railButtons[i].Background = !selected ? Brushes.Transparent
                    : railFocused ? Theme.RowHighlight : Theme.RailSelected;
                railButtons[i].BorderBrush = Theme.Accent;
                railButtons[i].BorderThickness = new Thickness(selected && railFocused ? 4 : 0, 0, 0, 0);
                var icon = (TextBlock)railButtons[i].Child;
                icon.Foreground = selected ? Theme.Text : Theme.TextSecondary;
                railButtons[i].Opacity = pages[i].IsDimmed?.Invoke() == true ? 0.45 : 1.0;
            }
        }

        private void SetRailFocus(bool focused)
        {
            if (railFocused == focused)
                return;

            railFocused = focused;
            UpdateRail();

            if (rowIndex >= 0 && rowIndex < rows.Count)
                rows[rowIndex].IsHighlighted = !focused;
            else if (!focused)
                MoveSelection(1);
        }

        private void EnableDragScrolling()
        {
            scroller.PreviewMouseLeftButtonDown += (s, e) =>
            {
                dragStart = e.GetPosition(scroller);
                dragStartOffset = scroller.VerticalOffset;
                dragging = false;
            };
            scroller.PreviewMouseMove += (s, e) =>
            {
                if (dragStart is null)
                    return;
                if (e.LeftButton != MouseButtonState.Pressed)
                {
                    dragStart = null;
                    return;
                }
                // A slider is being dragged
                if (Mouse.Captured is not null && Mouse.Captured != scroller)
                    return;

                double dy = e.GetPosition(scroller).Y - dragStart.Value.Y;
                if (!dragging && Math.Abs(dy) > 8)
                {
                    dragging = true;
                    scroller.CaptureMouse();
                }
                if (dragging)
                {
                    scroller.ScrollToVerticalOffset(dragStartOffset - dy);
                    e.Handled = true;
                }
            };
            scroller.PreviewMouseLeftButtonUp += (s, e) =>
            {
                if (dragging)
                {
                    // Do not treat the end of a drag as a tap on the row below the finger
                    scroller.ReleaseMouseCapture();
                    e.Handled = true;
                }
                dragging = false;
                dragStart = null;
            };
            scroller.LostMouseCapture += delegate
            {
                dragging = false;
                dragStart = null;
            };
            scroller.PreviewMouseWheel += (s, e) =>
            {
                scroller.ScrollToVerticalOffset(scroller.VerticalOffset - e.Delta);
                e.Handled = true;
            };
        }

        private void RefreshPage()
        {
            if (!IsPanelVisible)
                return;

            var page = pages[pageIndex];
            var revision = page.Revision?.Invoke();
            if (!Equals(revision, pageRevision))
            {
                BuildPage();
                return;
            }

            UpdateRail();

            RefreshRows();

            // The highlighted row might have been hidden
            if (!railFocused && rowIndex >= 0 && rowIndex < rows.Count && rows[rowIndex].Visibility != Visibility.Visible)
                MoveSelection(1);
        }

        private void RefreshRows()
        {
            foreach (var row in rows)
            {
                try { row.Refresh(); }
                catch (Exception e) { Log.TraceException("Sidebar", row.Option.Label, e); }
            }

            // Hide section titles without visible entries (e.g. TDP on unsupported hardware)
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i] is not HeaderRow header || !header.Option.Visible)
                    continue;

                bool any = false;
                for (int j = i + 1; j < rows.Count && rows[j] is not HeaderRow; j++)
                {
                    if (rows[j].Visibility == Visibility.Visible)
                    {
                        any = true;
                        break;
                    }
                }
                header.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void HighlightRow(int index, bool scroll = true)
        {
            if (rowIndex >= 0 && rowIndex < rows.Count)
                rows[rowIndex].IsHighlighted = false;

            rowIndex = index;

            if (rowIndex >= 0 && rowIndex < rows.Count)
            {
                rows[rowIndex].IsHighlighted = true;
                if (scroll)
                    BringRowIntoView(rowIndex);
            }
        }

        private void BringRowIntoView(int index)
        {
            // Include the preceding header (and info rows) when scrolling up
            int first = index;
            while (first > 0 && !rows[first - 1].IsSelectable)
                first--;

            rows[first].BringIntoView();
            rows[index].BringIntoView();

            // When the last selectable row is reached, show the remaining info rows too
            bool lastSelectable = !rows.Skip(index + 1).Any((r) => r.IsSelectable && r.Visibility == Visibility.Visible);
            if (lastSelectable)
                scroller.ScrollToEnd();
        }

        private void MoveSelection(int direction)
        {
            if (rows.Count == 0)
                return;

            int index = rowIndex;
            for (int i = 0; i < rows.Count; i++)
            {
                index += direction;
                if (index < 0 || index >= rows.Count)
                {
                    // Show the top of the page when moving up past the first row
                    if (index < 0)
                        scroller.ScrollToTop();
                    return;
                }

                if (rows[index].IsSelectable && rows[index].Visibility == Visibility.Visible)
                {
                    HighlightRow(index);
                    if (direction < 0 && !rows.Take(index).Any((r) => r.IsSelectable && r.Visibility == Visibility.Visible))
                        scroller.ScrollToTop();
                    return;
                }
            }
        }

        private RowBase? CurrentRow
        {
            get { return rowIndex >= 0 && rowIndex < rows.Count ? rows[rowIndex] : null; }
        }

        /// <summary>Handles gamepad and keyboard commands.</summary>
        public void HandleCommand(MenuCommand command)
        {
            if (command == MenuCommand.Toggle)
            {
                TogglePanel();
                return;
            }

            if (!IsPanelVisible)
                return;

            switch (command)
            {
                // Like SteamOS: left moves to the tab rail (unless a slider or
                // selector is focused, then it changes the value), up/down in the
                // rail switch tabs, right or A goes back into the options.
                case MenuCommand.Up:
                    if (railFocused)
                        SelectPage(Math.Max(0, pageIndex - 1));
                    else
                        MoveSelection(-1);
                    break;
                case MenuCommand.Down:
                    if (railFocused)
                        SelectPage(Math.Min(pages.Count - 1, pageIndex + 1));
                    else
                        MoveSelection(1);
                    break;
                case MenuCommand.Left:
                    if (railFocused)
                        break;
                    if (CurrentRow?.HandlesHorizontal == true)
                        CurrentRow.Adjust(-1);
                    else
                        SetRailFocus(true);
                    break;
                case MenuCommand.Right:
                    if (railFocused)
                        SetRailFocus(false);
                    else if (CurrentRow?.HandlesHorizontal == true)
                        CurrentRow.Adjust(1);
                    break;
                case MenuCommand.Accept:
                    if (railFocused)
                        SetRailFocus(false);
                    else
                        CurrentRow?.Accept();
                    break;
                case MenuCommand.Back:
                    HidePanel();
                    break;
                case MenuCommand.PreviousPage:
                    SelectPage((pageIndex - 1 + pages.Count) % pages.Count);
                    break;
                case MenuCommand.NextPage:
                    SelectPage((pageIndex + 1) % pages.Count);
                    break;
            }
        }

        #endregion

        #region Win32

        private const int GWL_EXSTYLE = -20;
        private const long WS_EX_NOACTIVATE = 0x08000000L;
        private const long WS_EX_TOOLWINDOW = 0x00000080L;
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private static readonly IntPtr HWND_TOP = IntPtr.Zero;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_SHOWWINDOW = 0x0040;
        private const int VK_LBUTTON = 0x01;
        private const int VK_RBUTTON = 0x02;

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        #endregion
    }
}
