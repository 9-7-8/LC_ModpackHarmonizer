// Simulation of the quota clash with the real HarmonyX from a BepInEx profile (stand-in classes, same patch shapes as the mods).
using System;
using System.Reflection;
using HarmonyLib;

public class TimeOfDay
{
    public static TimeOfDay Instance;
    public bool IsServer = true;
    public int timesFulfilledQuota, quotaFulfilled, profitQuota = 130;
    public float totalTime = 100f, timeUntilDeadline = 300f;
    public void SetNewProfitQuota()   // like v81
    {
        if (!IsServer) return;
        timesFulfilledQuota++;
        profitQuota += 100;
        quotaFulfilled = 0;
        timeUntilDeadline = totalTime * 4f;
    }
}

// MoneyForKills 1.4.4 MoneyPatch (verbatim logic)
public static class MoneyPatch
{
    static bool ResetQuota(ref int ___quotaFulfilled, ref int ___profitQuota, out int __state)
    {
        if (TimeOfDay.Instance.timeUntilDeadline <= 0f) { __state = ___quotaFulfilled - ___profitQuota; return true; }
        __state = ___quotaFulfilled; return false;
    }
    static void SetQuotaFulfilledHost(ref int ___quotaFulfilled, int __state) => ___quotaFulfilled = __state;
}
// ProgressiveDeadline 2.0.0 postfix (shape)
public static class ProfitQuotaPatch { public static int Calls; static void ProgressiveDeadline(TimeOfDay __instance) { Calls++; __instance.timeUntilDeadline = __instance.totalTime * 2f; } }
// Lategame Upgrades 3.14.3 prefix (shape)
public static class TimeOfDayPatcher { public static int Credits; static void SetNewProfitQuotaPrefix(TimeOfDay __instance) { if (__instance.IsServer) Credits += __instance.quotaFulfilled; } }
// Emergency Dice 1.14.2 postfix (verbatim)
public static class DicePatch { public static float AdditionalBuyingRate; public static void OnNewProfitQuota(TimeOfDay __instance) { AdditionalBuyingRate = 0f; } }

// Ours: same logic as Quota/Safety.cs
public static class Safety
{
    static bool inCall; static int quotasBefore; public static MethodInfo mfk;
    static void NoteQuotas(TimeOfDay __instance) { inCall = __instance.IsServer; quotasBefore = __instance.timesFulfilledQuota; }
    static void ClearNote() => inCall = false;
    static bool SkipUnlessNewQuota() => !inCall || TimeOfDay.Instance.timesFulfilledQuota != quotasBefore;
    static bool SkipIfMoneyForKillsKeepsQuota()
    {
        var t = TimeOfDay.Instance; var args = new object[] { t.quotaFulfilled, t.profitQuota, 0 };
        return (bool)mfk.Invoke(null, args);
    }
}

static class Program
{
    static int Run(bool fix)
    {
        TimeOfDay.Instance = new TimeOfDay();
        ProfitQuotaPatch.Calls = 0; TimeOfDayPatcher.Credits = 0;
        var orig = AccessTools.Method(typeof(TimeOfDay), "SetNewProfitQuota");
        var h = new Harmony("sim." + fix);
        // load order as in a pack: LGU (com.malco) before MoneyForKills (Jack) before ProgressiveDeadline; Dice
        h.Patch(orig, prefix: new HarmonyMethod(typeof(TimeOfDayPatcher), "SetNewProfitQuotaPrefix"));
        h.Patch(orig, prefix: new HarmonyMethod(typeof(MoneyPatch), "ResetQuota"), postfix: new HarmonyMethod(typeof(MoneyPatch), "SetQuotaFulfilledHost"));
        h.Patch(orig, postfix: new HarmonyMethod(typeof(ProfitQuotaPatch), "ProgressiveDeadline"));
        h.Patch(orig, postfix: new HarmonyMethod(typeof(DicePatch), "OnNewProfitQuota"));
        if (fix)
        {
            Safety.mfk = AccessTools.Method(typeof(MoneyPatch), "ResetQuota");
            h.Patch(AccessTools.Method(typeof(ProfitQuotaPatch), "ProgressiveDeadline"), prefix: new HarmonyMethod(typeof(Safety), "SkipUnlessNewQuota"));
            h.Patch(AccessTools.Method(typeof(DicePatch), "OnNewProfitQuota"), prefix: new HarmonyMethod(typeof(Safety), "SkipUnlessNewQuota"));
            h.Patch(AccessTools.Method(typeof(TimeOfDayPatcher), "SetNewProfitQuotaPrefix"), prefix: new HarmonyMethod(typeof(Safety), "SkipIfMoneyForKillsKeepsQuota"));
            h.Patch(orig, prefix: new HarmonyMethod(typeof(Safety), "NoteQuotas") { priority = Priority.First }, finalizer: new HarmonyMethod(typeof(Safety), "ClearNote"));
        }
        var t = TimeOfDay.Instance; int failures = 0; bool diceKeptDay2 = false;
        Console.WriteLine(fix ? "--- with the fix" : "--- without the fix");
        for (int day = 1; day <= 8; day++)
        {
            DicePatch.AdditionalBuyingRate = day == 1 ? 0.4f : DicePatch.AdditionalBuyingRate;   // dice rolled on day 1
            t.quotaFulfilled += 100;           // sold 100 every day: quota 130 met on day 2
            t.timeUntilDeadline -= t.totalTime;  // a day passes
            int q = t.timesFulfilledQuota;
            if (t.quotaFulfilled >= t.profitQuota) t.SetNewProfitQuota();   // StartOfRound.EndOfGame
            Console.WriteLine($"day {day}: deadline in {t.timeUntilDeadline / t.totalTime} days, quotas met {t.timesFulfilledQuota}, quota {t.profitQuota}, fulfilled {t.quotaFulfilled}, PD calls {ProfitQuotaPatch.Calls}, LGU credits {TimeOfDayPatcher.Credits}, dice bonus {DicePatch.AdditionalBuyingRate}");
            if (day == 2) diceKeptDay2 = DicePatch.AdditionalBuyingRate == 0.4f;   // no new quota yet on day 2
        }
        h.UnpatchSelf();
        if (fix)
        {
            // deadline (300) passes on day 3: the real new quota starts then, once
            if (t.timesFulfilledQuota < 2) { Console.WriteLine("FAIL: the deadline never came / no new quota"); failures++; }
            if (ProfitQuotaPatch.Calls != t.timesFulfilledQuota) { Console.WriteLine("FAIL: PD ran without a new quota"); failures++; }
            if (TimeOfDayPatcher.Credits != 300 + 370 + 340) { Console.WriteLine("FAIL: LGU credits given more than once per quota"); failures++; }
            if (!diceKeptDay2) { Console.WriteLine("FAIL: the dice bonus ended before the new quota"); failures++; }
        }
        return failures;
    }

    static int Main()
    {
        Run(false);
        int f = Run(true);
        Console.WriteLine(f == 0 ? "ALL CHECKS PASSED" : $"{f} FAILED");
        return f;
    }
}
