using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.Deadline
{
    /// <summary>The fix, host only (the game's SetNewProfitQuota and the mods' deadline code only run on the host):
    /// - Step aside: ExtraDaysToDeadline's SetNewProfitQuota postfix (Anubis.LC.ExtraDays.Patches.TimeOfDayPatch.SetNewProfitQuota,
    ///   which calls its ResetDeadline: 3 days, buying rate, sync) is taken off the game's method. Its ResetDeadline means to skip that when DynamicDeadline,
    ///   Brutal Company (Plus), ProgressiveDeadline or LethalExpansion is installed, but its test is "not A or not B or ...", true unless
    ///   all of them are. Its ship reset (fired) and its "buyday" are left as they are.
    /// - Longer wins (Configurable Quota + ProgressiveDeadline):
    ///   - New quota: a prefix of ours (first) notes timesFulfilledQuota; a postfix of ours that runs before every other postfix notes the
    ///     time left Configurable Quota's prefix chose (it replaces the game's method); a postfix of ours that runs after all of them
    ///     (ProgressiveDeadline's sets its own length) keeps the longer of the two. Only when a new quota really started.
    ///   - Start of a run (no day spent, no quota met yet): after StartOfRound.SetTimeAndPlanetToSavedSettings (where the game reads the
    ///     deadline), Configurable Quota's starting length (its own GetDeadlineSelection + GetDeadlineBonus) against the time left there
    ///     (ProgressiveDeadline's minimum days), the longer wins.
    ///   Either way the days counter is set from the time left (the game's UpdateProfitQuotaCurrentTime), the time is sent to everyone
    ///   (SyncTimeClientRpc, which ProgressiveDeadline also follows for its buying rate), Configurable Quota's own days sync is sent,
    ///   and ProgressiveDeadline's saved "deadlineAmount" is set to the same days, so a reload keeps it.
    /// - One buy-days command (Extend Deadline + ExtraDaysToDeadline): Extend Deadline's terminal parser postfix
    ///   (ExtendDeadline.Patches.TerminalComponents.TerminalPatcher.CustomParser) and its enemy spawn workaround
    ///   (ExtendDeadline.Patches.RoundComponents.RoundManagerPatcher.ChangeDaysForEnemySpawns; its undo then does nothing) are taken off the game's methods.
    /// Taken off for this game (until the next start), so the part's off switch takes effect from the next start.
    /// Any error of ours lets the other mods run as before.</summary>
    internal static class Safety
    {
        internal static string Off;
        internal static readonly List<string> Doing = new List<string>();
        internal static string LastResult;

        const string ExtraDaysType = "Anubis.LC.ExtraDays.Patches.TimeOfDayPatch", ExtraDaysMethod = "SetNewProfitQuota";
        const string CqType = "ConfigurableQuota.Patches.TimeOfDayQuotaPatch", CqSyncType = "ConfigurableQuota.Patches.NetworkSync";
        const string ExtendParserType = "ExtendDeadline.Patches.TerminalComponents.TerminalPatcher", ExtendParserMethod = "CustomParser";
        const string ExtendSpawnType = "ExtendDeadline.Patches.RoundComponents.RoundManagerPatcher", ExtendSpawnMethod = "ChangeDaysForEnemySpawns";

        static MethodInfo cqSelection, cqBonus, cqSync;
        static bool inCall; static int quotasBefore; static float cqTime = -1f;

        internal static void Setup(Harmony harmony, bool stepAside, bool longer, bool oneCommand)
        {
            try
            {
                if (stepAside && Skip(harmony, ExtraDaysType, ExtraDaysMethod, "ExtraDaysToDeadline"))
                    Doing.Add("ExtraDaysToDeadline leaves the deadline to " + Names(Plugin.ConfigurableQuotaGuid, Plugin.ProgressiveDeadlineGuid));
                if (longer && SetupLonger(harmony))
                    Doing.Add("Configurable Quota and ProgressiveDeadline: the longer deadline wins, and the days counter matches the time left");
                if (oneCommand && Skip(harmony, ExtendParserType, ExtendParserMethod, "Extend Deadline"))
                {
                    Skip(harmony, ExtendSpawnType, ExtendSpawnMethod, "Extend Deadline");
                    Doing.Add("Extend Deadline's 'extend deadline' command is off; ExtraDaysToDeadline's 'buyday' stays");
                    Plugin.Log.LogInfo("Extend Deadline and ExtraDaysToDeadline both sell extra days: kept ExtraDaysToDeadline's 'buyday' (about half the quota per day instead of Extend Deadline's flat 800, and the better known of the two); Extend Deadline's 'extend deadline' and its enemy spawn workaround are off.");
                }
                if (Doing.Count == 0) throw new MissingMethodException("none of the methods this part needs was found (versions it doesn't know)");
                if (Doing.Exists(d => d.StartsWith("ExtraDaysToDeadline")) || Doing.Exists(d => d.StartsWith("Configurable"))) Tweaks.Clashes.Fixed.Add("deadline-length");
                if (Doing.Exists(d => d.StartsWith("Extend Deadline"))) Tweaks.Clashes.Fixed.Add("extra-deadline-days");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"The deadline part couldn't be set up, so it's off. Those mods work as before: {e}");
                Off = "It's OFF, because it couldn't be set up (see the log). Those mods work as before.";
                Doing.Clear();
                try { harmony.UnpatchSelf(); } catch (Exception e2) { Plugin.Log.LogError($"Its patches couldn't be taken out again: {e2}"); }
            }
        }

        static string Names(params string[] guids)
        {
            var n = new List<string>();
            foreach (var g in guids) if (Plugin.Has(g)) n.Add(BepInEx.Bootstrap.Chainloader.PluginInfos[g].Metadata.Name);
            return n.Count == 0 ? "the other deadline mod" : string.Join(" and ", n);
        }

        /// <summary>Takes another mod's patch method off every game method it patches (HarmonyX rebuilds those methods without it), until
        /// the next game start. Not found: a warning, that mod works as before.</summary>
        static bool Skip(Harmony harmony, string typeName, string methodName, string mod)
        {
            var type = AccessTools.TypeByName(typeName);
            var theirs = type == null ? null : AccessTools.Method(type, methodName);
            if (theirs == null) { Plugin.Log.LogWarning($"{mod}: {typeName}.{methodName} wasn't found (a version this part doesn't know), so {mod} works as before."); return false; }
            var from = new List<string>();
            foreach (var original in new List<MethodBase>(Harmony.GetAllPatchedMethods()))
            {
                var info = Harmony.GetPatchInfo(original);
                if (info == null) continue;
                bool uses = false;
                foreach (var list in new[] { info.Prefixes, info.Postfixes, info.Transpilers, info.Finalizers })
                    foreach (var patch in list) if (patch.PatchMethod == theirs) uses = true;
                if (!uses) continue;
                harmony.Unpatch(original, theirs);
                from.Add(original.DeclaringType?.Name + "." + original.Name);
            }
            if (from.Count == 0) { Plugin.Log.LogWarning($"{mod}: {type.Name}.{methodName} isn't patched in (a version this part doesn't know), so {mod} works as before."); return false; }
            Plugin.Log.LogInfo($"Took {mod}'s {type.Name}.{methodName} off {string.Join(", ", from)}.");
            return true;
        }

        static bool SetupLonger(Harmony harmony)
        {
            var cq = AccessTools.TypeByName(CqType);
            cqSelection = cq == null ? null : AccessTools.Method(cq, "GetDeadlineSelection", new[] { typeof(int) });
            cqBonus = cq == null ? null : AccessTools.Method(cq, "GetDeadlineBonus", new[] { typeof(int) });
            var sync = AccessTools.TypeByName(CqSyncType);
            cqSync = sync == null ? null : AccessTools.Method(sync, "SyncDeadlineToClients", new[] { typeof(int) });
            if (cqSelection == null || cqBonus == null || cqSelection.ReturnType.GetProperty("Days", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) == null)
            { Plugin.Log.LogWarning("Configurable Quota: its deadline selection wasn't found (a version this part doesn't know), so the deadline is left to the mods as before."); return false; }
            var original = AccessTools.Method(typeof(TimeOfDay), nameof(TimeOfDay.SetNewProfitQuota)) ?? throw new MissingMethodException("TimeOfDay.SetNewProfitQuota");
            var others = new[] { Plugin.ConfigurableQuotaGuid, Plugin.ProgressiveDeadlineGuid, Plugin.ExtraDaysGuid };
            harmony.Patch(original,
                prefix: new HarmonyMethod(typeof(Safety), nameof(NoteQuotas)) { priority = Priority.First, before = others },
                postfix: new HarmonyMethod(typeof(Safety), nameof(NoteChosenTime)) { priority = Priority.First, before = others },
                finalizer: new HarmonyMethod(typeof(Safety), nameof(ClearNote)));
            harmony.Patch(original, postfix: new HarmonyMethod(typeof(Safety), nameof(KeepLonger)) { priority = Priority.Last, after = others });
            var saved = AccessTools.Method(typeof(StartOfRound), "SetTimeAndPlanetToSavedSettings") ?? throw new MissingMethodException("StartOfRound.SetTimeAndPlanetToSavedSettings");
            harmony.Patch(saved, postfix: new HarmonyMethod(typeof(Safety), nameof(StartOfRun)) { priority = Priority.Last, after = others });
            Plugin.Log.LogInfo("Patched TimeOfDay.SetNewProfitQuota and StartOfRound.SetTimeAndPlanetToSavedSettings: the longer of Configurable Quota's and ProgressiveDeadline's deadlines wins.");
            return true;
        }

        static void NoteQuotas(TimeOfDay __instance)
        {
            try { inCall = Off == null && __instance != null && __instance.IsServer; quotasBefore = inCall ? __instance.timesFulfilledQuota : 0; cqTime = -1f; }
            catch (Exception e) { inCall = false; Plugin.Log.LogError($"Noting the quota count went wrong; the deadline is left to the mods this time: {e}"); }
        }

        static void NoteChosenTime(TimeOfDay __instance)
        {
            try { if (inCall && __instance.timesFulfilledQuota != quotasBefore) cqTime = __instance.timeUntilDeadline; }
            catch (Exception e) { Plugin.Log.LogError($"Noting Configurable Quota's deadline went wrong; the deadline is left to the mods this time: {e}"); }
        }

        static void ClearNote() { inCall = false; cqTime = -1f; }

        static void KeepLonger(TimeOfDay __instance)
        {
            try
            {
                if (!inCall || Off != null || __instance.timesFulfilledQuota == quotasBefore || cqTime < 0f) return;
                float other = __instance.timeUntilDeadline;
                Apply(__instance, Mathf.Max(cqTime, other), $"new quota: Configurable Quota {Days(__instance, cqTime)} days, ProgressiveDeadline {Days(__instance, other)} days");
            }
            catch (Exception e) { Plugin.Log.LogError($"Keeping the longer deadline went wrong; the deadline is as the mods left it: {e}"); }
        }

        static void StartOfRun(StartOfRound __instance)
        {
            try
            {
                var t = TimeOfDay.Instance;
                if (Off != null || t == null || !__instance.IsServer || __instance.isChallengeFile || t.timesFulfilledQuota != 0 || __instance.gameStats.daysSpent != 0 || t.totalTime <= 0f) return;
                var selection = cqSelection.Invoke(null, new object[] { -1 });
                int days = (int)selection.GetType().GetProperty("Days", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(selection)
                    + (int)cqBonus.Invoke(null, new object[] { t.profitQuota });
                float now = t.timeUntilDeadline;
                Apply(t, Mathf.Max(days * t.totalTime, now), $"start of the run: Configurable Quota {days} days, ProgressiveDeadline {Days(t, now)} days");
            }
            catch (Exception e) { Plugin.Log.LogError($"Setting the first deadline went wrong; it's as the mods left it: {e}"); }
        }

        static int Days(TimeOfDay t, float time) => Mathf.RoundToInt(time / t.totalTime);

        static void Apply(TimeOfDay t, float time, string what)
        {
            t.timeUntilDeadline = time;
            t.UpdateProfitQuotaCurrentTime();   // the days counter, from the time left (as the game does)
            int days = Days(t, time);
            if (t.quotaVariables != null) t.quotaVariables.deadlineDaysAmount = days;
            t.SyncTimeClientRpc(t.globalTime, (int)time);
            try { cqSync?.Invoke(null, new object[] { t.daysUntilDeadline }); }
            catch (Exception e) { Plugin.Log.LogWarning($"Configurable Quota's days sync went wrong (guests may show its old days until the next sync): {e.InnerException?.Message ?? e.Message}"); }
            try { ES3.Save("deadlineAmount", (float)days, GameNetworkManager.Instance.currentSaveFileName); }
            catch (Exception e) { Plugin.Log.LogWarning($"ProgressiveDeadline's saved deadline couldn't be set (after a reload it may use its own): {e.Message}"); }
            LastResult = $"{what}: {days} days";
            Plugin.Log.LogInfo($"Deadline ({what}): kept {days} days, the longer; days counter {t.daysUntilDeadline}.");
        }
    }
}
