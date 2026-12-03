using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Newtonsoft.Json;

namespace ModpackHarmonizer.Firing
{
    // Changing other mods' settings: backing them up first, writing them safely, and making their mod notice.
    internal static partial class OtherMods
    {
        internal static string Folder => Path.Combine(Paths.ConfigPath, "FiringTeamWipePatcher-backups");
        static string OriginalsFile => Path.Combine(Folder, "original-values.json");

        /// <summary>Host only. Backs up and changes a setting, then makes sure its mod will notice, if we know how. Returns null
        /// if it worked, or what went wrong.</summary>
        internal static string Set(Found found, string value)
        {
            var entry = found.Entry;
            string before = entry.GetSerializedValue();
            if (before == value) return null;
            try { Backup(entry, found.Id, before); }
            catch (Exception e)
            {
                Plugin.Log.LogError($"{found.Id} couldn't be backed up, so it wasn't changed: {e}");
                return "it couldn't be backed up, so it wasn't changed";
            }

            Changing = true;
            try { entry.SetSerializedValue(value); } // the mod's own SettingChanged handlers run here
            finally { Changing = false; }
            // BepInEx only logs a warning if it can't read the value, so check that it changed
            string now = entry.GetSerializedValue();
            if (now != value) return "it's still " + now;
            if (!entry.ConfigFile.SaveOnConfigSet) entry.ConfigFile.Save();

            string problem = Use(found);
            Plugin.Log.LogInfo($"{found.Id}: {before} -> {value}{(problem == null ? "" : $", but {problem}")}");
            return problem;
        }

        /// <summary>Our menu is changing a setting right now.</summary>
        internal static bool Changing;

        /// <summary>Makes sure a setting's mod will use its new value, if we know how. Returns null, or what went wrong.</summary>
        internal static string Use(Found found)
        {
            string problem = null;
            if (found.Known == null) return null;
            foreach (string at in found.Known.Rebuild) problem = Refresh(at) ?? problem;
            return found.Known.Again == null || StartOfRound.Instance == null ? problem : RunAgain(found) ?? problem; // with no lobby, it'll run when one starts
        }

        /// <summary>False if its mod's patches for this setting aren't on, so it does nothing. For example, if ScienceBird Tweaks
        /// didn't finish loading.</summary>
        internal static bool InUse(Found found)
        {
            if (found.Known?.Again != null && AgainPatch(found) == null) return false;
            if (found.Known?.Needs == null) return true;
            var parts = found.Known.Needs.Split('|');
            var type = typeof(StartOfRound).Assembly.GetType(parts[0]);
            return type != null && Deciders.PatchesOn(AccessTools.Method(type, parts[1])).Any(p => PluginOf(p.patch) == found.Mod);
        }

        static Patch AgainPatch(Found found)
        {
            var parts = found.Known.Again.Split('|');
            return Deciders.PatchesOn(AccessTools.Method(typeof(StartOfRound), "Start")).Select(p => p.patch)
                .FirstOrDefault(p => p.PatchMethod.DeclaringType?.Name == parts[0] && p.PatchMethod.Name == parts[1] && PluginOf(p) == found.Mod);
        }

        /// <summary>The moon that the game itself starts at, saved as the lobby starts.</summary>
        internal static int GamesPlanet;

        /// <summary>Runs the mod's own code for a starting lobby again. Its code doesn't go back to the game's own moon, so start there.</summary>
        static string RunAgain(Found found)
        {
            var patch = AgainPatch(found);
            if (patch == null) return $"{found.Mod.Metadata.Name}'s code for it isn't being used, so a new lobby is needed";
            try
            {
                StartOfRound.Instance.defaultPlanet = GamesPlanet;
                patch.PatchMethod.Invoke(null, new object[] { StartOfRound.Instance });
                return null;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Couldn't run {found.Known.Again} again: {e}");
                return $"{found.Mod.Metadata.Name} couldn't use it, so a new lobby is needed";
            }
        }

        /// <summary>Writes a new file first, so a crash partway through can't lose what's already saved.</summary>
        internal static void WriteSafely(string file, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string temp = file + ".new";
            File.WriteAllText(temp, text);
            if (File.Exists(file)) File.Replace(temp, file, null);
            else File.Move(temp, file);
        }

        static void Backup(ConfigEntryBase entry, string id, string value)
        {
            Directory.CreateDirectory(Folder);
            string source = entry.ConfigFile.ConfigFilePath;
            // the same folders as in BepInEx/config, so two files with the same name can't get mixed up
            string relative = Path.GetRelativePath(Paths.ConfigPath, source);
            if (relative.StartsWith("..") || Path.IsPathRooted(relative)) relative = Path.Combine("elsewhere", Path.GetFileName(source));
            string copy = Path.Combine(Folder, relative);
            if (!File.Exists(copy)) // the first copy is the original, so it's never replaced
            {
                if (!File.Exists(source)) entry.ConfigFile.Save();
                Directory.CreateDirectory(Path.GetDirectoryName(copy));
                File.Copy(source, copy);
            }
            var originals = Originals();
            if (originals.ContainsKey(id)) return;
            originals[id] = value;
            WriteSafely(OriginalsFile, JsonConvert.SerializeObject(originals, Formatting.Indented));
        }

        /// <summary>Each changed setting's value from before we first changed it. Fails if the file can't be read, so that a
        /// damaged file is never replaced with an empty one.</summary>
        internal static Dictionary<string, string> Originals() => File.Exists(OriginalsFile)
            ? JsonConvert.DeserializeObject<Dictionary<string, string>>(File.ReadAllText(OriginalsFile)) ?? throw new InvalidDataException("original-values.json is empty")
            : new Dictionary<string, string>();

        /// <summary>Makes other mods' transpilers on a method run again, so they read their settings again. When a method's
        /// patches change, HarmonyX rebuilds it from the game's original code and runs every transpiler on it. Adding and
        /// removing an empty patch is enough. It can't add a patch that a mod decided not to add at startup.</summary>
        static string Refresh(string at)
        {
            string name = at.Replace('|', '.');
            var type = typeof(StartOfRound).Assembly.GetType(at.Split('|')[0]);
            MethodBase method = type == null ? null : AccessTools.Method(type, at.Split('|')[1]);
            if (method == null) return $"{name} doesn't exist any more";
            if (Harmony.GetPatchInfo(method)?.Transpilers.Any() != true) return null; // nothing there reads a setting
            var empty = AccessTools.Method(typeof(OtherMods), nameof(Empty));
            var harmony = new Harmony(Plugin.Guid + ".refresh");
            string problem = null;
            try { harmony.Patch(method, prefix: new HarmonyMethod(empty)); }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Couldn't rebuild {name}: {e}");
                problem = $"{name} couldn't be rebuilt, so the game needs a restart";
            }
            try { harmony.Unpatch(method, empty); }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Couldn't remove the empty patch from {name}: {e}");
                problem = problem ?? $"{name} wasn't rebuilt properly, so the game needs a restart";
            }
            return problem;
        }

        static void Empty() { }
    }
}
