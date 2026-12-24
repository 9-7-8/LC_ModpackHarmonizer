using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>SCP-682 1.0.6 (ProjectSCP): its pathfinding. The owner's words (2026-12-23): "scp 682 needs a modpack harmonizer patch to
    /// help its pathfinding-- it's a very large model, and it keeps getting stuck on stuff". Read from the decompiled mod and its asset bundle:
    /// - The prefab's NavMeshAgent is the game's normal one (agent type 0, the only one the moons' nav meshes are baked for): radius 0.6,
    ///   height 1.7, speed 3.5, low-quality obstacle avoidance. But SCP682AI scales the whole enemy (ChangeEnemyScaleTo): 2.3 inside and 4
    ///   outside, and Unity scales an agent's radius and height with its transform. So inside it avoids things as a 1.4 m-radius agent
    ///   and outside as a 2.4 m one, on a nav mesh baked for a human-sized agent: paths go through gaps and doorways its avoidance radius
    ///   doesn't fit. A closed door (a non-carving NavMeshObstacle until it opens) and every other monster it meets in a corridor push it
    ///   back from that much further away, and two monsters meeting in a hall both stop for good.
    /// - Its movement code has no stuck handling: each state sets a destination (the entrance, a search, a player) and only reacts when
    ///   SetDestinationToPosition says there's no path. Standing still with a path is never noticed.
    /// - Doors are only bashed in its chase states; while wandering it waits for the game's own enemy door opening.
    /// The fix, on a component (<see cref="Scp682Unstick"/>) added to every SCP-682 when it starts:
    /// 1. Every game: the agent's radius is kept at AgentRadius in world metres (0.6, its prefab's own value before the scaling) whatever
    ///    its scale, so its avoidance fits the nav mesh again. Its model, hitbox and door bashing are unchanged.
    /// 2. Its owner: when it has a path, a speed and somewhere to go but has moved less than 0.5 m in StuckSeconds (3), it first asks for a
    ///    new path to the same spot; then (still stuck) it is stepped up to 1.5 m along its path toward its next corner, over the nav mesh
    ///    only (NavMesh.Raycast stops the step at an edge), and asks again; three steps that don't help and it waits 10 s before trying
    ///    again. Never while it's on the ship, jumping, dragging a player, "dead", roaring or in any special animation.
    /// Extermination Crew's stuck-monster nudge skips any monster with a component whose class name ends in "Unstick", so it leaves
    /// SCP-682 to this fix.</summary>
    internal class Scp682Path : ModFix
    {
        internal const string Scp682Guid = "ProjectSCP.SCP682";
        internal override string Title => "SCP-682 pathfinding";
        internal override string Id => "scp682path";
        internal override string ModGuid => Scp682Guid;
        internal override string ModName => "SCP-682";
        internal override string Description => "SCP-682 (ProjectSCP): the mod scales it 2.3 times inside and 4 times outside, which scales its nav mesh agent too, so it gets held back by doors and other monsters in halls it fits through and stays stuck (its code never notices). This keeps its agent's avoidance radius at a normal size and, when it stands still with somewhere to go, gives it a new path and then small steps along it. Its size, model, attacks and door bashing are unchanged.";
        internal override string MenuText => "SCP-682: its avoidance radius stays normal-sized however big the mod makes it, and when it stands still with somewhere to go it gets a new path, then small steps along its path over the nav mesh. Size, model, attacks and door bashing are unchanged.";

        const string RadiusKey = "AgentRadius", StuckKey = "StuckSeconds";
        internal static ConfigEntry<float> Radius, StuckSeconds;
        internal static FieldInfo ActiveState, RoarInProgress;

        protected override string[] BindMore(ConfigFile config, string section)
        {
            Radius = config.Bind(section, RadiusKey, 0.6f, new ConfigDescription(
                "SCP-682's nav mesh avoidance radius in metres, whatever its size (the mod's own value is 0.6 before it scales SCP-682 up to 2.3 or 4 times; that scaled radius is what gets it stuck). Works at once.",
                new AcceptableValueRange<float>(0.3f, 2.5f)));
            StuckSeconds = config.Bind(section, StuckKey, 3f, new ConfigDescription(
                "How long SCP-682 may stand still (less than 0.5 m) with a path and somewhere to go before it's helped along. Works at once.",
                new AcceptableValueRange<float>(1f, 15f)));
            return new[] { section + "/" + RadiusKey, section + "/" + StuckKey };
        }

        protected override void Apply(Harmony harmony)
        {
            var ai = ModType("SCP682.SCPEnemy.SCP682AI");
            ActiveState = AccessTools.Field(ai, "activeState") ?? throw new MissingFieldException(ai.FullName, "activeState");
            RoarInProgress = AccessTools.Field(ai, "roarAttackInProgress");
            harmony.Patch(Method(ai, "Start", Type.EmptyTypes), postfix: new HarmonyMethod(typeof(Scp682Path), nameof(StartPostfix)));
            Log.LogInfo("Patched SCP682AI.Start: each SCP-682 gets a normal-sized avoidance radius and stuck help.");
        }

        static void StartPostfix(EnemyAI __instance)
        {
            try { if (__instance != null && __instance.GetComponent<Scp682Unstick>() == null) __instance.gameObject.AddComponent<Scp682Unstick>().ai = __instance; }
            catch (Exception e) { Fix.Log.LogError($"SCP-682's pathfinding help couldn't be added; it moves as before: {e}"); }
        }

        internal static Scp682Path Fix => (Scp682Path)Array.Find(All, f => f is Scp682Path);
    }

    /// <summary>On each SCP-682 (see <see cref="Scp682Path"/>). Its class name ends in "Unstick" so Extermination Crew leaves this monster to it.</summary>
    internal class Scp682Unstick : MonoBehaviour
    {
        internal EnemyAI ai;
        static readonly HashSet<string> hands = new HashSet<string> { "OnShipAmbushState", "FromAmbushJumpPlayerState", "DragPlayerState", "DeadTemporarilyState" };
        Vector3 anchor; float since = -1f, waitUntil, nextLook; int stage; bool failed;

        void Update()
        {
            if (failed || ai == null) return;
            try
            {
                var a = ai.agent;
                if (a == null) return;
                // 1. the avoidance radius, in world metres, whatever the scale (Unity multiplies it by the larger of x and z)
                var sc = transform.lossyScale;
                float s = Mathf.Max(Mathf.Abs(sc.x), Mathf.Abs(sc.z));
                if (s > 0.01f) { float want = Scp682Path.Radius.Value / s; if (Mathf.Abs(a.radius - want) > 0.005f) a.radius = want; }
                // 2. stuck help, on its owner, twice a second
                if (!ai.IsOwner || Time.time < nextLook) return;
                nextLook = Time.time + 0.5f;
                if (!Walking(a)) { since = -1f; stage = 0; return; }
                var at = transform.position;
                float moved = (at - anchor).sqrMagnitude;
                if (since < 0f || moved > 0.5f * 0.5f) { if (since < 0f || moved > 1.5f * 1.5f) stage = 0; anchor = at; since = Time.time; return; }
                if (Time.time - since < Scp682Path.StuckSeconds.Value || Time.time < waitUntil) return;
                Help(a);
                anchor = transform.position; since = Time.time;
            }
            catch (Exception e)
            {
                failed = true;
                Scp682Path.Fix?.Log.LogError($"SCP-682's pathfinding help stopped for this SCP-682 (it moves as before): {e}");
            }
        }

        /// <summary>It has somewhere to go, a path and a speed, and nothing is holding it on purpose.</summary>
        bool Walking(NavMeshAgent a)
        {
            if (!a.enabled || !a.isOnNavMesh || a.isStopped || a.speed < 0.5f || a.pathPending || !a.hasPath) return false;
            if (ai.isEnemyDead || ai.inSpecialAnimation || ai.inSpecialAnimationWithPlayer != null || ai.stunNormalizedTimer > 0f) return false;
            if (a.remainingDistance <= a.stoppingDistance + 1.5f) return false;
            var st = Scp682Path.ActiveState.GetValue(ai);
            if (st == null || hands.Contains(st.GetType().Name)) return false;
            if (Scp682Path.RoarInProgress != null && Scp682Path.RoarInProgress.GetValue(ai) is bool roar && roar) return false;
            return true;
        }

        void Help(NavMeshAgent a)
        {
            var goal = a.destination;
            stage++;
            if (stage == 1) { a.ResetPath(); a.SetDestination(goal); return; }   // a fresh path first
            if (stage > 4) { stage = 0; waitUntil = Time.time + 10f; return; }   // three steps didn't help: wait
            var pos = transform.position;
            var to = a.steeringTarget - pos; to.y = 0f;
            if (to.sqrMagnitude < 0.04f) { var c = a.path.corners; if (c.Length > 1) { to = c[1] - pos; to.y = 0f; } }
            if (to.sqrMagnitude < 0.04f) return;
            var step = pos + Vector3.ClampMagnitude(to, 1.5f);
            if (NavMesh.Raycast(pos, step, out var hit, a.areaMask)) step = hit.position;   // never off the mesh, never through a wall
            if ((step - pos).sqrMagnitude < 0.2f * 0.2f) return;
            a.Warp(step);
            a.SetDestination(goal);
        }
    }
}
