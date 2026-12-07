using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace ModpackHarmonizer.OffMesh
{
    /// <summary>The fix. v81's EnemyAI.DoAIInterval (every enemy's AI tick, on the game that owns the enemy; subclasses call it) logs
    /// "Agent '…' #…: Agent not on nav mesh when trying to set destination" when moveTowardsDestination and agent.enabled are true but
    /// agent.isOnNavMesh is false, and the enemy can't move. A prefix on it checks exactly that condition (two bools and one property, once
    /// per AI tick; nothing else for an enemy that is fine). On the second tick in a row that it holds (a moment in between can be a
    /// teleport or a spawn settling), NavMesh.SamplePosition looks for the nearest navmesh within 10 m (the enemy agent's own area mask)
    /// and NavMeshAgent.Warp puts it there, before the base tick sets its destination. If there is none, it tries again on later ticks but
    /// logs that only once per enemy. The first warp of each enemy is logged.</summary>
    internal static class Safety
    {
        internal static string Off;

        const float Radius = 10f;
        const int TicksBeforeWarp = 2;

        class State { internal int Ticks; internal bool ToldWarp, ToldNone; }
        static readonly Dictionary<int, State> offMesh = new Dictionary<int, State>();

        internal static void Setup(Harmony harmony)
        {
            try
            {
                var tick = AccessTools.Method(typeof(EnemyAI), nameof(EnemyAI.DoAIInterval)) ?? throw new MissingMethodException("EnemyAI.DoAIInterval");
                harmony.Patch(tick, prefix: new HarmonyMethod(typeof(Safety), nameof(Prefix)) { priority = Priority.First });
                var roundEnd = AccessTools.Method(typeof(StartOfRound), nameof(StartOfRound.ShipHasLeft));
                if (roundEnd != null) harmony.Patch(roundEnd, postfix: new HarmonyMethod(typeof(Safety), nameof(Forget)));
                Plugin.Log.LogInfo("Patched EnemyAI.DoAIInterval: enemies left off the navmesh are put back on it.");
                var path = AccessTools.Method(typeof(EnemyAI), nameof(EnemyAI.SetDestinationToPosition), new[] { typeof(Vector3), typeof(bool) }) ?? throw new MissingMethodException("EnemyAI.SetDestinationToPosition(Vector3, bool)");
                harmony.Patch(path, prefix: new HarmonyMethod(typeof(Safety), nameof(PathPrefix)) { priority = Priority.First });
                Plugin.Log.LogInfo("Patched EnemyAI.SetDestinationToPosition: no path search for an enemy whose agent is off the navmesh or turned off.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"The off-navmesh part couldn't be set up, so it's off. Enemies are as before: {e}");
                Off = "It's OFF, because it couldn't be set up (see the log). Enemies are as before.";
                try { harmony.UnpatchSelf(); } catch (Exception e2) { Plugin.Log.LogError($"Its patches couldn't be taken out again: {e2}"); }
            }
        }

        static void Forget() => offMesh.Clear();

        /// <summary>Path requests (added 0.1.16, queue 5fq). EnemyAI.SetDestinationToPosition(position, checkForPath: true) asks the agent for
        /// a path (NavMeshAgent.CalculatePath). When the agent is turned off or not on the navmesh, Unity logs "\"CalculatePolygonPath\" can
        /// only be called on an active agent that has been placed on a NavMesh." and the call returns false. ProjectSCP's SCP-939 1.0.4
        /// sends its destination to every player (SetDestinationClientRpc) and each game makes that call, also where the agent can't path
        /// (Blame Finder, a guest's log of 2026-12-06: ~360 times, first on 164 Dreck). This prefix gives the same answer (false, nothing
        /// changed) without asking the agent, so the error isn't made; once the agent is back on the navmesh (the AI tick above puts it
        /// back) path requests go through as before. Calls without checkForPath ask no path and are left alone.</summary>
        static readonly HashSet<string> toldPath = new HashSet<string>();

        static bool PathPrefix(EnemyAI __instance, bool checkForPath, ref bool __result)
        {
            try
            {
                if (!checkForPath || __instance == null) return true;
                var agent = __instance.agent;
                if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh) return true;
                __result = false;
                string name = __instance.enemyType?.enemyName ?? __instance.name;
                if (toldPath.Count < 50 && toldPath.Add(name))
                    Plugin.Log.LogInfo($"'{name}' asked for a path while its agent is {(agent == null ? "missing" : !agent.isActiveAndEnabled ? "turned off" : "off the navmesh")} on {StartOfRound.Instance?.currentLevel?.PlanetName}: answered \"no path\" without asking the agent (told once per enemy type).");
                return false;
            }
            catch (Exception e) { Plugin.Log.LogError($"Checking an enemy's path request went wrong; it goes on as before: {e}"); return true; }
        }

        static void Prefix(EnemyAI __instance)
        {
            try
            {
                var agent = __instance.agent;
                if (__instance.inSpecialAnimation || !__instance.moveTowardsDestination || agent == null || !agent.enabled || __instance.isEnemyDead) return;
                int id = __instance.GetInstanceID();
                if (agent.isOnNavMesh) { if (offMesh.Count > 0) offMesh.Remove(id); return; }
                if (!offMesh.TryGetValue(id, out var s)) offMesh[id] = s = new State();
                if (++s.Ticks < TicksBeforeWarp) return;
                Vector3 from = __instance.transform.position;
                if (NavMesh.SamplePosition(from, out var hit, Radius, agent.areaMask) && agent.Warp(hit.position))
                {
                    s.Ticks = 0;
                    if (!s.ToldWarp)
                    {
                        s.ToldWarp = true;
                        Plugin.Log.LogWarning($"'{__instance.enemyType?.enemyName}' #{__instance.thisEnemyIndex} was off the navmesh on {StartOfRound.Instance?.currentLevel?.PlanetName}: put back on it, {Vector3.Distance(from, hit.position):0.0} m away.");
                    }
                }
                else if (!s.ToldNone)
                {
                    s.ToldNone = true;
                    Plugin.Log.LogWarning($"'{__instance.enemyType?.enemyName}' #{__instance.thisEnemyIndex} is off the navmesh on {StartOfRound.Instance?.currentLevel?.PlanetName}, and there is no navmesh within {Radius:0} m: left where it is.");
                }
            }
            catch (Exception e) { Plugin.Log.LogError($"Checking an enemy's navmesh went wrong; the enemy is as before: {e}"); }
        }
    }
}
