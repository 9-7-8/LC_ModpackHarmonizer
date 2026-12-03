using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace ModpackHarmonizer.Firing
{
    /// <summary>Code that lets mods work together when one would break the other. It only changes how they fit together: what's
    /// kept or lost always comes from those mods or the normal game. Each one is only for versions whose code we've read, is
    /// only used while both mods' patches are on, and is undone when it isn't needed.</summary>
    internal static class Connections
    {
        /// <summary>One mod's transpiler has to run before another's, because the other changes code that it looks for.</summary>
        class RunFirst
        {
            public string Owner, Version, Before, BeforeVersion;
            public MethodBase Method;
        }

        const string ScrapInsurance = "com.github.WhiteSpike.ScrapInsurance";

        /// <summary>Scrap Insurance adds its check straight after allPlayersDead. Both of these look for the game's own code there,
        /// so if Scrap Insurance goes first, they don't find it and do nothing. If it goes last, it still finds allPlayersDead.
        /// Found in game tests on 2026-11-30: both mods failed with Scrap Insurance, and worked without it, using the same build.</summary>
        static readonly RunFirst[] All =
        {
            new RunFirst { Owner = "LCNoPropsLost", Version = "1.0.0", Before = ScrapInsurance, BeforeVersion = "1.0.2", Method = Deciders.EndOfRound },
            new RunFirst { Owner = "butterystancakes.lethalcompany.safesoloscrap", Version = "2.1.1", Before = ScrapInsurance, BeforeVersion = "1.0.2", Method = Deciders.EndOfRound },
        };

        /// <summary>A mod that can lose gear after a team wipe.</summary>
        class LosesGear { public string Mod, Version; }

        const string Washing = "Snowlance.LethalWashing", WashingVersion = "1.4.1", GearPatch = Plugin.Guid + ".gear";

        /// <summary>LethalWashing stops anything worth nothing from being removed, and that includes gear. So if one of these
        /// mods decides, its choice about gear does nothing. With this, LethalWashing only protects scrap then.
        /// Found in a game test on 2026-11-30: Save Our Loot removed 10 shovels, and they were all still there.</summary>
        static readonly LosesGear[] Gear =
        {
            new LosesGear { Mod = "SaveOurLoot", Version = "1.5.4" },
        };

        static readonly MethodBase Despawn = AccessTools.Method(typeof(NetworkObject), nameof(NetworkObject.Despawn), new[] { typeof(bool) });
        static bool gearFailed;

        /// <summary>Whether something in the roster can work here. If another mod would break it, we have to know how to fix it.</summary>
        internal static bool Works(RosterEntry entry)
        {
            if (entry.Fix == null) return true;
            if (entry.Fix.With == null) // it always needs our fix
                return Settings.Enabled.Value && !placeFailed && OtherMods.Installed(entry.Mod)?.Metadata.Version.ToString() == entry.Fix.Version;
            var other = OtherMods.Installed(entry.Fix.With);
            if (other == null) return true;
            return Settings.Enabled.Value && other.Metadata.Version.ToString() == entry.Fix.Other
                && OtherMods.Installed(entry.Mod)?.Metadata.Version.ToString() == entry.Fix.Version && !(gearFailed && Gear.Any(g => g.Mod == entry.Mod));
        }

        // ---------------- PersistentPurchasesRewritten: where furniture goes ----------------

        const string Rebuyer = "PersistentPurchasesRewritten", RebuyerVersion = "1.0.0", PlacePatch = Plugin.Guid + ".place";

        static bool placeFailed;

        static Decider RebuyerMod => Deciders.All.First(d => d.Owner == Rebuyer);

        /// <summary>Its own patch that saves what the crew owns, just before they're fired.</summary>
        static MethodInfo SavesOwned => Deciders.PatchesOn(Deciders.FiredSequence).Where(p => p.patch.owner == Rebuyer).Select(p => p.patch.PatchMethod).FirstOrDefault();

        static bool PlaceIsOn(MethodInfo method) => Harmony.GetPatchInfo(method)?.Postfixes.Any(p => p.owner == PlacePatch) == true;

        /// <summary>The game uses (0, 0, 0) for furniture that has never been moved, and ignores it. PersistentPurchasesRewritten
        /// puts the furniture there, which is outside the ship. So for that furniture, this skips putting it back, and it
        /// stays where the game puts it. Found in game tests on 2026-11-30.</summary>
        static void ApplyPlace(bool on)
        {
            var method = SavesOwned;
            if (method == null || placeFailed) return;
            bool needed = on && Deciders.Supported(RebuyerMod);
            string version = Deciders.PluginOf(RebuyerMod)?.Metadata.Version.ToString();
            if (needed && version != RebuyerVersion)
            {
                Support.Warn($"{RebuyerMod.Name} {version} isn't supported, so it might put furniture outside the ship. We only know how to fix {RebuyerVersion}.");
                needed = false;
            }
            if (needed == PlaceIsOn(method)) return;
            var harmony = new Harmony(PlacePatch);
            try
            {
                if (needed) harmony.Patch(method, postfix: new HarmonyMethod(typeof(Connections), nameof(KeepUnmoved)));
                else harmony.Unpatch(method, AccessTools.Method(typeof(Connections), nameof(KeepUnmoved)));
                Plugin.Log.LogInfo($"{RebuyerMod.Name}: {(needed ? "furniture that hasn't been moved stays where the game puts it" : "it decides where all its furniture goes again")}");
            }
            catch (Exception e)
            {
                placeFailed = true;
                Plugin.Log.LogError($"Couldn't change where {RebuyerMod.Name} puts furniture: {e}");
                Support.Warn($"Couldn't change where {RebuyerMod.Name} puts furniture, so some might end up outside the ship. Restart the game, and check the log.");
            }
        }

        /// <summary>After it has saved what the crew owns. It only puts furniture back if its copy says IsPlaceable, and doesn't use
        /// that for anything else. These are copies, so the game's own list isn't changed.</summary>
        static void KeepUnmoved() => Safety.Try("keeping furniture in place", () =>
        {
            var saved = SavesOwned?.DeclaringType.Assembly.GetType("PersistentPurchasesRewritten.SavedUnlockables", true)
                .GetProperty("unlockablesStore").GetValue(null) as Dictionary<int, UnlockableItem>;
            if (saved == null) return; // only the host saves them
            foreach (var item in saved.Values.Where(i => i.unlockableType == 1 && i.placedPosition == Vector3.zero)) item.IsPlaceable = false;
        });

        // ---------------- LethalWashing: gear ----------------

        static MethodInfo WashingCheck => Deciders.PatchesOn(Despawn).Where(p => p.kind == Deciders.Kind.Prefix && p.patch.owner == Washing)
            .Select(p => p.patch.PatchMethod).FirstOrDefault(m => m.ReturnType == typeof(bool));

        /// <summary>Whether LethalWashing only protects scrap now.</summary>
        internal static bool GearIsOn => WashingCheck is MethodInfo check && Harmony.GetPatchInfo(check)?.Postfixes.Any(p => p.owner == GearPatch) == true;

        static void ApplyGear(bool on)
        {
            var check = WashingCheck;
            if (check == null || gearFailed) return;
            var deciding = Deciders.On(When.EveryoneDied);
            var gear = deciding.Count != 1 || !Deciders.Supported(deciding[0]) ? null : Gear.FirstOrDefault(g => g.Mod == deciding[0].Mod);
            bool needed = on && gear != null;
            if (needed)
            {
                string mod = Deciders.PluginOf(deciding[0])?.Metadata.Version.ToString(), washing = OtherMods.Installed("LethalWashing")?.Metadata.Version.ToString();
                if (mod != gear.Version || washing != WashingVersion)
                {
                    Support.Warn($"{deciding[0].Name} {mod} with LethalWashing {washing} isn't supported, so gear might not be lost. We only know how to connect {gear.Version} and {WashingVersion}.");
                    needed = false;
                }
            }
            if (needed == GearIsOn) return;
            var harmony = new Harmony(GearPatch);
            try
            {
                if (needed) harmony.Patch(check, postfix: new HarmonyMethod(typeof(Connections), nameof(ProtectOnlyScrap)));
                else harmony.Unpatch(check, AccessTools.Method(typeof(Connections), nameof(ProtectOnlyScrap)));
                Plugin.Log.LogInfo(needed ? $"{deciding[0].Name} can lose gear, so LethalWashing only protects scrap now" : "LethalWashing protects everything worth nothing again");
            }
            catch (Exception e)
            {
                gearFailed = true;
                Plugin.Log.LogError($"Couldn't change what LethalWashing protects: {e}");
                Support.Warn("Couldn't change what LethalWashing protects, so your choice about gear might not work. Restart the game, and check the log.");
            }
        }

        /// <summary>After LethalWashing's check for one item: false means it's about to stop the item from being removed.</summary>
        static void ProtectOnlyScrap(NetworkObject __0, ref bool __result)
        {
            if (__result) return;
            try
            {
                if (StartOfRound.Instance.allPlayersDead && __0.TryGetComponent(out GrabbableObject item) && !item.itemProperties.isScrap) __result = true;
            }
            catch (Exception e) { Safety.Failed("LethalWashing's check", e); } // its own answer is kept
        }

        static List<Patch> TranspilersOf(string owner, MethodBase method) =>
            Deciders.PatchesOn(method).Where(p => p.kind == Deciders.Kind.Transpiler && p.patch.owner == owner).Select(p => p.patch).ToList();

        static string VersionOf(Patch patch) => OtherMods.PluginOf(patch)?.Metadata.Version.ToString();

        /// <summary>False if another installed mod breaks this one, and we don't know how to connect these versions.</summary>
        internal static bool CanWork(Decider d) => All.Where(link => link.Owner == d.Owner && TranspilersOf(link.Before, link.Method).Count > 0)
            .All(link => Deciders.PluginOf(d)?.Metadata.Version.ToString() == link.Version && TranspilersOf(link.Before, link.Method).All(p => VersionOf(p) == link.BeforeVersion));

        /// <summary>Whether every connection this mod needs is being used now.</summary>
        internal static bool Working(Decider d) => All.Where(link => link.Owner == d.Owner && TranspilersOf(link.Before, link.Method).Count > 0)
            .All(link => RunsFirst(link.Owner, link.Before));

        /// <summary>Uses each connection that's needed, and undoes the others. It's fine to call this more than once. Call it
        /// after patches have been switched, because a patch that's put back doesn't keep its connection.</summary>
        internal static void Apply(bool on)
        {
            foreach (var link in All)
            {
                var decider = Deciders.All.First(d => d.Owner == link.Owner);
                var others = TranspilersOf(link.Before, link.Method);
                foreach (var patch in TranspilersOf(link.Owner, link.Method))
                {
                    bool needed = on && others.Count > 0 && Deciders.Supported(decider);
                    if (needed && !CanWork(decider))
                    {
                        Support.Warn($"{decider.Name} {VersionOf(patch)} with Scrap Insurance {VersionOf(others[0])} isn't supported, so {decider.Name} might not work. We only know how to connect {link.Version} and {link.BeforeVersion}.");
                        needed = false;
                    }
                    Move(decider, link, patch, needed);
                }
            }
            ApplyGear(on);
            ApplyPlace(on);
        }

        static void Move(Decider decider, RunFirst link, Patch patch, bool first)
        {
            string kind = Deciders.Kind.Transpiler.ToString();
            var wanted = PatchOrder.PutBack(link.Method, kind, patch, first ? link.Before : null);
            if (new HashSet<string>(patch.before).SetEquals(wanted.before) && new HashSet<string>(patch.after).SetEquals(wanted.after)) return;
            var harmony = new Harmony(link.Owner);
            try
            {
                harmony.Unpatch(link.Method, patch.PatchMethod);
                harmony.Patch(link.Method, null, null, wanted, null, null);
                Plugin.Log.LogInfo($"{decider.Name}: its transpiler on {link.Method.Name} {(first ? "now runs before" : "is back in its usual place with")} {link.Before}'s");
            }
            catch (Exception e)
            {
                Deciders.Fail(decider, link.Method, first ? "connect" : "move back", Deciders.Kind.Transpiler, e);
            }
        }

        /// <summary>True if this mod's transpilers run before the other mod's, in the order Harmony really uses.</summary>
        internal static bool RunsFirst(string owner, string before)
        {
            var info = Harmony.GetPatchInfo(Deciders.EndOfRound);
            var all = info.Transpilers.ToArray();
            var order = PatchProcessor.GetSortedPatchMethods(Deciders.EndOfRound, all).Select(m => all.First(p => p.PatchMethod == m).owner).ToList();
            return order.Contains(owner) && order.Contains(before) && order.LastIndexOf(owner) < order.IndexOf(before);
        }
    }
}
