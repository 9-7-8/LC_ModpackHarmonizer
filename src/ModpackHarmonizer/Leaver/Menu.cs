namespace ModpackHarmonizer.Leaver
{
    /// <summary>The terminal after a leaver page of the "harmonize" terminal menu: what it covers. Its one setting is in the settings file and LethalConfig.</summary>
    internal class Menu : PartMenu
    {
        public override void Initialization()
        {
            var leave = Leave();
            if (Safety.Off != null) { Show(Plugin.Name, Safety.Off, WithAllParts(leave)); return; }
            Show(Plugin.Name, "A player who leaves (or whose game freezes) while at the terminal no longer keeps it busy for everyone: "
                + "every game frees the terminal and its light when they leave, as when someone steps off it. The same for any other seat "
                + "or trigger they were locked into." + (Safety.Done != null ? " " + Safety.Done : ""), WithAllParts(leave));
        }
    }
}
