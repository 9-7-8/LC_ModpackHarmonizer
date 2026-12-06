using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace ModpackHarmonizer.MoonFilter
{
    /// <summary>The fix (code read of DawnLib 0.9.27 and LethalLevelLoader 1.7.13; neither is referenced, everything is found by name).
    /// - DawnLib: DawnCommands.CreateFilterCommand registers the keyword "filter" with DawnCommands.FilterCommand(string userInput): "none" /
    ///   "reset" clear MoonRegistrationHandler.MoonGroupAlgorithm.FilterSteps (back to a VisibleFilterStep); anything else adds a
    ///   TagFilterStep for every moon tag starting with it, or answers "Please enter a valid tag ...". Its DynamicMoonCatalogue hook on
    ///   Terminal.TextPostProcess draws the moons page from MoonGroupAlgorithm.Group(moons) (unless its Vanilla Compatibility setting is
    ///   on, or LethalConstellations is installed).
    /// - LethalLevelLoader: its "filter" verb with Price / Weather / None (TerminalManager.CreateMoonsFilterTerminalAssets) sets
    ///   Settings.levelPreviewFilterType; FilterMoonsCataloguePage then hides moons with weather (currentWeather != None, -1) or moons that
    ///   cost more than the crew's credits (RouteNode.itemCost &gt; Terminal.groupCredits).
    /// Our patches: a prefix on FilterCommand takes "weather" and "price" (whole word, any case) and answers itself; a postfix adds them to
    /// DawnLib's "valid tag" answer and clears them on "none" / "reset"; a transpiler on MainGroupAlgorithm.Group puts one call at its
    /// start that drops, from DawnLib's own moon list only, the moons LethalLevelLoader's rule would hide. LethalLevelLoader's own setting
    /// is set too (the last of the two chosen, None on reset), so its page filters the same when it is the one drawn. Like DawnLib's
    /// tag filters, the two add up until "filter none". Local to each player's terminal; nothing is sent.</summary>
    internal static class Safety
    {
        internal static string Off;
        static bool weather, price;
        static FieldInfo mainAlgorithm, lllFilterType;
        static PropertyInfo levelOf, routeOf;
        static Type lllFilterEnum;
        static int told;

        const string DawnValidTag = "Please enter a valid tag to filter for";

        /// <summary>What's on now, for the menu, or null.</summary>
        internal static string Now() => weather && price ? "no weather, affordable" : weather ? "moons with no weather" : price ? "moons you can afford" : null;

        internal static void Setup(Harmony harmony)
        {
            try
            {
                var commands = Need(AccessTools.TypeByName("Dawn.DawnCommands"), "Dawn.DawnCommands");
                var group = Need(AccessTools.TypeByName("Dawn.MainGroupAlgorithm"), "Dawn.MainGroupAlgorithm");
                var moon = Need(AccessTools.TypeByName("Dawn.DawnMoonInfo"), "Dawn.DawnMoonInfo");
                var handler = Need(AccessTools.TypeByName("Dawn.MoonRegistrationHandler"), "Dawn.MoonRegistrationHandler");
                var filter = AccessTools.DeclaredMethod(commands, "FilterCommand", new[] { typeof(string) }) ?? throw new MissingMethodException("Dawn.DawnCommands", "FilterCommand(string)");
                if (filter.ReturnType != typeof(string)) throw new MissingMethodException("Dawn.DawnCommands", "FilterCommand returning string");
                var groupMethod = AccessTools.DeclaredMethod(group, "Group", new[] { typeof(IEnumerable<>).MakeGenericType(moon), typeof(bool) })
                    ?? throw new MissingMethodException("Dawn.MainGroupAlgorithm", "Group(IEnumerable<DawnMoonInfo>, bool)");
                mainAlgorithm = AccessTools.DeclaredField(handler, "MoonGroupAlgorithm") ?? throw new MissingFieldException("Dawn.MoonRegistrationHandler", "MoonGroupAlgorithm");
                levelOf = AccessTools.DeclaredProperty(moon, "Level") ?? throw new MissingMemberException("Dawn.DawnMoonInfo", "Level");
                routeOf = AccessTools.DeclaredProperty(moon, "RouteNode") ?? throw new MissingMemberException("Dawn.DawnMoonInfo", "RouteNode");
                if (levelOf.PropertyType != typeof(SelectableLevel) || routeOf.PropertyType != typeof(TerminalNode)) throw new MissingMemberException("Dawn.DawnMoonInfo", "Level / RouteNode of the game's types");
                keep = AccessTools.DeclaredMethod(typeof(Safety), nameof(Keep)).MakeGenericMethod(moon);

                // LethalLevelLoader's own setting (optional: DawnLib's page works without it)
                lllFilterEnum = AccessTools.TypeByName("LethalLevelLoader.FilterInfoType");
                lllFilterType = AccessTools.TypeByName("LethalLevelLoader.Settings") is Type settings ? AccessTools.DeclaredField(settings, "levelPreviewFilterType") : null;
                if (lllFilterEnum == null || lllFilterType == null || lllFilterType.FieldType != lllFilterEnum || !lllFilterType.IsStatic
                    || !Enum.IsDefined(lllFilterEnum, "Weather") || !Enum.IsDefined(lllFilterEnum, "Price") || !Enum.IsDefined(lllFilterEnum, "None"))
                {
                    lllFilterType = null;
                    Plugin.Log.LogWarning("LethalLevelLoader's Settings.levelPreviewFilterType (Weather / Price / None) wasn't found, so only DawnLib's moons page is filtered.");
                }

                harmony.Patch(groupMethod, transpiler: new HarmonyMethod(typeof(Safety), nameof(GroupTranspiler)));
                if (Off != null) { harmony.UnpatchSelf(); return; }
                harmony.Patch(filter, prefix: new HarmonyMethod(typeof(Safety), nameof(FilterPrefix)), postfix: new HarmonyMethod(typeof(Safety), nameof(FilterPostfix)));
                Plugin.Log.LogInfo("Patched DawnLib's DawnCommands.FilterCommand and MainGroupAlgorithm.Group: \"filter weather\" and \"filter price\" work as in LethalLevelLoader.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"The moon filter part couldn't be set up, so it's off: {e}");
                Off = "It's OFF, because it couldn't be set up (see the log). \"filter weather\" goes to DawnLib's tag filter, as before.";
                try { harmony.UnpatchSelf(); } catch (Exception e2) { Plugin.Log.LogError($"Its patches couldn't be taken out again: {e2}"); }
            }
        }

        static Type Need(Type t, string name) => t ?? throw new TypeLoadException(name + " wasn't found");

        static MethodInfo keep;

        /// <summary>At the start of Group: input = Keep(this, input).</summary>
        static IEnumerable<CodeInstruction> GroupTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            var codes = new List<CodeInstruction>(instructions);
            if (keep == null) { Off = "OFF: setting up went wrong (see the log)."; return codes; }
            codes.InsertRange(0, new[]
            {
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldarg_1),
                new CodeInstruction(OpCodes.Call, keep),
                new CodeInstruction(OpCodes.Starg_S, (byte)1),
            });
            return codes;
        }

        /// <summary>DawnLib's own moon list (MoonRegistrationHandler.MoonGroupAlgorithm only) without the moons LethalLevelLoader's
        /// filter would hide. Errors leave the list as it is.</summary>
        static IEnumerable<T> Keep<T>(object algorithm, IEnumerable<T> input) where T : class
        {
            if (Off != null || (!weather && !price) || input == null) return input;
            try
            {
                if (algorithm == null || !ReferenceEquals(algorithm, mainAlgorithm.GetValue(null))) return input;
                int credits = int.MaxValue;
                if (price)
                {
                    var terminal = UnityEngine.Object.FindObjectOfType<Terminal>();
                    if (terminal != null) credits = terminal.groupCredits;
                }
                var list = new List<T>();
                foreach (var m in input)
                {
                    if (m == null) { list.Add(m); continue; }
                    if (weather && levelOf.GetValue(m) is SelectableLevel level && level != null && level.currentWeather != LevelWeatherType.None) continue;
                    if (price && routeOf.GetValue(m) is TerminalNode route && route != null && route.itemCost > credits) continue;
                    list.Add(m);
                }
                return list;
            }
            catch (Exception e)
            {
                if (told++ < 5) Plugin.Log.LogError($"Filtering the moons went wrong, so the list is shown unfiltered: {e}");
                return input;
            }
        }

        static bool FilterPrefix(string userInput, ref string __result)
        {
            if (Off != null || userInput == null) return true;
            try
            {
                string word = userInput.Trim();
                bool isWeather = word.Equals("weather", StringComparison.OrdinalIgnoreCase), isPrice = word.Equals("price", StringComparison.OrdinalIgnoreCase);
                if (!isWeather && !isPrice) return true;
                if (isWeather) weather = true; else price = true;
                SetLethalLevelLoader(isWeather ? "Weather" : "Price");
                __result = (isWeather ? "Filtering for moons with no weather" : "Filtering for moons you can afford")
                    + " (type `filter none` or `filter reset` to remove all filters).\n\n";
                return false;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Taking \"filter {userInput}\" went wrong, so DawnLib handles it as a tag: {e}");
                return true;
            }
        }

        static void FilterPostfix(string userInput, ref string __result)
        {
            if (Off != null) return;
            try
            {
                string word = userInput?.Trim() ?? "";
                if (word.Equals("none", StringComparison.OrdinalIgnoreCase) || word.Equals("reset", StringComparison.OrdinalIgnoreCase))
                {
                    weather = price = false;
                    SetLethalLevelLoader("None");
                }
                else if (__result != null && __result.StartsWith(DawnValidTag, StringComparison.Ordinal))
                    __result = "Please enter a valid tag to filter for, or `weather` (moons with no weather) or `price` (moons you can afford)"
                        + " (type `filter none` or `filter reset` to remove all filters).\n\n";
            }
            catch (Exception e) { Plugin.Log.LogError($"After DawnLib's filter command: {e}"); }
        }

        static void SetLethalLevelLoader(string value)
        {
            if (lllFilterType == null) return;
            try { lllFilterType.SetValue(null, Enum.Parse(lllFilterEnum, value)); }
            catch (Exception e) { lllFilterType = null; Plugin.Log.LogError($"Setting LethalLevelLoader's filter went wrong; only DawnLib's page is filtered: {e}"); }
        }
    }
}
