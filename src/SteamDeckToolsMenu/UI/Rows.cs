using CommonHelpers;
using CommonHelpers.Modules;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace SteamDeckToolsMenu.UI
{
    /// <summary>
    /// A single entry of a page. Rows are built in code from <see cref="ModuleOption"/>
    /// and can be driven by mouse/touch as well as by the gamepad
    /// (<see cref="Accept"/>, <see cref="Adjust"/>).
    /// </summary>
    internal abstract class RowBase : Border
    {
        protected readonly Grid Layout = new Grid();
        protected readonly TextBlock LabelText;
        protected readonly TextBlock DescriptionText;
        private bool highlighted;

        public ModuleOption Option { get; }

        /// <summary>Raised when the row is clicked/touched, so the page can move the gamepad cursor.</summary>
        public event Action<RowBase>? Pointed;

        public virtual bool IsSelectable => true;

        /// <summary>True when left/right change the value (sliders, selectors).
        /// Otherwise left moves the gamepad focus to the tab rail.</summary>
        public virtual bool HandlesHorizontal => false;

        public bool IsHighlighted
        {
            get => highlighted;
            set
            {
                highlighted = value;
                UpdateBackground();
            }
        }

        protected RowBase(ModuleOption option)
        {
            Option = option;

            Padding = Theme.RowPadding;
            BorderBrush = Theme.Separator;
            BorderThickness = new Thickness(0, 0, 0, 1);
            Background = Brushes.Transparent;
            Child = Layout;

            Layout.ColumnDefinitions.Add(new ColumnDefinition() { Width = new GridLength(1, GridUnitType.Star) });
            Layout.ColumnDefinitions.Add(new ColumnDefinition() { Width = GridLength.Auto });
            Layout.RowDefinitions.Add(new RowDefinition() { Height = GridLength.Auto });
            Layout.RowDefinitions.Add(new RowDefinition() { Height = GridLength.Auto });
            Layout.RowDefinitions.Add(new RowDefinition() { Height = GridLength.Auto });

            LabelText = new TextBlock()
            {
                Text = Loc.T(option.Label),
                Foreground = Theme.Text,
                FontFamily = Theme.Font,
                FontSize = Theme.LabelSize,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Layout.Children.Add(LabelText);

            DescriptionText = new TextBlock()
            {
                Text = Loc.T(option.Description ?? ""),
                Foreground = Theme.TextSecondary,
                FontFamily = Theme.Font,
                FontSize = Theme.DescriptionSize,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 6, 0, 0),
                Visibility = option.Description is null ? Visibility.Collapsed : Visibility.Visible
            };
            Grid.SetRow(DescriptionText, 2);
            Grid.SetColumnSpan(DescriptionText, 2);
            Layout.Children.Add(DescriptionText);

            MouseEnter += delegate { UpdateBackground(); };
            MouseLeave += delegate { UpdateBackground(); };
            PreviewMouseLeftButtonDown += delegate { if (IsSelectable) Pointed?.Invoke(this); };
        }

        private void UpdateBackground()
        {
            if (highlighted)
                Background = Theme.RowHighlight;
            else if (IsMouseOver && IsSelectable)
                Background = Theme.RowHover;
            else
                Background = Brushes.Transparent;
        }

        /// <summary>Reads current values from the module.</summary>
        public virtual void Refresh()
        {
            Visibility = Option.Visible ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>Gamepad A.</summary>
        public virtual void Accept()
        {
        }

        /// <summary>Gamepad left/right.</summary>
        public virtual void Adjust(int direction)
        {
        }

        protected static void Guard(string what, Action action)
        {
            try
            {
                action();
            }
            catch (ModuleFatalException e)
            {
                MessageBox.Show(e.Message, e.Title ?? App.TitleWithVersion, MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (Exception e)
            {
                Log.TraceException("UI", what, e);
            }
        }

        protected static T? Safe<T>(Func<T?> func)
        {
            try { return func(); }
            catch { return default; }
        }

        public static RowBase Create(ModuleOption option)
        {
            switch (option)
            {
                case HeaderOption header:
                    return new HeaderRow(header);
                case ToggleOption toggle:
                    return new ToggleRow(toggle, () => toggle.Get(), toggle.Set);
                case ActionOption action:
                    return new ActionRow(action);
                case InfoOption info:
                    return new InfoRow(info);
                case ChoiceOption choice:
                    return CreateChoice(choice);
                default:
                    throw new ArgumentException("Unknown option type: " + option.GetType().Name);
            }
        }

        private static readonly string[][] BooleanPairs =
        {
            new[] { "Yes", "No" },
            new[] { "On", "Off" },
            new[] { "Enabled", "Disabled" },
            new[] { "True", "False" },
        };

        private static RowBase CreateChoice(ChoiceOption choice)
        {
            var style = choice.Style;
            var choices = Safe(() => choice.Choices()) ?? new List<string>();

            if (style == ChoiceStyle.Auto)
            {
                if (IsBoolean(choices, out _))
                    style = ChoiceStyle.Toggle;
                else if (choices.Count > 2 && choices.Count(IsNumeric) >= choices.Count - 1)
                    style = ChoiceStyle.Slider;
                else
                    style = ChoiceStyle.Selector;
            }

            switch (style)
            {
                case ChoiceStyle.Toggle:
                    return new ToggleRow(choice,
                        () =>
                        {
                            var current = choice.Get();
                            if (current is null)
                                return null;
                            IsBoolean(choice.Choices(), out var onValue);
                            return current == onValue;
                        },
                        (value) =>
                        {
                            var list = choice.Choices();
                            IsBoolean(list, out var onValue);
                            var offValue = list.FirstOrDefault((c) => c != onValue);
                            var target = value ? onValue : offValue;
                            if (target is not null)
                                choice.Set(target);
                        });

                case ChoiceStyle.Slider:
                    return new SliderRow(choice);

                default:
                    return new SelectorRow(choice);
            }
        }

        private static bool IsBoolean(IReadOnlyList<string> choices, out string? onValue)
        {
            onValue = null;
            if (choices.Count != 2)
                return false;

            foreach (var pair in BooleanPairs)
            {
                if (choices.Contains(pair[0]) && choices.Contains(pair[1]))
                {
                    onValue = pair[0];
                    return true;
                }
            }
            return false;
        }

        private static bool IsNumeric(string value)
        {
            return value.Length > 0 && char.IsDigit(value[0]);
        }
    }

    internal sealed class HeaderRow : RowBase
    {
        public override bool IsSelectable => false;

        public HeaderRow(HeaderOption option) : base(option)
        {
            BorderThickness = new Thickness(0);
            Padding = new Thickness(Theme.SidePadding, 20, Theme.SidePadding, 6);
            LabelText.Text = Loc.T(option.Label).ToUpperInvariant();
            LabelText.FontSize = Theme.HeaderSize;
            LabelText.FontWeight = FontWeights.SemiBold;
            LabelText.Foreground = Theme.TextDim;
        }
    }

    internal sealed class InfoRow : RowBase
    {
        private readonly InfoOption info;
        private readonly TextBlock valueText;

        public override bool IsSelectable => false;

        public InfoRow(InfoOption option) : base(option)
        {
            info = option;
            LabelText.FontSize = Theme.LabelSize - 2;
            LabelText.Foreground = Theme.TextSecondary;

            valueText = new TextBlock()
            {
                Foreground = Theme.Text,
                FontFamily = Theme.Font,
                FontSize = Theme.LabelSize - 2,
                VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = TextAlignment.Right,
                Margin = new Thickness(12, 0, 0, 0)
            };
            Grid.SetColumn(valueText, 1);
            Layout.Children.Add(valueText);
        }

        public override void Refresh()
        {
            base.Refresh();
            if (Visibility != Visibility.Visible)
                return;

            var value = Safe(() => info.Value());
            if (value is null)
            {
                Visibility = Visibility.Collapsed;
                return;
            }
            valueText.Text = Loc.T(value);
        }
    }

    internal sealed class ToggleRow : RowBase
    {
        private readonly Func<bool?> get;
        private readonly Action<bool> set;
        private readonly Border track;
        private readonly Ellipse knob;
        private bool? value;

        public ToggleRow(ModuleOption option, Func<bool?> get, Action<bool> set) : base(option)
        {
            this.get = get;
            this.set = set;

            knob = new Ellipse()
            {
                Width = 24,
                Height = 24,
                Fill = Theme.Knob,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(3)
            };
            track = new Border()
            {
                Width = 58,
                Height = 30,
                CornerRadius = new CornerRadius(15),
                Background = Theme.SwitchOff,
                Child = knob,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0)
            };
            Grid.SetColumn(track, 1);
            Layout.Children.Add(track);

            Cursor = Cursors.Hand;
            MouseLeftButtonUp += delegate { Accept(); };
        }

        public override void Refresh()
        {
            base.Refresh();
            if (Visibility != Visibility.Visible)
                return;

            value = Safe(get);
            Render();
        }

        private void Render()
        {
            bool on = value == true;
            track.Background = on ? Theme.Accent : Theme.SwitchOff;
            knob.HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            track.Opacity = value is null ? 0.4 : 1.0;
        }

        private void SetValue(bool newValue)
        {
            Guard(Option.Label, () => set(newValue));
            Refresh();
        }

        public override void Accept()
        {
            SetValue(value != true);
        }

        public override void Adjust(int direction)
        {
            SetValue(direction > 0);
        }
    }

    internal sealed class SelectorRow : RowBase
    {
        public override bool HandlesHorizontal => true;

        private readonly ChoiceOption choice;
        private readonly TextBlock valueText;
        private readonly TextBlock hintText;
        private IReadOnlyList<string> choices = new List<string>();
        private string? current;

        public SelectorRow(ChoiceOption option) : base(option)
        {
            choice = option;

            var panel = new StackPanel()
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0)
            };

            var left = CreateChevron("", -1);
            valueText = new TextBlock()
            {
                Foreground = Theme.Text,
                FontFamily = Theme.Font,
                FontSize = Theme.LabelSize,
                VerticalAlignment = VerticalAlignment.Center,
                MinWidth = 60,
                MaxWidth = 190,
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(6, 0, 6, 0)
            };
            var right = CreateChevron("", 1);

            panel.Children.Add(left);
            panel.Children.Add(valueText);
            panel.Children.Add(right);
            Grid.SetColumn(panel, 1);
            Layout.Children.Add(panel);

            hintText = new TextBlock()
            {
                Foreground = Theme.Accent,
                FontFamily = Theme.Font,
                FontSize = Theme.DescriptionSize,
                Margin = new Thickness(0, 4, 0, 0),
                Visibility = Visibility.Collapsed
            };
            Grid.SetRow(hintText, 1);
            Grid.SetColumnSpan(hintText, 2);
            Layout.Children.Add(hintText);
        }

        private TextBlock CreateChevron(string glyph, int direction)
        {
            var chevron = new TextBlock()
            {
                Text = glyph,
                FontFamily = Theme.IconFont,
                FontSize = 16,
                Foreground = Theme.TextSecondary,
                Padding = new Thickness(10, 8, 10, 8),
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand,
                Background = Brushes.Transparent
            };
            chevron.MouseLeftButtonUp += (s, e) =>
            {
                Adjust(direction);
                e.Handled = true;
            };
            return chevron;
        }

        public override void Refresh()
        {
            base.Refresh();
            if (Visibility != Visibility.Visible)
                return;

            choices = Safe(() => choice.Choices()) ?? new List<string>();
            current = Safe(() => choice.Get());
            valueText.Text = current is null ? "—" : Loc.T(current);

            var hint = choice.Hint is null ? null : Safe(() => choice.Hint());
            hintText.Text = Loc.T(hint ?? "");
            hintText.Visibility = hint is null ? Visibility.Collapsed : Visibility.Visible;
        }

        public override void Accept()
        {
            Adjust(1);
        }

        public override void Adjust(int direction)
        {
            if (choices.Count == 0)
                return;

            int index = current is null ? -1 : choices.ToList().IndexOf(current);
            if (index < 0)
                index = direction > 0 ? 0 : choices.Count - 1;
            else
                index = (index + direction + choices.Count) % choices.Count;

            var target = choices[index];
            Guard(Option.Label, () => choice.Set(target));
            current = target;
            valueText.Text = Loc.T(target);
            Dispatcher.BeginInvoke(Refresh, System.Windows.Threading.DispatcherPriority.Background);
        }
    }

    internal sealed class SliderRow : RowBase
    {
        public override bool HandlesHorizontal => true;

        private const double ThumbSize = 26;
        private const int MaxTickLabels = 8;

        private readonly ChoiceOption choice;
        private readonly TextBlock valueText;
        private readonly TextBlock hintText;
        private readonly Grid trackArea;
        private readonly Border trackFill;
        private readonly Ellipse thumb;
        private readonly Canvas ticks;

        private IReadOnlyList<string> choices = new List<string>();
        private int index = -1;
        private int? dragIndex;

        public SliderRow(ChoiceOption option) : base(option)
        {
            choice = option;

            valueText = new TextBlock()
            {
                Foreground = Theme.Text,
                FontFamily = Theme.Font,
                FontSize = Theme.LabelSize,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0)
            };
            Grid.SetColumn(valueText, 1);
            Layout.Children.Add(valueText);

            var sliderPanel = new StackPanel() { Margin = new Thickness(0, 10, 0, 0) };
            Grid.SetRow(sliderPanel, 1);
            Grid.SetColumnSpan(sliderPanel, 2);
            Layout.Children.Add(sliderPanel);

            trackArea = new Grid()
            {
                Height = ThumbSize + 4,
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand
            };
            trackArea.Children.Add(new Border()
            {
                Height = 6,
                CornerRadius = new CornerRadius(3),
                Background = Theme.TrackOff,
                Margin = new Thickness(ThumbSize / 2, 0, ThumbSize / 2, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            trackFill = new Border()
            {
                Height = 6,
                CornerRadius = new CornerRadius(3),
                Background = Theme.Accent,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(ThumbSize / 2, 0, 0, 0)
            };
            trackArea.Children.Add(trackFill);
            thumb = new Ellipse()
            {
                Width = ThumbSize,
                Height = ThumbSize,
                Fill = Theme.Knob,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center
            };
            trackArea.Children.Add(thumb);
            sliderPanel.Children.Add(trackArea);

            ticks = new Canvas() { Margin = new Thickness(0, 4, 0, 0), Height = 18, ClipToBounds = false };
            sliderPanel.Children.Add(ticks);

            hintText = new TextBlock()
            {
                Foreground = Theme.Accent,
                FontFamily = Theme.Font,
                FontSize = Theme.DescriptionSize,
                Margin = new Thickness(0, 4, 0, 0),
                Visibility = Visibility.Collapsed
            };
            sliderPanel.Children.Add(hintText);

            trackArea.SizeChanged += delegate { Render(); };
            trackArea.MouseLeftButtonDown += (s, e) =>
            {
                trackArea.CaptureMouse();
                dragIndex = IndexAt(e.GetPosition(trackArea).X);
                Render();
                e.Handled = true;
            };
            trackArea.MouseMove += (s, e) =>
            {
                if (!trackArea.IsMouseCaptured)
                    return;
                dragIndex = IndexAt(e.GetPosition(trackArea).X);
                Render();
            };
            trackArea.MouseLeftButtonUp += (s, e) =>
            {
                if (!trackArea.IsMouseCaptured)
                    return;
                trackArea.ReleaseMouseCapture();
                var target = dragIndex;
                dragIndex = null;
                if (target is not null)
                    Apply(target.Value);
                e.Handled = true;
            };
            trackArea.LostMouseCapture += delegate
            {
                if (dragIndex is null)
                    return;
                var target = dragIndex.Value;
                dragIndex = null;
                Apply(target);
            };
        }

        private int IndexAt(double x)
        {
            if (choices.Count <= 1)
                return 0;
            double usable = Math.Max(1, trackArea.ActualWidth - ThumbSize);
            double fraction = Math.Clamp((x - ThumbSize / 2) / usable, 0, 1);
            return (int)Math.Round(fraction * (choices.Count - 1));
        }

        public override void Refresh()
        {
            base.Refresh();
            if (Visibility != Visibility.Visible || dragIndex is not null)
                return;

            var newChoices = Safe(() => choice.Choices()) ?? new List<string>();
            if (!newChoices.SequenceEqual(choices))
            {
                choices = newChoices;
                BuildTicks();
            }

            var current = Safe(() => choice.Get());
            index = current is null ? -1 : choices.ToList().IndexOf(current);
            valueText.Text = current is null ? "—" : Loc.T(current);

            var hint = choice.Hint is null ? null : Safe(() => choice.Hint());
            hintText.Text = Loc.T(hint ?? "");
            hintText.Visibility = hint is null ? Visibility.Collapsed : Visibility.Visible;

            Render();
        }

        private void BuildTicks()
        {
            ticks.Children.Clear();
            ticks.Visibility = choices.Count > 1 && choices.Count <= MaxTickLabels ? Visibility.Visible : Visibility.Collapsed;
            if (ticks.Visibility != Visibility.Visible)
                return;

            // Labels are positioned under the thumb centers, like SteamOS.
            for (int i = 0; i < choices.Count; i++)
            {
                var label = new TextBlock()
                {
                    Text = Loc.T(choices[i]).ToUpperInvariant(),
                    Foreground = Theme.TextSecondary,
                    FontFamily = Theme.Font,
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    Tag = i
                };
                ticks.Children.Add(label);
            }
        }

        private void Render()
        {
            int shown = dragIndex ?? index;
            double usable = Math.Max(0, trackArea.ActualWidth - ThumbSize);
            double fraction = choices.Count > 1 && shown >= 0 ? (double)shown / (choices.Count - 1) : 0;

            thumb.Visibility = shown >= 0 ? Visibility.Visible : Visibility.Hidden;
            thumb.Margin = new Thickness(fraction * usable, 0, 0, 0);
            trackFill.Width = Math.Max(0, fraction * usable);

            if (dragIndex is not null && dragIndex.Value < choices.Count)
                valueText.Text = Loc.T(choices[dragIndex.Value]);

            // Labels that do not fit next to each other are hidden (the value is shown above)
            double slot = choices.Count > 1 ? usable / (choices.Count - 1) : usable;
            bool fits = true;
            foreach (TextBlock label in ticks.Children)
            {
                label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                if (label.DesiredSize.Width + 6 > slot)
                    fits = false;
            }
            ticks.Visibility = fits && usable > 0 && choices.Count > 1 && choices.Count <= MaxTickLabels
                ? Visibility.Visible : Visibility.Collapsed;

            foreach (TextBlock label in ticks.Children)
            {
                int i = (int)label.Tag;
                double center = ThumbSize / 2 + (choices.Count > 1 ? (double)i / (choices.Count - 1) * usable : 0);
                label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                double width = label.DesiredSize.Width;
                double left = Math.Clamp(center - width / 2, 0, Math.Max(0, trackArea.ActualWidth - width));
                Canvas.SetLeft(label, left);
                label.Foreground = i == shown ? Theme.Text : Theme.TextSecondary;
            }
        }

        private void Apply(int newIndex)
        {
            if (newIndex < 0 || newIndex >= choices.Count)
                return;

            var target = choices[newIndex];
            Guard(Option.Label, () => choice.Set(target));
            index = newIndex;
            valueText.Text = Loc.T(target);
            Render();
            Dispatcher.BeginInvoke(Refresh, System.Windows.Threading.DispatcherPriority.Background);
        }

        public override void Adjust(int direction)
        {
            if (choices.Count == 0)
                return;

            int start = index < 0 ? (direction > 0 ? -1 : choices.Count) : index;
            int target = Math.Clamp(start + direction, 0, choices.Count - 1);
            if (target != index)
                Apply(target);
        }

        public override void Accept()
        {
            // A on a slider moves to the next stop, wrapping around
            if (choices.Count == 0)
                return;
            Apply(index + 1 >= choices.Count ? 0 : index + 1);
        }
    }

    internal sealed class ActionRow : RowBase
    {
        private readonly ActionOption action;

        public ActionRow(ActionOption option) : base(option)
        {
            action = option;

            var button = new Border()
            {
                Background = Theme.ButtonBackground,
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(18, 6, 18, 6),
                Margin = new Thickness(12, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand,
                Child = new TextBlock()
                {
                    Text = Loc.T(option.ButtonText),
                    Foreground = Theme.Text,
                    FontFamily = Theme.Font,
                    FontSize = Theme.DescriptionSize + 1,
                    FontWeight = FontWeights.SemiBold
                }
            };
            button.MouseEnter += delegate { button.Background = Theme.ButtonHover; };
            button.MouseLeave += delegate { button.Background = Theme.ButtonBackground; };
            Grid.SetColumn(button, 1);
            Layout.Children.Add(button);

            Cursor = Cursors.Hand;
            MouseLeftButtonUp += delegate { Accept(); };
        }

        public override void Accept()
        {
            // Let the UI update (highlight) before possibly opening a modal dialog
            Dispatcher.BeginInvoke(() => Guard(Option.Label, action.Invoke));
        }
    }
}
