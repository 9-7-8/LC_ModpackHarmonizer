namespace ModpackHarmonizer.Quota
{
    /// <summary>The quota page of the "harmonize" terminal menu: what it covers. Its one setting is in the settings file and LethalConfig.</summary>
    internal class Menu : PartMenu
    {
        public override void Initialization()
        {
            var leave = Leave();
            if (Safety.Off != null) { Show(Plugin.Name, Safety.Off, WithAllParts(leave)); return; }
            Show(Plugin.Name, "MoneyForKills keeps the quota until the deadline. " + Safety.Covered
                + " wait for the new quota that really starts, so the deadline still comes and nothing is given twice.", WithAllParts(leave));
        }
    }
}
