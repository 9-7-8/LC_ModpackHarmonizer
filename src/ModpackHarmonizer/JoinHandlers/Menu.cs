namespace ModpackHarmonizer.JoinHandlers
{
    /// <summary>The join and leave handlers page of the "harmonize" terminal menu: what it covers. Its one setting is in the settings file and LethalConfig.</summary>
    internal class Menu : PartMenu
    {
        public override void Initialization()
        {
            var leave = Leave();
            if (Safety.Off != null) { Show(Plugin.Name, Safety.Off, WithAllParts(leave)); return; }
            Show(Plugin.Name, "When a player joins or leaves, every mod's handler runs on its own, the game's first: one mod's broken handler "
                + "can't stop the others (a joining player who got no body and a black screen). Broken handlers are still named in the log."
                + (Safety.Done != null ? " " + Safety.Done : ""), WithAllParts(leave));
        }
    }
}
