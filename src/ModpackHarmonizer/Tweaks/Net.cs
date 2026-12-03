using System;
using System.Collections.Generic;
using System.Linq;
using GameNetcodeStuff;
using HarmonyLib;
using Unity.Netcode;

namespace ModpackHarmonizer.Tweaks
{
    /// <summary>Host lines (the dropship limit, picking up before the game starts, the terminal scan) are the host's choice and
    /// are sent to guests, who use them without saving them. Each player's own lines (keys, inventory, HUD) are never sent.</summary>
    internal static class Net
    {
        const string MHost = HarmonizerPlugin.NetPrefix + "Tweaks.HostLines", MHello = HarmonizerPlugin.NetPrefix + "Tweaks.Hello";

        internal class Sent { public string Id, Value, By; }

        static CustomMessagingManager Messages => JsonMessages.Manager;

        internal static void Init()
        {
            if (Messages == null) return;
            Messages.RegisterNamedMessageHandler(MHost, (sender, r) =>
            {
                if (Session.IsHost || sender != NetworkManager.ServerClientId) return;
                List<Sent> sent;
                try { sent = JsonMessages.Read<List<Sent>>(r); }
                catch (Exception e) { Plugin.Log.LogWarning("Couldn't read the host's choices: " + e.Message); return; }
                Safety.Try("the host's choices", () => Receive(sent));
            });
            Messages.RegisterNamedMessageHandler(MHello, (sender, r) => { if (Session.IsHost) Safety.Try("sending choices", () => SendTo(sender)); });
            if (!Session.IsHost) Write(MHello, new List<Sent>(), NetworkManager.ServerClientId);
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
            if (!Session.IsHost || Messages == null) return;
            foreach (ulong p in Session.Guests) SendTo(p);
        }

        static void Write(string name, object what, ulong to) => JsonMessages.Send(name, what, to);
    }

    [HarmonyPatch(typeof(PlayerControllerB), "ConnectClientToPlayerObject")]
    internal static class ConnectedPatch { static void Postfix() => Net.Init(); }
}
