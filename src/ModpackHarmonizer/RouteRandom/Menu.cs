namespace ModpackHarmonizer.RouteRandom
{
    /// <summary>The RouteRandomRedexed page of the "harmonize" terminal menu: what it covers. Its one setting is in the settings file and LethalConfig.</summary>
    internal class Menu : PartMenu
    {
        public override void Initialization()
        {
            var leave = Leave();
            if (Safety.Off != null) { Show(Plugin.Name, Safety.Off, WithAllParts(leave)); return; }
            Show(Plugin.Name, "RouteRandomRedexed: its \"route random\" and \"route randomfilterweather\" pages get an empty text instead of none, "
                + "so mods that read every terminal page can't throw on them. Routing works as before." + (Safety.Done != null ? " " + Safety.Done : ""), WithAllParts(leave));
        }
    }
}
