using System;
using System.Collections.Generic;
using System.Linq;
using GameNetcodeStuff;
using HarmonyLib;
using Newtonsoft.Json;
using Unity.Collections;
using Unity.Netcode;

namespace ModpackHarmonizer.Firing
{
    /// <summary>Messages between players. The host decides everything, and guests only follow. Some mods' patches run on every
    /// player's game, so guests need to know which mod decides.</summary>
    internal static class Net
    {
        const string Prefix = HarmonizerPlugin.NetPrefix + "Firing.", MChoices = Prefix + "Choices", MOptions = Prefix + "Options",
            MHello = Prefix + "Hello", MAsk = Prefix + "Ask", MAnswer = Prefix + "Answer", MMove = Prefix + "Move",
            MSettings = Prefix + "Settings", MRefused = Prefix + "Refused";

        static CustomMessagingManager Messages => NetworkManager.Singleton?.CustomMessagingManager;

        internal static void Init()
        {
            if (Messages == null) return;
            FromHost<Dictionary<When, string>>(MChoices, c => { Deciders.FromHost = c; Deciders.Apply(); });
            FromHost<bool[]>(MMove, m => Splitting.FromHost = m.Length == Splitting.Parts ? m : null);
            FromHost<List<Sent>>(MSettings, GuestSettings.Receive);
            FromGuest<List<Refused>>(MRefused, (sender, refused) => GuestSettings.Report(NameOf(sender), refused));
            FromHost<List<Shown>>(MOptions, o => Options.FromHost = o);
            FromHost<string>(MAnswer, a => Options.LastAnswer = a);
            FromGuest<int>(MHello, (sender, _) => SendTo(sender));
            FromGuest<Ask>(MAsk, (sender, ask) => Write(MAnswer, Options.Change(sender, ask), sender));
            if (Settings.IsHost) return;
            GuestSettings.PutAllBack();
            Deciders.FromHost = null; // until the host says it has this mod, use every mod as usual
            Deciders.Apply();
            Write(MHello, 0, NetworkManager.ServerClientId);
        }

        static void FromHost<T>(string name, Action<T> then) => Listen<T>(name, (sender, what) =>
        {
            if (!Settings.IsHost && sender == NetworkManager.ServerClientId) then(what);
        });

        static void FromGuest<T>(string name, Action<ulong, T> then) => Listen<T>(name, (sender, what) => { if (Settings.IsHost) then(sender, what); });

        static void Listen<T>(string name, Action<ulong, T> then) => Messages.RegisterNamedMessageHandler(name, (sender, r) =>
        {
            T what;
            try
            {
                r.ReadValueSafe(out string json);
                what = JsonConvert.DeserializeObject<T>(json);
            }
            catch (Exception e)
            {
                // a guest could send anything, so this only goes in the log
                Plugin.Log.LogWarning($"Couldn't read a {name} message from player {sender}: {e.Message}");
                return;
            }
            if (what != null) Safety.Try("the message " + name, () => then(sender, what));
        });

        static Dictionary<When, string> Choices => Enum.GetValues(typeof(When)).Cast<When>()
            .ToDictionary(w => w, w => Deciders.SwitchedTo(w)?.Owner ?? "");

        static void SendTo(ulong player)
        {
            if (Safety.Off != null) return;
            Write(MChoices, Choices, player);
            Write(MMove, Splitting.ForGuests ?? new bool[0], player); // null would be ignored
            Write(MSettings, GuestSettings.ToSend(), player);
            Write(MOptions, Options.ForMenu(), player);
        }

        /// <summary>Host only. Tells every guest which mod decides each event now, and what the menu shows.</summary>
        internal static void SendChoices()
        {
            if (!Settings.IsHost || Messages == null || Safety.Off != null) return;
            foreach (ulong player in NetworkManager.Singleton.ConnectedClientsIds.Where(p => p != NetworkManager.ServerClientId).ToList()) SendTo(player);
        }

        internal static void SendRefused(List<Refused> refused)
        {
            if (!Settings.IsHost && refused.Count > 0) Write(MRefused, refused, NetworkManager.ServerClientId);
        }

        /// <summary>Without any formatting, because it's shown on the host's screen.</summary>
        static string NameOf(ulong player)
        {
            string name = StartOfRound.Instance?.allPlayerScripts.FirstOrDefault(p => p.actualClientId == player)?.playerUsername ?? "";
            name = new string(name.Where(c => c != '<' && c != '>' && !char.IsControl(c)).Take(24).ToArray()).Trim();
            return name == "" ? "A player" : name;
        }

        internal static void SendAsk(Ask ask)
        {
            if (Settings.IsHost) Safety.Try("a change at the terminal", () => Options.LastAnswer = Options.Change(NetworkManager.ServerClientId, ask));
            else Write(MAsk, ask, NetworkManager.ServerClientId);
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
