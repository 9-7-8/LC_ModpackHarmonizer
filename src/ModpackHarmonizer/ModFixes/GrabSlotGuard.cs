using System;
using System.Collections;
using System.Diagnostics;
using System.Linq;
using GameNetcodeStuff;
using HarmonyLib;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Queue section 2, "Inventory slots out of step between players" (2026-12-23 play night, D33): IndexOutOfRangeException in
    /// PlayerControllerB.SwitchToItemSlot from GrabObjectClientRpc, on the host and a guest, each time another player picked something up.
    /// v81: GrabObjectClientRpc runs on every game and does SwitchToItemSlot(FirstEmptyItemSlot(item), item). On a game whose copy of that
    /// player has every slot full (that player's own game had room, or it wouldn't have let them grab), FirstEmptyItemSlot gives -1, and
    /// SwitchToItemSlot's first line reads HUDManager.itemSlotIconFrames[-1]. The same line throws for a slot past this game's hotbar
    /// (another player with more slots than this game gives them: ReservedItemSlotCore's slots out of step, as when its "Failed to find
    /// client with id" leaves a player's slots unexpanded on one game). The exception ends GrabObjectClientRpc there: on that game the item
    /// is never marked held, so it hangs where it was and the slots drift further apart.
    /// The fix: a prefix (first) on SwitchToItemSlot. Only when the slot doesn't exist on this game, it logs why (the player, every slot as
    /// this game sees it, the hotbar size, whether ReservedItemSlotCore knows the player, the caller). For a grab by another player (an item
    /// to put in), it puts it in a slot this game has instead: their selected slot, else the first empty one, else slot 0. That changes
    /// only this game's copy of their inventory; their own game and the item's owner are untouched. Any other call runs as before.</summary>
    internal class GrabSlotGuard : ModFix
    {
        internal override string Title => "Grab slot guard";
        internal override string Id => "grabslotguard";
        internal override string ModGuid => null;
        internal override string ModName => "the game's item grab";
        internal override string Description => "When another player picks something up and your game's copy of their inventory has no room or fewer slots than theirs (their slots out of step between games), the game threw an error and on your game the item stayed where it was. With this on, the item goes into a slot your game has, and the log says why the slots were out of step. Off: as before.";
        internal override string MenuText => "When your game's copy of another player's inventory is out of step with theirs, their pick-up still goes into a slot (and the log says why)."
            + (Fix.mended > 0 ? $" Grabs put in another slot: {Fix.mended} this session." : "");

        int mended, told;

        protected override void Apply(Harmony harmony)
        {
            var sw = AccessTools.DeclaredMethod(typeof(PlayerControllerB), "SwitchToItemSlot", new[] { typeof(int), typeof(GrabbableObject) })
                ?? throw new MissingMethodException("PlayerControllerB", "SwitchToItemSlot(int, GrabbableObject)");
            harmony.Patch(sw, prefix: new HarmonyMethod(typeof(GrabSlotGuard), nameof(Prefix)) { priority = Priority.First });
            Log.LogInfo("Patched PlayerControllerB.SwitchToItemSlot: a slot this game doesn't have is explained in the log, and another player's grab goes into a slot it has.");
        }

        static void Prefix(PlayerControllerB __instance, ref int slot, GrabbableObject fillSlotWithItem)
        {
            try
            {
                if (Fix.Off != null || __instance == null || slot == 50) return;
                var slots = __instance.ItemSlots;
                int count = slots?.Length ?? 0;
                int hud = HUDManager.Instance?.itemSlotIconFrames?.Length ?? 0;
                int usable = Math.Min(count, hud);
                if (slot >= 0 && slot < usable) return;

                string why = slot < 0 || slot >= count
                    ? (slot == -1 && fillSlotWithItem != null
                        ? $"this game's copy of {Who(__instance)} has every slot full, though their own game had room for {ItemName(fillSlotWithItem)}"
                        : $"this game's copy of {Who(__instance)} has no slot {slot} (slots 0 to {count - 1})")
                    : $"{Who(__instance)} has {count} slots on this game but this game's hotbar has {hud}";
                string reserved = ReservedInfo(__instance);
                bool mend = fillSlotWithItem != null && !__instance.IsOwner && usable > 0;
                int to = -1;
                if (mend)
                {
                    int cur = __instance.currentItemSlot;
                    to = cur >= 0 && cur < usable ? cur : Array.FindIndex(slots, 0, usable, s => s == null);
                    if (to < 0) to = 0;
                }
                if (Fix.told++ < 30)
                {
                    string list = count == 0 ? "none" : string.Join(", ", Enumerable.Range(0, count).Select(i => $"{i}: {(slots[i] == null ? "empty" : ItemName(slots[i]))}"));
                    string done = mend
                        ? $"{ItemName(fillSlotWithItem)} goes into slot {to} on this game instead" + (slots[to] != null ? $" (this game still had {ItemName(slots[to])} there: an item their own game no longer has in that slot)" : "")
                        : "the game's method runs as before";
                    Fix.Log.LogWarning($"SwitchToItemSlot({slot}) for {Who(__instance)}: slots out of step between games: {why}. Their slots here: [{list}]; selected {__instance.currentItemSlot}; {reserved}. Called by {Caller()}. {done}.");
                }
                if (mend) { slot = to; Fix.mended++; }
            }
            catch (Exception e) { Fix.Log.LogError($"Checking a slot to switch to went wrong; the game's method runs as it is: {e}"); }
        }

        static string Who(PlayerControllerB p) => string.IsNullOrEmpty(p.playerUsername) ? $"player #{p.playerClientId}" : $"{p.playerUsername} (#{p.playerClientId})";

        static string ItemName(GrabbableObject g) => g == null ? "nothing" : g.itemProperties?.itemName ?? g.name;

        /// <summary>Whether ReservedItemSlotCore (if installed) has this player in its list, and how many slots it gives the local player.</summary>
        static string ReservedInfo(PlayerControllerB p)
        {
            try
            {
                var t = TypeFinder.Find("ReservedItemSlotCore.Data.ReservedPlayerData");
                if (t == null) return "ReservedItemSlotCore isn't installed";
                if (!(AccessTools.Field(t, "allPlayerData")?.GetValue(null) is IDictionary all)) return "ReservedItemSlotCore's player list wasn't found";
                var local = StartOfRound.Instance?.localPlayerController;
                return $"ReservedItemSlotCore {(all.Contains(p) ? "knows" : "does NOT know")} this player (it knows {all.Count}); your own slots: {local?.ItemSlots?.Length ?? 0}";
            }
            catch (Exception e) { return "ReservedItemSlotCore couldn't be read (" + e.GetType().Name + ")"; }
        }

        /// <summary>The first method on the call stack that isn't the game's player code, Harmony's or ours.</summary>
        static string Caller()
        {
            try
            {
                foreach (var frame in new StackTrace(2, false).GetFrames() ?? Array.Empty<StackFrame>())
                {
                    var m = frame.GetMethod();
                    var t = m?.DeclaringType;
                    if (t == null || t.Assembly == typeof(GrabSlotGuard).Assembly) continue;
                    var asm = t.Assembly.GetName().Name;
                    if (asm.StartsWith("0Harmony") || asm.StartsWith("MonoMod") || asm == "mscorlib" || asm == "System" || asm.StartsWith("Unity.Netcode")) continue;
                    return $"{t.FullName}.{m.Name} ({asm})";
                }
            }
            catch { /* the stack can't be read: the caller is only named for the log */ }
            return "an unknown caller";
        }

        static GrabSlotGuard Fix => (GrabSlotGuard)Array.Find(All, f => f is GrabSlotGuard);
    }
}
