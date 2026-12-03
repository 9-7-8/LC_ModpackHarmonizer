using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;

namespace ModpackHarmonizer.Firing
{
    internal class Found
    {
        public PluginInfo Mod;
        public ConfigEntryBase Entry;
        /// <summary>From the roster, or null if it isn't there.</summary>
        public RosterSetting Known;
        /// <summary>Includes the file, because a mod can have several files with the same setting names.</summary>
        public string Id => Mod.Metadata.GUID + "|" + Path.GetFileName(Entry.ConfigFile.ConfigFilePath) + "|" + Entry.Definition.Section + "|" + Entry.Definition.Key;
    }

    /// <summary>Finds other mods' settings for team deaths and being fired. It only changes one when someone asks at the
    /// terminal. The first time, it backs up the whole config file and saves the old value (see OtherMods.Changing.cs).</summary>
    internal static partial class OtherMods
    {
        const string RnD = "nine78.companyrnd";

        /// <summary>Null if it couldn't be read. Then, this mod is off.</summary>
        internal static Roster Roster;

        internal static void LoadRoster()
        {
            using (var stream = typeof(OtherMods).Assembly.GetManifestResourceStream("Firing.roster.json") ?? throw new FileNotFoundException("Firing.roster.json isn't in the DLL"))
            using (var reader = new StreamReader(stream))
                Roster = Roster.Read(reader.ReadToEnd());
        }

        static readonly Dictionary<string, List<ConfigEntryBase>> cache = new Dictionary<string, List<ConfigEntryBase>>();

        /// <summary>Mods can add settings at any time, so look again each time the menu is built.</summary>
        internal static void LookAgain()
        {
            cache.Clear();
            settings.Clear();
        }

        static readonly Dictionary<string, Found> settings = new Dictionary<string, Found>();

        static List<ConfigEntryBase> EntriesOf(PluginInfo mod)
        {
            if (!cache.TryGetValue(mod.Metadata.GUID, out var entries))
                cache[mod.Metadata.GUID] = entries = FilesOf(mod.Instance).SelectMany(Entries).ToList();
            return entries;
        }

        /// <summary>A mod from the roster, if it's installed and has started.</summary>
        internal static PluginInfo Installed(string mod) =>
            Chainloader.PluginInfos.TryGetValue(Roster.Mods[mod].Plugin, out var info) && !(info.Instance is null) ? info : null;

        static bool IsAt(ConfigEntryBase e, string at)
        {
            var parts = at.Split('|'); // "?" means the section isn't known
            return e.Definition.Key == parts[1] && (parts[0] == "?" || e.Definition.Section == parts[0]);
        }

        /// <summary>A roster mod's setting, or null unless there's exactly one match.</summary>
        internal static Found Setting(string mod, string at)
        {
            if (settings.TryGetValue(mod + "|" + at, out var already)) return already;
            var info = Installed(mod);
            var found = info == null ? new List<ConfigEntryBase>() : EntriesOf(info).Where(e => IsAt(e, at)).ToList();
            return settings[mod + "|" + at] = found.Count == 1 ? new Found { Mod = info, Entry = found[0], Known = KnownAt(info, found[0]) } : null;
        }

        static RosterSetting KnownAt(PluginInfo mod, ConfigEntryBase entry) => Roster.Lines.SelectMany(l => l.Entries)
            .Where(e => Roster.Mods[e.Mod].Plugin == mod.Metadata.GUID).SelectMany(e => e.Settings).FirstOrDefault(s => IsAt(entry, s.At));

        /// <summary>The value as this setting would write it, or null if it can't be that.</summary>
        internal static string Tidy(ConfigEntryBase entry, string value)
        {
            try
            {
                object real = TomlTypeConverter.ConvertToValue(value, entry.SettingType);
                var limits = entry.Description?.AcceptableValues;
                return real == null || (limits != null && !limits.IsValid(real)) ? null : TomlTypeConverter.ConvertToString(real, entry.SettingType);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"{entry.Definition} can't be \"{value}\": {e.Message}");
                return null;
            }
        }

