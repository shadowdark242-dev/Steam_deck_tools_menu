namespace PowerControl
{
    /// <summary>
    /// In the upstream project this class was the tray application.
    /// In Steam Deck Tools Menu the UI is provided by the host, see
    /// <see cref="PowerControlModule"/>. Only shared constants are kept here.
    /// </summary>
    internal static class Controller
    {
        public const String Title = "Power Control";
        public static readonly String TitleWithVersion = Title + " v" + CommonHelpers.Instance.ProductVersion;
    }
}
