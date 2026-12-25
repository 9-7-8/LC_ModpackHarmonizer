using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>The light-cookie atlas (queue 5fq, the user's pick 2026-12-06: "Wait, queue both"). HDRP packs the cookie texture of every
    /// visible light (the pattern a flashlight or lamp throws) into one atlas each frame: LightCookieManager.NewFrame forgets the last
    /// frame's requests, ReserveSpace asks a place for each cookie, and when they don't fit, LayoutIfNeeded re-packs them
    /// (PowerOfTwoTextureAtlas.RelayoutEntries). If that fails too, it logs "No more space in the 2D Cookie Texture Atlas..." and sets
    /// m_NoMoreSpace, and every light whose cookie found no place draws with a broken one, every frame (a guest's log of 2026-12-06: 355
    /// times on 84 Junic: modded moons and items bring many lights with their own cookies). The atlas size is fixed in the game's HDRP
    /// settings; making it bigger would cost video memory on every player's game, so it stays as it is (the user's call).
    /// The fix: a postfix on LayoutIfNeeded notices the failed re-pack (m_NoMoreSpace) and lowers how many lights may keep a cookie: the
    /// lights nearest to the camera you're looking through keep theirs, the farthest ones draw plain (Light.cookie set to none, the old
    /// cookie kept to give back). Each failure takes a fifth more away, so it fits within a few frames. Every 2 seconds the nearest ones
    /// are picked again as you move. Directional lights (sun, moon) are never touched. When the ship leaves, every cookie is given back
    /// and the count starts from no limit again. A light whose cookie another mod changed meanwhile is left as it is. Each player's game
    /// does its own; nothing is sent.</summary>
    internal class CookieAtlas : ModFix
    {
        internal override string Title => "Light cookie overflow";
        internal override string Id => "cookieatlas";
        internal override string ModGuid => null;
        internal override string ModName => "the game's lighting";
        internal override string Description => "Moons and items that bring many lights with their own cookie (the pattern a lamp or flashlight throws) can overflow the game's cookie atlas: the log fills with \"No more space in the 2D Cookie Texture Atlas\" every frame and some lights draw wrong. With this on, when it overflows, the lights farthest from you draw plain light (no pattern) and the nearest keep theirs, so it fits again; every cookie comes back when the ship leaves. The atlas is not made bigger (that would cost video memory). Off: as before.";
        internal override string MenuText => "When the game's light-cookie atlas overflows, the farthest lights draw plain light and the nearest keep their pattern, instead of an error every frame. The atlas isn't made bigger."
            + (Fix.dropped.Count > 0 ? $" Right now {Fix.dropped.Count} far light(s) draw plain." : "")
            + (Fix.overflows > 0 ? $" Overflowed {Fix.overflows} time(s) this session." : "");

        static FieldInfo noMoreSpace;
        int overflows, lastFrame = -1;
        int budget = int.MaxValue;
        float nextPick;
        /// <summary>Lights that had a cookie when last looked at, with that cookie.</summary>
        readonly Dictionary<Light, Texture> cookies = new Dictionary<Light, Texture>();
        /// <summary>The lights this part took the cookie from.</summary>
        readonly HashSet<Light> dropped = new HashSet<Light>();
        bool toldGiveUp;

        protected override void Apply(Harmony harmony)
        {
            var manager = ModType("UnityEngine.Rendering.HighDefinition.LightCookieManager");
            noMoreSpace = AccessTools.DeclaredField(manager, "m_NoMoreSpace") ?? throw new MissingFieldException(manager.FullName, "m_NoMoreSpace");
            if (noMoreSpace.FieldType != typeof(bool)) throw new MissingFieldException(manager.FullName, "bool m_NoMoreSpace");
            var layout = AccessTools.DeclaredMethod(manager, "LayoutIfNeeded", Type.EmptyTypes) ?? throw new MissingMethodException(manager.FullName, "LayoutIfNeeded");
            harmony.Patch(layout, postfix: new HarmonyMethod(typeof(CookieAtlas), nameof(LayoutPostfix)));
            var left = AccessTools.Method(typeof(StartOfRound), nameof(StartOfRound.ShipHasLeft)) ?? throw new MissingMethodException("StartOfRound", "ShipHasLeft");
            harmony.Patch(left, postfix: new HarmonyMethod(typeof(CookieAtlas), nameof(GiveAllBack)));
            Log.LogInfo("Patched HDRP's LightCookieManager.LayoutIfNeeded: when the cookie atlas is full, the farthest lights draw plain.");
        }

        static void LayoutPostfix(object __instance)
        {
            var fix = Fix;
            try
            {
                if (fix.Off != null || __instance == null) return;
                bool full = (bool)noMoreSpace.GetValue(__instance);
                if (!full)
                {
                    if (fix.dropped.Count > 0 && Time.realtimeSinceStartup >= fix.nextPick) fix.Pick(false);
                    return;
                }
                if (fix.lastFrame == Time.frameCount) return;   // one step per frame, whichever camera overflowed
                fix.lastFrame = Time.frameCount;
                fix.overflows++;
                fix.Pick(true);
            }
            catch (Exception e)
            {
                fix.Log.LogError($"Handling the full light-cookie atlas went wrong, so the part is off and the cookies are given back: {e}");
                fix.Off = "It's OFF, because something went wrong (see the log). Lights are as before.";
                try { fix.Restore(); } catch { /* already reporting an error above: a second one from the tidy-up adds nothing */ }
            }
        }

        /// <summary>Looks at every light with a cookie, nearest first; the first <see cref="budget"/> keep (or get back) their cookie, the rest
        /// draw plain. After an overflow the budget first drops by a fifth (at least one).</summary>
        void Pick(bool overflowed)
        {
            nextPick = Time.realtimeSinceStartup + 2f;
            // lights gone, or whose cookie someone else changed, are forgotten
            var stale = new List<Light>();
            foreach (var pair in cookies)
                if (pair.Key == null || (dropped.Contains(pair.Key) ? pair.Key.cookie != null : pair.Key.cookie != pair.Value)) stale.Add(pair.Key);
            foreach (var l in stale) { cookies.Remove(l); dropped.Remove(l); }
            if (overflowed)
                foreach (var l in UnityEngine.Object.FindObjectsOfType<Light>())
                    if (l != null && l.type != LightType.Directional && l.cookie != null && !cookies.ContainsKey(l)) cookies[l] = l.cookie;

            var from = ViewPosition();
            var lights = new List<Light>(cookies.Keys);
            lights.Sort((a, b) => (a.transform.position - from).sqrMagnitude.CompareTo((b.transform.position - from).sqrMagnitude));
            if (overflowed)
            {
                int kept = 0;
                foreach (var l in lights) if (!dropped.Contains(l) && l.isActiveAndEnabled) kept++;
                int lower = Math.Max(0, kept - Math.Max(1, kept / 5));
                if (lower < budget) budget = lower;
                if (kept == 0 && !toldGiveUp)
                {
                    toldGiveUp = true;
                    Log.LogWarning($"The light-cookie atlas is still full on {StartOfRound.Instance?.currentLevel?.PlanetName} with no cookie left to take away here (a single cookie too big for it, or ones this part can't reach). Left as the game does it.");
                }
                if (overflows <= 3 || overflows % 100 == 0)
                    Log.LogWarning($"The light-cookie atlas overflowed on {StartOfRound.Instance?.currentLevel?.PlanetName} ({overflows} time(s) this session): the {budget} light(s) nearest to you keep their cookie, {Math.Max(0, kept - budget)} farther one(s) draw plain.");
            }
            int i = 0;
            foreach (var l in lights)
            {
                if (!l.isActiveAndEnabled) continue;   // a light that's off takes no place in the atlas: left as it is
                bool keep = i++ < budget;
                if (keep && dropped.Remove(l)) l.cookie = cookies[l];
                else if (!keep && !dropped.Contains(l)) { l.cookie = null; dropped.Add(l); }
            }
        }

        static Vector3 ViewPosition()
        {
            var cam = StartOfRound.Instance != null ? StartOfRound.Instance.activeCamera : null;
            if (cam == null) cam = Camera.main;
            return cam != null ? cam.transform.position : Vector3.zero;
        }

        void Restore()
        {
            foreach (var l in dropped)
                if (l != null && l.cookie == null && cookies.TryGetValue(l, out var c)) l.cookie = c;
            dropped.Clear();
            cookies.Clear();
            budget = int.MaxValue;
            toldGiveUp = false;
        }

        static void GiveAllBack()
        {
            var fix = Fix;
            try
            {
                if (fix.dropped.Count > 0) fix.Log.LogInfo($"The ship left: {fix.dropped.Count} light(s) get their cookie back.");
                fix.Restore();
            }
            catch (Exception e) { fix.Log.LogError($"Giving the light cookies back went wrong: {e}"); }
        }

        static CookieAtlas Fix => (CookieAtlas)Array.Find(All, f => f is CookieAtlas);
    }
}
