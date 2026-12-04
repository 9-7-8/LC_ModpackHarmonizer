namespace ModpackHarmonizer.Brackens
{
    /// <summary>The CreepyBrackens page of the "harmonize" terminal menu: what it covers. Its one setting is in the settings file and LethalConfig.</summary>
    internal class Menu : PartMenu
    {
        public override void Initialization()
        {
            var leave = Leave();
            if (Safety.Off != null) { Show(Plugin.Name, Safety.Off, WithAllParts(leave)); return; }
            Show(Plugin.Name, "CreepyBrackens: its creepy Bracken sound is loaded from the folder the mod is installed in, so it plays, instead of "
                + "\"HTTP/1.1 404 Not Found\" from a folder that no longer exists." + (Safety.Done != null ? " " + Safety.Done : ""), WithAllParts(leave));
        }
    }
}
