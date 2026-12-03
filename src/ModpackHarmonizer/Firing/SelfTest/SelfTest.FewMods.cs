using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ModpackHarmonizer.Firing
{
    // Part of the game test (Debug builds only). Only one or two mods for each event, the owned-things test, and three more team death mods.
    internal static partial class SelfTest
    {
        // ---------------- only a few mods ----------------

        static string LinesShown() => string.Join(", ", Options.ForMenu().Where(o => o.Id.StartsWith("line|")).Select(o => o.Id.Substring(5)));

        static string Offered(string line) => string.Join(", ", Line("line|" + line)?.Picks.Select(p => p.Id + (p.Off == "" ? "" : " (off)")) ?? new[] { "no line" });

        static void Is(string what, string got, string want) => Check(what, () => got == want ? null : $"\"{got}\", not \"{want}\"");

        /// <summary>One mod for each event: it doesn't change anything by itself, but its line is there, and it can be switched off.</summary>
        static IEnumerator OneRun()
        {
            Settings.Enabled.ConfigFile.SaveOnConfigSet = false;
            foreach (When when in Enum.GetValues(typeof(When)))
                Check($"{when}: one mod is on, and nothing is being switched", () => Deciders.On(when).Count == 1 && Deciders.SwitchedTo(when) == null ? null : $"{Deciders.On(when).Count} on, switched to {Deciders.SwitchedTo(when)?.Name}");
            Check("nothing is switched off, no settings have changed, and there are no warnings", () => Deciders.SwitchedOff.Any() ? "some are off" : Directory.Exists(BackupsFolder) ? "there's a backup folder"
                : Support.Warnings.Any() ? string.Join("; ", Support.Warnings) : null);
            Is("only the lines these two mods affect are shown", LinesShown(), "wipe.scrap, fired.furniture, fired.suits, fired.upgrades, fired.scrap, fired.gear");
            Is("scrap after a team death: what can be picked", Offered("wipe.scrap"), "all, none");
            Is("scrap when fired: what can be picked", Offered("fired.scrap"), "kept, lost");
            ReadMenu();

            yield return Stock(5);
            yield return EveryoneDies("before anyone picks");
            Left("before anyone picks, NoDeathDespawn saves it all", 10, 10);
            foreach (var (choice, mod, scrap) in new[] { ("none", "the normal game", 0), ("all", "NoDeathDespawn", 10) })
            {
                Choose("wipe.scrap", choice, mod);
                yield return Stock(5);
                yield return EveryoneDies("scrap = " + choice);
                Left("scrap = " + choice, scrap, 10);
            }

            int tv = Find("Television"), suit = Find("Hazard suit");
            Check("find the television and the hazard suit", () => tv >= 0 && suit >= 0 ? null : $"{tv}, {suit}");
            if (tv < 0 || suit < 0) yield break;
            foreach (var (line, choice, mod, scrap, gear, tvs) in new[]
            {
                (null, "before anyone picks", null, 10, 10, 1), ("fired.gear", "lost", "KeepFurniture (PixL)", 10, 0, 1),
                // this doesn't lose the suit too
                ("fired.furniture", "lost", "KeepFurniture (PixL)", 10, 0, 0), ("fired.gear", "kept", "KeepFurniture (PixL)", 10, 10, 0),
            })
            {
                string what = line == null ? choice : $"{line} = {choice}";
                if (line != null) Choose(line, choice, mod);
                yield return Buy(tv);
                yield return Buy(suit);
                yield return Stock();
                yield return GetFired(what);
                yield return new WaitForSecondsRealtime(8f);
                Left(what, scrap, gear);
                foreach (var (id, kept) in new[] { (tv, tvs), (suit, 1) })
                    Check($"{what}: {Unlockables[id].unlockableName} {(kept == 1 ? "kept" : "lost")}", () => (kept == 1 ? Kept(id) : Copies(id) == 0) ? null : $"there are {Copies(id)}");
            }
            Check("nothing failed to switch", () => Deciders.Failed.Any() ? string.Join(", ", Deciders.Failed) : null);
        }

        static IEnumerator OwnedRun()
        {
            Settings.Enabled.ConfigFile.SaveOnConfigSet = false;
            const string KF = "KeepFurniture (PixL)";
            int tv = Find("Television"), suit = Find("Hazard suit"), teleporter = Find("Teleporter"), table = Find("Table"), cupboard = Find("Cupboard");
            Check("find everything it needs", () => new[] { tv, suit, teleporter, table, cupboard }.All(i => i >= 0) ? null : $"{tv}, {suit}, {teleporter}, {table}, {cupboard}");
            Check("KeepFurniture is the only mod for being fired", () => Deciders.On(When.Fired).Count == 1 && Deciders.On(When.Fired)[0].Name == KF ? null : string.Join(", ", Deciders.On(When.Fired).Select(d => d.Name)));
            if (failed > 0) yield break;
            string save = GameNetworkManager.Instance.currentSaveFileName;
            // each step changes one line, and nothing else. For the last two, the mod doesn't matter, because only the normal game is left
            foreach (var (line, choice, mod, tvs, suits, teleporters, scrap, gear) in new (string, string, string, int, int, int, int, int)[]
            {
                ("fired.furniture", "lost", KF, 0, 1, 1, 10, 10),
                ("fired.suits", "lost", KF, 0, 0, 1, 10, 10),
                ("fired.furniture", "kept", KF, 1, 0, 1, 10, 10),
                ("fired.upgrades", "lost", KF, 1, 0, 0, 10, 10),
                ("fired.suits", "kept", KF, 1, 1, 0, 10, 10),
                ("fired.gear", "lost", KF, 1, 1, 0, 10, 0),
                ("fired.furniture", "lost", KF, 0, 1, 0, 10, 0),
                ("fired.suits", "lost", null, 0, 0, 0, 10, 0),
                ("fired.scrap", "lost", null, 0, 0, 0, 0, 0),
            })
            {
                string what = $"{line} = {choice}";
                Check($"{what}: it wouldn't change anything else", () => Line("line|" + line).Picks.First(p => p.Id == choice) is Pick p && p.Off == "" && p.Changes.Count == 0 ? null
                    : "it would: " + string.Join("; ", Line("line|" + line).Picks.First(x => x.Id == choice).Changes));
                Choose(line, choice, mod);
                foreach (int id in new[] { tv, suit, teleporter, table }) yield return Buy(id);
                InPlace(what + ", before", tv, teleporter, table);
                var bought = Spot(tv);
                // it was just bought again if it was lost last time, so it mustn't be in its old spot
                if (!Unlockables[tv].hasBeenMoved) Check($"{what}: a Television that was lost and bought again isn't where it was moved to", () =>
                    movedTo == Vector3.zero || Vector3.Distance(bought, movedTo) > 0.3f ? null : $"it's at {bought}");
                yield return Stock();
                // move the TV and wear the suit, so there's more to reset
                var placed = Object.FindObjectsOfType<PlaceableShipObject>().First(p => p.unlockableID == tv);
                ShipBuildModeManager.Instance.PlaceShipObject(bought + Vector3.ClampMagnitude(Vector3.ProjectOnPlane(Ship.shipInnerRoomBounds.bounds.center - bought, Vector3.up), 1f),
                    placed.mainMesh.transform.eulerAngles, placed, false);
                UnlockableSuit.SwitchSuitForPlayer(Ship.localPlayerController, suit, false);
                GameNetworkManager.Instance.SaveGame(); // so there are old values in the save
                yield return new WaitForSecondsRealtime(1f);
                movedTo = Spot(tv);
                var furniture = Object.FindObjectsOfType<PlaceableShipObject>().First(p => p.unlockableID == table);
                foreach (var item in Aboard(ScrapName).Take(3).Concat(Aboard(GearName).Take(3)).ToList())
                {
                    item.transform.SetParent(furniture.parentObject.transform, true);
                    item.transform.position = furniture.placeObjectCollider.bounds.center + Vector3.up * 0.5f;
                    item.startFallingPosition = item.targetFloorPosition = item.transform.localPosition;
                    item.fallTime = 1f;
                    item.hasHitGround = item.reachedFloorTarget = true;
                }
                yield return new WaitForSecondsRealtime(1f);
                yield return GetFired(what);
                yield return new WaitForSecondsRealtime(4f);
                Left(what, scrap, gear);
                Check($"{what}: everything that's kept is inside the ship", () => Outside(Aboard(ScrapName).Concat(Aboard(GearName))));
                InPlace(what, tv, teleporter, table);
                foreach (var (id, wanted) in new[] { (tv, tvs), (table, tvs), (suit, suits), (teleporter, teleporters) })
                    Check($"{what}: {Unlockables[id].unlockableName} {(wanted == 1 ? "kept" : "lost")}", () => (wanted == 1 ? Kept(id) : Copies(id) == 0 && !Unlockables[id].hasBeenUnlockedByPlayer && !Unlockables[id].inStorage) ? null
                        : $"there are {Copies(id)}, unlocked {Unlockables[id].hasBeenUnlockedByPlayer}, in storage {Unlockables[id].inStorage}");
                Check($"{what}: the Cupboard, which comes with the ship, is still there", () => Copies(cupboard) == 1 ? null : $"there are {Copies(cupboard)}");
                Check($"{what}: the player is wearing the {(suits == 1 ? "hazard" : "first")} suit", () => Ship.localPlayerController.currentSuitID == (suits == 1 ? suit : 0) ? null : $"it's suit {Ship.localPlayerController.currentSuitID}");

                // what would come back after a reload
                GameNetworkManager.Instance.SaveGame();
                yield return new WaitForSecondsRealtime(1f);
                Check($"{what}: the save has the same things", () =>
                {
                    var saved = ES3.KeyExists("UnlockedShipObjects", save) ? ES3.Load<int[]>("UnlockedShipObjects", save) : new int[0];
                    foreach (var (id, wanted) in new[] { (tv, tvs), (table, tvs), (suit, suits), (teleporter, teleporters) })
                        if (saved.Contains(id) != (wanted == 1)) return $"{Unlockables[id].unlockableName} {(saved.Contains(id) ? "would come back" : "would be gone")}";
                    return ES3.KeyExists("ShipUnlockMoved_Television", save) == (tvs == 1) ? null : tvs == 1 ? "the Television's spot is gone" : "the Television's old spot is still saved";
                });
            }
            // everything was just lost, so a TV is the only thing left to lose. The Orange suit seems to always be on the saved list
            // (the game never clears a suit's moved or in storage mark), so the list probably isn't empty in normal play. This
            // clears its marks to test a list that really is empty, in case another mod does the same, then puts them back
            var orange = Unlockables[0];
            var marks = (orange.hasBeenUnlockedByPlayer, orange.hasBeenMoved, orange.inStorage);
            Note($"{orange.unlockableName}: owned {marks.hasBeenUnlockedByPlayer}, moved {marks.hasBeenMoved}, in storage {marks.inStorage}, comes with the ship {orange.alreadyUnlocked}");
            orange.hasBeenUnlockedByPlayer = orange.hasBeenMoved = orange.inStorage = false;
            Settings.Fired.Value = "PixL.KeepFurniture";
            Settings.Separately.Value = "fired.furniture=lost";
            const string last = "the only thing left is lost";
            Check($"{last}: KeepFurniture decides, and only furniture is lost", () => Deciders.On(When.Fired).Count == 1 && Splitting.IsOn && Splitting.Write(Splitting.Chosen(When.Fired)) == "fired.furniture=lost"
                ? null : $"{Deciders.On(When.Fired).Count} on, {Splitting.IsOn}, {Splitting.Write(Splitting.Chosen(When.Fired))}");
            yield return Buy(tv);
            GameNetworkManager.Instance.SaveGame();
            yield return new WaitForSecondsRealtime(1f);
            Check($"{last}: set up: the save's list only has the Television", () =>
            {
                var saved = ES3.KeyExists("UnlockedShipObjects", save) ? ES3.Load<int[]>("UnlockedShipObjects", save) : new int[0];
                return saved.Length == 1 && saved[0] == tv ? null : "it has " + string.Join(", ", saved.Select(i => Unlockables[i].unlockableName));
            });
            yield return GetFired(last);
            yield return new WaitForSecondsRealtime(4f);
            GameNetworkManager.Instance.SaveGame();
            yield return new WaitForSecondsRealtime(1f);
            Check($"{last}: the Television is gone, and wouldn't come back after a reload", () => Copies(tv) > 0 || Unlockables[tv].hasBeenUnlockedByPlayer ? "it's still here"
                : ES3.KeyExists("UnlockedShipObjects", save) && ES3.Load<int[]>("UnlockedShipObjects", save).Contains(tv) ? "it would come back" : null);
            Check($"{last}: the list really was empty, so it was deleted", () => ES3.KeyExists("UnlockedShipObjects", save) ? "it has " + string.Join(", ", ES3.Load<int[]>("UnlockedShipObjects", save)) : null);
            (orange.hasBeenUnlockedByPlayer, orange.hasBeenMoved, orange.inStorage) = marks;

            Settings.Separately.Value = "";
            Settings.Fired.Value = "";
            Check("with nothing chosen separately, none of those patches are on", () => Deciders.PatchesOn(Deciders.Furniture).Any(p => p.patch.owner.StartsWith(Plugin.Guid)) ? "some are" : null);
            Check("no warnings, and nothing failed to switch", () => Support.Warnings.Any() ? string.Join("; ", Support.Warnings) : Deciders.Failed.Any() ? "something did" : null);
        }

        /// <summary>Where the owned test last moved the TV.</summary>
        static Vector3 movedTo;

        /// <summary>One mod saves all the scrap, and another saves about half. You pick by what happens, not by which mod does it.</summary>
        static IEnumerator TwoRun()
        {
            Settings.Enabled.ConfigFile.SaveOnConfigSet = false;
            Check("no warnings", () => Support.Warnings.Any() ? string.Join("; ", Support.Warnings) : null);
            Check("team deaths: only one of the two is on", () => Deciders.On(When.EveryoneDied).Count == 1 && Deciders.For(When.EveryoneDied).Count == 2 ? null
                : $"{Deciders.On(When.EveryoneDied).Count} of {Deciders.For(When.EveryoneDied).Count}");
            Is("only the lines these mods affect are shown", LinesShown(), "wipe.scrap, fired.furniture, fired.suits, fired.upgrades, fired.placement");
            Is("scrap after a team death: what can be picked", Offered("wipe.scrap"), "all, half, none");
            Check("the choices say what happens, without naming a mod", () =>
            {
                var texts = Line("line|wipe.scrap").Picks.Select(p => p.Text).ToList();
                return texts.SequenceEqual(new[] { "All of it is saved", "Each piece has about a 50% chance of being saved", "All of it is lost, like the normal game" }) ? null : string.Join(" | ", texts);
            });
            ReadMenu();
            foreach (var (choice, mod) in new[] { (null, null), ("half", "Lethal Company Enhancer"), ("all", null), ("none", null), ("half", null) })
            {
                string what = choice == null ? "before anyone picks" : "scrap = " + choice;
                if (choice != null) Choose("wipe.scrap", choice, mod);
                yield return Stock(5);
                yield return EveryoneDies(what);
                if (choice == "half") Check($"{what}: the same number are left as its random numbers save", () => Flips().Contains(Aboard(ScrapName).Count) && Aboard(GearName).Count == 10 ? null : $"{Counts()}, not {string.Join(" or ", Flips())}");
                else Left(what, choice == "none" ? 0 : 10, 10);
            }

            int suit = Find("Hazard suit");
            foreach (bool keep in new[] { true, false })
            {
                Choose("fired.suits", keep ? "kept" : "lost");
                yield return Buy(suit);
                yield return GetFired("suits " + (keep ? "kept" : "lost"));
                yield return new WaitForSecondsRealtime(8f);
                Check($"suits are {(keep ? "kept" : "lost")}", () => (keep ? Kept(suit) : Copies(suit) == 0) ? null : $"there are {Copies(suit)}");
            }
            Check("nothing failed to switch", () => Deciders.Failed.Any() ? string.Join(", ", Deciders.Failed) : null);
        }

        // ---------------- three more team death mods ----------------

        static IEnumerator MoreRun()
        {
            Settings.Enabled.ConfigFile.SaveOnConfigSet = false;
            const string LCE = "Lethal Company Enhancer", CW = "ConfigurableWipe", DLAS = "DontLoseAllScrap";
            var more = Deciders.All.Where(d => new[] { LCE, CW, DLAS }.Contains(d.Name)).ToList();
            Check("all three are installed, with every patch we expect", () => more.Count == 3 && more.All(Deciders.Supported) ? null
                : string.Join(", ", more.Where(Deciders.Supported).Select(d => d.Name)) + " only");
            Check("at the start, they're switched off, and one other mod decides", () => more.Any(AnyPatchOn) ? more.First(AnyPatchOn).Name + " is on" : Deciders.On(When.EveryoneDied).Count == 1 ? null : "not just one is on");
            Check("ScienceBird Tweaks finished loading, so these results include its patches", () => OtherMods.Setting("ScienceBird", Moon) is Found f && OtherMods.InUse(f) ? null : "it didn't");
            Check("ConfigurableWipe uses game code that's gone, and none of the other mods do", () =>
            {
                string broken = string.Join(", ", Deciders.All.Where(Deciders.Installed).Where(d => Deciders.Broken(d) != null).Select(d => d.Name));
                return broken == CW ? null : broken == "" ? "none were found" : broken;
            });
            Check("the host is warned about it, and that's the only warning", () => Support.Warnings.Count() == 1 && Support.Warnings.First().StartsWith("ConfigurableWipe doesn't work with this version of the game")
                && Support.Warnings.First().Contains("switched off") ? null : string.Join("; ", Support.Warnings));
            Settings.Died.Value = "Exund.ConfigurableWipe";
            Check("it stays off, even if it's the mod chosen in our config", () => AnyPatchOn(Deciders.All.First(d => d.Name == CW)) ? "it's on" : Deciders.InCharge(When.EveryoneDied)?.Name == CW ? "it's deciding" : null);
            Check("the menu doesn't offer anything that only it can do", () => Line("line|wipe.gear").Picks.Any(p => p.Id == "eachkept") ? "it does" : null);
            if (failed > 0) yield break;

            foreach (var (owner, name, choice) in new[]
            {
                ("Jacobmpp.DontLoseAllScrap", DLAS, "all"),
                ("mom.llama.enhancer", LCE, "all"), ("mom.llama.enhancer", LCE, "half"), ("mom.llama.enhancer", LCE, "none"),
            })
            {
                string what = $"{name}, scrap = {choice}";
                Settings.Died.Value = owner;
                Choose("wipe.scrap", choice, name);
                yield return Stock(5);
                yield return EveryoneDies(what);
                if (choice == "half") Check($"{what}: the same number are left as its random numbers save", () => Flips().Contains(Aboard(ScrapName).Count) && Aboard(GearName).Count == 10 ? null : $"{Counts()}, not {string.Join(" or ", Flips())}");
                else Left(what, choice == "all" ? 10 : 0, 10);
                Check($"{what}: it's still the only one on", () => OnlyThisIsOn(Deciders.All.First(d => d.Owner == owner)));
            }

            Settings.Enabled.Value = false;
            // turning us off puts everything back, even a broken mod. Nothing is landed or fired while it's on
            Check("turned off, all three are back on, and every patch is in its original order", () => more.FirstOrDefault(d => !PatchesOn(d))?.Name ?? PatchOrder.Difference());
            Settings.Enabled.Value = true;
            Check("turned on again, only one is on, and it isn't ConfigurableWipe", () => AnyPatchOn(more.First(d => d.Name == CW)) ? "ConfigurableWipe is on" : Deciders.On(When.EveryoneDied).Count == 1 ? null : string.Join(", ", Deciders.On(When.EveryoneDied).Select(d => d.Name)));
            Check("nothing failed to switch", () => Deciders.Failed.Any() ? string.Join(", ", Deciders.Failed) : null);
        }
    }
}
