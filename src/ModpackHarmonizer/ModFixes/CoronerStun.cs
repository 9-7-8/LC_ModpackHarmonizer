using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using BepInEx.Bootstrap;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Coroner's stun grenade death cause (2026-12-18, live play: once, caught by Coroner). Coroner 2.4.2's
    /// StunGrenadeItemStunExplosionPatch.Prefix reads __instance.playerHeldBy, but the game's StunGrenadeItem.StunExplosion is a static
    /// method (v81: StunExplosion(Vector3, bool, float, float, float, bool isHeldItem, PlayerControllerB playerHeldBy, ...)), so __instance is
    /// always null: every stun grenade explosion throws a NullReferenceException there (Coroner catches and logs it), and Coroner never
    /// learns who held it, so a player killed by a stun grenade in their hand never gets Coroner's "stun grenade" cause of death.
    /// The fix: a first-priority prefix on StunExplosion notes its playerHeldBy argument for the length of the call, and a transpiler on
    /// Coroner's prefix swaps its one read of __instance.playerHeldBy for that player (the same player the game passes in). A thrown grenade
    /// has no holder: Coroner then logs its own "PlayerController was null" warning, as it does for anything it can't tie to a player.</summary>
    internal class CoronerStun : ModFix
    {
        internal override string Title => "Coroner stun grenades";
        internal override string Id => "coronerstun";
        internal override string ModGuid => "com.elitemastereric.coroner";
        internal override string ModName => "Coroner";
        internal override string Description => "Coroner 2.4.2's stun grenade check throws an error at every stun grenade explosion (it looks for an item where the game passes none), so a player killed by a stun grenade they held never got Coroner's stun grenade cause of death. With this on, Coroner gets the player holding the grenade from the game's own explosion call. Off: as before.";
        internal override string MenuText => "Coroner's stun grenade check gets the player who held the grenade from the game's explosion call, so it no longer throws an error at every stun grenade explosion and can name a stun grenade death.";

        [ThreadStatic] static PlayerControllerB heldBy;
        static int found;

        protected override void Apply(Harmony harmony)
        {
            var asm = Chainloader.PluginInfos[ModGuid].Instance?.GetType().Assembly ?? throw new TypeLoadException("Coroner's plugin isn't loaded");
            var patch = asm.GetType("Coroner.Patch.StunGrenadeItemStunExplosionPatch") ?? throw new TypeLoadException("Coroner.Patch.StunGrenadeItemStunExplosionPatch wasn't found");
            var coronerPrefix = AccessTools.DeclaredMethod(patch, "Prefix") ?? throw new MissingMethodException("Coroner.Patch.StunGrenadeItemStunExplosionPatch", "Prefix");
            var explosion = AccessTools.DeclaredMethod(typeof(StunGrenadeItem), nameof(StunGrenadeItem.StunExplosion))
                ?? throw new MissingMethodException("StunGrenadeItem", "StunExplosion");
            if (!explosion.IsStatic) throw new InvalidOperationException("StunGrenadeItem.StunExplosion isn't static in this game version; Coroner's own code may work here, so nothing is changed");
            if (Array.FindIndex(explosion.GetParameters(), p => p.Name == "playerHeldBy" && p.ParameterType == typeof(PlayerControllerB)) < 0)
                throw new MissingMemberException("StunGrenadeItem.StunExplosion has no playerHeldBy parameter");
            harmony.Patch(coronerPrefix, transpiler: new HarmonyMethod(typeof(CoronerStun), nameof(Transpiler)));
            if (found != 1) throw new InvalidOperationException($"expected one read of playerHeldBy in Coroner's stun grenade prefix, found {found}");
            harmony.Patch(explosion, prefix: new HarmonyMethod(typeof(CoronerStun), nameof(Note)) { priority = Priority.First },
                finalizer: new HarmonyMethod(typeof(CoronerStun), nameof(Forget)));
            Log.LogInfo("Patched Coroner's stun grenade prefix: it gets the holder from StunGrenadeItem.StunExplosion's playerHeldBy argument.");
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var field = AccessTools.Field(typeof(GrabbableObject), nameof(GrabbableObject.playerHeldBy));
            var holder = AccessTools.Method(typeof(CoronerStun), nameof(Holder));
            found = 0;
            foreach (var ins in instructions)
            {
                if (ins.opcode == OpCodes.Ldfld && Equals(ins.operand, field))
                {
                    found++;
                    ins.opcode = OpCodes.Call; ins.operand = holder;   // in place: keeps its labels and exception blocks
                    yield return ins;
                    continue;
                }
                yield return ins;
            }
        }

        /// <summary>Takes the place of Coroner's `__instance.playerHeldBy` (the item, or null).</summary>
        static PlayerControllerB Holder(GrabbableObject item)
        {
            if (item != null) return item.playerHeldBy;
            return Fix.Off == null ? heldBy : throw new NullReferenceException("Coroner's stun grenade prefix has no item (StunExplosion is static)");
        }

        static void Note(PlayerControllerB playerHeldBy) => heldBy = playerHeldBy;
        static Exception Forget(Exception __exception) { heldBy = null; return __exception; }

        static CoronerStun Fix => (CoronerStun)Array.Find(All, f => f is CoronerStun);
    }
}
