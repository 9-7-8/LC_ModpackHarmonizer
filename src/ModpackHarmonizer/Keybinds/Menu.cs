using System.Linq;

namespace ModpackHarmonizer.Keybinds
{
    /// <summary>The keybinds part's page of the "harmonize" terminal menu: the keys it moved and the clashes it left.</summary>
    internal class Menu : PartMenu
    {
        public override void Initialization()
        {
            var leave = Leave();
            if (Safety.Off != null) { Show(Plugin.Name, Safety.Off, WithAllParts(leave)); return; }
            string text = "When two mods (or a mod and the game) use the same key, the newer mod's key moves to a free key near S. "
                + "The game's keys and the core mods' keys (flashlight on F) never move, nor do keys you set yourself.";
            if (!Safety.Checked) text += "\n\nNot checked yet: it checks at the main menu.";
            else
            {
                text += Safety.Moved.Count == 0 ? "\n\nNo key needed moving." : "\n\nMoved:\n" + string.Join("\n", Safety.Moved.Take(12).Select(m => "- " + m));
                if (Safety.Moved.Count > 12) text += $"\n- and {Safety.Moved.Count - 12} more (see the log)";
                if (Safety.Left.Count > 0) text += "\n\nLeft as they are:\n" + string.Join("\n", Safety.Left.Take(8).Select(m => "- " + m));
            }
            Show(Plugin.Name, text, WithAllParts(leave));
        }
    }
}
