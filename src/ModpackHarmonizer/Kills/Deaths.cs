using System.Collections.Generic;
using System.Linq;
using GameNetcodeStuff;
using UnityEngine;

namespace ModpackHarmonizer.Kills
{
    /// <summary>Where and when each enemy died, and whether a player hit it just before. Every player's game keeps its own record,
    /// because hits and deaths reach every game. Patches.cs feeds it, before any other mod's patch on the same method runs.</summary>
    internal static class Deaths
    {
        /// <summary>A player who hit the enemy this many seconds before it died counts as its killer.</summary>
        internal const float PlayerWindow = 5f;
        /// <summary>Enhanced Monsters, SellBodies and EverythingCanDie all hide dead enemies here.</summary>
        internal static readonly Vector3 Void = new Vector3(-10000f, -10000f, -10000f);

        internal class Death
        {
            internal EnemyAI Enemy;
            internal Vector3 Where;
            internal float When;
            internal bool ByPlayer;
        }

        static readonly Dictionary<int, Death> died = new Dictionary<int, Death>();
        static readonly Dictionary<int, float> playerHit = new Dictionary<int, float>();

        internal static bool InVoid(Vector3 p) => (p - Void).sqrMagnitude < 500f * 500f;

        internal static void Hit(EnemyAI enemy, PlayerControllerB player)
        {
            if (enemy is null || player is null || enemy.isEnemyDead) return;
            playerHit[enemy.GetInstanceID()] = Time.time;
        }

        static bool PlayerHitRecently(EnemyAI enemy) => playerHit.TryGetValue(enemy.GetInstanceID(), out float t) && Time.time - t <= PlayerWindow;

        /// <summary>Called as KillEnemy starts, on every game. Only the first call counts.</summary>
        internal static void Died(EnemyAI enemy)
        {
            if (enemy is null || !enemy) return;
            int id = enemy.GetInstanceID();
            if (died.ContainsKey(id)) return;
            var pos = enemy.transform.position;
            if (InVoid(pos)) return; // already hidden: there's nowhere better to put things
            if (died.Count > 300) Forget();
            died[id] = new Death { Enemy = enemy, Where = pos, When = Time.time, ByPlayer = PlayerHitRecently(enemy) };
        }

        internal static Death Of(EnemyAI enemy) => enemy is null ? null : died.TryGetValue(enemy.GetInstanceID(), out var d) ? d : null;

        /// <summary>Whether a player killed it. Before it has died (GetLootForKills pays just before), whether a player has just hit it.</summary>
        internal static bool ByPlayer(EnemyAI enemy) => Of(enemy)?.ByPlayer ?? PlayerHitRecently(enemy);

        /// <summary>The latest death in the last few seconds of an enemy that's now hidden in the void, or gone.</summary>
        internal static Death LatestHidden(float seconds) => died.Values
            .Where(d => Time.time - d.When <= seconds && (!d.Enemy || InVoid(d.Enemy.transform.position)))
            .OrderByDescending(d => d.When).FirstOrDefault();

        /// <summary>Old records of enemies that are gone.</summary>
        static void Forget()
        {
            foreach (var id in died.Where(kv => !kv.Value.Enemy && Time.time - kv.Value.When > 60f).Select(kv => kv.Key).ToList()) { died.Remove(id); playerHit.Remove(id); }
            foreach (var id in playerHit.Where(kv => Time.time - kv.Value > 60f && !died.ContainsKey(kv.Key)).Select(kv => kv.Key).ToList()) playerHit.Remove(id);
        }

        /// <summary>A new round: nothing from the last one matters.</summary>
        internal static void Clear()
        {
            died.Clear();
            playerHit.Clear();
            Rewards.Clear();
            Holds.Clear();
        }
    }
}
