using System;
using System.Reflection;
using HarmonyLib;

namespace ModpackHarmonizer.RouteRandom
{
    /// <summary>The fix. RouteRandomRedexed.Patches.TerminalPatch.AddNewTerminalWords, its postfix on Terminal.Awake, makes the two
    /// pages and keeps them in its static fields routeRandomCompatibleNoun and routeRandomFilterWeatherCompatibleNoun (their .result).
    /// A postfix of ours on Terminal.Awake, run after it (HarmonyAfter its Harmony ID, and Priority.Last), sets displayText to "" on
    /// either page whose text is null. Their name, which its ParsePlayerSentence postfix matches on, isn't touched. If both pages
    /// already have text, nothing changes and the part says so.</summary>
    internal static class Safety
    {
        internal static string Off;
        internal static string Done;

        const string PatchType = "RouteRandomRedexed.Patches.TerminalPatch";
        static readonly string[] Fields = { "routeRandomCompatibleNoun", "routeRandomFilterWeatherCompatibleNoun" };
        static FieldInfo[] nouns;
        static bool told;

        internal static void Setup(Harmony harmony)
        {
            try
            {
                var type = AccessTools.TypeByName(PatchType) ?? throw new TypeLoadException(PatchType + " (a RouteRandomRedexed version this part doesn't know)");
                nouns = Array.ConvertAll(Fields, f => AccessTools.Field(type, f));
                if (Array.Exists(nouns, f => f == null || f.FieldType != typeof(CompatibleNoun)))
                    throw new MissingFieldException(PatchType + "." + string.Join(" / .", Fields) + " (a RouteRandomRedexed version this part doesn't know)");
                var awake = AccessTools.Method(typeof(Terminal), "Awake") ?? throw new MissingMethodException("Terminal.Awake");
                harmony.Patch(awake, postfix: new HarmonyMethod(typeof(Safety), nameof(Postfix)) { priority = Priority.Last, after = new[] { Plugin.RouteRandomGuid } });
                Plugin.Log.LogInfo("Patched Terminal.Awake (after RouteRandomRedexed): its two route random pages get an empty text if they have none.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"The RouteRandomRedexed part couldn't be set up, so it's off. RouteRandomRedexed works as before: {e}");
                Off = "It's OFF, because it couldn't be set up (see the log). RouteRandomRedexed works as before.";
                try { harmony.UnpatchSelf(); } catch (Exception e2) { Plugin.Log.LogError($"Its patches couldn't be taken out again: {e2}"); }
            }
        }

        static void Postfix()
        {
            if (Off != null) return;
            try
            {
                int fixedNow = 0, withText = 0, missing = 0;
                foreach (var field in nouns)
                {
                    var node = (field.GetValue(null) as CompatibleNoun)?.result;
                    if (node == null) { missing++; continue; }
                    if (node.displayText != null) { withText++; continue; }
                    node.displayText = "";
                    fixedNow++;
                }
                if (fixedNow > 0)
                {
                    Done = "Its \"route random\" pages have an empty text instead of none.";
                    if (!told) { told = true; Plugin.Log.LogInfo($"Gave {fixedNow} RouteRandomRedexed terminal page(s) an empty text (they had none)."); }
                }
                else if (withText == nouns.Length && Done == null)
                {
                    Off = "RouteRandomRedexed's route random pages already have text (a newer version), so there's nothing to do.";
                    Plugin.Log.LogInfo(Off);
                }
                else if (missing > 0 && !told) { told = true; Plugin.Log.LogWarning("RouteRandomRedexed didn't make its route random pages (see its own errors), so there's nothing to fix."); }
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Giving RouteRandomRedexed's pages a text went wrong, so this part is off now: {e}");
                Off = "It's OFF, because it went wrong (see the log). RouteRandomRedexed works as before.";
            }
        }
    }
}
