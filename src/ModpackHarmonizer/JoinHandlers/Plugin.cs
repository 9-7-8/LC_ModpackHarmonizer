using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace ModpackHarmonizer.JoinHandlers
{
    /// <summary>The join and leave handlers part (added 2026-12-05, queue items 5dh and 5dj). Netcode (NGO) calls everything subscribed
    /// to NetworkManager.OnClientConnectedCallback (and OnClientDisconnectCallback) as one multicast delegate inside one try/catch,
    /// so the first handler that throws skips every handler after it. One of them is the game's own
    /// (GameNetworkManager.Singleton_OnClientConnectedCallback, which gives a joining player their body). Seen live with Mystery Button
    /// 1.2.2: a button destroyed before anyone joined left a dead handler that threw on every later join; after the host re-hosted,
    /// the game's handler sat after it, so joiners got a black screen and no player. This calls each handler on its own: the game's
    /// first, then the rest in their order. A handler whose object was destroyed is taken off the event (one log line naming it); a
    /// handler that throws is logged with its stack, and the next one still runs. Any mod; nothing changes while no handler throws.</summary>
    internal static class Plugin
    {
        public const string Guid = HarmonizerPlugin.Guid + ".joinhandlers", Name = HarmonizerPlugin.Name + ": Join and leave handlers", Version = HarmonizerPlugin.Version;
        internal const string Title = "Join and leave handlers";
        internal static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource(HarmonizerPlugin.Name + "/JoinHandlers");

        internal static string Section(string section) => Part.SectionName(Title, section);

        internal static ConfigEntry<bool> Enabled;

        internal static void Start(ConfigFile config)
        {
            Enabled = config.Bind(Section("General"), "Enabled", true,
                "Any mod: when a player joins or leaves, Netcode calls every mod's join (or leave) handler as one chain, so the first one that throws an error stops all the others, the game's own included (the one that gives a joining player their body: they get a black screen and can't move). With this on, each handler runs on its own: the game's first, then the mods' in their order. A handler whose object is gone (a mod forgot to unsubscribe) is taken off, with one log line naming the mod; any other error is still logged with the mod's name, and the next handler still runs. Works from the next game start.");
            LethalConfigSupport.TryRegister(config, null, Log);
            if (!Enabled.Value) { Safety.Off = "It's OFF in the settings, so one mod's broken join or leave handler stops the ones after it, as before (from the next game start)."; Log.LogInfo($"{Name}: off in the settings"); return; }
            Safety.Setup(new Harmony(Guid));
            Log.LogInfo($"{Name} {Version} loaded");
        }

        internal static void TurnOff(string why) => Safety.Off = why;
    }
}
