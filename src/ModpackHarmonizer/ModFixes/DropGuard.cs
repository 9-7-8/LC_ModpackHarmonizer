using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Item drop guard (2026-12-18, live play: ItemSCPs' SCP-207, see Scp207Drop). The game's GrabbableObject.DiscardItemOnClient
    /// calls the item's own DiscardItem() and then sends the drop to everyone (ClearControlTips, SyncBatteryServerRpc, DiscardItemRpc). An
    /// item mod whose DiscardItem override throws ends it there: the other players never see the item dropped, and the exception goes on up
    /// through PlayerControllerB.DiscardHeldObject (the holder's drop) or DropHeldItem / DropAllHeldItems / StartOfRound.OnPlayerDC (the host,
    /// when a player leaves holding it: the rest of their items and the rest of the disconnect are skipped).
    /// The fix: a transpiler on DiscardItemOnClient puts that one DiscardItem() call in its own try/catch. An exception is logged as an error,
    /// once per item type, with the full exception (so Blame Finder still names the mod), and the game's own drop sync after it still runs.
    /// Nothing changes while no item throws.</summary>
    internal class DropGuard : ModFix
    {
        internal override string Title => "Item drop guard";
        internal override string Id => "dropguard";
        internal override string ModGuid => null;
        internal override string ModName => "the game's item drop";
        internal override string Description => "When a mod's item throws an error as it is dropped, the game stops the drop halfway: the other players never see it dropped, and if a player leaves holding it, the host's handling of their leaving stops (the rest of their items, moving their body away). With this on, the item's error is still logged, and the game's drop finishes. Off: as before.";
        internal override string MenuText => "An item whose drop code throws an error still gets dropped for everyone (the error is still logged), and a player leaving with one is handled fully."
            + (Fix.caught > 0 ? $" Drops finished after an item's error: {Fix.caught} this session." : "");

        long caught;
        static int found;
        static readonly HashSet<string> told = new HashSet<string>();

        protected override void Apply(Harmony harmony)
        {
            var onClient = AccessTools.DeclaredMethod(typeof(GrabbableObject), nameof(GrabbableObject.DiscardItemOnClient), Type.EmptyTypes)
                ?? throw new MissingMethodException("GrabbableObject", "DiscardItemOnClient()");
            harmony.Patch(onClient, transpiler: new HarmonyMethod(typeof(DropGuard), nameof(Transpiler)));
            if (found != 1) throw new InvalidOperationException($"expected one DiscardItem() call in GrabbableObject.DiscardItemOnClient, found {found}");
            Log.LogInfo("Patched GrabbableObject.DiscardItemOnClient: an item's own DiscardItem error is logged and the drop still reaches everyone.");
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var discard = AccessTools.Method(typeof(GrabbableObject), nameof(GrabbableObject.DiscardItem), Type.EmptyTypes);
            var safe = AccessTools.Method(typeof(DropGuard), nameof(Discard));
            found = 0;
            foreach (var ins in instructions)
            {
                if ((ins.opcode == OpCodes.Callvirt || ins.opcode == OpCodes.Call) && Equals(ins.operand, discard))
                {
                    found++;
                    ins.opcode = OpCodes.Call; ins.operand = safe;   // in place: keeps its labels and exception blocks
                }
                yield return ins;
            }
        }

        static void Discard(GrabbableObject item)
        {
            if (Fix.Off != null) { item.DiscardItem(); return; }
            try { item.DiscardItem(); }
            catch (Exception e)
            {
                Fix.caught++;
                string kind = item != null ? item.GetType().FullName : "?";
                if (told.Add(kind))
                    Fix.Log.LogError($"{kind}.DiscardItem threw while \"{(item != null && item.itemProperties != null ? item.itemProperties.itemName : "?")}\" was dropped; the game's drop goes on so everyone sees it dropped: {e}");
                else Fix.Log.LogWarning($"{kind}.DiscardItem threw again ({e.GetType().Name}: {e.Message}); the drop goes on.");
            }
        }

        static DropGuard Fix => (DropGuard)Array.Find(All, f => f is DropGuard);
    }
}
