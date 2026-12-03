using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ModpackHarmonizer;
using ModpackHarmonizer.Firing;

/// <summary>Tests how choices are worked out, with the real roster and made-up settings. It can't show what a mod really does:
/// only a game test can.</summary>
static class Program
{
    static int passed, failed;

    static void Check(string name, string got, string want)
    {
        if (got == want) passed++; else failed++;
        Console.WriteLine(got == want ? "pass  " + name : $"FAIL  {name}\n        got:    {got}\n        wanted: {want}");
    }

    static Roster Read() => Roster.Read(new StreamReader(typeof(Program).Assembly.GetManifestResourceStream("roster.json")).ReadToEnd());

    /// <summary>The roster, with only these entries tested, so these tests don't depend on what has been tested so far.</summary>
    static Roster Tested(Func<string, RosterEntry, bool> tested)
    {
        var r = Read();
        foreach (var line in r.Lines.Where(l => l.IsChoice))
            foreach (var choice in line.Choices)
                foreach (var e in choice.By.Where(e => !e.Blocked)) e.Status = tested(choice.Id, e) ? "tested" : "read";
        return r;
    }

    /// <summary>Each mod's default settings.</summary>
    static Dictionary<string, string> Defaults() => new Dictionary<string, string>
    {
        ["SaveOurLoot|LootSaving|SaveAllChance"] = "0.25", ["SaveOurLoot|LootSaving|SaveEachChance"] = "0.5", ["SaveOurLoot|LootSaving|ScrapLossMax"] = "2147483647",
        ["SaveOurLoot|LootSaving|ValueSaveEnabled"] = "false", ["SaveOurLoot|LootSaving|ValueSavePercent"] = "0.25",
        ["SaveOurLoot|EquipmentLoss|EquipmentLossEnabled"] = "false", ["SaveOurLoot|EquipmentLoss|EquipmentLossChance"] = "0.1",
        ["SaveOurLoot|EquipmentLoss|EquipmentLossMax"] = "2147483647", ["SaveOurLoot|HoardingBugInfestation|HoardingBugInfestationEnabled"] = "false",
        ["ScrapLossBalancer|General|Enabled"] = "true", ["ScrapLossBalancer|General|Scrap Penalty (%)"] = "12.5", ["ScrapLossBalancer|General|Calculation Type"] = "PerPlayer",
        ["SafeSoloScrap|Gameplay|MaxPlayers"] = "1",
        ["ConfigurableWipe|General|KeepScrap"] = "false", ["ConfigurableWipe|General|ScrapKeepChance"] = "1",
        ["ConfigurableWipe|General|KeepGear"] = "true", ["ConfigurableWipe|General|GearKeepChance"] = "1",
        ["Enhancer|mom.llama.enhancer|eScrapProtection"] = "SAVE_COINFLIP",
        ["KeepUnlocks|Cosmetic|KeepSuits"] = "true", ["KeepUnlocks|Cosmetic|KeepFurniture"] = "false", ["KeepUnlocks|Gameplay|KeepUpgrades"] = "false",
        ["KeepUnlocks|Miscellaneous|AutoStore"] = "true",
        ["PersistentPurchasesRewritten|General|KeepFurnitures"] = "true", ["PersistentPurchasesRewritten|General|KeepSuits"] = "true",
        ["PersistentPurchasesRewritten|General|KeepPlacement"] = "true",
    };

