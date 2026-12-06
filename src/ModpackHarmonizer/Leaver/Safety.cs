using System;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.Leaver
{
    /// <summary>The fix: a prefix and postfix on StartOfRound.OnPlayerDC (v81 runs it on every game when a player leaves: the host from
    /// OnClientDisconnect, the others from OnClientDisconnectClientRpc). The prefix notes whether the game is really handling a leaver
    /// (OnPlayerDC's own early returns: player already removed, the local player leaving, or shutdown); the postfix then frees what the
    /// leaver still held, the same way the game's InteractTrigger.StopUsingClientRpc does for a player who stops using a trigger:
    /// - the trigger in the leaver's currentTriggerInAnimationWith (on other games UpdateUsedByPlayerClientRpc set it, with
    ///   isPlayingSpecialAnimation), or the terminal's trigger if its lockedPlayer is the leaver: inVehicleAnimation off, lockedPlayer and
    ///   playerScriptInSpecialAnimation cleared when they're the leaver, then the game's own SetInteractTriggerNotInAnimation(leaver)
    ///   (isPlayingSpecialAnimation false, currentTriggerInAnimationWith null);
    /// - if that was the terminal and this game's player isn't at it: Terminal.SetTerminalNoLongerInUse (placeableObject.inUse and
    ///   terminalLight off, as SetTerminalInUseClientRpc(false) does).
    /// A trigger someone else holds is left alone.</summary>
    internal static class Safety
    {
        internal static string Off;
        internal static string Done;
        static int told;

        internal static void Setup(Harmony harmony)
        {
            try
            {
                var dc = AccessTools.DeclaredMethod(typeof(StartOfRound), nameof(StartOfRound.OnPlayerDC), new[] { typeof(int), typeof(ulong) })
                    ?? throw new MissingMethodException("StartOfRound.OnPlayerDC(int, ulong)");
                harmony.Patch(dc, prefix: new HarmonyMethod(typeof(Safety), nameof(Prefix)), postfix: new HarmonyMethod(typeof(Safety), nameof(Postfix)));
                Plugin.Log.LogInfo("Patched StartOfRound.OnPlayerDC: a leaving player's terminal (or other trigger) is freed on every game.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"The terminal after a leaver part couldn't be set up, so it's off: {e}");
                Off = "It's OFF, because it couldn't be set up (see the log). A player who leaves while at the terminal keeps it busy, as before.";
                try { harmony.UnpatchSelf(); } catch (Exception e2) { Plugin.Log.LogError($"Its patches couldn't be taken out again: {e2}"); }
            }
        }

        /// <summary>True when OnPlayerDC is about to handle a leaver (the same checks as its early returns).</summary>
        static void Prefix(StartOfRound __instance, ulong clientId, out bool __state)
        {
            __state = false;
            if (Off != null || __instance == null) return;
            try
            {
                var local = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
                __state = __instance.ClientPlayerList != null && __instance.ClientPlayerList.ContainsKey(clientId)
                    && !(local != null && clientId == local.actualClientId)
                    && __instance.NetworkManager != null && !__instance.NetworkManager.ShutdownInProgress;
            }
            catch (Exception e) { Plugin.Log.LogError($"Checking a leaving player went wrong; their terminal isn't freed this time: {e}"); }
        }

        static void Postfix(StartOfRound __instance, int playerObjectNumber, bool __state)
        {
            if (!__state || Off != null) return;
            try { Release(__instance, playerObjectNumber); }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Freeing a leaving player's terminal went wrong, so this part is off now: {e}");
                Off = "It's OFF, because it went wrong (see the log). A player who leaves while at the terminal keeps it busy, as before.";
            }
        }

        static void Release(StartOfRound round, int index)
        {
            var players = round.allPlayerScripts;
            if (players == null || index < 0 || index >= players.Length || players[index] == null) return;
            var leaver = players[index];
            var local = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;

            var terminal = UnityEngine.Object.FindObjectOfType<Terminal>();
            var terminalTrigger = terminal != null ? terminal.GetComponent<InteractTrigger>() : null;

            var trigger = leaver.currentTriggerInAnimationWith;
            if (trigger == null && terminalTrigger != null && IsLeaver(terminalTrigger.lockedPlayer, leaver)) trigger = terminalTrigger;
            if (trigger == null) return;

            // held by someone else (this game's player, or another player's body): not the leaver's to free
            if (trigger.lockedPlayer != null && !IsLeaver(trigger.lockedPlayer, leaver)) return;
            if (local != null && local != leaver && local.currentTriggerInAnimationWith == trigger) return;

            bool wasBusy = trigger.isPlayingSpecialAnimation || trigger.lockedPlayer != null;
            leaver.inVehicleAnimation = false;
            if (IsLeaver(trigger.lockedPlayer, leaver)) trigger.lockedPlayer = null;
            if (trigger.playerScriptInSpecialAnimation == leaver) trigger.playerScriptInSpecialAnimation = null;
            trigger.SetInteractTriggerNotInAnimation(index);

            bool isTerminal = trigger == terminalTrigger;
            if (isTerminal && !terminal.terminalInUse) terminal.SetTerminalNoLongerInUse();

            if (!wasBusy && !isTerminal) return;
            string what = isTerminal ? "the terminal" : $"\"{trigger.gameObject.name}\"";
            string who = string.IsNullOrEmpty(leaver.playerUsername) ? $"player {index}" : leaver.playerUsername;
            Done = $"Last freed: {what}, after {who} left.";
            if (told++ < 20) Plugin.Log.LogInfo($"{who} left while using {what}; freed it on this game, as when a player steps off it.");
        }

        static bool IsLeaver(Transform locked, PlayerControllerB leaver)
            => locked != null && (locked == leaver.transform || locked == leaver.thisPlayerBody);
    }
}
