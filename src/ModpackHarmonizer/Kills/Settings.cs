using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using Unity.Netcode;

namespace ModpackHarmonizer.Kills
{
    /// <summary>The host's menu: one line for each thing that happens on a kill, with choices taken from the installed mods. Only lines
    /// that two or more installed mods share are shown. Changes count straight away, also in a lobby (LethalConfig shows them in
    /// game). Guests use the host's choices, which Net.cs sends them.</summary>
    internal static class Settings
    {
        internal const string Menu = "What happens on a kill";
        internal static ConfigEntry<bool> Enabled;
        static readonly Dictionary<string, ConfigEntry<string>> lines = new Dictionary<string, ConfigEntry<string>>();
        static bool resetting;

        /// <summary>Every setting is used straight away.</summary>
        internal static string[] LiveKeys => new[] { Plugin.Section("General") + "/Enabled" }.Concat(lines.Values.Select(e => e.Definition.Section + "/" + e.Definition.Key)).ToArray();

        internal static void Bind(ConfigFile c, Plan plan)
        {
            Enabled = c.Bind(Plugin.Section("General"), "Enabled", true, "Make the supported mods work together. Off: every mod works as if this one wasn't installed, straight away (for the host, and for guests in their lobby).");
            Enabled.SettingChanged += (_, __) => Safety.Try("turning it on or off", Net.SendChoices);
            foreach (var line in plan.Lines)
            {
                string about = line.Roster.Id == "gives"
                    ? "Several of your mods pay for the same kill. Choose what one kill gives. The first choice keeps every mod's own drop. Credits for a kill aren't items, so they don't change here."
                    : "Some of your mods let enemies die without a player (traps, other enemies, clean-up of stuck enemies). Choose whether those deaths pay like kills. A player counts as the killer if they hit the enemy in the last " + Deaths.PlayerWindow + " seconds before it died.";
                string notReady = line.Choices.Any(ch => !ch.Ready) ? " Choices marked (not ready) haven't passed our game checks with your mods yet, so they can't be picked." : "";
                var entry = c.Bind(Plugin.Section(Menu), line.Roster.Label, line.Default.Text,
                    new ConfigDescription(about + notReady, new AcceptableValueList<string>(line.Choices.Select(ch => ch.Text).ToArray())));
                lines[line.Roster.Id] = entry;
                CheckReady(line, entry);
                entry.SettingChanged += (_, __) => Safety.Try("changing " + line.Roster.Label, () =>
                {
                    if (resetting) return;
                    CheckReady(line, entry);
                    Plugin.Log.LogInfo($"{line.Roster.Label}: {entry.Value}");
                    Net.SendChoices();
                });
            }
        }

        /// <summary>A choice that isn't ready goes back to the mods' own behaviour, with a message saying why.</summary>
        static void CheckReady(Plan.Line line, ConfigEntry<string> entry)
        {
            var picked = line.Choices.FirstOrDefault(ch => ch.Text == entry.Value);
            if (picked == null || picked.Ready) return;
            Support.Warn($"\"{picked.Roster.Text}\" isn't ready yet: stopping {string.Join(", ", picked.Stops.Where(m => m.Stop != "checked").Select(m => m.Key))} hasn't passed our game checks yet. {line.Roster.Label} stays as \"{line.Default.Roster.Text}\".");
            resetting = true;
            try { entry.Value = line.Default.Text; }
            finally { resetting = false; }
        }

        internal static bool IsHost => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;
        internal static bool InLobby => NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;

        /// <summary>What the host sent. Null until it does (or if the host doesn't have this mod): then every mod pays as usual.</summary>
        internal static Dictionary<string, string> FromHost;

        /// <summary>Whether to change anything now. Guests follow the host.</summary>
        internal static bool On => Enabled != null && Safety.Off == null && (IsHost || !InLobby ? Enabled.Value : FromHost != null && FromHost.TryGetValue("on", out var on) && on == "1");

        /// <summary>The choice in use for that line: its id, or "all" (every mod as usual).</summary>
        internal static string Choice(string line)
        {
            if (!On) return "all";
            if (!IsHost && InLobby) return FromHost != null && FromHost.TryGetValue(line, out var sent) && Plan.Current.LineFor(line)?.Choices.Any(c => c.Roster.Id == sent && c.Ready) == true ? sent : "all";
            if (!lines.TryGetValue(line, out var entry)) return "all";
            var picked = Plan.Current.LineFor(line)?.Choices.FirstOrDefault(c => c.Text == entry.Value);
            return picked != null && picked.Ready ? picked.Roster.Id : "all";
        }

        /// <summary>Host only: what guests need.</summary>
        internal static Dictionary<string, string> ForGuests()
        {
            var d = new Dictionary<string, string> { ["on"] = Enabled.Value ? "1" : "0" };
            foreach (var id in lines.Keys) d[id] = Choice(id);
            return d;
        }
    }
}
