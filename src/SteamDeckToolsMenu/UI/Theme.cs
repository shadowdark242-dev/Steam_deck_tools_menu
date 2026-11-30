using System.Windows;
using System.Windows.Media;

namespace SteamDeckToolsMenu.UI
{
    /// <summary>Colors and sizes inspired by the SteamOS Quick Access menu.</summary>
    internal static class Theme
    {
        public static readonly Brush RailBackground = Freeze(new SolidColorBrush(Color.FromRgb(0x0B, 0x0E, 0x12)));
        public static readonly Brush RailSelected = Freeze(new SolidColorBrush(Color.FromRgb(0x23, 0x26, 0x2E)));
        public static readonly Brush PanelBackground = Freeze(new SolidColorBrush(Color.FromRgb(0x0E, 0x12, 0x18)));
        public static readonly Brush FooterBackground = Freeze(new SolidColorBrush(Color.FromRgb(0x00, 0x00, 0x00)));
        public static readonly Brush RowHighlight = Freeze(new SolidColorBrush(Color.FromRgb(0x3B, 0x40, 0x48)));
        public static readonly Brush RowHover = Freeze(new SolidColorBrush(Color.FromRgb(0x1C, 0x21, 0x28)));
        public static readonly Brush Separator = Freeze(new SolidColorBrush(Color.FromRgb(0x23, 0x27, 0x2E)));

        public static readonly Brush Accent = Freeze(new SolidColorBrush(Color.FromRgb(0x1A, 0x9F, 0xFF)));
        public static readonly Brush TrackOff = Freeze(new SolidColorBrush(Color.FromRgb(0x23, 0x27, 0x2E)));
        public static readonly Brush SwitchOff = Freeze(new SolidColorBrush(Color.FromRgb(0x3C, 0x41, 0x4A)));
        public static readonly Brush Knob = Brushes.White;
        public static readonly Brush ButtonBackground = Freeze(new SolidColorBrush(Color.FromRgb(0x3D, 0x44, 0x50)));
        public static readonly Brush ButtonHover = Freeze(new SolidColorBrush(Color.FromRgb(0x4E, 0x56, 0x63)));

        public static readonly Brush Text = Brushes.White;
        public static readonly Brush TextSecondary = Freeze(new SolidColorBrush(Color.FromRgb(0xDC, 0xDE, 0xDF)));
        public static readonly Brush TextDim = Freeze(new SolidColorBrush(Color.FromRgb(0x8B, 0x92, 0x9A)));
        public static readonly Brush Warning = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0xB0, 0x3A)));

        public static readonly FontFamily Font = new FontFamily("Segoe UI Variable Text, Segoe UI");
        public static readonly FontFamily IconFont = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

        public const double RailWidth = 72;
        public const double TitleSize = 26;
        public const double LabelSize = 18;
        public const double DescriptionSize = 14;
        public const double HeaderSize = 13;
        public const double SidePadding = 22;

        private static Brush Freeze(Brush brush)
        {
            brush.Freeze();
            return brush;
        }

        public static Thickness RowPadding => new Thickness(SidePadding, 12, SidePadding, 12);
    }
}
