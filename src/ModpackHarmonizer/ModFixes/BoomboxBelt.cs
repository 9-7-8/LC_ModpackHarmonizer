using System;
using GameNetcodeStuff;
using HarmonyLib;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Boombox Controller 1.2.7 (KoderTeh), a v81 break. Its prefix replaces the game's PlayerControllerB
    /// SetHoverTipAndCurrentInteractTrigger (BoomboxController.Vision.VisionManager), and to show "Inventory full!" it calls its own copy
    /// of the game's old FirstEmptyItemSlot, which starts with ItemSlots[currentItemSlot]. v81 added the belt slot: while a player holds
    /// the item on their belt, currentItemSlot is 50 and that read throws IndexOutOfRangeException every frame the player looks at an
    /// item (host log 2026-12-06: hundreds of them, right before a friend's game crashed), so the hover tip stops updating.
    /// The fix: a prefix on VisionManager.FirstEmptyItemSlot that gives the same answer without reading past the end: the selected slot
    /// if it's a normal slot and empty, else the first empty slot, else -1 (Boombox Controller then shows "Inventory full!" as before).</summary>
    internal class BoomboxBelt : ModFix
    {
        internal override string Title => "Boombox Controller belt slot";
        internal override string Id => "boomboxbelt";
        internal override string ModGuid => "KoderTech.BoomboxController";
        internal override string ModName => "Boombox Controller";
        internal override string Description => "Boombox Controller takes over the game's pick-up tip and still uses the pre-v81 slot check, which threw an error every frame while you held the item on your v81 belt slot and looked at an item. With this on, its check knows the belt slot, so no errors and the tip works.";
        internal override string MenuText => "Boombox Controller: holding the item on your belt slot no longer throws an error every frame when you look at an item.";

        protected override void Apply(Harmony harmony)
        {
            var vision = ModType("BoomboxController.Vision.VisionManager");
            var first = AccessTools.DeclaredMethod(vision, "FirstEmptyItemSlot", new[] { typeof(PlayerControllerB) }) ?? throw new MissingMethodException(vision.FullName, "FirstEmptyItemSlot(PlayerControllerB)");
            if (first.ReturnType != typeof(int)) throw new MissingMethodException(vision.FullName, "int FirstEmptyItemSlot(PlayerControllerB)");
            harmony.Patch(first, prefix: new HarmonyMethod(typeof(BoomboxBelt), nameof(Prefix)));
            Log.LogInfo("Patched Boombox Controller's VisionManager.FirstEmptyItemSlot: it knows the v81 belt slot.");
        }

        // FirstEmptyItemSlot is STATIC and its only parameter is named __instance. Harmony gives a prefix's __instance parameter the
        // object the method runs on, which for a static method is null; 0.1.13 used that name, saw null, let the original run, and the
        // error went on. The player is the first argument, so it's taken by position (__0).
        static bool Prefix(PlayerControllerB __0, ref int __result)
        {
            try
            {
                if (Fix == null || Fix.Off != null) return true;
                __result = -1;
                var slots = __0 != null ? __0.ItemSlots : null;
                if (slots == null) return false;
                int current = __0.currentItemSlot;
                if (current >= 0 && current < slots.Length && slots[current] == null) __result = current;
                else for (int i = 0; i < slots.Length; i++) if (slots[i] == null) { __result = i; break; }
                return false;
            }
            catch (Exception e) { Fix?.Log.LogError($"Boombox Controller's slot check went wrong; its own runs: {e}"); return true; }
        }

        static BoomboxBelt Fix => (BoomboxBelt)Array.Find(All, f => f is BoomboxBelt);
    }
}
