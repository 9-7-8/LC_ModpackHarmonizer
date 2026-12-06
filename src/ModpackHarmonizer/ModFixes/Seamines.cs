using System;
using System.Reflection;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Surfaced 1.7.1 (SurfacedTeam) with HazardControl 1.0.1 (Sehelitar). Queue 5dm, her words: "sea mines from that mod should
    /// explode when monsters hit it". Code read: the game's own Landmine.OnTriggerEnter/OnTriggerExit (v81) only react to the local
    /// player, a dead body or a held item, never to monsters; HazardControl's setting EnemiesTriggerMines (on by default) adds postfixes
    /// on both that, on the host only, set a landmine off when a collider on layer 19 (Enemies) enters it (PressMineServerRpc, then
    /// TriggerMineOnLocalClientByExiting on exit). Surfaced's Seamine (a global-namespace NetworkBehaviour, prefab layer 21 MapHazards
    /// with a kinematic Rigidbody and a trigger sphere, the same as the landmine) has its own copy of the landmine's OnTriggerEnter, so
    /// HazardControl's patches never reach it: in the same pack landmines blow up under monsters and sea mines don't.
    /// The fix: a postfix on Seamine.OnTriggerEnter that does what HazardControl does for landmines, read from HazardControl's own
    /// setting each time: on the host, a layer-19 collider that isn't a player, held item or body, and isn't a dead monster, calls the
    /// mine's own TriggerMineOnLocalClientByExiting (it plays the trigger sound, sets hasExploded and sends ExplodeMineServerRpc, whose
    /// ClientRpc sets the mine off on every game: the same path as a player stepping on it). Skipped when another prefix kept the original
    /// from running (Biodiversity's Aloe carrying a player, with its LandminesBlowUpAloe off). Without HazardControl, or with its setting
    /// off, landmines ignore monsters too, so this does nothing.</summary>
    internal class Seamines : ModFix
    {
        internal override string Title => "Surfaced sea mines";
        internal override string Id => "seamines";
        internal override string ModGuid => Clownfish.Plugin.SurfacedGuid;
        internal override string ModName => "Surfaced";
        internal const string HazardControlGuid = "HazardControl";
        internal override string Description => "Surfaced's sea mines only went off for players, while HazardControl makes the game's landmines go off when a monster walks onto them too. With this on, a monster sets off a sea mine the same way, whenever HazardControl's EnemiesTriggerMines setting is on (the host's setting counts). Does nothing unless Surfaced and HazardControl are both installed.";
        internal override string MenuText => "Surfaced's sea mines go off when a monster touches them, like HazardControl makes the landmines do (only while HazardControl's EnemiesTriggerMines is on)."
            + (Fix.told > 0 ? $" Set off by monsters {Fix.told} time(s) this session." : "");

        const int EnemiesLayer = 19;
        static FieldInfo activated, exploded;
        static MethodInfo trigger;
        static ConfigEntry<bool> enemiesTrigger;
        int told;

        protected override string NothingToDo() => Chainloader.PluginInfos.ContainsKey(HazardControlGuid) ? null
            : "HazardControl isn't installed, so the game's landmines don't go off for monsters either: sea mines stay as they are.";

        protected override void Apply(Harmony harmony)
        {
            var surfaced = Chainloader.PluginInfos[ModGuid].Instance?.GetType().Assembly ?? throw new TypeLoadException("Surfaced's plugin isn't loaded");
            var mine = surfaced.GetType("Seamine") ?? throw new TypeLoadException("Seamine wasn't found in Surfaced");
            var enter = AccessTools.DeclaredMethod(mine, "OnTriggerEnter", new[] { typeof(Collider) }) ?? throw new MissingMethodException("Seamine", "OnTriggerEnter(Collider)");
            activated = AccessTools.DeclaredField(mine, "mineActivated") ?? throw new MissingFieldException("Seamine", "mineActivated");
            exploded = AccessTools.DeclaredField(mine, "hasExploded") ?? throw new MissingFieldException("Seamine", "hasExploded");
            trigger = AccessTools.DeclaredMethod(mine, "TriggerMineOnLocalClientByExiting", Type.EmptyTypes) ?? throw new MissingMethodException("Seamine", "TriggerMineOnLocalClientByExiting()");
            if (activated.FieldType != typeof(bool) || exploded.FieldType != typeof(bool)) throw new MissingFieldException("Seamine", "mineActivated / hasExploded as bool");

            // HazardControl's own setting (HazardControl.Plugin.GameConfig.EnemiesTriggerMines; its config sync writes the host's value there)
            var hazard = Chainloader.PluginInfos[HazardControlGuid].Instance;
            if (hazard == null || !hazard.Config.TryGetEntry("General", "EnemiesTriggerMines", out enemiesTrigger))
                throw new MissingMemberException("HazardControl", "setting General / EnemiesTriggerMines");

            harmony.Patch(enter, postfix: new HarmonyMethod(typeof(Seamines), nameof(EnterPostfix)));
            Log.LogInfo("Patched Surfaced's Seamine.OnTriggerEnter: a monster sets off a sea mine like HazardControl's landmines.");
        }

        static void EnterPostfix(object __instance, Collider other, bool __runOriginal)
        {
            if (!__runOriginal || Fix.Off != null || other == null || __instance == null) return;
            try
            {
                if (other.gameObject.layer != EnemiesLayer || enemiesTrigger == null || !enemiesTrigger.Value) return;
                var net = NetworkManager.Singleton;
                if (net == null || !net.IsServer) return;
                if (other.CompareTag("Player") || other.CompareTag("PhysicsProp") || other.tag.StartsWith("PlayerRagdoll")) return;
                var enemy = other.GetComponent<EnemyAICollisionDetect>();
                if (enemy != null && enemy.mainScript != null && enemy.mainScript.isEnemyDead) return;
                if ((bool)exploded.GetValue(__instance) || !(bool)activated.GetValue(__instance)) return;
                trigger.Invoke(__instance, null);
                if (Fix.told++ < 20) Fix.Log.LogInfo($"A sea mine was set off by {(enemy != null && enemy.mainScript != null ? enemy.mainScript.enemyType?.enemyName : other.name)}.");
            }
            catch (Exception e) { Fix.Log.LogError($"Setting off a sea mine for a monster went wrong; it stays as it was: {e}"); }
        }

        static Seamines Fix => (Seamines)Array.Find(All, f => f is Seamines);
    }
}
