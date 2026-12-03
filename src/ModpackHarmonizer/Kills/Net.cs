using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Unity.Collections;
using Unity.Netcode;

namespace ModpackHarmonizer.Kills
{
    /// <summary>The host decides, and guests follow. MobDrops, MoneyForKills and GetLootForKills pay on guests' games too, so guests need
    /// the host's choices. Only our own choices are sent: none of the supported mods' settings need sending for what this does.</summary>
    internal static class Net
    {
        const string MChoices = HarmonizerPlugin.NetPrefix + "Kills.Choices", MHello = HarmonizerPlugin.NetPrefix + "Kills.Hello";

        static CustomMessagingManager Messages => NetworkManager.Singleton?.CustomMessagingManager;

        /// <summary>When this player has joined a lobby.</summary>
        internal static void Init()
        {
            try
            {
                if (Messages == null) return;
                Settings.FromHost = null; // until the host says, every mod pays as usual
                Messages.RegisterNamedMessageHandler(MChoices, (sender, reader) =>
                {
                    if (Settings.IsHost || sender != NetworkManager.ServerClientId) return;
                    var sent = Read<Dictionary<string, string>>(reader, sender);
                    if (sent == null) return;
                    // only what we know, whatever was sent
                    Settings.FromHost = sent.Where(kv => kv.Key != null && kv.Value != null && kv.Key.Length < 20 && kv.Value.Length < 20).Take(10).ToDictionary(kv => kv.Key, kv => kv.Value);
                    Plugin.Log.LogInfo("The host's choices: " + string.Join(", ", Settings.FromHost.Select(kv => kv.Key + "=" + kv.Value)));
                });
                Messages.RegisterNamedMessageHandler(MHello, (sender, reader) =>
                {
                    if (Settings.IsHost) Safety.Try("sending choices", () => Send(sender));
                });
                if (!Settings.IsHost) Write(MHello, "", NetworkManager.ServerClientId);
            }
            catch (Exception e) { Safety.Failed("connecting", e); }
        }

        static T Read<T>(FastBufferReader reader, ulong sender) where T : class
        {
            try
            {
                reader.ReadValueSafe(out string json);
                return JsonConvert.DeserializeObject<T>(json);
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
            if (!Settings.IsHost || Messages == null) return;
            foreach (ulong player in NetworkManager.Singleton.ConnectedClientsIds.Where(p => p != NetworkManager.ServerClientId).ToList()) Send(player);
        }

        static void Write(string name, object what, ulong to)
        {
            if (Messages == null) return;
            string json = JsonConvert.SerializeObject(what);
            using (var w = new FastBufferWriter(FastBufferWriter.GetWriteSize(json) + 16, Allocator.Temp))
            {
                w.WriteValueSafe(json);
                Messages.SendNamedMessage(name, to, w, NetworkDelivery.Reliable);
            }
        }
    }
}
