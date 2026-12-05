namespace ModpackHarmonizer.Insurance
{
    /// <summary>The death fines page of the "harmonize" terminal menu: what it covers. Its one setting is in the settings file and LethalConfig.</summary>
    internal class Menu : PartMenu
    {
        public override void Initialization()
        {
            var leave = Leave();
            if (Safety.Off != null) { Show(Plugin.Name, Safety.Off, WithAllParts(leave)); return; }
            Show(Plugin.Name, "CustomDeathPenalty sets the fine for dead players until Lategame Upgrades' Life Insurance is bought; then Life Insurance "
                + "is applied on top of it, whichever way charges less: the fine cut by its percentage, or the fine minus the saving it gives "
                + "in the vanilla game. Never below 0.", WithAllParts(leave));
        }
    }
}
