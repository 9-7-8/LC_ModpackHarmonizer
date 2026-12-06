using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace ModpackHarmonizer.FinesWindow
{
    /// <summary>The fines window part (added 2026-12-05, queue item 5eh; her words: "for harmonizer, if we have turned off fines for not
    /// recovering dead bodies / for dying, can you just hide that window entirely?"). With CustomDeathPenalty set to fine nothing (and
    /// raise the quota by nothing), the end-of-day penalty window still came up after every death, saying "DUE: $0". With this on, the
    /// window is skipped when the day's penalty took nothing: no credits, no quota raise. It still shows whenever anything is taken.
    /// Only the window: the fine and the quota are worked out exactly as before. Does nothing unless CustomDeathPenalty is installed
    /// (in the vanilla game a death always costs something unless the crew has almost no credits, and then the game's own window stays).</summary>
    internal static class Plugin
    {
        public const string Guid = HarmonizerPlugin.Guid + ".fineswindow", Name = HarmonizerPlugin.Name + ": Fines window", Version = HarmonizerPlugin.Version;
        internal const string Title = "Fines window";
        internal const string CustomDeathPenaltyGuid = Insurance.Plugin.CustomDeathPenaltyGuid;
        internal static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource(HarmonizerPlugin.Name + "/FinesWindow");

        internal static string Section(string section) => Part.SectionName(Title, section);

        internal static ConfigEntry<bool> Enabled;

        internal static void Start(ConfigFile config)
        {
            Enabled = config.Bind(Section("General"), "Enabled", true,
                "CustomDeathPenalty can turn the fines for dead players (and the quota raise for bodies left behind) off, but the game still showed its end-of-day penalty window after every death, saying \"DUE: $0\". With this on, that window is skipped when the day's penalty took nothing: no credits and no quota raise. It still shows whenever any credits are taken or the quota goes up. Only the window changes: credits and quota are worked out exactly as before. Does nothing unless CustomDeathPenalty is installed. Works from the next game start.");
            LethalConfigSupport.TryRegister(config, null, Log);
            if (!Chainloader.PluginInfos.ContainsKey(CustomDeathPenaltyGuid))
            { Safety.Off = "CustomDeathPenalty isn't installed, so there's nothing to do: the game's own penalty window shows as always."; Log.LogInfo($"{Name}: CustomDeathPenalty isn't installed, nothing to do"); return; }
            if (!Enabled.Value) { Safety.Off = "It's OFF in the settings, so the penalty window shows after every death, even when it takes nothing (from the next game start)."; Log.LogInfo($"{Name}: off in the settings"); return; }
            Safety.Setup(new Harmony(Guid));
            if (Safety.Off == null) Log.LogInfo($"{Name} {Version} loaded");
        }

        internal static void TurnOff(string why) => Safety.Off = why;
    }
}
