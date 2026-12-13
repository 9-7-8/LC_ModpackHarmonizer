using System;
using System.Text;
using HarmonyLib;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Moon names at the terminal (the owner, as host, on deadline day, 2026-12-12: "It won't let me route to gordion"). The
    /// game's route word for 71 Gordion is "company"; there is no keyword "gordion". Terminal.ParseWord takes an exact keyword first, then
    /// a keyword that starts with the first 3 or more letters of the typed word (TerminalConflictFix 1.2.2 makes that the longest such
    /// match). With a moon whose keyword shares those letters installed (Gorgonzola: "gorgonzola"), "gordion" matched "gor" and became
    /// "route gorgonzola" (TerminalConflictFix: Parsed "gorgonzola" with 3 letters).
    /// The fix (a guard): a prefix (first) on Terminal.ParseWord. When no keyword is the typed word exactly, and the typed word (4 letters or
    /// more) is the start of one moon's own name (its planet name without the number) by more letters than any keyword matches, the word
    /// is that moon's route keyword ("gordion" is "company"). Anything else: the game's (and TerminalConflictFix's) own parsing. Each
    /// player's game does its own; nothing is sent.</summary>
    internal class MoonNames : ModFix
    {
        internal override string Title => "Moon names at the terminal";
        internal override string Id => "moonnames";
        internal override string ModGuid => null;
        internal override string ModName => "other mods";
        internal override string Description => "A moon's own name typed at the terminal could be read as another moon whose word starts with the same three letters: with Gorgonzola installed, \"route gordion\" routed to Gorgonzola (Gordion's word is \"company\"). With this on, a word that is the start of a moon's name by more letters than any terminal word matches means that moon, so \"gordion\" and \"company\" both mean Gordion. Exact terminal words and everything else are read as before.";
        internal override string MenuText => "A moon's name typed at the terminal (\"gordion\") means that moon, not another one that starts with the same three letters."
            + (Fix.read > 0 ? $" Read {Fix.read} moon name(s) this session." : "");

        long read;

        protected override void Apply(Harmony harmony)
        {
            var parse = AccessTools.DeclaredMethod(typeof(Terminal), "ParseWord", new[] { typeof(string), typeof(int) }) ?? throw new MissingMethodException("Terminal", "ParseWord(string, int)");
            harmony.Patch(parse, prefix: new HarmonyMethod(typeof(MoonNames), nameof(ParsePrefix)) { priority = Priority.First });
            Log.LogInfo("Patched Terminal.ParseWord: a moon's own name beats a shorter match of another word.");
        }

        /// <summary>False (with the moon's route keyword as the result) only when the typed word is a moon's name; true otherwise.</summary>
        static bool ParsePrefix(Terminal __instance, string playerWord, int specificityRequired, ref TerminalKeyword __result)
        {
            try
            {
                if (Fix.Off != null || __instance == null) return true;
                var word = Plain(playerWord);
                if (word.Length < 4) return true;
                var keywords = __instance.terminalNodes?.allKeywords;
                var levels = StartOfRound.Instance?.levels;
                if (keywords == null || levels == null) return true;

                int best = 0;   // the most letters any keyword matches, as the game counts them
                foreach (var k in keywords)
                {
                    if (k == null || string.IsNullOrEmpty(k.word) || (k.isVerb && __instance.hasGottenVerb)) continue;
                    var kw = Plain(k.word);
                    if (kw == word) return true;   // an exact keyword: the game's own parsing takes it
                    int n = Common(word, kw);
                    if (n > specificityRequired && n > best) best = n;
                }

                SelectableLevel moon = null;
                bool tie = false;
                int moonLetters = 0;
                foreach (var level in levels)
                {
                    if (level == null) continue;
                    var name = MoonName(level.PlanetName);
                    if (name.Length < word.Length || !name.StartsWith(word, StringComparison.Ordinal)) continue;
                    if (word.Length > moonLetters) { moon = level; moonLetters = word.Length; tie = false; }
                    else if (word.Length == moonLetters && moon != null && MoonName(moon.PlanetName) != name) tie = true;
                }
                if (moon == null || tie || moonLetters <= best) return true;

                var noun = RouteNoun(keywords, moon.levelID);
                if (noun == null) return true;
                __result = noun;
                if (Fix.read++ < 10) Fix.Log.LogInfo($"Read \"{playerWord}\" as {moon.PlanetName} (terminal word \"{noun.word}\"): {moonLetters} letters of its name, more than any terminal word ({best}).");
                return false;
            }
            catch (Exception e) { Fix.Log.LogError($"Reading a moon name went wrong; the game reads the word as before: {e}"); return true; }
        }

        /// <summary>The noun keyword that routes to the level: the one "route" takes to that moon's page (or, failing that, any verb's).</summary>
        static TerminalKeyword RouteNoun(TerminalKeyword[] keywords, int levelID)
        {
            TerminalKeyword other = null;
            foreach (var verb in keywords)
            {
                if (verb == null || !verb.isVerb || verb.compatibleNouns == null) continue;
                foreach (var cn in verb.compatibleNouns)
                {
                    if (cn?.noun == null || cn.result == null || !Routes(cn.result, levelID)) continue;
                    if (verb.word == "route") return cn.noun;
                    other ??= cn.noun;
                }
            }
            return other;
        }

        static bool Routes(TerminalNode node, int levelID)
        {
            if (node.buyRerouteToMoon == levelID) return true;
            if (node.buyRerouteToMoon != -2 || node.terminalOptions == null) return false;   // -2: the route page that asks to confirm
            foreach (var o in node.terminalOptions) if (o?.result != null && o.result.buyRerouteToMoon == levelID) return true;
            return false;
        }

        /// <summary>"71 Gordion" is "gordion".</summary>
        static string MoonName(string planetName)
        {
            if (string.IsNullOrEmpty(planetName)) return "";
            int i = 0;
            while (i < planetName.Length && (char.IsDigit(planetName[i]) || char.IsWhiteSpace(planetName[i]))) i++;
            return Plain(planetName.Substring(i));
        }

        /// <summary>Lower case without punctuation or spaces, as the terminal (with TerminalConflictFix) compares words.</summary>
        static string Plain(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var b = new StringBuilder(s.Length);
            foreach (char c in s) if (!char.IsPunctuation(c) && !char.IsWhiteSpace(c)) b.Append(char.ToLowerInvariant(c));
            return b.ToString();
        }

        /// <summary>How many letters the keyword shares with the start of the typed word (the game's StartsWith(word.Substring(0, n))).</summary>
        static int Common(string word, string keyword)
        {
            int n = 0;
            while (n < word.Length && n < keyword.Length && word[n] == keyword[n]) n++;
            return n;
        }

        static MoonNames Fix => (MoonNames)Array.Find(All, f => f is MoonNames);
    }
}
