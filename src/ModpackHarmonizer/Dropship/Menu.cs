namespace ModpackHarmonizer.Dropship
{
    /// <summary>The FasterItemDropship page of the "harmonize" terminal menu: what it covers. Its one setting is in the settings file and LethalConfig.</summary>
    internal class Menu : PartMenu
    {
        public override void Initialization()
        {
            var leave = Leave();
            if (Safety.Off != null) { Show(Plugin.Name, Safety.Off, WithAllParts(leave)); return; }
            Show(Plugin.Name, "FasterItemDropship: when it has no copy of the ship's terminal, it gets the one the dropship uses, so it no longer "
                + "throws an error every frame on a moon and the dropship is faster again." + (Safety.Done != null ? " " + Safety.Done : ""), WithAllParts(leave));
        }
    }
}
