using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Enemies with no eye in SnowyLib's "closest enemy" searches (found 2026-12-08, queue 5m: ProjectSCP's SCP-999 threw a
    /// NullReferenceException on every AI interval, 7,605 times in one play session and 2,243 in a test run).
    /// SnowyLib 1.29.0's EnemyAIExtensions.TargetClosestEnemy (with line of sight) and CheckLineOfSightForClosestEnemy go through every
    /// enemy in RoundManager.SpawnedEnemies and read its <c>eye</c>. Many enemies have none: in the Friends Pack 25 types, among them the
    /// game's own Ghost Girl, Earth Leviathan, Cadaver Growths and Docile Locust Bees, and Biodiversity's Prototax, which spawns on most
    /// moons. As soon as one of them is on the map, every search throws, so the monster calling it (SCP-999) stops thinking.
    /// The fix: a transpiler on those two methods swaps each read of an enemy's <c>eye</c> for its eye or, when it has none, its body
    /// (its transform, which is what the same code already uses for distance). An enemy with an eye is untouched. Each player's game does
    /// its own; nothing is sent.</summary>
    internal class SnowyEyes : ModFix
    {
        internal override string Title => "SnowyLib: enemies with no eyes";
        internal override string Id => "snowyeyes";
        internal override string ModGuid => "Snowlance.SnowyLib";
        internal override string ModName => "SnowyLib";
        internal override string Description => "SnowyLib's \"find the closest enemy\" code (used by SCP-999 from ProjectSCP, among others) reads every enemy's eyes, but many enemies have none (the Ghost Girl, the Earth Leviathan, the Locust Bees, Biodiversity's Prototax...). Once one is on the map, that code throws an error every moment and the monster using it stops thinking. With this on, an enemy with no eyes is looked at by its body instead. Off: as before.";
        internal override string MenuText => "SnowyLib monsters (like SCP-999) keep working when an enemy with no eyes is on the map: they look at its body instead of throwing an error."
            + (used > 0 ? $" Used {used} time(s) this session." : "");

        static readonly FieldInfo eye = AccessTools.Field(typeof(EnemyAI), nameof(EnemyAI.eye));
        static long used;
        static string seen;

        protected override void Apply(Harmony harmony)
        {
            var ext = ModType("SnowyLib.EnemyAIExtensions");
            int patched = 0;
            foreach (var name in new[] { "TargetClosestEnemy", "CheckLineOfSightForClosestEnemy" })
            {
                var m = AccessTools.DeclaredMethod(ext, name);
                if (m == null) { Log.LogInfo($"SnowyLib has no {name}: left out."); continue; }
                harmony.Patch(m, transpiler: new HarmonyMethod(typeof(SnowyEyes), nameof(Transpiler)));
                patched++;
            }
            if (patched == 0) throw new MissingMethodException(ext.FullName, "TargetClosestEnemy");
            Log.LogInfo($"Patched {patched} of SnowyLib's closest-enemy searches: an enemy with no eye is looked at by its body.");
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code, MethodBase __originalMethod)
        {
            int n = 0;
            foreach (var c in code)
            {
                if (c.opcode == OpCodes.Ldfld && Equals(c.operand, eye))
                {
                    n++;
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(SnowyEyes), nameof(EyeOrBody))).MoveLabelsFrom(c).MoveBlocksFrom(c);
                }
                else yield return c;
            }
            if (n == 0) HarmonizerPlugin.Log.LogWarning($"SnowyLib: enemies with no eyes: no eye read found in {__originalMethod?.Name}; this SnowyLib may not need the fix.");
        }

        static Transform EyeOrBody(EnemyAI e)
        {
            var t = e.eye;
            if (t != null) return t;
            used++;
            var name = e.enemyType != null ? e.enemyType.enemyName : e.name;
            if (seen == null || !seen.Contains("|" + name + "|"))
            {
                seen = (seen ?? "|") + name + "|";
                HarmonizerPlugin.Log.LogInfo($"SnowyLib: enemies with no eyes: {name} has no eye; looked at by its body.");
            }
            return e.transform;
        }
    }
}
