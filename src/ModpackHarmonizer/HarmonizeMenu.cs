using System.Collections.Generic;
using System.Linq;
using InteractiveTerminalAPI.UI;
using InteractiveTerminalAPI.UI.Application;
using InteractiveTerminalAPI.UI.Cursor;
using InteractiveTerminalAPI.UI.Screen;

namespace ModpackHarmonizer
{
    /// <summary>A part's terminal menu. Typed by its old command ("firing", "tweaks") it works on its own, exactly as before. Opened
    /// from the "harmonize" page, it draws its pages there instead, and its first page gets a line back to the list of parts.</summary>
    internal abstract class PartMenu : InteractiveTerminalApplication<CursorElement>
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

    /// <summary>The "harmonize" command at the ship's terminal: a page with the three parts. Each part's own menu opens under it.</summary>
    internal class HarmonizeMenu : InteractiveTerminalApplication<CursorElement>
    {
        internal const string Command = "harmonize";

        internal static void Register() => InteractiveTerminalManager.RegisterApplication<HarmonizeMenu>(Command, false);

        public override void Initialization() => Top();

        internal void Show(IScreen screen, BaseCursorMenu<CursorElement> cursorMenu, bool previous) => SwitchScreen(screen, cursorMenu, previous);

        internal void Top()
        {
            var lines = Part.All.Select(p => CursorElement.Create(p.Title + (p.Off() != null ? "  (off)" : ""), "", () => Open(p))).ToList();
            lines.Add(CursorElement.Create("Leave", "", () => UnityEngine.Object.Destroy(InteractiveTerminalManager.Instance.gameObject)));
            var menu = CursorMenu<CursorElement>.Create(0, '>', lines.ToArray());
            SwitchScreen(BoxedScreen.Create(HarmonizerPlugin.Name, new ITextElement[]
            {
                TextElement.Create("Makes your other mods work together. It does nothing on its own. Pick a part."),
                TextElement.Create(" "), menu,
            }), menu, false);
        }

        void Open(Part part)
        {
            var menu = part.Menu();
            menu.Host = this;
            menu.Initialization();
        }
    }
}
