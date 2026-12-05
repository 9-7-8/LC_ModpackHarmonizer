using System;

namespace ModpackHarmonizer.Insurance
{
    /// <summary>The fine rule, on its own so the simulation (tools/insurance/sim) compiles this exact file. Decided 2026-12-05 (Q12):
    /// CustomDeathPenalty's fine counts until Life Insurance is bought; then Life Insurance is applied on top of it, in the most generous
    /// version. Claude's reading of "most generous" (by: claude, reviewed: no): Life Insurance can stack on CustomDeathPenalty's fine in
    /// two ways, and the lower fine wins:
    /// - as Lategame Upgrades does it itself: the fine is cut by its percentage (fine x (1 - cut));
    /// - as the same saving it gives in the vanilla game: the vanilla fine (20% of the credits) x cut, taken off the fine.
    /// The fine never goes below 0. Without Life Insurance (cut 0) CustomDeathPenalty's fine is returned unchanged.</summary>
    internal static class Rule
    {
        /// <summary>The vanilla game's fine for each dead player: HUDManager.ApplyPenalty's "float num = 0.2f" (v81).</summary>
        internal const float VanillaFine = 0.2f;

        /// <param name="fine">CustomDeathPenalty's fine for each dead player, as a fraction of the credits (0.2 = 20%).</param>
        /// <param name="cut">Life Insurance's cut as a fraction (LifeInsurance.CalculateDecreaseMultiplier: 0 when not bought or off).</param>
        internal static float Fine(float fine, float cut)
        {
            if (float.IsNaN(fine) || float.IsNaN(cut) || cut <= 0f) return fine;
            if (cut > 1f) cut = 1f;
            float asLategame = fine * (1f - cut);
            float asVanillaSaving = fine - VanillaFine * cut;
            return Math.Max(0f, Math.Min(asLategame, asVanillaSaving));
        }
    }
}
