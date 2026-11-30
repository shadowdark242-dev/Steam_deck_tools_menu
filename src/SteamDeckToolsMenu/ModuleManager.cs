using CommonHelpers;
using CommonHelpers.Modules;
using System.Windows;

namespace SteamDeckToolsMenu
{
    /// <summary>
    /// Owns all hosted tools and starts/stops them according to user settings.
    /// A failing module is disabled on its own; the rest keep running.
    /// </summary>
    internal sealed class ModuleManager : IDisposable
    {
        public IReadOnlyList<IToolModule> Modules { get; }

        // Published for Performance Overlay ("full overlay while the menu is open")
        private readonly SharedData<PowerControlSetting> menuVisibility = SharedData<PowerControlSetting>.CreateNew();

        public event Action? ModulesChanged;

        public ModuleManager(IEnumerable<IToolModule> modules)
        {
            Modules = modules.ToList();
        }

        public IToolModule? Find(string id)
        {
            return Modules.FirstOrDefault((m) => m.Id == id);
        }

        public void StartEnabled()
        {
            foreach (var module in Modules)
            {
                if (HostSettings.Default.IsModuleEnabled(module.Id))
                    TryStart(module, false);
            }
            ModulesChanged?.Invoke();
        }

        public bool IsEnabled(IToolModule module)
        {
            return HostSettings.Default.IsModuleEnabled(module.Id);
        }

        public void SetEnabled(IToolModule module, bool enabled)
        {
            if (enabled)
            {
                // Persist only when the module really started
                HostSettings.Default.SetModuleEnabled(module.Id, TryStart(module, true));
            }
            else
            {
                HostSettings.Default.SetModuleEnabled(module.Id, false);
                module.Stop();
            }

            ModulesChanged?.Invoke();
        }

        private bool TryStart(IToolModule module, bool interactive)
        {
            try
            {
                module.Start();
                return true;
            }
            catch (Exception e)
            {
                Log.TraceException("ModuleManager", module.Id, e);

                var message = String.Format(
                    "{0}: {1}\n\n{2}",
                    Loc.T(module.Title), Loc.T("could not be started and was disabled."), e.Message);

                // On application start the error is shown on the module page instead
                if (interactive)
                {
                    MessageBox.Show(message, App.TitleWithVersion,
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                return false;
            }
        }

        public void NotifyPanelVisibility(bool visible)
        {
            menuVisibility.SetValue(new PowerControlSetting()
            {
                Current = visible ? PowerControlVisible.Yes : PowerControlVisible.No
            });

            foreach (var module in Modules)
            {
                if (!module.IsRunning)
                    continue;

                try { module.OnPanelVisibilityChanged(visible); }
                catch (Exception e) { Log.TraceException("ModuleManager", module.Id, e); }
            }
        }

        public void Dispose()
        {
            // Stop in reverse order: controller first, power control last
            foreach (var module in Modules.Reverse())
            {
                try { module.Dispose(); }
                catch (Exception e) { Log.TraceException("ModuleManager", module.Id, e); }
            }
        }
    }
}
