using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace ModpackHarmonizer.Kills
{
    /// <summary>Keeps a dead enemy until SellBodies has spawned its body and DeathAnimations' animation has ended, then lets the
    /// mod that removes it carry on as usual. Body Remover, EverythingCanDieAlternative and EverythingCanDie (TheFluff) each remove
    /// or hide dead enemies after their own short wait; this only makes that wait longer, for those enemies.</summary>
    internal static class Holds
    {
        /// <summary>SellBodies spawns its body in a coroutine on the enemy, so it never comes if the enemy is removed first.</summary>
        static readonly Dictionary<int, float> bodyDue = new Dictionary<int, float>();
        static readonly Dictionary<int, float> heldSince = new Dictionary<int, float>();
        static readonly Dictionary<int, float> animSeen = new Dictionary<int, float>();
        const float Margin = 0.5f;

        static FieldInfo sbCurrentEnemy;
        static PropertyInfo sbCfg, sbDelay;
        static IDictionary daControllers;
        static readonly Type[] animated = { typeof(JesterAI), typeof(RadMechAI), typeof(DressGirlAI), typeof(ClaySurgeonAI), typeof(BlobAI), typeof(SpringManAI), typeof(PufferAI) };

        internal static void Clear() { bodyDue.Clear(); heldSince.Clear(); animSeen.Clear(); }

        internal static void Patch(Harmony harmony, Plan plan)
        {
            if (!plan.Bodies && !plan.Animations) return;
            if (plan.Bodies)
            {
                sbCurrentEnemy = Roster.Field("SellBodies", "SellBodies.Patches.KillEnemyServerRpcPatcher:currentEnemy");
                sbCfg = Roster.Property("SellBodies", "SellBodies.Plugin:cfg");
                sbDelay = Roster.Property("SellBodies", "CleaningCompany.Misc.PluginConfig:BODY_SPAWN_DELAY");
                var spawn = Roster.Method("SellBodies", "SellBodies.Patches.KillEnemyServerRpcPatcher:SpawnScrapBody");
                if (spawn != null && sbCurrentEnemy != null && sbCfg != null && sbDelay != null)
                    harmony.Patch(spawn, postfix: new HarmonyMethod(typeof(Holds), nameof(BodyStarted)));
                else Plugin.Log.LogWarning("SellBodies' body timing couldn't be found, so removers won't wait for its bodies.");
            }
            if (plan.Animations)
            {
                var f = Roster.Field("DeathAnimations", "deathanimations.Plugin:Controllers");
                daControllers = f?.GetValue(null) as IDictionary;
                if (daControllers == null) Plugin.Log.LogWarning("DeathAnimations' animations couldn't be found, so removers won't wait for them.");
            }
            var wrap = new HarmonyMethod(typeof(Holds), nameof(WrapEcda));
            if (plan.Installed.Contains("ECDA"))
                foreach (var at in new[] { "EverythingCanDieAlternative.HealthManager:WaitForDeathAnimationAndDespawn", "EverythingCanDieAlternative.Patches:HandleSpikeKillCleanup" })
                    if (Roster.Method("ECDA", at) is MethodInfo m) harmony.Patch(m, postfix: wrap);
            if (plan.Installed.Contains("TheFluffECD") && Roster.Method("TheFluffECD", "EverythingCanDie.Patches:MoveBody") is MethodInfo move)
                harmony.Patch(move, postfix: new HarmonyMethod(typeof(Holds), nameof(WrapFluff)));
            if (plan.Installed.Contains("BodyRemover") && Roster.Method("BodyRemover", "CleanEnemies.Patches.UpdateListLoop:CheckIfDespawn") is MethodInfo check)
                harmony.Patch(check, prefix: new HarmonyMethod(typeof(Holds), nameof(BodyRemoverPrefix)));
        }

        // ---------------- SellBodies ----------------

        static void BodyStarted(object[] __args)
        {
            var enemy = __args?.OfType<EnemyAI>().FirstOrDefault();
            if (enemy is null || !enemy || !enemy.IsHost) return;
            // SellBodies only remembers the last enemy it started on; if that's this one, its body is coming
            if (!(sbCurrentEnemy.GetValue(null) is ulong current) || current != enemy.NetworkObjectId) return;
            int id = enemy.GetInstanceID();
            if (bodyDue.ContainsKey(id)) return;
            float delay = sbDelay.GetValue(sbCfg.GetValue(null)) is float d ? d : 4f;
            bodyDue[id] = Time.time + delay;
        }

        static bool BodyComing(EnemyAI enemy, float remaining)
        {
            if (!bodyDue.TryGetValue(enemy.GetInstanceID(), out float due)) return false;
            return Time.time + remaining < due + Margin;
        }

        // ---------------- DeathAnimations ----------------

        /// <summary>DeathAnimations swapped in its animations, it died, and the animation hasn't ended.</summary>
        internal static bool Animating(EnemyAI enemy)
        {
            if (daControllers == null || !enemy.isEnemyDead || !animated.Any(t => t.IsInstanceOfType(enemy))) return false;
            var animator = enemy.creatureAnimator;
            if (animator == null || !animator.isActiveAndEnabled || !ContainsValue(animator.runtimeAnimatorController)) return false;
            int id = enemy.GetInstanceID();
            // died while we weren't recording (turned off): count from when we first saw it dead
            if (!animSeen.TryGetValue(id, out float seen)) animSeen[id] = seen = Deaths.Of(enemy)?.When ?? Time.time;
            float since = Time.time - seen;
            if (since > 20f) return false; // never forever
            if (since < 0.5f || animator.IsInTransition(0)) return true;
            return animator.GetCurrentAnimatorStateInfo(0).normalizedTime < 1f;
        }

        static bool ContainsValue(RuntimeAnimatorController c)
        {
            if (c == null) return false;
            foreach (var v in daControllers.Values) if (ReferenceEquals(v, c)) return true;
            return false;
        }

        // ---------------- holding ----------------

        /// <summary>Whether the enemy has to stay a bit longer. remaining = how long the remover would still wait by itself.</summary>
        internal static bool Hold(EnemyAI enemy, float remaining, bool onlyBlobForBodies, string remover)
        {
            try
            {
                if (!Settings.On || enemy is null || !enemy) return false;
                bool body = Plan.Current.Bodies && (!onlyBlobForBodies || enemy is BlobAI) && BodyComing(enemy, remaining);
                bool anim = Plan.Current.Animations && Animating(enemy);
                int id = enemy.GetInstanceID();
                if (body || anim)
                {
                    if (!heldSince.ContainsKey(id))
                    {
                        heldSince[id] = Time.time;
                        Plugin.Log.LogInfo($"Keeping the dead {enemy.enemyType?.enemyName} from {remover}: {(body ? "SellBodies' body hasn't spawned" : "its death animation is playing")}.");
                    }
                    return true;
                }
                if (heldSince.TryGetValue(id, out float since))
                {
                    heldSince.Remove(id);
                    Plugin.Log.LogInfo($"{remover} can have the dead {enemy.enemyType?.enemyName} now (kept {Time.time - since:0.0} s longer).");
                }
                return false;
            }
            catch (Exception e)
            {
                Safety.Failed("keeping a dead enemy", e);
                return false; // the remover carries on as usual
            }
        }

        static void WrapEcda(ref IEnumerator __result, object[] __args) => Wrap(ref __result, __args, false, "EverythingCanDieAlternative");
        static void WrapFluff(ref IEnumerator __result, object[] __args) => Wrap(ref __result, __args, true, "EverythingCanDie");

        static void Wrap(ref IEnumerator __result, object[] __args, bool fluff, string remover)
        {
            var enemy = __args?.OfType<EnemyAI>().FirstOrDefault();
            if (__result != null && !(enemy is null)) __result = Waiting(__result, enemy, fluff, remover);
        }

        /// <summary>Runs the remover's own coroutine, and after each of its waits, keeps waiting while the enemy has to stay. It checks after
        /// the wait, not before: EverythingCanDie starts its 0.1 s wait before SellBodies has started on the body. It stops if the enemy was
        /// removed meanwhile (SellBodies removes Blobs itself), because the rest of it would only fail on a missing object.</summary>
        static IEnumerator Waiting(IEnumerator inner, EnemyAI enemy, bool fluff, string remover)
        {
            while (inner.MoveNext())
            {
                object step = inner.Current;
                yield return step;
                if (step is WaitForSeconds)
                {
                    bool held = false;
                    while (Hold(enemy, 0f, fluff, remover)) { held = true; yield return null; }
                    if (held && !enemy) yield break;
                }
            }
        }

        /// <summary>Body Remover despawns an enemy once it has been on its list for "Time Until Removed". While one has to stay, its time
        /// on the list is moved forward a frame at a time, so it's removed as soon as it may be.</summary>
        static void BodyRemoverPrefix()
        {
            try
            {
                if (!Settings.On || (bodyDue.Count == 0 && daControllers == null)) return;
                var list = Roster.Field("BodyRemover", "CleanEnemies.CleanEnemies:Despawnlist")?.GetValue(null) as Dictionary<NetworkObject, float>;
                if (list == null || list.Count == 0) return;
                float clear = BodyRemoverTime(), now = Time.realtimeSinceStartup;
                List<NetworkObject> keep = null;
                foreach (var kv in list)
                {
                    if (kv.Key == null) continue;
                    float remaining = kv.Value + clear - now;
                    if (remaining > 0.1f) continue;
                    var enemy = kv.Key.GetComponent<EnemyAI>();
                    if (enemy != null && Hold(enemy, Mathf.Max(remaining, 0f), false, "Body Remover")) (keep = keep ?? new List<NetworkObject>()).Add(kv.Key);
                }
                if (keep != null) foreach (var k in keep) list[k] = now - clear + 0.1f;
            }
            catch (Exception e) { Safety.Failed("keeping a dead enemy from Body Remover", e); }
        }

        static float BodyRemoverTime()
        {
            var config = Roster.Info(Roster.Mod("BodyRemover"))?.Instance?.Config;
            return config != null && config.TryGetEntry<float>("General", "Time Until Removed", out var e) ? e.Value : 3f;
        }
    }
}
