using System;
using HarmonyLib;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>LethalLevelLoader 1.7.13 (plugin imabatby.lethallevelloader). Queue "Freeze Ray not buyable by name" (2026-12-24, D35 log):
    /// its moons page makes one FILTER noun per moon content tag (TerminalManager.CreateTerminalEventNodes("Filter", tags): FREE, PAID,
    /// WASTELAND, VALLEY, CANYON, TUNDRA, MARSH, MILITARY, ROCKY, COMPANY and modded moons' tags, plus PRICE, WEATHER, NONE), each with
    /// defaultVerb = its FILTER keyword. The game's Terminal.ParseWord matches a keyword by cutting the typed word down ("freeze" -> "free"),
    /// so a store item or command whose first word starts with a tag word, and that has no keyword of its own long enough, was taken by the
    /// moons filter (TerminalConflictFix keeps that when nothing longer matches). Company R&amp;D 0.20.10 fixed its own Freeze Ray; this is the
    /// same guard for every other mod's words.
    /// The fix: a postfix (last) on ParseWord. Only when the result is one of those FILTER nouns and the typed word is longer than it (so it
    /// matched only by being cut down), the search is done again without the FILTER nouns, by the game's rules (verbs skipped once a verb
    /// was read, an exact word first, else the keyword sharing the longest start with the typed word, more than specificityRequired
    /// letters), and that keyword is returned, or nothing. The tag words themselves (FREE, FRE, FILTER FREE) work as before.</summary>
    internal class FilterWords : ModFix
    {
        internal override string Title => "Moon filter words";
        internal override string Id => "filterwords";
        internal override string ModGuid => Tokucade.Plugin.LethalLevelLoaderGuid;
        internal override string ModName => "LethalLevelLoader";
        internal override string Description => "LethalLevelLoader adds a FILTER word for each moon tag (FREE, PAID, VALLEY, ROCKY...), and the terminal cuts a longer typed word down to match one, so a store item or command starting with such a word (\"freeze...\") opened the moons filter instead. With this on, a filter word only matches when it is what you typed (or the start of it); a longer word finds its own item, or nothing. Off: as before.";
        internal override string MenuText => "LethalLevelLoader: a longer typed word (\"freeze\") is no longer cut down to a moon filter word (\"free\"); the filter words themselves still work."
            + (redone > 0 ? $" Words given back this session: {redone}." : "");

        static int redone, told;

        protected override void Apply(Harmony harmony)
        {
            var parse = AccessTools.DeclaredMethod(typeof(Terminal), "ParseWord", new[] { typeof(string), typeof(int) }) ?? throw new MissingMethodException("Terminal", "ParseWord(string, int)");
            harmony.Patch(parse, postfix: new HarmonyMethod(typeof(FilterWords), nameof(Postfix)) { priority = Priority.Last });
            Log.LogInfo("Patched Terminal.ParseWord: a longer typed word is no longer cut down to one of LethalLevelLoader's moon filter words.");
        }

        static bool IsFilterNoun(TerminalKeyword k) => k != null && !k.isVerb && k.defaultVerb != null && k.defaultVerb.word == "filter";

        static void Postfix(Terminal __instance, string playerWord, int specificityRequired, ref TerminalKeyword __result)
        {
            try
            {
                if (Fix.Off != null || !IsFilterNoun(__result) || playerWord == null || __result.word == null || playerWord.Length <= __result.word.Length) return;
                var all = __instance.terminalNodes?.allKeywords;
                if (all == null) return;
                TerminalKeyword best = null;
                int bestLen = specificityRequired;
                foreach (var k in all)
                {
                    if (k == null || k.word == null || IsFilterNoun(k) || (k.isVerb && __instance.hasGottenVerb)) continue;
                    if (k.word == playerWord) { best = k; break; }
                    int n = Common(k.word, playerWord);
                    if (n > bestLen) { best = k; bestLen = n; }
                }
                if (told++ < 20) Fix.Log.LogInfo($"\"{playerWord}\" matched LethalLevelLoader's moon filter word \"{__result.word}\" only by being cut down: {(best == null ? "nothing else matches, so no word" : $"it's \"{best.word}\" instead")}.");
                redone++;
                __result = best;
            }
            catch (Exception e) { Fix.Off = "It's OFF, because something went wrong (see the log). The terminal works as before."; Fix.Log.LogError($"Checking a moon filter word went wrong, so the part is off: {e}"); }
        }

        /// <summary>How many letters of <paramref name="typed"/>, from its start, <paramref name="word"/> starts with (the game's StartsWith on a cut-down word).</summary>
        static int Common(string word, string typed)
        {
            int n = 0;
            while (n < word.Length && n < typed.Length && word[n] == typed[n]) n++;
            return n;
        }

        static FilterWords Fix => (FilterWords)Array.Find(All, f => f is FilterWords);
    }
}
