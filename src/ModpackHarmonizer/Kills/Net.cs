using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;

namespace ModpackHarmonizer.Kills
{
    /// <summary>The host decides, and guests follow. MobDrops, MoneyForKills and GetLootForKills pay on guests' games too, so guests need
    /// the host's choices. Only our own choices are sent: none of the supported mods' settings need sending for what this does.</summary>
    internal static class Net
    {
        const string MChoices = HarmonizerPlugin.NetPrefix + "Kills.Choices", MHello = HarmonizerPlugin.NetPrefix + "Kills.Hello";

        static CustomMessagingManager Messages => JsonMessages.Manager;

        /// <summary>When this player has joined a lobby.</summary>
        internal static void Init()
        {
            try
            {
                if (Messages == null) return;
                Settings.FromHost = null; // until the host says, every mod pays as usual
                Messages.RegisterNamedMessageHandler(MChoices, (sender, reader) =>
                {
                    if (Session.IsHost || sender != NetworkManager.ServerClientId) return;
                    var sent = Read<Dictionary<string, string>>(reader, sender);
                    if (sent == null) return;
                    // only what we know, whatever was sent
                    Settings.FromHost = sent.Where(kv => kv.Key != null && kv.Value != null && kv.Key.Length < 20 && kv.Value.Length < 20).Take(10).ToDictionary(kv => kv.Key, kv => kv.Value);
                    Plugin.Log.LogInfo("The host's choices: " + string.Join(", ", Settings.FromHost.Select(kv => kv.Key + "=" + kv.Value)));
                });
                Messages.RegisterNamedMessageHandler(MHello, (sender, reader) =>
                {
                    if (Session.IsHost) Safety.Try("sending choices", () => Send(sender));
                });
                if (!Session.IsHost) Write(MHello, "", NetworkManager.ServerClientId);
            }
            catch (Exception e) { Safety.Failed("connecting", e); }
        }

        static T Read<T>(FastBufferReader reader, ulong sender) where T : class
        {
            try
            {
                return JsonMessages.Read<T>(reader);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"Couldn't read a message from player {sender}: {e.Message}");
                return null;
            }
        }

        static void Send(ulong player) => Write(MChoices, Settings.ForGuests(), player);

        /// <summary>Host only: after a change.</summary>
        internal static void SendChoices()
        {
            if (!Session.IsHost || Messages == null) return;
            foreach (ulong player in Session.Guests) Send(player);
        }

        // small, so not in fragments, and only the space it needs
        static void Write(string name, object what, ulong to) => JsonMessages.Send(name, what, to, NetworkDelivery.Reliable, -1);
    }
}
