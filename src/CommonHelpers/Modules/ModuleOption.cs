namespace CommonHelpers.Modules
{
    /// <summary>
    /// UI-agnostic description of a single entry in a module page.
    /// The host polls these delegates while the panel is visible.
    /// </summary>
    public abstract class ModuleOption
    {
        public required string Label { get; init; }
        public string? Description { get; init; }

        /// <summary>Returns false to hide the option (for example unsupported hardware).</summary>
        public Func<bool>? IsVisible { get; init; }

        public bool Visible
        {
            get
            {
                try { return IsVisible?.Invoke() ?? true; }
                catch { return false; }
            }
        }
    }

    /// <summary>Section title.</summary>
    public sealed class HeaderOption : ModuleOption
    {
    }

    /// <summary>On/off switch.</summary>
    public sealed class ToggleOption : ModuleOption
    {
        public required Func<bool?> Get { get; init; }
        public required Action<bool> Set { get; init; }
    }

    public enum ChoiceStyle
    {
        /// <summary>Host decides: numeric values become a slider, two-state values a toggle.</summary>
        Auto,
        Slider,
        Selector,
        Toggle
    }

    /// <summary>Selection from a list of values.</summary>
    public sealed class ChoiceOption : ModuleOption
    {
        public required Func<IReadOnlyList<string>> Choices { get; init; }
        public required Func<string?> Get { get; init; }
        public required Action<string> Set { get; init; }
        public ChoiceStyle Style { get; init; } = ChoiceStyle.Auto;

        /// <summary>Optional extra text, e.g. "(profile: 10W)".</summary>
        public Func<string?>? Hint { get; init; }
    }

    /// <summary>Button that runs an action.</summary>
    public sealed class ActionOption : ModuleOption
    {
        public required string ButtonText { get; init; }
        public required Action Invoke { get; init; }
    }

    /// <summary>Read-only value.</summary>
    public sealed class InfoOption : ModuleOption
    {
        public required Func<string?> Value { get; init; }
    }
}
