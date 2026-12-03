using System.Collections.Generic;
using InteractiveTerminalAPI.UI.Cursor;
using InteractiveTerminalAPI.UI.Screen;

namespace ModpackHarmonizer
{
    /// <summary>A part's terminal menu. Typed by its old command ("firing", "tweaks") it works on its own, exactly as before. Opened
    /// from the "harmonize" page, it draws its pages there instead, and its first page gets a line back to the list of parts.</summary>
    internal abstract class PartMenu : TerminalMenu
    {
        /// <summary>The "harmonize" menu it was opened from, or null if it was typed by its own command.</summary>
        internal HarmonizeMenu Host;

        protected override void SwitchScreen(IScreen screen, BaseCursorMenu<CursorElement> cursorMenu, bool previous)
        {
            if (Host != null) Host.Show(screen, cursorMenu, previous);
            else base.SwitchScreen(screen, cursorMenu, previous);
        }

        /// <summary>Adds "All parts" before the last line ("Leave") of a part's first page, when it was opened from "harmonize".</summary>
        protected void AddAllParts(List<CursorElement> lines)
        {
            if (Host == null) return;
            lines.Insert(System.Math.Max(0, lines.Count - 1), CursorElement.Create("All parts", "", Host.Top));
        }

        /// <summary>A page with only "Leave" (and "All parts", when opened from "harmonize").</summary>
        protected List<CursorElement> WithAllParts(CursorElement leave)
        {
            var lines = new List<CursorElement> { leave };
            AddAllParts(lines);
            return lines;
        }
    }
}
