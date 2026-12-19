using System;
using BepInEx.Bootstrap;
using GameNetcodeStuff;
using HarmonyLib;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>EnemyLoot's spoon with any other held item (2026-12-18, live play: 9 errors in one evening). EnemyLoot 0.3.4 adds a postfix
    /// to PlayerControllerB.DamagePlayer, SpoonDamagePatch.Patch, meant to give back the damage while an active spoon is held:
    ///     if (held != null &amp;&amp; (held as SpoonBehaviour).IsSpoonActive) ...
    /// When the player holds anything that isn't the spoon, `as` gives null and IsSpoonActive throws a NullReferenceException (IL_0013:
    /// ldloc.0; isinst SpoonBehaviour; callvirt get_IsSpoonActive). A postfix that throws ends DamagePlayer's caller too: Surfaced's urchin
    /// (UrchinAI.OnCollideWithPlayer), Fair AI's turret code, and UsualScrap's rose (RoseScript.PocketItem, from SwitchToItemSlot inside
    /// GrabObjectClientRpc, so a grab stopped halfway).
    /// The fix: a prefix on that postfix. When the held item is something other than EnemyLoot's spoon, EnemyLoot's postfix is skipped
    /// (it would do nothing for it anyway); with the spoon, or nothing held, it runs unchanged.</summary>
    internal class SpoonDamage : ModFix
    {
        internal override string Title => "EnemyLoot spoon with other items";
        internal override string Id => "spoondamage";
        internal override string ModGuid => "SilasMeyer.EnemyLoot";
        internal override string ModName => "EnemyLoot";
        internal override string Description => "EnemyLoot 0.3.4's spoon check throws an error whenever a player holding anything other than its spoon takes damage, and that error also stops whatever hurt them (Surfaced's urchin, Fair AI's turrets, UsualScrap's rose while picking it up). With this on, EnemyLoot's check is skipped unless the player holds its spoon; the spoon still gives the damage back while active. Off: as before.";
        internal override string MenuText => "EnemyLoot's spoon check only runs when the player holds its spoon, so damage while holding anything else no longer throws an error (and no longer stops the urchin, turret or rose code that caused it)."
            + (Fix.skipped > 0 ? $" Skipped {Fix.skipped} times this session." : "");

        long skipped;
        static Type spoon;

        protected override void Apply(Harmony harmony)
        {
            var asm = Chainloader.PluginInfos[ModGuid].Instance?.GetType().Assembly ?? throw new TypeLoadException("EnemyLoot's plugin isn't loaded");
            spoon = asm.GetType("EnemyLoot.Behaviours.SpoonBehaviour") ?? throw new TypeLoadException("EnemyLoot.Behaviours.SpoonBehaviour wasn't found");
            var patch = asm.GetType("EnemyLoot.Behaviours.SpoonDamagePatch") ?? throw new TypeLoadException("EnemyLoot.Behaviours.SpoonDamagePatch wasn't found");
            var method = AccessTools.DeclaredMethod(patch, "Patch", new[] { typeof(PlayerControllerB), typeof(int) })
                ?? throw new MissingMethodException("EnemyLoot.Behaviours.SpoonDamagePatch", "Patch(PlayerControllerB, int)");
            harmony.Patch(method, prefix: new HarmonyMethod(typeof(SpoonDamage), nameof(Prefix)));
            Log.LogInfo("Patched EnemyLoot's SpoonDamagePatch.Patch: it only runs while the player holds EnemyLoot's spoon.");
        }

        static bool Prefix(PlayerControllerB __0)
        {
            try
            {
                if (Fix.Off != null || __0 == null) return true;
                var held = __0.currentlyHeldObjectServer;
                if ((object)held == null || spoon.IsInstanceOfType(held)) return true;   // the same reference check EnemyLoot makes
                Fix.skipped++;
                return false;
            }
            catch (Exception e) { Fix.Log.LogError($"Checking the held item for EnemyLoot's spoon went wrong; EnemyLoot's code runs as before: {e}"); return true; }
        }

        static SpoonDamage Fix => (SpoonDamage)Array.Find(All, f => f is SpoonDamage);
    }
}
