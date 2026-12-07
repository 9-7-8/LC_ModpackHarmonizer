using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace ModpackHarmonizer.Quota
{
    /// <summary>The quota part (added 2026-12-04, 0.1.4): MoneyForKills 1.4.4 (Plotection) has a prefix on TimeOfDay.SetNewProfitQuota
    /// that skips the game's method until the deadline (its way of keeping the quota until then, instead of the game's early new quota
    /// once the quota is met). Other mods still run their own code on that call as if a new quota had started:
    /// - ProgressiveDeadline 2.0.0's postfix sets a new deadline every day the quota is met, so the deadline never comes
    ///   (her friends session, 2026-12-04: "1 day left to meet quota" three days in a row);
    /// - Lategame Upgrades 3.14.3's prefix gives the quota's Player Credits (and its item progression upgrade) again every such day;
    /// - Emergency Dice Updated 1.14.2's postfix ends its "Increased Rate" effect ("for this quota") while the quota goes on.
    /// This makes each of them wait for the new quota that really starts (at the deadline). It changes nothing else, and nothing
    /// without MoneyForKills or without any of the three.</summary>
    internal static class Plugin
    {
        public const string Guid = HarmonizerPlugin.Guid + ".quota", Name = HarmonizerPlugin.Name + ": Quota", Version = HarmonizerPlugin.Version;
        internal const string Title = "Quota";
        internal const string MoneyForKillsGuid = "Jack.MoneyForKills", ProgressiveDeadlineGuid = "LethalOrg.ProgressiveDeadline",
            LateGameUpgradesGuid = "com.malco.lethalcompany.moreshipupgrades", EmergencyDiceGuid = "Theronguard.EmergencyDice";
        internal static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource(HarmonizerPlugin.Name + "/Quota");

        internal static string Section(string section) => Part.SectionName(Title, section);

        internal static bool Has(string guid) => Chainloader.PluginInfos.ContainsKey(guid);

        internal static ConfigEntry<bool> Enabled, SendCarryover, CompanyEndsDeadline;

        internal static void Start(ConfigFile config)
        {
            Enabled = config.Bind(Section("General"), "Enabled", true,
                "MoneyForKills keeps the quota until the deadline (it skips the game's early new quota). With this on, ProgressiveDeadline, Lategame Upgrades and Emergency Dice wait for the new quota that really starts: ProgressiveDeadline no longer sets a new deadline every day the quota is met (the deadline never came), Lategame Upgrades gives the quota's Player Credits once per quota, and Emergency Dice's Increased Rate lasts the whole quota. Off turns the whole Quota part off, the two settings below included. Does nothing without MoneyForKills. Works from the next game start.");
            SendCarryover = config.Bind(Section("General"), "Guests get the carried-over quota", true,
                "MoneyForKills carries a met quota's extra into the next quota, but only on the host's game: each guest's \"quota so far\" starts at 0, so from the second quota on the host sees more than the guests. With this on, the host sends its number to every guest when a new quota starts. Everyone should have it on (the host sends, guests receive). Not tested in a game (MoneyForKills support is deprecated). Does nothing without MoneyForKills. Works from the next game start.");
            CompanyEndsDeadline = config.Bind(Section("General"), "Leaving the Company ends a met quota on its last day", true,
                "With MoneyForKills keeping a met quota until the deadline, the last day could loop at the Company: leaving it added time instead of using it up, so the deadline never came (and AutoFlyToCompany kept sending the ship back). With this on, leaving the Company never adds time, and when the quota is met with less than a day left, leaving the Company ends the deadline so the new quota starts. Not tested in a game (MoneyForKills support is deprecated). Does nothing without MoneyForKills. Works from the next game start.");
            LethalConfigSupport.TryRegister(config, null, Log);
            if (!Has(MoneyForKillsGuid)) { Safety.Off = "MoneyForKills isn't installed, so the game starts each new quota itself and there's nothing to do."; Log.LogInfo($"{Name}: MoneyForKills isn't installed, nothing to do"); return; }
            if (!Enabled.Value) { Safety.Off = "It's OFF in the settings, so those mods work as before (from the next game start)."; Log.LogInfo($"{Name}: off in the settings"); return; }
            var harmony = new Harmony(Guid);
            if (Has(ProgressiveDeadlineGuid) || Has(LateGameUpgradesGuid) || Has(EmergencyDiceGuid)) Safety.Setup(harmony);
            if (SendCarryover.Value) Carryover.Setup(harmony); else Carryover.Off = "Guests' quota sync is OFF in the settings.";
            if (CompanyEndsDeadline.Value) CompanyDeadline.Setup(harmony); else CompanyDeadline.Off = "The Company deadline fix is OFF in the settings.";
            Log.LogInfo($"{Name} {Version} loaded");
        }

        internal static void TurnOff(string why) { Safety.Off = why; Carryover.Off = why; CompanyDeadline.Off = why; }
    }
}
