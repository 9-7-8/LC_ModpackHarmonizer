namespace ModpackHarmonizer.Tokucade
{
    /// <summary>The Tokucade Scrap page of the "harmonize" terminal menu: what it covers. Its one setting is in the settings file and LethalConfig.</summary>
    internal class Menu : PartMenu
    {
        public override void Initialization()
        {
            var leave = Leave();
            if (Safety.Off != null) { Show(Plugin.Name, Safety.Off, WithAllParts(leave)); return; }
            Show(Plugin.Name, "Tokucade Scrap: its items that came without a scan node (Golden Cheese) get one like the others, so they can be scanned "
                + "and the game no longer logs \"Scan node is missing for item!\"." + (Safety.Done != null ? " " + Safety.Done : ""), WithAllParts(leave));
        }
    }
}
