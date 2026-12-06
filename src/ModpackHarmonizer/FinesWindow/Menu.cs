namespace ModpackHarmonizer.FinesWindow
{
    /// <summary>The fines window page of the "harmonize" terminal menu: what it covers. Its one setting is in the settings file and LethalConfig.</summary>
    internal class Menu : PartMenu
    {
        public override void Initialization()
        {
            var leave = Leave();
            if (Safety.Off != null) { Show(Plugin.Name, Safety.Off, WithAllParts(leave)); return; }
            Show(Plugin.Name, "The end-of-day penalty window is skipped when the day's penalty took nothing (CustomDeathPenalty's fines set to 0, "
                + "or Life Insurance covering all of it): no credits taken and no quota raise. Whenever anything is taken, it shows as before. "
                + "Credits and quota are worked out exactly as before." + (Safety.Hidden > 0 ? $" Skipped {Safety.Hidden} time(s) this session." : ""),
                WithAllParts(leave));
        }
    }
}
