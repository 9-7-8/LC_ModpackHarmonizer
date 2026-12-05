// Simulation of the death fines part with the real HarmonyX from a BepInEx profile. Compiles the part's real Safety.cs and Rule.cs;
// HUDManager.ApplyPenalty is v81's body (decompiled), CustomDeathPenalty 1.9.5's and Lategame Upgrades 3.14.3's transpilers keep
// their logic (decompiled). Each case patches a fresh copy in one load order and checks the credits left.
using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;

public class Terminal { public int groupCredits; }

public class HUDManager
{
    public static Terminal terminal = new Terminal();
    public static string text;
    public void ApplyPenalty(int playersDead, int bodiesInsured)   // v81, verbatim apart from FindObjectOfType and the UI text fields
    {
        float num = 0.2f;
        int groupCredits = terminal.groupCredits;
        bodiesInsured = Math.Max(bodiesInsured, 0);
        int min = Math.Min(terminal.groupCredits, 60);
        for (int i = 0; i < playersDead - bodiesInsured; i++)
            terminal.groupCredits = Clamp(terminal.groupCredits - (int)((float)groupCredits * num), min, 10000000);
        for (int j = 0; j < bodiesInsured; j++)
            terminal.groupCredits = Clamp(terminal.groupCredits - (int)((float)groupCredits * (num / 2.5f)), min, 10000000);
        text = $"{playersDead} casualties: -{num * 100f * (float)(playersDead - bodiesInsured)}%\n({bodiesInsured} bodies recovered)";
    }
    static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;
}

namespace CustomDeathPenalty
{
    public static class CustomDeathPenalty   // 1.9.5 (Gordion branch left out); settings in percent like its config
    {
        public static float FineAmount = 20f, InsuranceReduction = 40f;
        public static float GetCurrentFineAmount() => FineAmount / 100f;
        public static float GetCurrentInsuranceReduction() => 1f / (InsuranceReduction / 100f);
    }
    public static class ChangeFineAmount   // verbatim logic
    {
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            foreach (var instruction in instructions)
            {
                if (instruction.opcode == OpCodes.Ldc_R4)
                {
                    if ((float)instruction.operand == 0.2f) { instruction.opcode = OpCodes.Call; instruction.operand = typeof(CustomDeathPenalty).GetMethod("GetCurrentFineAmount"); }
                    else if ((float)instruction.operand == 2.5f) { instruction.opcode = OpCodes.Call; instruction.operand = typeof(CustomDeathPenalty).GetMethod("GetCurrentInsuranceReduction"); }
                }
                yield return instruction;
            }
        }
    }
}

namespace MoreShipUpgrades.UpgradeComponents.TierUpgrades.Ship
{
    public static class LifeInsurance   // 3.14.3; Cut stands for (InitialEffect + IncrementalEffect * level) / 100 when bought, else 0
    {
        public static float Cut;
        public static float CalculateDecreaseMultiplier() => Cut;
        public static float ReduceCreditCostPercentage(float defaultValue) => Math.Max(0f, Math.Min(1f, 1f - CalculateDecreaseMultiplier())) * defaultValue;
    }
}
namespace MoreShipUpgrades.Patches.HUD
{
    public static class HudManagerPatcher
    {
        public static int NotFound;
        public static IEnumerable<CodeInstruction> ApplyPenaltyTranspiler(IEnumerable<CodeInstruction> instructions)   // Tools.FindFloat(0.2f) logic
        {
            var codes = new List<CodeInstruction>(instructions);
            int i = codes.FindIndex(c => c.opcode == OpCodes.Ldc_R4 && (float)c.operand == 0.2f);
            if (i < 0) { NotFound++; Console.WriteLine("    [Lategame Upgrades] Couldn't find the multiplier used to decrease the amount of Company Credits"); }
            else codes.Insert(i + 1, new CodeInstruction(OpCodes.Call, typeof(MoreShipUpgrades.UpgradeComponents.TierUpgrades.Ship.LifeInsurance).GetMethod("ReduceCreditCostPercentage")));
            return codes;
        }
    }
}

// stand-ins for the harmonizer pieces Safety.cs uses
namespace ModpackHarmonizer
{
    static class Part { internal static void Unpatch(string guid) { foreach (var m in Harmony.GetAllPatchedMethods()) new Harmony(guid).Unpatch(m, HarmonyPatchType.All, guid); } }
    namespace Tweaks { static class Clashes { internal static readonly HashSet<string> Fixed = new HashSet<string>(); } }
    namespace Insurance
    {
        static class Plugin
        {
            internal const string Guid = "sim.insurance";
            internal static class Log
            {
                internal static void LogInfo(string s) => Console.WriteLine("    [ours] " + s);
                internal static void LogWarning(string s) => Console.WriteLine("    [ours WARNING] " + s);
                internal static void LogError(string s) => Console.WriteLine("    [ours ERROR] " + s);
            }
        }
    }
}

