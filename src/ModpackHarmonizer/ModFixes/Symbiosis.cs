using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Symbiosis 1.0.8 (NiceHairs): two of its calls go to HoarderBugAI methods that are private in v81
    /// (DropItemAndCallDropRPC and DropItem), so the game refuses them with a MethodAccessException:
    /// - Mod_HoarderBug.PostKillEnemy (its "Item Death Drop" setting, on by default) runs inside EnemyAI.KillEnemy whenever a hoarding bug
    ///   holding an item dies. The exception also stops the rest of HoarderBugAI.KillEnemy, so the dead bug keeps the item in its mandibles
    ///   (nobody can pick it up) and its own drop, stop and sound reset never run. FairAI's turrets and mines kill hoarding bugs often, so
    ///   with both mods it happens every few bugs (found in the queue 5bk test, 2026-12-05).
    /// - Mod_ExtensionLadder.PreItemActivate (a bug "using" a held extension ladder drops it) throws the same way.
    /// The fix: a transpiler on each of those two methods that sends the call through a helper here, which calls the same private method
    /// by reflection. What Symbiosis does is unchanged; it just runs again on v81.
    /// Once the ladder drops, the game's ExtensionLadderItem.ItemActivate goes on to extend it and then calls playerHeldBy.DiscardHeldObject()
    /// with no player holding it: a NullReferenceException every time a bug uses a ladder (Symbiosis' own logic, seen in the 2026-12-05
    /// rerun). A third transpiler, on ExtensionLadderItem.ItemActivate, skips only that call when no player holds the ladder; with a player
    /// holding it (the only way vanilla gets there) it runs as before. Only applied when Symbiosis is installed.</summary>
    internal class Symbiosis : ModFix
    {
        internal override string Title => "Symbiosis";
        internal override string Id => "symbiosis";
        internal override string ModGuid => "niceh.Symbiosis";
        internal override string ModName => "Symbiosis";
        internal override string Description => "Symbiosis (NiceHairs): on v81 the game refuses two of its calls, so a hoarding bug that died holding an item kept it in its mandibles where nobody could take it (with an error each time), and a bug using an extension ladder threw an error instead of dropping it. With this on, both work as Symbiosis means them to.";
        internal override string MenuText => "Symbiosis: dead hoarding bugs drop what they hold again, and bugs drop and set up extension ladders they use, instead of an error each time.";

        static MethodInfo dropAndSend, drop, discard;
        static int changed;

        protected override void Apply(Harmony harmony)
        {
            dropAndSend = Method(typeof(HoarderBugAI), "DropItemAndCallDropRPC", new[] { typeof(NetworkObject), typeof(bool) });
            drop = Method(typeof(HoarderBugAI), "DropItem", new[] { typeof(NetworkObject), typeof(Vector3), typeof(bool) });
            var kill = Method(ModType("Symbiosis.ModBehaviours.Mod_HoarderBug"), "PostKillEnemy");
            var ladder = Method(ModType("Symbiosis.ModBehaviours.Mod_ExtensionLadder"), "PreItemActivate");
            changed = 0;
            harmony.Patch(kill, transpiler: new HarmonyMethod(typeof(Symbiosis), nameof(Transpiler)));
            if (changed != 1) throw new InvalidOperationException($"expected one DropItemAndCallDropRPC call in Mod_HoarderBug.PostKillEnemy, changed {changed} (another Symbiosis version?)");
            changed = 0;
            harmony.Patch(ladder, transpiler: new HarmonyMethod(typeof(Symbiosis), nameof(Transpiler)));
            if (changed != 1) throw new InvalidOperationException($"expected one DropItem call in Mod_ExtensionLadder.PreItemActivate, changed {changed} (another Symbiosis version?)");
            discard = Method(typeof(GameNetcodeStuff.PlayerControllerB), "DiscardHeldObject", new[] { typeof(bool), typeof(NetworkObject), typeof(Vector3), typeof(bool) });
            changed = 0;
            harmony.Patch(Method(typeof(ExtensionLadderItem), "ItemActivate"), transpiler: new HarmonyMethod(typeof(Symbiosis), nameof(LadderTranspiler)));
            if (changed != 1) throw new InvalidOperationException($"expected one DiscardHeldObject call in ExtensionLadderItem.ItemActivate, changed {changed}");
            Log.LogInfo("Patched Symbiosis' Mod_HoarderBug.PostKillEnemy and Mod_ExtensionLadder.PreItemActivate (their HoarderBugAI drop calls work on v81), and ExtensionLadderItem.ItemActivate (no discard without a player holding it).");
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            foreach (var ins in code)
            {
                if ((ins.opcode == OpCodes.Call || ins.opcode == OpCodes.Callvirt) && ins.operand is MethodInfo m)
                {
                    if (m == dropAndSend) { ins.opcode = OpCodes.Call; ins.operand = AccessTools.Method(typeof(Symbiosis), nameof(DropAndSend)); changed++; }
                    else if (m == drop) { ins.opcode = OpCodes.Call; ins.operand = AccessTools.Method(typeof(Symbiosis), nameof(Drop)); changed++; }
                }
                yield return ins;
            }
        }

        static IEnumerable<CodeInstruction> LadderTranspiler(IEnumerable<CodeInstruction> code)
        {
            foreach (var ins in code)
            {
                if ((ins.opcode == OpCodes.Call || ins.opcode == OpCodes.Callvirt) && ins.operand is MethodInfo m && m == discard)
                { ins.opcode = OpCodes.Call; ins.operand = AccessTools.Method(typeof(Symbiosis), nameof(DiscardIfHeld)); changed++; }
                yield return ins;
            }
        }

        /// <summary>The ladder's DiscardHeldObject call, skipped when no player holds it (a hoarding bug used it through Symbiosis).</summary>
        static void DiscardIfHeld(GameNetcodeStuff.PlayerControllerB player, bool placeObject, NetworkObject parentObjectTo, Vector3 placePosition, bool matchRotationOfParent)
        {
            if (player != null) player.DiscardHeldObject(placeObject, parentObjectTo, placePosition, matchRotationOfParent);
        }

        static void DropAndSend(HoarderBugAI bug, NetworkObject item, bool droppedInNest) => Call(dropAndSend, bug, item, droppedInNest);

        static void Drop(HoarderBugAI bug, NetworkObject item, Vector3 targetFloorPosition, bool droppingInNest) => Call(drop, bug, item, targetFloorPosition, droppingInNest);

        /// <summary>Calls the game's method and lets its own exceptions through unwrapped, as the direct call would.</summary>
        static void Call(MethodInfo m, HoarderBugAI bug, params object[] args)
        {
            try { m.Invoke(bug, args); }
            catch (TargetInvocationException e) when (e.InnerException != null) { System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw(); }
        }
    }
}
