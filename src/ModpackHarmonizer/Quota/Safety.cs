using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace ModpackHarmonizer.Quota
{
    /// <summary>The fix. Two ways to tell that the game's TimeOfDay.SetNewProfitQuota didn't start a new quota:
    /// - After it (for postfixes): a prefix of ours on SetNewProfitQuota, at Priority.First and before every other patch, notes
    ///   timesFulfilledQuota; the game's method adds one to it whenever it runs on the host. If it hasn't changed when
    ///   ProgressiveDeadline's postfix (ProgressiveDeadlineMod.Patches.ProfitQuotaPatch.ProgressiveDeadline) or Emergency Dice's postfix
    ///   (MysteryDice.Patches.TimeOfDayPatch.OnNewProfitQuota) is called, a prefix of ours on that method returns false, so it's skipped
    ///   for this call only. A finalizer clears the note, so a call from anywhere else is never touched.
    /// - Before it (for Lategame Upgrades' prefix MoreShipUpgrades.Patches.RoundComponents.TimeOfDayPatcher.SetNewProfitQuotaPrefix):
    ///   we ask MoneyForKills itself. Its prefix LC_MoneyForKills.Patches.MoneyPatch.ResetQuota(ref quotaFulfilled, ref profitQuota,
    ///   out state) only reads TimeOfDay and returns whether the game's method may run; we call it on copies of the two numbers. When it
    ///   says no, Lategame Upgrades' prefix is skipped for this call (HarmonyX runs every prefix even after one returns false).
    /// On a guest nothing is touched (the game's method only runs on the host). Any error of ours lets the other mod's code run as before.</summary>
    internal static class Safety
    {
        internal static string Off;
        /// <summary>"ProgressiveDeadline and Emergency Dice" etc.: the mods this part handles in this game, for the menu.</summary>
        internal static string Covered = "";

        const string PdType = "ProgressiveDeadlineMod.Patches.ProfitQuotaPatch", PdMethod = "ProgressiveDeadline";
        const string DiceType = "MysteryDice.Patches.TimeOfDayPatch", DiceMethod = "OnNewProfitQuota";
        const string LguType = "MoreShipUpgrades.Patches.RoundComponents.TimeOfDayPatcher", LguMethod = "SetNewProfitQuotaPrefix";
        const string MfkType = "LC_MoneyForKills.Patches.MoneyPatch", MfkMethod = "ResetQuota";

        static MethodInfo mfkResetQuota;
        static bool inCall;
        static int quotasBefore;

        internal static void Setup(Harmony harmony)
        {
            var covered = new List<string>();
            try
            {
                var original = AccessTools.Method(typeof(TimeOfDay), nameof(TimeOfDay.SetNewProfitQuota)) ?? throw new MissingMethodException("TimeOfDay.SetNewProfitQuota");
                // The other mods' methods first, SetNewProfitQuota last: patching it again makes Harmony build its replacement anew, after
                // their methods are patched, so a small one (Emergency Dice's) can't have been inlined into it unpatched (seen in a simulation).
                if (Plugin.Has(Plugin.ProgressiveDeadlineGuid) && Wrap(harmony, PdType, PdMethod, nameof(SkipUnlessNewQuota), "ProgressiveDeadline", "no new deadline"))
                    covered.Add("ProgressiveDeadline");
                if (Plugin.Has(Plugin.LateGameUpgradesGuid) && FindMoneyForKills() && Wrap(harmony, LguType, LguMethod, nameof(SkipIfMoneyForKillsKeepsQuota), "Lategame Upgrades", "no Player Credits again"))
                    covered.Add("Lategame Upgrades");
                if (Plugin.Has(Plugin.EmergencyDiceGuid) && Wrap(harmony, DiceType, DiceMethod, nameof(SkipUnlessNewQuota), "Emergency Dice", "its Increased Rate goes on"))
                    covered.Add("Emergency Dice");

                if (covered.Count == 0) throw new MissingMethodException("none of the methods this part needs was found (versions it doesn't know)");
                harmony.Patch(original,
                    prefix: new HarmonyMethod(typeof(Safety), nameof(NoteQuotas)) { priority = Priority.First, before = new[] { Plugin.MoneyForKillsGuid, Plugin.ProgressiveDeadlineGuid, Plugin.LateGameUpgradesGuid, Plugin.EmergencyDiceGuid } },
                    finalizer: new HarmonyMethod(typeof(Safety), nameof(ClearNote)));
                Covered = covered.Count == 1 ? covered[0] : string.Join(", ", covered.GetRange(0, covered.Count - 1)) + " and " + covered[covered.Count - 1];
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"The quota part couldn't be set up, so it's off. Those mods work as before: {e}");
                Off = "It's OFF, because it couldn't be set up (see the log). Those mods work as before.";
                try { harmony.UnpatchSelf(); } catch (Exception e2) { Plugin.Log.LogError($"Its patches couldn't be taken out again: {e2}"); }
            }
        }

        /// <summary>Puts a prefix of ours on one of the other mod's patch methods. A method we don't find is only a warning: that mod keeps working as before.</summary>
        static bool Wrap(Harmony harmony, string typeName, string methodName, string ours, string mod, string what)
        {
            var type = AccessTools.TypeByName(typeName);
            var method = type == null ? null : AccessTools.Method(type, methodName);
            if (method == null)
            {
                Plugin.Log.LogWarning($"{mod}: {typeName}.{methodName} wasn't found (a version this part doesn't know), so {mod} works as before.");
                return false;
            }
            harmony.Patch(method, prefix: new HarmonyMethod(typeof(Safety), ours) { priority = Priority.First });
            Plugin.Log.LogInfo($"Patched {type.Name}.{methodName} ({mod}): skipped when MoneyForKills keeps the quota ({what}).");
            return true;
        }

        static bool FindMoneyForKills()
        {
            var type = AccessTools.TypeByName(MfkType);
            var method = type == null ? null : AccessTools.Method(type, MfkMethod);
            var p = method?.GetParameters();
            if (method == null || method.ReturnType != typeof(bool) || p.Length != 3 || Array.Exists(p, x => !x.ParameterType.IsByRef || x.ParameterType.GetElementType() != typeof(int)))
            {
                Plugin.Log.LogWarning($"MoneyForKills: {MfkType}.{MfkMethod}(ref int, ref int, out int) wasn't found (a version this part doesn't know), so Lategame Upgrades works as before.");
                return false;
            }
            mfkResetQuota = method;
            return true;
        }

        static bool OnHost(TimeOfDay tod) => tod != null && tod.IsServer;

        static void NoteQuotas(TimeOfDay __instance)
        {
            try { inCall = Off == null && OnHost(__instance); quotasBefore = inCall ? __instance.timesFulfilledQuota : 0; }
            catch (Exception e) { inCall = false; Plugin.Log.LogError($"Noting the quota count went wrong; the other mods run as before this time: {e}"); }
        }

        static void ClearNote() => inCall = false;

        /// <summary>Prefix on ProgressiveDeadline's and Emergency Dice's SetNewProfitQuota postfixes: run them only if a new quota started.</summary>
        static bool SkipUnlessNewQuota(MethodBase __originalMethod)
        {
            try
            {
                if (!inCall || Off != null) return true;
                var tod = TimeOfDay.Instance;
                if (tod == null || tod.timesFulfilledQuota != quotasBefore) return true;
                Plugin.Log.LogInfo($"No new quota started (MoneyForKills keeps it until the deadline), so {__originalMethod.DeclaringType?.Name}.{__originalMethod.Name} was skipped this time.");
                return false;
            }
            catch (Exception e) { Plugin.Log.LogError($"Checking for a new quota went wrong, so the other mod runs as before: {e}"); return true; }
        }

        /// <summary>Prefix on Lategame Upgrades' SetNewProfitQuota prefix: skip it when MoneyForKills is about to keep the quota.</summary>
        /// (Its argument is named __instance but it's a static method, so Harmony would give us null for that name: we read TimeOfDay.Instance.)
        static bool SkipIfMoneyForKillsKeepsQuota()
        {
            try
            {
                var tod = TimeOfDay.Instance;
                if (Off != null || mfkResetQuota == null || !OnHost(tod)) return true;
                var args = new object[] { tod.quotaFulfilled, tod.profitQuota, 0 };
                if ((bool)mfkResetQuota.Invoke(null, args)) return true;   // the game's method will run: a new quota starts
                Plugin.Log.LogInfo("No new quota starts (MoneyForKills keeps it until the deadline), so Lategame Upgrades' quota Player Credits weren't given again this time.");
                return false;
            }
            catch (Exception e) { Plugin.Log.LogError($"Asking MoneyForKills went wrong, so Lategame Upgrades runs as before: {e}"); return true; }
        }
    }
}
