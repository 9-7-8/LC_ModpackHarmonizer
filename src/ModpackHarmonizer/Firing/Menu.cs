using System;
using System.Collections.Generic;
using System.Linq;
using InteractiveTerminalAPI.UI;
using InteractiveTerminalAPI.UI.Cursor;

namespace ModpackHarmonizer.Firing
{
    /// <summary>The "firing" command at the ship's terminal. It shows what the host sent, and asks the host to change things.</summary>
    internal class Menu : PartMenu
    {
        internal const string Command = "firing";
        string pin = "";

        internal static void Register() => InteractiveTerminalManager.RegisterApplication<Menu>(Command, false);

        public override void Initialization()
        {
            Options.LastAnswer = "";
            Main();
        }

#if DEBUG
        // for the game test (Debug builds only): the page as the terminal would draw it, and its lines
        internal string Text => GetApplicationText();
        internal List<string> Names => currentCursorMenu.elements.Select(e => e.Name).ToList();
        internal void Pick(int line) => currentCursorMenu.elements[line].ExecuteAction();
        internal bool IsChange(int line) => changes.Contains(currentCursorMenu.elements[line]);
        readonly HashSet<CursorElement> changes = new HashSet<CursorElement>();
#endif

#if DEBUG
        /// <summary>The game test (Debug builds only) uses a saved copy, because building the menu takes a moment.</summary>
        internal static Func<List<Shown>> Source = Options.ForMenu;
#else
        static List<Shown> Source() => Options.ForMenu();
#endif

        void Main()
        {
            var leave = Leave();
            var options = Safety.Off != null ? null : Source();
            if (options == null || options.Count == 0)
            {
                Show(Plugin.Name, Safety.Off ?? (options == null ? "The host doesn't have this mod." : "There's nothing to change. This mod needs other mods that change what happens when everyone dies or you're fired."),
                    WithAllParts(leave));
                return;
            }
            var lines = new[] { Options.Wiped, Options.Fired, Options.More }.Where(s => options.Any(o => o.Section == s)).Select(s => Item(s, () => Section(s, 0))).ToList();
            lines.Add(Item("Enter the PIN", () => { pin = ""; EnterPin(); }));
            lines.Add(leave);
            AddAllParts(lines);
            string warnings = Session.IsHost ? string.Join("\n", Support.Warnings.Select(w => "! " + w)) : "";
            Show(Plugin.Name, (warnings == "" ? "" : warnings + "\n\n") + "Choose what happens. Changes are made in this lobby.", lines);
        }

        void Section(string section, int page)
        {
            var all = (Source() ?? new List<Shown>()).Where(o => o.Section == section && o.Parent == "").Select(o => Item($"{o.Label}: {o.Value}", () => Open(o.Id, 0))).ToList();
            var lines = Page(all, page, p => Section(section, p));
            lines.Add(Item("Back", Main));
            Show(section, "Pick a line to change it or see more.", lines);
        }

        /// <summary>One line's choices, and any lines inside it.</summary>
        void Open(string id, int page)
        {
            var options = Source() ?? new List<Shown>();
            var option = options.FirstOrDefault(o => o.Id == id);
            if (option == null) { Main(); return; } // it's gone
            var all = option.Picks.Select(p => Choice(option, p)).ToList();
            all.AddRange(options.Where(o => o.Parent == id).Select(o => Item($"{(option.Picks.Count > 0 ? "Change: " : "")}{o.Label}: {o.Value}", () => Open(o.Id, 0))));
            var lines = Page(all, page, p => Open(id, p));
            lines.Add(Item("Back", () => Back(option)));
            Show(option.Label, ((all.Count > 0 ? "Now: " : "") + option.Value + "\n\n" + option.Note
                + (option.Picks.Any(p => p.Off == "" && p.Changes.Count > 0) ? "\n* = also changes other things. You'll be asked first." : "")).Trim(), lines);
        }

        void Back(Shown from)
        {
            if (from.Parent != "") Open(from.Parent, 0);
            else Section(from.Section, 0);
        }

        CursorElement Choice(Shown option, Pick pick)
        {
            if (pick.Off != "" && !pick.Now) return CursorElement.Create($"{pick.Text} ({pick.Off})", "", () => { }, _ => false);
            string text = pick.Text + (pick.Now ? "  (now)" : pick.Changes.Count > 0 ? " *" : "");
            if (pick.Off != "") return Item(text, () => { });
            if (pick.Changes.Count > 0) return Item(text, () => Confirm(option, pick));
            var line = Item(text, () => Change(option, pick));
#if DEBUG
            changes.Add(line);
#endif
            return line;
        }

        void Confirm(Shown option, Pick pick) => Show(option.Label, $"{pick.Text}\n\nThis would also change:\n" + string.Join("\n", pick.Changes.Select(c => "- " + c)), new List<CursorElement>
        {
            Item("Don't change anything", () => Open(option.Id, 0)), // first, so it can't be agreed to by accident
            Item("Change them all", () => Change(option, pick)),
        });

        void Change(Shown option, Pick pick)
        {
            Options.LastAnswer = "Asking the host...";
            Net.SendAsk(new Ask { Id = option.Id, Value = pick.Id, Pin = pin, Agreed = pick.Changes });
            Show(option.Label, new Answer(), new List<CursorElement>
            {
                Item("Change it again", () => Open(option.Id, 0)),
                Item("Back", () => Back(option)),
            });
        }

        /// <summary>A guest's answer comes from the host a moment later, so read it each time the screen is drawn.</summary>
        class Answer : ITextElement { public string GetText(int length) => TextElement.Create(Options.LastAnswer).GetText(length); }

        void EnterPin()
        {
            var lines = Enumerable.Range(0, 10).Select(n => Item(n.ToString(), () => { if (pin.Length < 12) pin += n; EnterPin(); })).ToList();
            lines.Add(Item("Done", Main));
            lines.Add(Item("Clear", () => { pin = ""; EnterPin(); }));
            Show("Enter the PIN", "PIN: " + new string('*', pin.Length) + "\nIt's checked when you change something.", lines);
        }
    }
}
