using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using GameNetcodeStuff;
using HarmonyLib;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>SCP-966 1.1.7 (ProjectSCP): Scp966.HitEnemy always calls SendIfTargetHasLowStamServerRpc, which switches it to its attack
    /// state (2). When another enemy hits it (EverythingCanDieAlternative lets enemies fight), it has no target player, and DoAIInterval's
    /// states 1 and 2 read Scp966TargetPlayer.isInsideFactory: a NullReferenceException on every AI tick (32 in one run), and it stands
    /// still. On death, HitEnemy's SetWeightPlayerClientRpc(Scp966TargetPlayer.playerClientId, 0f) throws the same way with no target.
    /// The fix, three small patches on Scp966 (a logic bug, so only where the target is missing):
    /// - DoAIInterval prefix: in state 1 or 2 with no target, do what its own "lost the player" branch does (stop, search, back to state 0,
    ///   no weight to reset) and skip that tick.
    /// - SendIfTargetHasLowStamServerRpc prefix: with no target, skip it (there's no one to check).
    /// - HitEnemy transpiler: the death's weight reset goes through a helper that skips it with no target.</summary>
    internal class Scp966 : ModFix
    {
        internal override string Title => "SCP-966";
        internal override string Id => "scp966";
        internal override string ModGuid => "ProjectSCP.SCP966";
        internal override string ModName => "SCP-966";
        internal override string Description => "SCP-966 (ProjectSCP): when another monster hits it, it switches to attacking with no player to attack, then throws an error every moment and stands still (and again when it dies). This sends it back to roaming instead, as it does when it loses a player.";
        internal override string MenuText => "SCP-966: hit by another monster, it goes back to roaming instead of attacking no one (which stopped it with an error every moment).";

        static Type type;
        static PropertyInfo target;
        static MethodInfo setWeight;
        static int changed;

        protected override void Apply(Harmony harmony)
        {
            type = ModType("SCP966.Ai.Scp966");
            target = AccessTools.Property(type, "Scp966TargetPlayer") ?? throw new MissingMemberException(type.FullName, "Scp966TargetPlayer");
            setWeight = Method(type, "SetWeightPlayerClientRpc", new[] { typeof(ulong), typeof(float) });
            var hit = Method(type, "HitEnemy");
            var lowStam = Method(type, "SendIfTargetHasLowStamServerRpc");
            var tick = Method(type, "DoAIInterval");
            changed = 0;
            harmony.Patch(hit, transpiler: new HarmonyMethod(typeof(Scp966), nameof(HitTranspiler)));
            if (changed != 1) throw new InvalidOperationException($"expected one weight reset in Scp966.HitEnemy, changed {changed} (another SCP-966 version?)");
            harmony.Patch(lowStam, prefix: new HarmonyMethod(typeof(Scp966), nameof(LowStamPrefix)));
            harmony.Patch(tick, prefix: new HarmonyMethod(typeof(Scp966), nameof(TickPrefix)));
            Log.LogInfo("Patched Scp966.DoAIInterval, SendIfTargetHasLowStamServerRpc and HitEnemy: no attack without a target.");
        }

        static PlayerControllerB Target(object self) => (PlayerControllerB)target.GetValue(self);

        static bool TickPrefix(EnemyAI __instance)
        {
            try
            {
                int state = __instance.currentBehaviourStateIndex;
                if ((state != 1 && state != 2) || Target(__instance) != null) return true;
                __instance.agent.ResetPath();
                __instance.StartSearch(__instance.transform.position);
                __instance.SwitchToBehaviourClientRpc(0);
                return false;
            }
            catch (Exception e) { Fix.Log.LogError($"SCP-966's no-target check went wrong; its tick runs as before: {e}"); return true; }
        }

        static bool LowStamPrefix(EnemyAI __instance)
        {
            try { return Target(__instance) != null; }
            catch (Exception e) { Fix.Log.LogError($"SCP-966's no-target check went wrong; it runs as before: {e}"); return true; }
        }

        static IEnumerable<CodeInstruction> HitTranspiler(IEnumerable<CodeInstruction> code)
        {
            var list = new List<CodeInstruction>(code);
            var id = AccessTools.Field(typeof(PlayerControllerB), nameof(PlayerControllerB.playerClientId));
            for (int i = 0; i + 3 < list.Count; i++)
            {
                // ldarg.0; call get_Scp966TargetPlayer; ldfld playerClientId; ldc.r4 0; call SetWeightPlayerClientRpc
                if (list[i].operand is MethodInfo g && g == target.GetGetMethod() && list[i + 1].LoadsField(id)
                    && list[i + 3].operand is MethodInfo s && s == setWeight)
                {
                    list[i + 1] = new CodeInstruction(OpCodes.Nop).MoveLabelsFrom(list[i + 1]);
                    list[i + 3] = new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Scp966), nameof(ResetWeightIfTarget))).MoveLabelsFrom(list[i + 3]);
                    changed++;
                }
            }
            return list;
        }

        /// <summary>Stands in for this.SetWeightPlayerClientRpc(target.playerClientId, weight) at SCP-966's death: skipped with no target.</summary>
        static void ResetWeightIfTarget(object self, PlayerControllerB player, float weight)
        {
            if (player == null) return;
            setWeight.Invoke(self, new object[] { player.playerClientId, weight });
        }

        static Scp966 Fix => (Scp966)Array.Find(All, f => f is Scp966);
    }
}
