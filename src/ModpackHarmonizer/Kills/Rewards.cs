using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace ModpackHarmonizer.Kills
{
    /// <summary>Stops a mod's payment for one kill when the host's choices say so, by skipping that mod's own method for that kill.
    /// Nothing is added or changed: with the default choices every method runs as usual.</summary>
    internal static class Rewards
    {
        /// <summary>Each mod's paying method, and the mod.</summary>
        static readonly Dictionary<MethodBase, RosterMod> payers = new Dictionary<MethodBase, RosterMod>();
        /// <summary>One answer per enemy and mod, so a mod's methods for the same kill all agree (SellBodies has three).</summary>
        static readonly Dictionary<(int, string), bool> decided = new Dictionary<(int, string), bool>();

        internal static void Patch(Harmony harmony, Plan plan)
        {
            if (plan.Lines.Count == 0 && !plan.Traps) return;
            var prefix = new HarmonyMethod(typeof(Rewards), nameof(Prefix)) { priority = Priority.First };
            foreach (var mod in Roster.InstalledMods.Where(m => m.Gives != null))
                foreach (string at in mod.Rewards)
                {
                    var m = Roster.Method(mod.Key, at);
                    if (m == null) continue;
                    payers[m] = mod;
                    harmony.Patch(m, prefix: prefix);
                }
        }

        internal static void Clear() => decided.Clear();

        // ---------------- traps (0.1.36) ----------------
        // The owner's rule (2026-12-13): "any mob which cannot move at all in any way (such as the vile vending machine) count as a trap by
        // all of our mods instead of a monster". Extermination Crew (0.4.20 or later) decides which mobs those are (ExterminationCrew.Api.IsTrap,
        // its own list plus its Counting/Traps and Counting/NotTraps settings); killing one pays nothing here: no body, sample, loot,
        // scrap, special item or credits. Soft: read by reflection, nothing happens without Extermination Crew.
        static Func<EnemyType, bool> ecIsTrap;
        static bool looked;

        /// <summary>Extermination Crew's IsTrap is there.</summary>
        internal static bool TrapsKnown { get { Look(); return ecIsTrap != null; } }

        static void Look()
        {
            if (looked) return;
            looked = true;
            try
            {
                var m = AccessTools.TypeByName("ExterminationCrew.Api")?.GetMethod("IsTrap", new[] { typeof(EnemyType) });
                if (m != null) ecIsTrap = (Func<EnemyType, bool>)Delegate.CreateDelegate(typeof(Func<EnemyType, bool>), m);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Extermination Crew's IsTrap couldn't be read, so traps pay like monsters: " + e.Message); }
        }

        internal static bool IsTrap(EnemyAI enemy)
        {
            Look();
            try { return ecIsTrap != null && enemy?.enemyType != null && ecIsTrap(enemy.enemyType); }
            catch { return false; }
        }

        /// <summary>On a mod's own method. False skips it, for this kill only.</summary>
        static bool Prefix(object[] __args, MethodBase __originalMethod)
        {
            try
            {
                if (!payers.TryGetValue(__originalMethod, out var mod)) return true;
                var enemy = __args?.OfType<EnemyAI>().FirstOrDefault();
                return enemy is null || Pays(enemy, mod);
            }
            catch (Exception e)
            {
                Safety.Failed("deciding a kill's reward", e);
                return true; // the mod pays as usual
            }
        }

        internal static bool Pays(EnemyAI enemy, RosterMod mod)
        {
            if (!Settings.On) return true;
            var key = (enemy.GetInstanceID(), mod.Key);
            if (decided.TryGetValue(key, out bool known)) return known;
            string why = null;
            string gives = Settings.Choice("gives"), pays = Settings.Choice("pays");
            if (IsTrap(enemy)) why = "it's a trap (it can't move at all), not a monster";
            else if (pays == "players" && !Deaths.ByPlayer(enemy)) why = "no player killed it";
            else if (gives != "all" && mod.Gives != "credits" && mod.Gives != gives) why = $"a kill only gives: {gives}";
            if (decided.Count > 2000) decided.Clear();
            decided[key] = why == null;
            if (why != null) Plugin.Log.LogInfo($"{enemy.enemyType?.enemyName} died: {mod.Key} doesn't pay ({mod.Gives}), because {why}.");
            return why == null;
        }
    }
}
