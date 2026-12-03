using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace ModpackHarmonizer.Firing
{
    // roster.json, which explains what each part means. This file doesn't use the game, so tools/plan_test can test it
    // (with Planner.cs).

    internal class Roster
    {
        public Dictionary<string, RosterMod> Mods { get; set; }
        public List<RosterLine> Lines { get; set; }
        /// <summary>For each event, whether switching off every supported mod has been tested.</summary>
        [JsonProperty("normal_game")] public Dictionary<string, string> NormalGame { get; set; }

        internal static Roster Read(string json) => JsonConvert.DeserializeObject<Roster>(json);
    }

    internal class RosterMod
    {
        public string Plugin { get; set; }
        public string Harmony { get; set; }
        public string Page { get; set; }
        /// <summary>"tested" if its patches have been switched off and put back in a game test.</summary>
        public string Off { get; set; }
        /// <summary>How guests get its settings, unless a setting has its own (see RosterSetting.Guests).</summary>
        public string Guests { get; set; }
    }

    internal class RosterLine
    {
        public string Id { get; set; }
        public string When { get; set; }
        public string Label { get; set; }
        public string Kind { get; set; }
        public List<RosterChoice> Choices { get; set; } = new List<RosterChoice>();
        public List<RosterEntry> By { get; set; } = new List<RosterEntry>();

        internal bool IsChoice => Kind == "choice";
        internal IEnumerable<RosterEntry> Entries => IsChoice ? Choices.SelectMany(c => c.By) : By;
    }

    internal class RosterChoice
    {
        public string Id { get; set; }
        public string Text { get; set; }
        [JsonProperty("normal_game")] public bool NormalGame { get; set; }
        public List<RosterEntry> By { get; set; } = new List<RosterEntry>();
    }

    internal class RosterEntry
    {
        public string Mod { get; set; }
        public RosterFix Fix { get; set; }
        public RosterSplit Split { get; set; }
        public string Status { get; set; }
        public string Text { get; set; }
        public string Value { get; set; }
        public string Unit { get; set; }
        public string Start { get; set; }
        public Dictionary<string, string> Set { get; set; } = new Dictionary<string, string>();
        public List<RosterSetting> Settings { get; set; } = new List<RosterSetting>();
        public List<RosterExtra> And { get; set; } = new List<RosterExtra>();

        internal bool Blocked => Status == "blocked";
    }

    /// <summary>This only works with our fix, and only for these exact plugin versions. If it has 'with', it only needs the fix while that other mod is installed.</summary>
    internal class RosterFix
    {
        public string With { get; set; }
        public string Version { get; set; }
        public string Other { get; set; }
    }

    /// <summary>Our code lets this be chosen by itself, whichever mod decides the rest (Splitting.cs). Only for this exact plugin
    /// version. Tested = the mods that can decide the rest ("normal game" is every supported mod off).</summary>
    internal class RosterSplit
    {
        public string Version { get; set; }
        /// <summary>If it's set, only while this mod decides the rest.</summary>
        public string Only { get; set; }
        public List<string> Tested { get; set; } = new List<string>();
    }

    internal class RosterSetting
    {
        public string At { get; set; }
        public string Unit { get; set; }
        public string Label { get; set; }
        public string Note { get; set; }
        /// <summary>"host": only the host's game uses it. "synced": its mod sends it to guests. "send": we have to (GuestSettings.cs).
        /// Null: we don't know.</summary>
        public string Guests { get; set; }
        /// <summary>The mod only reads this as a lobby starts, so its code for that has to run again (OtherMods.Use).</summary>
        public string Again { get; set; }
        /// <summary>The game method (Type|Method) that the mod has to have a patch on, or this setting does nothing.</summary>
        public string Needs { get; set; }
        /// <summary>From reading its code, it's used when the event happens, so a change works in the lobby.</summary>
        public bool Live { get; set; }
        /// <summary>Methods (Type|Method) whose transpilers read it, so they have to be rebuilt after a change.</summary>
        public string[] Rebuild { get; set; } = new string[0];
    }

    /// <summary>More text for a result, if another setting changes it.</summary>
    internal class RosterExtra
    {
        public string At { get; set; }
        public string Is { get; set; }
        public string Not { get; set; }
        public string Unit { get; set; }
        public string Text { get; set; }
    }
}
