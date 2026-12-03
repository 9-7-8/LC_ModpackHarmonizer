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
            if (plan.Lines.Count == 0) return;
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
            if (pays == "players" && !Deaths.ByPlayer(enemy)) why = "no player killed it";
            else if (gives != "all" && mod.Gives != "credits" && mod.Gives != gives) why = $"a kill only gives: {gives}";
            if (decided.Count > 2000) decided.Clear();
            decided[key] = why == null;
            if (why != null) Plugin.Log.LogInfo($"{enemy.enemyType?.enemyName} died: {mod.Key} doesn't pay ({mod.Gives}), because {why}.");
            return why == null;
        }
    }
}
