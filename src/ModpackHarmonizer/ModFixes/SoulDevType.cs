using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Soul Devourer's outside monster type (2026-12-18, live play on Thallasic: the game's "Error! Enemy-to-spawn 'Soul Devourer' prefab
    /// does not have the same enemyType set as enemy-to-spawn! Fix immediately", from RoundManager.SpawnRandomOutsideEnemy).
    /// Soul Devourer Enemy 1.3.5's bundle has two EnemyType assets named "SoulDev": one with enemyName "Soul_Devourer", which its outside prefab's
    /// SoulDevourerAI points to, and one with enemyName "Soul Devourer", which LoadAsset&lt;EnemyType&gt;("SoulDev") returns and the mod registers
    /// with LethalLib (and so the one on the moons' spawn lists, given the configured MaxCount and PowerLevel). The inside type and prefab match.
    /// So every outside Soul Devourer the game spawns carries a type no moon knows: the game logs that error at each spawn, its power is taken
    /// off at death by the other type's PowerLevel, and mods that look a monster up by its type miss it (Extermination Crew's danger table, so
    /// a killed outside Soul Devourer counts 1 point in the full-clear reward instead of its tier's).
    /// The fix: once, at start (after Soul Devourer Enemy, which is a soft dependency), every type Soul Devourer Enemy registered with LethalLib
    /// whose prefab's AI points to another type gets its prefab pointed back at the registered type, as the game expects. Nothing else changes;
    /// it is the same prefab and the same AI. Each player's game does its own (the prefab is the same everywhere); nothing is sent.</summary>
    internal class SoulDevType : ModFix
    {
        internal const string SoulGuid = "SoulDev";
        internal override string Title => "Soul Devourer outside type";
        internal override string Id => "souldevtype";
        internal override string ModGuid => SoulGuid;
        internal override string ModName => "Soul Devourer Enemy";
        internal override string Description => "Soul Devourer Enemy's outside monster points to a second, unregistered copy of its monster type, so the game logs \"prefab does not have the same enemyType set as enemy-to-spawn\" at every outside spawn, and mods that look monsters up by type (Extermination Crew's danger table, for its full-clear reward) don't find it. With this on, the outside monster uses the type the mod registered, as the game expects. Off: as before.";
        internal override string MenuText => fixedNames.Count > 0
            ? "Soul Devourer Enemy's outside monster uses the type the mod registered (" + string.Join(", ", fixedNames) + "): no more \"does not have the same enemyType\" error at its spawns, and other mods find it by its type."
            : "Soul Devourer Enemy's types all matched their monsters already; nothing was changed.";

        readonly List<string> fixedNames = new List<string>();

        protected override void Apply(Harmony harmony)
        {
            var soulAsm = Chainloader.PluginInfos[ModGuid].Instance?.GetType().Assembly ?? throw new TypeLoadException("Soul Devourer Enemy's plugin isn't loaded");
            var enemies = AccessTools.TypeByName("LethalLib.Modules.Enemies") ?? throw new TypeLoadException("LethalLib.Modules.Enemies wasn't found");
            var list = AccessTools.Field(enemies, "spawnableEnemies")?.GetValue(null) as IEnumerable ?? throw new MissingFieldException(enemies.FullName, "spawnableEnemies");
            FieldInfo enemyField = null;
            var seen = new HashSet<EnemyType>();
            int ours = 0;
            foreach (var entry in list)
            {
                if (entry == null) continue;
                enemyField ??= AccessTools.Field(entry.GetType(), "enemy") ?? throw new MissingFieldException(entry.GetType().FullName, "enemy");
                if (!(enemyField.GetValue(entry) is EnemyType type) || type == null || !seen.Add(type) || type.enemyPrefab == null) continue;
                var ai = type.enemyPrefab.GetComponentInChildren<EnemyAI>(true);
                if (ai == null || ai.GetType().Assembly != soulAsm) continue;
                ours++;
                if (ai.enemyType == type) continue;
                string old = ai.enemyType != null ? ai.enemyType.enemyName : "none";
                ai.enemyType = type;
                fixedNames.Add(type.enemyName);
                Log.LogInfo($"Soul Devourer Enemy's {type.enemyName} prefab pointed to another type ({old}); it now uses the registered {type.enemyName} type (power {type.PowerLevel}, max {type.MaxCount}, outside {type.isOutsideEnemy}).");
            }
            if (ours == 0) throw new InvalidOperationException("no monster type of Soul Devourer Enemy was found in LethalLib's list");
            if (fixedNames.Count == 0) Log.LogInfo($"Soul Devourer Enemy's {ours} registered type(s) already match their prefabs; nothing to change.");
        }
    }
}
