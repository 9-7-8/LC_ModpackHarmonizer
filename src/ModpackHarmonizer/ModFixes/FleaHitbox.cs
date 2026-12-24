using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>The Snare Flea's hitbox (queue, 2026-12-23, build D33; her words: "the snare flea still has a weirdly awful hitbox").
    /// Read from the game (v81 prefab "Centipede" in sharedassets1, and the decompiled CentipedeAI): its only hitbox is the trigger
    /// BoxCollider on its child "CentipedeModel" (the AI's modelContainer, with the EnemyAICollisionDetect and a Rigidbody): size
    /// (1, 2.19, 1.44), centre (0, -0.09, 0.27), at a scale of 0.52 (0.62 x 0.84). In metres that's 0.52 wide, 1.14 tall and 0.75 long,
    /// running from 0.62 m below the flea's feet to 0.52 m above them, around its head. The body (bones Head, Body ... Body.003_end, the
    /// mesh's own bounds) runs about 1.7 m further back, and the box never moves with the animation: on the ceiling and on a face the
    /// model's pose moves away from it. So almost half the box is under the floor and most of the flea isn't in it.
    /// The fix, on every player's game for itself (nothing is sent): each Snare Flea gets a second hitbox that only takes hits: a child
    /// with its own kinematic Rigidbody and six trigger capsules along its spine bones, moved to the bones every frame after the flea's
    /// own LateUpdate (so after its model is placed on the floor, the ceiling or a head). Its component is an EnemyAICollisionDetect (a
    /// subclass), so shovels, LethalHands, the shotgun, Melee Fixes and anything else that hits through the game's own interface hit it the
    /// game's way (HitEnemyOnLocalClient, then the RPC). It never grabs anyone (its OnTriggerStay does nothing, and a prefix keeps other
    /// patches of OnTriggerStay off it), never hears noises and never touches other monsters: the game's own box still does all that, so
    /// the flea grabs you exactly as before. The shovel and shotgun count one hit per monster per swing or shot, so the two boxes never hit
    /// twice; a landmine's blast can find both (it kills a flea either way).
    /// With LethalHands, a punch that didn't hit a Snare Flea also hits the nearest one a shovel swing would reach (as the Tulip Snake
    /// part does): a punch stops at the first thing it hits, often the friend the flea is riding.</summary>
    internal class FleaHitbox : ModFix
    {
        internal override string Title => "Snare flea hitbox";
        internal override string Id => "fleahitbox";
        internal override string ModGuid => null;
        internal override string ModName => "the game's Snare Flea";
        internal override string Description => "The Snare Flea's hitbox is a small box around its head that reaches half a metre into the floor and doesn't follow its body on the ceiling or on a face, so most hits on it missed. With this on, every Snare Flea also gets a hitbox along its whole body that follows it on the floor, the ceiling and a player's head; shovels, punches and guns hit it the game's own way. It only takes hits: the flea grabs players exactly as before. With LethalHands, a punch also reaches a Snare Flea a shovel swing would (one on a friend's head, behind the friend). Each player's game does its own; nothing is sent. Off: as before.";
        internal override string MenuText => "Every Snare Flea gets a hitbox along its whole body that follows it on the floor, the ceiling and a player's head (the game's own box is small, half under the floor, and stays put). It only takes hits; grabbing is unchanged."
            + (Fix.made > 0 ? $" Snare fleas given one this session: {Fix.made}." : "")
            + (Fix.punched > 0 ? $" Extra punch hits: {Fix.punched}." : "");

        const string ThicknessKey = "Thickness";
        static ConfigEntry<float> thickness;

        // the spine, head first (the prefab's bone names)
        static readonly string[] Spine = { "Head", "Body", "Body.001", "Body.002", "Body.003", "Body.003_end" };
        // body radius and how far the head reaches ahead of its bone, in the bones' own units (the mesh: about 0.64 thick, 1.0 ahead
        // including the antennae)
        const float Radius = 0.6f, HeadAhead = 0.5f;
        internal const string LethalHandsGuid = "SlapitNow.LethalHands";
        const int PunchForce = -22;
        // Shovel.HitShovel (v81): its shovelMask, origin offset, radius and reach
        const int ShovelMask = 1084754248;
        const float ShovelOffset = -0.35f, ShovelRadius = 0.8f, ShovelReach = 1.5f;

        static readonly Dictionary<CentipedeAI, Box> boxes = new Dictionary<CentipedeAI, Box>();
        static bool punching, fleaHit;
        int made, punched, told, failed;

        protected override string[] BindMore(ConfigFile config, string section)
        {
            thickness = config.Bind(section, ThicknessKey, 1f, new ConfigDescription(
                "How thick the Snare Flea's new hitbox is: 1 = about as thick as its body with the tops of its legs (0.31 m round its spine at normal size), 2 = twice that. Works at once.",
                new AcceptableValueRange<float>(0.5f, 2f)));
            return new[] { section + "/" + ThicknessKey };
        }

        protected override void Apply(Harmony harmony)
        {
            var late = AccessTools.DeclaredMethod(typeof(CentipedeAI), "LateUpdate") ?? throw new MissingMethodException("CentipedeAI", "LateUpdate");
            var stay = AccessTools.DeclaredMethod(typeof(EnemyAICollisionDetect), "OnTriggerStay") ?? throw new MissingMethodException("EnemyAICollisionDetect", "OnTriggerStay");
            if (AccessTools.Field(typeof(CentipedeAI), nameof(CentipedeAI.modelContainer)) == null) throw new MissingFieldException("CentipedeAI", "modelContainer");
            harmony.Patch(late, postfix: new HarmonyMethod(typeof(FleaHitbox), nameof(LatePostfix)));
            harmony.Patch(stay, prefix: new HarmonyMethod(typeof(FleaHitbox), nameof(StayPrefix)) { priority = Priority.First });
            if (Chainloader.PluginInfos.ContainsKey(LethalHandsGuid))
            {
                var punch = AccessTools.DeclaredMethod(ModType("LethalHands.LethalHands"), "PunchThrow", Type.EmptyTypes) ?? throw new MissingMethodException("LethalHands.LethalHands", "PunchThrow()");
                var hit = AccessTools.DeclaredMethod(typeof(EnemyAI), nameof(EnemyAI.HitEnemyOnLocalClient)) ?? throw new MissingMethodException("EnemyAI", "HitEnemyOnLocalClient");
                harmony.Patch(hit, prefix: new HarmonyMethod(typeof(FleaHitbox), nameof(HitPrefix)) { priority = Priority.First });
                harmony.Patch(punch, prefix: new HarmonyMethod(typeof(FleaHitbox), nameof(PunchPrefix)), postfix: new HarmonyMethod(typeof(FleaHitbox), nameof(PunchPostfix)),
                    finalizer: new HarmonyMethod(typeof(FleaHitbox), nameof(PunchFinalizer)));
                Log.LogInfo("Snare fleas get a hitbox along their body; LethalHands' punches reach them as a shovel would.");
            }
            else Log.LogInfo("Snare fleas get a hitbox along their body.");
        }

        /// <summary>The new hitbox never grabs anyone, whatever else patches OnTriggerStay.</summary>
        static bool StayPrefix(EnemyAICollisionDetect __instance) => !(__instance is FleaHitDetect);

        static void LatePostfix(CentipedeAI __instance)
        {
            if (!boxes.TryGetValue(__instance, out var box))
            {
                foreach (var gone in boxes.Keys.Where(k => k == null).ToList()) boxes.Remove(gone);
                box = Box.Make(__instance, Fix);
                boxes[__instance] = box;
            }
            if (box == null) return;
            try { box.Follow(thickness != null ? thickness.Value : 1f); }
            catch (Exception e)
            {
                boxes[__instance] = null;
                box.Remove();
                if (Fix.failed++ < 5) Fix.Log.LogError($"A Snare Flea's hitbox couldn't follow it, so that flea has only the game's own: {e}");
            }
        }

        /// <summary>One flea's hitbox.</summary>
        class Box
        {
            CentipedeAI flea;
            EnemyAICollisionDetect original;
            GameObject root;
            FleaHitDetect detect;
            Transform[] bones;
            Transform[] parts;
            CapsuleCollider[] capsules;
            SkinnedMeshRenderer mesh;
            BoxCollider whole;
            readonly Vector3[] points = new Vector3[Spine.Length + 1];

            internal static Box Make(CentipedeAI flea, FleaHitbox fix)
            {
                try
                {
                    if (flea == null || flea.modelContainer == null) return null;
                    var b = new Box { flea = flea, original = flea.colliderScript };
                    int layer = b.original != null ? b.original.gameObject.layer : 19;
                    var all = flea.modelContainer.GetComponentsInChildren<Transform>(true);
                    b.bones = Spine.Select(n => all.FirstOrDefault(t => t.name == n)).ToArray();
                    b.root = new GameObject("ModpackHarmonizer flea hitbox") { layer = layer };
                    b.root.transform.SetParent(flea.transform, false);
                    var rb = b.root.AddComponent<Rigidbody>();
                    rb.isKinematic = true;
                    rb.useGravity = false;
                    b.detect = b.root.AddComponent<FleaHitDetect>();
                    b.detect.mainScript = flea;
                    b.detect.alwaysAllowHitting = true;
                    b.detect.canCollideWithEnemies = false;
                    string how;
                    if (b.bones.All(t => t != null))
                    {
                        // one capsule from just ahead of the head to the head bone, then one per spine bone
                        b.parts = new Transform[Spine.Length];
                        b.capsules = new CapsuleCollider[Spine.Length];
                        for (int i = 0; i < Spine.Length; i++)
                        {
                            var part = new GameObject("segment " + i) { layer = layer };
                            part.transform.SetParent(b.root.transform, false);
                            var c = part.AddComponent<CapsuleCollider>();
                            c.isTrigger = true;
                            c.direction = 2;
                            b.parts[i] = part.transform;
                            b.capsules[i] = c;
                        }
                        how = $"{Spine.Length} capsules along its spine";
                    }
                    else
                    {
                        // a model another mod changed: a box round what's drawn
                        b.mesh = flea.modelContainer.GetComponentsInChildren<SkinnedMeshRenderer>().FirstOrDefault(r => r.enabled);
                        if (b.mesh == null) { UnityEngine.Object.Destroy(b.root); if (fix.told++ < 5) fix.Log.LogWarning("A Snare Flea has neither its spine bones nor a mesh, so it keeps only the game's own hitbox."); return null; }
                        var part = new GameObject("drawn bounds") { layer = layer };
                        part.transform.SetParent(b.root.transform, false);
                        b.whole = part.AddComponent<BoxCollider>();
                        b.whole.isTrigger = true;
                        b.parts = new[] { part.transform };
                        how = "a box round its drawn model (its spine bones aren't there)";
                    }
                    fix.made++;
                    if (fix.told++ < 5) fix.Log.LogInfo($"A Snare Flea got a hitbox: {how}.");
                    return b;
                }
                catch (Exception e)
                {
                    if (fix.failed++ < 5) fix.Log.LogError($"A Snare Flea's hitbox couldn't be made, so it has only the game's own: {e}");
                    return null;
                }
            }

            internal void Follow(float thick)
            {
                bool on = !flea.isEnemyDead && flea.gameObject.activeInHierarchy;
                if (root.activeSelf != on) root.SetActive(on);
                if (!on) return;
                if (original != null) detect.onlyCollideWhenGrounded = original.onlyCollideWhenGrounded;
                float scale = Mathf.Abs(root.transform.lossyScale.x);
                if (scale < 1e-4f) return;
                if (whole != null)
                {
                    var b = mesh.bounds;
                    parts[0].SetPositionAndRotation(b.center, Quaternion.identity);
                    whole.size = b.size / scale;
                    return;
                }
                float unit = Mathf.Abs(bones[0].lossyScale.x);
                float r = Radius * unit * thick;
                var head = bones[0].position;
                var neck = bones[1].position - head;
                points[0] = neck.sqrMagnitude > 1e-8f ? head - neck.normalized * (HeadAhead * unit) : head;
                for (int i = 0; i < bones.Length; i++) points[i + 1] = bones[i].position;
                for (int i = 0; i < capsules.Length; i++)
                {
                    var a = points[i];
                    var d = points[i + 1] - a;
                    float len = d.magnitude;
                    parts[i].SetPositionAndRotation(a + d * 0.5f, len > 1e-4f ? Quaternion.LookRotation(d / len) : Quaternion.identity);
                    capsules[i].radius = r / scale;
                    capsules[i].height = (len + 2f * r) / scale;
                }
            }

            internal void Remove()
            {
                if (root != null) UnityEngine.Object.Destroy(root);
            }
        }

        static void HitPrefix(EnemyAI __instance, int force)
        {
            if (punching && force == PunchForce && __instance is CentipedeAI) fleaHit = true;
        }

        static void PunchPrefix() { punching = true; fleaHit = false; }

        static Exception PunchFinalizer(Exception __exception) { punching = false; return __exception; }

        static void PunchPostfix()
        {
            punching = false;
            if (Fix.Off != null || fleaHit) return;
            try
            {
                var player = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
                if (player == null || player.gameplayCamera == null || StartOfRound.Instance == null) return;
                var cam = player.gameplayCamera.transform;
                var hits = Physics.SphereCastAll(cam.position + cam.right * ShovelOffset, ShovelRadius, cam.forward, ShovelReach, ShovelMask, QueryTriggerInteraction.Collide);
                foreach (var h in hits.OrderBy(h => h.distance))
                {
                    if (h.transform == null || !h.transform.TryGetComponent<EnemyAICollisionDetect>(out var detect)) continue;
                    if (!(detect.mainScript is CentipedeAI flea) || flea.isEnemyDead || flea.clingingToPlayer == player) continue;
                    // the shovel's own checks: nothing solid in between, and not through the closed ship doors
                    if (h.point != Vector3.zero && Physics.Linecast(cam.position, h.point, out _, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) continue;
                    if (StartOfRound.Instance.hangarDoorsClosed && flea.isInsidePlayerShip != player.isInHangarShipRoom) continue;
                    ((IHittable)detect).Hit(PunchForce, cam.forward, player, true, -1);
                    if (Fix.punched++ < 20) Fix.Log.LogInfo("The punch didn't reach a Snare Flea a shovel would have; it hits it.");
                    return;
                }
            }
            catch (Exception e) { Fix.Log.LogError($"Hitting a Snare Flea with a punch went wrong; the punch stays as LethalHands made it: {e}"); }
        }

        static FleaHitbox Fix => (FleaHitbox)Array.Find(All, f => f is FleaHitbox);
    }

    /// <summary>The Snare Flea's extra hitbox: the game's own hit handling (IHittable, IShockableWithGun), and nothing else.</summary>
    internal class FleaHitDetect : EnemyAICollisionDetect, INoiseListener
    {
        // grabbing a player and touching other monsters stay with the game's own box
        new void OnTriggerStay(Collider other) { }

        // so the flea doesn't hear each noise twice
        void INoiseListener.DetectNoise(Vector3 noisePosition, float noiseLoudness, int timesNoisePlayedInOneSpot, int noiseID) { }
    }
}
