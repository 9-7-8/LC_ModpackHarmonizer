using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;
using HarmonyLib;

namespace ModpackHarmonizer.Firing
{
    /// <summary>A mod that can be in charge of one event.</summary>
    internal class Decider
    {
        /// <summary>The name it gives Harmony. This often isn't its plugin ID.</summary>
        public string Owner, Name;
        /// <summary>Its name in the roster, which says what it does.</summary>
        public string Mod;
        public When When;
        /// <summary>The methods whose patches decide what's lost. It must patch all of them, or it's a version we don't know.</summary>
        public MethodBase[] Methods;
    }

    /// <summary>Uses one mod to decide each event, and switches off the other mods' patches for it. They can be put back without
    /// a restart. The terminal picks by what happens, and the planner works out which mod that needs. Until someone picks,
    /// nothing changes for an event unless at least two supported mods can decide it. The mods for team deaths and for being
    /// fired patch different methods, so each event can use its own mod.</summary>
    internal static class Deciders
    {
        internal static readonly MethodBase
            EndOfRound = AccessTools.Method(typeof(RoundManager), "DespawnPropsAtEndOfRound"),
            Furniture = AccessTools.Method(typeof(StartOfRound), "ResetShipFurniture"),
            ResetShip = AccessTools.Method(typeof(StartOfRound), "ResetShip"),
            FiredSequence = AccessTools.Method(typeof(StartOfRound), "playersFiredGameOver"),
            SavedValues = AccessTools.Method(typeof(GameNetworkManager), "ResetSavedGameValues"),
            Unlockables = AccessTools.Method(typeof(GameNetworkManager), "ResetUnlockablesListValues"),
            DeleteKey = AccessTools.Method(typeof(ES3), "DeleteKey", new[] { typeof(string), typeof(string) });

        static Decider Died(string owner, string mod, string name) => new Decider { Owner = owner, Mod = mod, Name = name, When = When.EveryoneDied, Methods = new[] { EndOfRound } };
        static Decider Fired(string owner, string mod, string name, params MethodBase[] methods) => new Decider { Owner = owner, Mod = mod, Name = name, When = When.Fired, Methods = methods };

        /// <summary>For each event, the mods meant to keep the most are first, going by their default settings. Before adding one
        /// here, read its patches and add it to the roster. Before marking one of its choices as tested, test it in the game.
        /// Left out: SaveShipItemsOnDeath (it might write to the wrong place in the game's memory), PersistentPurchases (it breaks
        /// ResetSavedGameValues at startup), Bob123's mods (they call a game method that's gone), and LethalUtilities
        /// (if it's set to lose nothing, it tells the game that nobody died and never changes that back).</summary>
        internal static readonly Decider[] All =
        {
            Died("com.github.raspberryprogramming.NoDeathDespawn", "NoDeathDespawn", "NoDeathDespawn"),
            Died("KeepScrap", "KeepScrap", "KeepScrap (Dammsugare)"),
            Died("LCNoPropsLost", "LCNoPropsLost", "LCNoPropsLost"),
            Died("Jacobmpp.DontLoseAllScrap", "DontLoseAllScrap", "DontLoseAllScrap"),
            Died("Exund.ConfigurableWipe", "ConfigurableWipe", "ConfigurableWipe"), // its keep chances are 100% by default
            Died("ascendtv.lethal.ScrapLossBalancer", "ScrapLossBalancer", "ScrapLossBalancer"),
            Died("LethalCompany.MrHydralisk.SaveOurLoot", "SaveOurLoot", "Save Our Loot"),
            Died("butterystancakes.lethalcompany.safesoloscrap", "SafeSoloScrap", "Safe Solo Scrap"),
            Died("PreventLoosingScrap", "PreventLoosingScrap", "PreventLoosingScrap"), // these two save no scrap by default
            Died("mom.llama.enhancer", "Enhancer", "Lethal Company Enhancer"),
            Fired("PixL.KeepFurniture", "KeepFurniture", "KeepFurniture (PixL)", Furniture, Unlockables, DeleteKey),
            Fired("PersistentPurchasesRewritten", "PersistentPurchasesRewritten", "PersistentPurchasesRewritten", FiredSequence, ResetShip),
            Fired("butterystancakes.lethalcompany.keepunlocks", "KeepUnlocks", "KeepUnlocks", SavedValues, ResetShip),
        };

        /// <summary>Not a mod: every supported mod is switched off for this event, so the normal game decides.</summary>
        internal static readonly Decider NormalGame = new Decider { Owner = "normal game", Name = "the normal game", Methods = new MethodBase[0] };

        internal enum Kind { Prefix, Postfix, Transpiler, Finalizer }

        class Removed { public MethodBase Method; public Patch Patch; public Kind Kind; }

