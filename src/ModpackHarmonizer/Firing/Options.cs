using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BepInEx.Configuration;
using Unity.Netcode;

namespace ModpackHarmonizer.Firing
{
    /// <summary>One line in the terminal menu, as it's sent to guests. A line can have more lines inside it.</summary>
    internal class Shown
    {
        public string Id, Section, Label, Value, Note = "";
        /// <summary>The line this one is inside, or empty if it's in the section itself.</summary>
        public string Parent = "";
        public List<Pick> Picks = new List<Pick>();
    }

    /// <summary>Something a line can be changed to.</summary>
    internal class Pick
    {
        public string Id, Text;
        /// <summary>It's how things are now.</summary>
        public bool Now;
        /// <summary>Why it can't be picked, or empty if it can.</summary>
        public string Off = "";
        /// <summary>Everything else that would change. The player has to agree to these first.</summary>
        public List<string> Changes = new List<string>();
    }

    /// <summary>Agreed is the list of other changes that the player agreed to.</summary>
    internal class Ask { public string Id, Value, Pin; public List<string> Agreed = new List<string>(); }

    /// <summary>What the terminal can change, and who can change it. Only the host decides: guests ask, and their game only
    /// shows what the host sent. The PIN is never sent to guests.</summary>
    internal static class Options
    {
        internal const string Wiped = "What happens when you team wipe", Fired = "What happens when you're fired", More = "More settings from your mods";
        const string Unsure = "Not sure (see the notes)";
        const int MaxTries = 5;
        static readonly Dictionary<ulong, int> wrongPins = new Dictionary<ulong, int>();

        /// <summary>For guests: what the host sent, or null if the host doesn't have this mod.</summary>
        internal static List<Shown> FromHost;
        internal static string LastAnswer = "";

        internal static void NewLobby()
        {
            wrongPins.Clear();
            FromHost = null;
            Deciders.FromHost = null;
            Splitting.FromHost = null;
            LastAnswer = "";
        }

        static string SectionOf(When when) => when == When.Fired ? Fired : Wiped;

        // ---------------- what to show ----------------

        /// <summary>Change makes the change, and returns what to tell the player. It's null if this line can't be changed itself.</summary>
        class Line { public Shown Shown; public Func<Pick, string> Change; }

        class Event
        {
            public When When;
            public Planner Planner;
            /// <summary>What's chosen separately (line, choice).</summary>
            public Dictionary<string, string> Separate;
            /// <summary>Which mod decides now. Null if we can't tell.</summary>
            public Decider Deciding;
            /// <summary>Why nothing can be picked, or empty if it can.</summary>
            public string Off = "";
        }

        static Event Look(When when)
        {
            var on = Deciders.On(when);
            // once a patch has failed to switch, Harmony's list might be wrong
            var separate = Splitting.Chosen(when);
            bool known = on.Count <= 1 && on.All(Connections.Working) && (separate.Count == 0 || Splitting.IsOn) && !Deciders.All.Any(d => d.When == when && Deciders.Failed.Any(f => f.owner == d.Owner));
            // an unsupported mod is never switched off, so it would still affect every choice
            var inTheWay = Deciders.All.Where(d => d.When == when && Deciders.Installed(d) && !Deciders.Supported(d)).Select(d => d.Name).ToList();
            return new Event
            {
                When = when,
                Separate = separate,
                Deciding = !known ? null : on.FirstOrDefault() ?? Deciders.NormalGame,
                Off = !Settings.Enabled.Value ? "this mod is off in its config" : inTheWay.Count > 0 ? "not ready with " + string.Join(" and ", inTheWay) : "",
                Planner = new Planner(OtherMods.Roster, Deciders.InRoster(when), Deciders.Leaders(when).Select(d => d.Mod), on.FirstOrDefault()?.Mod, known ? null : Unsure,
                    (mod, at) => OtherMods.Setting(mod, at)?.Entry.GetSerializedValue(),
                    (mod, at, value) => OtherMods.Setting(mod, at) is Found f ? OtherMods.Tidy(f.Entry, value) : null,
                    e => Deciders.Ready(e.Status), Connections.Works, Deciders.NormalReady(when),
                    separate, (entry, mod) => Splitting.CanWork && (Deciders.TestingUntested || entry.Split.Tested.Contains(mod ?? Deciders.NormalGame.Owner))),
            };
        }

