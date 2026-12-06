using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace ModpackHarmonizer.MoonFilter
{
    /// <summary>The moon filter part (added 2026-12-05, queue item 5eb; her words: "we need a way to list all the moons with no weather on
    /// the terminal", then "filter weather does not appear to work"). LethalLevelLoader has the terminal words "filter weather" (only
    /// moons with no weather) and "filter price" (only moons the crew can afford). DawnLib 0.9.27 registers its own "filter" command
    /// (moons by content tag), which wins the keyword, so "filter weather" looked for a tag called weather and found none; and DawnLib
    /// draws the moons page itself, so LethalLevelLoader's filter couldn't show there anyway. With this on, DawnLib's filter command
    /// takes "weather" and "price" with LethalLevelLoader's own rules (on DawnLib's moons page, and in LethalLevelLoader's setting, for
    /// when LethalLevelLoader draws the page); "filter none" / "filter reset" clear them too. Adds no filter LethalLevelLoader doesn't
    /// have; does nothing unless both mods are installed.</summary>
    internal static class Plugin
    {
        public const string Guid = HarmonizerPlugin.Guid + ".moonfilter", Name = HarmonizerPlugin.Name + ": Moon filter", Version = HarmonizerPlugin.Version;
        internal const string Title = "Moon filter";
        internal const string DawnLibGuid = "com.github.teamxiaolan.dawnlib";
        internal const string LethalLevelLoaderGuid = Tokucade.Plugin.LethalLevelLoaderGuid;
        internal static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource(HarmonizerPlugin.Name + "/MoonFilter");

        internal static string Section(string section) => Part.SectionName(Title, section);

        internal static ConfigEntry<bool> Enabled;

        internal static void Start(ConfigFile config)
        {
            Enabled = config.Bind(Section("General"), "Enabled", true,
                "LethalLevelLoader's terminal words \"filter weather\" (only moons with no weather) and \"filter price\" (only moons you can afford) stopped working with DawnLib, whose own \"filter\" command (moons by tag) takes the word first and looked for a tag called weather. With this on, DawnLib's filter also takes \"weather\" and \"price\", with LethalLevelLoader's own rules, on the moons page; \"filter none\" or \"filter reset\" clears them. Does nothing unless DawnLib and LethalLevelLoader are both installed. Works from the next game start.");
            LethalConfigSupport.TryRegister(config, null, Log);
            if (!Chainloader.PluginInfos.ContainsKey(DawnLibGuid) || !Chainloader.PluginInfos.ContainsKey(LethalLevelLoaderGuid))
            { Safety.Off = "DawnLib and LethalLevelLoader aren't both installed, so there's nothing to do."; Log.LogInfo($"{Name}: not both mods installed, nothing to do"); return; }
            if (!Enabled.Value) { Safety.Off = "It's OFF in the settings, so \"filter weather\" and \"filter price\" go to DawnLib's tag filter, which has no such tags (from the next game start)."; Log.LogInfo($"{Name}: off in the settings"); return; }
            Safety.Setup(new Harmony(Guid));
            if (Safety.Off == null) Log.LogInfo($"{Name} {Version} loaded");
        }

        internal static void TurnOff(string why) => Safety.Off = why;
    }
}
