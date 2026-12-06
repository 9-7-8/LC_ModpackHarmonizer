namespace ModpackHarmonizer.MoonFilter
{
    /// <summary>The moon filter page of the "harmonize" terminal menu: what it covers. Its one setting is in the settings file and LethalConfig.</summary>
    internal class Menu : PartMenu
    {
        public override void Initialization()
        {
            var leave = Leave();
            if (Safety.Off != null) { Show(Plugin.Name, Safety.Off, WithAllParts(leave)); return; }
            Show(Plugin.Name, "LethalLevelLoader's \"filter weather\" (only moons with no weather) and \"filter price\" (only moons you can afford) "
                + "work again with DawnLib: its filter command takes them, with LethalLevelLoader's rules, and they show on the moons page. "
                + "\"filter none\" or \"filter reset\" clears them, with DawnLib's tag filters." + (Safety.Now() is string now ? " Now: " + now + "." : ""),
                WithAllParts(leave));
        }
    }
}
