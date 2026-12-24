using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using BepInEx.Logging;

namespace ModpackHarmonizer.CallFix
{
    /// <summary>The v81 call fixer part (added 2026-12-04 night; her answer to the broken-mods plan: "In Modpack Harmonizer"). Older mods
    /// that call game methods whose parameters v81 changed (Scary Coil Head, Stealthy Masks / DramaMask, Anomalous Ducks, Gnomes, PjonkGoose; Rats for SnowyLib 1.30.0) can't run that
    /// code, and Harmony can't patch it. The fix is in ModpackHarmonizer.Preloader.dll (BepInEx/patchers, CallFixer): it loads a fixed
    /// copy of each such mod from BepInEx/cache before the mod loads. This part binds its on/off setting and shows what the preloader
    /// did in the log and the terminal menu. It adds no patches of its own.</summary>
    internal static class Plugin
    {
        public const string Guid = HarmonizerPlugin.Guid + ".callfix", Name = HarmonizerPlugin.Name + ": v81 call fixer", Version = HarmonizerPlugin.Version;
        internal const string Title = "v81 call fixer";
        internal const string PreloaderType = "ModpackHarmonizer.Preloader.CallFixer, ModpackHarmonizer.Preloader";
        internal static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource(HarmonizerPlugin.Name + "/CallFix");

        internal static ConfigEntry<bool> Enabled;
        internal static string Off, Summary;

        internal static void Start(ConfigFile config)
        {
            Enabled = config.Bind(Part.SectionName(Title, "General"), "Enabled", true,
                "Scary Coil Head, Stealthy Masks (DramaMask), Anomalous Ducks, Gnomes, PjonkGoose, Shiba Bat Inu and Rats: these older mods call game methods (or read a field) that v81 changed, or (Rats) a SnowyLib method that SnowyLib 1.30.0 changed, so parts of them can't run (their monsters freeze or error, the goose can't use doors, the Shiba's bat hits never reach other players, the mask's stealth meter breaks, rats can't drop what they carry). Before they load, a fixed copy of each is made in BepInEx/cache with those calls changed to v81's (their own files aren't touched), and that copy loads instead. Works from the next game start.");
            LethalConfigSupport.TryRegister(config, null, Log);
            var fixer = Type.GetType(PreloaderType, false);
            if (fixer == null)
            {
                Off = "It can't work: ModpackHarmonizer.Preloader.dll is missing from BepInEx/patchers. Install Modpack Harmonizer from its zip again.";
                Log.LogWarning(Off);
                return;
            }
            Off = fixer.GetField("Off")?.GetValue(null) as string;
            var results = fixer.GetField("Results")?.GetValue(null) as IDictionary;
            var lines = new List<string>();
            if (results != null) foreach (DictionaryEntry e in results) lines.Add($"{e.Key}: {e.Value}");
            if (Off != null) { Log.LogInfo(Off); return; }
            if (lines.Count == 0) { Off = "None of the mods it fixes is installed, so there's nothing to do."; Log.LogInfo($"{Name}: {Off}"); return; }
            Summary = string.Join(". ", lines) + ".";
            foreach (var l in lines) Log.LogInfo(l);
        }

        internal static void TurnOff(string why) => Off = why;
    }

    /// <summary>The v81 call fixer's page of the "harmonize" terminal menu.</summary>
    internal class Menu : PartMenu
    {
        public override void Initialization()
        {
            var leave = Leave();
            Show(Plugin.Name, Plugin.Off ?? ("Older mods that call game methods v81 changed load as a fixed copy (from BepInEx/cache). " + Plugin.Summary), WithAllParts(leave));
        }
    }
}
