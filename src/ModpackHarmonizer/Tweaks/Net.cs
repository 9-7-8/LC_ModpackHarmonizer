using System;
using System.Collections.Generic;
using System.Linq;
using GameNetcodeStuff;
using HarmonyLib;
using Newtonsoft.Json;
using Unity.Collections;
using Unity.Netcode;

namespace ModpackHarmonizer.Tweaks
{
    /// <summary>Host lines (the dropship limit, picking up before the game starts, the terminal scan) are the host's choice and
    /// are sent to guests, who use them without saving them. Each player's own lines (keys, inventory, HUD) are never sent.</summary>
    internal static class Net
    {
        const string MHost = HarmonizerPlugin.NetPrefix + "Tweaks.HostLines", MHello = HarmonizerPlugin.NetPrefix + "Tweaks.Hello";

        internal class Sent { public string Id, Value, By; }

        static CustomMessagingManager Messages => NetworkManager.Singleton?.CustomMessagingManager;

        internal static void Init()
        {
            if (Messages == null) return;
            Messages.RegisterNamedMessageHandler(MHost, (sender, r) =>
            {
                if (Settings.IsHost || sender != NetworkManager.ServerClientId) return;
                List<Sent> sent;
                try { r.ReadValueSafe(out string json); sent = JsonConvert.DeserializeObject<List<Sent>>(json); }
                catch (Exception e) { Plugin.Log.LogWarning("Couldn't read the host's choices: " + e.Message); return; }
                Safety.Try("the host's choices", () => Receive(sent));
            });
            Messages.RegisterNamedMessageHandler(MHello, (sender, r) => { if (Settings.IsHost) Safety.Try("sending choices", () => SendTo(sender)); });
            if (!Settings.IsHost) Write(MHello, new List<Sent>(), NetworkManager.ServerClientId);
        }

        static List<Sent> HostLines => Lines.All.Where(l => l.Spec.ForHost).Select(l => new Sent { Id = l.Spec.Id, Value = l.Value.Value, By = l.By.Value }).ToList();

        static void Receive(List<Sent> sent)
        {
            if (sent == null) return;
            foreach (var s in sent)
            {
                var line = Lines.Get(s.Id);
                if (line == null || !line.Spec.ForHost) continue; // not installed here, or not a host line
                line.HostValue = s.Value;
                line.HostBy = s.By;
                line.Apply(false);
            }
        }

        /// <summary>When a guest leaves the host's lobby, its own choices come back.</summary>
        internal static void PutBack()
        {
            foreach (var line in Lines.All.Where(l => l.HostValue != null))
            {
                line.HostValue = line.HostBy = null;
                line.Apply(false);
            }
        }

        static void SendTo(ulong player) => Write(MHost, HostLines, player);

        internal static void SendHostLines()
        {
            if (!Settings.IsHost || Messages == null) return;
            foreach (ulong p in NetworkManager.Singleton.ConnectedClientsIds.Where(p => p != NetworkManager.ServerClientId).ToList()) SendTo(p);
        }

        static void Write(string name, object what, ulong to)
        {
            if (Messages == null) return;
            string json = JsonConvert.SerializeObject(what);
            using (var w = new FastBufferWriter(FastBufferWriter.GetWriteSize(json) + 16, Allocator.Temp, 1 << 20))
            {
                w.WriteValueSafe(json);
                Messages.SendNamedMessage(name, to, w, NetworkDelivery.ReliableFragmentedSequenced);
            }
        }
    }

    [HarmonyPatch(typeof(PlayerControllerB), "ConnectClientToPlayerObject")]
    internal static class ConnectedPatch { static void Postfix() => Net.Init(); }
}
