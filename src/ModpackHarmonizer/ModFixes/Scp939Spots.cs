using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>SCP-939 1.0.4 (ProjectSCP): it stands still in corners. The owner's words (2026-12-23): "scp 939 seems particularly given to
    /// getting stuck in corners". Read from the decompiled mod and its asset bundle:
    /// - Not its size: the agent is the game's normal one (type 0), radius 0.3, height 1.31, high-quality avoidance. But its stopping
    ///   distance is 0.
    /// - State 1 (heard a noise, walking to it) only ends when it is within 0.1 m of lastNoisePosition (in 3D), or when it hears a second
    ///   noise. lastNoisePosition is the noise plus a random offset of up to 2 m (GetClosePositionToPosition: not put on the nav mesh), so it
    ///   is often inside a wall, a corner or a shelf, or above the floor. The game's SetDestinationToPosition takes the nearest reachable
    ///   point instead, the 939 walks there and then stands for good: never 0.1 m from the real point, nothing else ends the state, and it
    ///   resends the same destination to every player each AI tick (0.2 s).
    /// - State 2 without a target and the pack followers in state 0 pick their next spot when remainingDistance &lt;= stoppingDistance,
    ///   i.e. exactly 0, which an agent that brakes often never reaches (followers have a timer as well; state 2 doesn't).
    /// The fix: a postfix on SCP939EnemyAI.Start sets its stopping distance to 0.4 m (it still touches whoever it chases: its hitbox is
    /// bigger); a postfix on SCP939EnemyAI.DoAIInterval (on the game that runs its AI), in state 1, does what the mod does on arriving
    /// (back to state 0, and its fog if that's ready) once it is within 1 m of the spot on the floor, or has stood still within 0.5 m of
    /// the end of its path for 3 s. Extermination Crew's stuck nudge still covers 939s that stay put another way.</summary>
    internal class Scp939Spots : ModFix
    {
        internal const string Scp939Guid = "project_scp.scp939";
        internal override string Title => "SCP-939 stuck spots";
        internal override string Id => "scp939spots";
        internal override string ModGuid => Scp939Guid;
        internal override string ModName => "SCP-939";
        internal override string Description => "SCP-939 (ProjectSCP): after walking to a noise it only moves on once it is within 0.1 m of a random point near the noise that is often inside a wall or a corner, so it stands there for good. This lets it move on once it has arrived as near as it can (1 m, or 3 s standing at the end of its path), and gives it a 0.4 m stopping distance (it had 0) so it notices arriving elsewhere too. Its hearing, chasing and attacks are unchanged.";
        internal override string MenuText => "SCP-939: after walking to a noise it moves on once it has got as near as it can, instead of standing in a corner for good; its stopping distance is 0.4 m instead of 0, so it notices arriving. Hearing, chasing and attacks are unchanged.";

        static FieldInfo noise, smokeTimer;
        static MethodInfo fog;
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<EnemyAI, Box> still = new System.Runtime.CompilerServices.ConditionalWeakTable<EnemyAI, Box>();
        class Box { public float since = -1f; public Vector3 at; }

        protected override void Apply(Harmony harmony)
        {
            var ai = ModType("SCP939.Scripts.SCP939EnemyAI");
            noise = AccessTools.Field(ai, "lastNoisePosition") ?? throw new MissingFieldException(ai.FullName, "lastNoisePosition");
            smokeTimer = AccessTools.Field(ai, "makeSmokeTimer");
            fog = AccessTools.Method(ai, "InstantiateFogServerRpc");
            harmony.Patch(Method(ai, "Start", Type.EmptyTypes), postfix: new HarmonyMethod(typeof(Scp939Spots), nameof(StartPostfix)));
            harmony.Patch(Method(ai, "DoAIInterval", Type.EmptyTypes), postfix: new HarmonyMethod(typeof(Scp939Spots), nameof(IntervalPostfix)));
            Log.LogInfo("Patched SCP939EnemyAI.Start and DoAIInterval: it moves on after reaching a noise as near as it can.");
        }

        static void StartPostfix(EnemyAI __instance)
        {
            try { if (__instance?.agent != null && __instance.agent.stoppingDistance < 0.4f) __instance.agent.stoppingDistance = 0.4f; }
            catch (Exception e) { Fix.Log.LogError($"SCP-939's stopping distance couldn't be set: {e}"); }
        }

        static void IntervalPostfix(EnemyAI __instance)
        {
            try
            {
                var e = __instance;
                if (e == null || e.isEnemyDead || !e.IsOwner || e.currentBehaviourStateIndex != 1 || e.agent == null || !e.agent.enabled || !e.agent.isOnNavMesh) return;
                var box = still.GetOrCreateValue(e);
                var spot = (Vector3)noise.GetValue(e);
                var pos = e.transform.position;
                var flat = spot - pos; flat.y = 0f;
                bool arrived = flat.sqrMagnitude <= 1f && Mathf.Abs(spot.y - pos.y) < 2.5f;
                if (!arrived && !e.agent.pathPending && e.agent.remainingDistance <= 0.5f)
                {
                    if (box.since < 0f || (pos - box.at).sqrMagnitude > 0.25f) { box.since = Time.time; box.at = pos; }
                    else arrived = Time.time - box.since >= 3f;
                }
                else if (!arrived) box.since = -1f;
                if (!arrived) return;
                box.since = -1f;
                e.SwitchToBehaviourState(0);   // as the mod does on arriving
                if (fog != null && smokeTimer != null && (float)smokeTimer.GetValue(e) <= 0f) fog.Invoke(e, null);
            }
            catch (Exception x) { Fix.Log.LogError($"SCP-939's arrival check went wrong; it acts as before: {x}"); }
        }

        static Scp939Spots Fix => (Scp939Spots)Array.Find(All, f => f is Scp939Spots);
    }
}
