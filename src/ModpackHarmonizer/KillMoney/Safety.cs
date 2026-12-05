using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.KillMoney
{
    /// <summary>The fix. MoneyForKills' postfix on EnemyAI.KillEnemy (LC_MoneyForKills.Patches.MoneyPatch.KillEnemyPatch) gets a prefix of
    /// ours that skips it, for that call only, unless the call is a real death (<see cref="Rule"/>). To know that:
    /// - a prefix on EnemyAI.KillEnemy at Priority.First (before MoneyForKills) notes isEnemyDead and whether the game will only despawn it
    ///   (destroy and enemyType.canBeDestroyed: the base method then only calls NetworkObject.Despawn and never sets isEnemyDead); a
    ///   finalizer takes the note off again. Subclass overrides (HoarderBugAI etc.) call the base method, which is where both patches are;
    /// - prefixes with finalizers on KillEnemyOnOwnerClient (notes overrideDestroy), SandWormAI.OnCollideWithEnemy and
    ///   KillLocalPlayer.OnTriggerEnter (the two game paths where something kills an enemy by despawning it) mark the calls inside them;
    /// - every enemy MoneyForKills paid for is remembered, so it never pays twice for one.
    /// Every game runs this (MoneyForKills pays on every game). A despawn runs KillEnemy only on the host, so MoneyForKills paid only the
    /// host's terminal there: when it pays for one (a real death that despawns), the host sends its credits to everyone with the game's
    /// own Terminal.SyncGroupCreditsClientRpc. Any error of ours lets MoneyForKills pay as before.</summary>
    internal static class Safety
    {
        internal static string Off;

        const string MfkType = "LC_MoneyForKills.Patches.MoneyPatch", MfkMethod = "KillEnemyPatch";

        class Note { internal EnemyAI Enemy; internal bool WasDead, Despawn; }

        static readonly List<Note> calls = new List<Note>();
        static readonly List<EnemyAI> overrideDestroy = new List<EnemyAI>();
        static int killedBySomething;
        static readonly HashSet<int> paid = new HashSet<int>();
        /// <summary>Set by our prefix on MoneyForKills' method for its postfix: it paid for a despawn on the host.</summary>
        static bool syncAfter;

        internal static void Setup(Harmony harmony)
        {
            try
            {
                var type = AccessTools.TypeByName(MfkType);
                var mfk = type == null ? null : AccessTools.Method(type, MfkMethod);
                var p = mfk?.GetParameters();
                if (mfk == null || !mfk.IsStatic || p.Length != 1 || p[0].ParameterType != typeof(EnemyAI))
                    throw new MissingMethodException($"{MfkType}.{MfkMethod}(EnemyAI) wasn't found (a MoneyForKills version this part doesn't know)");
                var killEnemy = AccessTools.DeclaredMethod(typeof(EnemyAI), nameof(EnemyAI.KillEnemy)) ?? throw new MissingMethodException("EnemyAI.KillEnemy");
                var onOwner = AccessTools.DeclaredMethod(typeof(EnemyAI), nameof(EnemyAI.KillEnemyOnOwnerClient)) ?? throw new MissingMethodException("EnemyAI.KillEnemyOnOwnerClient");
                var worm = AccessTools.DeclaredMethod(typeof(SandWormAI), nameof(SandWormAI.OnCollideWithEnemy));
                var trigger = AccessTools.DeclaredMethod(typeof(KillLocalPlayer), nameof(KillLocalPlayer.OnTriggerEnter));

                // MoneyForKills' method first, KillEnemy last (Harmony then builds KillEnemy's replacement after it: see the quota part's trap)
                harmony.Patch(mfk, prefix: new HarmonyMethod(typeof(Safety), nameof(PaysOnlyForRealDeaths)) { priority = Priority.First },
                    postfix: new HarmonyMethod(typeof(Safety), nameof(SyncCreditsAfterDespawn)));
                harmony.Patch(onOwner, prefix: new HarmonyMethod(typeof(Safety), nameof(OwnerKillStarts)) { priority = Priority.First },
                    finalizer: new HarmonyMethod(typeof(Safety), nameof(OwnerKillEnds)));
                foreach (var m in new[] { worm, trigger })
                    if (m != null) harmony.Patch(m, prefix: new HarmonyMethod(typeof(Safety), nameof(KillingStarts)) { priority = Priority.First }, finalizer: new HarmonyMethod(typeof(Safety), nameof(KillingEnds)));
                    else Plugin.Log.LogWarning("SandWormAI.OnCollideWithEnemy or KillLocalPlayer.OnTriggerEnter wasn't found, so an enemy eaten by the Earth Leviathan or killed by a kill trigger doesn't pay.");
                harmony.Patch(killEnemy, prefix: new HarmonyMethod(typeof(Safety), nameof(KillEnemyStarts)) { priority = Priority.First, before = new[] { Plugin.MoneyForKillsGuid } },
                    finalizer: new HarmonyMethod(typeof(Safety), nameof(KillEnemyEnds)));
                Plugin.Log.LogInfo($"Patched {type.Name}.{MfkMethod} (MoneyForKills): it pays only for real deaths, once per enemy.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"The kill money part couldn't be set up, so it's off. MoneyForKills pays as before: {e}");
                Off = "It's OFF, because it couldn't be set up (see the log). MoneyForKills pays for every KillEnemy call, as before.";
                try { harmony.UnpatchSelf(); } catch (Exception e2) { Plugin.Log.LogError($"Its patches couldn't be taken out again: {e2}"); }
            }
        }

        static void KillEnemyStarts(EnemyAI __instance, bool destroy)
        {
            try
            {
                if (__instance is null) { calls.Add(null); return; }
                calls.Add(new Note { Enemy = __instance, WasDead = __instance.isEnemyDead, Despawn = destroy && __instance.enemyType != null && __instance.enemyType.canBeDestroyed });
            }
            catch (Exception e) { calls.Add(null); Plugin.Log.LogError($"Noting a KillEnemy call went wrong; MoneyForKills pays as before this time: {e}"); }
        }

        static void KillEnemyEnds() { if (calls.Count > 0) calls.RemoveAt(calls.Count - 1); }

        static void OwnerKillStarts(EnemyAI __instance, bool overrideDestroy) => Safety.overrideDestroy.Add(overrideDestroy ? __instance : null);
        static void OwnerKillEnds() { if (overrideDestroy.Count > 0) overrideDestroy.RemoveAt(overrideDestroy.Count - 1); }

        static void KillingStarts() => killedBySomething++;
        static void KillingEnds() { if (killedBySomething > 0) killedBySomething--; }

        static Note NoteFor(EnemyAI enemy)
        {
            for (int i = calls.Count - 1; i >= 0; i--)
                if (calls[i] != null && ReferenceEquals(calls[i].Enemy, enemy)) return calls[i];
            return null;
        }

        static bool Leaving(EnemyAI enemy)
        {
            if (enemy.daytimeEnemyLeaving) return true;
            var tod = TimeOfDay.Instance;
            return enemy.enemyType.isDaytimeEnemy && enemy.isOutside && tod != null && tod.timeHasStarted && tod.normalizedTimeOfDay > enemy.enemyType.normalizedTimeInDayToLeave;
        }

        /// <summary>Prefix on MoneyForKills' KillEnemyPatch (a static method whose parameter is named __instance, so we read __args).</summary>
        static bool PaysOnlyForRealDeaths(object[] __args)
        {
            syncAfter = false;
            try
            {
                if (Off != null || __args == null || __args.Length < 1 || !(__args[0] is EnemyAI enemy) || !enemy) return true;
                var note = NoteFor(enemy);
                if (note == null) return true;   // not from a KillEnemy call we saw: as before
                int id = enemy.GetInstanceID();
                var call = new Rule.Call
                {
                    WasDead = note.WasDead,
                    DeadNow = enemy.isEnemyDead,
                    Despawn = note.Despawn,
                    KilledBySomething = killedBySomething > 0,
                    OverrideDestroy = overrideDestroy.Exists(e => ReferenceEquals(e, enemy)),
                    DestroyOnDeath = enemy.enemyType != null && enemy.enemyType.destroyOnDeath,
                    Leaving = enemy.enemyType != null && Leaving(enemy),
                    AlreadyPaid = paid.Contains(id),
                };
                string why = Rule.WhyNot(call);
                if (why != null)
                {
                    Plugin.Log.LogInfo($"{enemy.enemyType?.enemyName}: MoneyForKills doesn't pay, because {why}.");
                    return false;
                }
                if (paid.Count > 10000) paid.Clear();
                paid.Add(id);
                syncAfter = call.Despawn && !call.DeadNow && enemy.IsServer;
                return true;
            }
            catch (Exception e) { Plugin.Log.LogError($"Deciding MoneyForKills' payment went wrong, so it pays as before: {e}"); return true; }
        }

        /// <summary>Postfix on MoneyForKills' KillEnemyPatch: after it paid for a despawn (which runs on the host only), the host sends its
        /// credits to everyone, as the game does after a purchase. Guests' games ran nothing for that kill.</summary>
        static void SyncCreditsAfterDespawn(bool __runOriginal)
        {
            if (!syncAfter) return;
            syncAfter = false;
            try
            {
                if (!__runOriginal) return;
                var terminal = UnityEngine.Object.FindObjectOfType<Terminal>();
                if (terminal != null) terminal.SyncGroupCreditsClientRpc(terminal.groupCredits, -1);
            }
            catch (Exception e) { Plugin.Log.LogError($"Sending the host's credits to everyone went wrong: {e}"); }
        }
    }
}
