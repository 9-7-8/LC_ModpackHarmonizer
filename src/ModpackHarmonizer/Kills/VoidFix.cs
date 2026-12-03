using System;
using System.Reflection;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace ModpackHarmonizer.Kills
{
    /// <summary>Enhanced Monsters hides a dead enemy at (-10000, -10000, -10000) as soon as it dies. MobDrops and EnemyLoot spawn their
    /// items where the enemy is a moment later, and Huntdown its mission reward, so they all end up there, out of reach. This puts
    /// them where the enemy died instead. Nothing else is moved, and it's the host's game that spawns them.</summary>
    internal static class VoidFix
    {
        static FieldInfo huntdownKilled, huntdownPosition;

        internal static void Patch(Harmony harmony, Plan plan)
        {
            if (!plan.Void) return;
            harmony.Patch(AccessTools.DeclaredMethod(typeof(NetworkObject), nameof(NetworkObject.Spawn), new[] { typeof(bool) }),
                prefix: new HarmonyMethod(typeof(VoidFix), nameof(SpawnPrefix)) { priority = Priority.First });
            if (plan.Installed.Contains("Huntdown"))
            {
                huntdownKilled = Roster.Field("Huntdown", "Huntdown.Huntdown:_lastEnemyKilled");
                huntdownPosition = Roster.Field("Huntdown", "Huntdown.Patches.RoundManagerPatch:_lastEnemyKilledPosition");
                var reward = Roster.Method("Huntdown", "Huntdown.Patches.RoundManagerPatch:SpawnMissionReward");
                if (huntdownKilled != null && huntdownPosition != null && reward != null)
                    harmony.Patch(reward, prefix: new HarmonyMethod(typeof(VoidFix), nameof(HuntdownPrefix)));
            }
        }

        /// <summary>Any item that's about to spawn in the hiding place, while a hidden enemy has just died.</summary>
        static void SpawnPrefix(NetworkObject __instance)
        {
            try
            {
                if (!Settings.On || !Settings.IsHost || __instance == null) return;
                var at = __instance.transform.position;
                if (!Deaths.InVoid(at) || __instance.GetComponentInChildren<GrabbableObject>() == null) return;
                var death = Deaths.LatestHidden(10f);
                if (death == null)
                {
                    Plugin.Log.LogWarning($"{__instance.name} is spawning in the hiding place for dead enemies, but no enemy has just died there, so it was left where it is.");
                    return;
                }
                // keep the mod's own offset (EnemyLoot spawns 3 m above the enemy)
                var from = death.Enemy ? death.Enemy.transform.position : Deaths.Void;
                var to = death.Where + (at - from);
                __instance.transform.position = to;
                Plugin.Log.LogInfo($"{__instance.name} was spawning in the hiding place for dead enemies: moved to where the {death.Enemy?.enemyType?.enemyName} died, {to}.");
            }
            catch (Exception e) { Safety.Failed("moving an item out of the hiding place", e); }
        }

        /// <summary>Huntdown remembers where its last target was every frame, so after the kill that's the hiding place.</summary>
        static void HuntdownPrefix()
        {
            try
            {
                if (!Settings.On) return;
                var enemy = huntdownKilled.GetValue(null) as EnemyAI;
                var death = Deaths.Of(enemy);
                if (death == null || !(huntdownPosition.GetValue(null) is Vector3 now) || !Deaths.InVoid(now)) return;
                huntdownPosition.SetValue(null, death.Where);
                Plugin.Log.LogInfo($"Huntdown's reward goes where its last target, the {enemy?.enemyType?.enemyName}, died ({death.Where}), not in the hiding place.");
            }
            catch (Exception e) { Safety.Failed("placing Huntdown's reward", e); }
        }
    }
}
