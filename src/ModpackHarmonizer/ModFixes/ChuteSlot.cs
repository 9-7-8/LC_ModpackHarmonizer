using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using GameNetcodeStuff;
using HarmonyLib;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>ShipInventoryUpdated 2.0.10 (LethalCompanyModding). Queue 5fe, her words (2026-12-06): "We need to be able to use the
    /// chute". Code read (its source, Scripts/ChuteStore.cs): StoreHeldItem(player) stores player.currentlyHeldObjectServer, then calls
    /// player.DestroyItemInSlotAndSync(player.currentItemSlot): it trusts that the slot the player has selected is the one the held item
    /// is in. v81 added the belt slot (PlayerControllerB.ItemOnlySlot, slot number 50: a tool you pick up goes there first) and other
    /// mods add slots (ReservedItemSlotCore) or change what's selected (LethalHands' empty hands), so the selected slot and the held
    /// item can disagree; then the chute destroys the wrong item, or an empty or out-of-range slot.
    /// The fix: a transpiler on ChuteStore.StoreHeldItem swaps that one DestroyItemInSlotAndSync call for <see cref="Destroy"/>, which
    /// destroys the slot the stored item is really in (50 for the belt, else its place in ItemSlots). If the item is in no slot at all,
    /// it destroys nothing and logs a warning (the item stays in the player's hands as well as in the ship's inventory, rather than
    /// another item being lost). Nothing else in the chute changes.</summary>
    internal class ChuteSlot : ModFix
    {
        internal override string Title => "ShipInventory chute";
        internal override string Id => "chuteslot";
        internal override string ModGuid => ShipInventoryGuid;
        internal const string ShipInventoryGuid = "org.lethalcompanymodding.shipinventoryupdated";
        internal override string ModName => "ShipInventoryUpdated";
        internal override string Description => "ShipInventoryUpdated's chute removed the item in the slot you had selected, not the item it stored. With the v81 belt slot or mods that add or change slots (ReservedItemSlotCore, LethalHands), those can differ, so the chute could remove the wrong item or an empty slot (a multiplayer crash on 2026-12-06). With this on, the chute removes the slot the stored item is really in.";
        internal override string MenuText => "ShipInventoryUpdated: the chute removes the item it stored from the slot it's really in (the belt slot included), never another slot."
            + (Fix.moved > 0 ? $" Slot corrected {Fix.moved} time(s) this session." : "");

        int moved, told;
        static MethodInfo original;

        protected override void Apply(Harmony harmony)
        {
            var chute = ModType("ShipInventoryUpdated.Scripts.ChuteStore");
            var store = AccessTools.DeclaredMethod(chute, "StoreHeldItem", new[] { typeof(PlayerControllerB) }) ?? throw new MissingMethodException(chute.FullName, "StoreHeldItem(PlayerControllerB)");
            original = AccessTools.DeclaredMethod(typeof(PlayerControllerB), nameof(PlayerControllerB.DestroyItemInSlotAndSync), new[] { typeof(int) }) ?? throw new MissingMethodException("PlayerControllerB", "DestroyItemInSlotAndSync(int)");
            harmony.Patch(store, transpiler: new HarmonyMethod(typeof(ChuteSlot), nameof(Transpiler)));
            if (replaced != 1) throw new InvalidOperationException($"StoreHeldItem calls DestroyItemInSlotAndSync {replaced} times, not once: a different version");
            Log.LogInfo("Patched ShipInventoryUpdated's ChuteStore.StoreHeldItem: the chute removes the slot the stored item is in.");
        }

        static int replaced;

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            replaced = 0;
            var mine = AccessTools.Method(typeof(ChuteSlot), nameof(Destroy));
            foreach (var ins in instructions)
            {
                if ((ins.opcode == OpCodes.Callvirt || ins.opcode == OpCodes.Call) && ins.operand is MethodInfo m && m == original)
                {
                    replaced++;
                    ins.opcode = OpCodes.Call;   // same instruction, so its labels and blocks stay
                    ins.operand = mine;
                }
                yield return ins;
            }
        }

        /// <summary>The slot number the item is in: 50 for the belt (ItemOnlySlot), its index in ItemSlots, or -1.</summary>
        internal static int SlotOf(PlayerControllerB player, GrabbableObject item)
        {
            if (player == null || item == null) return -1;
            if (player.ItemOnlySlot == item) return 50;
            return player.ItemSlots == null ? -1 : Array.IndexOf(player.ItemSlots, item);
        }

        /// <summary>Stands in for player.DestroyItemInSlotAndSync(slot) in StoreHeldItem.</summary>
        static void Destroy(PlayerControllerB player, int slot)
        {
            int real = slot;
            try
            {
                var item = player.currentlyHeldObjectServer;
                real = SlotOf(player, item);
                if (real < 0)
                {
                    if (Fix.told++ < 20) Fix.Log.LogWarning($"The chute stored {item?.itemProperties?.itemName ?? "an item"}, but it isn't in any of {player.playerUsername}'s slots (selected slot {slot}); nothing is removed, so no other item is lost.");
                    return;
                }
                if (real != slot && Fix.moved++ < 20) Fix.Log.LogInfo($"The chute stored {item.itemProperties?.itemName} from slot {real}, while slot {slot} was selected: removing slot {real}.");
            }
            catch (Exception e) { Fix.Log.LogError($"Finding the stored item's slot went wrong; removing the selected slot {slot} as ShipInventoryUpdated does: {e}"); real = slot; }
            player.DestroyItemInSlotAndSync(real);
        }

        static ChuteSlot Fix => (ChuteSlot)Array.Find(All, f => f is ChuteSlot);
    }
}
