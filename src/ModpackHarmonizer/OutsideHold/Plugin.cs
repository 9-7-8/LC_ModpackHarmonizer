using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace ModpackHarmonizer.OutsideHold
{
    /// <summary>The outside-spawn hold (added 2026-12-04 night, queue item 5ac). Her words: "this is us restoring vanilla behavior: dangerous
    /// mobs don't spawn outside before a certain hour"; "it should apply univerally ... by default they don't / cant't spawn in until the
    /// vanilla time"; "dangerous" means "it actively pursues the player in some way AND can deal direct damage to the player". Modded
    /// monsters (the Wendigo SCP-323-1 and the Flesh Beast SCP-427-1 on 2026-12-04) appeared outside in the morning. This keeps every
    /// dangerous monster, from any mod, from arriving outside before the hour vanilla's own outside monsters can first arrive.
    /// Which monsters count is in <see cref="Danger"/>.
    /// Since 0.1.28 it is OFF by default (her words 2026-12-12: "the options for the config setting should be allow monsters outside before
    /// 11 a.m. ... either no or let my mods decide"; "The vanilla behavior, like the automatically downloaded behavior of mod pack harmonizer,
    /// should have let my mods decided checked ... otherwise that would be mod pack harmonizer doing a new thing without saying so"): the hold
    /// only runs when "Allow outside monsters before the hour" is set to "No", so mods such as Extermination Crew can bring monsters early.</summary>
    internal static class Plugin
    {
        public const string Guid = HarmonizerPlugin.Guid + ".outsidehold", Name = HarmonizerPlugin.Name + ": Outside spawn hold", Version = HarmonizerPlugin.Version;
        internal const string Title = "Outside spawn hold";
        internal static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource(HarmonizerPlugin.Name + "/OutsideHold");

        internal static string Section(string section) => Part.SectionName(Title, section);

        internal const string LetMods = "Let my mods decide", No = "No";
        internal static ConfigEntry<string> Allow;
        internal static ConfigEntry<int> Until;
        internal static ConfigEntry<string> AlsoHold, NeverHold;

        internal static void Start(ConfigFile config)
        {
            Allow = config.Bind(Section("General"), "Allow outside monsters before the hour", LetMods, new ConfigDescription(
                "\"Let my mods decide\" (the default): this part does nothing, and monsters come outside whenever their mods (Extermination Crew, monster mods, the game) bring them. "
                + "\"No\": every dangerous outside monster, from any mod, waits until the hour below, as vanilla's own outside monsters (Forest Keepers, Eyeless Dogs, Old Birds) do. "
                + "Only outside monsters count (the game or the moons list them as outside or daytime spawns); inside monsters are never touched. In an eclipse vanilla brings them from the start, so there's no hold then. "
                + "\"Dangerous\" = it actively goes after players AND can hurt them directly; passive and daytime creatures (Manticoils, bees, Tulip Snakes) aren't held. "
                + "A dangerous monster a mod tries to put outside earlier is kept out (vanilla's outside spawning skips it; any other way, it's removed the moment it appears). "
                + "Monsters a player summons or turns into next to themselves (a die roll, a mask) aren't held. Only the host's setting counts; a change counts from the next game start.",
                new AcceptableValueList<string>(LetMods, No)));
            Until = config.Bind(Section("General"), "Hold until hour", Danger.VanillaHour,
                new ConfigDescription($"With \"No\" above: the in-game hour (24-hour clock; the day starts at 6) before which dangerous monsters can't arrive outside. {Danger.VanillaHour} is the earliest hour vanilla's own outside spawning can bring a monster on any vanilla moon (Artifice; most moons later). Changes count at once.",
                    new AcceptableValueRange<int>(6, 23)));
            AlsoHold = config.Bind(Section("General"), "Also hold", "",
                "Monster names (as in the log or the bestiary, comma-separated) to treat as dangerous even though this mod doesn't. Changes count at once.");
            NeverHold = config.Bind(Section("General"), "Never hold", "",
                "Monster names (comma-separated) to never hold, even though this mod treats them as dangerous. Changes count at once.");
            LethalConfigSupport.TryRegister(config, null, Log,
                Section("General") + "/Hold until hour", Section("General") + "/Also hold", Section("General") + "/Never hold");
            if (Allow.Value != No) { Safety.Off = "Set to \"Let my mods decide\", so monsters come outside whenever their mods make them (set \"Allow outside monsters before the hour\" to \"No\" to hold them)."; Log.LogInfo($"{Name}: let the mods decide (the hold is off)"); return; }
            Safety.Setup(new Harmony(Guid));
            Log.LogInfo($"{Name} {Version} loaded");
        }

        internal static void TurnOff(string why) => Safety.Off = why;
    }
}
