using BepInEx.Configuration;

namespace ModpackHarmonizer.Firing
{
    internal enum Access { Off, HostOnly, Everyone }

    /// <summary>This part's own settings (in its sections of nine78.modpackharmonizer.cfg), and when they can be changed.</summary>
    internal static class Settings
    {
        internal static ConfigEntry<string> Died, Fired, Separately, Pin;
        internal static ConfigEntry<bool> RequirePin, OnlyAtStartOfRun, Enabled;
        internal static ConfigEntry<Access> Terminal;

        internal static void Bind(ConfigFile c)
        {
            const string InCharge = "The terminal sets this when you choose what happens. It's the Harmony name of the mod that decides, or \"normal game\". If it's empty, or that mod can't be used, it's the supported mod meant to keep the most.";
            Enabled = c.Bind(Plugin.Section("General"), "Enabled", true, "Switch off conflicting patches while the game is running. Turning this off puts them back.");
            Died = c.Bind(Plugin.Section("In charge"), "WhenEveryoneDies", "", InCharge);
            Fired = c.Bind(Plugin.Section("In charge"), "WhenFired", "", InCharge);
            Separately = c.Bind(Plugin.Section("In charge"), "WhenFiredSeparately", "", "The terminal sets this too. It's whether scrap and gear are kept or lost when you're fired, if that's chosen separately (it needs KeepFurniture by PixL). Example: fired.scrap=kept,fired.gear=lost");
            Terminal = c.Bind(Plugin.Section("Terminal"), "Access", Access.HostOnly, "Who can change things at the ship's terminal: Off, HostOnly or Everyone.");
            RequirePin = c.Bind(Plugin.Section("Terminal"), "RequirePin", false, "Ask for the PIN before anything can be changed at the terminal.");
            Pin = c.Bind(Plugin.Section("Terminal"), "Pin", "0000", "The PIN, if RequirePin is on. Digits only. Everyone knows the default, so change it.");
            OnlyAtStartOfRun = c.Bind(Plugin.Section("Terminal"), "OnlyAtStartOfRun", false, "Only let the terminal change things at the start of a run: in orbit, before the first day has passed.");
            foreach (ConfigEntryBase e in new ConfigEntryBase[] { Enabled, Died, Fired, Separately }) OnChange(e);
        }

        static void OnChange(ConfigEntryBase e) => e.ConfigFile.SettingChanged += (_, change) =>
        {
            if (change.ChangedSetting == e) Safety.Try("changing " + e.Definition.Key, () => { Deciders.Apply(); Net.SendChoices(); });
        };

        internal static ConfigEntry<string> InCharge(When when) => when == When.Fired ? Fired : Died;

        /// <summary>An event may be happening, so nothing can change now.</summary>
        internal static bool Busy => StartOfRound.Instance != null && (StartOfRound.Instance.firingPlayersCutsceneRunning || StartOfRound.Instance.shipIsLeaving);

        internal static bool StartOfRun => StartOfRound.Instance != null && StartOfRound.Instance.inShipPhase
            && StartOfRound.Instance.gameStats.daysSpent == 0 && TimeOfDay.Instance != null && TimeOfDay.Instance.timesFulfilledQuota == 0;
    }
}
