namespace ModpackHarmonizer.Clownfish
{
    /// <summary>The Surfaced clownfish page of the "harmonize" terminal menu: what it covers. Its one setting is in the settings file and LethalConfig.</summary>
    internal class Menu : PartMenu
    {
        public override void Initialization()
        {
            var leave = Leave();
            if (Safety.Off != null) { Show(Plugin.Name, Safety.Off, WithAllParts(leave)); return; }
            Show(Plugin.Name, "Surfaced: a clownfish buff or debuff (faster, higher jumps, longer reach, frozen look or movement, the death boost) "
                + "is taken back if the fish goes away before it ends, and at the end of the round, so nobody stays fast for good."
                + (Safety.Done != null ? " " + Safety.Done : ""), WithAllParts(leave));
        }
    }
}
