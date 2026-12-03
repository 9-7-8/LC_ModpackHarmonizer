using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ModpackHarmonizer.Firing
{
    // Part of the game test (Debug builds only). Alone, control, and each installed mod in charge of team deaths and being fired.
    internal static partial class SelfTest
    {
        // ---------------- the tests ----------------

        /// <summary>It has to do nothing by itself.</summary>
        static IEnumerator AloneRun()
        {
            Check("alone: no mods that can be in charge, and nothing switched off", () =>
                Deciders.All.Any(Deciders.Installed) ? "found " + Deciders.All.First(Deciders.Installed).Name : Deciders.SwitchedOff.Any() ? "patches are off" : null);
            Check("alone: none of our patches are on the methods that decide what's lost", () =>
            {
                var ours = new[] { Deciders.EndOfRound, Deciders.Furniture, Deciders.ResetShip, Deciders.FiredSequence, Deciders.SavedValues, Deciders.Unlockables, Deciders.DeleteKey }
                    .Where(m => Deciders.PatchesOn(m).Any(p => p.patch.owner.StartsWith(Plugin.Guid))).Select(m => m.Name).ToList();
                return ours.Count == 0 ? null : string.Join(", ", ours);
            });
            Check("alone: no warnings, nothing in the menu, and no backup folder", () => Support.Warnings.Any() ? string.Join("; ", Support.Warnings)
                : Options.ForMenu().Count > 0 ? string.Join("; ", Options.ForMenu().Select(o => o.Section + ": " + o.Label)) : Directory.Exists(BackupsFolder) ? "there's a backup folder" : null);
            yield return Stock(5);
            yield return EveryoneDies("alone, everyone dies");
            Check("alone: a team death loses all the scrap and keeps the gear, as in the normal game", () => Counts() == "0 scrap, 10 gear" ? null : Counts());
            int tv = Find("Television"), suit = Find("Hazard suit");
            Check("find the television and the hazard suit", () => tv >= 0 && suit >= 0 ? null : $"{tv}, {suit}");
            if (tv < 0 || suit < 0) yield break;
            yield return Buy(tv);
            yield return Buy(suit);
            yield return Stock();
            yield return GetFired("alone, fired");
            Check("alone: being fired loses everything, as in the normal game", () => Counts() == "0 scrap, 0 gear" && Copies(tv) == 0 && Copies(suit) == 0 ? null
                : $"{Counts()}, {Copies(tv)} televisions, {Copies(suit)} hazard suits");
        }

        static IEnumerator ControlRun()
        {
            foreach (var d in Deciders.All.Where(Deciders.Installed)) Note($"installed: {d.Name} ({d.When}), all its patches are there: {PatchesOn(d)}");
            yield return Stock(5);
            yield return EveryoneDies("control, everyone dies");
            int tv = Find("Television"), suit = Find("Hazard suit");
            if (tv >= 0) yield return Buy(tv);
            if (suit >= 0) yield return Buy(suit);
            yield return Stock();
            yield return GetFired("control, fired");
            if (tv >= 0 && suit >= 0) Note($"control, fired: {Copies(tv)} televisions and {Copies(suit)} hazard suits left");
            Note("the normal game leaves 0 scrap and 10 gear after a team death, and nothing after being fired. Anything else is another mod's doing");
        }

        static IEnumerator EachInCharge()
        {
            foreach (var d in Deciders.All) Note($"{d.When}: {d.Name}: {(Deciders.Supported(d) ? "can be in charge" : Deciders.Installed(d) ? "installed, but can't be in charge" : "not installed")}");
            foreach (string w in Support.Warnings) Note("warning: " + w);
            Check("nothing failed to switch at the start", () => Deciders.Failed.Any() ? string.Join(", ", Deciders.Failed) : null);
            foreach (When when in Enum.GetValues(typeof(When)))
                Check($"{when}: before anyone picks, the first mod on the list is in charge", () =>
                {
                    var mods = Deciders.For(when);
                    return mods.Count < 2 ? $"only {mods.Count} can be in charge, so this doesn't test anything" : OnlyThisIsOn(mods[0]);
                });
            Check("there's no backup folder, because no settings have changed", () => Directory.Exists(BackupsFolder) ? "there is one" : null);
            foreach (var f in OtherMods.Find()) Note($"found: {f.Mod.Metadata.Name}: {f.Entry.Definition.Key} = {f.Entry.GetSerializedValue()}");

            var died = Deciders.For(When.EveryoneDied).ToList();
            if (Transpilers)
            {
                bool insurance = BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("com.github.WhiteSpike.ScrapInsurance");
                Check(Connect ? "Scrap Insurance is installed" : "Scrap Insurance isn't installed", () => insurance == Connect ? null : "that's wrong, so this doesn't test anything");
                died = died.Where(d => d.Owner == "LCNoPropsLost" || d.Owner == "butterystancakes.lethalcompany.safesoloscrap").ToList();
                Check("both mods are here to test", () => died.Count == 2 ? null : string.Join(", ", died.Select(d => d.Name)));
            }
            foreach (var d in died)
            {
                PutInCharge(d);
                if (d.Owner == "LethalCompany.MrHydralisk.SaveOurLoot")
                {
                    // also shows that a setting changed in the lobby is used straight away. Its rolls can't change these results
                    foreach (string each in new[] { "0", "1" })
                    {
                        SetOther("MrHydralisk.SaveOurLoot", "SaveAllChance", "0");
                        SetOther("MrHydralisk.SaveOurLoot", "SaveEachChance", each);
                        yield return Stock(5);
                        yield return EveryoneDies($"{d.Name}, SaveEachChance {each}");
                        Check($"{d.Name} in charge, with SaveEachChance changed to {each} in this lobby", () => Counts() == (each == "0" ? "0 scrap, 10 gear" : "10 scrap, 10 gear") ? null : Counts());
                    }
                    continue;
                }
                if (Connect)
                {
                    Check($"{d.Name}: its transpiler runs before Scrap Insurance's", () => Connections.RunsFirst(d.Owner, InsuranceId) ? null : "it doesn't");
                    Check($"{d.Name}: insurance isn't on", () => Insured() ? "it is" : null);
                }
                yield return Stock(5);
                yield return EveryoneDies(d.Name);
                Check($"{d.Name} in charge: its own rule decided what was left", () =>
                {
                    int scrap = Aboard(ScrapName).Count, gear = Aboard(GearName).Count;
                    switch (d.Owner)
                    {
                        case "ascendtv.lethal.ScrapLossBalancer": // 12.5% of 100 by default, taking whole items worth 10
                            return (scrap == 8 || scrap == 9) && gear == 10 ? null : Counts();
                        case "butterystancakes.lethalcompany.safesoloscrap": // keeps only the old scrap
                            return scrap == 5 && Aboard(ScrapName).All(g => g.scrapPersistedThroughRounds) && gear == 10 ? null : Counts();
                        case "PreventLoosingScrap": // loses it all by default
                        case "mom.llama.enhancer":
                            return scrap == 0 && gear == 10 ? null : Counts();
                        default:
                            return scrap == 10 && gear == 10 ? null : Counts();
                    }
                });
                Check($"{d.Name}: it was still the only one on afterwards", () => OnlyThisIsOn(d));
                if (!Connect) continue;
                // Safe Solo Scrap would only save 5, so all 10 can only be saved by the insurance
                yield return Stock(5);
                Check($"{d.Name}: insurance turns on, as if it had been bought", () => { Insurance("TurnOnScrapInsurance"); return Insured() ? null : "it didn't"; });
                yield return EveryoneDies(d.Name + ", insured");
                Check($"{d.Name} in charge, insured: all the scrap is saved", () => Counts() == "10 scrap, 10 gear" ? null : Counts());
                Check($"{d.Name}: the insurance was used up", () => Insured() ? "it's still on" : null);
            }

            int tv = Find("Television"), suit = Find("Hazard suit");
            Check("find the television and the hazard suit", () => tv >= 0 && suit >= 0 ? null : $"{tv}, {suit}");
            if (tv < 0 || suit < 0) yield break;
            foreach (var d in Transpilers ? new List<Decider>() : Deciders.For(When.Fired).ToList())
            {
                PutInCharge(d);
                yield return Buy(tv);
                yield return Buy(suit);
                yield return Stock();
                yield return GetFired(d.Name);
                yield return new WaitForSecondsRealtime(6f); // these can buy things back a few seconds later
                Note($"{d.Name}: {Copies(tv)} televisions, {Copies(suit)} hazard suits");
                Check($"{d.Name} in charge: its own rule decided what was left, with nothing doubled", () =>
                {
                    // PixL's skips the part that removes items too. KeepUnlocks only keeps suits by default
                    string items = d.Owner == "PixL.KeepFurniture" ? "10 scrap, 10 gear" : "0 scrap, 0 gear";
                    int tvs = d.Owner == "butterystancakes.lethalcompany.keepunlocks" ? 0 : 1;
                    return Counts() == items && Copies(tv) == tvs && Copies(suit) == 1 ? null
                        : $"{Counts()}, {Copies(tv)} televisions, {Copies(suit)} hazard suits; expected {items}, {tvs}, 1";
                });
                Check($"{d.Name}: it was still the only one on afterwards", () => OnlyThisIsOn(d));
            }

            // turned off and on again, in the same lobby
            Settings.Enabled.ConfigFile.SaveOnConfigSet = false; // only for this run
            Settings.Enabled.Value = false;
            Check("turning it off puts every patch back", () => Deciders.SwitchedOff.Any() ? "some are still off"
                : Deciders.All.Where(Deciders.Supported).FirstOrDefault(d => !PatchesOn(d))?.Name);
            Check("and they're all in their original order", PatchOrder.Difference);
            if (Connect) Check("turning it off undoes both connections", () => new[] { "LCNoPropsLost", "butterystancakes.lethalcompany.safesoloscrap" }
                .FirstOrDefault(o => Connections.RunsFirst(o, InsuranceId)));
            Settings.Enabled.Value = true;
            foreach (When when in Enum.GetValues(typeof(When)))
                Check($"{when}: turning it on again leaves only the mod in charge on", () => OnlyThisIsOn(Deciders.InCharge(when)));
            Check("nothing failed to switch during the test", () => Deciders.Failed.Any() ? string.Join(", ", Deciders.Failed) : null);
        }
    }
}