        static readonly List<Removed> removed = new List<Removed>();
        static readonly HashSet<(string owner, string method)> failed = new HashSet<(string, string)>();

        /// <summary>Patches that couldn't be switched off or put back. Harmony might not list them any more, even if they're
        /// still running, so the mod can't be trusted until the game restarts. PersistentPurchases causes this on ResetSavedGameValues.</summary>
        internal static IEnumerable<(string owner, string method)> Failed => failed;

        /// <summary>For guests: the host's choices. Null if the host doesn't have this mod, so nothing is switched off.</summary>
        internal static Dictionary<When, string> FromHost;

        internal static IEnumerable<(Patch patch, Kind kind)> PatchesOn(MethodBase method)
        {
            var info = method == null ? null : Harmony.GetPatchInfo(method);
            if (info == null) return Enumerable.Empty<(Patch, Kind)>();
            return info.Prefixes.Select(p => (p, Kind.Prefix)).Concat(info.Postfixes.Select(p => (p, Kind.Postfix)))
                .Concat(info.Transpilers.Select(p => (p, Kind.Transpiler))).Concat(info.Finalizers.Select(p => (p, Kind.Finalizer)));
        }

        /// <summary>Every patch we've switched off, so its mod can still be found.</summary>
        internal static IEnumerable<(MethodBase method, Patch patch, Kind kind)> SwitchedOff => removed.Select(r => (r.Method, r.Patch, r.Kind));

        static bool Has(Decider d, MethodBase m) => m != null
            && (PatchesOn(m).Any(p => p.patch.owner == d.Owner) || removed.Any(r => r.Method == m && r.Patch.owner == d.Owner));

        /// <summary>At least one of its patches is there, or we've switched it off.</summary>
        internal static bool Installed(Decider d) => d.Methods.Any(m => Has(d, m));

        /// <summary>A game test (Debug builds only) can also use choices and mods that haven't passed yet. Release builds have no test code.</summary>
#if DEBUG
        internal static bool TestingUntested => SelfTest.Untested;
#else
        internal const bool TestingUntested = false;
#endif

        /// <summary>Only tested choices can be used. A game test can also use ones that haven't passed yet.</summary>
        internal static bool Ready(string status) => status == "tested" || (TestingUntested && (status == "seen" || status == "read"));

        /// <summary>"wipe" or "fired", as the roster says it.</summary>
        internal static string InRoster(When when) => when == When.Fired ? "fired" : "wipe";

        /// <summary>It's installed, it has every patch we expect, none of them have failed to switch, and switching it off has
        /// been tested. Only supported mods are ever switched off.</summary>
        internal static bool Supported(Decider d) => d.Methods.All(m => Has(d, m)) && !failed.Any(f => f.owner == d.Owner) && OtherMods.Roster != null
            && (OtherMods.Roster.Mods[d.Mod].Off == "tested" || TestingUntested);

        /// <summary>What's missing from the game that one of its patches needs, or null. When that patch runs, the game's code stops.</summary>
        internal static string Broken(Decider d) => d.Methods.SelectMany(m => PatchesOn(m)).Select(p => p.patch).Concat(removed.Select(r => r.Patch))
            .Where(p => p.owner == d.Owner).Select(p => Plugin.Health.Missing(p.PatchMethod)).FirstOrDefault(m => m != null);

        static bool HasChoice(Decider d) => OtherMods.Roster.Lines.Any(l => l.IsChoice && l.When == InRoster(d.When) && l.Entries.Any(e => e.Mod == d.Mod && Ready(e.Status)));

        internal static List<Decider> For(When when) => All.Where(d => d.When == when && Supported(d)).ToList();

        /// <summary>The supported mods that can decide this event, because at least one of their choices is ready. A mod that another one
        /// breaks can't, unless we know how to connect them. Neither can one that uses game code that's gone.</summary>
        internal static List<Decider> Leaders(When when) => For(when).Where(d => HasChoice(d) && Connections.CanWork(d) && Broken(d) == null).ToList();

        internal static bool NormalReady(When when) => For(when).Count > 0 && Ready(OtherMods.Roster.NormalGame[InRoster(when)]);

        /// <summary>What should decide this event on this PC, or null if there's nothing supported that can.</summary>
        internal static Decider InCharge(When when)
        {
            string wanted = Settings.InCharge(when).Value;
            if (wanted == NormalGame.Owner && NormalReady(when)) return NormalGame;
            var mods = Leaders(when);
            return mods.FirstOrDefault(d => d.Owner == wanted) ?? mods.FirstOrDefault();
        }

        /// <summary>What this event is being switched to, or null if nothing needs switching.</summary>
        internal static Decider SwitchedTo(When when)
        {
            var chosen = Settings.Enabled.Value ? InCharge(when) : null;
            return chosen == NormalGame || For(when).Count > 1 ? chosen : null;
        }

