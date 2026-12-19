using System;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>A guest who joins a landed ship sees one day less on the deadline than the host (2026-12-19, the laptop: host 3, guest 2, in
    /// every landed join with LateLanding 1.0.5, until the ship is back in orbit; joining in orbit matched). The game's own code: the host
    /// works out daysUntilDeadline once a day, in orbit (StartOfRound.EndOfGame... SetMapScreenInfo: globalTime back to 100, then
    /// TimeOfDay.UpdateProfitQuotaCurrentTime: days = floor(timeUntilDeadline / totalTime)). But timeUntilDeadline also counts down
    /// through the landed day (TimeOfDay.MoveGlobalTime), and a joiner is sent that mid-day value (StartOfRound.OnPlayerConnectedClientRpc)
    /// and works the days out from it at once, so it floors to one less. The vanilla game never let anyone join a landed ship, so it never
    /// showed. The fix: while landed, the days are worked out from the time left at the start of this day, timeUntilDeadline + (globalTime
    /// - 100), which is what the host's own number came from; and once LateLanding has given the joiner the day's clock
    /// (LateJoiner.ApplyLanded), the numbers are worked out again. Each player's game does its own; nothing is sent.</summary>
    internal class JoinDeadline : ModFix
    {
        internal override string Title => "Deadline days for a late joiner";
        internal override string Id => "joindeadline";
        internal override string ModGuid => "LateLanding";
        internal override string ModName => "LateLanding";
        internal override string Description => "A player who joins while the ship is landed sees one day less on the deadline than everyone else, until the ship is back in orbit (the game works the days out from the time left right now instead of at the start of the day). With this on, the days shown are the same as the host's. Off: as before.";
        internal override string MenuText => "A player who joins a landed ship sees the same deadline days as the host." + (fixedCount > 0 ? $" Corrected it {fixedCount} time(s) this session." : "");

        static int fixedCount, said;
        static JoinDeadline fix;

        protected override void Apply(Harmony harmony)
        {
            fix = this;
            harmony.Patch(Method(typeof(TimeOfDay), nameof(TimeOfDay.UpdateProfitQuotaCurrentTime)), postfix: new HarmonyMethod(typeof(JoinDeadline), nameof(AfterUpdate)));
            var joiner = ModType("LateLanding.LateJoiner");
            harmony.Patch(Method(joiner, "ApplyLanded"), postfix: new HarmonyMethod(typeof(JoinDeadline), nameof(AfterApplyLanded)));
        }

        static void AfterApplyLanded()
        {
            try { TimeOfDay.Instance?.UpdateProfitQuotaCurrentTime(); } catch (Exception e) { fix?.Log.LogWarning("Couldn't refresh the deadline after joining: " + e.Message); }
        }

        static void AfterUpdate(TimeOfDay __instance)
        {
            try
            {
                var sor = StartOfRound.Instance;
                if (__instance == null || sor == null || sor.inShipPhase || sor.isChallengeFile || __instance.totalTime <= 0f || __instance.timeUntilDeadline <= 0f) return;
                float elapsed = Mathf.Max(0f, __instance.globalTime - 100f);
                float exact = (__instance.timeUntilDeadline + elapsed) / __instance.totalTime;
                // each day starts on a whole number of days, so the nearest one; not Floor: the two clocks are a little apart (2.985 for 3 in the 2026-12-19 test)
                int days = Mathf.RoundToInt(exact);
                if (fixedCount == 0 && said++ < 3) fix?.Log.LogInfo($"Deadline while landed: {__instance.timeUntilDeadline:0.0} left at {__instance.globalTime:0.0}, days of {__instance.totalTime:0}: {exact:0.0000} at the start of today.");
                if (days == __instance.daysUntilDeadline) return;
                int was = __instance.daysUntilDeadline;
                __instance.daysUntilDeadline = days;
                if (sor.deadlineMonitorText != null) sor.deadlineMonitorText.text = $"DEADLINE:\n{days} Days";
                fixedCount++;
                fix?.Log.LogInfo($"Deadline while landed: {days} day(s) (from the time left at the start of today), not {was} (from the time left now).");
            }
            catch (Exception e) { fix?.Log.LogWarning("Deadline check failed: " + e.Message); }
        }
    }

    /// <summary>Lategame Upgrades 3.14.3's Quantum Disruptor on a guest who joins a landed ship (2026-12-19, the laptop): a
    /// NullReferenceException in QuantumDisruptor.TryResetQuantum, from its StartOfRound.ChangeLevel postfix, because the upgrade's
    /// Instance isn't spawned on the joiner yet when the game sets the moon. TryResetQuantum does its work only on the host
    /// (Instance.IsHost), so on any other player, or with no Instance yet, it's skipped. Nothing changes for the host.</summary>
    internal class QuantumJoin : ModFix
    {
        internal override string Title => "Quantum Disruptor on a joining player";
        internal override string Id => "quantumjoin";
        internal override string ModGuid => SigurdRate.LguGuid;
        internal override string ModName => "Lategame Upgrades";
        internal override string Description => "A player who joins while the ship is landed gets an error from Lategame Upgrades' Quantum Disruptor (its reset runs before the upgrade exists on that player's game; it only ever does anything on the host). With this on, it's skipped on everyone but the host. Off: as before.";
        internal override string MenuText => "Lategame Upgrades' Quantum Disruptor reset runs only on the host, so a joining player gets no error." + (skipped > 0 ? $" Skipped it {skipped} time(s) this session." : "");

        static long skipped;
        static System.Reflection.PropertyInfo instanceProp;

        protected override void Apply(Harmony harmony)
        {
            var qd = ModType("MoreShipUpgrades.UpgradeComponents.TierUpgrades.Ship.QuantumDisruptor");
            instanceProp = AccessTools.Property(qd, "Instance") ?? throw new MissingMemberException(qd.FullName, "Instance");
            harmony.Patch(Method(qd, "TryResetQuantum"), prefix: new HarmonyMethod(typeof(QuantumJoin), nameof(Before)));
        }

        static bool Before()
        {
            try
            {
                var inst = instanceProp.GetValue(null) as Unity.Netcode.NetworkBehaviour;
                if (inst != null && inst.IsHost) return true;
                skipped++;
                return false;
            }
            catch { return true; }
        }
    }
}
