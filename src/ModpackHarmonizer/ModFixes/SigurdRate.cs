using System;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Lategame Upgrades' Sigurd Access with ProgressiveDeadline (queue 15.7a, ECM config plan 1.8, found in code 2026-12-18: "Sigurd
    /// Access most likely does nothing").
    /// The game's TimeOfDay.SetBuyingRateForDay sets the day's buying rate (1 on the last day, otherwise from 0.3 up). Lategame Upgrades 3.14.3
    /// adds Sigurd Access's bonus in two places: a transpiler on that method (Sigurd.GetBuyingRate around its 1 and 0.3, so the last day, or every
    /// day in its "AllDays" mode) and a postfix (TimeOfDayPatcher.SetBuyingRateForDayPatch, adding to companyBuyingRate on the other days).
    /// ProgressiveDeadline 2.0.0's postfix on the same method (BuyingRatePatch.SetBuyingRate) sets companyBuyingRate to its own formula outright.
    /// It always wipes the transpiler's bonus, and wipes the postfix's bonus too whenever Lategame Upgrades' postfix happened to run first: so with
    /// both installed, the upgrade a crew paid for gives nothing (or only on some days, by load order).
    /// The fix: around ProgressiveDeadline's postfix only. Before it, the rate is noted; after it, whatever the game's own formula would not have
    /// set (the other mods' additions so far: Sigurd Access) is added back on top of ProgressiveDeadline's rate. Lategame Upgrades' postfix, if it
    /// runs later, adds as before. ProgressiveDeadline's rate is unchanged when nothing was added. Every player's game runs SetBuyingRateForDay
    /// itself (the bonus roll uses the shared map seed), so nothing is sent.</summary>
    internal class SigurdRate : ModFix
    {
        internal const string LguGuid = "com.malco.lethalcompany.moreshipupgrades";
        internal override string Title => "Sigurd Access with ProgressiveDeadline";
        internal override string Id => "sigurdrate";
        internal override string ModGuid => Deadline.Plugin.ProgressiveDeadlineGuid;
        internal override string ModName => "ProgressiveDeadline";
        internal override string Description => "ProgressiveDeadline sets the Company's buying rate outright each day, which wipes out Lategame Upgrades' Sigurd Access bonus (the upgrade does nothing, or only on some days). With this on, ProgressiveDeadline's rate still applies, and Sigurd Access's bonus (or any other mod's addition made before it) is added on top. Off: as before.";
        internal override string MenuText => "ProgressiveDeadline's buying rate keeps Lategame Upgrades' Sigurd Access bonus on top." + (Fix.kept > 0 ? $" Kept a bonus on {Fix.kept} day(s) this session." : "");

        long kept;
        static float before;
        static bool noted;

        protected override string NothingToDo() => Chainloader.PluginInfos.ContainsKey(LguGuid) ? null
            : "Lategame Upgrades isn't installed, so there's no Sigurd Access bonus to keep: nothing to do.";

        protected override void Apply(Harmony harmony)
        {
            var asm = Chainloader.PluginInfos[ModGuid].Instance?.GetType().Assembly ?? throw new TypeLoadException("ProgressiveDeadline's plugin isn't loaded");
            var patch = asm.GetType("ProgressiveDeadlineMod.Patches.BuyingRatePatch") ?? throw new TypeLoadException("ProgressiveDeadlineMod.Patches.BuyingRatePatch wasn't found");
            var method = AccessTools.DeclaredMethod(patch, "SetBuyingRate", new[] { typeof(TimeOfDay) })
                ?? throw new MissingMethodException(patch.FullName, "SetBuyingRate(TimeOfDay)");
            harmony.Patch(method, prefix: new HarmonyMethod(typeof(SigurdRate), nameof(Before)), postfix: new HarmonyMethod(typeof(SigurdRate), nameof(After)));
            Log.LogInfo("Patched ProgressiveDeadline's buying rate postfix: other mods' additions (Lategame Upgrades' Sigurd Access) stay on top of its rate.");
        }

        static void Before()
        {
            noted = false;
            try { if (StartOfRound.Instance != null) { before = StartOfRound.Instance.companyBuyingRate; noted = true; } }
            catch (Exception e) { Fix.Log.LogError($"Noting the buying rate before ProgressiveDeadline went wrong; its rate stands as before: {e}"); }
        }

        static void After(TimeOfDay __0)
        {
            try
            {
                if (!noted || Fix.Off != null || __0 == null || StartOfRound.Instance == null) return;
                noted = false;
                int amount = __0.quotaVariables.deadlineDaysAmount, days = __0.daysUntilDeadline;
                if (amount <= 0) return;
                float game = days == 0 ? 1f : (1f - 0.3f) / amount * (amount - days) + 0.3f;   // TimeOfDay.SetBuyingRateForDay's own formula
                float added = before - game;
                float pd = StartOfRound.Instance.companyBuyingRate;
                if (Mathf.Abs(added) < 0.0001f) return;
                StartOfRound.Instance.companyBuyingRate = pd + added;
                Fix.kept++;
                Fix.Log.LogInfo($"Buying rate, {days} day(s) to the deadline: ProgressiveDeadline {pd:0.###} + {added:0.###} added before it by other mods (Sigurd Access) = {pd + added:0.###}.");
            }
            catch (Exception e) { Fix.Log.LogError($"Keeping Sigurd Access's bonus on ProgressiveDeadline's buying rate went wrong; its rate stands as before: {e}"); }
        }

        static SigurdRate Fix => (SigurdRate)Array.Find(All, f => f is SigurdRate);
    }
}
