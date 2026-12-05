using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace ModpackHarmonizer.Insurance
{
    /// <summary>The fix (code read of CustomDeathPenalty 1.9.5 and Lategame Upgrades 3.14.3, against v81's HUDManager.ApplyPenalty).
    /// v81 starts ApplyPenalty with "float num = 0.2f" (the fine for each dead player; recovered bodies pay num / 2.5). Both mods change
    /// that same 0.2f with a transpiler:
    /// - CustomDeathPenalty (ChangeFineAmount) replaces the "ldc.r4 0.2" with a call to its GetCurrentFineAmount (and the 2.5 with
    ///   GetCurrentInsuranceReduction);
    /// - Lategame Upgrades (HudManagerPatcher.ApplyPenaltyTranspiler) looks for that "ldc.r4 0.2" and puts a call to
    ///   LifeInsurance.ReduceCreditCostPercentage after it.
    /// If CustomDeathPenalty's transpiler runs first, Lategame Upgrades finds no 0.2 ("Couldn't find the multiplier ...") and Life
    /// Insurance does nothing; if it runs second, the fine becomes Life Insurance's cut of CustomDeathPenalty's fine. Which comes first
    /// depends on the load order. Our transpiler runs after both (Priority.Last), whatever their order: it takes out Lategame Upgrades'
    /// call if it's there and puts ours after CustomDeathPenalty's, so the fine is always <see cref="Rule.Fine"/> of CustomDeathPenalty's
    /// fine and Life Insurance's cut (read from Lategame Upgrades' own LifeInsurance.CalculateDecreaseMultiplier, which is 0 until it's
    /// bought). Recovered bodies still pay CustomDeathPenalty's share of that fine, as before. Nothing is sent: ApplyPenalty runs on
    /// every player's game with the same synced settings and upgrade level (CSync, Lategame Upgrades' own sync).</summary>
    internal static class Safety
    {
        internal static string Off;
        /// <summary>What was found in ApplyPenalty, for the menu.</summary>
        internal static string Shape;
        /// <summary>True once our transpiler is in.</summary>
        internal static bool Active;

        const string CdpType = "CustomDeathPenalty.CustomDeathPenalty", CdpMethod = "GetCurrentFineAmount";
        const string LguType = "MoreShipUpgrades.UpgradeComponents.TierUpgrades.Ship.LifeInsurance", LguReduce = "ReduceCreditCostPercentage", LguCut = "CalculateDecreaseMultiplier";

        static Func<float> cut;
        static bool cutFailed;

        internal static void Setup(Harmony harmony)
        {
            var lgu = AccessTools.TypeByName(LguType) ?? throw new TypeLoadException(LguType + " (Lategame Upgrades)");
            var cutMethod = AccessTools.Method(lgu, LguCut, Type.EmptyTypes) ?? throw new MissingMethodException(LguType, LguCut);
            cut = (Func<float>)Delegate.CreateDelegate(typeof(Func<float>), cutMethod);
            var original = AccessTools.Method(typeof(HUDManager), nameof(HUDManager.ApplyPenalty)) ?? throw new MissingMethodException("HUDManager.ApplyPenalty");
            harmony.Patch(original, transpiler: new HarmonyMethod(typeof(Safety), nameof(Transpiler)) { priority = Priority.Last });
            if (Off != null) { Part.Unpatch(Plugin.Guid); return; }
            Active = true;
            Tweaks.Clashes.Fixed.Add("life-insurance");
            Plugin.Log.LogInfo($"Death fines: {Shape}");
        }

        static bool IsCall(CodeInstruction c, string type, string method) =>
            (c.opcode == OpCodes.Call || c.opcode == OpCodes.Callvirt) && c.operand is MethodInfo m && m.Name == method && m.DeclaringType?.FullName == type;

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var untouched = new List<CodeInstruction>(instructions);
            var codes = new List<CodeInstruction>(untouched);
            try
            {
                // The first fine value in the method: CustomDeathPenalty's call, or the game's own 0.2 if its transpiler didn't find it.
                int at = codes.FindIndex(c => IsCall(c, CdpType, CdpMethod));
                bool cdp = at >= 0;
                if (!cdp) at = codes.FindIndex(c => c.opcode == OpCodes.Ldc_R4 && c.operand is float f && f == Rule.VanillaFine);
                if (at < 0)
                {
                    Off = "OFF: HUDManager.ApplyPenalty doesn't look like v81's (no fine value found), so both mods work as before.";
                    Plugin.Log.LogWarning("Death fines: " + Off);
                    return codes;
                }
                bool lgu = at + 1 < codes.Count && IsCall(codes[at + 1], LguType, LguReduce);
                if (lgu) codes.RemoveAt(at + 1);
                codes.Insert(at + 1, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Safety), nameof(Fine))));
                Shape = (cdp ? "CustomDeathPenalty sets the fine" : "CustomDeathPenalty's fine call wasn't found, so the game's 20% is the fine")
                    + (lgu ? "; Lategame Upgrades' Life Insurance came after it and is now applied by the rule below"
                           : "; Lategame Upgrades' Life Insurance call wasn't there (it loaded after CustomDeathPenalty), and is now applied by the rule below")
                    + ": no Life Insurance = CustomDeathPenalty's fine; with it, the lower of fine x (1 - cut) and fine - 20% x cut, never below 0.";
                return codes;
            }
            catch (Exception e)
            {
                Off = "OFF: setting the order went wrong, so both mods work as before. See the log.";
                Plugin.Log.LogError($"Death fines: {e}");
                return untouched;
            }
        }

        /// <summary>Called by ApplyPenalty with CustomDeathPenalty's fine; returns the fine to use. Errors leave the fine as it is.</summary>
        static float Fine(float fine)
        {
            try { return Rule.Fine(fine, cut()); }
            catch (Exception e)
            {
                if (!cutFailed) { cutFailed = true; Plugin.Log.LogError($"Death fines: reading Life Insurance went wrong, so CustomDeathPenalty's fine is used as it is: {e}"); }
                return fine;
            }
        }
    }
}
