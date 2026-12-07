using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>A guard against any mod: modded sounds that are louder than anything in the game. Her idea (morning brief 2026-12-06,
    /// question 2: "only ever turn down"), built on her words (2026-12-06): "our noise level max should've caught this cause it's actually
    /// getting dangerously loud" (ItemSCPs' SCP-498 alarm). The friends-pack measurement (friends-pack/loudness-2026-12-05.md) found
    /// vanilla's loudest clip of any kind at -6.25 dBFS (loudest 0.4 s RMS) and modded clips up to -1.3.
    ///
    /// How it works: a sound's level is its clip's loudest 0.4 s (dBFS) plus 20·log10(the source's volume × the one-shot volume
    /// scale). The ceiling is vanilla's loudest (-6.25 dBFS) plus the Ceiling setting (0 to -6 dB). The clip's level comes from
    /// <see cref="LoudClips"/> (by name and length), or is measured once from its samples when the game can read them (an uncompressed
    /// clip up to 30 s). Prefixes on AudioSource.Play / Play(ulong) / PlayDelayed / PlayScheduled turn the source's volume down to the
    /// ceiling when it would go over, and keep the source on a watch list while that clip is on it: a LateUpdate turns the volume back
    /// down whenever a mod raises it (a volume ramp like SCP-498's, CalculateVolumes every second), and gives back the mod's own volume
    /// when the source changes clip or stops for 10 seconds (only if nothing else changed the volume since). Prefixes on PlayOneShot
    /// lower the volume scale. It only ever turns down. Left alone: voice chat (Dissonance) and Mirage's voice copies, the boombox, our
    /// own mods' sounds, and a sound from the game's own objects playing a clip no louder than vanilla's loudest (the game's own sound
    /// as it is). A clip whose level isn't known is left as it is, except that a modded object's one-shot is never played above
    /// volume scale 1. Distance, the mixer and the player's volume setting are not counted (they apply to every sound alike).</summary>
    internal class LoudnessCap : ModFix
    {
        internal override string Title => "Loudness cap";
        internal override string Id => "loudnesscap";
        internal override string ModGuid => null;
        internal override string ModName => "other mods";
        internal override string Description => "Modded sounds louder than anything in the game (the loudest vanilla sound) are turned down to that level, and a mod that keeps raising a sound's volume (like SCP-498's alarm) can't take it past it. It only ever turns sounds down. The game's own sounds, voice chat, the boombox and our own mods' sounds are left alone.";
        internal override string MenuText => "Modded sounds are never louder than the game's loudest sound (plus the Ceiling setting). Only turns down."
            + (Fix.lowered > 0 ? $" Turned down {Fix.lowered} sounds this session." : "");

        /// <summary>Vanilla's loudest clip of any kind (StrangeNoise3), loudest 0.4 s RMS, dBFS (2026-12-05 measurement).</summary>
        internal const float VanillaLoudest = -6.25f;
        const string CeilingKey = "Ceiling (dB)";
        ConfigEntry<float> ceiling;
        int lowered;
        static readonly Dictionary<string, List<LoudClips.Clip>> table = new Dictionary<string, List<LoudClips.Clip>>(StringComparer.Ordinal);
        /// <summary>Each clip's level by instance ID; NaN = not known.</summary>
        static readonly Dictionary<int, float> levels = new Dictionary<int, float>();
        /// <summary>Each source's kind by instance ID.</summary>
        static readonly Dictionary<int, Kind> kinds = new Dictionary<int, Kind>();
        static readonly Dictionary<Assembly, Kind> assemblies = new Dictionary<Assembly, Kind>();
        static readonly List<Watched> watched = new List<Watched>();
        static float[] buffer;
        static int told;

        enum Kind : byte { LeftAlone, Game, Modded }

        sealed class Watched
        {
            internal AudioSource Source; internal AudioClip Clip; internal float Level;
            /// <summary>The volume the mod last asked for, and the one we set (to give the mod's back later).</summary>
            internal float Wanted, Set; internal bool Lowered; internal float SilentSince = -1f;
        }

        /// <summary>Our own mods' assemblies (their sounds are left alone).</summary>
        static readonly HashSet<string> ours = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "ModpackHarmonizer", "CompanyRnD", "CrewExpendable", "PegasusInAJar", "ShipPainter", "SuitTailor", "ColliderFix", "BlameFinder",
            "NoUnfairTraps", "LazyMoons", "SkullEnemy", "LethalCompanyVileVendingMachine", "SellBodies",
        };

        protected override string[] BindMore(ConfigFile config, string section)
        {
            ceiling = config.Bind(section, CeilingKey, 0f, new ConfigDescription(
                "How loud a modded sound may be, in dB against the loudest sound in the vanilla game: 0 = as loud as that, -6 = half as loud. Only ever turns down. Works at once.",
                new AcceptableValueRange<float>(-6f, 0f)));
            return new[] { section + "/" + CeilingKey };
        }

        float CeilingDb => VanillaLoudest + Mathf.Clamp(ceiling?.Value ?? 0f, -6f, 0f);

        protected override void Apply(Harmony harmony)
        {
            table.Clear();
            foreach (var c in LoudClips.All)
            {
                if (!table.TryGetValue(c.Name, out var list)) table[c.Name] = list = new List<LoudClips.Clip>();
                list.Add(c);
            }
            var t = typeof(AudioSource);
            var play = AccessTools.DeclaredMethod(t, nameof(AudioSource.Play), Type.EmptyTypes) ?? throw new MissingMethodException(t.FullName, "Play()");
            var playDelay = AccessTools.DeclaredMethod(t, nameof(AudioSource.Play), new[] { typeof(ulong) }) ?? throw new MissingMethodException(t.FullName, "Play(ulong)");
            var delayed = AccessTools.DeclaredMethod(t, nameof(AudioSource.PlayDelayed), new[] { typeof(float) }) ?? throw new MissingMethodException(t.FullName, "PlayDelayed(float)");
            var scheduled = AccessTools.DeclaredMethod(t, nameof(AudioSource.PlayScheduled), new[] { typeof(double) }) ?? throw new MissingMethodException(t.FullName, "PlayScheduled(double)");
            var oneShot = AccessTools.DeclaredMethod(t, nameof(AudioSource.PlayOneShot), new[] { typeof(AudioClip) }) ?? throw new MissingMethodException(t.FullName, "PlayOneShot(AudioClip)");
            var oneShotScale = AccessTools.DeclaredMethod(t, nameof(AudioSource.PlayOneShot), new[] { typeof(AudioClip), typeof(float) }) ?? throw new MissingMethodException(t.FullName, "PlayOneShot(AudioClip, float)");
            var playPrefix = new HarmonyMethod(typeof(LoudnessCap), nameof(PlayPrefix));
            harmony.Patch(play, prefix: playPrefix);
            harmony.Patch(playDelay, prefix: playPrefix);
            harmony.Patch(delayed, prefix: playPrefix);
            harmony.Patch(scheduled, prefix: playPrefix);
            harmony.Patch(oneShot, prefix: new HarmonyMethod(typeof(LoudnessCap), nameof(OneShotPrefix)));
            harmony.Patch(oneShotScale, prefix: new HarmonyMethod(typeof(LoudnessCap), nameof(OneShotScalePrefix)));
            var runner = new GameObject("ModpackHarmonizer LoudnessCap");
            UnityEngine.Object.DontDestroyOnLoad(runner);
            runner.hideFlags = HideFlags.HideAndDontSave;
            runner.AddComponent<Guard>();
            Log.LogInfo($"Patched AudioSource.Play, PlayDelayed, PlayScheduled and PlayOneShot: modded sounds are capped at {CeilingDb:0.##} dBFS ({LoudClips.All.Length} known loud clips).");
        }

        // ---- the patches

        static void PlayPrefix(AudioSource __instance)
        {
            try
            {
                if (Fix.Off != null || __instance == null) return;
                var clip = __instance.clip;
                if (clip == null) return;
                var kind = KindOf(__instance);
                if (kind == Kind.LeftAlone) return;
                float level = Level(clip);
                if (float.IsNaN(level)) return;
                if (kind == Kind.Game && level <= VanillaLoudest + 0.5f) return;   // the game's own sound as it is
                float allowed = Allowed(level);
                if (allowed >= 1f) return;   // even at full volume it's under the ceiling
                Watch(__instance, clip, level, allowed);
            }
            catch (Exception e) { Fix.Fail(e); }
        }

        static bool OneShotPrefix(AudioSource __instance, AudioClip clip)
        {
            try
            {
                if (Fix.Off != null || __instance == null || clip == null) return true;
                float scale = 1f;
                if (!Cap(__instance, clip, ref scale)) return true;
                __instance.PlayOneShot(clip, scale);   // the two-argument one (its own prefix finds it already under)
                return false;
            }
            catch (Exception e) { Fix.Fail(e); return true; }
        }

        static void OneShotScalePrefix(AudioSource __instance, AudioClip clip, ref float volumeScale)
        {
            try
            {
                if (Fix.Off != null || __instance == null || clip == null) return;
                Cap(__instance, clip, ref volumeScale);
            }
            catch (Exception e) { Fix.Fail(e); }
        }

        /// <summary>Lowers a one-shot's volume scale if it would go over; true when it did.</summary>
        static bool Cap(AudioSource source, AudioClip clip, ref float scale)
        {
            float level = Level(clip);
            if (float.IsNaN(level))
            {
                // level not known: only a modded object's one-shot above scale 1 is brought back to 1
                if (scale <= 1f || KindOf(source) != Kind.Modded) return false;
                Fix.Tell(source, clip, $"one-shot volume scale {scale:0.##} -> 1");
                scale = 1f;
                return true;
            }
            float allowed = Allowed(level);
            float volume = source.volume;
            if (volume * scale <= allowed + 0.001f) return false;
            var kind = KindOf(source);
            if (kind == Kind.LeftAlone || (kind == Kind.Game && level <= VanillaLoudest + 0.5f)) return false;
            float to = volume > 0.0001f ? allowed / volume : allowed;
            if (to >= scale) return false;
            Fix.Tell(source, clip, $"one-shot volume scale {scale:0.##} -> {to:0.##} (clip {level:0.#} dBFS)");
            scale = to;
            return true;
        }

        // ---- levels and kinds

        /// <summary>The highest volume × scale that keeps a clip at this level under the ceiling.</summary>
        static float Allowed(float level) => Mathf.Pow(10f, (Fix.CeilingDb - level) / 20f);

        static float Level(AudioClip clip)
        {
            int id = clip.GetInstanceID();
            if (levels.TryGetValue(id, out var known)) return known;
            float level = float.NaN;
            if (table.TryGetValue(clip.name ?? "", out var list))
                foreach (var c in list) if (Mathf.Abs(c.Length - clip.length) < 0.03f) { level = c.Loudest; break; }
            if (float.IsNaN(level))
            {
                // measured from its samples only when the game can read them: an uncompressed clip that's loaded, up to 30 s
                if (clip.loadType != AudioClipLoadType.DecompressOnLoad || clip.length > 30f || clip.samples <= 0 || clip.channels <= 0) { levels[id] = float.NaN; return float.NaN; }
                if (clip.loadState != AudioDataLoadState.Loaded) return float.NaN;   // asked again next time
                level = Measure(clip);
            }
            levels[id] = level;
            return level;
        }

        /// <summary>The clip's loudest 0.4 s RMS in dBFS (all channels, 0.1 s steps), as in the 2026-12-05 measurement; NaN when its
        /// samples read as silence (a compressed clip reads as zeros).</summary>
        static float Measure(AudioClip clip)
        {
            int channels = clip.channels, frames = clip.samples, block = Mathf.Max(1, clip.frequency / 10);
            buffer ??= new float[65536];
            int chunkFrames = buffer.Length / channels;
            var blocks = new List<double>(frames / block + 2);
            double sum = 0, peak = 0; int inBlock = 0;
            for (int start = 0; start < frames; start += chunkFrames)
            {
                int n = Math.Min(chunkFrames, frames - start);
                float[] data = n == chunkFrames ? buffer : new float[n * channels];
                if (!clip.GetData(data, start)) return float.NaN;
                for (int f = 0; f < n; f++)
                {
                    for (int c = 0; c < channels; c++) { double s = data[f * channels + c]; sum += s * s; if (s > peak) peak = s; else if (-s > peak) peak = -s; }
                    if (++inBlock == block) { blocks.Add(sum); sum = 0; inBlock = 0; }
                }
            }
            if (inBlock > 0) blocks.Add(sum);
            if (peak <= 0) return float.NaN;
            int per = Math.Min(4, blocks.Count);
            double best = 0;
            for (int i = 0; i + per <= blocks.Count; i++)
            {
                double w = 0; for (int j = 0; j < per; j++) w += blocks[i + j];
                if (w > best) best = w;
            }
            int count = Math.Min(per * block, frames) * channels;
            double rms = Math.Sqrt(best / Math.Max(1, count));
            return rms > 0 ? (float)(20.0 * Math.Log10(rms)) : float.NaN;
        }

        static Kind KindOf(AudioSource source)
        {
            int id = source.GetInstanceID();
            if (kinds.TryGetValue(id, out var k)) return k;
            if (kinds.Count > 20000) kinds.Clear();   // sources come and go (PlayClipAtPoint makes one each time): start over now and then
            k = Kind.Game;
            foreach (var mb in source.GetComponentsInParent<MonoBehaviour>(true))
            {
                if (mb == null) continue;
                var t = mb.GetType();
                if (t == typeof(BoomboxItem) || t.IsSubclassOf(typeof(BoomboxItem))) { k = Kind.LeftAlone; break; }
                var ns = t.Namespace ?? "";
                if (ns.StartsWith("Dissonance", StringComparison.Ordinal)) { k = Kind.LeftAlone; break; }
                var a = AssemblyKind(t.Assembly);
                if (a == Kind.LeftAlone) { k = Kind.LeftAlone; break; }
                if (a == Kind.Modded) k = Kind.Modded;
            }
            kinds[id] = k;
            return k;
        }

        /// <summary>The game's own assemblies are the ones in its Managed folder; ours and Mirage's are left alone; any other is a mod.</summary>
        static Kind AssemblyKind(Assembly asm)
        {
            if (assemblies.TryGetValue(asm, out var k)) return k;
            var name = asm.GetName().Name ?? "";
            string where = "";
            try { where = asm.Location ?? ""; } catch { }
            if (ours.Contains(name) || name.StartsWith("Mirage", StringComparison.OrdinalIgnoreCase)) k = Kind.LeftAlone;
            else if (where.Length > 0 && Path.GetFileName(Path.GetDirectoryName(where) ?? "").Equals("Managed", StringComparison.OrdinalIgnoreCase)
                && where.Replace('\\', '/').IndexOf("_Data/Managed", StringComparison.OrdinalIgnoreCase) >= 0) k = Kind.Game;
            else k = Kind.Modded;
            assemblies[asm] = k;
            return k;
        }

        // ---- the watch list (volume ramps)

        static void Watch(AudioSource source, AudioClip clip, float level, float allowed)
        {
            var w = watched.Find(x => x.Source == source);
            if (w == null || w.Clip != clip)
            {
                if (w != null) { GiveBack(w); watched.Remove(w); }
                w = new Watched { Source = source, Clip = clip, Level = level, Wanted = source.volume };
                watched.Add(w);
            }
            w.SilentSince = -1f;
            Clamp(w, allowed);
        }

        /// <summary>Keeps the source at the lower of the mod's own volume and the ceiling. The mod's own volume is whatever the source
        /// has unless it's still the value we set; when the ceiling no longer holds it down, the mod's volume goes back.</summary>
        static void Clamp(Watched w, float allowed)
        {
            float v = w.Source.volume;
            bool ours = w.Lowered && Mathf.Abs(v - w.Set) < 0.0001f;
            if (!ours) w.Wanted = v;
            if (w.Wanted > allowed + 0.0001f)
            {
                if (Mathf.Abs(v - allowed) > 0.0001f) w.Source.volume = allowed;
                w.Set = w.Source.volume;
                if (!w.Lowered) Fix.Tell(w.Source, w.Clip, $"volume {w.Wanted:0.##} -> {allowed:0.##} (clip {w.Level:0.#} dBFS)");
                w.Lowered = true;
            }
            else
            {
                if (ours) w.Source.volume = w.Wanted;
                w.Lowered = false;
            }
        }

        /// <summary>The mod's own volume back, if the volume is still the one we set.</summary>
        static void GiveBack(Watched w)
        {
            if (w.Source != null && w.Lowered && Mathf.Abs(w.Source.volume - w.Set) < 0.0001f) w.Source.volume = w.Wanted;
            w.Lowered = false;
        }

        sealed class Guard : MonoBehaviour
        {
            void LateUpdate()
            {
                if (watched.Count == 0) return;
                try
                {
                    if (Fix.Off != null) { foreach (var w in watched) GiveBack(w); watched.Clear(); return; }
                    float now = Time.unscaledTime;
                    for (int i = watched.Count - 1; i >= 0; i--)
                    {
                        var w = watched[i];
                        if (w.Source == null) { watched.RemoveAt(i); continue; }
                        if (w.Source.clip != w.Clip) { GiveBack(w); watched.RemoveAt(i); continue; }
                        if (!w.Source.isPlaying)
                        {
                            if (w.SilentSince < 0f) w.SilentSince = now;
                            else if (now - w.SilentSince > 10f) { GiveBack(w); watched.RemoveAt(i); continue; }
                        }
                        else w.SilentSince = -1f;
                        Clamp(w, Allowed(w.Level));
                    }
                }
                catch (Exception e) { Fix.Fail(e); }
            }
        }

        // ---- log

        void Tell(AudioSource source, AudioClip clip, string what)
        {
            lowered++;
            if (told++ < 40) Log.LogInfo($"Turned down {clip.name} on {source.gameObject.name}: {what}.");
        }

        void Fail(Exception e)
        {
            if (Off != null) return;
            Log.LogError($"The loudness cap went wrong, so it's off and sounds play as the mods made them: {e}");
            Off = "It's OFF, because it went wrong (see the log). Sounds play as the mods made them.";
        }

        static LoudnessCap Fix => (LoudnessCap)Array.Find(All, f => f is LoudnessCap);
    }
}
