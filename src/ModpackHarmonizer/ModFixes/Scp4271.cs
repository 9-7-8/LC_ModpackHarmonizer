using System;
using System.Collections.Generic;
using System.Reflection;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>HeavyItemSCPs 2.0.0 (ProjectSCP), SCP-427-1 (HeavyItemSCPs.SCP.SCP427.SCP4271AI): when it hits the local player hard
    /// enough to throw them, OnCollideWithPlayer calls FreezePlayer(player, 2f), which starts a coroutine that sets the player's
    /// disableInteract, disableLookInput and disableMoveInput, waits 2 seconds, then clears them. SCP4271AI.KillEnemy calls
    /// StopAllCoroutines, so killing it inside those 2 seconds stops that coroutine before it clears the flags: the player can't move,
    /// look or interact until they're revived at the end of the day (live play 2026-12-05, queue 5dv; even the spectator camera
    /// was stuck). The fix: a postfix on FreezePlayer notes which player it froze and until when; postfixes on KillEnemy and OnDestroy
    /// (destroying also stops the coroutine) clear the three flags for each player whose freeze was still running, only if they're still
    /// set and no other SCP-427-1's freeze on that player is still running (that one clears them itself). It runs where FreezePlayer
    /// ran: the hit player's own game.</summary>
    internal class Scp4271 : ModFix
    {
        internal override string Title => "SCP-427-1";
        internal override string Id => "scp4271";
        internal override string ModGuid => "ProjectSCP.HeavyItemSCPs";
        internal override string ModName => "HeavyItemSCPs";
        internal override string Description => "HeavyItemSCPs (ProjectSCP), SCP-427-1: when it throws you, it freezes you for 2 seconds; killing it during those 2 seconds cancelled the unfreeze, so you couldn't move, look around or use anything until you were revived. With this on, killing it unfreezes the player it was holding still.";
        internal override string MenuText => "SCP-427-1 (HeavyItemSCPs): killing it right after it threw someone no longer leaves them frozen until they're revived.";

        sealed class Freeze { internal UnityEngine.Object Owner; internal PlayerControllerB Player; internal float Until; }
        static readonly List<Freeze> freezes = new List<Freeze>();
        static int told;

        protected override void Apply(Harmony harmony)
        {
            var type = ModType("HeavyItemSCPs.SCP.SCP427.SCP4271AI");
            var freeze = Declared(type, "FreezePlayer", new[] { typeof(PlayerControllerB), typeof(float) });
            var kill = Declared(type, "KillEnemy", new[] { typeof(bool) });
            var destroy = Declared(type, "OnDestroy", Type.EmptyTypes);
            freezes.Clear();
            harmony.Patch(freeze, postfix: new HarmonyMethod(typeof(Scp4271), nameof(FreezePostfix)));
            harmony.Patch(kill, postfix: new HarmonyMethod(typeof(Scp4271), nameof(KillPostfix)));
            harmony.Patch(destroy, postfix: new HarmonyMethod(typeof(Scp4271), nameof(DestroyPostfix)));
            Log.LogInfo("Patched SCP4271AI.FreezePlayer, KillEnemy and OnDestroy: killing SCP-427-1 unfreezes the player it froze.");
        }

        /// <summary>Only SCP4271AI's own method (never EnemyAI's, which every enemy shares).</summary>
        static MethodInfo Declared(Type t, string name, Type[] args)
            => AccessTools.DeclaredMethod(t, name, args) ?? throw new MissingMethodException(t.FullName, name);

        static void FreezePostfix(EnemyAI __instance, PlayerControllerB player, float freezeTime)
        {
            if (Fix.Off != null || __instance == null || player == null) return;
            try
            {
                float now = Time.time;
                freezes.RemoveAll(f => f.Owner == null || f.Player == null || f.Until <= now);
                freezes.Add(new Freeze { Owner = __instance, Player = player, Until = now + freezeTime });
            }
            catch (Exception e) { Fix.Log.LogError($"Noting SCP-427-1's freeze went wrong; this freeze isn't watched: {e}"); }
        }

        static void KillPostfix(EnemyAI __instance) => Release(__instance, "killed");
        static void DestroyPostfix(EnemyAI __instance) => Release(__instance, "removed");

        static void Release(EnemyAI owner, string how)
        {
            if (Fix.Off != null || freezes.Count == 0) return;
            try
            {
                float now = Time.time;
                var cut = new List<PlayerControllerB>();
                for (int i = freezes.Count - 1; i >= 0; i--)
                {
                    var f = freezes[i];
                    // "== null" is meant: an SCP-427-1 already destroyed counts as gone too
                    if (f.Owner != null && !ReferenceEquals(f.Owner, owner)) continue;
                    if (ReferenceEquals(f.Owner, owner) && f.Player != null && f.Until > now) cut.Add(f.Player);
                    freezes.RemoveAt(i);
                }
                foreach (var player in cut)
                {
                    if (freezes.Exists(f => f.Player == player && f.Until > now)) continue;   // another one's freeze still runs and clears them
                    if (!player.disableInteract && !player.disableLookInput && !player.disableMoveInput) continue;
                    player.disableInteract = false;
                    player.disableMoveInput = false;
                    player.disableLookInput = false;
                    if (told++ < 20) Fix.Log.LogInfo($"SCP-427-1 was {how} while it held {player.playerUsername} still; unfroze them (its own unfreeze was cancelled).");
                }
            }
            catch (Exception e) { Fix.Log.LogError($"Unfreezing the player SCP-427-1 held still went wrong: {e}"); }
        }

        static Scp4271 Fix => (Scp4271)Array.Find(All, f => f is Scp4271);
    }
}
