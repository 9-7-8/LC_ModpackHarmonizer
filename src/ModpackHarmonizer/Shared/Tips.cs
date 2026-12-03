namespace ModpackHarmonizer
{
    /// <summary>The game's HUD tip, which every part uses for its messages.</summary>
    internal static class Tips
    {
        /// <summary>Shows one tip, cut to fit the box. HUDManager.Instance must be there.</summary>
        internal static void Show(string title, string text, bool warning)
        {
            if (text.Length > 170) text = text.Substring(0, 167) + "...";
            HUDManager.Instance.DisplayTip(title, text, warning);
        }
    }
}