        /// <summary>A mod that decides an event has to have its patches here too, because some mods share a plugin ID.</summary>
        static bool IsHere(RosterEntry e, When when)
        {
            if (e.Blocked || OtherMods.Installed(e.Mod) == null) return false;
            var decider = Deciders.All.FirstOrDefault(d => d.When == when && d.Mod == e.Mod);
            return decider == null || (Deciders.Installed(decider) && Deciders.Broken(decider) == null);
        }

        /// <summary>Host only.</summary>
        static List<Line> All()
        {
            var lines = new List<Line>();
            if (OtherMods.Roster == null) return lines;
            OtherMods.LookAgain();
            var unsupported = Support.NotSupported().Select(m => m.Metadata.Name).ToList();
            string warning = unsupported.Count == 0 ? "" : $"\nNot supported, so this might not be right: {string.Join(", ", unsupported)}.";
            var events = Enum.GetValues(typeof(When)).Cast<When>().Select(Look).ToList();
            foreach (var now in events)
            {
                var when = now.When;
                foreach (var line in OtherMods.Roster.Lines.Where(l => l.When == Deciders.InRoster(when) && l.Entries.Any(e => IsHere(e, when))))
                {
                    if (line.IsChoice) AddChoices(lines, events, now, line, warning);
                    else AddExtras(lines, events, now, line);
                }
            }

            // everything else that might be about this, by mod, because we don't know what it does
            var rest = OtherMods.Find().Where(f => OtherMods.InUse(f) && lines.All(l => l.Shown.Id != SettingId(f))).GroupBy(f => f.Mod.Metadata.GUID)
                .OrderBy(g => g.First().Mod.Metadata.Name, StringComparer.OrdinalIgnoreCase);
            foreach (var mod in rest)
            {
                string id = "mod|" + mod.Key;
                lines.Add(new Line { Shown = new Shown { Id = id, Section = More, Label = mod.First().Mod.Metadata.Name, Value = Count(mod.Count()) } });
                foreach (var f in mod) AddSetting(lines, events, f, More, id, f.Entry.Definition.Key, null);
            }
            return lines;
        }

        static string Count(int settings) => settings == 1 ? "1 setting" : settings + " settings";

        static void AddChoices(List<Line> lines, List<Event> events, Event now, RosterLine line, string warning)
        {
            var outcome = now.Planner.Now[line];
            var shown = new Shown { Id = "line|" + line.Id, Section = SectionOf(now.When), Label = line.Label, Value = outcome.Text };
            foreach (var choice in line.Choices)
            {
                var here = choice.By.FirstOrDefault(e => IsHere(e, now.When));
                if (here == null && !choice.NormalGame) continue;
                bool isNow = outcome.Choice == choice;
                var plan = now.Off == "" ? now.Planner.For(line, choice) : null;
                shown.Picks.Add(new Pick
                {
                    Id = choice.Id,
                    Now = isNow,
                    Changes = plan?.Changes ?? new List<string>(),
                    Text = isNow ? outcome.Text : plan?.Text ?? (here == null ? choice.Text : now.Planner.Describe(choice, here, new Dictionary<string, string>())),
                    Off = plan != null ? "" : now.Off != "" ? now.Off : "not ready yet",
                });
            }
            string by = now.Deciding?.Name;
            if (now.Deciding != null && now.Separate.ContainsKey(line.Id)) by = (outcome.Choice.NormalGame ? Deciders.NormalGame.Name : "KeepFurniture (PixL)") + ", separately from the rest";
            shown.Note = (now.Deciding != null ? $"Decided by: {by}."
                : "More than one mod might be deciding this, or one might not be working. If there's a warning on the first page, it says more.") + warning;
            lines.Add(new Line { Shown = shown, Change = pick => Use(now.When, line.Id, pick.Id) });
            if (outcome.Entry == null) return;
            foreach (var s in outcome.Entry.Settings)
                if (OtherMods.Setting(outcome.Entry.Mod, s.At) is Found f) AddSetting(lines, events, f, shown.Section, shown.Id, s.Label, s);
        }

