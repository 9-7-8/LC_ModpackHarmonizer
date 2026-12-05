using System.Collections.Generic;
using System.Linq;
using BepInEx.Bootstrap;
using Newtonsoft.Json;

namespace ModpackHarmonizer.Tweaks
{
    /// <summary>Two installed mods break each other in a way no setting can fix. We only report it, in red in the log;
    /// the game carries on.</summary>
    internal class RosterClash
    {
        [JsonProperty("id")] public string Id { get; set; }
        /// <summary>At least <see cref="Min"/> of these plugins are installed (Min defaults to all of them).</summary>
        [JsonProperty("of")] public List<string> Of { get; set; } = new List<string>();
        [JsonProperty("min")] public int Min { get; set; }
        /// <summary>...and, if listed, at least one of these too.</summary>
        [JsonProperty("any")] public List<string> Any { get; set; } = new List<string>();
        /// <summary>"plugin|Section|Key": only when that true/false setting is on.</summary>
        [JsonProperty("setting")] public string Setting { get; set; }
        /// <summary>"pickId=optionId": not a clash when that pick is chosen (it removes the clash).</summary>
        [JsonProperty("unlessPick")] public string UnlessPick { get; set; }
        [JsonProperty("text")] public string Text { get; set; }
    }

    internal static class Clashes
    {
        static bool reported;

        /// <summary>Clash ids another part has fixed in this game (Death fines: "life-insurance"); they aren't reported.</summary>
        internal static readonly HashSet<string> Fixed = new HashSet<string>();

        internal static void ReportOnce(Roster roster)
        {
            if (reported) return;
            reported = true;
            var found = roster.Clashes.Where(c => Safety.Check("clash " + c.Id, () => Applies(c))).ToList();
            foreach (var c in found)
                Plugin.Log.LogError($"Mod clash ({c.Id}): {c.Text} Installed: {string.Join(", ", c.Of.Concat(c.Any).Where(Has).Select(NameOf))}.");
            if (found.Count > 0) Plugin.Log.LogError($"{found.Count} mod clash(es) that no setting can fix (see above). The game carries on; remove one of the mods named to fix each.");
        }

        static bool Has(string guid) => Chainloader.PluginInfos.ContainsKey(guid);
        static string NameOf(string guid) => Chainloader.PluginInfos.TryGetValue(guid, out var p) ? p.Metadata.Name : guid;

        static bool Applies(RosterClash c)
        {
            if (Fixed.Contains(c.Id)) return false;
            int min = c.Min > 0 ? c.Min : c.Of.Count;
            if (c.Of.Count(Has) < min) return false;
            if (c.Any.Count > 0 && !c.Any.Any(Has)) return false;
            if (c.UnlessPick != null)
            {
                var parts = c.UnlessPick.Split('=');
                var pick = Picks.All.FirstOrDefault(p => p.Spec.Id == parts[0]);
                if (pick != null && pick.AtStart == parts[1]) return false;
            }
            if (c.Setting != null)
            {
                var parts = c.Setting.Split('|');
                if (!Chainloader.PluginInfos.TryGetValue(parts[0], out var info)) return false;
                var config = info.Instance.Config;
                var def = new BepInEx.Configuration.ConfigDefinition(parts[1], parts[2]);
                if (!config.ContainsKey(def) || !(config[def].BoxedValue is bool on) || !on) return false;
            }
            return true;
        }
    }
}