static class Program
{
    static int failed, passed;

    static void Patch(string who, int n)
    {
        var original = AccessTools.Method(typeof(HUDManager), "ApplyPenalty");
        if (who == "cdp") new Harmony("impulse.CustomDeathPenalty" + n).Patch(original, transpiler: new HarmonyMethod(typeof(CustomDeathPenalty.ChangeFineAmount), "Transpiler"));
        else new Harmony("com.malco.lethalcompany.moreshipupgrades" + n).Patch(original, transpiler: new HarmonyMethod(typeof(MoreShipUpgrades.Patches.HUD.HudManagerPatcher), "ApplyPenaltyTranspiler"));
    }

    static void Unpatch()
    {
        var original = AccessTools.Method(typeof(HUDManager), "ApplyPenalty");
        var info = Harmony.GetPatchInfo(original);
        if (info != null) foreach (var o in info.Owners) new Harmony(o).Unpatch(original, HarmonyPatchType.All, o);
        ModpackHarmonizer.Insurance.Safety.Off = null;
        ModpackHarmonizer.Insurance.Safety.Active = false;
    }

    static int run;

    /// <summary>Credits left from 1000 after one unrecovered and one recovered death.</summary>
    static int Credits()
    {
        HUDManager.terminal.groupCredits = 1000;
        new HUDManager().ApplyPenalty(2, 1);
        return HUDManager.terminal.groupCredits;
    }

    static int Expected(float fine, float recoveredShare)
    {
        int c = 1000;
        c -= (int)(1000f * fine);
        c -= (int)(1000f * (fine / (1f / recoveredShare)));
        return Math.Max(c, 60);
    }

    static void Case(string name, bool lguFirst, bool ours, float cdpFine, float cut, int expect)
    {
        Unpatch();
        run++;
        CustomDeathPenalty.CustomDeathPenalty.FineAmount = cdpFine;
        MoreShipUpgrades.UpgradeComponents.TierUpgrades.Ship.LifeInsurance.Cut = cut;
        Patch(lguFirst ? "lgu" : "cdp", run);
        Patch(lguFirst ? "cdp" : "lgu", run);
        if (ours) ModpackHarmonizer.Insurance.Safety.Setup(new Harmony("sim.insurance"));
        int got = Credits();
        // patching again (another mod patching ApplyPenalty later) rebuilds the method: the result must stay the same
        new Harmony("sim.later" + run).Patch(AccessTools.Method(typeof(HUDManager), "ApplyPenalty"), postfix: new HarmonyMethod(typeof(Program), nameof(Later)));
        int again = Credits();
        bool ok = got == expect && again == expect;
        if (ok) passed++; else failed++;
        Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {name}: {(lguFirst ? "Lategame first" : "CustomDeathPenalty first")}, ours {(ours ? "on" : "off")}, CDP fine {cdpFine}%, Life Insurance cut {cut:P0}: credits {got} (again {again}), expected {expect}");
    }

    static void Later() { }

    static int Main()
    {
        float share = 0.4f;   // CustomDeathPenalty's default "Fine reduction for retrieving the players body" (40)
        Console.WriteLine("Without ours (the bug):");
        Case("Lategame first, insurance bought", true, false, 30f, 0.5f, Expected(0.15f, share));     // CDP's 30% cut in half
        Case("CustomDeathPenalty first, insurance bought", false, false, 30f, 0.5f, Expected(0.30f, share));   // insurance does nothing
        Console.WriteLine("With ours:");
        foreach (bool lguFirst in new[] { true, false })
        {
            Case("no insurance: CustomDeathPenalty's fine", lguFirst, true, 30f, 0f, Expected(0.30f, share));
            Case("no insurance, fines 0", lguFirst, true, 0f, 0f, Expected(0f, share));
            Case("insurance 50%, CDP 30% (cut by percentage wins: 15% < 20%)", lguFirst, true, 30f, 0.5f, Expected(0.15f, share));
            Case("insurance 50%, CDP 10% (vanilla saving wins: 0% < 5%)", lguFirst, true, 10f, 0.5f, Expected(0f, share));
            Case("insurance 25%, CDP 20% (both 15%)", lguFirst, true, 20f, 0.25f, Expected(0.15f, share));
            Case("insurance 25%, CDP 12% (12 - 5 = 7% < 9%)", lguFirst, true, 12f, 0.25f, Expected(0.12f - 0.2f * 0.25f, share));   // float as the game computes it (6.99..%, rounded down by the game)
            Case("insurance 100%", lguFirst, true, 60f, 1f, Expected(0f, share));
            Case("fines 0 with insurance", lguFirst, true, 0f, 0.5f, Expected(0f, share));
        }
        Console.WriteLine($"{passed} passed, {failed} failed");
        return failed == 0 ? 0 : 1;
    }
}