        static void AddExtras(List<Line> lines, List<Event> events, Event now, RosterLine line)
        {
            var shown = new Shown { Id = "line|" + line.Id, Section = SectionOf(now.When), Label = line.Label };
            lines.Add(new Line { Shown = shown });
            int first = lines.Count;
            var texts = new List<string>();
            foreach (var entry in line.By.Where(e => IsHere(e, now.When)))
            {
                // a mod that isn't deciding this event doesn't use its settings for it
                var decider = Deciders.All.FirstOrDefault(d => d.When == now.When && d.Mod == entry.Mod);
                if (decider != null && now.Deciding != decider) continue;
                if (entry.Text != null) texts.Add($"{entry.Text} ({OtherMods.Installed(entry.Mod).Metadata.Name})");
                bool many = line.By.Count(e => IsHere(e, now.When)) > 1;
                var found = entry.Settings.Select(s => (s, f: OtherMods.Setting(entry.Mod, s.At))).Where(x => x.f != null).ToList();
                if (found.Any(x => !OtherMods.InUse(x.f))) texts.Add($"{OtherMods.Installed(entry.Mod).Metadata.Name} isn't using some of its settings for this");
                foreach (var (s, f) in found)
                    if (OtherMods.InUse(f))
                        AddSetting(lines, events, f, shown.Section, shown.Id, s.Label + (many ? $" ({f.Mod.Metadata.Name})" : ""), s);
            }
            var inside = lines.Skip(first).Select(l => l.Shown).ToList();
            if (inside.Count + texts.Count == 0) lines.RemoveAt(first - 1); // nothing here is being used, or can be changed
            else if (inside.Count == 0) shown.Value = texts.Count == 1 ? texts[0] : "see more";
            else shown.Value = inside.Count == 1 && texts.Count == 0 ? $"{inside[0].Label}: {inside[0].Value}" : Count(inside.Count);
            shown.Note = string.Join("\n", texts);
        }

        // ---------------- other mods' settings ----------------

        static string SettingId(Found f) => "setting|" + f.Id;

        static void AddSetting(List<Line> lines, List<Event> events, Found f, string section, string parent, string label, RosterSetting known)
        {
            string id = SettingId(f), now = f.Entry.GetSerializedValue();
            if (lines.Any(l => l.Shown.Id == id)) return; // it's already in another line
            var shown = new Shown { Id = id, Section = section, Parent = parent, Label = label, Value = Pretty(f.Entry, now, known?.Unit) };
            foreach (string value in Values(f.Entry, known?.Unit))
                shown.Picks.Add(new Pick
                {
                    Id = value,
                    Text = Pretty(f.Entry, value, known?.Unit),
                    Now = value == now,
                    // one setting can change more than one line
                    Changes = value == now ? new List<string>() : events.Where(e => e.Deciding?.Mod != null && OtherMods.Roster.Mods[e.Deciding.Mod].Plugin == f.Mod.Metadata.GUID)
                        .SelectMany(e => e.Planner.ChangedBy(f.Entry.Definition.Section + "|" + f.Entry.Definition.Key, value, parent.StartsWith("line|") ? parent.Substring(5) : "")).ToList(),
                });
            shown.Note = $"From {f.Mod.Metadata.Name}. " + (known?.Note ?? (known != null && known.Live ? "From reading its code, changes should work right away."
                : "It's not confirmed that changing this works without a restart.")) + GuestNote(f, known) + (shown.Picks.Count == 0 ? "\nThis can only be changed in its config file." : "");
            lines.Add(new Line { Shown = shown, Change = pick => SetOther(f, pick.Id, shown) });
        }

