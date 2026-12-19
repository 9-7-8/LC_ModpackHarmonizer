using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Fair AI's berserk turret with no fade running (2026-12-18, live play: once, "routine is null"). Fair AI 1.6.2 replaces
    /// Turret.Update (TurretAIPatch.PatchUpdate) and runs its own TurretAIPatch.BerserkFunction. When the berserk wind-up ends it stops the
    /// turret's fadeBulletAudioCoroutine, but it checks the FieldInfo instead of the value:
    ///     if (field4 != null) StopCoroutine((Coroutine)field4.GetValue(turret));
    /// The game's own Turret.Update checks the value (if (fadeBulletAudioCoroutine != null)). A turret that has never gone back to detection
    /// mode after firing (a fresh one, or one just switched on and hit) has no fade coroutine, so StopCoroutine(null) throws "routine is
    /// null", and the rest of that frame (the bullet sound's volume, the turret's turning) is skipped.
    /// The fix: a transpiler on BerserkFunction swaps that one StopCoroutine call for one that does nothing when the coroutine is null, as the
    /// game's own code does; otherwise it stops it exactly as before.</summary>
    internal class FairBerserk : ModFix
    {
        internal override string Title => "Fair AI berserk turrets";
        internal override string Id => "fairberserk";
        internal override string ModGuid => "GoldenKitten.FairAI";
        internal override string ModName => "Fair AI";
        internal override string Description => "Fair AI's turret code throws \"routine is null\" when a turret that hasn't fired before goes berserk (it stops a sound fade that was never started), and skips the rest of that frame. With this on, that stop is skipped when there's nothing to stop, as in the game's own turret code. Off: as before.";
        internal override string MenuText => "Fair AI's berserk turrets no longer throw \"routine is null\" when there is no sound fade to stop (the game's own turret code checks the same thing)."
            + (Fix.skipped > 0 ? $" Skipped {Fix.skipped} empty stops this session." : "");

        long skipped;

        protected override void Apply(Harmony harmony)
        {
            var asm = Chainloader.PluginInfos[ModGuid].Instance?.GetType().Assembly ?? throw new TypeLoadException("Fair AI's plugin isn't loaded");
            var patch = asm.GetType("TurretAIPatch") ?? throw new TypeLoadException("Fair AI's TurretAIPatch wasn't found");
            var berserk = AccessTools.DeclaredMethod(patch, "BerserkFunction", new[] { typeof(Turret) })
                ?? throw new MissingMethodException("TurretAIPatch", "BerserkFunction(Turret)");
            harmony.Patch(berserk, transpiler: new HarmonyMethod(typeof(FairBerserk), nameof(Transpiler)));
            if (found != 1) throw new InvalidOperationException($"expected one StopCoroutine(Coroutine) call in TurretAIPatch.BerserkFunction, found {found}");
            Log.LogInfo("Patched Fair AI's TurretAIPatch.BerserkFunction: its sound-fade stop is skipped when no fade is running.");
        }

        static int found;

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var stop = AccessTools.Method(typeof(MonoBehaviour), nameof(MonoBehaviour.StopCoroutine), new[] { typeof(Coroutine) });
            var safe = AccessTools.Method(typeof(FairBerserk), nameof(StopIfRunning));
            found = 0;
            foreach (var ins in instructions)
            {
                if ((ins.opcode == OpCodes.Callvirt || ins.opcode == OpCodes.Call) && Equals(ins.operand, stop))
                {
                    found++;
                    ins.opcode = OpCodes.Call; ins.operand = safe;   // in place: keeps its labels and exception blocks
                    yield return ins;
                    continue;
                }
                yield return ins;
            }
        }

        static void StopIfRunning(MonoBehaviour owner, Coroutine routine)
        {
            if (routine == null && Fix.Off == null) { Fix.skipped++; return; }   // off: the original call, as before
            owner.StopCoroutine(routine);
        }

        static FairBerserk Fix => (FairBerserk)Array.Find(All, f => f is FairBerserk);
    }
}
