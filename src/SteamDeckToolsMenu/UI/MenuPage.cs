using CommonHelpers.Modules;

namespace SteamDeckToolsMenu.UI
{
    /// <summary>A page of the side bar: one per tool, plus the menu settings.</summary>
    internal sealed class MenuPage
    {
        public required string Id { get; init; }
        public required string Title { get; init; }
        public required string IconGlyph { get; init; }

        /// <summary>Builds the current list of options (it can change when a module is enabled or disabled).</summary>
        public required Func<IReadOnlyList<ModuleOption>> BuildOptions { get; init; }

        /// <summary>Whether the rail icon should be dimmed (disabled module).</summary>
        public Func<bool>? IsDimmed { get; init; }

        /// <summary>Changes whenever the option list must be rebuilt.</summary>
        public Func<object?>? Revision { get; init; }
    }
}