        static string GuestNote(Found f, RosterSetting known)
        {
            string guests = known?.Guests ?? (known == null ? null : OtherMods.Roster.Mods.Values.FirstOrDefault(m => m.Plugin == f.Mod.Metadata.GUID)?.Guests);
            return guests == null ? " It might not change for guests." : guests == "send" ? " We send it to guests too." : "";
        }

        static string Pretty(ConfigEntryBase e, string value, string unit) =>
            e.SettingType == typeof(bool) ? (value == "true" ? "Yes" : "No") : unit != null ? Planner.Show(value, unit) : value;

        /// <summary>What a setting can be changed to from here, as its config file would write it.</summary>
        static List<string> Values(ConfigEntryBase e, string unit)
        {
            var type = e.SettingType;
            if (type == typeof(bool)) return new List<string> { "true", "false" };
            if (type.IsEnum) return Attribute.IsDefined(type, typeof(FlagsAttribute)) ? new List<string>() : Enum.GetNames(type).ToList();
            if (type != typeof(int) && type != typeof(float) && type != typeof(double)) return new List<string>();
            double now = Convert.ToDouble(e.BoxedValue, CultureInfo.InvariantCulture);
            IEnumerable<double> all;
            if (unit != null)
            {
                double whole = unit == "fraction" ? 1 : 100;
                all = new[] { 0, 0.25, 0.5, 0.75, 1 }.Select(n => n * whole)
                    .Concat(new[] { -0.1, -0.01, 0, 0.01, 0.1 }.Select(n => now + n * whole)).Where(n => n >= 0 && n <= whole);
            }
            else all = (type == typeof(int) ? new double[] { -100, -10, -1, 0, 1, 10, 100 } : new[] { -10, -1, -0.1, 0, 0.1, 1, 10 }).Select(n => now + n);
            return all.OrderBy(n => n).Select(n => Number(e, n)).Where(v => v != null).Distinct().ToList();
        }

        /// <summary>The number as its config file would write it, inside the setting's own limits, or null if it can't be one.</summary>
        static string Number(ConfigEntryBase entry, double n)
        {
            if (double.IsNaN(n) || double.IsInfinity(n)) return null;
            object value;
            try { value = Convert.ChangeType(entry.SettingType == typeof(int) ? Math.Round(n) : Math.Round(n, 4), entry.SettingType, CultureInfo.InvariantCulture); }
            catch (OverflowException) { return null; }
            if (value is float f && float.IsInfinity(f)) return null;
            var limits = entry.Description?.AcceptableValues;
            if (limits != null) value = limits.Clamp(value);
            return TomlTypeConverter.ConvertToString(value, entry.SettingType);
        }

        internal static List<Shown> ForMenu() => Session.IsHost ? All().Select(l => l.Shown).ToList() : FromHost;

        // ---------------- changing things ----------------

        /// <summary>Why this player can't change anything, or null if they can. Only the host's answer counts.</summary>
        static string Refuse(ulong player, string pin)
        {
            if (Safety.Off != null) return Safety.Off;
            bool host = player == NetworkManager.ServerClientId;
            if (Settings.Terminal.Value == Access.Off) return "Changes at the terminal are turned off.";
            if (Settings.Terminal.Value == Access.HostOnly && !host) return "Only the host can change these.";
            if (Settings.Busy) return "You can't change these right now.";
            if (Settings.OnlyAtStartOfRun.Value && !Settings.StartOfRun) return "These can only be changed at the start of a run.";
            if (!Settings.RequirePin.Value) return null;
            wrongPins.TryGetValue(player, out int tries);
            if (tries >= MaxTries) return "Too many wrong PINs. You can try again in a new lobby.";
            if (string.IsNullOrEmpty(pin)) return "PIN needed.";
            if (pin == Settings.Pin.Value.Trim()) { wrongPins.Remove(player); return null; }
            wrongPins[player] = tries + 1;
            return "Wrong PIN.";
        }

