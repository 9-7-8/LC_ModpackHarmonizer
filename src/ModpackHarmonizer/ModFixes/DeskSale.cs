using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>A guard for the game's own Company desk (the owner's D23 play night, 2026-12-12, host at 71 Gordion: "the company seems
    /// stuck thinking processing what we just tried to sell?"). v81's DepositItemsDesk sells in two steps. On the host,
    /// SellItemsOnServer adds the pay to the terminal's credits, sends SellItemsClientRpc and runs SellAndDisplayItemProfits, which adds
    /// to the quota and starts delayedAcceptanceOfItems (it waits for inGrabbingObjectsAnimation to go false before it shows the pay).
    /// Every game, the host's too, then calls CheckAllPlayersSoldItemsServerRpc; the host counts those answers in
    /// clientsRecievedSellItemsRPC and only when the count reaches GameNetworkManager.connectedPlayers does it despawn the sold items,
    /// clear the counter and send FinishSellingItemsClientRpc, which ends the grab and lets the pay show. The count is only checked when
    /// an answer arrives. So when a guest leaves (or crashes) after the sale but before their game answers, the answers already in are
    /// one short of the old player count, no more answers come, and the desk waits for ever: the hand stays out, the items stay on the
    /// counter, no pay is shown and nothing more can be sold (PlaceItemOnCounter needs the grab to be over). The same happens if a
    /// player joins during the sale (they never got it, so never answer). Host log of 2026-12-12: "sold goldstore items at total value
    /// of: 0" (LCGoldScrapMod's prefix on SellAndDisplayItemProfits, so the host had paid), then a guest's game dropped (clientId 5,
    /// DropAllHeldItems on them), then nothing until the owner left the lobby.
    /// The fix, on the host only: a prefix on SellAndDisplayItemProfits notes the items that sale paid for. A postfix on the desk's
    /// Update then watches them: as soon as the answers in reach the current player count (someone left), or 10 seconds after the pay
    /// with answers still missing (someone's game never answered), it does what the game does when the last answer comes: despawns those
    /// items, takes them off the counter, clears the count and sends FinishSellingItemsClientRpc. It never pays: the pay was already added
    /// by the game's own SellItemsOnServer, and the items it was paid for are gone afterwards, so they can't be sold again. A sale that
    /// finishes by itself is left alone.</summary>
    internal class DeskSale : ModFix
    {
        internal override string Title => "Company desk finishes a sale";
        internal override string Id => "desksale";
        internal override string ModGuid => null;
        internal override string ModName => "the game";
        internal override string Description => "When a player left or crashed right after the Company paid for what was on the desk, the desk waited for ever for their game to answer: the hand stayed out, the pay never showed and nothing more could be sold. With this on, the host finishes such a sale (the items paid for are taken, the pay shows) as soon as the players still there have all answered, or 10 seconds after the pay. Nothing is paid twice: the pay was already added when the Company bought the items. Host only.";
        internal override string MenuText => "A sale at the Company desk that waits for a player who left (or whose game never answers) is finished by the host, with no second pay."
            + (Fix.finished > 0 ? $" Finished {Fix.finished} this session." : "");

        const float Wait = 10f;
        int finished;
        static readonly List<NetworkObject> sold = new List<NetworkObject>();
        static float paidAt;
        static AccessTools.FieldRef<DepositItemsDesk, int> answers;

        protected override void Apply(Harmony harmony)
        {
            answers = AccessTools.FieldRefAccess<DepositItemsDesk, int>("clientsRecievedSellItemsRPC");
            var show = AccessTools.DeclaredMethod(typeof(DepositItemsDesk), "SellAndDisplayItemProfits") ?? throw new MissingMethodException("DepositItemsDesk", "SellAndDisplayItemProfits");
            var update = AccessTools.DeclaredMethod(typeof(DepositItemsDesk), "Update") ?? throw new MissingMethodException("DepositItemsDesk", "Update");
            harmony.Patch(show, prefix: new HarmonyMethod(typeof(DeskSale), nameof(Paid)));
            harmony.Patch(update, postfix: new HarmonyMethod(typeof(DeskSale), nameof(Watch)));
            Log.LogInfo("Patched DepositItemsDesk.SellAndDisplayItemProfits and Update: a sale still waiting for a player who left is finished by the host.");
        }

        /// <summary>Host: the game has just paid (SellItemsOnServer runs this right after adding the credits); remember what for.</summary>
        static void Paid(DepositItemsDesk __instance)
        {
            try
            {
                if (Fix.Off != null || __instance == null || !__instance.IsServer) return;
                foreach (var o in __instance.itemsOnCounterNetworkObjects)
                    if (o != null && !sold.Contains(o)) sold.Add(o);
                paidAt = Time.realtimeSinceStartup;
            }
            catch (Exception e) { Fix.Log.LogError($"Noting a sale at the desk went wrong (a stuck sale won't be finished): {e}"); }
        }

        static void Watch(DepositItemsDesk __instance)
        {
            try
            {
                if (sold.Count == 0 || Fix.Off != null || __instance == null || !__instance.IsServer) return;
                // the game finished it itself: it cleared the counter's list
                sold.RemoveAll(o => o == null || !__instance.itemsOnCounterNetworkObjects.Contains(o));
                if (sold.Count == 0) return;
                int players = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.connectedPlayers : 1;
                string why = answers(__instance) >= players ? "a player left before their game answered"
                    : Time.realtimeSinceStartup - paidAt > Wait ? $"not every player's game answered within {Wait:0} seconds" : null;
                if (why == null) return;
                Finish(__instance, why, players);
            }
            catch (Exception e) { sold.Clear(); Fix.Log.LogError($"Finishing a stuck sale at the desk went wrong: {e}"); }
        }

        /// <summary>What CheckAllPlayersSoldItemsServerRpc does when the last answer comes, for the items this sale paid for.</summary>
        static void Finish(DepositItemsDesk desk, string why, int players)
        {
            Fix.Log.LogWarning($"A sale at the Company desk was still waiting ({answers(desk)} of {players} players' games answered): {why}. Finishing it ({sold.Count} item(s), already paid; no second pay).");
            answers(desk) = 0;
            var items = sold.ToList();
            sold.Clear();
            foreach (var o in items)
            {
                desk.itemsOnCounterNetworkObjects.Remove(o);
                var g = o.GetComponent<GrabbableObject>();
                if (g != null) desk.itemsOnCounter.Remove(g);
                if (o.IsSpawned) o.Despawn();
            }
            desk.itemsOnCounter.RemoveAll(g => g == null);
            desk.itemsOnCounterNetworkObjects.RemoveAll(o => o == null);
            desk.FinishSellingItemsClientRpc();
            Fix.finished++;
        }

        static DeskSale Fix => All.OfType<DeskSale>().First();
    }
}