    static string Tidy(string value)
    {
        if (value == "true" || value == "false") return value;
        return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double n) ? n.ToString(CultureInfo.InvariantCulture) : value;
    }

    /// <summary>One game, with these mods installed. The first one decides, as if nobody had picked yet.</summary>
    class Game
    {
        public string When, Deciding;
        public string[] Mods;
        public Dictionary<string, string> Settings = Defaults();
        public Func<string, bool> Ready = s => s != "failed" && s != "blocked";
        public Func<RosterEntry, bool> Works = e => true;
        public bool NormalReady = true;
        public string Unsure;
        public Roster Roster = Read();
        public Dictionary<string, string> Split = new Dictionary<string, string>();
        public Func<RosterEntry, string, bool> CanSplit = (e, m) => false;

        public Game(string when, params string[] mods) { When = when; Mods = mods; Deciding = mods.FirstOrDefault(); }

        public Planner Plan => new Planner(Roster, When, Mods, Deciding, Unsure, (m, at) => Settings.TryGetValue(m + "|" + at, out string v) ? v : null,
            (m, at, v) => Settings.ContainsKey(m + "|" + at) ? Tidy(v) : null, e => Ready(e.Status), Works, NormalReady, Split, (e, m) => Mods.Contains(e.Mod) && CanSplit(e, m));

        public string Now(string line) { var p = Plan; return p.Now[p.Lines.First(l => l.Id == line)].Text; }

        public Plan Find(string line, string choice)
        {
            var p = Plan;
            var l = p.Lines.First(x => x.Id == line);
            return p.For(l, l.Choices.First(c => c.Id == choice));
        }

        /// <summary>The plan in one line: mod, settings to change, and everything else that would change.</summary>
        public string Show(string line, string choice)
        {
            var plan = Find(line, choice);
            return plan == null ? "none" : $"{plan.Mod ?? "normal"}: {plan.Text} {{{string.Join(", ", plan.Set.OrderBy(s => s.Key).Select(s => s.Key + "=" + s.Value))}}} [{string.Join("; ", plan.Changes)}]";
        }

        /// <summary>Does what the mod does. Returns what's different from what the plan said, or "".</summary>
        public string Use(string line, string choice)
        {
            var before = Plan;
            var plan = Find(line, choice);
            if (plan == null) return "there's no plan";
            foreach (var s in plan.Set) Settings[plan.Mod + "|" + s.Key] = s.Value;
            Deciding = plan.Mod;
            Split = plan.Split;
            var after = Plan;
            string now = after.Now[after.Lines.First(l => l.Id == line)].Choice?.Id;
            var others = after.Lines.Where(l => l.Id != line && after.Now[l].Text != before.Now[l].Text).Select(l => l.Label + ": " + after.Now[l].Text);
            return now != choice ? "it's now " + now : after.Now[after.Lines.First(l => l.Id == line)].Text != plan.Text ? "the text is different"
                : new HashSet<string>(others).SetEquals(plan.Changes) ? "" : "other lines changed: " + string.Join("; ", others);
        }
    }

    static int Main()
    {
        // her example: mod A saves half the scrap, and mod B saves all of it
        var two = new Game("wipe", "NoDeathDespawn", "Enhancer");
        Check("two mods: at first, all of it is saved", two.Now("wipe.scrap"), "All of it is saved");
        Check("two mods: pick half", two.Show("wipe.scrap", "half"), "Enhancer: Each piece has about a 50% chance of being saved {} []");
        Check("two mods: half works", two.Use("wipe.scrap", "half"), "");
        Check("two mods: all again, without changing the mod that does half", two.Show("wipe.scrap", "all"), "Enhancer: All of it is saved {mom.llama.enhancer|eScrapProtection=SAVE_ALL} []");
        Check("two mods: gear is like the normal game", two.Now("wipe.gear"), "All of it is kept, like the normal game");

        // one mod still gives a choice
        var one = new Game("wipe", "NoDeathDespawn");
        Check("one mod: lose it all, by switching it off", one.Show("wipe.scrap", "none"), "normal: All of it is lost, like the normal game {} []");
        Check("one mod: that works", one.Use("wipe.scrap", "none"), "");
        Check("one mod: and back again", one.Show("wipe.scrap", "all"), "NoDeathDespawn: All of it is saved {} []");
        one.NormalReady = false;
        one.Deciding = "NoDeathDespawn";
        Check("one mod: it can't be switched off until that's tested", one.Show("wipe.scrap", "none"), "none");
        Check("a choice that no installed mod can do has no plan", one.Show("wipe.scrap", "each"), "none");

        // text always uses the real amounts
        var loot = new Game("wipe", "SaveOurLoot", "NoDeathDespawn", "ConfigurableWipe");
        Check("Save Our Loot: both of its chances", loot.Now("wipe.scrap"), "Each piece has a 50% chance of being saved, and there's a 25% chance that everything is saved");
        Check("Save Our Loot: picking all of it doesn't change the chance that also saves gear", loot.Show("wipe.scrap", "all"), "SaveOurLoot: All of it is saved {LootSaving|SaveEachChance=1} []");
        loot.Use("wipe.scrap", "all");
        Check("Save Our Loot: picking a chance for each piece doesn't leave it at 100%", loot.Show("wipe.scrap", "each"),
            "SaveOurLoot: Each piece has a 50% chance of being saved, and there's a 25% chance that everything is saved {LootSaving|SaveEachChance=0.5} []");
        loot.Settings["SaveOurLoot|EquipmentLoss|EquipmentLossEnabled"] = "true";
        Check("Save Our Loot: gear mentions the chance that everything is saved", loot.Now("wipe.gear"),
            "Each piece has a 10% chance of being lost, but there's a 25% chance that everything is saved");
        Check("Save Our Loot: losing all the scrap also changes gear, so it has to say so", loot.Show("wipe.scrap", "none"),
            "SaveOurLoot: All of it is lost, like the normal game {LootSaving|SaveAllChance=0, LootSaving|SaveEachChance=0} [Gear on the ship: Each piece has a 10% chance of being lost]");
        Check("Save Our Loot: so does changing that chance by itself", string.Join("; ", loot.Plan.ChangedBy("LootSaving|SaveAllChance", "0", "wipe.scrap")),
            "Gear on the ship: Each piece has a 10% chance of being lost");
        Check("Save Our Loot: a setting that only changes its own line doesn't list others", string.Join("; ", loot.Plan.ChangedBy("LootSaving|SaveEachChance", "0.2", "wipe.scrap")), "");
        loot.Settings["SaveOurLoot|LootSaving|ScrapLossMax"] = "5";
        loot.Settings["SaveOurLoot|LootSaving|SaveEachChance"] = "0.333";
        loot.Settings["SaveOurLoot|HoardingBugInfestation|HoardingBugInfestationEnabled"] = "true";
        Check("Save Our Loot: every setting that changes the result is in the text", loot.Now("wipe.scrap"),
            "Each piece has a 33.3% chance of being saved, until 5 are lost, and there's a 25% chance that everything is saved. Its Bug Mafia can also steal items");

        // two mods each doing one line can't be used together yet, so it has to say what would change
        var apart = new Game("wipe", "NoDeathDespawn", "SafeSoloScrap", "SaveOurLoot");
        Check("gear can be lost: scrap stays saved, with one mod doing both", apart.Show("wipe.gear", "eachlost"),
            "SaveOurLoot: Each piece has a 10% chance of being lost, but there's a 25% chance that everything is saved {EquipmentLoss|EquipmentLossEnabled=true, LootSaving|SaveEachChance=1} []");
        apart.Deciding = "SafeSoloScrap";
        Check("with old scrap saved, losing gear also changes scrap, so it has to say so", string.Join("; ", apart.Find("wipe.gear", "eachlost").Changes),
            "Scrap on the ship: Each piece has a 50% chance of being saved, and there's a 25% chance that everything is saved");
        var penalty = new Game("wipe", "ScrapLossBalancer");
        Check("ScrapLossBalancer: for each player", penalty.Now("wipe.scrap"), "About 12.5% of its value is lost for each player");
        Check("ScrapLossBalancer: in total", penalty.Show("wipe.scrap", "valuelost"), "ScrapLossBalancer: About 12.5% of its value is lost {General|Calculation Type=TotalPercent} []");

        // fired: each line by itself
        var fired = new Game("fired", "KeepFurniture", "PersistentPurchasesRewritten", "KeepUnlocks");
        Check("fired: KeepFurniture keeps it all", string.Join(", ", fired.Plan.Now.Values.Select(o => o.Text)), "Kept, Kept, Kept, All of it is kept, All of it is kept");
        Check("fired: losing scrap keeps as much of the rest as it can, and lists the rest", fired.Show("fired.scrap", "lost"),
            "KeepUnlocks: All of it is lost, like the normal game {Cosmetic|KeepFurniture=true, Gameplay|KeepUpgrades=true} "
            + "[Furniture: Kept, and put in storage; Gear on the ship: All of it is lost, like the normal game]");
        Check("fired: that works", fired.Use("fired.scrap", "lost"), "");
        Check("fired: losing furniture changes nothing else", fired.Show("fired.furniture", "lost"), "KeepUnlocks: Lost, like the normal game {Cosmetic|KeepFurniture=false} []");
        fired.Use("fired.furniture", "lost");
        fired.Use("fired.upgrades", "lost");
        Check("fired: keeping some suits changes nothing else", fired.Show("fired.suits", "listed"),
            "PersistentPurchasesRewritten: Only the green, hazard, pajama and purple suits are kept {General|KeepFurnitures=false} []");
        Check("fired: keeping scrap lists all four other lines", fired.Find("fired.scrap", "kept").Changes.Count.ToString(), "3");

        // every line's result has to be tested, not only the one that's picked
        foreach (bool lostToo in new[] { false, true })
        {
            var partly = new Game("fired", "KeepFurniture", "KeepUnlocks")
            {
                NormalReady = false, Ready = status => status == "tested",
                Roster = Tested((choice, e) => e.Mod == "KeepFurniture" || (e.Mod == "KeepUnlocks" && (choice == "kept" || lostToo))),
            };
            partly.Use("fired.scrap", "lost"); // all three of KeepUnlocks' other lines are kept, and that's tested
            Check($"with its lost results {(lostToo ? "" : "not ")}tested, KeepUnlocks {(lostToo ? "can" : "can't")} lose furniture",
                (partly.Find("fired.furniture", "lost") != null).ToString(), lostToo.ToString());
        }
        var both = new Game("fired", "KeepFurniture", "KeepUnlocks")
        {
            NormalReady = false, Ready = status => status == "tested",
            Roster = Tested((choice, e) => e.Mod == "KeepFurniture" || (e.Mod == "KeepUnlocks" && choice == "lost")),
        };
        Check("a tested choice can't be picked if it needs an untested result on another line", both.Show("fired.furniture", "lost"), "none");

        // Save Our Loot can't lose gear with a version of LethalWashing we can't fix, but the rest of it still works
        var broken = new Game("wipe", "NoDeathDespawn", "SaveOurLoot") { Works = e => e.Fix?.With != "LethalWashing" };
        Check("a choice that another mod breaks can't be picked", broken.Show("wipe.gear", "eachlost"), "none");
        Check("but the same mod's other choices can be", (broken.Find("wipe.scrap", "each")?.Mod).ToString(), "SaveOurLoot");
        broken.Deciding = "SaveOurLoot";
        broken.Settings["SaveOurLoot|EquipmentLoss|EquipmentLossEnabled"] = "true";
        Check("if it's already set to that, it doesn't say it works", broken.Now("wipe.gear"), "Not sure: it might not work properly here");
        Check("and it can be fixed by picking something else", broken.Show("wipe.gear", "all"),
            "SaveOurLoot: All of it is kept, like the normal game {EquipmentLoss|EquipmentLossEnabled=false} []");

        // scrap and gear can be chosen separately, if KeepFurniture is installed
        Game Apart(params string[] mods) => new Game("fired", mods) { CanSplit = (e, m) => true };
        string Where(Game g) => (g.Deciding ?? "normal") + " " + string.Join(",", g.Split.OrderBy(x => x.Key).Select(x => x.Key + "=" + x.Value));
        var all = Apart("KeepFurniture", "PersistentPurchasesRewritten", "KeepUnlocks");
        Check("apart: nothing is chosen separately if it doesn't need to be", (all.Find("fired.scrap", "kept").Split.Count).ToString(), "0");
        Check("apart: losing gear changes nothing else", all.Show("fired.gear", "lost"), "KeepFurniture: All of it is lost, like the normal game {} []");
        Check("apart: that works", all.Use("fired.gear", "lost") + Where(all), "KeepFurniture fired.gear=lost");
        Check("apart: then losing furniture changes nothing else, and still keeps scrap", all.Show("fired.furniture", "lost"),
            "KeepUnlocks: Lost, like the normal game {Gameplay|KeepUpgrades=true} []");
        Check("apart: that works too", all.Use("fired.furniture", "lost") + Where(all), "KeepUnlocks fired.scrap=kept");
        Check("apart: losing scrap goes back to nothing being separate", all.Use("fired.scrap", "lost") + Where(all), "KeepUnlocks ");
        var two3 = Apart("KeepFurniture");
        Check("apart: KeepFurniture by itself can lose both, one at a time", two3.Use("fired.scrap", "lost") + two3.Use("fired.gear", "lost") + Where(two3),
            "KeepFurniture fired.gear=lost,fired.scrap=lost");
        Check("apart: or keep scrap and lose furniture, without losing suits or ship upgrades too", string.Join(" | ", two3.Use("fired.scrap", "kept"), two3.Use("fired.furniture", "lost"), Where(two3)),
            " |  | KeepFurniture fired.furniture=lost,fired.gear=lost");
        Check("apart: without KeepFurniture, there's no way to keep scrap", Apart("KeepUnlocks").Show("fired.scrap", "kept"), "none");
        var notYet = Apart("KeepFurniture", "KeepUnlocks");
        notYet.CanSplit = (e, m) => m == "KeepFurniture" && e.Split.Only == null; // so losing furniture needs KeepUnlocks
        notYet.Use("fired.gear", "lost");
        Check("apart: it isn't used with a mod it hasn't been tested with", string.Join("; ", notYet.Find("fired.furniture", "lost")?.Changes ?? new List<string> { "none" }),
            "Scrap on the ship: All of it is lost, like the normal game");

        // without KeepUnlocks, each thing KeepFurniture keeps can be lost separately. The second part lists what else would change
        var kf = Apart("KeepFurniture");
        kf.NormalReady = false; // so KeepFurniture has to be the one deciding
        foreach (var (line, choice, want) in new[]
        {
            ("fired.furniture", "lost", "fired.furniture=lost"), ("fired.suits", "lost", "fired.furniture=lost,fired.suits=lost"),
            ("fired.furniture", "kept", "fired.suits=lost"), ("fired.upgrades", "lost", "fired.suits=lost,fired.upgrades=lost"),
            ("fired.gear", "lost", "fired.gear=lost,fired.suits=lost,fired.upgrades=lost"), ("fired.suits", "kept", "fired.gear=lost,fired.upgrades=lost"),
            ("fired.upgrades", "kept", "fired.gear=lost"), ("fired.gear", "kept", ""),
        })
        {
            var changes = kf.Find(line, choice)?.Changes ?? new List<string> { "no plan" };
            Check($"KeepFurniture only: {line} = {choice} changes nothing else", kf.Use(line, choice) + Where(kf) + string.Join("; ", changes), "KeepFurniture " + want);
        }
        var other = Apart("KeepUnlocks", "KeepFurniture");
        other.Use("fired.suits", "lost");
        Check("furniture, suits and upgrades are never separate while another mod decides", (other.Deciding == "KeepFurniture" || !other.Split.Keys.Any(k => k != "fired.scrap" && k != "fired.gear")).ToString(), "True");

        // the same choices, in the same order, as the fired menu test in SelfTest.cs: furniture, suits, upgrades, scrap, gear
        var run = Apart("KeepFurniture", "PersistentPurchasesRewritten", "KeepUnlocks");
        foreach (var (line, choice, want) in new[]
        {
            ("fired.scrap", "lost", "KeepFurniture: kept kept kept lost kept"),
            ("fired.gear", "lost", "KeepFurniture: kept kept kept lost lost"),
            ("fired.furniture", "lost", "KeepUnlocks: lost kept kept lost lost"),
            ("fired.upgrades", "lost", "KeepUnlocks: lost kept lost lost lost"),
            ("fired.suits", "lost", "KeepUnlocks: lost lost lost lost lost"),
            ("fired.furniture", "listed", "PersistentPurchasesRewritten: listed lost lost lost lost"),
            ("fired.suits", "listed", "PersistentPurchasesRewritten: listed listed lost lost lost"),
            ("fired.furniture", "kept", "KeepUnlocks: kept lost lost lost lost"),
            ("fired.scrap", "kept", "KeepUnlocks: kept lost lost kept lost"),
        })
        {
            string problem = run.Use(line, choice);
            var p = run.Plan;
            string Id(string id) => p.Now[p.Lines.First(l => l.Id == id)].Choice?.Id;
            Check($"the fired test's order: {line} = {choice}", problem + $"{run.Deciding}: {Id("fired.furniture")} {Id("fired.suits")} {Id("fired.upgrades")} {Id("fired.scrap")} {Id("fired.gear")}", want);
        }

        // what isn't ready or known
        // the same choices as the separate choices test in SelfTest.cs, worked out from the rules: nothing else changes, then the fewest
        // separate lines, then the mod that's already deciding
        var inOrder = Apart("KeepFurniture", "PersistentPurchasesRewritten", "KeepUnlocks");
        foreach (var (line, choice, want) in new[]
        {
            ("fired.gear", "lost", "KeepFurniture fired.gear=lost"),
            ("fired.scrap", "lost", "KeepFurniture fired.gear=lost,fired.scrap=lost"),
            ("fired.gear", "kept", "KeepFurniture fired.scrap=lost"),
            ("fired.furniture", "lost", "KeepUnlocks fired.gear=kept"), // KeepFurniture would need furniture and scrap to be separate
            ("fired.scrap", "kept", "KeepFurniture fired.furniture=lost"), // KeepUnlocks would need scrap and gear to be separate
            ("fired.gear", "lost", "KeepUnlocks fired.scrap=kept"), // KeepFurniture would need furniture and gear to be separate
            ("fired.furniture", "listed", "PersistentPurchasesRewritten fired.scrap=kept"),
            ("fired.gear", "kept", "PersistentPurchasesRewritten fired.gear=kept,fired.scrap=kept"),
            ("fired.scrap", "lost", "PersistentPurchasesRewritten fired.gear=kept"),
        })
            Check($"the separate choices test's order: {line} = {choice}", inOrder.Use(line, choice) + Where(inOrder), want);

        var none = new Game("fired", "KeepFurniture", "KeepUnlocks") { Ready = s => s == "tested", NormalReady = false, Roster = Tested((choice, e) => false) };
        Check("nothing can be picked until it's tested", string.Join("", none.Plan.Lines.SelectMany(l => l.Choices.Select(c => none.Show(l.Id, c.Id))).Distinct()),
            "none");
        var unsure = new Game("wipe", "NoDeathDespawn", "Enhancer") { Unsure = "Not sure" };
        Check("if we can't tell, it says so", unsure.Now("wipe.scrap"), "Not sure");
        Check("if we can't tell, picking something lists every other line", string.Join("; ", unsure.Find("wipe.scrap", "all").Changes), "Gear on the ship: All of it is kept, like the normal game");
        var missing = new Game("wipe", "NoDeathDespawn", "Enhancer");
        missing.Settings.Remove("Enhancer|mom.llama.enhancer|eScrapProtection");
        Check("a mod that's missing a setting (such as a new version) can't be used for it", missing.Show("wipe.scrap", "half"), "none");
        Check("no mods: the normal game, and nothing else to pick", new Game("wipe").Show("wipe.scrap", "all") + ", " + new Game("wipe").Now("wipe.scrap"),
            "none, All of it is lost, like the normal game");

        // every plan, starting from every choice, does exactly what it says
        int tried = 0;
        var wrong = new List<string>();
        foreach (var make in new Func<Game>[]
        {
            () => new Game("wipe", "NoDeathDespawn", "LCNoPropsLost", "ConfigurableWipe", "ScrapLossBalancer", "SaveOurLoot", "SafeSoloScrap", "PreventLoosingScrap", "Enhancer"),
            () => new Game("wipe", "ConfigurableWipe", "SaveOurLoot"),
            () => new Game("wipe", "SaveOurLoot", "Enhancer", "ScrapLossBalancer"),
            () => new Game("fired", "KeepFurniture", "PersistentPurchasesRewritten", "KeepUnlocks"),
            () => new Game("fired", "KeepUnlocks", "PersistentPurchasesRewritten"),
            () => Apart("KeepFurniture", "PersistentPurchasesRewritten", "KeepUnlocks"),
            () => Apart("KeepFurniture", "KeepUnlocks"),
            () => Apart("KeepFurniture"),
        })
        {
            var every = make().Plan.Lines.SelectMany(l => l.Choices.Select(c => (line: l.Id, choice: c.Id))).ToList();
            foreach (var first in every.Prepend((null, null)))
                foreach (var second in every)
                {
                    var game = make();
                    if (first.Item1 != null && (game.Find(first.Item1, first.Item2) == null || game.Use(first.Item1, first.Item2) != "")) continue;
                    string before = string.Join("|", game.Settings.Select(s => s.Value)) + game.Deciding;
                    if (game.Find(second.line, second.choice) == null) continue;
                    if (before != string.Join("|", game.Settings.Select(s => s.Value)) + game.Deciding) wrong.Add("planning changed something");
                    tried++;
                    string problem = game.Use(second.line, second.choice);
                    if (problem != "") wrong.Add($"{first} then {second}: {problem}");
                }
        }
        Check($"all {tried} plans did exactly what they said", tried < 200 ? "too few" : string.Join("\n", wrong.Take(5)), "");

        Console.WriteLine(failed == 0 ? $"ALL PASSED ({passed})" : $"{failed} FAILED, {passed} passed");
        return failed == 0 ? 0 : 1;
    }
}
