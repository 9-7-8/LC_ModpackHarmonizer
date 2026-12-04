namespace ModpackHarmonizer.Saving
{
    /// <summary>The saving page of the "harmonize" terminal menu: what it covers. It has no settings and no command of its own.</summary>
    internal class Menu : PartMenu
    {
        public override void Initialization()
        {
            var leave = Leave();
            if (Safety.Off != null) { Show(Plugin.Name, Safety.Off, WithAllParts(leave)); return; }
            Show(Plugin.Name, "ReservedItemSlotCore: its save hook is skipped when the game saves while quitting (it used to log an error then). "
                + $"Skipped this session: {Safety.Skipped}.", WithAllParts(leave));
        }
    }
}
