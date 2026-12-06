using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace ModpackHarmonizer.Leaver
{
    /// <summary>The terminal after a leaver part (added 2026-12-05, queue item 5df): a v81 game bug, no mod needed. Using the terminal
    /// marks its InteractTrigger busy on every game (UpdateUsedByPlayerClientRpc: isPlayingSpecialAnimation, and the user's
    /// currentTriggerInAnimationWith); only the user's own game frees it again (StopSpecialAnimation -> StopUsingServerRpc). When that
    /// player leaves or their game freezes and drops out, StartOfRound.OnPlayerDC never frees it, so the terminal stays busy for everyone
    /// until the lobby is hosted again (her words: "she left, and i couldnt get to the terminal after she froze"). This does, on every
    /// game, what the game's own StopUsingClientRpc does for a player who stops using a trigger: for the trigger the leaver was in, and
    /// the terminal's "in use" light. Any trigger that locks a player the same way; nothing changes when the leaver wasn't in one.</summary>
    internal static class Plugin
    {
        public const string Guid = HarmonizerPlugin.Guid + ".leaver", Name = HarmonizerPlugin.Name + ": Terminal after a leaver", Version = HarmonizerPlugin.Version;
        internal const string Title = "Terminal after a leaver";
        internal static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource(HarmonizerPlugin.Name + "/Leaver");

        internal static string Section(string section) => Part.SectionName(Title, section);

        internal static ConfigEntry<bool> Enabled;

        internal static void Start(ConfigFile config)
        {
            Enabled = config.Bind(Section("General"), "Enabled", true,
                "The game itself (v81): when a player leaves (or their game freezes and drops out) while using the terminal, the terminal stays busy for everyone else until the lobby is hosted again: nobody can type at it. With this on, every game frees the terminal (and its light) when that player leaves, the way it does when a player steps off it; the same for any other seat or trigger the leaver was locked into. Works from the next game start.");
            LethalConfigSupport.TryRegister(config, null, Log);
            if (!Enabled.Value) { Safety.Off = "It's OFF in the settings, so a player who leaves while at the terminal keeps it busy for everyone, as before (from the next game start)."; Log.LogInfo($"{Name}: off in the settings"); return; }
            Safety.Setup(new Harmony(Guid));
            Log.LogInfo($"{Name} {Version} loaded");
        }

        internal static void TurnOff(string why) => Safety.Off = why;
    }
}
