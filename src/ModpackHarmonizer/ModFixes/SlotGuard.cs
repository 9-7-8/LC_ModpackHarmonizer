using System;
using System.Diagnostics;
using GameNetcodeStuff;
using HarmonyLib;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>A guard against any mod (queue 5fe, 2026-12-06: a friend's game crashed right after the host stored an item through
    /// ShipInventoryUpdated's chute). PlayerControllerB.DestroyItemInSlot(itemSlot) (v81) takes `itemSlot == 50 ? ItemOnlySlot :
    /// ItemSlots[itemSlot]` and, on the host, despawns it; DestroyItemInSlotAndSync runs it on the owner and sends the same number to
    /// every other game through DestroyItemInSlotServerRpc/ClientRpc. The game itself only calls it with a slot that holds an item.
    /// A mod that passes a slot that doesn't exist (not 50 and outside ItemSlots) makes it throw IndexOutOfRangeException on every
    /// game the message reaches. The fix: prefixes (first) on DestroyItemInSlotAndSync (so no message is sent) and DestroyItemInSlot
    /// that skip the call, with a warning naming the mod that called it, when the slot doesn't exist. The game's method throws on its
    /// first line for such a slot, so skipping it changes nothing else. Any other call (an empty slot included) runs as before.</summary>
    internal class SlotGuard : ModFix
    {
        internal override string Title => "Item slot guard";
        internal override string Id => "slotguard";
        internal override string ModGuid => null;
        internal override string ModName => "other mods";
        internal override string Description => "When a mod asks the game to remove an item from a slot that doesn't exist, the game threw an error on every player's game. With this on, that request is skipped (and not sent to the other players) with a warning naming the mod; every other request works as before. The game's own code never makes such a request.";
        internal override string MenuText => "Requests from mods to remove an item from a slot that doesn't exist are skipped (warning in the log)."
            + (Fix.skipped > 0 ? $" Skipped {Fix.skipped} this session." : "");

        int skipped;

        protected override void Apply(Harmony harmony)
        {
            var sync = AccessTools.DeclaredMethod(typeof(PlayerControllerB), nameof(PlayerControllerB.DestroyItemInSlotAndSync), new[] { typeof(int) }) ?? throw new MissingMethodException("PlayerControllerB", "DestroyItemInSlotAndSync(int)");
            var destroy = AccessTools.DeclaredMethod(typeof(PlayerControllerB), nameof(PlayerControllerB.DestroyItemInSlot), new[] { typeof(int) }) ?? throw new MissingMethodException("PlayerControllerB", "DestroyItemInSlot(int)");
            harmony.Patch(sync, prefix: new HarmonyMethod(typeof(SlotGuard), nameof(SyncPrefix)) { priority = Priority.First });
            harmony.Patch(destroy, prefix: new HarmonyMethod(typeof(SlotGuard), nameof(DestroyPrefix)) { priority = Priority.First });
            Log.LogInfo("Patched PlayerControllerB.DestroyItemInSlotAndSync and DestroyItemInSlot: a slot that doesn't exist is skipped.");
        }

        static bool SyncPrefix(PlayerControllerB __instance, int itemSlot) => Check(__instance, itemSlot, "DestroyItemInSlotAndSync");
        static bool DestroyPrefix(PlayerControllerB __instance, int itemSlot) => Check(__instance, itemSlot, "DestroyItemInSlot");

        /// <summary>True (run the game's method) unless the slot is wrong.</summary>
        static bool Check(PlayerControllerB player, int itemSlot, string method)
        {
            try
            {
                if (Fix.Off != null || player == null) return true;
                string wrong = null;
                // only a slot that doesn't exist: the game's method then throws on its first line, before changing anything, so skipping
                // it changes nothing else. An empty slot is left to the game (it clears the held state before it fails, on the host only).
                if (itemSlot != 50 && (player.ItemSlots == null || itemSlot < 0 || itemSlot >= player.ItemSlots.Length))
                    wrong = $"there's no slot {itemSlot} (slots 0 to {(player.ItemSlots?.Length ?? 0) - 1}, and 50 for the belt)";
                if (wrong == null) return true;
                if (Fix.skipped++ < 30) Fix.Log.LogWarning($"{method}({itemSlot}) for {player.playerUsername} skipped: {wrong}. Called by {Caller()}.");
                return false;
            }
            catch (Exception e) { Fix.Log.LogError($"Checking a slot to remove went wrong; the game's method runs as it is: {e}"); return true; }
        }

        /// <summary>The first method on the call stack that isn't the game's player code, Harmony's or ours: the mod that asked.</summary>
        static string Caller()
        {
            try
            {
                foreach (var frame in new StackTrace(2, false).GetFrames() ?? Array.Empty<StackFrame>())
                {
                    var m = frame.GetMethod();
                    var t = m?.DeclaringType;
                    if (t == null || t == typeof(PlayerControllerB) || t.Assembly == typeof(SlotGuard).Assembly) continue;
                    var asm = t.Assembly.GetName().Name;
                    if (asm.StartsWith("0Harmony") || asm.StartsWith("MonoMod") || asm == "mscorlib" || asm == "System") continue;
                    return $"{t.FullName}.{m.Name} ({asm})";
                }
            }
            catch { /* the stack can't be read: the caller is only named for the log */ }
            return "an unknown caller (a network message from another player, or a patched method)";
        }

        static SlotGuard Fix => (SlotGuard)Array.Find(All, f => f is SlotGuard);
    }
}
