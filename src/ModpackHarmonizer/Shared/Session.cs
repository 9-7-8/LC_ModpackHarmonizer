using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;

namespace ModpackHarmonizer
{
    /// <summary>Where this player is: hosting, in someone's lobby, or at the main menu. Every part asks the same way.</summary>
    internal static class Session
    {
        internal static bool IsHost => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;
        internal static bool InLobby => NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;

        /// <summary>Host only: every player in the lobby but the host.</summary>
        internal static List<ulong> Guests => NetworkManager.Singleton.ConnectedClientsIds.Where(p => p != NetworkManager.ServerClientId).ToList();
    }
}