        /// <summary>Host only. Makes a change, and returns what to tell the player.</summary>
        internal static string Change(ulong player, Ask ask)
        {
            string no = Refuse(player, ask.Pin);
            if (no != null) return no;
            var line = All().FirstOrDefault(l => l.Shown.Id == ask.Id);
            var pick = line?.Change == null ? null : line.Shown.Picks.FirstOrDefault(p => p.Id == ask.Value);
            if (pick == null) return "That can't be changed here. Something else might have changed, so look again.";
            if (pick.Off != "") return $"That can't be picked: {pick.Off}.";
            // only make the changes the player saw
            if (!pick.Changes.SequenceEqual(ask.Agreed ?? new List<string>())) return "Something else has changed, so nothing was done. Look again.";
            string answer = line.Change(pick);
            Net.SendChoices();
            return answer;
        }

        /// <summary>Changes the settings a choice needs, then switches mods. If the result isn't right, it's all put back.</summary>
        static string Use(When when, string lineId, string choiceId)
        {
            var before = Look(when);
            var line = before.Planner.Lines.First(l => l.Id == lineId);
            var choice = line.Choices.First(c => c.Id == choiceId);
            var plan = before.Off == "" ? before.Planner.For(line, choice) : null;
            if (plan == null) return "That can't be picked any more. Look again.";
            var decider = plan.Mod == null ? Deciders.NormalGame : Deciders.All.First(d => d.When == when && d.Mod == plan.Mod);

            string problem = null, decidedBefore = Settings.InCharge(when).Value, separateBefore = Settings.Separately.Value;
            var changed = new List<(Found found, string value)>();
            foreach (var s in plan.Set)
            {
                var found = OtherMods.Setting(plan.Mod, s.Key);
                if (found == null) { problem = s.Key + " wasn't found"; break; }
                changed.Add((found, found.Entry.GetSerializedValue()));
                problem = OtherMods.Set(found, s.Value);
                if (problem != null) break;
            }
            if (problem == null)
            {
                Decide(when, decider.Owner, Splitting.Write(plan.Split));
                // check what really happened, not just the settings. Nothing else can have changed, except what was agreed to
                var now = Look(when);
                var others = now.Planner.Lines.Where(l => l != line && now.Planner.Now[l].Text != before.Planner.Now[l].Text).Select(l => $"{l.Label}: {now.Planner.Now[l].Text}");
                if (now.Deciding == decider && Splitting.Write(now.Separate) == Splitting.Write(plan.Split) && now.Planner.Now[line].Choice == choice && new HashSet<string>(others).SetEquals(plan.Changes))
                    return $"{line.Label}: {now.Planner.Now[line].Text}.";
                problem = $"{now.Deciding?.Name ?? "more than one mod, or one that isn't working,"} is deciding, and the result is \"{now.Planner.Now[line].Text}\"";
            }

            Plugin.Log.LogError($"{lineId} couldn't be changed to {choiceId} ({problem}), so it's being put back");
            changed.Reverse();
            bool back = true;
            foreach (var (found, value) in changed) back &= OtherMods.Set(found, value) == null;
            Decide(when, decidedBefore, separateBefore);
            var after = Look(when);
            back &= after.Deciding == before.Deciding && before.Planner.Lines.All(l => after.Planner.Now[l].Text == before.Planner.Now[l].Text);
            return back ? "That didn't work, so it was put back how it was. See the log."
                : "That didn't work, and it couldn't all be put back, so mods might conflict. See the log, and restart the game.";
        }

        static void Decide(When when, string owner, string separately)
        {
            // these also switch the patches, unless they were already that
            if (when == When.Fired) Settings.Separately.Value = separately;
            Settings.InCharge(when).Value = owner;
            Deciders.Apply();
        }

        static string SetOther(Found found, string value, Shown shown)
        {
            string problem = OtherMods.Set(found, value);
            string now = Pretty(found.Entry, found.Entry.GetSerializedValue(), found.Known?.Unit);
            return problem != null ? $"There was a problem: {problem}. It's now {now}. See the log." : $"{shown.Label}: {now}. {shown.Note}";
        }
    }
}
