using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using GameNetcodeStuff;
using HarmonyLib;

namespace ModpackHarmonizer.Kills
{
    /// <summary>Who EverythingCanDieAlternative names for a hit made on a guest's machine (QUEUE 5it, 2026-12-11 play night: "dusan killed
    /// an urchin" while Dusan was dead; her words: "I was the only person alive and I didn't kill it").
    /// On a guest, ECDA batches the damage and sends it to the host in HealthManager.SendDamageBatch with PlayerClientId = the guest's own
    /// player, whatever made the hit (another monster, a trap, a falling object, a dead spectator's machine). The host then credits that
    /// player, and Hitmarker announces "killed by" them. This sets PlayerClientId to the player who really hit (ProcessHit's playerWhoHit)
    /// when there was one; with no player hitter it keeps ECDA's guess only while the guest's own player is alive (modded weapons may
    /// not pass the player), and sends 0 ("no player": the host's kill names nobody) when that player is dead.
    /// A transpiler on SendDamageBatch: the one <c>stfld HitData.PlayerClientId</c> becomes a call that stores the corrected id.</summary>
    internal static class EcdaHitter
    {
        static readonly Dictionary<int, PlayerControllerB> hitters = new Dictionary<int, PlayerControllerB>();
        static FieldInfo instanceIdField, playerField;
        internal static bool Active;

        internal static void Patch(Harmony harmony)
        {
            var process = Roster.Method("ECDA", "EverythingCanDieAlternative.HealthManager:ProcessHit");
            var send = Roster.Method("ECDA", "EverythingCanDieAlternative.HealthManager:SendDamageBatch");
            var hitData = process?.DeclaringType.GetNestedType("HitData", BindingFlags.Public | BindingFlags.NonPublic);
            instanceIdField = hitData?.GetField("EnemyInstanceId");
            playerField = hitData?.GetField("PlayerClientId");
            if (send == null || instanceIdField == null || playerField == null) { Plugin.Log.LogWarning("ECDA's hit batch isn't where it was in 1.1.83; guests' hits keep ECDA's own naming."); return; }
            harmony.Patch(process, prefix: new HarmonyMethod(typeof(EcdaHitter), nameof(ProcessHitPrefix)) { priority = Priority.First });
            harmony.Patch(send, transpiler: new HarmonyMethod(typeof(EcdaHitter), nameof(Transpiler)));
#if DEBUG
            EcdaHitTest.Start();
#endif
            Plugin.Log.LogInfo(Active
                ? "Patched EverythingCanDieAlternative's HealthManager.SendDamageBatch: a guest's hit names the player who made it, not whoever's machine saw it."
                : "Couldn't change EverythingCanDieAlternative's SendDamageBatch (its code changed); guests' hits keep ECDA's own naming.");
        }

        static void ProcessHitPrefix(EnemyAI enemy, PlayerControllerB playerWhoHit)
        {
            try
            {
                if (!Settings.On || enemy == null || playerWhoHit == null) return;
                hitters[enemy.GetInstanceID()] = playerWhoHit;
            }
            catch (Exception e) { Safety.Failed("recording ECDA's hitter", e); }
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var list = instructions.ToList();
            var at = list.FindAll(i => i.opcode == OpCodes.Stfld && i.operand is FieldInfo f && f == playerField);
            if (at.Count != 1) return list;
            var store = AccessTools.Method(typeof(EcdaHitter), nameof(Store)).MakeGenericMethod(playerField.DeclaringType);
            at[0].opcode = OpCodes.Call; at[0].operand = store;
            Active = true;
            return list;
        }

        /// <summary>Replaces <c>hitData.PlayerClientId = id</c> (the struct's address and ECDA's id are on the stack).</summary>
        static void Store<T>(ref T hitData, ulong ecdaId)
        {
            ulong id = ecdaId;
            try
            {
                if (Settings.On)
                {
                    int enemy = (int)instanceIdField.GetValueDirect(__makeref(hitData));
                    if (hitters.TryGetValue(enemy, out var who) && who != null) id = who.actualClientId;
                    else
                    {
                        var me = StartOfRound.Instance?.localPlayerController;
                        if (me == null || me.isPlayerDead || !me.isPlayerControlled) id = 0;
                    }
                    hitters.Remove(enemy);
                    if (id != ecdaId) Plugin.Log.LogInfo($"ECDA hit on enemy {enemy}: sent as player {id} instead of {ecdaId} (the player who really hit, or nobody).");
                }
            }
            catch (Exception e) { Safety.Failed("naming ECDA's hitter", e); id = ecdaId; }
            playerField.SetValueDirect(__makeref(hitData), id);
        }
    }
}
