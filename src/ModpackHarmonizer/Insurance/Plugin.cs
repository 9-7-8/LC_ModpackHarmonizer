using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace ModpackHarmonizer.Insurance
{
    /// <summary>The death fines part (added 2026-12-05, queue 5ba Q12): CustomDeathPenalty and Lategame Upgrades' Life Insurance both
    /// change the fine for dead players, and which one wins depended on the load order (with CustomDeathPenalty first, Life Insurance
    /// did nothing). Decided 2026-12-05: CustomDeathPenalty's fine counts until Life Insurance is bought, then Life Insurance is applied
    /// on top of it, in the most generous version (<see cref="Rule"/>). Adds no fine or upgrade of its own; does nothing unless both
    /// mods are installed. ModpackHarmonizer.HarmonizerPlugin starts it after both have loaded and patched.</summary>
    internal static class Plugin
    {
        public const string Guid = HarmonizerPlugin.Guid + ".insurance", Name = HarmonizerPlugin.Name + ": Death fines", Version = HarmonizerPlugin.Version;
        internal const string Title = "Death fines";
        internal const string CustomDeathPenaltyGuid = "impulse.CustomDeathPenalty", LateGameUpgradesGuid = "com.malco.lethalcompany.moreshipupgrades";
        internal static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource(HarmonizerPlugin.Name + "/Insurance");

        internal static string Section(string section) => Part.SectionName(Title, section);

        internal static bool Has(string guid) => Chainloader.PluginInfos.ContainsKey(guid);

        internal static ConfigEntry<bool> Enabled;

        internal static void Start(ConfigFile config)
        {
            Enabled = config.Bind(Section("General"), "Enabled", true,
                "CustomDeathPenalty and Lategame Upgrades' Life Insurance both change the fine for dead players, and which one won depended on the load order. With this on, CustomDeathPenalty's fine counts until Life Insurance is bought; then Life Insurance is applied on top of it, whichever way charges less: the fine cut by Life Insurance's percentage, or the fine minus the saving Life Insurance gives in the vanilla game (20% of the credits x its percentage). Never below 0. Does nothing unless both mods are installed. Works from the next game start.");
            LethalConfigSupport.TryRegister(config, null, Log);
            if (!Has(CustomDeathPenaltyGuid) || !Has(LateGameUpgradesGuid))
            { Safety.Off = "CustomDeathPenalty and Lategame Upgrades aren't both installed, so there's nothing to do."; Log.LogInfo($"{Name}: not both mods installed, nothing to do"); return; }
            if (!Enabled.Value) { Safety.Off = "It's OFF in the settings, so the load order decides between the two (from the next game start)."; Log.LogInfo($"{Name}: off in the settings"); return; }
            Safety.Setup(new Harmony(Guid));
            Log.LogInfo($"{Name} {Version} loaded");
        }

        internal static void TurnOff(string why) => Safety.Off = why;
    }
}
