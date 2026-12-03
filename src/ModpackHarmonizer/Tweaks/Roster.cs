using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace ModpackHarmonizer.Tweaks
{
    /// <summary>roster.json: which supported mods can do which thing, and through which setting.</summary>
    internal class Roster
    {
        [JsonProperty("mods")] public Dictionary<string, RosterMod> Mods { get; set; } = new Dictionary<string, RosterMod>();
        [JsonProperty("lines")] public List<RosterLine> Lines { get; set; } = new List<RosterLine>();
        [JsonProperty("picks")] public List<RosterPick> Picks { get; set; } = new List<RosterPick>();
        [JsonProperty("clashes")] public List<RosterClash> Clashes { get; set; } = new List<RosterClash>();

        static Roster current;
        internal static Roster Current => current ?? (current = Load());

        internal static Roster Load()
        {
            using (var stream = typeof(Roster).Assembly.GetManifestResourceStream("Tweaks.roster.json") ?? throw new FileNotFoundException("Tweaks.roster.json isn't in the DLL"))
            using (var reader = new StreamReader(stream))
                return JsonConvert.DeserializeObject<Roster>(reader.ReadToEnd());
        }
    }

    internal class RosterMod
    {
        [JsonProperty("name")] public string Name { get; set; }
        [JsonProperty("plugin")] public string Plugin { get; set; }
        [JsonProperty("thunderstore")] public string Thunderstore { get; set; }
        [JsonProperty("version")] public string Version { get; set; }
    }

    internal class RosterLine
    {
        [JsonProperty("id")] public string Id { get; set; }
        [JsonProperty("group")] public string Group { get; set; }
        [JsonProperty("label")] public string Label { get; set; }
        /// <summary>toggle, key, seconds, number, direction or pick.</summary>
        [JsonProperty("type")] public string Type { get; set; }
        [JsonProperty("min")] public float Min { get; set; }
        [JsonProperty("max")] public float Max { get; set; }
        [JsonProperty("choices")] public List<string> Choices { get; set; } = new List<string>();
        /// <summary>player: each player's own game. host: the host's choice, sent to guests.</summary>
        [JsonProperty("scope")] public string Scope { get; set; }
        [JsonProperty("ways")] public List<RosterWay> Ways { get; set; } = new List<RosterWay>();

        internal bool HasValue => Type == "key" || Type == "seconds" || Type == "number" || Type == "direction";
        internal bool ForHost => Scope == "host";
    }

    internal class RosterWay
    {
        [JsonProperty("mod")] public string Mod { get; set; }
        /// <summary>"Section|Key" of a true/false setting that turns it on.</summary>
        [JsonProperty("setting")] public string Setting { get; set; }
        /// <summary>"Section|Key" of a separate true/false setting, when the value is in <see cref="Value"/>.</summary>
        [JsonProperty("enable")] public string Enable { get; set; }
        /// <summary>"Section|Key" of the setting that holds the line's value.</summary>
        [JsonProperty("value")] public string Value { get; set; }
        /// <summary>The value that means off, for mods with no separate on/off setting.</summary>
        [JsonProperty("offValue")] public object OffValue { get; set; }
        [JsonProperty("invert")] public bool Invert { get; set; }
        [JsonProperty("builtin")] public bool Builtin { get; set; }
        [JsonProperty("patch")] public List<string> Patch { get; set; } = new List<string>();
        /// <summary>"Type|actionId" of an InputUtils action.</summary>
        [JsonProperty("inputAction")] public string InputAction { get; set; }
        /// <summary>"Type.field" of a cached key button to refresh.</summary>
        [JsonProperty("cache")] public string Cache { get; set; }
        /// <summary>live, join, lobby, start or ?.</summary>
        [JsonProperty("reads")] public string Reads { get; set; }
        [JsonProperty("needs")] public string Needs { get; set; }
        [JsonProperty("note")] public string Note { get; set; }
    }
}
