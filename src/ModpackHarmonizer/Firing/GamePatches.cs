using GameNetcodeStuff;
using HarmonyLib;

namespace ModpackHarmonizer.Firing
{
    // This part's [HarmonyPatch] classes on the game's own methods. Safety.Setup guards and adds them; the patches it
    // switches on other mods are made by Deciders, Connections and Splitting.

    // Every mod has loaded by the time the main menu opens
    [HarmonyPatch(typeof(MenuManager), "Start")]
    internal static class MenuPatch { static void Postfix() { if (!Session.InLobby) { GuestSettings.PutAllBack(); Deciders.Apply(); } } }

    [HarmonyPatch(typeof(StartOfRound), "Awake")]
    internal static class NewLobbyPatch
    {
        static void Postfix(StartOfRound __instance)
        {
            OtherMods.GamesPlanet = __instance.defaultPlanet;
            Options.NewLobby();
            Support.NewLobby();
        }
    }

    // some mods add patches as a lobby starts, so look again
    [HarmonyPatch(typeof(StartOfRound), "Start")]
    internal static class LobbyPatch
    {
        [HarmonyPriority(Priority.Last)]
        static void Postfix() { if (Session.IsHost) { Deciders.Apply(); Support.CheckMods(); OtherMods.LookAgain(); GuestSettings.WatchChanges(); } }
    }

    [HarmonyPatch(typeof(PlayerControllerB), "ConnectClientToPlayerObject")]
    internal static class ConnectedPatch { static void Postfix() => Net.Init(); }
}
