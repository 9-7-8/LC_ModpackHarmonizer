using System;
using HarmonyLib;

namespace ModpackHarmonizer.Quota
{
    /// <summary>Added 0.1.20 (queue 5dr, untested by her say; MoneyForKills support is deprecated). With MoneyForKills keeping a met
    /// quota until the deadline, the last day could loop at the Company (her live session, 2026-12-05): AutoFlyToCompany 1.0.1 sends the
    /// ship to Gordion whenever daysUntilDeadline is 0, and leaving the Company didn't use up the time left. StartOfRound.PassTimeToNextDay
    /// subtracts globalTimeAtEndOfDay - globalTime when daysUntilDeadline is 0, but at the Company the day's clock never starts, so
    /// globalTimeAtEndOfDay is stale (0 after loading a save) while globalTime is 100: each departure ADDED 100 to timeUntilDeadline.
    /// The deadline never came, MoneyForKills never let the new quota start, and AutoFlyToCompany sent the ship back again.
    /// The fix (her rule, when in doubt easier): a prefix/postfix pair on PassTimeToNextDay. Leaving a moon with no clock (the Company)
    /// never adds time; and when the quota is met with less than a day left, leaving the Company ends the deadline (time 0), so the
    /// game starts the new quota right after (MoneyForKills lets it, as the deadline has come). It runs on every player's game (the game
    /// runs PassTimeToNextDay on each); the host's new quota then sets everyone's deadline. Any error of ours leaves the time as it was.</summary>
    internal static class CompanyDeadline
    {
        internal static string Off;
        internal static int Ended, Stopped;

        internal static void Setup(Harmony harmony)
        {
            try
            {
                var pass = AccessTools.DeclaredMethod(typeof(StartOfRound), "PassTimeToNextDay") ?? throw new MissingMethodException("StartOfRound", "PassTimeToNextDay");
                harmony.Patch(pass,
                    prefix: new HarmonyMethod(typeof(CompanyDeadline), nameof(NoteTime)) { priority = Priority.First },
                    postfix: new HarmonyMethod(typeof(CompanyDeadline), nameof(AfterDayPassed)) { priority = Priority.Last });
                Plugin.Log.LogInfo("Patched StartOfRound.PassTimeToNextDay: a Company day never adds time, and a met quota's last day ends when the ship leaves the Company.");
            }
            catch (Exception e)
            {
                Off = "The Company deadline fix is OFF, because it couldn't be set up (see the log).";
                Plugin.Log.LogError($"The Company deadline fix couldn't be set up, so it's off (the last day can still loop at the Company): {e}");
            }
        }

        static void NoteTime(out float __state)
        {
            __state = float.NaN;
            try { if (Off == null && TimeOfDay.Instance != null) __state = TimeOfDay.Instance.timeUntilDeadline; }
            catch (Exception e) { Plugin.Log.LogError($"Noting the time left went wrong; the deadline is left as the game sets it this time: {e}"); }
        }

        static void AfterDayPassed(StartOfRound __instance, float __state)
        {
            try
            {
                var tod = TimeOfDay.Instance;
                if (Off != null || float.IsNaN(__state) || tod == null || __instance == null || __instance.isChallengeFile) return;
                var level = __instance.currentLevel;
                if (level == null || level.planetHasTime) return;   // a normal moon: the game's own day
                bool changed = false;
                if (tod.timeUntilDeadline > __state)
                {
                    Plugin.Log.LogInfo($"Leaving {level.PlanetName} added {tod.timeUntilDeadline - __state:0} to the time left; put back to {__state:0} (a Company day never adds time).");
                    tod.timeUntilDeadline = __state;
                    Stopped++;
                    changed = true;
                }
                if (tod.quotaFulfilled >= tod.profitQuota && tod.timeUntilDeadline > 0f && tod.timeUntilDeadline < tod.totalTime)
                {
                    Plugin.Log.LogInfo($"The quota is met (${tod.quotaFulfilled} / ${tod.profitQuota}) with less than a day left, so leaving {level.PlanetName} ends the deadline: the new quota starts now.");
                    tod.timeUntilDeadline = 0f;
                    Ended++;
                    changed = true;
                }
                if (changed) tod.UpdateProfitQuotaCurrentTime();
            }
            catch (Exception e) { Plugin.Log.LogError($"Fixing the time left after the Company went wrong; it's left as the game set it: {e}"); }
        }
    }
}
