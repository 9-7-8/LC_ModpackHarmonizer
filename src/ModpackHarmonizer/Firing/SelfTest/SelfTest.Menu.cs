using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ModpackHarmonizer.Firing
{
    // Part of the game test (Debug builds only). Picking each choice in the menu, as someone at the terminal would, and checking what is left.
    internal static partial class SelfTest
    {
        // ---------------- picking what happens ----------------

        /// <summary>Every line that should be in the menu is there, and no others.</summary>
        static void CheckLines()
        {
            foreach (var o in Options.ForMenu())
            {
                Note($"menu: {o.Section} > {(o.Parent == "" ? "" : o.Parent + " > ")}{o.Label}: {o.Value}");
                foreach (var p in o.Picks.Where(_ => o.Id.StartsWith("line|")))
                    Note($"    {(p.Now ? "(now) " : "")}{p.Text}{(p.Off == "" ? "" : $" ({p.Off})")}{(p.Changes.Count == 0 ? "" : " [also changes " + string.Join("; ", p.Changes) + "]")}");
            }
            Check("ScienceBird Tweaks finished loading, so these results include its patches", () =>
                OtherMods.Setting("ScienceBird", Moon) is Found f && OtherMods.InUse(f) ? null : "it didn't");
            Check("the menu has a line for everything an installed mod affects, and no others", () =>
            {
                var shown = Options.ForMenu().Where(o => o.Id.StartsWith("line|")).Select(o => o.Id.Substring(5)).ToList();
                var wanted = OtherMods.Roster.Lines.Where(l => l.Entries.Any(e => !e.Blocked && OtherMods.Installed(e.Mod) != null)).Select(l => l.Id).ToList();
                // if its only mods aren't deciding, there's nothing in use to show
                wanted.Remove("fired.placement");
                shown.Remove("fired.placement");
                string missing = string.Join(", ", wanted.Except(shown)), extra = string.Join(", ", shown.Except(wanted));
                return missing == "" && extra == "" ? null : $"missing: {missing}. Extra: {extra}";
            });
        }

        /// <summary>Opens every page of the real terminal menu, except ones that would change something, and checks what it says.</summary>
        static void ReadMenu()
        {
            var timer = System.Diagnostics.Stopwatch.StartNew();
            var copy = Options.ForMenu();
            long first = timer.ElapsedMilliseconds;
            timer.Restart();
            Options.ForMenu();
            long second = timer.ElapsedMilliseconds;
            timer.Restart();
            Support.NotSupported();
            long unsupported = timer.ElapsedMilliseconds;
            timer.Restart();
            OtherMods.LookAgain();
            OtherMods.Find();
            Note($"building the menu took {first} ms, then {second} ms, for {copy.Count} lines. Looking for unsupported mods took {unsupported} ms, and finding settings took {timer.ElapsedMilliseconds} ms");
            string before = string.Join("\n", copy.Select(o => o.Id + o.Value));
            Menu.Source = () => copy;
            Check("every page of the real menu can be opened and read", ReadPages);
            Menu.Source = Options.ForMenu;
            Check("reading the menu changed nothing", () => string.Join("\n", Options.ForMenu().Select(o => o.Id + o.Value)) == before ? null : "something changed");
        }

        static string ReadPages()
        {
            var menu = new Menu();
            menu.Initialization();
            string main = menu.Text;
            Note("page:\n" + main);
            if (!main.Contains(Options.Wiped) || !main.Contains(Options.Fired)) return "the two sections aren't on the first page";
            string[] never = { "Leave", "Change them all", "Change it again" };
            var pages = new HashSet<string> { main };
            var todo = new Queue<List<int>>();
            todo.Enqueue(new List<int>());
            while (todo.Count > 0 && pages.Count < 400)
            {
                var path = todo.Dequeue();
                menu.Initialization();
                foreach (int step in path) menu.Pick(step);
                for (int i = 0; i < menu.Names.Count; i++)
                {
                    string name = menu.Names[i];
                    // only follow lines that open another page
                    if (never.Contains(name) || name == "Back" || name == "Enter the PIN" || menu.IsChange(i)) continue;
                    menu.Pick(i);
                    if (pages.Add(menu.Text))
                    {
                        Note("page:\n" + menu.Text);
                        todo.Enqueue(path.Concat(new[] { i }).ToList());
                    }
                    menu.Initialization();
                    foreach (int step in path) menu.Pick(step);
                }
            }
            Note($"{pages.Count} pages");
            string odd = pages.FirstOrDefault(p => p.Contains("{value}") || p.Contains(": ?"));
            return odd != null ? "a page has a value missing:\n" + odd : pages.Count >= 400 ? "there are too many pages to check" : null;
        }

        /// <summary>Picks a choice, agreeing to whatever else it says will change, then checks that nothing else did.</summary>
        static void Choose(string lineId, string choiceId, string wantedMod = null) => Check($"pick {lineId} = {choiceId}", () =>
        {
            string id = "line|" + lineId;
            var lines = Options.ForMenu().Where(o => o.Id.StartsWith("line|")).ToDictionary(o => o.Id, o => o);
            if (!lines.TryGetValue(id, out var line)) return "there's no such line";
            var pick = line.Picks.FirstOrDefault(p => p.Id == choiceId);
            if (pick == null) return "there's no such choice";
            if (pick.Off != "") return "it can't be picked: " + pick.Off;
            if (pick.Changes.Count > 0)
            {
                Note($"{lineId} = {choiceId} also changes {string.Join("; ", pick.Changes)}");
                Ask(id, choiceId);
                if (Options.ForMenu().Any(o => lines.TryGetValue(o.Id, out var old) && old.Value != o.Value)) return "it changed without agreeing to the other changes";
            }
            string answer = Ask(id, choiceId, pick.Changes);
            var now = Line(id);
            if (now?.Picks.FirstOrDefault(p => p.Now)?.Id != choiceId) return $"it's \"{now?.Value}\". The answer was: {answer}";
            if (answer != $"{now.Label}: {now.Value}.") return "the answer was: " + answer;
            if (now.Value != pick.Text) return $"it said \"{pick.Text}\", but it's \"{now.Value}\"";
            var when = lineId.StartsWith("fired") ? When.Fired : When.EveryoneDied;
            var on = Deciders.On(when);
            Note($"{lineId} = {choiceId}: \"{now.Value}\", {now.Note}");
            return on.Count > 1 ? "more than one is on: " + string.Join(", ", on.Select(d => d.Name))
                : wantedMod != null && (on.FirstOrDefault() ?? Deciders.NormalGame).Name != wantedMod ? $"{on.FirstOrDefault()?.Name ?? "nothing"} is on, not {wantedMod}" : null;
        });

        /// <summary>How many of 10 pieces Save Our Loot can save, using the same random numbers as its code. Its first one is for
        /// saving everything. The dead player's body counts as scrap and can come anywhere in the list, so it can use any of the next 11.</summary>
        static List<int> Rolls(float chance)
        {
            var random = new System.Random(seed + 369);
            random.NextDouble(); // never Skip(1): LINQ can skip it without making the roll, so every later one would be wrong
            return WithBody(random, n => n >= 1f - chance);
        }

        /// <summary>The same for Lethal Company Enhancer's coin flips. It doesn't roll for saving everything first.</summary>
        static List<int> Flips() => WithBody(new System.Random(seed + 83), n => n > 0.49);

        static List<int> WithBody(System.Random random, Func<double, bool> isSaved)
        {
            var saved = new List<bool>();
            for (int i = 0; i < 11; i++) saved.Add(isSaved(random.NextDouble()));
            return saved.Select(body => saved.Count(s => s) - (body ? 1 : 0)).Distinct().ToList();
        }

        static void Left(string what, int scrap, int gear) => Check($"{what}: {scrap} scrap and {gear} gear are left", () => Counts() == $"{scrap} scrap, {gear} gear" ? null : Counts());

        static IEnumerator MenuWipeRun()
        {
            foreach (string choice in new[] { "all", "valuelosteach", "valuelost", "old", "valuesaved", "each", "none" })
            {
                Choose("wipe.scrap", choice);
                if (choice == "valuesaved") SetOther("MrHydralisk.SaveOurLoot", "SaveAllChance", "0"); // its 25% chance to save everything would hide the results
                yield return Stock(5);
                yield return EveryoneDies("scrap = " + choice);
                int scrap = choice == "all" ? 10 : choice == "old" ? 5 : choice == "none" ? 0
                    : choice == "valuesaved" ? 2 // 25%, and each piece is worth 10: it stops once less than 25 is left
                    : -1; // the rest are checked below
                if (choice == "valuelost" || choice == "valuelosteach")
                    Check($"scrap = {choice}: about 12.5% of its value is lost, and no gear", () => (Aboard(ScrapName).Count == 8 || Aboard(ScrapName).Count == 9) && Aboard(GearName).Count == 10 ? null : Counts());
                else if (choice == "each")
                    Check("scrap = each: the same number are left as its random numbers save at 50%", () =>
                        Rolls(0.5f).Contains(Aboard(ScrapName).Count) && Aboard(GearName).Count == 10 ? null : $"{Counts()}, not {string.Join(" or ", Rolls(0.5f))}");
                else Left("scrap = " + choice, scrap, 10);
                if (choice == "old") Check("scrap = old: it's the old scrap", () => Aboard(ScrapName).All(g => g.scrapPersistedThroughRounds) ? null : "some of it's new");
            }

            // when several mods can do the same thing, only the first is usually picked. Each one has to work when it's the one deciding
            foreach (var (owner, name) in new[] { ("KeepScrap", "KeepScrap (Dammsugare)"), ("LCNoPropsLost", "LCNoPropsLost") })
            {
                Settings.Died.Value = owner;
                Choose("wipe.scrap", "all", name);
                yield return Stock(5);
                yield return EveryoneDies("scrap = all, with " + name);
                Left("scrap = all, with " + name, 10, 10);
            }

            // gear and scrap together, with Save Our Loot doing both
            Choose("wipe.gear", "eachlost", "Save Our Loot");
            SetOther("MrHydralisk.SaveOurLoot", "EquipmentLossChance", "1"); // other gear, such as the clipboard, would change anything in between
            Choose("wipe.scrap", "all", "Save Our Loot");
            yield return Stock(5);
            yield return EveryoneDies("scrap = all, gear = eachlost");
            Left("scrap = all, gear = eachlost at 100%", 10, 0);
            Check("LethalWashing only protects scrap now", () => Connections.GearIsOn ? null : "it doesn't");
            // LethalWashing still has to keep scrap worth nothing. ScienceBird Tweaks would keep it too
            SetOther("ScienceBird.ScienceBirdTweaks", "Keep Worthless Scrap", "false");
            Choose("wipe.scrap", "none", "Save Our Loot");
            yield return Stock(5);
            Aboard(ScrapName)[0].SetScrapValue(0);
            yield return EveryoneDies("scrap = none, gear = eachlost, with one piece of scrap worth nothing");
            Left("only the scrap worth nothing is saved, by LethalWashing", 1, 0);
            Choose("wipe.gear", "all");
            yield return NormalGame(When.EveryoneDied);
            Check("LethalWashing is back to normal, because nothing can lose gear now", () => Connections.GearIsOn ? "it isn't" : null);
            yield return Stock(5);
            yield return EveryoneDies("the normal game");
            Left("every supported mod off", 0, 10);
        }

        static IEnumerator NormalGame(When when)
        {
            Settings.InCharge(when).Value = Deciders.NormalGame.Owner;
            Check($"{when}: every supported mod is off", () => Deciders.On(when).Count == 0 ? null : string.Join(", ", Deciders.On(when).Select(d => d.Name)));
            yield return null;
        }

        static IEnumerator MenuFiredRun()
        {
            int tv = Find("Television"), suit = Find("Hazard suit"), teleporter = Find("Teleporter");
            Check("find the television, hazard suit and teleporter", () => tv >= 0 && suit >= 0 && teleporter >= 0 ? null : $"{tv}, {suit}, {teleporter}");
            if (tv < 0 || suit < 0 || teleporter < 0) yield break;
            // each step changes one thing, then checks them all: the line, the choice, then what's left
            // tools/plan_test goes through the same choices in the same order
            var steps = new (string line, string choice, int tvs, int suits, int teleporters, int scrap, int gear)[]
            {
                (null, "what's used before anyone picks", 1, 1, 1, 10, 10),
                ("fired.scrap", "lost", 1, 1, 1, 0, 10),
                ("fired.gear", "lost", 1, 1, 1, 0, 0),
                ("fired.furniture", "lost", 0, 1, 1, 0, 0),
                ("fired.upgrades", "lost", 0, 1, 0, 0, 0),
                ("fired.suits", "lost", 0, 0, 0, 0, 0),
                ("fired.furniture", "listed", 1, 0, 0, 0, 0),
                ("fired.suits", "listed", 1, 1, 0, 0, 0),
                ("fired.furniture", "kept", 1, 0, 0, 0, 0), // KeepUnlocks, with its suits still set to be lost. The menu says so first
                ("fired.scrap", "kept", 1, 0, 0, 10, 0),
                (null, "the normal game", 0, 0, 0, 0, 0),
            };
            foreach (var (line, choice, tvs, suits, teleporters, scrap, gear) in steps)
            {
                string what = line == null ? choice : $"{line} = {choice}";
                if (line != null) Choose(line, choice);
                else if (choice == "the normal game")
                {
                    Settings.Separately.Value = ""; // otherwise, scrap and gear still use their own choices
                    yield return NormalGame(When.Fired);
                }
                foreach (int id in new[] { tv, suit, teleporter }) yield return Buy(id);
                yield return Stock();
                // PersistentPurchasesRewritten puts back furniture that has been moved. The first time, the TV hasn't been
                bool moved = line == "fired.suits" && choice == "listed";
                var spot = Vector3.zero;
                if (moved)
                {
                    var before = Spot(tv);
                    Check($"{what}: the Television hadn't been moved before", () => Unlockables[tv].placedPosition == Vector3.zero ? null : $"it had, to {Unlockables[tv].placedPosition}");
                    var placed = Object.FindObjectsOfType<PlaceableShipObject>().First(p => p.unlockableID == tv);
                    // towards the middle of the ship, so it's still inside
                    var to = before + Vector3.ClampMagnitude(Vector3.ProjectOnPlane(Ship.shipInnerRoomBounds.bounds.center - before, Vector3.up), 1.5f);
                    ShipBuildModeManager.Instance.PlaceShipObject(to, placed.mainMesh.transform.eulerAngles, placed, false);
                    yield return new WaitForSecondsRealtime(1f);
                    spot = Spot(tv);
                    Check($"{what}: the Television has been moved, and is inside the ship", () => Vector3.Distance(before, spot) < 0.5f ? $"it only moved from {before} to {spot}"
                        : Unlockables[tv].placedPosition == Vector3.zero ? "the game didn't save that it moved" : Ship.shipInnerRoomBounds.bounds.Contains(spot) ? null : $"it's at {spot}");
                }
                yield return GetFired(what);
                yield return new WaitForSecondsRealtime(8f); // these can buy things back, then store them, a few seconds later
                Left(what, scrap, gear);
                InPlace(what, tv, teleporter);
                if (moved) Check($"{what}: the Television is back where it was moved to", () =>
                    Copies(tv) == 1 && Vector3.Distance(Spot(tv), spot) < 0.5f ? null : $"it's at {(Copies(tv) == 1 ? Spot(tv).ToString() : "nowhere")}, not {spot}");
                foreach (var (id, wanted) in new[] { (tv, tvs), (suit, suits), (teleporter, teleporters) })
                    Check($"{what}: {Unlockables[id].unlockableName} {(wanted == 1 ? "kept" : "lost")}", () => (wanted == 1 ? Kept(id) : Copies(id) == 0 && !Unlockables[id].inStorage) ? null
                        : $"there are {Copies(id)}, unlocked {Unlockables[id].hasBeenUnlockedByPlayer}, in storage {Unlockables[id].inStorage}");
                if (line == "fired.furniture" && choice == "kept")
                    Check($"{what}: the menu says it goes in storage", () => Line("line|fired.furniture").Value == "Kept, and put in storage" ? null : Line("line|fired.furniture").Value);
                if (Line("line|fired.furniture").Value == "Kept, and put in storage")
                    Check($"{what}: the Television is in storage, as the menu says", () => Unlockables[tv].inStorage && Copies(tv) == 0 ? null : "it isn't");
                if (line == null) continue;
                Check($"{what}: the menu still says the same", () => Line("line|" + line)?.Picks.FirstOrDefault(p => p.Now)?.Id == choice ? null : "it doesn't");
            }
        }

        static string Outside(IEnumerable<GrabbableObject> items)
        {
            var outside = items.Where(g => g == null || !Ship.shipInnerRoomBounds.bounds.Contains(g.transform.position)).ToList();
            return outside.Count == 0 ? null : $"{outside.Count} aren't. The first {(outside[0] == null ? "is gone" : "is at " + outside[0].transform.position)}, and the ship is {Ship.shipInnerRoomBounds.bounds}";
        }

        static IEnumerator MenuSplitRun()
        {
            int tv = Find("Television"), suit = Find("Hazard suit"), teleporter = Find("Teleporter"), table = Find("Table");
            Check("find the television, hazard suit, teleporter and table", () => new[] { tv, suit, teleporter, table }.All(i => i >= 0) ? null : $"{tv}, {suit}, {teleporter}, {table}");
            if (new[] { tv, suit, teleporter, table }.Any(i => i < 0)) yield break;
            const string KF = "KeepFurniture (PixL)", KU = "KeepUnlocks", PPR = "PersistentPurchasesRewritten";
            Check("nothing is chosen separately at first, and none of those patches are on", () => Settings.Separately.Value != "" ? Settings.Separately.Value : Splitting.IsOn ? "they're on" : null);
            // each step changes one line (plan_test checks which mods they use). The ones without a line are set directly, because the menu
            // prefers a mod that needs fewer separate lines
            var steps = new (string line, string choice, string mod, int tvs, int suits, int teleporters, int scrap, int gear)[]
            {
                ("fired.gear", "lost", KF, 1, 1, 1, 10, 0),
                ("fired.scrap", "lost", KF, 1, 1, 1, 0, 0),
                ("fired.gear", "kept", KF, 1, 1, 1, 0, 10),
                ("fired.furniture", "lost", KU, 0, 1, 1, 0, 10),
                ("fired.scrap", "kept", KF, 0, 1, 1, 10, 10), // only furniture has to be separate. With KeepUnlocks, it'd be scrap and gear
                (null, "fired.gear=kept,fired.scrap=kept", KU, 0, 1, 1, 10, 10), // so set KeepUnlocks directly
                ("fired.gear", "lost", KU, 0, 1, 1, 10, 0),
                ("fired.furniture", "listed", PPR, 1, 1, 0, 10, 0),
                ("fired.gear", "kept", PPR, 1, 1, 0, 10, 10),
                ("fired.scrap", "lost", PPR, 1, 1, 0, 0, 10),
                (null, "fired.gear=kept", null, 0, 0, 0, 0, 10),
                (null, "fired.scrap=kept", null, 0, 0, 0, 10, 0),
                (null, "fired.gear=kept,fired.scrap=kept", null, 0, 0, 0, 10, 10),
            };
            foreach (var (line, choice, mod, tvs, suits, teleporters, scrap, gear) in steps)
            {
                string what = line == null ? (mod ?? "normal game") + ", " + choice : $"{line} = {choice}, with {mod}";
                if (line != null) Choose(line, choice, mod);
                else
                {
                    Settings.Separately.Value = choice;
                    if (mod == null) yield return NormalGame(When.Fired);
                    else
                    {
                        Settings.Fired.Value = Deciders.For(When.Fired).Single(d => d.Name == mod).Owner;
                        yield return null;
                        Check($"{what}: only {mod} is on", () => Deciders.On(When.Fired).Select(d => d.Name).SequenceEqual(new[] { mod }) ? null
                            : string.Join(", ", Deciders.On(When.Fired).Select(d => d.Name)));
                    }
                    Check($"{what}: only those lines are separate", () => Settings.Separately.Value == choice ? null : Settings.Separately.Value);
                }
                Check($"{what}: the patches that choose them separately are on", () => Splitting.IsOn ? null : "they aren't");
                foreach (int id in new[] { tv, suit, teleporter, table }) yield return Buy(id);
                yield return Stock();
                // as if a player had put them there: items on furniture are its children
                var furniture = Object.FindObjectsOfType<PlaceableShipObject>().FirstOrDefault(p => p.unlockableID == table)?.parentObject;
                var onTable = Aboard(ScrapName).Take(3).Concat(Aboard(GearName).Take(3)).ToList();
                Check($"{what}: set up: 3 scrap and 3 gear on the table", () => furniture == null ? "there's no table" : onTable.Count == 6 ? null : $"only {onTable.Count}");
                InPlace(what + ", before", tv, teleporter, table);
                // items stay at targetFloorPosition, which is relative to what they're on, so set that as the game does
                if (furniture != null) foreach (var item in onTable)
                    {
                        item.transform.SetParent(furniture.transform, true);
                        item.transform.position = furniture.GetComponentInChildren<PlaceableShipObject>().placeObjectCollider.bounds.center + Vector3.up * 0.5f;
                        item.startFallingPosition = item.targetFloorPosition = item.transform.localPosition;
                        item.fallTime = 1f;
                        item.hasHitGround = item.reachedFloorTarget = true;
                    }
                yield return new WaitForSecondsRealtime(1f);
                Check($"{what}: the items on the table are inside the ship before being fired", () => Outside(onTable));
                yield return GetFired(what);
                yield return new WaitForSecondsRealtime(8f);
                Left(what, scrap, gear);
                InPlace(what, tv, teleporter, table);
                Check($"{what}: everything that's kept is inside the ship", () => Outside(Aboard(ScrapName).Concat(Aboard(GearName))));
                foreach (var (id, wanted) in new[] { (tv, tvs), (suit, suits), (teleporter, teleporters) })
                    Check($"{what}: {Unlockables[id].unlockableName} {(wanted == 1 ? "kept" : "lost")}", () => (wanted == 1 ? Kept(id) : Copies(id) == 0 && !Unlockables[id].inStorage) ? null
                        : $"there are {Copies(id)}, unlocked {Unlockables[id].hasBeenUnlockedByPlayer}, in storage {Unlockables[id].inStorage}");
                Check($"{what}: the menu says the same", () =>
                {
                    string now = string.Join(", ", new[] { "fired.scrap", "fired.gear" }.Select(l => Line("line|" + l)?.Picks.FirstOrDefault(p => p.Now)?.Id));
                    string wanted = $"{(scrap > 0 ? "kept" : "lost")}, {(gear > 0 ? "kept" : "lost")}";
                    return now == wanted ? null : $"it says {now}, not {wanted}";
                });
            }
            Settings.Separately.Value = "";
            Settings.Fired.Value = "";
            Check("with nothing chosen separately, none of those patches are on", () => Deciders.PatchesOn(Deciders.Furniture).Any(p => p.patch.owner.StartsWith(Plugin.Guid)) ? "some are" : null);
            Settings.Enabled.Value = false;
            Check("turned off, every mod's patches are back in their original order", PatchOrder.Difference);
            Settings.Enabled.Value = true;
        }
    }
}
