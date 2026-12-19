using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>SolidLib's outdoor music (2026-12-18, live play on Crystallum: "FieldAccessException: Field `SoundManager:timeSincePlayingLastMusic'
    /// is inaccessible from method `SolidLib.Patches.SoundManager_Patch:SPlayRandomOutsideMusic_Prefix'").
    /// SolidLib 1.3.1 replaces SoundManager.PlayRandomOutsideMusic with a prefix that always returns false: when a moon has SolidLib's
    /// API_MoonMusic component it plays one of that moon's ambientDayCues / ambientEveningCues, otherwise the game's own DaytimeMusic /
    /// EveningMusic. Its prefix reads and writes SoundManager.timeSincePlayingLastMusic, which is private in v81. SolidLib was built against a
    /// publicized game DLL but has no IgnoresAccessChecksTo attribute, so Mono refuses to compile the prefix and throws every time it is called.
    /// The game's call to PlayRandomOutsideMusic (TimeOfDay.playSoundDelayed, after a time-of-day sting, 20 % of the time) fails, no outdoor
    /// music plays, and because the coroutine dies before it clears playDelayedMusicCoroutine, every later time-of-day sting that lobby is
    /// cancelled too ("Already playing music; cancelled starting new music").
    /// The fix: SolidLib's prefix is taken out of PlayRandomOutsideMusic (a patch on SolidLib's prefix itself would need Mono to compile it,
    /// which is what fails) and replaced with one that does what it means to: on a moon with SolidLib's music, the same 200 s wait and a random
    /// cue from that moon's day or evening list; on any other moon the game's own method runs. SolidLib's two slips are fixed on the way: the
    /// evening cue's number was picked from the day list's length, and an empty list threw or replayed the last clip; with an empty list the
    /// game's own music plays instead. Each player's game does its own; nothing is sent.</summary>
    internal class SolidLibMusic : ModFix
    {
        internal const string SolidGuid = "solidlib";
        internal override string Title => "SolidLib outdoor music";
        internal override string Id => "solidlibmusic";
        internal override string ModGuid => SolidGuid;
        internal override string ModName => "SolidLib";
        internal override string Description => "SolidLib's outdoor music code can't run on v81 (it reads a sound timer the game keeps private), so the game's outdoor music never plays, and after the first try every later time-of-day sting that lobby is cancelled too. With this on, SolidLib's code is replaced with the same thing done safely: a moon with SolidLib music plays its own tracks, every other moon the game's. Off: as before.";
        internal override string MenuText => "Outdoor music plays again with SolidLib installed: its moons' own tracks where they have some, the game's everywhere else (SolidLib's own code threw an error on v81 and stopped the music)."
            + (Fix.played > 0 ? $" Moon music played {Fix.played} time(s) this session." : "");

        long played;
        static Type moonMusic;
        static FieldInfo dayCues, eveningCues;
        static AccessTools.FieldRef<SoundManager, float> sinceLast;

        protected override void Apply(Harmony harmony)
        {
            moonMusic = ModType("SolidLib.Components.API_MoonMusic");
            dayCues = AccessTools.Field(moonMusic, "ambientDayCues") ?? throw new MissingFieldException(moonMusic.FullName, "ambientDayCues");
            eveningCues = AccessTools.Field(moonMusic, "ambientEveningCues") ?? throw new MissingFieldException(moonMusic.FullName, "ambientEveningCues");
            sinceLast = AccessTools.FieldRefAccess<SoundManager, float>("timeSincePlayingLastMusic");
            var theirs = Method(ModType("SolidLib.Patches.SoundManager_Patch"), "SPlayRandomOutsideMusic_Prefix");
            var original = Method(typeof(SoundManager), nameof(SoundManager.PlayRandomOutsideMusic));
            var info = Harmony.GetPatchInfo(original);
            if (info == null || !info.Prefixes.Any(p => p.PatchMethod == theirs)) throw new InvalidOperationException("SolidLib's SoundManager.PlayRandomOutsideMusic prefix wasn't found");
            harmony.Patch(original, prefix: new HarmonyMethod(typeof(SolidLibMusic), nameof(Prefix)));
            harmony.Unpatch(original, theirs);
            Log.LogInfo("Replaced SolidLib's SoundManager.PlayRandomOutsideMusic prefix: moons with SolidLib music play their own tracks, the others the game's.");
        }

        /// <summary>Runs instead of SolidLib's prefix. False only when it played (or waited for) a moon's own music.</summary>
        static bool Prefix(SoundManager __instance, bool eveningMusic)
        {
            try
            {
                var moon = UnityEngine.Object.FindAnyObjectByType(moonMusic);
                if (moon == null)   // no SolidLib music on this moon: the game's own method, as SolidLib's fallback meant
                {
                    Fix.Log.LogInfo($"Outdoor {(eveningMusic ? "evening" : "day")} music asked for; no SolidLib music on this moon, so the game's own method runs.");
                    return true;
                }
                if (sinceLast(__instance) < 200f) return false;
                var cues = (eveningMusic ? eveningCues : dayCues).GetValue(moon) as AudioClip[];
                if (cues == null || cues.Length == 0)
                {
                    Fix.Log.LogInfo($"This moon's SolidLib music has no {(eveningMusic ? "evening" : "day")} tracks; the game's own outdoor music plays.");
                    return true;
                }
                var clip = cues[UnityEngine.Random.Range(0, cues.Length)];
                __instance.musicSource.clip = clip;
                __instance.musicSource.Play();
                __instance.playingOutsideMusic = true;
                sinceLast(__instance) = 0f;
                Fix.played++;
                Fix.Log.LogInfo($"Played this moon's own SolidLib {(eveningMusic ? "evening" : "day")} music: {(clip != null ? clip.name : "(none)")}");
                return false;
            }
            catch (Exception e) { Fix.Log.LogError($"Playing SolidLib's moon music went wrong; the game's own outdoor music plays: {e}"); return true; }
        }

        static SolidLibMusic Fix => (SolidLibMusic)Array.Find(All, f => f is SolidLibMusic);
    }
}
