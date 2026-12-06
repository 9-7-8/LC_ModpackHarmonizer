using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace ModpackHarmonizer.MoonDropship
{
    /// <summary>The older moons' dropship part (added 2026-12-05, queue item 5dc): each moon scene has its own copy of the item dropship.
    /// Moons built before the game added the Company Cruiser (v55) have a copy without the rope fields (ropes, ropeDestinations), so on
    /// v81 they load as null. ItemDropship.Update reads ropes[0] every frame on every game, before anything else, so it throws a
    /// NullReferenceException every frame for the whole landing (22,007 on Outpost 31, 10,233 on Crest in one friends session), and the
    /// host's deliveries never come (the rest of Update never runs). This gives such a dropship a hidden stand-in rope, so the game's own
    /// rope code finds a rope that's never shown and skips it, as it does on a vanilla moon until a cruiser is delivered. Any moon,
    /// any mod; a dropship that has its ropes is never touched.</summary>
    internal static class Plugin
    {
        public const string Guid = HarmonizerPlugin.Guid + ".moondropship", Name = HarmonizerPlugin.Name + ": Older moons' dropship", Version = HarmonizerPlugin.Version;
        internal const string Title = "Older moons' dropship";
        internal static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource(HarmonizerPlugin.Name + "/MoonDropship");

        internal static string Section(string section) => Part.SectionName(Title, section);

        internal static ConfigEntry<bool> Enabled;

        internal static void Start(ConfigFile config)
        {
            Enabled = config.Bind(Section("General"), "Enabled", true,
                "Any moon: a moon made before the Company Cruiser update (Outpost 31, Crest and others) has an item dropship without the ropes v81's dropship code reads every frame. Without this, that moon throws a NullReferenceException in ItemDropship.Update every frame you're on it (lag), and bought items are never delivered there. This gives such a dropship a hidden stand-in rope, only when its own are missing. Works from the next game start.");
            LethalConfigSupport.TryRegister(config, null, Log);
            if (!Enabled.Value) { Safety.Off = "It's OFF in the settings, so older moons' dropships throw an error every frame as before (from the next game start)."; Log.LogInfo($"{Name}: off in the settings"); return; }
            Safety.Setup(new Harmony(Guid));
            Log.LogInfo($"{Name} {Version} loaded");
        }

        internal static void TurnOff(string why) => Safety.Off = why;
    }
}
