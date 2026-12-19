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
            Show(Plugin.Name, "FastStartup's splash skip is blocked: the splash screens show for a few seconds, and nothing calls Unity's splash code from another thread while the game loads (that froze game starts).", WithAllParts(leave));
        }
    }
}
