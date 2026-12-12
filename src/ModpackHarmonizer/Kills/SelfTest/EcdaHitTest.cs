using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using GameNetcodeStuff;
using UnityEngine;

namespace ModpackHarmonizer.Kills
{
    /// <summary>Debug-only game test of EcdaHitter (QUEUE 5it), on a LAN guest started with --mh-ecda-test. Once the guest has landed
    /// and sees an enemy, it calls EverythingCanDieAlternative's HealthManager.ProcessHit three times, 0.5 s apart, with a tiny damage:
    /// 1 = hit by its own player (expected: its id), 2 = hit by nobody while alive (expected: its id, as ECDA did),
    /// 3 = after its player is killed, hit by nobody (expected: 0). The host's log shows what arrived ("[HOST] Received hit message
    /// from client N: HitData(... PlayerClientId=X)"); this side logs "MH-ECDA STEP n expect X" for the comparison.</summary>
    internal class EcdaHitTest : MonoBehaviour
    {
        internal static void Start()
        {
            if (!Environment.GetCommandLineArgs().Contains("--mh-ecda-test")) return;
            var go = new GameObject("MH-EcdaHitTest") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<EcdaHitTest>();
            Plugin.Log.LogInfo("MH-ECDA test armed (guest side)");
        }

        bool started;

        void Update()
        {
            if (started) return;
            var sor = StartOfRound.Instance;
            if (sor == null || sor.IsServer || !sor.shipHasLanded || sor.localPlayerController == null) return;
            var enemy = FindObjectsOfType<EnemyAI>().FirstOrDefault(e => e != null && !e.isEnemyDead && e.enemyType != null);
            if (enemy == null) return;
            started = true;
            StartCoroutine(Run(enemy));
        }

        IEnumerator Run(EnemyAI enemy)
        {
            var hm = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("EverythingCanDieAlternative.HealthManager", false)).FirstOrDefault(t => t != null);
            var process = hm?.GetMethod("ProcessHit", BindingFlags.Public | BindingFlags.Static);
            if (process == null) { Plugin.Log.LogError("MH-ECDA FAIL no ProcessHit"); yield break; }
            var me = StartOfRound.Instance.localPlayerController;
            Plugin.Log.LogInfo($"MH-ECDA FACT guest id {me.actualClientId}, enemy {enemy.enemyType.enemyName} ({enemy.GetInstanceID()}), patch active {EcdaHitter.Active}");
            yield return new WaitForSeconds(0.5f);
            Plugin.Log.LogInfo($"MH-ECDA STEP 1 expect {me.actualClientId} (hit by own player)");
            process.Invoke(null, new object[] { enemy, 0.01f, me });
            yield return new WaitForSeconds(0.5f);
            Plugin.Log.LogInfo($"MH-ECDA STEP 2 expect {me.actualClientId} (hit by nobody, player alive)");
            process.Invoke(null, new object[] { enemy, 0.01f, null });
            yield return new WaitForSeconds(0.5f);
            me.KillPlayer(Vector3.zero);
            yield return new WaitForSeconds(2f);
            Plugin.Log.LogInfo($"MH-ECDA FACT player dead {me.isPlayerDead}");
            Plugin.Log.LogInfo("MH-ECDA STEP 3 expect 0 (hit by nobody, player dead)");
            process.Invoke(null, new object[] { enemy, 0.01f, null });
            yield return new WaitForSeconds(0.5f);
            Plugin.Log.LogInfo("MH-ECDA DONE");
        }
    }
}