        /// <summary>Every mod we know that has patches on for this event, even if it isn't supported. This uses Harmony's own list.</summary>
        internal static List<Decider> On(When when) => All.Where(d => d.When == when && d.Methods.Any(m => PatchesOn(m).Any(p => p.patch.owner == d.Owner))).ToList();

        /// <summary>The plugin this mod's patches come from, whether they're on or off.</summary>
        internal static PluginInfo PluginOf(Decider d) => d.Methods.SelectMany(m => PatchesOn(m)).Select(p => p.patch)
            .Concat(removed.Select(r => r.Patch)).Where(p => p.owner == d.Owner).Select(OtherMods.PluginOf).FirstOrDefault(p => p != null);

        internal static bool HasPatchesOff(Decider d) => removed.Any(r => r.Patch.owner == d.Owner);

        /// <summary>Switches patches to match what should decide each event. It's fine to call this more than once.</summary>
        internal static void Apply()
        {
            if (Safety.Off != null || Settings.Busy) return;
            foreach (var method in All.SelectMany(d => d.Methods).Where(m => m != null).Distinct())
                foreach (var kind in PatchesOn(method).Where(p => !p.patch.owner.StartsWith(HarmonizerPlugin.Guid)).GroupBy(p => p.kind, p => p.patch))
                    PatchOrder.Remember(method, kind.Key.ToString(), kind);
            bool guest = Settings.InLobby && !Settings.IsHost;
            bool on = Settings.Enabled.Value && (!guest || FromHost != null);
            foreach (When when in Enum.GetValues(typeof(When)))
            {
                var mods = For(when);
                // with the host's choice, even a guest with only one of the others has to switch it off
                string chosen = !on ? null : !guest ? SwitchedTo(when)?.Owner : FromHost.TryGetValue(when, out string theirs) ? theirs : null;
                bool switching = !string.IsNullOrEmpty(chosen);
                // put patches back first. If that goes wrong, more than one mod might be in charge, but never none
                // broken mods stay off for everyone, even if there's nothing else to switch, or the game would get stuck
                var broken = Settings.Enabled.Value ? mods.Where(d => Broken(d) != null).ToList() : new List<Decider>();
                foreach (var d in broken) TakeOut(d);
                foreach (var d in mods.Where(d => (!switching || d.Owner == chosen) && !broken.Contains(d))) PutBack(d);
                if (switching && (guest || chosen == NormalGame.Owner || For(when).Any(d => d.Owner == chosen && !HasPatchesOff(d))))
                    foreach (var d in mods.Where(d => d.Owner != chosen)) TakeOut(d);
            }
            Connections.Apply(on && !guest);
            Splitting.Apply(on && !guest);
        }

        static void TakeOut(Decider d)
        {
            foreach (var method in d.Methods)
                foreach (var (patch, kind) in PatchesOn(method).Where(p => p.patch.owner == d.Owner).ToList())
                {
                    try
                    {
                        new Harmony(d.Owner).Unpatch(method, patch.PatchMethod);
                        removed.Add(new Removed { Method = method, Patch = patch, Kind = kind });
                        Plugin.Log.LogInfo($"{d.Name}: switched off its {kind} on {method.Name}, {(Broken(d) == null ? "because something else decides this" : "because it uses game code that's gone")}");
                    }
                    catch (Exception e) { Fail(d, method, "switch off", kind, e); }
                }
        }

        static void PutBack(Decider d)
        {
            foreach (var r in removed.Where(r => r.Patch.owner == d.Owner).ToList())
            {
                // Harmony would put it after every other patch with the same priority, which can break both mods
                var patch = PatchOrder.PutBack(r.Method, r.Kind.ToString(), r.Patch);
                try
                {
                    new Harmony(d.Owner).Patch(r.Method,
                        prefix: r.Kind == Kind.Prefix ? patch : null, postfix: r.Kind == Kind.Postfix ? patch : null,
                        transpiler: r.Kind == Kind.Transpiler ? patch : null, finalizer: r.Kind == Kind.Finalizer ? patch : null,
                        ilmanipulator: null); // without this, it picks an obsolete version of Patch
                    removed.Remove(r);
                    Plugin.Log.LogInfo($"{d.Name}: put back its {r.Kind} on {r.Method.Name}");
                }
                catch (Exception e) { Fail(d, r.Method, "put back", r.Kind, e); }
            }
        }

        internal static void Fail(Decider d, MethodBase method, string what, Kind kind, Exception e)
        {
            failed.Add((d.Owner, method.Name));
            Plugin.Log.LogError($"{d.Name}: couldn't {what} its {kind} on {method.Name}: {e}");
            Support.Warn($"Couldn't {what} one of {d.Name}'s patches ({method.Name}), so mods might conflict. Restart the game, and check the log.");
        }
    }
}
