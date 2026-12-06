namespace ModpackHarmonizer.MoonDropship
{
    /// <summary>The older moons' dropship page of the "harmonize" terminal menu: what it covers. Its one setting is in the settings file and LethalConfig.</summary>
    internal class Menu : PartMenu
    {
        public override void Initialization()
        {
            var leave = Leave();
            if (Safety.Off != null) { Show(Plugin.Name, Safety.Off, WithAllParts(leave)); return; }
            Show(Plugin.Name, "Moons made before the Company Cruiser update (Outpost 31, Crest and others): their item dropship gets a hidden "
                + "stand-in for the ropes it's missing, so it doesn't throw an error every frame (lag) and bought items are delivered there again."
                + (Safety.Done != null ? " " + Safety.Done : ""), WithAllParts(leave));
        }
    }
}
