using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Queue 15.10d, "find the 3D text with no font" (2026-12-20 and D35 play nights): NullReferenceException in
    /// TMPro.MaterialReference..ctor &lt;- TextMeshPro.SetArraySizes &lt;- TMP_Text.ParseInputText &lt;- GetPreferredValues &lt;- TextMeshPro.Rebuild
    /// &lt;- TMP_UpdateManager.DoRebuilds, in bursts at each lobby load. Some mod's world-space TextMeshPro has no font asset; every redraw
    /// of it throws, from whatever asked for the redraw (NiceChat's chat scroll in the D35 logs, see NiceChatFont; the game's own canvas
    /// update otherwise, with no mod in the stack).
    /// The fix: a prefix on TextMeshPro.Rebuild and TextMeshProUGUI.Rebuild. Only for a text whose font is null, it gives it the game's
    /// default TMP font (else the chat's font) and names it in the log once: its path, scene, and the mod components on it and its parents,
    /// so the mod that made it can be found. A text with a font is not touched.</summary>
    internal class TextFontGuard : ModFix
    {
        internal override string Title => "Texts with no font";
        internal override string Id => "textfontguard";
        internal override string ModGuid => null;
        internal override string ModName => "the game's text drawing";
        internal override string Description => "A mod's 3D text with no font threw an error every time the game redrew it (bursts at each lobby load). With this on, such a text gets the game's default font and the log names it and the mod it belongs to. Off: as before.";
        internal override string MenuText => "A mod's text with no font gets the game's default font instead of an error (named in the log)."
            + (given > 0 ? $" Fonts given this session: {given}." : "");

        static int given, told;

        protected override void Apply(Harmony harmony)
        {
            var prefix = new HarmonyMethod(typeof(TextFontGuard), nameof(Prefix)) { priority = Priority.First };
            foreach (var t in new[] { typeof(TextMeshPro), typeof(TextMeshProUGUI) })
            {
                var rebuild = AccessTools.DeclaredMethod(t, "Rebuild", new[] { typeof(CanvasUpdate) }) ?? throw new MissingMethodException(t.FullName, "Rebuild(CanvasUpdate)");
                harmony.Patch(rebuild, prefix: prefix);
            }
            Log.LogInfo("Patched TextMeshPro.Rebuild and TextMeshProUGUI.Rebuild: a text with no font gets the default font (named in the log).");
        }

        static void Prefix(TMP_Text __instance)
        {
            if (Fix.Off != null || __instance == null) return;
            try { if (__instance.font == null) Give(__instance, "redrawn"); }
            catch (Exception e) { Fix.Off = "It's OFF, because something went wrong (see the log)."; Fix.Log.LogError($"Giving a text a font went wrong, so the part is off: {e}"); }
        }

        /// <summary>Gives <paramref name="t"/> the default font and names it. False when there's no font to give.</summary>
        internal static bool Give(TMP_Text t, string how)
        {
            var font = TMP_Settings.defaultFontAsset;
            if (font == null) font = HUDManager.Instance?.chatText?.font;
            if (font == null) { if (told++ < 5) Fix.Log.LogWarning($"The text \"{PathOf(t.transform)}\" has no font and there's no default font to give it."); return false; }
            t.font = font;
            given++;
            if (told++ < 30) Fix.Log.LogWarning($"The text \"{PathOf(t.transform)}\" (scene {t.gameObject.scene.name}, {t.GetType().Name}) had no font ({how}): it now has {font.name}. Made by: {Owners(t.transform)}. Text: \"{Short(t.text)}\".");
            return true;
        }

        static string Short(string s) => s == null ? "" : s.Length <= 40 ? s : s.Substring(0, 40) + "...";

        internal static string PathOf(Transform t)
        {
            string p = t.name;
            for (var up = t.parent; up != null; up = up.parent) p = up.name + "/" + p;
            return p;
        }

        /// <summary>The assemblies (other than Unity's and TMP's) of the components on the text and its parents: the mods that made it.</summary>
        static string Owners(Transform t)
        {
            var found = new List<string>();
            for (var at = t; at != null; at = at.parent)
                foreach (var c in at.GetComponents<Component>())
                {
                    if (c == null) continue;
                    var asm = c.GetType().Assembly.GetName().Name;
                    if (asm.StartsWith("UnityEngine") || asm.StartsWith("Unity.") || asm == "Unity.TextMeshPro") continue;
                    var name = asm == "Assembly-CSharp" ? "the game (" + c.GetType().Name + ")" : asm + " (" + c.GetType().Name + ")";
                    if (!found.Contains(name)) found.Add(name);
                }
            return found.Count == 0 ? "no mod component on it or its parents" : string.Join(", ", found.Take(6));
        }

        static TextFontGuard Fix => (TextFontGuard)Array.Find(All, f => f is TextFontGuard);
    }
}
