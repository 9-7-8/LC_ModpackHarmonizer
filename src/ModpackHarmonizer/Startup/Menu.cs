namespace ModpackHarmonizer.Startup
{
    /// <summary>The startup page of the "harmonize" terminal menu: what it covers. Its one setting is in the settings file and LethalConfig.</summary>
    internal class Menu : PartMenu
    {
        public override void Initialization()
        {
            var leave = Leave();
            if (Safety.Off != null) { Show(Plugin.Name, Safety.Off, WithAllParts(leave)); return; }
            Safety.Check();   // the loop may have finished since this part started
            string seconds = Safety.ModLoadingSeconds >= 0 ? $" Mods took about {Safety.ModLoadingSeconds:0} seconds to load this time." : "";
            Show(Plugin.Name, "FastStartup: its splash-skip loop counts its Duration from when the game has finished loading (its first scene), not from when the game started, "
                + "so it keeps skipping the splash screens in a big modpack." + seconds, WithAllParts(leave));
        }
    }
}
