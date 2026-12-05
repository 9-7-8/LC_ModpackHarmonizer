namespace ModpackHarmonizer.KillMoney
{
    /// <summary>The kill money page of the "harmonize" terminal menu: what it covers. Its one setting is in the settings file and LethalConfig.</summary>
    internal class Menu : PartMenu
    {
        public override void Initialization()
        {
            var leave = Leave();
            if (Safety.Off != null) { Show(Plugin.Name, Safety.Off, WithAllParts(leave)); return; }
            Show(Plugin.Name, "MoneyForKills pays only for a real death (by players, traps, landmines or other monsters), once per enemy. "
                + "Daytime enemies flying away at dusk, and enemies the game or a mod removes, no longer pay.", WithAllParts(leave));
        }
    }
}
