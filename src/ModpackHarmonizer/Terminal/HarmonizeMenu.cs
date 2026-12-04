using System.Linq;
using InteractiveTerminalAPI.UI;
using InteractiveTerminalAPI.UI.Cursor;
using InteractiveTerminalAPI.UI.Screen;

namespace ModpackHarmonizer
{
    /// <summary>The "harmonize" command at the ship's terminal: a page with every part (eight lines plus "Leave"). Each part's own menu opens under it.</summary>
    internal class HarmonizeMenu : TerminalMenu
    {
        internal const string Command = "harmonize";

        internal static void Register() => InteractiveTerminalManager.RegisterApplication<HarmonizeMenu>(Command, false);

        public override void Initialization() => Top();

        /// <summary>A part's page, drawn here because the part was opened from this menu.</summary>
        internal void Show(IScreen screen, BaseCursorMenu<CursorElement> cursorMenu, bool previous) => SwitchScreen(screen, cursorMenu, previous);

        internal void Top()
        {
            var lines = Part.All.Select(p => Item(p.Title + (p.Off() != null ? "  (off)" : ""), () => Open(p))).ToList();
            lines.Add(Leave());
            Show(HarmonizerPlugin.Name, "Makes your other mods work together. It does nothing on its own. Pick a part.", lines);
        }

        void Open(Part part)
        {
            var menu = part.Menu();
            menu.Host = this;
            menu.Initialization();
        }
    }
}
