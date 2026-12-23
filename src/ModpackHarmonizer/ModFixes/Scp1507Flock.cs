using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>SCP-1507 1.1.5 (ProjectSCP): the flock's orders. The owner's words (2026-12-23): "Big flocks are fine, but make sure it's
    /// batching their spawning+movement turns". Read from the decompiled mod:
    /// - Spawning is already spread out: an Alpha spawns at most one flamingo per AI tick (state 1 rolls "Spawn speed flamingo", 4%, every
    ///   0.2 s), so about one every 5 s. Each new flamingo's AI timer starts when it spawns, and the game adds its own ±0.015 s to every
    ///   tick (EnemyAI.Update), so their AI ticks don't line up. Nothing to change there.
    /// - The orders are not: Scp1507Alpha.StartCrusade (it found a target: the flock charges) and StopMoving (the target is gone: the flock
    ///   stops) each do FindObjectsOfType&lt;Scp1507&gt;() and then start one OrderCrusade / OrderStop coroutine per flamingo found, but the
    ///   loop variable isn't used: every coroutine is the same. Each one runs FindObjectsOfType again and walks the whole list, one flamingo
    ///   every 0.1 s. So with N flamingos on the map, the frame the order is given runs N+1 FindObjectsOfType, and every 0.1 s after that
    ///   the same flamingo gets N TriggerAlphaCharge / StopMoving calls in one frame, each sending two ClientRpcs (Walking, and
    ///   SwitchToBehaviourClientRpc) to every player: N² calls per order, and two RPCs for each one that is its own flock (two Alphas of 31: ~3,800 RPCs over 6 s, 124 in one frame).
    /// The fix: prefixes on those two methods start a single coroutine that does what each of the identical ones did (one
    /// FindObjectsOfType, then one flamingo every 0.1 s, the same call with the Alpha's id), and skip the original. Each flamingo gets the
    /// same order at the same moment as before, once instead of N times. A flamingo destroyed before its turn is skipped (before, every
    /// copy of the coroutine threw there and stopped). Host only, as before: only the Alpha's owner runs its AI. Clients are unchanged.</summary>
    internal class Scp1507Flock : ModFix
    {
        internal const string Scp1507Guid = "ProjectSCP.SCP1507";
        internal override string Title => "SCP-1507 flock orders";
        internal override string Id => "scp1507flock";
        internal override string ModGuid => Scp1507Guid;
        internal override string ModName => "SCP-1507";
        internal override string Description => "SCP-1507 (ProjectSCP): when an Alpha tells its flock to charge or to stop, it sends the order to every flamingo once for each flamingo on the map (a big flock: thousands of messages, over a hundred in one frame). This sends each flamingo the same order at the same moment, once. Flock size and spawning are unchanged.";
        internal override string MenuText => "SCP-1507: an Alpha's charge and stop orders reach each flamingo once, at the same moment as before, instead of once per flamingo on the map. Flock size and spawning are unchanged.";

        static Type flamingoType;
        static FieldInfo alphaId;
        static MethodInfo charge, stop, logger;

        protected override void Apply(Harmony harmony)
        {
            var alphaType = ModType("SCP1507.SCP1507Alpha.Scp1507Alpha");
            flamingoType = ModType("SCP1507.SCP1507.Scp1507");
            alphaId = AccessTools.Field(alphaType, "alphaId") ?? throw new MissingFieldException(alphaType.FullName, "alphaId");
            charge = Method(flamingoType, "TriggerAlphaCharge", new[] { typeof(int) });
            stop = Method(flamingoType, "StopMoving", new[] { typeof(int) });
            logger = AccessTools.Method(alphaType, "MonsterLogger", new[] { typeof(string), typeof(bool) });
            harmony.Patch(Method(alphaType, "StartCrusade", Type.EmptyTypes), prefix: new HarmonyMethod(typeof(Scp1507Flock), nameof(CrusadePrefix)));
            harmony.Patch(Method(alphaType, "StopMoving", Type.EmptyTypes), prefix: new HarmonyMethod(typeof(Scp1507Flock), nameof(StopPrefix)));
            Log.LogInfo("Patched Scp1507Alpha.StartCrusade and StopMoving: one order coroutine per Alpha instead of one per flamingo.");
        }

        static bool CrusadePrefix(MonoBehaviour __instance)
        {
            try
            {
                logger?.Invoke(__instance, new object[] { "Calling Crusade! ", false });
                __instance.StartCoroutine(Order(__instance, charge));
                return false;
            }
            catch (Exception e) { Fix.Log.LogError($"SCP-1507's charge order went wrong; it runs as before: {e}"); return true; }
        }

        static bool StopPrefix(MonoBehaviour __instance)
        {
            try { __instance.StartCoroutine(Order(__instance, stop)); return false; }
            catch (Exception e) { Fix.Log.LogError($"SCP-1507's stop order went wrong; it runs as before: {e}"); return true; }
        }

        /// <summary>What each of the mod's identical OrderCrusade / OrderStop coroutines did: every flamingo found when the order starts,
        /// one every 0.1 s, gets the call with the Alpha's id (it acts only if that's its Alpha).</summary>
        static IEnumerator Order(MonoBehaviour alpha, MethodInfo call)
        {
            var flock = UnityEngine.Object.FindObjectsOfType(flamingoType);
            foreach (var flamingo in flock)
            {
                yield return new WaitForSeconds(0.1f);
                if (flamingo == null || alpha == null) continue;
                try { call.Invoke(flamingo, new object[] { (int)alphaId.GetValue(alpha) }); }
                catch (Exception e) { Fix.Log.LogError($"SCP-1507's {call.Name} order on one flamingo went wrong; the others still get it: {e}"); }
            }
        }

        static Scp1507Flock Fix => (Scp1507Flock)Array.Find(All, f => f is Scp1507Flock);
    }
}
