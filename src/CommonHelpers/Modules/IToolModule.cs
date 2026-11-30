namespace CommonHelpers.Modules
{
    /// <summary>
    /// A tool hosted by the Steam Deck Tools Menu. Every former stand-alone
    /// application (Power Control, Performance Overlay, Fan Control,
    /// Steam Controller) is exposed through this interface and can be
    /// started and stopped independently at runtime.
    /// </summary>
    public interface IToolModule : IDisposable
    {
        /// <summary>Stable identifier, used for settings keys.</summary>
        string Id { get; }

        /// <summary>Human readable title shown in the side bar.</summary>
        string Title { get; }

        /// <summary>One line description shown in settings.</summary>
        string Description { get; }

        /// <summary>Glyph from the "Segoe Fluent Icons" / "Segoe MDL2 Assets" font.</summary>
        string IconGlyph { get; }

        bool IsRunning { get; }

        /// <summary>Last error that stopped the module, if any.</summary>
        string? LastError { get; }

        /// <summary>
        /// Starts the module. Must be called on the UI thread.
        /// Throws if the module cannot run on this device.
        /// </summary>
        void Start();

        /// <summary>Stops the module and reverts hardware to safe defaults.</summary>
        void Stop();

        /// <summary>
        /// Options shown in the module page. The list is static; individual
        /// options decide on their own visibility and values at refresh time.
        /// </summary>
        IReadOnlyList<ModuleOption> Options { get; }

        /// <summary>Called by the host whenever the side bar is shown or hidden.</summary>
        void OnPanelVisibilityChanged(bool visible);
    }
}
