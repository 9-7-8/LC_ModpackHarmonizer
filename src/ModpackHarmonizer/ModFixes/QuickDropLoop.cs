using System;
using BepInEx.Bootstrap;
using GameNetcodeStuff;
using HarmonyLib;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Quick Drop froze the game for good (play night 2026-12-23: a guest's game stopped twice in fifteen minutes, both times
    /// with DropWatch's watchdog showing the main thread inside Quick Drop's prefix and never coming out). Quick Drop 1.0.1's
    /// quickDropItemsPatch is a prefix on PlayerControllerB.Discard_performed. That input callback runs on every player object in the
    /// game, not only the local one (the game's own body returns at once for anyone else), and the prefix runs before that check. For a
    /// player with empty hands it does <c>for (num = NextItemSlot(true); num != currentItemSlot; num = (num + 1) % ItemSlots.Length)</c>
    /// and stops at the first filled slot. When currentItemSlot is not one of 0..ItemSlots.Length-1, num never equals it, so with every
    /// slot empty the loop never ends. v81's belt slot is number 50, and a player's currentItemSlot stays 50 after the belt tool is
    /// dropped or used up; a slot number the local copy of another player doesn't have does the same. So any player pressing drop
    /// froze their own game whenever some other player, as their game saw them, was in that state.
    /// It also switched other players' slots on the local game only, and the local player's without telling anyone, which put held items
    /// out of step between games ("ThrowObjectClientRpc called for an object which is not the same as currentlyHeldObjectServer").
    /// The fix: a prefix (first) on Quick Drop's method that always skips it and does the same thing bounded: only for the local
    /// player, only when the game would go on to handle the drop key for them, one pass over the slots at most, and the switch is sent
    /// to the other players as the game's own belt key does (SwitchToSlotServerRpc). Off: Quick Drop runs as before.</summary>
    internal class QuickDropLoop : ModFix
    {
        internal const string QuickDropGuid = "Nases.QuickDrop";
        internal override string Title => "Quick Drop freeze";
        internal override string Id => "quickdrop";
        internal override string ModGuid => QuickDropGuid;
        internal override string ModName => "Quick Drop";
        internal override string Description => "Quick Drop 1.0.1 could freeze the game for good when you pressed drop: it also ran for the other players, and for one whose selected slot was the belt (or a slot your game doesn't have) with nothing in their slots its search never ended. It also changed other players' selected slots on your game only. With this on, Quick Drop's switch to your next item works as before but only for you, stops after one pass over your slots, and is sent to the other players. Off: Quick Drop runs as before.";
        internal override string MenuText => "Quick Drop's switch to your next item only runs for you, can't loop forever, and is sent to the other players."
            + (Fix.prevented > 0 ? $" Stopped {Fix.prevented} endless searches this session." : "");

        long prevented;

        protected override void Apply(Harmony harmony)
        {
            var asm = Chainloader.PluginInfos[ModGuid].Instance?.GetType().Assembly ?? throw new TypeLoadException("Quick Drop's plugin isn't loaded");
            var type = asm.GetType("QuickDrop.Patches.PlayerControllerBPatch") ?? throw new TypeLoadException("QuickDrop.Patches.PlayerControllerBPatch wasn't found");
            var patch = AccessTools.DeclaredMethod(type, "quickDropItemsPatch") ?? throw new MissingMethodException(type.FullName, "quickDropItemsPatch");
            var args = patch.GetParameters();
            if (args.Length == 0 || args[0].ParameterType != typeof(PlayerControllerB)) throw new MissingMethodException(type.FullName, "quickDropItemsPatch(PlayerControllerB, ...)");
            harmony.Patch(patch, prefix: new HarmonyMethod(typeof(QuickDropLoop), nameof(Prefix)) { priority = Priority.First });
            Log.LogInfo("Patched Quick Drop's quickDropItemsPatch: it runs for the local player only, one pass over the slots at most, and the switch is sent to the others.");
        }

        /// <summary>Always false (Quick Drop's own code never runs); does its job safely instead.</summary>
        static bool Prefix(object[] __args)
        {
            try
            {
                if (Fix.Off != null) return true;
                var player = __args != null && __args.Length > 0 ? __args[0] as PlayerControllerB : null;
                if (player == null) return false;
                var slots = player.ItemSlots;
                // the case that froze the game: count it, whoever it was for (rate-limited warning)
                if (!player.isHoldingObject && slots != null && (player.currentItemSlot < 0 || player.currentItemSlot >= slots.Length) && Array.TrueForAll(slots, s => s == null))
                    if (Fix.prevented++ < 20) Fix.Log.LogWarning($"Quick Drop would have frozen the game here: {player.playerUsername}'s selected slot is {player.currentItemSlot} (slots 0 to {slots.Length - 1}, 50 is the belt) and every slot is empty. Skipped.");
                // the game's own check at the top of Discard_performed: only the local player's drop key does anything
                if (!player.IsOwner || !player.isPlayerControlled || (player.IsServer && !player.isHostPlayerObject)) return false;
                if (player != StartOfRound.Instance?.localPlayerController) return false;
                if (player.isHoldingObject || slots == null || slots.Length == 0) return false;
                if (player.isTypingChat || player.inTerminalMenu || player.isPlayerDead || player.isGrabbingObjectAnimation || player.inSpecialInteractAnimation) return false;
                int current = player.currentItemSlot;
                bool inRange = current >= 0 && current < slots.Length;
                int start = inRange ? player.NextItemSlot(true) : 0;
                if (start < 0 || start >= slots.Length) start = 0;
                // Quick Drop's search (from the next slot round to the current one), but one pass at most
                for (int i = 0; i < slots.Length; i++)
                {
                    int num = (start + i) % slots.Length;
                    if (inRange && num == current) break;
                    if (slots[num] == null) continue;
                    player.SwitchToItemSlot(num, null);
                    player.SwitchToSlotServerRpc(num);
                    break;
                }
            }
            catch (Exception e) { Fix.Log.LogError($"Quick Drop's switch went wrong and was skipped: {e}"); }
            return false;
        }

        static QuickDropLoop Fix => (QuickDropLoop)Array.Find(All, f => f is QuickDropLoop);
    }
}