        // "Fired" by itself would also match things like "shells fired per burst"
        static readonly Regex AboutLosing = new Regex(
            @"\b(get|gets|getting|got|being|been|be|are|is|after|when|you're)\s+fired\b|\b(all|every)\s*(the\s+)?(players?|crew)\s+(are\s+|is\s+|have\s+|has\s+)?(dead|dies?|died)\b|\beverybody\s+dies\b|\beveryone\s+(dies|is\s+dead)\b|\b(full|entire|whole)\s+crew\s+(dies|is\s+lost)\b|\b(team|squad|crew)[\s-]*wipe\b|\bquota\s+failure\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>A setting's wording doesn't change, and searching thousands of them takes a noticeable moment, so this is only done once for each.</summary>
        static readonly Dictionary<ConfigEntryBase, bool> searched = new Dictionary<ConfigEntryBase, bool>();

        static bool IsAboutLosing(ConfigEntryBase e)
        {
            if (!searched.TryGetValue(e, out bool about))
                searched[e] = about = AboutLosing.IsMatch($"{e.Definition.Section}\n{e.Definition.Key}\n{e.Description?.Description}");
            return about;
        }

        /// <summary>If a mod that patches this code has more settings than this, most probably aren't about it. Only the ones that match by their wording are shown.</summary>
        const int FewSettings = 20;

        static List<ConfigEntryBase> Entries(ConfigFile file) => file.Keys.ToList().Select(d => file[d]).ToList();

        /// <summary>The plugin's main config file, and any others kept in its main class or in objects that class holds (such as
        /// LethalUtilities' 11 files). Only the main class's static fields are read, because it has already started. Reading another
        /// class's static fields could start its code.</summary>
        static IEnumerable<ConfigFile> FilesOf(BaseUnityPlugin plugin)
        {
            var found = new HashSet<ConfigFile> { plugin.Config };
            foreach (var value in FieldsOf(plugin, true))
            {
                if (value is ConfigFile file) found.Add(file);
                else if (value is ConfigEntryBase entry) found.Add(entry.ConfigFile);
                // Unity objects can have been destroyed, and they aren't where settings are kept
                else if (!(value is UnityEngine.Object) && value.GetType().Assembly == plugin.GetType().Assembly)
                    foreach (var inside in FieldsOf(value, false))
                    {
                        if (inside is ConfigFile f) found.Add(f);
                        else if (inside is ConfigEntryBase e) found.Add(e.ConfigFile);
                    }
            }
            return found.Where(f => f != null);
        }

        static IEnumerable<object> FieldsOf(object of, bool statics)
        {
            var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly | (statics ? BindingFlags.Static : 0);
            foreach (var field in of.GetType().GetFields(flags))
            {
                object value;
                try { value = field.GetValue(of); }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning($"Couldn't read {field.DeclaringType}.{field.Name} while looking for settings: {e.Message}");
                    continue;
                }
                if (!(value is null)) yield return value;
            }
        }

        /// <summary>The plugin a patch comes from. Harmony names can't be used for this: they often don't match plugin IDs, and some are random.</summary>
        internal static PluginInfo PluginOf(Patch patch) => OtherPlugins.Of(patch.PatchMethod);

        /// <summary>Settings that are, or might be, about team deaths or being fired: the ones we know, ones that match by their
        /// wording, and all of them from small mods that patch the code that decides what's lost. It can't find settings
        /// that aren't in a BepInEx config file, or in files its main class doesn't hold (see FilesOf).</summary>
        internal static List<Found> Find()
        {
            var patching = new HashSet<string>(
                new[] { Deciders.EndOfRound, Deciders.Furniture, Deciders.Unlockables }.SelectMany(m => Deciders.PatchesOn(m)).Select(p => p.patch)
                .Concat(Deciders.All.SelectMany(d => d.Methods.SelectMany(m => Deciders.PatchesOn(m)).Select(p => p.patch).Where(p => p.owner == d.Owner)))
                .Concat(Deciders.SwitchedOff.Select(s => s.patch))
                .Select(PluginOf).Where(p => p != null).Select(p => p.Metadata.GUID));
            var found = new List<Found>();
            foreach (var mod in Chainloader.PluginInfos.Values)
            {
                if (mod.Instance is null || mod.Metadata.GUID == HarmonizerPlugin.Guid) continue; // this mod: all three parts share its settings file
                var entries = EntriesOf(mod);
                bool all = patching.Contains(mod.Metadata.GUID) && entries.Count <= FewSettings;
                foreach (var e in entries)
                {
                    if (mod.Metadata.GUID == RnD && e.Definition.Key == "KeepCosmetics") continue;
                    var known = KnownAt(mod, e);
                    if (known != null || all || IsAboutLosing(e))
                        found.Add(new Found { Mod = mod, Entry = e, Known = known });
                }
            }
            return found;
        }
    }
}
