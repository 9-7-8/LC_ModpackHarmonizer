namespace ModpackHarmonizer.Soundboard
{
    /// <summary>The MemeSoundboard page of the "harmonize" terminal menu: what it covers. Its one setting is in the settings file and LethalConfig.</summary>
    internal class Menu : PartMenu
    {
        public override void Initialization()
        {
            var leave = Leave();
            Show(Plugin.Name, Safety.Off ?? Safety.Done ?? "", WithAllParts(leave));
        }
    }
}
