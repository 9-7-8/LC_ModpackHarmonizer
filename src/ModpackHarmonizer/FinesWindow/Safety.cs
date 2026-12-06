using System;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.FinesWindow
{
    /// <summary>The fix (code read of v81's StartOfRound.EndOfGame and HUDManager.ApplyPenalty, and CustomDeathPenalty 1.9.5). On every game,
    /// EndOfGame does, when a player died ("playersDead > 0 &amp;&amp; !isChallengeFile"):
    ///   HUDManager.Instance.endgameStatsAnimator.SetTrigger("displayPenalty"); HUDManager.Instance.ApplyPenalty(playersDead, bodiesInsured);
    /// The trigger shows the penalty window; ApplyPenalty takes the fine from the terminal's groupCredits and writes the window's text.
    /// CustomDeathPenalty changes the fine (transpiler on ApplyPenalty), adds its quota line to the window (ApplyPenalty postfix) and
    /// raises the quota for bodies left behind (StartOfRound.ShipHasLeft postfix, which runs earlier on every game, from
    /// StartMatchLever's ElevatorFullyRunning animation event). With its fines at 0 and its quota raise at 0 the window still came up
    /// with "DUE: $0".
    /// - A prefix on ShipHasLeft (first) notes the quota before any mod raises it.
    /// - A prefix on ApplyPenalty (first) notes the credits; a postfix (last, after CustomDeathPenalty's and the Death fines part's
    ///   changes) compares. If no credits were taken and the quota is still what it was when the ship left, it calls
    ///   endgameStatsAnimator.ResetTrigger("displayPenalty"). The trigger was set in the same coroutine step, before the Animator could
    ///   use it, so the window never comes up: the same as the game's own path for a day with no deaths. Nothing else changes; the
    ///   4 seconds EndOfGame waits after ApplyPenalty stay, so every game keeps the same timing.
    /// Nothing is sent: ApplyPenalty and ShipHasLeft run on every game, and each decides only whether to show its own window.
    /// If ApplyPenalty throws, the postfix doesn't run and the window shows, as before.</summary>
    internal static class Safety
    {
        internal static string Off;
        internal static int Hidden;
        const string Trigger = "displayPenalty";

        static int creditsBefore = -1;
        static int quotaAtLeave = -1;
        static int told;

        internal static void Setup(Harmony harmony)
        {
            try
            {
                var apply = AccessTools.DeclaredMethod(typeof(HUDManager), nameof(HUDManager.ApplyPenalty), new[] { typeof(int), typeof(int) })
                    ?? throw new MissingMethodException("HUDManager.ApplyPenalty(int, int)");
                var left = AccessTools.DeclaredMethod(typeof(StartOfRound), nameof(StartOfRound.ShipHasLeft), Type.EmptyTypes)
                    ?? throw new MissingMethodException("StartOfRound.ShipHasLeft()");
                harmony.Patch(left, prefix: new HarmonyMethod(typeof(Safety), nameof(LeftPrefix)) { priority = Priority.First });
                harmony.Patch(apply, prefix: new HarmonyMethod(typeof(Safety), nameof(ApplyPrefix)) { priority = Priority.First },
                    postfix: new HarmonyMethod(typeof(Safety), nameof(ApplyPostfix)) { priority = Priority.Last });
                Plugin.Log.LogInfo("Patched StartOfRound.ShipHasLeft and HUDManager.ApplyPenalty: the penalty window is skipped when it takes nothing.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"The fines window part couldn't be set up, so it's off: {e}");
                Off = "It's OFF, because it couldn't be set up (see the log). The penalty window shows after every death, as before.";
                try { harmony.UnpatchSelf(); } catch (Exception e2) { Plugin.Log.LogError($"Its patches couldn't be taken out again: {e2}"); }
            }
        }

        static void LeftPrefix()
        {
            try { quotaAtLeave = TimeOfDay.Instance != null ? TimeOfDay.Instance.profitQuota : -1; }
            catch (Exception e) { quotaAtLeave = -1; Plugin.Log.LogError($"Noting the quota went wrong; the penalty window shows as before: {e}"); }
        }

        static Terminal FindTerminal() => UnityEngine.Object.FindObjectOfType<Terminal>();

        static void ApplyPrefix()
        {
            creditsBefore = -1;
            if (Off != null) return;
            try { var t = FindTerminal(); if (t != null) creditsBefore = t.groupCredits; }
            catch (Exception e) { Plugin.Log.LogError($"Noting the credits went wrong; the penalty window shows as before: {e}"); }
        }

        static void ApplyPostfix(HUDManager __instance, int playersDead, int bodiesInsured)
        {
            int before = creditsBefore, quota = quotaAtLeave;
            creditsBefore = -1;
            quotaAtLeave = -1;
            if (Off != null || before < 0 || quota < 0 || __instance == null) return;
            try
            {
                var terminal = FindTerminal();
                if (terminal == null || TimeOfDay.Instance == null) return;
                int taken = before - terminal.groupCredits;
                int raised = TimeOfDay.Instance.profitQuota - quota;
                if (taken != 0 || raised != 0) return;   // something was taken (or given): the window shows, as always
                var animator = __instance.endgameStatsAnimator;
                if (animator == null) return;
                animator.ResetTrigger(Trigger);
                Hidden++;
                if (told++ < 20) Plugin.Log.LogInfo($"{playersDead} dead ({bodiesInsured} bodies recovered), but no credits taken and no quota raise: the penalty window is skipped.");
            }
            catch (Exception e) { Plugin.Log.LogError($"Checking the penalty went wrong; the window shows as before: {e}"); }
        }
    }
}
