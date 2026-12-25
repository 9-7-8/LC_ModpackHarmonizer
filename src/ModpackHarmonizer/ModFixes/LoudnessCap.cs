using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>A guard against any mod: modded sounds that are louder than the game's own. Her idea (morning brief 2026-12-06,
    /// question 2: "only ever turn down"), built on her words (2026-12-06): "our noise level max should've caught this cause it's actually
    /// getting dangerously loud" (ItemSCPs' SCP-498 alarm), and widened in 0.1.18 on her answer to the brief's rule ("a replaced clip at
    /// most 3 dB louder than the vanilla one it replaces, a ceiling per kind, only ever turn down"): "Yes, because sounds being too loud
    /// makes the game unplayable" (2026-12-06). Levels: friends-pack/loudness-2026-12-05.md (loudest 0.4 s RMS, dBFS).
    ///
    /// How it works: a sound's level is its clip's loudest 0.4 s (dBFS) plus 20·log10(the source's volume × the one-shot volume
    /// scale). Which ceiling it gets:
    /// - a <b>replacement</b> of a vanilla clip (a sound-replacer mod such as LCSoundTool / CustomSounds swapped the clip while it was
    ///   being played, or a game object plays a clip with a vanilla clip's name that isn't that clip): the vanilla clip's level plus the
    ///   Replacement headroom (3 dB), and never above its kind's ceiling;
    /// - a <b>vanilla clip</b> (name and length in <see cref="VanillaClips"/>): left alone on the game's own objects; on a modded object,
    ///   vanilla's loudest (-6.25) plus the Ceiling setting, as in 0.1.15;
    /// - any other (new modded) clip: its kind's ceiling, the loudest vanilla clip of that kind plus the Ceiling setting plus the kind's
    ///   own setting: enemy -7.34, item -8.13, ambience -6.25, music -11.44, UI -11.62, other -6.25.
    /// The clip's level comes from <see cref="VanillaClips"/>, <see cref="LoudClips"/> (by name and length), or is measured once from its
    /// samples when the game can read them (an uncompressed clip up to 30 s). Prefixes on AudioSource.Play / Play(ulong) / PlayDelayed /
    /// PlayScheduled (one first, to see the clip before any sound replacer swaps it, one last, after) turn the source's volume down when
    /// it would go over, and keep it on a watch list while that clip is on it: a LateUpdate turns the volume back down whenever a mod
    /// raises it, and gives back the mod's own volume when the source changes clip or stops for 10 seconds (only if nothing else changed
    /// the volume since). Prefixes on PlayOneShot lower the volume scale, and a last prefix on PlayOneShotHelper (where LCSoundTool swaps
    /// a one-shot's clip) catches replaced one-shots. It only ever turns down. Left alone: voice chat (Dissonance) and Mirage's voice
    /// copies, the boombox, our own mods' sounds. A clip whose level isn't known is left as it is, except that a modded object's one-shot
    /// is never played above volume scale 1. Distance, the mixer and the player's volume setting are not counted (they apply to every
    /// sound alike).</summary>
    internal class LoudnessCap : ModFix
    {
        internal override string Title => "Loudness cap";
        internal override string Id => "loudnesscap";
        internal override string ModGuid => null;
        internal override string ModName => "other mods";
        internal override string Description => "Modded sounds are never louder than the game's own: a sound a sound-replacer mod swapped in is at most 3 dB louder than the game sound it replaces, and a new modded sound is no louder than the game's loudest sound of its kind (enemy, item, ambience, music, UI). A mod that keeps raising a sound's volume (like SCP-498's alarm) can't take it past that. It only ever turns sounds down. The game's own sounds, voice chat, the boombox and our own mods' sounds are left alone.";
        internal override string MenuText => "Replaced game sounds at most 3 dB louder than the game's; new modded sounds no louder than the game's loudest of their kind (enemy, item, ambience, music, UI). Only turns down."
            + (Fix.lowered > 0 ? $" Turned down {Fix.lowered} sounds this session." : "");

        /// <summary>Vanilla's loudest clip of any kind (StrangeNoise3), loudest 0.4 s RMS, dBFS (2026-12-05 measurement).</summary>
        internal const float VanillaLoudest = -6.25f;

        /// <summary>The kinds a modded sound can be; each has the loudest vanilla clip of that kind as its ceiling.</summary>
        internal enum Kind : byte { Enemy, Item, Ambience, Music, UI, Other }

        /// <summary>Loudest vanilla clip of each kind (dBFS, loudest 0.4 s; measured 2026-12-06 from the game's files): enemy Roar (10 s),
        /// item ShotgunBlast2, ambience StrangeNoise3 (outdoor noise), music Boombox6QuestionMark, UI FiredVoiceline (the loudest
        /// two-dimensional game sound that isn't music), other StrangeNoise3.</summary>
        internal static readonly float[] KindLoudest = { -7.34f, -8.13f, -6.25f, -11.44f, -11.62f, -6.25f };
        static readonly string[] KindNames = { "Enemy", "Item", "Ambience", "Music", "UI", "Other" };

        const string CeilingKey = "Ceiling (dB)", HeadroomKey = "Replacement headroom (dB)";
        ConfigEntry<float> ceiling, headroom;
        readonly ConfigEntry<float>[] kindSetting = new ConfigEntry<float>[KindNames.Length - 1];
        int lowered;
        static readonly Dictionary<string, List<LoudClips.Clip>> table = new Dictionary<string, List<LoudClips.Clip>>(StringComparer.Ordinal);
        static readonly Dictionary<string, List<LoudClips.Clip>> vanilla = new Dictionary<string, List<LoudClips.Clip>>(StringComparer.Ordinal);
        /// <summary>The most clips or sources remembered by instance ID before a table starts over (without a limit the two
        /// clip tables only ever grow). They can all be worked out again; <see cref="replaces"/> can't, and holds only replacement clips.</summary>
        const int MaxRemembered = 20000;
        /// <summary>Each clip's level by instance ID; NaN = not known.</summary>
        static readonly Dictionary<int, float> levels = new Dictionary<int, float>();
        /// <summary>Whether each clip is a vanilla clip (name and length in the vanilla list), by instance ID.</summary>
        static readonly Dictionary<int, bool> isVanilla = new Dictionary<int, bool>();
        /// <summary>Replacement clips seen so far: instance ID -> the level of the vanilla clip they replace.</summary>
        static readonly Dictionary<int, float> replaces = new Dictionary<int, float>();
        /// <summary>Each source's owner and holder by instance ID.</summary>
        static readonly Dictionary<int, Who> owners = new Dictionary<int, Who>();
        static readonly Dictionary<Assembly, Owner> assemblies = new Dictionary<Assembly, Owner>();
        static readonly List<Watched> watched = new List<Watched>();
        static float[] buffer;
        static int told;
        // the clip a source had when Play was called (before a sound replacer's prefix), and a one-shot's clip before PlayOneShotHelper
        static AudioSource playSource, oneShotSource;
        static AudioClip playClip, oneShotClip;

        enum Owner : byte { LeftAlone, Game, Modded }
        enum Holder : byte { None, Enemy, Item }
        readonly struct Who { internal readonly Owner Owner; internal readonly Holder Holder; internal Who(Owner o, Holder h) { Owner = o; Holder = h; } }

        /// <summary>Which ceiling a sound gets.</summary>
        enum Rule : byte { None, Replacement, VanillaOnModded, Kind }

        readonly struct Limit
        {
            internal readonly Rule Rule; internal readonly Kind Kind; internal readonly float Level, Replaced;
            internal Limit(Rule rule, Kind kind, float level, float replaced) { Rule = rule; Kind = kind; Level = level; Replaced = replaced; }
            /// <summary>The ceiling in dBFS (settings are read each time: they work at once).</summary>
            internal float CeilingDb => Rule switch
            {
                Rule.Replacement => Mathf.Min(Replaced + Fix.Headroom, Fix.KindCeiling(Kind)),
                Rule.VanillaOnModded => VanillaLoudest + Fix.Master,
                _ => Fix.KindCeiling(Kind),
            };
            /// <summary>The highest volume × scale that keeps the sound under its ceiling.</summary>
            internal float Allowed => Mathf.Pow(10f, (CeilingDb - Level) / 20f);
            internal string Why => Rule switch
            {
                Rule.Replacement => $"replaces a {Replaced:0.#} dBFS game sound",
                Rule.VanillaOnModded => "game clip on a modded object",
                _ => KindNames[(int)Kind].ToLowerInvariant() + " sound",
            };
        }

        sealed class Watched
        {
            internal AudioSource Source; internal AudioClip Clip; internal Limit Limit;
            /// <summary>The volume the mod last asked for, and the one we set (to give the mod's back later).</summary>
            internal float Wanted, Set; internal bool Lowered; internal float SilentSince = -1f;
        }

        /// <summary>Our own mods' assemblies (their sounds are left alone).</summary>
        static readonly HashSet<string> ours = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "ModpackHarmonizer", "CompanyRnD", "CrewExpendable", "PegasusInAJar", "ShipPainter", "SuitTailor", "ColliderFix", "BlameFinder",
            "NoUnfairTraps", "LazyMoons", "SkullEnemy", "LethalCompanyVileVendingMachine", "SellBodies",
            "ArmorTailor", "CompanyArmor", "CosmeticsAsScrap", "DeathNotice", "ExterminationCrew", "HostLifeline", "LategameResearch",
            "LazyCosmetics", "MonsterFramework", "NoDeadlyJumps", "SwimmingLessons", "TrailLines", "TweaksHarmonizer",
        };

        /// <summary>Sound tools that put a helper component on the game's own sources (LCSoundTool's AudioSourceExtension on every
        /// play-on-awake source): their components don't make a source modded.</summary>
        static bool SoundTool(string assembly) => assembly.Equals("LC_SoundTool", StringComparison.OrdinalIgnoreCase)
            || assembly.Equals("CustomSounds", StringComparison.OrdinalIgnoreCase)
            || assembly.StartsWith("loaforcsSoundAPI", StringComparison.OrdinalIgnoreCase)
            || assembly.StartsWith("me.loaforc.soundapi", StringComparison.OrdinalIgnoreCase);

        protected override string[] BindMore(ConfigFile config, string section)
        {
            ceiling = config.Bind(section, CeilingKey, 0f, new ConfigDescription(
                "Turns every kind of modded sound down further, in dB: 0 = each kind as loud as the game's loudest sound of that kind, -6 = half as loud. Only ever turns down. Works at once.",
                new AcceptableValueRange<float>(-6f, 0f)));
            headroom = config.Bind(section, HeadroomKey, 3f, new ConfigDescription(
                "How much louder than the game sound it replaces a sound from a sound-replacer mod (LCSoundTool, CustomSounds) may be, in dB: 3 = at most 3 dB louder (about 1.4 times), 0 = no louder. Only ever turns down. Works at once.",
                new AcceptableValueRange<float>(0f, 3f)));
            var keys = new List<string> { section + "/" + CeilingKey, section + "/" + HeadroomKey };
            for (int k = 0; k < kindSetting.Length; k++)
            {
                string key = KindNames[k] + " ceiling (dB)";
                kindSetting[k] = config.Bind(section, key, 0f, new ConfigDescription(
                    $"How loud a new modded {KindWords[k]} may be, in dB against the game's loudest {KindWords[k]} ({KindLoudest[k]:0.##} dBFS): 0 = as loud as that, -6 = half as loud, -12 = a quarter. Adds to the Ceiling setting. Only ever turns down. Works at once.",
                    new AcceptableValueRange<float>(-12f, 0f)));
                keys.Add(section + "/" + key);
            }
            return keys.ToArray();
        }

        static readonly string[] KindWords = { "enemy sound", "item sound", "ambient sound (a looping sound)", "music (a clip of 40 s or more)", "UI sound (a flat, non-3D sound)" };

        float Master => Mathf.Clamp(ceiling?.Value ?? 0f, -6f, 0f);
        float Headroom => Mathf.Clamp(headroom?.Value ?? 3f, 0f, 3f);
        float KindCeiling(Kind k) => KindLoudest[(int)k] + Master + ((int)k < kindSetting.Length ? Mathf.Clamp(kindSetting[(int)k]?.Value ?? 0f, -12f, 0f) : 0f);

        protected override void Apply(Harmony harmony)
        {
            Fill(table, LoudClips.All);
            Fill(vanilla, VanillaClips.All);
            var t = typeof(AudioSource);
            var play = AccessTools.DeclaredMethod(t, nameof(AudioSource.Play), Type.EmptyTypes) ?? throw new MissingMethodException(t.FullName, "Play()");
            var playDelay = AccessTools.DeclaredMethod(t, nameof(AudioSource.Play), new[] { typeof(ulong) }) ?? throw new MissingMethodException(t.FullName, "Play(ulong)");
            var delayed = AccessTools.DeclaredMethod(t, nameof(AudioSource.PlayDelayed), new[] { typeof(float) }) ?? throw new MissingMethodException(t.FullName, "PlayDelayed(float)");
            var scheduled = AccessTools.DeclaredMethod(t, nameof(AudioSource.PlayScheduled), new[] { typeof(double) }) ?? throw new MissingMethodException(t.FullName, "PlayScheduled(double)");
            var oneShot = AccessTools.DeclaredMethod(t, nameof(AudioSource.PlayOneShot), new[] { typeof(AudioClip) }) ?? throw new MissingMethodException(t.FullName, "PlayOneShot(AudioClip)");
            var oneShotScale = AccessTools.DeclaredMethod(t, nameof(AudioSource.PlayOneShot), new[] { typeof(AudioClip), typeof(float) }) ?? throw new MissingMethodException(t.FullName, "PlayOneShot(AudioClip, float)");
            var before = new HarmonyMethod(typeof(LoudnessCap), nameof(BeforePlay)) { priority = Priority.First };
            var playPrefix = new HarmonyMethod(typeof(LoudnessCap), nameof(PlayPrefix)) { priority = Priority.Last };
            foreach (var m in new[] { play, playDelay, delayed, scheduled }) harmony.Patch(m, prefix: before);
            foreach (var m in new[] { play, playDelay, delayed, scheduled }) harmony.Patch(m, prefix: playPrefix);
            harmony.Patch(oneShot, prefix: new HarmonyMethod(typeof(LoudnessCap), nameof(OneShotPrefix)));
            harmony.Patch(oneShotScale, prefix: new HarmonyMethod(typeof(LoudnessCap), nameof(OneShotScalePrefix)));
            // PlayOneShotHelper is where LCSoundTool swaps a one-shot's clip; it's an engine (internal call) method, so if it can't be
            // patched only replaced one-shots go uncaught, and the rest still works
            var helper = AccessTools.DeclaredMethod(t, "PlayOneShotHelper", new[] { typeof(AudioSource), typeof(AudioClip), typeof(float) });
            string helperNote;
            if (helper == null) helperNote = "PlayOneShotHelper wasn't found, so replaced one-shots aren't caught";
            else
            {
                try { harmony.Patch(helper, prefix: new HarmonyMethod(typeof(LoudnessCap), nameof(HelperPrefix)) { priority = Priority.Last }); helperNote = "PlayOneShotHelper"; }
                catch (Exception e) { helperNote = "PlayOneShotHelper couldn't be patched, so replaced one-shots aren't caught"; Log.LogWarning($"{helperNote}: {e.Message}"); }
            }
            var runner = new GameObject("ModpackHarmonizer LoudnessCap");
            UnityEngine.Object.DontDestroyOnLoad(runner);
            runner.hideFlags = HideFlags.HideAndDontSave;
            runner.AddComponent<Guard>();
            Log.LogInfo($"Patched AudioSource.Play, PlayDelayed, PlayScheduled, PlayOneShot and {helperNote}: replaced game sounds at most {Headroom:0.#} dB over the game's; "
                + $"modded sounds capped by kind at enemy {KindCeiling(Kind.Enemy):0.##}, item {KindCeiling(Kind.Item):0.##}, ambience {KindCeiling(Kind.Ambience):0.##}, music {KindCeiling(Kind.Music):0.##}, UI {KindCeiling(Kind.UI):0.##}, other {KindCeiling(Kind.Other):0.##} dBFS "
                + $"({LoudClips.All.Length} known loud modded clips, {VanillaClips.All.Length} vanilla clips).");
        }

        static void Fill(Dictionary<string, List<LoudClips.Clip>> into, LoudClips.Clip[] clips)
        {
            into.Clear();
            foreach (var c in clips)
            {
                if (!into.TryGetValue(c.Name, out var list)) into[c.Name] = list = new List<LoudClips.Clip>();
                list.Add(c);
            }
        }

        // ---- the patches

        static void BeforePlay(AudioSource __instance)
        {
            if (Fix.Off != null || __instance == null) return;
            playSource = __instance;
            playClip = __instance.clip;
        }

        static void PlayPrefix(AudioSource __instance)
        {
            try
            {
                if (Fix.Off != null || __instance == null) return;
                var clip = __instance.clip;
                AudioClip first = playSource == __instance ? playClip : null;
                playSource = null; playClip = null;
                if (clip == null) return;
                if (first != null && first != clip) Swapped(first, clip);
                if (!LimitFor(__instance, clip, out var limit)) return;
                if (limit.Allowed >= 1f) return;   // even at full volume it's under the ceiling
                Watch(__instance, clip, limit);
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
                oneShotSource = null; oneShotClip = null;
                if (Fix.Off != null || __instance == null || clip == null) return;
                Cap(__instance, clip, ref volumeScale);
                oneShotSource = __instance; oneShotClip = clip;
            }
            catch (Exception e) { Fix.Fail(e); }
        }

        /// <summary>Runs after every other prefix on the engine's one-shot call: if a sound replacer swapped the clip since PlayOneShot,
        /// the replacement is held to the game sound it replaces.</summary>
        static void HelperPrefix(AudioSource source, AudioClip clip, ref float volumeScale)
        {
            try
            {
                AudioClip first = oneShotSource == source ? oneShotClip : null;
                oneShotSource = null; oneShotClip = null;
                if (Fix.Off != null || source == null || clip == null || first == null || first == clip) return;
                if (!Swapped(first, clip)) return;
                Cap(source, clip, ref volumeScale);
            }
            catch (Exception e) { Fix.Fail(e); }
        }

        /// <summary>A sound replacer swapped <paramref name="original"/> for <paramref name="now"/> while it was being played: when the
        /// original is a vanilla clip and the new one isn't, the new one is remembered as its replacement. True when it was.</summary>
        static bool Swapped(AudioClip original, AudioClip now)
        {
            if (replaces.ContainsKey(now.GetInstanceID())) return true;
            if (!IsVanilla(original) || IsVanilla(now)) return false;
            float level = Level(original);
            if (float.IsNaN(level)) return false;
            replaces[now.GetInstanceID()] = level;
            return true;
        }

        /// <summary>Lowers a one-shot's volume scale if it would go over; true when it did.</summary>
        static bool Cap(AudioSource source, AudioClip clip, ref float scale)
        {
            if (!LimitFor(source, clip, out var limit))
            {
                // level not known: only a modded object's one-shot above scale 1 is brought back to 1
                if (scale <= 1f || float.IsNaN(Level(clip)) == false || WhoOf(source).Owner != Owner.Modded) return false;
                Fix.Tell(source, clip, $"one-shot volume scale {scale:0.##} -> 1");
                scale = 1f;
                return true;
            }
            float allowed = limit.Allowed;
            float volume = source.volume;
            if (volume * scale <= allowed + 0.001f) return false;
            float to = volume > 0.0001f ? allowed / volume : allowed;
            if (to >= scale) return false;
            Fix.Tell(source, clip, $"one-shot volume scale {scale:0.##} -> {to:0.##} (clip {limit.Level:0.#} dBFS, {limit.Why}, ceiling {limit.CeilingDb:0.#})");
            scale = to;
            return true;
        }

        // ---- which ceiling

        /// <summary>The ceiling this sound gets; false when it's left alone (or its level isn't known).</summary>
        static bool LimitFor(AudioSource source, AudioClip clip, out Limit limit)
        {
            limit = default;
            var who = WhoOf(source);
            if (who.Owner == Owner.LeftAlone) return false;
            float level = Level(clip);
            if (float.IsNaN(level)) return false;
            var kind = KindOf(source, clip, who.Holder);
            if (replaces.TryGetValue(clip.GetInstanceID(), out var replaced)) { limit = new Limit(Rule.Replacement, kind, level, replaced); return true; }
            if (IsVanilla(clip))
            {
                if (who.Owner == Owner.Game) return false;   // the game's own sound as it is
                limit = new Limit(Rule.VanillaOnModded, kind, level, 0f);
                return true;
            }
            // a game object playing a clip named like a vanilla clip but not that clip: a replacement swapped in as an asset
            if (who.Owner == Owner.Game && vanilla.TryGetValue(clip.name ?? "", out var named))
            {
                float loudest = float.NegativeInfinity;
                foreach (var c in named) if (c.Loudest > loudest) loudest = c.Loudest;
                replaces[clip.GetInstanceID()] = loudest;
                limit = new Limit(Rule.Replacement, kind, level, loudest);
                return true;
            }
            // an interior's "first time inside" music (played on HUDManager.UIAudio when a player first enters it): it takes the place
            // of the game's own interior stingers, so it gets the replacement ceiling against the loudest of those
            if (IsFirstTimeAudio(clip)) { limit = new Limit(Rule.Replacement, kind, level, StingerLoudest); return true; }
            limit = new Limit(Rule.Kind, kind, level, 0f);
            return true;
        }

        /// <summary>Loudest of the game's own interior entrance stingers (Stinger_EnterMineshaft, loudest 0.4 s, dBFS; Stinger_EnterDefaultMaze
        /// -22.38, Stinger_EnterManor -22.56).</summary>
        internal const float StingerLoudest = -21.79f;

        static bool IsFirstTimeAudio(AudioClip clip)
        {
            var rm = RoundManager.Instance;
            var flows = rm != null ? rm.dungeonFlowTypes : null;
            if (flows == null || clip == null) return false;
            foreach (var f in flows) if (f != null && f.firstTimeAudio == clip) return true;
            return false;
        }

        /// <summary>A sound's kind: what holds it (an enemy, an item), else what it sounds like: a clip of 40 s or more (or on a music
        /// mixer group) is music, a looping one ambience, a flat (non-3D) one UI, the rest other.</summary>
        static Kind KindOf(AudioSource source, AudioClip clip, Holder holder)
        {
            if (holder == Holder.Enemy) return Kind.Enemy;
            if (holder == Holder.Item) return Kind.Item;
            var group = source.outputAudioMixerGroup;
            if (clip.length >= 40f || (group != null && (group.name ?? "").IndexOf("music", StringComparison.OrdinalIgnoreCase) >= 0)) return Kind.Music;
            if (source.loop) return Kind.Ambience;
            if (source.spatialBlend < 0.01f) return Kind.UI;
            return Kind.Other;
        }

        static bool IsVanilla(AudioClip clip)
        {
            int id = clip.GetInstanceID();
            if (isVanilla.TryGetValue(id, out var v)) return v;
            if (isVanilla.Count > MaxRemembered) isVanilla.Clear();
            v = false;
            if (vanilla.TryGetValue(clip.name ?? "", out var list))
                foreach (var c in list) if (Mathf.Abs(c.Length - clip.length) < 0.05f) { v = true; break; }
            isVanilla[id] = v;
            return v;
        }

        static float Level(AudioClip clip)
        {
            int id = clip.GetInstanceID();
            if (levels.TryGetValue(id, out var known)) return known;
            if (levels.Count > MaxRemembered) levels.Clear();
            float level = float.NaN;
            string name = clip.name ?? "";
            if (vanilla.TryGetValue(name, out var vlist))
                foreach (var c in vlist) if (Mathf.Abs(c.Length - clip.length) < 0.05f) { level = c.Loudest; break; }
            if (float.IsNaN(level) && table.TryGetValue(name, out var list))
                foreach (var c in list) if (Mathf.Abs(c.Length - clip.length) < 0.05f) { level = c.Loudest; break; }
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

        static Who WhoOf(AudioSource source)
        {
            int id = source.GetInstanceID();
            if (owners.TryGetValue(id, out var w)) return w;
            if (owners.Count > MaxRemembered) owners.Clear();   // sources come and go (PlayClipAtPoint makes one each time): start over now and then
            var owner = Owner.Game; var holder = Holder.None;
            foreach (var mb in source.GetComponentsInParent<MonoBehaviour>(true))
            {
                if (mb == null) continue;
                var t = mb.GetType();
                if (t == typeof(BoomboxItem) || t.IsSubclassOf(typeof(BoomboxItem))) { owner = Owner.LeftAlone; break; }
                var ns = t.Namespace ?? "";
                if (ns.StartsWith("Dissonance", StringComparison.Ordinal)) { owner = Owner.LeftAlone; break; }
                if (holder == Holder.None)
                {
                    if (mb is EnemyAI) holder = Holder.Enemy;
                    else if (mb is GrabbableObject) holder = Holder.Item;
                }
                var a = AssemblyOwner(t.Assembly);
                if (a == Owner.LeftAlone) { owner = Owner.LeftAlone; break; }
                if (a == Owner.Modded) owner = Owner.Modded;
            }
            w = new Who(owner, holder);
            owners[id] = w;
            return w;
        }

        /// <summary>The game's own assemblies are the ones in its Managed folder; ours and Mirage's are left alone; sound tools' helper
        /// components count as the game's; any other is a mod.</summary>
        static Owner AssemblyOwner(Assembly asm)
        {
            if (assemblies.TryGetValue(asm, out var k)) return k;
            var name = asm.GetName().Name ?? "";
            string where = "";
            try { where = asm.Location ?? ""; } catch { /* an assembly made in memory has no location */ }
            if (ours.Contains(name) || name.StartsWith("Mirage", StringComparison.OrdinalIgnoreCase)) k = Owner.LeftAlone;
            else if (SoundTool(name)) k = Owner.Game;
            else if (where.Length > 0 && Path.GetFileName(Path.GetDirectoryName(where) ?? "").Equals("Managed", StringComparison.OrdinalIgnoreCase)
                && where.Replace('\\', '/').IndexOf("_Data/Managed", StringComparison.OrdinalIgnoreCase) >= 0) k = Owner.Game;
            else k = Owner.Modded;
            assemblies[asm] = k;
            return k;
        }

        // ---- the watch list (volume ramps)

        static void Watch(AudioSource source, AudioClip clip, Limit limit)
        {
            var w = watched.Find(x => x.Source == source);
            if (w == null || w.Clip != clip)
            {
                if (w != null) { GiveBack(w); watched.Remove(w); }
                w = new Watched { Source = source, Clip = clip, Wanted = source.volume };
                watched.Add(w);
            }
            w.Limit = limit;
            w.SilentSince = -1f;
            Clamp(w, limit.Allowed);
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
                if (!w.Lowered) Fix.Tell(w.Source, w.Clip, $"volume {w.Wanted:0.##} -> {allowed:0.##} (clip {w.Limit.Level:0.#} dBFS, {w.Limit.Why}, ceiling {w.Limit.CeilingDb:0.#})");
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
                        Clamp(w, w.Limit.Allowed);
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
