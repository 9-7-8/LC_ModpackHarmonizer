using System;
using System.Collections.Generic;
using Unity.Netcode;

namespace ModpackHarmonizer.Suits
{
    /// <summary>A guest asks for the host's suit IDs when it joins; the host answers with its names for More Suits' stretch.</summary>
    internal static class Net
    {
        const string MHello = HarmonizerPlugin.NetPrefix + "Suits.Hello", MIds = HarmonizerPlugin.NetPrefix + "Suits.Ids";

        internal class HostIds { public int Start; public List<string> Names; }

        /// <summary>Postfix on PlayerControllerB.ConnectClientToPlayerObject: this player is in the lobby (host or guest).</summary>
        internal static void Connected() => Safety.Try("setting up the suits messages", () =>
        {
            var m = JsonMessages.Manager;
            if (m == null || Safety.Off != null) return;
            m.RegisterNamedMessageHandler(MHello, (sender, r) =>
            {
                if (!Session.IsHost) return;
                Safety.Try("sending the host's suit IDs", () => JsonMessages.Send(MIds, new HostIds { Start = Ids.Start, Names = Ids.HostNames() }, sender));
            });
            m.RegisterNamedMessageHandler(MIds, (sender, r) =>
            {
                if (Session.IsHost || sender != NetworkManager.ServerClientId) return;
                HostIds got;
                try { got = JsonMessages.Read<HostIds>(r); }
                catch (Exception e) { Plugin.Log.LogWarning("Couldn't read the host's suit IDs: " + e.Message); return; }
                if (got?.Names == null) { Ids.LastMatch = "The host has no More Suits suits."; return; }
                if (!Settings.MatchHost.Value) { Ids.LastMatch = "Not matched: MatchHostSuitIds is off."; return; }
                Safety.Try("matching the host's suit IDs", () => Ids.MatchHost(got.Start, got.Names));
            });
            if (!Session.IsHost) JsonMessages.Send(MHello, "", NetworkManager.ServerClientId);
#if DEBUG
            SuitsTest.StartIfAsked();
#endif
        });
    }
}
