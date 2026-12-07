using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>EnemyLoot 0.3.4 (N4ghtwolf; plugin SilasMeyer.EnemyLoot) with GetLootForKills 1.2.5 (plugin GoldenKitten.GetLootForKills).
    /// Queue 5gh, the user's words (2026-12-06): "Keep both, but make it so that our enemy loot only drops loot for enemies which don't
    /// already have their own unique loot drop". Both drop loot when an enemy dies: EnemyLoot from eleven postfixes on vanilla enemies'
    /// KillEnemy (Butler spoon, Eyeless dog eye, Maneater, Tulip snake, Bracken black orb, Baboon hawk, Hoarding bug Guilty Gear case,
    /// Masked mask, Snare flea white orb, Bunker spider egg, Thumper orange orb), GetLootForKills from its [Mobs] table. A killed Thumper
    /// dropped Thumper Sample and Orange Orb (2026-12-06 run). EnemyLoot's settings can't turn its drops off per enemy (its "Drop ..."
    /// switches are shared between enemies, and "Drop Mask" works backwards), so this part: a prefix on each of EnemyLoot's drop
    /// postfixes skips it when GetLootForKills gives that enemy its own unique drop (an item in its [Mobs] entry, with a chance above 0,
    /// that no other enemy's entry has). An enemy without one (a "None" entry, no entry, or only shared items) still gets EnemyLoot's.
    /// Read live from GetLootForKills' settings, matched the way it matches (the enemy's name, letters and digits only, any case).</summary>
    internal class EnemyLootUnique : ModFix
    {
        internal override string Title => "EnemyLoot with GetLootForKills";
        internal override string Id => "enemylootunique";
        internal override string ModGuid => "SilasMeyer.EnemyLoot";
        internal override string ModName => "EnemyLoot";
        internal override string Description => "EnemyLoot and GetLootForKills both drop loot when an enemy dies. With this on, EnemyLoot drops its loot (spoon, orbs, egg, mask, Guilty Gear case...) only for enemies that have no unique drop of their own in GetLootForKills' table, so a killed enemy doesn't drop two things. Off: both drop, as before. Only the host's setting counts.";
        internal override string MenuText => "EnemyLoot drops only for enemies without their own unique GetLootForKills drop."
            + (Fix.skipped > 0 ? $" Skipped {Fix.skipped} EnemyLoot drop(s) this session." : "");

        const string GlfkGuid = "GoldenKitten.GetLootForKills";
        static readonly string[] Drops = { "ButlerDrop", "EyelessDogDrop", "ManeaterDrop", "SnakeDrop", "BrakenDrop", "HawkDrop", "HoarderBugDrop", "MaskedDrop", "SnareFleaDrop", "SpiderDrop", "ThumperDrop" };
        int skipped;

        protected override string NothingToDo() => Chainloader.PluginInfos.ContainsKey(GlfkGuid) ? null
            : "GetLootForKills isn't installed, so EnemyLoot's drops are the only ones: nothing to do.";

        protected override void Apply(Harmony harmony)
        {
            var asm = Chainloader.PluginInfos[ModGuid].Instance?.GetType().Assembly ?? throw new TypeLoadException("EnemyLoot's plugin isn't loaded");
            var prefix = new HarmonyMethod(typeof(EnemyLootUnique), nameof(Prefix));
            int n = 0;
            foreach (var name in Drops)
            {
                var t = asm.GetType("EnemyLoot.Patches." + name) ?? asm.GetTypes().FirstOrDefault(x => x.Name == name);
                var m = t == null ? null : AccessTools.DeclaredMethod(t, "Patch");
                if (m == null || m.GetParameters().Length != 1 || !typeof(EnemyAI).IsAssignableFrom(m.GetParameters()[0].ParameterType))
                { Log.LogWarning($"EnemyLoot's {name}.Patch wasn't found (another version?): that drop is left as it is."); continue; }
                harmony.Patch(m, prefix: prefix);
                n++;
            }
            if (n == 0) throw new MissingMethodException("EnemyLoot", "any of its drop patches");
            Log.LogInfo($"Patched {n} of EnemyLoot's drop postfixes: each skips an enemy that has its own unique GetLootForKills drop.");
        }

        /// <summary>Skips EnemyLoot's drop when GetLootForKills already gives this enemy a unique drop.</summary>
        static bool Prefix(EnemyAI __0)
        {
            try
            {
                if (Fix.Off != null || __0 == null || __0.enemyType == null) return true;
                string enemy = Key(__0.enemyType.enemyName);
                string item = UniqueDrop(enemy);
                if (item == null) return true;
                Fix.skipped++;
                if (Fix.skipped <= 20) Fix.Log.LogInfo($"{__0.enemyType.enemyName}: EnemyLoot's drop skipped (GetLootForKills drops its own {item}).");
                return false;
            }
            catch (Exception e) { Fix.Log.LogError($"Couldn't check GetLootForKills' table, so EnemyLoot drops as before: {e}"); return true; }
        }

        /// <summary>The first item in GetLootForKills' entry for this enemy that no other enemy's entry has (with a chance above 0) and that
        /// the game has, or null.</summary>
        internal static string UniqueDrop(string enemy)
        {
            var config = Chainloader.PluginInfos.TryGetValue(GlfkGuid, out var info) ? info.Instance?.Config : null;
            if (config == null) return null;
            var table = new Dictionary<string, List<string>>();
            foreach (var def in config.Keys)
                if (def.Section == "Mobs" && config[def].BoxedValue is string s) table[Key(def.Key)] = Items(s);
            if (!table.TryGetValue(enemy, out var own)) return null;
            // Only an item this game has counts: GetLootForKills drops nothing for a name no installed mod adds (it looks the
            // name up among all loaded Items, letters and digits, any case), and then EnemyLoot's drop is the only one.
            HashSet<string> known = null;
            foreach (var item in own)
            {
                if (table.Any(kv => kv.Key != enemy && kv.Value.Contains(item))) continue;
                known ??= new HashSet<string>(Resources.FindObjectsOfTypeAll<Item>().Where(i => i != null).Select(i => Key(i.itemName)));
                if (known.Contains(item)) return item;
            }
            return null;
        }

        /// <summary>The item names in one [Mobs] entry (name, min, max, min value, max value, chance; repeated), chance above 0, max above 0.</summary>
        static List<string> Items(string entry)
        {
            var parts = entry.Split(',').Select(p => p.Trim()).ToArray();
            var list = new List<string>();
            for (int i = 0; i + 5 < parts.Length; i += 6)
            {
                string name = Key(parts[i]);
                if (name.Length == 0 || name == "NONE" || name == "RANDOM") continue; // RANDOM: any of the moon's scrap, nothing of its own
                if (int.TryParse(parts[i + 2], out var max) && max <= 0) continue;
                if (int.TryParse(parts[i + 5], out var chance) && chance <= 0) continue;
                list.Add(name);
            }
            return list;
        }

        static string Key(string s)
        {
            var b = new StringBuilder();
            foreach (char c in s ?? "") if (char.IsLetterOrDigit(c)) b.Append(char.ToUpperInvariant(c));
            return b.ToString();
        }

        static EnemyLootUnique Fix => (EnemyLootUnique)Array.Find(All, f => f is EnemyLootUnique);
    }
}
