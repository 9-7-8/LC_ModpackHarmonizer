using System;
using System.Reflection;
using System.Text.RegularExpressions;
using BepInEx.Configuration;
using HarmonyLib;

namespace ModpackHarmonizer.MoonPage
{
    /// <summary>The line (code read of Brutal Company Minus 0.13.22, BrutalCompanyMinus.Minus.WeatherTerminal). Its prefix on
    /// Terminal.TextPostProcess, when "Enable weather multipliers?" and "Enable terminal text?" are both on and the page has "Welcome to the
    /// exomoons catalogue", adds " (xValue, xAmount)" after each moon and "\nFormat: (xScrapValue, xScrapAmount)" after the header's
    /// "INFO.". A postfix on Terminal.TextPostProcess (last), only on that page and only when Brutal Company Minus' numbers are really in the
    /// text: takes out its Format line and puts <see cref="Line"/> on top. LethalLevelLoader builds the moons page text before
    /// TextPostProcess, so its page gets the line too. The numbers themselves are left as they are.</summary>
    internal static class Safety
    {
        internal static string Off;

        internal const string Line = "(xA, xB) by a moon: its weather today makes scrap worth A times as much, and B times as many pieces.";
        const string Header = "Welcome to the exomoons catalogue";
        const string BrutalFormat = "\nFormat: (xScrapValue, xScrapAmount)";
        const string ConfigType = "BrutalCompanyMinus.Configuration";
        static readonly Regex Numbers = new Regex(@"\(\s?x\d+\.\d\d, x\d+\.\d\d\)", RegexOptions.Compiled);

        static FieldInfo multipliersField, terminalTextField;
        static bool told;

        internal static void Setup(Harmony harmony)
        {
            try
            {
                var config = AccessTools.TypeByName(ConfigType) ?? throw new TypeLoadException(ConfigType + " (a Brutal Company Minus version this part doesn't know)");
                // Read the two settings when the page is drawn, not now: Brutal Company Minus binds them after its Awake, so at our
                // start-up they can still be null (MB-MHMid run 2026-12-05: the part turned itself off with BCM 0.13.22 for that).
                multipliersField = AccessTools.Field(config, "useWeatherMultipliers");
                terminalTextField = AccessTools.Field(config, "enableTerminalText");
                if (terminalTextField == null || multipliersField == null)
                    throw new MissingFieldException(ConfigType + ".useWeatherMultipliers / enableTerminalText (a Brutal Company Minus version this part doesn't know)");
                var method = AccessTools.Method(typeof(Terminal), "TextPostProcess") ?? throw new MissingMethodException("Terminal.TextPostProcess");
                harmony.Patch(method, postfix: new HarmonyMethod(typeof(Safety), nameof(Postfix)) { priority = Priority.Last });
                Plugin.Log.LogInfo("Patched Terminal.TextPostProcess: the moons page explains Brutal Company Minus' numbers in one line at the top.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"The moon page part couldn't be set up, so it's off. The moons page is as before: {e}");
                Off = "It's OFF, because it couldn't be set up (see the log). The moons page is as before.";
                try { harmony.UnpatchSelf(); } catch (Exception e2) { Plugin.Log.LogError($"Its patches couldn't be taken out again: {e2}"); }
            }
        }

        static void Postfix(ref string __result)
        {
            try
            {
                if (__result == null) return;
                // not bound yet (or another type): Brutal Company Minus adds nothing then either
                if (!(multipliersField.GetValue(null) is ConfigEntry<bool> multipliers) || !(terminalTextField.GetValue(null) is ConfigEntry<bool> terminalText)) return;
                if (!multipliers.Value || !terminalText.Value) return;
                int header = __result.IndexOf(Header, StringComparison.Ordinal);
                if (header < 0 || __result.Contains(Line) || !Numbers.IsMatch(__result)) return;
                string text = __result.Replace(BrutalFormat, "");
                __result = text.Insert(header, Line + "\n");
                if (!told) { told = true; Plugin.Log.LogInfo("Added the line about Brutal Company Minus' numbers to the moons page."); }
            }
            catch (Exception e) { Plugin.Log.LogError($"Adding the line to the moons page went wrong; the page is as Brutal Company Minus left it: {e}"); }
        }
    }
}
