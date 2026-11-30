using System.Windows.Forms;

namespace SteamDeckToolsMenu.UI
{
    /// <summary>Notification area icon: opens the menu and quickly toggles tools.</summary>
    internal sealed class TrayIcon : IDisposable
    {
        private readonly NotifyIcon notifyIcon;
        private readonly ModuleManager modules;
        private readonly SidebarWindow sidebar;

        public TrayIcon(ModuleManager modules, SidebarWindow sidebar)
        {
            this.modules = modules;
            this.sidebar = sidebar;

            var menu = new ContextMenuStrip();
            menu.Opening += delegate { BuildMenu(menu); };
            BuildMenu(menu);

            notifyIcon = new NotifyIcon()
            {
                Icon = LoadIcon(),
                Text = App.TitleWithVersion,
                ContextMenuStrip = menu,
                Visible = true
            };
            notifyIcon.MouseClick += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                    sidebar.TogglePanel();
            };
        }

        private static System.Drawing.Icon LoadIcon()
        {
            try
            {
                var path = Environment.ProcessPath;
                if (path is not null)
                {
                    var icon = System.Drawing.Icon.ExtractAssociatedIcon(path);
                    if (icon is not null)
                        return icon;
                }
            }
            catch
            {
            }
            return System.Drawing.SystemIcons.Application;
        }

        private void BuildMenu(ContextMenuStrip menu)
        {
            menu.Items.Clear();

            var open = new ToolStripMenuItem(Loc.T("Open Menu")) { Font = new System.Drawing.Font(menu.Font, System.Drawing.FontStyle.Bold) };
            open.Click += delegate { sidebar.ShowPanel(); };
            menu.Items.Add(open);
            menu.Items.Add(new ToolStripSeparator());

            foreach (var module in modules.Modules)
            {
                var m = module;
                var item = new ToolStripMenuItem(Loc.T(m.Title)) { Checked = m.IsRunning };
                item.Click += delegate { modules.SetEnabled(m, !m.IsRunning); };
                menu.Items.Add(item);
            }

            menu.Items.Add(new ToolStripSeparator());

            var exit = new ToolStripMenuItem(Loc.T("Exit"));
            exit.Click += delegate { ((App)System.Windows.Application.Current).ExitApplication(); };
            menu.Items.Add(exit);
        }

        public void ShowBalloon(string message, bool warning)
        {
            notifyIcon.ShowBalloonTip(3000, App.Title, message, warning ? ToolTipIcon.Warning : ToolTipIcon.Info);
        }

        public void Dispose()
        {
            notifyIcon.Visible = false;
            notifyIcon.Dispose();
        }
    }
}
