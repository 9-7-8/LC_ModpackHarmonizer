using System;
using System.Collections.Generic;
using BepInEx.Bootstrap;
using GameNetcodeStuff;
using HarmonyLib;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>A suit change while a player joins (2026-12-18, live play: "Unhandled RPC exception" NullReferenceException in
    /// UnlockableSuit.SwitchSuitClientRpc on two joining players' games, in orbit). Lethal Company v81's SwitchSuitClientRpc (sent to every
    /// client when anyone changes suit) reads GameNetworkManager.Instance.localPlayerController.playerClientId, to skip the player who
    /// changed (they already did it themselves). A joining player's game gets these as soon as it is connected, before its own player is
    /// set up (PlayerControllerB.ConnectClientToPlayerObject), so it throws, and Suit Saver 1.2.1's postfix on the same RPC (SyncSuit)
    /// reads the same field and throws too.
    /// What the joining player should see: the host answers the join with StartOfRound.SyncShipUnlockablesClientRpc, which sets every
    /// player's suit from the host's list. A suit change the host handled before that is already in the list; one it handled after
    /// arrives after it (reliable RPCs keep their order). So on a joining player's game (a client whose own player isn't set yet):
    /// each change is held per player (the suit rack it came from, whose suit is read when applied, after the Suits part's id matching),
    /// the join sync drops what it held (it is older than the sync), and what is still held when the player's own player is set up is
    /// applied then, as SwitchSuitClientRpc would have (never to the player themself). Suit Saver's SyncSuit is skipped while there is no
    /// own player (it does the same switch). The host and players already in the game are never affected.</summary>
    internal class JoinSuitChange : ModFix
    {
        internal override string Title => "Suit change while joining";
        internal override string Id => "joinsuitchange";
        internal override string ModGuid => null;   // the game's own RPC
        internal override string ModName => "Lethal Company";
        internal override string Description => "When someone changes suit while a player is joining, the joining player's game throws an error (\"Unhandled RPC exception\" in UnlockableSuit.SwitchSuitClientRpc), because its own player isn't set up yet; with Suit Saver, Suit Saver's code throws too. With this on, the joining player's game keeps that change and applies it once its player is set up, unless the host's join sync (which sets everyone's suits) came after it. Off: as before.";
        internal override string MenuText => "A suit change while a player joins no longer throws on the joining player's game; it is applied once the player is set up (or the host's join sync sets it)."
            + (Fix.held + Fix.applied > 0 ? $" This session: {Fix.held} held, {Fix.dropped} replaced by the join sync, {Fix.applied} applied." : "");

        long held, dropped, applied;
        static readonly Dictionary<int, UnlockableSuit> waiting = new Dictionary<int, UnlockableSuit>();
        internal const string SuitSaverGuid = "Hexnet.lethalcompany.suitsaver";

        protected override void Apply(Harmony harmony)
        {
            harmony.Patch(Method(typeof(UnlockableSuit), nameof(UnlockableSuit.SwitchSuitClientRpc), new[] { typeof(int) }),
                prefix: new HarmonyMethod(typeof(JoinSuitChange), nameof(Hold)) { priority = Priority.First });
            harmony.Patch(Method(typeof(StartOfRound), nameof(StartOfRound.SyncShipUnlockablesClientRpc)),
                postfix: new HarmonyMethod(typeof(JoinSuitChange), nameof(Synced)));
            harmony.Patch(Method(typeof(PlayerControllerB), "ConnectClientToPlayerObject"),
                postfix: new HarmonyMethod(typeof(JoinSuitChange), nameof(OwnPlayerReady)));
            string also = "";
            if (Chainloader.PluginInfos.TryGetValue(SuitSaverGuid, out var info) && info.Instance != null)
            {
                var t = info.Instance.GetType().Assembly.GetType("SuitSaver.Patches.Patches+SuitPatch")
                        ?? Array.Find(info.Instance.GetType().Assembly.GetTypes(), x => AccessTools.DeclaredMethod(x, "SyncSuit") != null);
                var sync = t != null ? AccessTools.DeclaredMethod(t, "SyncSuit") : null;
                if (sync == null) Log.LogWarning($"Suit Saver {info.Metadata.Version} is installed but its SyncSuit wasn't found: its own error on a suit change while joining isn't prevented");
                else { harmony.Patch(sync, prefix: new HarmonyMethod(typeof(JoinSuitChange), nameof(SuitSaverSkip))); also = " and Suit Saver's SyncSuit"; }
            }
            Log.LogInfo($"Patched UnlockableSuit.SwitchSuitClientRpc, StartOfRound.SyncShipUnlockablesClientRpc, PlayerControllerB.ConnectClientToPlayerObject{also}: a suit change while joining waits for the joining player's own player.");
        }

        static bool Joining(UnityEngine.Component on)
        {
            var nm = Unity.Netcode.NetworkManager.Singleton;
            return nm != null && nm.IsClient && !nm.IsServer && GameNetworkManager.Instance != null && GameNetworkManager.Instance.localPlayerController == null;
        }

        static bool Hold(UnlockableSuit __instance, int playerID)
        {
            try
            {
                if (Fix.Off != null || !Joining(__instance)) return true;
                // a client only runs the RPC's receiving half, so skipping it skips nothing else
                waiting[playerID] = __instance;
                Fix.held++;
                Fix.Log.LogInfo($"A suit change for player {playerID} came before this player was set up; held until then (or until the host's join sync).");
                return false;
            }
            catch (Exception e) { Fix.Log.LogError($"Holding a suit change went wrong; the game's code runs as before: {e}"); return true; }
        }

        static bool SuitSaverSkip() => Fix.Off != null || !Joining(null);

        static void Synced()
        {
            try
            {
                var nm = Unity.Netcode.NetworkManager.Singleton;
                if (waiting.Count == 0 || nm == null || nm.IsServer) return;
                Fix.dropped += waiting.Count;
                Fix.Log.LogInfo($"The host's join sync set everyone's suits; {waiting.Count} held suit change(s) were older and are dropped.");
                waiting.Clear();
            }
            catch (Exception e) { Fix.Log.LogError($"Dropping held suit changes went wrong: {e}"); }
        }

        static void OwnPlayerReady(PlayerControllerB __instance)
        {
            try
            {
                if (waiting.Count == 0 || GameNetworkManager.Instance?.localPlayerController == null) return;
                var own = (int)GameNetworkManager.Instance.localPlayerController.playerClientId;
                var players = StartOfRound.Instance != null ? StartOfRound.Instance.allPlayerScripts : null;
                foreach (var kv in waiting)
                {
                    if (kv.Key == own || kv.Value == null || players == null || kv.Key < 0 || kv.Key >= players.Length || players[kv.Key] == null) continue;
                    UnlockableSuit.SwitchSuitForPlayer(players[kv.Key], kv.Value.syncedSuitID.Value, false);
                    Fix.applied++;
                }
                Fix.Log.LogInfo($"This player is set up; applied the held suit changes ({waiting.Count}).");
                waiting.Clear();
            }
            catch (Exception e) { waiting.Clear(); Fix.Log.LogError($"Applying held suit changes went wrong; the next suit change or sync sets them: {e}"); }
        }

        static JoinSuitChange Fix => (JoinSuitChange)Array.Find(All, f => f is JoinSuitChange);
    }
}
