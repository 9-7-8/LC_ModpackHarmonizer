using System.Collections.Generic;
using System.Linq;
using InteractiveTerminalAPI.UI;

namespace ModpackHarmonizer.Suits
{
    /// <summary>The "suits" command at the ship's terminal: what was found and matched, and the host's rack order.</summary>
    internal class Menu : PartMenu
    {
        internal const string Command = "suits";

        internal static void Register() => InteractiveTerminalManager.RegisterApplication<Menu>(Command, false);

        public override void Initialization() => Main();

        static bool CanChange => !Session.InLobby || Session.IsHost;
        const string Later = "Changes work the next time you host.";

        void Main()
        {
            var leave = Leave();
            if (Safety.Off != null) { Show(Plugin.Name, Safety.Off, WithAllParts(leave)); return; }
            var lines = new List<InteractiveTerminalAPI.UI.Cursor.CursorElement>
            {
                Item($"Rack order: {(Settings.Order.Value == RackOrder.Name ? "by name" : "as loaded")}", OrderPage),
                Item($"Packs first: {(Packs.Chosen.Count == 0 ? "none" : string.Join(", ", Packs.Chosen))}", () => PacksPage(0)),
                Item($"Match the host's suit IDs: {(Settings.MatchHost.Value ? "on" : "off")}", () => { Settings.MatchHost.Value = !Settings.MatchHost.Value; Main(); }),
                leave,
            };
            AddAllParts(lines);
            Show(Plugin.Name, Report(), lines);
        }

        static string Report()
        {
            var t = new List<string>();
            t.Add(Ids.Start < 0 ? "More Suits hasn't added its suits yet (they're added when the ship first loads)."
                : $"More Suits' suits: IDs {Ids.Start} to {Ids.End - 1}. {Packs.Pictures} suit pictures in {Packs.All.Count} pack(s).");
            var dup = Packs.Duplicates.ToList();
            if (dup.Count > 0) t.Add($"Same name in two packs ({dup.Count}): " + string.Join("; ", dup.Take(4).Select(d => $"{d.Key} ({string.Join(", ", d.Value)})")) + (dup.Count > 4 ? "..." : ""));
            if (Session.InLobby && !Session.IsHost) t.Add(Ids.LastMatch ?? "Waiting for the host's suit IDs (the host needs this mod too).");
            return string.Join("\n", t);
        }

        void OrderPage()
        {
            var lines = new List<InteractiveTerminalAPI.UI.Cursor.CursorElement>();
            if (CanChange)
                foreach (var o in new[] { RackOrder.LoadOrder, RackOrder.Name })
                    lines.Add(Item((o == RackOrder.Name ? "By suit name" : "As More Suits loads them") + (Settings.Order.Value == o ? "  (now)" : ""), () => { Settings.Order.Value = o; OrderPage(); }));
            lines.Add(Item("Back", Main));
            Show("Rack order", "The order of the free suits More Suits adds. The game's own suits and shop suits keep their places. Packs picked under \"Packs first\" come before the rest.\n" + Later
                + (CanChange ? "" : "\nOnly the host's choice counts in a lobby."), lines);
        }

        void PacksPage(int page)
        {
            var chosen = Packs.Chosen;
            var all = new List<InteractiveTerminalAPI.UI.Cursor.CursorElement>();
            if (CanChange)
            {
                all.AddRange(Packs.All.OrderBy(p => { int r = chosen.IndexOf(p); return r < 0 ? int.MaxValue : r; }).Select(p =>
                {
                    int at = chosen.IndexOf(p);
                    return Item((at >= 0 ? $"{at + 1}. " : "   ") + p + (at >= 0 ? "  (take out)" : "  (add next)"), () =>
                    {
                        var now = Packs.Chosen;
                        if (now.Contains(p)) now.Remove(p); else now.Add(p);
                        Settings.PackOrder.Value = string.Join(",", now);
                        PacksPage(page);
                    });
                }));
            }
            var lines = Page(all, page, PacksPage);
            lines.Add(Item("Back", Main));
            Show("Packs first", "Picked packs hang first, in the order picked; the rest follow. " + Later
                + (Packs.All.Count == 0 ? "\nNo suit packs found." : "") + (CanChange ? "" : "\nOnly the host's choice counts in a lobby."), lines);
        }
    }
}
