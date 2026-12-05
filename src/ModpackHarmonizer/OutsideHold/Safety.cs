using System;
using System.Collections;
using System.Collections.Generic;
using GameNetcodeStuff;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace ModpackHarmonizer.OutsideHold
{
    /// <summary>The hold, on the host only, in two places:
    /// (1) RoundManager.SpawnRandomOutsideEnemy, vanilla's hourly outside spawning, which every content mod (DawnLib, LethalLib, LethalLevelLoader
    /// moons) feeds: before the hour, a prefix sets spawningDisabled on the dangerous monsters of the moon's outside list, the way the game
    /// itself skips a monster, and a finalizer sets it back. Vanilla then picks among the rest (or spawns nothing).
    /// Only outside monsters are ever held (<see cref="Danger.IsOutsideMonster"/>); inside monsters are never touched.
    /// (2) Any other way a mod brings a monster in: a postfix on EnemyAI.Start (which every monster runs once, wherever it came from). Before
    /// the hour, a dangerous monster that appears outside (above y = -80, the game's own outside test) is despawned on the next frame (the
    /// game's own EnemyAI.OnDestroy then takes it off the enemy list and gives its power back). Not held: monsters placed in the moon's scene,
    /// monsters that appear within 10 m of a player or a body (a die roll, a mask taking over a body: something a player set off), and any
    /// monster on the Company moon or with the ship in orbit.</summary>
    internal static class Safety
    {
        internal static string Off;

        const float OutsideY = -80f, NearPlayer = 10f;
        static int lastToldHour = -1;

        internal static void Setup(Harmony harmony)
        {
            try
            {
                var outside = AccessTools.Method(typeof(RoundManager), "SpawnRandomOutsideEnemy") ?? throw new MissingMethodException("RoundManager.SpawnRandomOutsideEnemy");
                var start = AccessTools.Method(typeof(EnemyAI), nameof(EnemyAI.Start)) ?? throw new MissingMethodException("EnemyAI.Start");
                harmony.Patch(outside, prefix: new HarmonyMethod(typeof(Safety), nameof(HoldPrefix)) { priority = Priority.Last },
                    finalizer: new HarmonyMethod(typeof(Safety), nameof(HoldFinalizer)));
                harmony.Patch(start, postfix: new HarmonyMethod(typeof(Safety), nameof(StartPostfix)));
                Plugin.Log.LogInfo("Patched RoundManager.SpawnRandomOutsideEnemy and EnemyAI.Start: dangerous monsters wait for their hour outside.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"The outside-spawn hold couldn't be set up, so it's off. Monsters spawn as before: {e}");
                Off = "It's OFF, because it couldn't be set up (see the log). Monsters spawn as before.";
                try { harmony.UnpatchSelf(); } catch (Exception e2) { Plugin.Log.LogError($"Its patches couldn't be taken out again: {e2}"); }
            }
        }

        /// <summary>The in-game hour now (the day starts at 6:00), or -1 when there's no moon day running.</summary>
        static float HourNow()
        {
            var t = TimeOfDay.Instance; var sor = StartOfRound.Instance;
            if (t == null || sor == null || sor.inShipPhase || sor.currentLevel == null || !sor.currentLevel.spawnEnemiesAndScrap) return -1f;
            return 6f + t.normalizedTimeOfDay * t.numberOfHours;
        }

        internal static bool Holding(out float hour)
        {
            hour = HourNow();
            // An eclipse (EclipseWeather sets minOutsideEnemiesToSpawn) makes vanilla bring outside monsters from the first batch: no hold then.
            var rm = RoundManager.Instance;
            if (rm != null && rm.minOutsideEnemiesToSpawn > 0) return false;
            return hour >= 0f && hour < Plugin.Until.Value && NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;
        }

        static string Clock(float hour) => $"{(int)hour}:{(int)((hour - (int)hour) * 60):00}";

        static void HoldPrefix(RoundManager __instance, out List<EnemyType> __state)
        {
            __state = null;
            try
            {
                if (!Holding(out _)) return;
                foreach (var s in __instance.currentLevel.OutsideEnemies)
                {
                    var type = s?.enemyType;
                    if (type == null || type.spawningDisabled || !Danger.IsDangerous(type)) continue;
                    type.spawningDisabled = true;
                    (__state ??= new List<EnemyType>()).Add(type);
                }
                if (__state != null && __instance.currentHour != lastToldHour)
                {
                    lastToldHour = __instance.currentHour;
                    Plugin.Log.LogInfo($"Outside spawning at hour batch {__instance.currentHour}: held back until {Plugin.Until.Value}:00: " + string.Join(", ", __state.ConvertAll(t => t.enemyName)));
                }
            }
            catch (Exception e) { Plugin.Log.LogError($"Holding the outside spawns went wrong; this hour's outside spawns are as before: {e}"); RestoreAll(__state); __state = null; }
        }

        static Exception HoldFinalizer(Exception __exception, List<EnemyType> __state)
        {
            RestoreAll(__state);
            return __exception;
        }

        static void RestoreAll(List<EnemyType> held)
        {
            if (held == null) return;
            foreach (var type in held) if (type != null) type.spawningDisabled = false;
        }

        static void StartPostfix(EnemyAI __instance)
        {
            try
            {
                if (!Holding(out float hour)) return;
                var obj = __instance.thisNetworkObject ?? __instance.NetworkObject;
                if (obj == null || !obj.IsSpawned || obj.IsSceneObject == true) return;
                Vector3 at = __instance.transform.position;
                if (at.y <= OutsideY || __instance.isEnemyDead || NearAPlayer(at)) return;
                // Whether it's dangerous is decided a frame later, in Remove: during Start, DawnLib lends the type an outside flag
                // (see Danger.HoldReason).
                __instance.StartCoroutine(Remove(__instance, hour));
            }
            catch (Exception e) { Plugin.Log.LogError($"Checking a new monster went wrong; it stays: {e}"); }
        }

        static bool NearAPlayer(Vector3 at)
        {
            var players = StartOfRound.Instance?.allPlayerScripts;
            if (players == null) return false;
            foreach (PlayerControllerB p in players)
            {
                if (p == null) continue;
                if ((p.isPlayerControlled || p.isPlayerDead) && Vector3.Distance(p.transform.position, at) < NearPlayer) return true;
                if (p.deadBody != null && Vector3.Distance(p.deadBody.transform.position, at) < NearPlayer) return true;
            }
            return false;
        }

        static IEnumerator Remove(EnemyAI enemy, float hour)
        {
            yield return null;
            try
            {
                if (enemy == null) yield break;
                var obj = enemy.thisNetworkObject ?? enemy.NetworkObject;
                if (obj == null || !obj.IsSpawned || enemy.isEnemyDead) yield break;
                string why = Danger.HoldReason(enemy.enemyType);
                if (why == null) yield break;
                Plugin.Log.LogInfo($"Kept '{enemy.enemyType?.enemyName}' out: it appeared outside at {Clock(hour)}, before {Plugin.Until.Value}:00 (a mod other than the game's outside spawning brought it; held because it's {why}).");
                obj.Despawn(true);
            }
            catch (Exception e) { Plugin.Log.LogError($"Removing an early monster went wrong; it stays: {e}"); }
        }
    }
}
