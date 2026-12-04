using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;

namespace ModpackHarmonizer.Startup
{
    /// <summary>The startup part (added 2026-12-04, no older mod): FastStartup 1.1.2 gave up skipping the splash screens in big
    /// packs, because it counted its Duration from game start instead of from when its loop started. The fix itself is in
    /// ModpackHarmonizer.Preloader.dll (BepInEx/patchers): FastStartup starts its loop in its own Awake, long before this plugin
    /// loads, so only a preloader can reach it in time. This part binds its on/off setting, shows what the preloader did in the
    /// log and the terminal menu, and does nothing without FastStartup. ModpackHarmonizer.HarmonizerPlugin starts it.</summary>
    internal static class Plugin
    {
        public const string Guid = HarmonizerPlugin.Guid + ".startup", Name = HarmonizerPlugin.Name + ": startup", Version = HarmonizerPlugin.Version;
        internal const string Title = "Startup";
        internal const string FastStartupGuid = "dev.flero.lethal.FastStartup";
        internal static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource(HarmonizerPlugin.Name + "/Startup");

        internal static string Section(string section) => Part.SectionName(Title, section);

        internal static bool FastStartup => Chainloader.PluginInfos.ContainsKey(FastStartupGuid);

        internal static void Start(ConfigFile config)
        {
            Settings.Bind(config);
            LethalConfigSupport.TryRegister(config, null, Log);
            if (!FastStartup) { Safety.Off = "FastStartup isn't installed, so there's nothing to do."; Log.LogInfo($"{Name}: FastStartup isn't installed, nothing to do"); return; }
            Safety.Check();
            // the preloader's own log line can be lost (it may run before BepInEx's log files start), so say what it did here
            if (Safety.Off != null) Log.LogWarning(Safety.Off);
            else { Log.LogInfo(Safety.Result); Safety.WatchFirstScene(); }
            Log.LogInfo($"{Name} {Version} loaded");
        }

        internal static void TurnOff(string why) => Safety.Off = why;
    }
}
