using System;
using System.Linq;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>LethalHands 23.0.2 (SlapItNow). Queue 5cx, her words: "the lethal hands mod ... should let you hit tulip snakes".
    /// Code read: LethalHands.LethalHands.PunchThrow sweeps a 0.8 m sphere from the camera straight ahead for PunchRange (1.2 m by
    /// default), and hits only the first thing it can hit. The vanilla shovel (Shovel.HitShovel, v81) sweeps the same sphere from 0.35 m
    /// left of the camera for 1.5 m and hits everything in it. The Tulip Snake's only hitbox (FlowerSnakeEnemy prefab, child "Collider":
    /// layer 19, a 0.69 x 0.60 x 0.69 m trigger box centred 0.19 m above the ground) is the smallest and lowest of any monster: with the
    /// camera about 2.36 m up, a punch only reaches a snake on the ground right at your feet while looking almost straight down, where
    /// a shovel reaches it ~1.6 m away. And a snake on a friend's head sits behind the friend, whom the punch hits first and stops at.
    /// A snake on your own head is hit already (LethalHands' PunchOffClingersChance).
    /// The fix: a postfix on PunchThrow (only the local player's punch runs it). If the punch didn't hit a Tulip Snake, it sweeps the
    /// shovel's shape (origin, radius, 1.5 m, the shovel's layer mask, the shovel's line-of-sight and ship-door checks) and hits the
    /// nearest living Tulip Snake there (not one clinging to you: LethalHands' own setting decides those) through its
    /// EnemyAICollisionDetect, with LethalHands' own punch force (-22), exactly as LethalHands' punch calls it, so the damage, the sync
    /// and other mods' handling of a punch (EverythingCanDie's health, Coroner, kill money) are all LethalHands' own. Nothing else
    /// changes: other monsters, players, items and the punch's range for them stay LethalHands'.</summary>
    internal class TulipPunch : ModFix
    {
        internal override string Title => "LethalHands tulip snakes";
        internal override string Id => "tulippunch";
        internal override string ModGuid => "SlapitNow.LethalHands";
        internal override string ModName => "LethalHands";
        internal override string Description => "LethalHands' punches hardly ever reached a Tulip Snake: the snake's hitbox is tiny and low, the punch reaches less far and lower than a shovel, and it stops at the first thing it hits (a friend the snake is riding). With this on, a punch that didn't hit a Tulip Snake also hits the nearest one a shovel swing would reach, with LethalHands' own punch. Other monsters and players are punched exactly as before.";
        internal override string MenuText => "LethalHands: a punch hits a Tulip Snake wherever a shovel swing would, as a punch (LethalHands' own damage). Everything else is punched as before."
            + (Fix.told > 0 ? $" Extra snake hits this session: {Fix.told}." : "");

        // the punch force LethalHands uses (its EnemyAI.HitEnemyOnLocalClient prefix turns it into its punch damage)
        const int PunchForce = -22;
        // Shovel.HitShovel (v81): its shovelMask, origin offset, radius and reach
        const int ShovelMask = 1084754248;
        const float ShovelOffset = -0.35f, ShovelRadius = 0.8f, ShovelReach = 1.5f;

        static bool punching, snakeHit;
        int told;

        protected override void Apply(Harmony harmony)
        {
            var hands = ModType("LethalHands.LethalHands");
            var punch = AccessTools.DeclaredMethod(hands, "PunchThrow", Type.EmptyTypes) ?? throw new MissingMethodException("LethalHands.LethalHands", "PunchThrow()");
            var hit = AccessTools.DeclaredMethod(typeof(EnemyAI), nameof(EnemyAI.HitEnemyOnLocalClient)) ?? throw new MissingMethodException("EnemyAI", "HitEnemyOnLocalClient");
            // first, so it sees LethalHands' punch before LethalHands' own prefix (which skips the original)
            harmony.Patch(hit, prefix: new HarmonyMethod(typeof(TulipPunch), nameof(HitPrefix)) { priority = Priority.First });
            harmony.Patch(punch, prefix: new HarmonyMethod(typeof(TulipPunch), nameof(PunchPrefix)), postfix: new HarmonyMethod(typeof(TulipPunch), nameof(PunchPostfix)),
                finalizer: new HarmonyMethod(typeof(TulipPunch), nameof(PunchFinalizer)));
            Log.LogInfo("Patched LethalHands' PunchThrow: a punch hits a Tulip Snake where a shovel would.");
        }

        static void HitPrefix(EnemyAI __instance, int force)
        {
            if (punching && force == PunchForce && __instance is FlowerSnakeEnemy) snakeHit = true;
        }

        static void PunchPrefix() { punching = true; snakeHit = false; }

        static Exception PunchFinalizer(Exception __exception) { punching = false; return __exception; }

        static void PunchPostfix()
        {
            punching = false;
            if (Fix.Off != null || snakeHit) return;
            try
            {
                var player = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
                if (player == null || player.gameplayCamera == null || StartOfRound.Instance == null) return;
                var cam = player.gameplayCamera.transform;
                var hits = Physics.SphereCastAll(cam.position + cam.right * ShovelOffset, ShovelRadius, cam.forward, ShovelReach, ShovelMask, QueryTriggerInteraction.Collide);
                foreach (var h in hits.OrderBy(h => h.distance))
                {
                    if (h.transform == null || !h.transform.TryGetComponent<EnemyAICollisionDetect>(out var detect)) continue;
                    if (!(detect.mainScript is FlowerSnakeEnemy snake) || snake.isEnemyDead || snake.clingingToPlayer == player) continue;
                    // the shovel's own checks: nothing solid in between, and not through the closed ship doors
                    if (h.point != Vector3.zero && Physics.Linecast(cam.position, h.point, out _, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) continue;
                    if (StartOfRound.Instance.hangarDoorsClosed && snake.isInsidePlayerShip != player.isInHangarShipRoom) continue;
                    ((IHittable)detect).Hit(PunchForce, cam.forward, player, true, -1);
                    if (Fix.told++ < 20) Fix.Log.LogInfo("The punch missed the Tulip Snake LethalHands' own reach couldn't get to; it hits it as a shovel would.");
                    return;
                }
            }
            catch (Exception e) { Fix.Log.LogError($"Hitting a Tulip Snake with a punch went wrong; the punch stays as LethalHands made it: {e}"); }
        }

        static TulipPunch Fix => (TulipPunch)Array.Find(All, f => f is TulipPunch);
    }
}
