using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace ModpackHarmonizer.Deadline
{
    /// <summary>The deadline part (added 2026-12-05, queue 5cb part 2; her answers "Patch it" and "Turn one command off"). Up to three
    /// mods set the deadline length when a new quota starts (Configurable Quota 2.0.0, ProgressiveDeadline 2.0.0, ExtraDaysToDeadline
    /// 2.2.2), and the last one by load order won. Two mods sell extra deadline days at the terminal (ExtraDaysToDeadline's "buyday",
    /// Extend Deadline 1.0.4's "extend deadline"). This part:
    /// - makes ExtraDaysToDeadline step aside when another deadline mod is installed (its own check meant to, but is written so it
    ///   never does);
    /// - with Configurable Quota and ProgressiveDeadline both installed, the longer deadline of the two wins (at the start of a run and
    ///   at each new quota), and the days counter is kept matching the time left;
    /// - with Extend Deadline and ExtraDaysToDeadline both installed, turns Extend Deadline's command (and its enemy spawn workaround,
    ///   which only serves its own extra days) off, and keeps ExtraDaysToDeadline's "buyday". The work is in <see cref="Safety"/>.</summary>
    internal static class Plugin
    {
        public const string Guid = HarmonizerPlugin.Guid + ".deadline", Name = HarmonizerPlugin.Name + ": Deadline", Version = HarmonizerPlugin.Version;
        internal const string Title = "Deadline";
        internal const string ConfigurableQuotaGuid = "com.seeya.configurablequota", ProgressiveDeadlineGuid = "LethalOrg.ProgressiveDeadline",
            ExtraDaysGuid = "ExtraDaysToDeadline", ExtendDeadlineGuid = "com.github.WhiteSpike.ExtendDeadline";
        /// <summary>The deadline mods ExtraDaysToDeadline's own ResetDeadline means to step aside for, plus Configurable Quota.</summary>
        internal static readonly string[] OtherDeadlineMods = { ConfigurableQuotaGuid, ProgressiveDeadlineGuid, "Haha.DynamicDeadline", "BrutalCompany", "BrutalCompanyPlus" };
        internal static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource(HarmonizerPlugin.Name + "/Deadline");

        internal static string Section(string section) => Part.SectionName(Title, section);
        internal static bool Has(string guid) => Chainloader.PluginInfos.ContainsKey(guid);

        internal static ConfigEntry<bool> Enabled;

        internal static void Start(ConfigFile config)
        {
            Enabled = config.Bind(Section("General"), "Enabled", true,
                "When more than one mod sets the deadline: ExtraDaysToDeadline steps aside for Configurable Quota or ProgressiveDeadline (as it means to), and with both of those the longer deadline wins, with the days counter matching the time left. With Extend Deadline and ExtraDaysToDeadline both installed, Extend Deadline's 'extend deadline' command is off and ExtraDaysToDeadline's 'buyday' stays (it costs about half the quota per day instead of a flat 800, and it's the better known). Does nothing without those mods. Works from the next game start.");
            LethalConfigSupport.TryRegister(config, null, Log);
            bool extraDays = Has(ExtraDaysGuid), cq = Has(ConfigurableQuotaGuid), pd = Has(ProgressiveDeadlineGuid);
            bool stepAside = extraDays && System.Array.Exists(OtherDeadlineMods, Has), longer = cq && pd, oneCommand = extraDays && Has(ExtendDeadlineGuid);
            if (!stepAside && !longer && !oneCommand)
            { Safety.Off = "Only one deadline mod is installed (or none), so there's nothing to do."; Log.LogInfo($"{Name}: not two deadline mods, nothing to do"); return; }
            if (!Enabled.Value) { Safety.Off = "It's OFF in the settings, so those mods work as before (from the next game start)."; Log.LogInfo($"{Name}: off in the settings"); return; }
            Safety.Setup(new Harmony(Guid), stepAside, longer, oneCommand);
            Log.LogInfo($"{Name} {Version} loaded");
        }

        internal static void TurnOff(string why) => Safety.Off = why;
    }
}
