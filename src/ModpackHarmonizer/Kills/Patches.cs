using System;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.Kills
{
    /// <summary>The game methods we watch. Each one only records (who hit an enemy, where and when it died) and runs before any other
    /// mod's patch on the same method. None of them changes what the game or another mod does.</summary>
    internal static class Patches
    {
        internal static void Patch(Harmony harmony, Plan plan)
        {
            var first = Priority.First;
            harmony.Patch(AccessTools.DeclaredMethod(typeof(EnemyAI), nameof(EnemyAI.KillEnemy)), prefix: new HarmonyMethod(typeof(Patches), nameof(KillEnemyPrefix)) { priority = first });
            harmony.Patch(AccessTools.DeclaredMethod(typeof(EnemyAI), nameof(EnemyAI.HitEnemy)), prefix: new HarmonyMethod(typeof(Patches), nameof(HitPrefix)) { priority = first });
            harmony.Patch(AccessTools.DeclaredMethod(typeof(EnemyAI), nameof(EnemyAI.HitEnemyOnLocalClient)), prefix: new HarmonyMethod(typeof(Patches), nameof(HitPrefix)) { priority = first });
            // EverythingCanDieAlternative can kill on a hit before the game's own HitEnemy runs on the host
            if (plan.Installed.Contains("ECDA"))
                foreach (var at in new[] { "EverythingCanDieAlternative.HealthManager:ProcessHit", "EverythingCanDieAlternative.HealthManager:ProcessDamageDirectly" })
                    if (Roster.Method("ECDA", at) is System.Reflection.MethodInfo m)
                        harmony.Patch(m, prefix: new HarmonyMethod(typeof(Patches), nameof(EcdaHitPrefix)) { priority = first });
            if (plan.Installed.Contains("ECDA"))
                try { EcdaHitter.Patch(harmony); }
                catch (Exception e) { Plugin.Log.LogWarning($"Couldn't fix who EverythingCanDieAlternative names for a guest's hit (the rest of this part still works): {e.Message}"); }
            harmony.Patch(AccessTools.DeclaredMethod(typeof(StartOfRound), "Start"), postfix: new HarmonyMethod(typeof(Patches), nameof(LobbyPostfix)) { priority = Priority.Last });
            if (plan.Lines.Count > 0)
                harmony.Patch(AccessTools.DeclaredMethod(typeof(PlayerControllerB), nameof(PlayerControllerB.ConnectClientToPlayerObject)), postfix: new HarmonyMethod(typeof(Net), nameof(Net.Init)));
        }

        static int day = int.MinValue;

        /// <summary>A new day (or lobby): forget the last one.</summary>
        static void NewDay()
        {
            int seed = StartOfRound.Instance != null ? StartOfRound.Instance.randomMapSeed : 0;
            if (seed == day) return;
            day = seed;
            Deaths.Clear();
        }

        static void KillEnemyPrefix(EnemyAI __instance)
        {
            try
            {
                if (!Settings.On || __instance is null || __instance.isEnemyDead) return;
                NewDay();
                Deaths.Died(__instance);
            }
            catch (Exception e) { Safety.Failed("recording a death", e); }
        }

        static void HitPrefix(EnemyAI __instance, PlayerControllerB playerWhoHit)
        {
            try
            {
                if (!Settings.On || playerWhoHit is null) return;
                NewDay();
                Deaths.Hit(__instance, playerWhoHit);
            }
            catch (Exception e) { Safety.Failed("recording a hit", e); }
        }

        static void EcdaHitPrefix(object[] __args)
        {
            try
            {
                if (!Settings.On || __args == null || __args.Length < 3) return;
                NewDay();
                Deaths.Hit(__args[0] as EnemyAI, __args[2] as PlayerControllerB);
            }
            catch (Exception e) { Safety.Failed("recording a hit", e); }
        }

        static void LobbyPostfix()
        {
            try
            {
                NewDay();
                if (Session.IsHost) Support.CheckMods();
            }
            catch (Exception e) { Safety.Failed("checking the mods", e); }
        }
    }
}
