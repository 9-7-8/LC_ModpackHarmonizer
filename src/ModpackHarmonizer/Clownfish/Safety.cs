using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.Clownfish
{
    /// <summary>The fix (code read of Surfaced 1.7.1, Surfaced.NemoAI). Each lasting clownfish effect is a coroutine on the fish: its first
    /// step changes the player (movementSpeed, jumpForce, grabDistance, disableLookInput, disableMoveInput), then it waits until the ship
    /// leaves or its time is up, and its last step changes the player back. If the fish is destroyed or turned off in between, the last
    /// step never runs; NemoAI.OnDisable is meant to cover that, but it throws "Collection was modified" after the first effect it undoes
    /// (List.Remove inside the foreach), so the other effects and players keep theirs, and DoFishDeathBoost (+10 speed, +8 jump when the
    /// fish is killed) isn't in its lists at all. So:
    /// 1. A prefix and postfix on each effect coroutine's MoveNext write down what its first step actually changed (measured, so other
    ///    mods' changes and Surfaced's settings don't matter), and cross it off when its last step has run.
    /// 2. NemoAI.OnDisable is replaced: it stops that fish's effect coroutines and takes back what is still written down for that fish,
    ///    for every player, then clears the fish's own effect lists as the original meant to.
    /// 3. After StartOfRound.ReviveDeadPlayers at the end of a round (by then every effect has ended on its own), anything still written
    ///    down is taken back.
    /// Nothing is taken back twice: an entry is crossed off when the coroutine does it itself, and stopped before we do it.</summary>
    internal static class Safety
    {
        internal static string Off;
        internal static string Done;

        const string NemoType = "Surfaced.NemoAI";
        /// <summary>The effect coroutines whose first step changes the player and whose last step changes them back.</summary>
        static readonly string[] Effects = { "DoIncreaseMovementSpeed", "DoIncreaseJumpHeight", "DoIncreaseReach", "DoMassiveSpeedIncrease",
            "DoDecreaseJumpHeight", "DoSensitivityDecrease", "DoStopMoving", "DoFishDeathBoost" };

        class Machine { internal FieldInfo State, Player, Fish; internal string Effect; }
        static readonly Dictionary<Type, Machine> machines = new Dictionary<Type, Machine>();

        internal class Entry
        {
            internal IEnumerator Coroutine;
            internal MonoBehaviour Fish;
            internal PlayerControllerB Player;
            internal string Effect;
            internal float Speed, Jump, Grab;
            internal bool Look, Move;
        }
        /// <summary>Effects whose first step has run and whose last step hasn't.</summary>
        internal static readonly List<Entry> Open = new List<Entry>();

        internal struct Snap
        {
            internal bool First;
            internal PlayerControllerB Player;
            internal float Speed, Jump, Grab;
            internal bool Look, Move;
        }

        internal static void Setup(Harmony harmony)
        {
            try
            {
                var nemo = AccessTools.TypeByName(NemoType) ?? throw new TypeLoadException(NemoType + " (a Surfaced version this part doesn't know)");
                var moveNexts = new List<MethodInfo>();
                foreach (var name in Effects)
                {
                    var method = AccessTools.Method(nemo, name) ?? throw new MissingMethodException(NemoType + "." + name + " (a Surfaced version this part doesn't know)");
                    var type = method.GetCustomAttribute<IteratorStateMachineAttribute>()?.StateMachineType
                        ?? throw new MissingMethodException(NemoType + "." + name + " isn't a coroutine any more (a Surfaced version this part doesn't know)");
                    var m = new Machine
                    {
                        Effect = name,
                        State = AccessTools.Field(type, "<>1__state"),
                        Player = AccessTools.Field(type, "playerModified"),
                        Fish = AccessTools.Field(type, "<>4__this"),
                    };
                    if (m.State == null || m.Player == null || m.Fish == null || m.Player.FieldType != typeof(PlayerControllerB))
                        throw new MissingFieldException(NemoType + "." + name + ": its coroutine doesn't keep the player and the fish as expected (a Surfaced version this part doesn't know)");
                    machines[type] = m;
                    moveNexts.Add(AccessTools.Method(type, "MoveNext") ?? throw new MissingMethodException(type.Name + ".MoveNext"));
                }
                var onDisable = AccessTools.Method(nemo, "OnDisable") ?? throw new MissingMethodException(NemoType + ".OnDisable (a Surfaced version this part doesn't know)");
                var revive = AccessTools.Method(typeof(StartOfRound), nameof(StartOfRound.ReviveDeadPlayers)) ?? throw new MissingMethodException("StartOfRound.ReviveDeadPlayers");

                foreach (var moveNext in moveNexts)
                    harmony.Patch(moveNext, prefix: new HarmonyMethod(typeof(Safety), nameof(StepPrefix)), postfix: new HarmonyMethod(typeof(Safety), nameof(StepPostfix)));
                harmony.Patch(onDisable, prefix: new HarmonyMethod(typeof(Safety), nameof(OnDisablePrefix)));
                harmony.Patch(revive, postfix: new HarmonyMethod(typeof(Safety), nameof(RevivePostfix)));
                Done = "Its clean-up when a fish goes away now takes back every effect for every player, the death boost included.";
                Plugin.Log.LogInfo($"Patched {Effects.Length} clownfish effect coroutines, {NemoType}.OnDisable and StartOfRound.ReviveDeadPlayers: clownfish effects can no longer stay for good.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"The Surfaced clownfish part couldn't be set up, so it's off. Surfaced works as before: {e}");
                Off = "It's OFF, because it couldn't be set up (see the log). Surfaced works as before.";
                Done = null;
                try { harmony.UnpatchSelf(); } catch (Exception e2) { Plugin.Log.LogError($"Its patches couldn't be taken out again: {e2}"); }
            }
        }

        static void StepPrefix(object __instance, out Snap __state)
        {
            __state = default;
            try
            {
                if (!machines.TryGetValue(__instance.GetType(), out var m)) return;
                if ((int)m.State.GetValue(__instance) != 0) return;
                var p = m.Player.GetValue(__instance) as PlayerControllerB;
                if (p == null) return;
                __state = new Snap { First = true, Player = p, Speed = p.movementSpeed, Jump = p.jumpForce, Grab = p.grabDistance, Look = p.disableLookInput, Move = p.disableMoveInput };
            }
            catch (Exception e) { Plugin.Log.LogError($"Reading a clownfish effect went wrong (the effect itself still runs): {e}"); }
        }

        static void StepPostfix(object __instance, bool __result, Snap __state)
        {
            try
            {
                if (!machines.TryGetValue(__instance.GetType(), out var m)) return;
                if (!__result) { Open.RemoveAll(x => ReferenceEquals(x.Coroutine, __instance)); return; }   // its last step ran: it took its change back itself
                if (!__state.First) return;
                var p = __state.Player;
                if (p == null) return;
                var entry = new Entry
                {
                    Coroutine = (IEnumerator)__instance,
                    Fish = m.Fish.GetValue(__instance) as MonoBehaviour,
                    Player = p,
                    Effect = m.Effect,
                    Speed = p.movementSpeed - __state.Speed,
                    Jump = p.jumpForce - __state.Jump,
                    Grab = p.grabDistance - __state.Grab,
                    Look = p.disableLookInput && !__state.Look,
                    Move = p.disableMoveInput && !__state.Move,
                };
                if (entry.Speed == 0f && entry.Jump == 0f && entry.Grab == 0f && !entry.Look && !entry.Move) return;
                Open.Add(entry);
            }
            catch (Exception e) { Plugin.Log.LogError($"Writing down a clownfish effect went wrong (the effect itself still runs): {e}"); }
        }

        /// <summary>Replaces NemoAI.OnDisable: takes back what this fish's effects still hold, for every player, then clears the fish's lists.
        /// If anything goes wrong, the original runs instead.</summary>
        static bool OnDisablePrefix(MonoBehaviour __instance)
        {
            try
            {
                foreach (var entry in Open.Where(x => ReferenceEquals(x.Fish, __instance)).ToList())
                    TakeBack(entry, "its clownfish went away before the effect ended");
                ClearFishLists(__instance);
                return false;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Cleaning up after a clownfish went wrong; Surfaced's own clean-up runs instead: {e}");
                return true;
            }
        }

        static void RevivePostfix(StartOfRound __instance)
        {
            try
            {
                if (Open.Count == 0) return;
                if (__instance == null || !(__instance.shipIsLeaving || __instance.inShipPhase)) return;   // only at the end of a round, when every effect has ended on its own
                foreach (var entry in Open.ToList()) TakeBack(entry, "it was still on at the end of the round");
            }
            catch (Exception e) { Plugin.Log.LogError($"Taking back clownfish effects at the end of the round went wrong: {e}"); }
        }

        static void TakeBack(Entry entry, string why)
        {
            Open.Remove(entry);
            try { if (entry.Fish != null) entry.Fish.StopCoroutine(entry.Coroutine); } catch { }   // so its own last step can't take it back a second time
            var p = entry.Player;
            if (p == null) return;
            p.movementSpeed -= entry.Speed;
            p.jumpForce -= entry.Jump;
            p.grabDistance -= entry.Grab;
            if (entry.Look) p.disableLookInput = false;
            if (entry.Move) p.disableMoveInput = false;
            Plugin.Log.LogInfo($"Took back clownfish {entry.Effect} from {p.playerUsername} ({why}): speed {-entry.Speed:+0.##;-0.##;0}, jump {-entry.Jump:+0.##;-0.##;0}, reach {-entry.Grab:+0.##;-0.##;0}{(entry.Look ? ", can look again" : "")}{(entry.Move ? ", can move again" : "")}");
        }

        /// <summary>What the original OnDisable meant to do to the fish's own records: every player marked as not under an effect, and the
        /// effect lists empty. Fields are looked up by name; any that are missing are skipped.</summary>
        static void ClearFishLists(MonoBehaviour fish)
        {
            var t = fish.GetType();
            foreach (var name in new[] { "clownfishNegativeEffects", "clownfishPositiveEffects" })
                if (AccessTools.Field(t, name)?.GetValue(fish) is IDictionary d)
                    foreach (var v in d.Values) (v as IList)?.Clear();
            if (AccessTools.Field(t, "clownfishPlayerData")?.GetValue(fish) is Dictionary<PlayerControllerB, bool> data)
                foreach (var key in data.Keys.ToList()) data[key] = false;
            (AccessTools.Field(t, "playerNoFallDamageList")?.GetValue(fish) as IList)?.Clear();
        }
    }
}
