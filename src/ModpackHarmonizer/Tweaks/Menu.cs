using System;
using System.Collections.Generic;
using System.Linq;
using InteractiveTerminalAPI.UI;
using InteractiveTerminalAPI.UI.Application;
using InteractiveTerminalAPI.UI.Cursor;
using InteractiveTerminalAPI.UI.Screen;

namespace ModpackHarmonizer.Tweaks
{
    /// <summary>The "tweaks" command at the ship's terminal: one line per thing several installed mods can do.</summary>
    internal class Menu : PartMenu
    {
        internal const string Command = "tweaks";
        const int PerPage = 8;

        internal static void Register() => InteractiveTerminalManager.RegisterApplication<Menu>(Command, false);

        public override void Initialization() => Main();

        static CursorElement Item(string name, Action action) => CursorElement.Create(name, "", action);

        void Show(string title, string text, List<CursorElement> lines)
        {
            var menu = CursorMenu<CursorElement>.Create(0, '>', lines.ToArray());
            SwitchScreen(BoxedScreen.Create(title, new ITextElement[] { TextElement.Create(text), TextElement.Create(" "), menu }), menu, false);
        }

        static List<CursorElement> Page(List<CursorElement> all, int page, Action<int> show)
        {
            var lines = all.Skip(page * PerPage).Take(PerPage).ToList();
            if ((page + 1) * PerPage < all.Count) lines.Add(Item("More", () => show(page + 1)));
            if (page > 0) lines.Add(Item("Earlier", () => show(page - 1)));
            return lines;
        }

        void Main()
        {
            var leave = Item("Leave", () => UnityEngine.Object.Destroy(InteractiveTerminalManager.Instance.gameObject));
            if (Safety.Off != null || (Lines.All.Count == 0 && Picks.All.Count == 0))
            {
                Show(Plugin.Name, Safety.Off ?? "There's nothing to change. This mod needs two or more tweak mods that can do the same thing.", WithAllParts(leave));
                return;
            }
            var lines = Lines.All.Select(l => l.Spec.Group).Distinct().Select(g => Item(g, () => Group(g, 0))).ToList();
            if (Picks.All.Count > 0) lines.Add(Item(PicksTitle, PicksPage));
            lines.Add(leave);
            AddAllParts(lines);
            Show(Plugin.Name, "Things more than one of your mods can do. Set each one once here, and every mod follows.", lines);
        }

        const string PicksTitle = "Mod picks (restart)";

        void PicksPage()
        {
            var lines = Picks.All.Select(p => Item($"{p.Spec.Label}: {p.Now.Id}" + (p.Now.Id != p.AtStart ? " (after a restart)" : ""), () => PickPage(p))).ToList();
            lines.Add(Item("Back", Main));
            Show(PicksTitle, "Mods that can't both do this. The ones not picked have their changes removed when the game starts, so a change here works after a restart.", lines);
        }

        void PickPage(Picks.Pick pick)
        {
            var lines = pick.Options.Select(o => Item(o.Label + (o.Id == pick.Now.Id ? "  (picked)" : "") + (o.Id == pick.AtStart ? "  (running now)" : ""), () =>
            {
                if (Settings.InLobby && !Settings.IsHost) { PickPage(pick); return; }
                pick.Entry.Value = o.Id;
                PickPage(pick);
            })).ToList();
            lines.Add(Item("Back", PicksPage));
            var guest = Settings.InLobby && !Settings.IsHost ? "\nOnly the host can change this during a game." : "";
            Show(pick.Spec.Label, pick.Spec.Why + "\nEveryone in the lobby should pick the same." + guest, lines);
        }

        void Group(string group, int page)
        {
            var all = Lines.All.Where(l => l.Spec.Group == group).Select(l => Item($"{l.Label}: {l.Shown}", () => Open(l, 0))).ToList();
            var lines = Page(all, page, p => Group(group, p));
            lines.Add(Item("Back", Main));
            Show(group, "Pick a line to change it.", lines);
        }

        static string CantChange(Line line)
        {
            if (!line.Spec.ForHost) return null;
            if (!Settings.IsHost && Settings.InLobby) return "Only the host can change this. It's the same for everyone in the lobby.";
            if (Settings.Terminal.Value == Access.Off) return "Changing this at the terminal is turned off in the settings.";
            return null;
        }

        void Open(Line line, int page)
        {
            string why = CantChange(line);
            var all = new List<CursorElement>();
            if (why == null)
            {
                if (line.Builtin == null)
                {
                    if (line.Spec.HasValue) all.AddRange(line.ValueChoices().Select(v => Item(v + (line.ValueNow == v ? "  (now)" : ""), () => Change(line, v, null))));
                    else if (line.ValueNow == Line.Off) all.Add(Item("Turn on", () => Change(line, Line.On, null)));
                    if (line.ValueNow != Line.Off) all.Add(Item("Turn off", () => Change(line, Line.Off, null)));
                    if (line.Ways.Count > 1)
                        all.AddRange(line.Ways.Select(w => Item($"Done by {w.Name}" + (line.Runner == w ? "  (now)" : ""), () => Change(line, null, w.Spec.Mod))));
                }
            }
            var lines = Page(all, page, p => Open(line, p));
            lines.Add(Item("Back", () => Group(line.Spec.Group, 0)));
            string mods = "Mods that can do it: " + string.Join(", ", line.Ways.Select(w => w.Name)) + ".";
            string note = line.Builtin != null ? $"{line.Builtin.Name} always does this (it has no setting), so the other mods' copies are kept off." : "Only one mod does it at a time, so it never happens twice.";
            Show(line.Label, $"Now: {line.Shown}\n{mods}\n{note}" + (line.Waits != "" ? $"\nThe last change works {line.Waits}." : "") + (why != null ? "\n\n" + why : ""), lines);
        }

        void Change(Line line, string value, string by)
        {
            Safety.Try("changing " + line.Spec.Id, () =>
            {
                if (value != null) line.Value.Value = value;
                if (by != null) line.By.Value = by;
                line.Apply(true);
                if (line.Spec.ForHost) Net.SendHostLines();
            });
            Open(line, 0);
        }
    }
}
