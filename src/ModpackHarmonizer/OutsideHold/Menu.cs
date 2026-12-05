namespace ModpackHarmonizer.OutsideHold
{
    /// <summary>The outside-spawn hold's page of the "harmonize" terminal menu.</summary>
    internal class Menu : PartMenu
    {
        public override void Initialization()
        {
            var leave = Leave();
            if (Safety.Off != null) { Show(Plugin.Name, Safety.Off, WithAllParts(leave)); return; }
            Show(Plugin.Name, $"Dangerous monsters (they go after players and hurt them) can't arrive outside before {Plugin.Until.Value}:00, "
                + "the hour vanilla's own outside monsters first can. Passive and daytime creatures aren't held. Settings: Hold until hour, Also hold, Never hold.", WithAllParts(leave));
        }
    }
}
