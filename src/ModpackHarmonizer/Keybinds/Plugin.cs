using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace ModpackHarmonizer.Keybinds
{
    /// <summary>The keybinds part (added 2026-12-05, queue 5cc + 5cf). Her words: "create a mod harmonizer patch to automatically fix
    /// keybind conflicts, and to try to always keep the flashlight as F", and the rule for where a moved key goes: "as close to the S key
    /// as possible ... keys they can hit with their left hand, if possible ... a list of what keys are already used by vanilla lethal
    /// company, what keys are used by our core mods, and then try to always keep those the same, and force new mods after that to respect
    /// those and pick new keys." The work is in <see cref="Safety"/>.</summary>
    internal static class Plugin
    {
        public const string Guid = HarmonizerPlugin.Guid + ".keybinds", Name = HarmonizerPlugin.Name + ": Keybinds", Version = HarmonizerPlugin.Version;
        internal const string Title = "Keybinds";
        internal static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource(HarmonizerPlugin.Name + "/Keybinds");

        internal static string Section(string section) => Part.SectionName(Title, section);

        /// <summary>The core mods with keys of their own (Modpack Builder's Core essentials, 2026-12-05), in order: on a clash between two of
        /// them, the earlier keeps its key. ReservedFlashlightSlot keeps the flashlight on F (her words); ReservedWalkieSlot keeps the walkie on X (her answer, 2026-12-05).</summary>
        internal const string DefaultCore = "FlipMods.ReservedItemSlotCore, FlipMods.ReservedFlashlightSlot, FlipMods.ReservedWalkieSlot, com.malco.lethalcompany.moreshipupgrades";

        /// <summary>Mods whose keys only work in their own screen or as a combination, so they don't clash with play: Interactive Terminal
        /// API's keys move the cursor in its terminal screens (W/S/A/D, Enter, Escape there are what a player expects), SpectateEnemies' only act while
        /// spectating (E, right mouse), Emergency Dice's fly keys are meant to be Space/Ctrl like jump and crouch, Sell Bodies' GameBoy keys only act while it's held
        /// (Load Cartridge on E, like a held item's own E; her answer "Keep E", 2026-12-05), and QuickQuitToMenu's
        /// key only acts with Ctrl+Shift+Alt held.</summary>
        internal const string DefaultLeftAlone = "WhiteSpike.InteractiveTerminalAPI, Taffyko.LethalCompany.QuickQuitToMenu, SpectateEnemy, Theronguard.EmergencyDice, Entity378.sellbodies";

        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<string> Core, LeftAlone;

        internal static void Start(ConfigFile config)
        {
            Enabled = config.Bind(Section("General"), "Enabled", true,
                "When two mods (or a mod and the game) use the same key, the newer mod's key is moved to a free key near S that the left hand can reach (C, 3, 4, 5, ...). The game's own keys and the core mods' keys (the flashlight on F, the walkie on X, hotbar swap on Left Alt) never move, and keys you changed yourself are never touched. It only moves keys that are still at the mod's default, and remembers its picks, so a mod added later moves instead of one you already know. Works from the next game start.");
            Core = config.Bind(Section("General"), "Core mods", DefaultCore,
                "Plugin GUIDs (comma-separated) of the mods whose keys never move, like the game's own. On a clash between two of them, the one earlier in this list keeps its key.");
            LeftAlone = config.Bind(Section("General"), "Mods left alone", DefaultLeftAlone,
                "Plugin GUIDs (comma-separated) of mods whose keys only work in their own screen or with other keys held, so they never clash with play and are never moved or counted (Interactive Terminal API's menu keys, SpectateEnemies' spectator keys, Emergency Dice's fly keys on Space/Ctrl, Sell Bodies' GameBoy keys while it's held, QuickQuitToMenu's Ctrl+Shift+Alt+Q).");
            LethalConfigSupport.TryRegister(config, null, Log);
            if (!Enabled.Value) { Safety.Off = "It's OFF in the settings, so keys that clash stay as the mods set them (from the next game start)."; Log.LogInfo($"{Name}: off in the settings"); return; }
            Safety.Setup(new Harmony(Guid));
            Log.LogInfo($"{Name} {Version} loaded");
        }

        internal static void TurnOff(string why) => Safety.Off = why;
    }
}
