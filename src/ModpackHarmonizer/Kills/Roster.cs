using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using Newtonsoft.Json;

namespace ModpackHarmonizer.Kills
{
    internal class RosterMod
    {
        public string Plugin { get; set; }
        public string Version { get; set; }
        public string Page { get; set; }
        public string Guests { get; set; }
        public string Stop { get; set; }
        public List<string> Does = new List<string>(), Rewards = new List<string>(), Uses = new List<string>();
        [JsonIgnore] public string Key;
        [JsonIgnore] public string Gives => Does.FirstOrDefault(d => d.StartsWith("gives:"))?.Substring(6);
    }

    internal class RosterChoice { public string Id { get; set; } public string Text { get; set; } }
    internal class RosterLine { public string Id { get; set; } public string Label { get; set; } public List<RosterChoice> Choices = new List<RosterChoice>(); }
    internal class RosterFile { public Dictionary<string, RosterMod> Mods = new Dictionary<string, RosterMod>(); public List<RosterLine> Lines = new List<RosterLine>(); }

    /// <summary>roster.json: the supported mods, and the code of theirs we use. Other mods' code is only ever found by the exact
    /// names in it, which tools/health_test checks against their real DLLs. Nothing here guesses a name.</summary>
    internal static class Roster
    {
        internal static RosterFile File;

        internal static bool Load()
        {
            try
            {
                using (var s = typeof(Plugin).Assembly.GetManifestResourceStream("Kills.roster.json"))
                using (var r = new StreamReader(s))
                    File = JsonConvert.DeserializeObject<RosterFile>(r.ReadToEnd());
                foreach (var kv in File.Mods) kv.Value.Key = kv.Key;
                return true;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Its list of supported mods couldn't be read, so it does nothing: {e}");
                return false;
            }
        }

        internal static RosterMod Mod(string key) => File.Mods.TryGetValue(key, out var m) ? m : null;

        internal static PluginInfo Info(RosterMod mod) => mod != null && Chainloader.PluginInfos.TryGetValue(mod.Plugin, out var p) ? p : null;

        /// <summary>Installed, and it loaded. If it didn't (BepInEx refuses Enhanced Monsters with SellBodies), it can't be used.</summary>
        internal static bool Installed(string key) => Info(Mod(key)) is PluginInfo p && !(p.Instance is null);

        internal static IEnumerable<RosterMod> InstalledMods => File.Mods.Values.Where(m => Installed(m.Key));

        internal static bool Does(string key, string what) => Mod(key)?.Does.Contains(what) == true;

        /// <summary>A type in that mod's own DLL, by its full name ('+' for a class inside a class).</summary>
        internal static Type Type(string key, string name)
        {
            var asm = Info(Mod(key))?.Instance?.GetType().Assembly;
            return asm?.GetType(name, false);
        }

        /// <summary>"Namespace.Type:Member" in that mod. Logs what's missing; never guesses another name.</summary>
        internal static MethodInfo Method(string key, string at)
        {
            var (type, member) = Split(key, at);
            var m = type == null ? null : AccessTools.DeclaredMethod(type, member);
            if (m == null) Missing(key, at);
            return m;
        }

        internal static FieldInfo Field(string key, string at)
        {
            var (type, member) = Split(key, at);
            var f = type == null ? null : AccessTools.DeclaredField(type, member);
            if (f == null) Missing(key, at);
            return f;
        }

        internal static PropertyInfo Property(string key, string at)
        {
            var (type, member) = Split(key, at);
            var p = type == null ? null : AccessTools.DeclaredProperty(type, member);
            if (p == null) Missing(key, at);
            return p;
        }

        static (Type, string) Split(string key, string at)
        {
            if (!Listed(key, at)) throw new ArgumentException($"{at} isn't in roster.json for {key}, so tools/health_test hasn't checked it");
            int colon = at.LastIndexOf(':');
            return (Type(key, at.Substring(0, colon)), at.Substring(colon + 1));
        }

        static bool Listed(string key, string at) => Mod(key) is RosterMod m && (m.Rewards.Contains(at) || m.Uses.Contains(at));

        static readonly HashSet<string> missing = new HashSet<string>();
        static void Missing(string key, string at)
        {
            if (!missing.Add(at)) return;
            var info = Info(Mod(key));
            Plugin.Log.LogWarning($"{info?.Metadata.Name ?? key} {info?.Metadata.Version} doesn't have {at} (made for {Mod(key)?.Version}), so that part is off.");
            Support.Warn($"{info?.Metadata.Name ?? key} {info?.Metadata.Version} isn't the version this was made for, so part of what makes it work with other mods is off. See the log.");
        }
    }
}
