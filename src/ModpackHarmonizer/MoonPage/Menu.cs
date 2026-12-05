namespace ModpackHarmonizer.MoonPage
{
    /// <summary>The moon page part's page of the "harmonize" terminal menu: what it covers. Its one setting is in the settings file and LethalConfig.</summary>
    internal class Menu : PartMenu
    {
        public override void Initialization()
        {
            var leave = Leave();
            if (Safety.Off != null) { Show(Plugin.Name, Safety.Off, WithAllParts(leave)); return; }
            Show(Plugin.Name, "Brutal Company Minus: the moons page starts with one line that says what its numbers next to each moon mean "
                + "(today's weather there: how much more or less each piece of scrap is worth, and how many pieces there are).", WithAllParts(leave));
        }
    }
}
