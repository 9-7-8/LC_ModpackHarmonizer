namespace ModpackHarmonizer.Deadline
{
    /// <summary>The deadline page of the "harmonize" terminal menu: what it does in this game. Its one setting is in the settings file and LethalConfig.</summary>
    internal class Menu : PartMenu
    {
        public override void Initialization()
        {
            var leave = Leave();
            if (Safety.Off != null) { Show(Plugin.Name, Safety.Off, WithAllParts(leave)); return; }
            string text = string.Join(". ", Safety.Doing) + ".";
            if (Safety.LastResult != null) text += " Last: " + Safety.LastResult + ".";
            Show(Plugin.Name, text, WithAllParts(leave));
        }
    }
}
