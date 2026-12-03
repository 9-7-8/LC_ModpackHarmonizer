using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ModpackHarmonizer.Firing
{
    // Part of the game test (Debug builds only). The host's settings, as a guest uses them.
    internal static partial class SelfTest
    {
        // ---------------- the host's settings, as a guest uses them ----------------

        const string Places = "Ship|SaveShipFurniturePlaces", Suits = "Mechanics|SavePlayerSuits", Moon = "3. General Tweaks|Starting Moon";

        static string Now(string mod, string at) => OtherMods.Setting(mod, at)?.Entry.GetSerializedValue();

        static string OnDisk(string mod, string at) => File.ReadAllText(OtherMods.Setting(mod, at).Entry.ConfigFile.ConfigFilePath);

        static Sent Send(string mod, string at, string value, string version = null) =>
            new Sent { Mod = mod, At = at, Value = value, Version = version ?? OtherMods.Installed(mod).Metadata.Version.ToString() };

        static IEnumerator GuestRun()
        {
            Settings.Enabled.ConfigFile.SaveOnConfigSet = false;
            string saved = Path.Combine(BackupsFolder, "host-values.json");
            var sent = GuestSettings.ToSend();
            foreach (var s in sent) Note($"sent to guests: {s.Mod} {s.Version}, {s.At} = {s.Value}");
            Check("it sends the three settings that need it, and no others", () => string.Join(", ", sent.Select(s => s.At).OrderBy(a => a)) == string.Join(", ", new[] { Places, Suits, Moon }.OrderBy(a => a)) ? null : string.Join(", ", sent.Select(s => s.At)));
            string places = Now("GeneralImprovements", Places), suits = Now("GeneralImprovements", Suits), moon = Now("ScienceBird", Moon), crd = Now("CompanyRnD", "Getting fired|KeepScrap");
            Check("the settings start at their defaults", () => places == "StartingFurniture" && suits == "true" && moon == "Experimentation" && crd == "true" ? null : $"{places}, {suits}, {moon}, {crd}");
            Check("ScienceBird Tweaks finished loading", () => OtherMods.InUse(OtherMods.Setting("ScienceBird", Moon)) ? null : "its starting moon patch isn't on");
            string gi = OnDisk("GeneralImprovements", Places), sb = OnDisk("ScienceBird", Moon);
            int cupboard = Find("Cupboard"), assurance = Array.FindIndex(Ship.levels, l => l.PlanetName.Contains("Assurance"));
            Check("find the cupboard and Assurance", () => cupboard >= 0 && assurance >= 0 && Ship.defaultPlanet != assurance ? null : $"{cupboard}, {assurance}, {Ship.defaultPlanet}");
            if (failed > 0) yield break;

            // what a guest has to turn down
            foreach (var (what, bad, why) in new[]
            {
                ("another version of the mod", Send("GeneralImprovements", Places, "None", "0.0.1"), new int?(GuestSettings.WrongVersion)),
                ("a value it can't be", Send("GeneralImprovements", Places, "Nonsense"), GuestSettings.WrongSetting),
                ("no value", new Sent { Mod = "GeneralImprovements", At = Places, Version = OtherMods.Installed("GeneralImprovements").Metadata.Version.ToString() }, GuestSettings.WrongSetting),
                ("a setting that isn't on the list", Send("CompanyRnD", "Getting fired|KeepScrap", "false"), null),
                ("a setting that isn't a real one", Send("GeneralImprovements", "no section", "false"), null),
            })
                Check($"a guest turns down {what}, and nothing changes", () =>
                {
                    var refused = GuestSettings.UseAll(new List<Sent> { bad });
                    string got = string.Join(", ", refused.Select(r => r.Why)), want = why == null ? "" : why.ToString();
                    return got != want ? $"refused for {got}, not {want}" : Now("GeneralImprovements", Places) != places || Now("CompanyRnD", "Getting fired|KeepScrap") != crd ? "something changed"
                        : GuestSettings.Count > 0 || File.Exists(saved) ? "it saved something" : null;
                });

            // what a guest uses
            Check("a guest uses the host's values", () =>
            {
                var refused = GuestSettings.UseAll(new List<Sent> { Send("GeneralImprovements", Places, "None"), Send("GeneralImprovements", Suits, "false"), Send("ScienceBird", Moon, "Assurance") });
                return refused.Count > 0 ? "refused: " + string.Join(", ", refused.Select(r => $"{r.At} {r.Why}"))
                    : Now("GeneralImprovements", Places) == "None" && Now("GeneralImprovements", Suits) == "false" && Now("ScienceBird", Moon) == "Assurance" ? null : "they didn't all change";
            });
            Check("the host's values aren't in the guest's config files", () => OnDisk("GeneralImprovements", Places) == gi && OnDisk("ScienceBird", Moon) == sb ? null : "a file changed");
            Check("the guest's own values are saved first", () => GuestSettings.Count == 3 && File.Exists(saved) && new[] { places, moon }.All(File.ReadAllText(saved).Contains) ? null : $"{GuestSettings.Count}, {File.Exists(saved)}");
            Check("the starting moon changes in this lobby", () => Ship.defaultPlanet == assurance ? null : $"it's {Ship.levels[Ship.defaultPlanet].PlanetName}");

            yield return NormalGame(When.Fired);
            yield return MoveAndGetFired("with the host's values", cupboard, false, assurance);

            Check("leaving puts everything back", () =>
            {
                GuestSettings.PutAllBack();
                return Now("GeneralImprovements", Places) == places && Now("GeneralImprovements", Suits) == suits && Now("ScienceBird", Moon) == moon ? null : "it didn't";
            });
            Check("the config files still haven't changed, and nothing is left in our file", () => OnDisk("GeneralImprovements", Places) != gi || OnDisk("ScienceBird", Moon) != sb ? "a file changed"
                : GuestSettings.Count > 0 || File.Exists(saved) ? "something is left" : null);
            Check("the starting moon is the game's own again", () => Ship.defaultPlanet == OtherMods.GamesPlanet && Ship.defaultPlanet != assurance ? null : $"it's {Ship.levels[Ship.defaultPlanet].PlanetName}");
            yield return MoveAndGetFired("with the guest's own values", cupboard, true, OtherMods.GamesPlanet);

            // something else saves the config file, and then the game crashes
            Check("after a crash, even if the host's value was saved, the guest's own value comes back", () =>
            {
                GuestSettings.UseAll(new List<Sent> { Send("GeneralImprovements", Places, "None") });
                OtherMods.Setting("GeneralImprovements", Places).Entry.ConfigFile.Save();
                if (!OnDisk("GeneralImprovements", Places).Contains("SaveShipFurniturePlaces = None")) return "the host's value wasn't saved, so this doesn't test anything";
                GuestSettings.ForgetLikeACrash();
                GuestSettings.PutAllBack();
                return Now("GeneralImprovements", Places) != places ? "it's " + Now("GeneralImprovements", Places)
                    : !OnDisk("GeneralImprovements", Places).Contains("SaveShipFurniturePlaces = " + places) ? "the file still has the host's value" : File.Exists(saved) ? "something is left" : null;
            });
            Check("if the host changes it twice, the guest's first value still comes back", () =>
            {
                GuestSettings.UseAll(new List<Sent> { Send("GeneralImprovements", Places, "None") });
                GuestSettings.UseAll(new List<Sent> { Send("GeneralImprovements", Places, "All") });
                if (Now("GeneralImprovements", Places) != "All") return "it didn't use the second one";
                GuestSettings.UseAll(new List<Sent>()); // the host turned this off
                return Now("GeneralImprovements", Places) == places && GuestSettings.Count == 0 ? null : "it's " + Now("GeneralImprovements", Places);
            });
            Check("a change the player makes themselves is kept", () =>
            {
                var entry = OtherMods.Setting("GeneralImprovements", Places).Entry;
                GuestSettings.UseAll(new List<Sent> { Send("GeneralImprovements", Places, "None") });
                entry.SetSerializedValue("All");
                GuestSettings.PutAllBack();
                string now = entry.GetSerializedValue();
                entry.SetSerializedValue(places);
                return now == "All" && GuestSettings.Count == 0 && !File.Exists(saved) ? null : $"it's {now}, with {GuestSettings.Count} left";
            });

            // the host changes it outside our menu
            Check("on the host, a change made outside our menu works straight away, and can be changed back", () =>
            {
                var entry = OtherMods.Setting("ScienceBird", Moon).Entry;
                entry.SetSerializedValue("Assurance");
                int now = Ship.defaultPlanet;
                string willSend = GuestSettings.ToSend().First(s => s.At == Moon).Value;
                entry.SetSerializedValue(moon);
                return now != assurance ? $"it's {Ship.levels[now].PlanetName}" : willSend != "Assurance" ? "guests would get " + willSend
                    : Ship.defaultPlanet == OtherMods.GamesPlanet ? null : $"it's still {Ship.levels[Ship.defaultPlanet].PlanetName}";
            });
            Check("no warnings", () => Support.Warnings.Any() ? string.Join("; ", Support.Warnings) : null);
        }

        /// <summary>Moves the cupboard, which comes with the ship, then gets fired. GeneralImprovements decides whether it stays there.</summary>
        static IEnumerator MoveAndGetFired(string what, int cupboard, bool stays, int moon)
        {
            var start = Spot(cupboard);
            var placed = Object.FindObjectsOfType<PlaceableShipObject>().First(p => p.unlockableID == cupboard);
            var to = start + Vector3.ClampMagnitude(Vector3.ProjectOnPlane(Ship.shipInnerRoomBounds.bounds.center - start, Vector3.up), 1.5f);
            ShipBuildModeManager.Instance.PlaceShipObject(to, placed.mainMesh.transform.eulerAngles, placed, false);
            yield return new WaitForSecondsRealtime(1f);
            var moved = Spot(cupboard);
            Check($"{what}: the cupboard has been moved", () => Vector3.Distance(start, moved) > 0.5f ? null : $"from {start} to {moved}");
            yield return GetFired(what);
            var now = Spot(cupboard);
            Note($"{what}: the cupboard was at {start}, was moved to {moved}, and is now at {now}. The ship is at {Ship.currentLevel.PlanetName}");
            Check($"{what}: the cupboard {(stays ? "is still where it was moved to" : "is back where it started")}", () => Vector3.Distance(now, stays ? moved : start) < 0.5f ? null : $"it's at {now}");
            Check($"{what}: the ship is at {Ship.levels[moon].PlanetName}", () => Ship.currentLevelID == moon ? null : Ship.currentLevel.PlanetName);
        }

        /// <summary>Checks Harmony's own list of patches, not just our record of them.</summary>
        static string OnlyThisIsOn(Decider chosen)
        {
            if (chosen == null) return "no mod is in charge";
            if (Deciders.InCharge(chosen.When) != chosen) return $"{Deciders.InCharge(chosen.When)?.Name} is in charge";
            if (!PatchesOn(chosen)) return $"some of {chosen.Name}'s patches are off";
            var others = Deciders.For(chosen.When).Where(d => d != chosen && AnyPatchOn(d)).Select(d => d.Name).ToList();
            return others.Count == 0 ? null : "also on: " + string.Join(", ", others);
        }

        static void PutInCharge(Decider d)
        {
            Settings.Enabled.ConfigFile.SaveOnConfigSet = false; // who's in charge isn't kept for the next run
            Settings.InCharge(d.When).Value = d.Owner;
            Check($"{d.Name}: it's the only one on", () => OnlyThisIsOn(d));
        }

        static void SetOther(string guid, string key, string value) => Check($"change {key} to {value} in this lobby", () =>
        {
            var found = OtherMods.Find().FirstOrDefault(f => f.Mod.Metadata.GUID == guid && f.Entry.Definition.Key == key);
            if (found == null) return "it wasn't found";
            string before = found.Entry.GetSerializedValue(), id = "setting|" + found.Id,
                answer = Ask(id, value, Line(id)?.Picks.FirstOrDefault(p => p.Id == value)?.Changes), now = found.Entry.GetSerializedValue();
            if (now != value) return $"it's {now}. The answer was: {answer}";
            return before == value || OtherMods.Originals().ContainsKey(found.Id) ? null : "it wasn't backed up";
        });
    }
}
