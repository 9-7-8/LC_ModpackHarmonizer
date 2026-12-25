using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BepInEx.Configuration;

namespace ModpackHarmonizer.Tweaks
{
    /// <summary>One thing two or more installed mods can do, with the value chosen for it and the mod that does it.</summary>
    internal class Line
    {
        internal const string Auto = "auto", Off = "off", On = "on";

        internal RosterLine Spec;
        internal List<Way> Ways;
        internal ConfigEntry<string> Value, By;
        /// <summary>What still waits after the last change ("after a restart"), or "".</summary>
        internal string Waits = "";
        /// <summary>Set from the host, for host lines on a guest's game. Not saved.</summary>
        internal string HostValue, HostBy;

        internal string Label => Spec.Label;
        internal Way Builtin => Ways.FirstOrDefault(w => w.Spec.Builtin);
        internal string ValueNow => HostValue ?? Value.Value;
        string ByNow => HostBy ?? By.Value;

        /// <summary>The mod that does it: built-in code first (it can't be turned off), then the one picked, then roster order.</summary>
        internal Way Runner => Builtin ?? Ways.FirstOrDefault(w => w.Spec.Mod == ByNow) ?? Ways[0];

        internal bool IsOn => Builtin != null || ValueNow != Off;

        internal string Shown
        {
            get
            {
                if (Builtin != null) return $"always on ({Builtin.Name} does it)";
                string v = ValueNow == Off ? "off" : Spec.HasValue ? ValueNow : "on";
                return ValueNow == Off ? v : $"{v} (by {Runner.Name})";
            }
        }

        /// <summary>The first time, take what the mods are doing now, so installing this changes as little as possible.</summary>
        internal void Seed()
        {
            if (Value.Value != "") return;
            var on = Ways.FirstOrDefault(w => w.IsOn);
            if (on == null) Value.Value = Off;
            else Value.Value = Spec.HasValue ? (on.ValueNow ?? On) : On;
            if (on != null && By.Value == Auto && Builtin == null) By.Value = on.Spec.Mod;
        }

        /// <summary>Makes every installed mod match: the runner does it, the others' copies are off.</summary>
        internal void Apply(bool save)
        {
            var waits = new List<string>();
            var runner = Runner;
            string value = Spec.HasValue && IsOn ? ValueNow : null;
            foreach (var way in Ways)
            {
                bool mine = way == runner && IsOn;
                // the same value is written to every mod that has it, so turning it on later needs no other change
                if (!mine && value != null && way.Spec.Value != null && way.Spec.Enable != null) way.Set(false, value, save);
                else waits.Add(way.Set(mine, mine ? value : null, save));
            }
            Waits = waits.FirstOrDefault(w => w != "") ?? "";
        }

        internal List<string> ValueChoices()
        {
            switch (Spec.Type)
            {
                case "key": return Keys.All;
                case "direction": return Spec.Choices.Where(c => c != "None").ToList();
                case "seconds": return new[] { 0.1f, 0.15f, 0.2f, 0.25f, 0.3f }.Where(v => v >= Spec.Min && v <= Spec.Max).Select(v => v.ToString(CultureInfo.InvariantCulture)).ToList();
                case "number": return new[] { 12, 16, 20, 24, 32, 48, 64, 100 }.Where(v => v >= Spec.Min && v <= Spec.Max).Select(v => v.ToString(CultureInfo.InvariantCulture)).ToList();
                default: return new List<string>();
            }
        }
    }

    internal static class Lines
    {
        internal static Roster Roster;
        internal static readonly List<Line> All = new List<Line>();
        static ConfigFile config;

        internal static void Load(ConfigFile c)
        {
            config = c;
            Roster = Roster.Current;
        }

        /// <summary>Every mod has loaded by the main menu, so the lines are found then. A line needs two or more installed mods.</summary>
        internal static void Find()
        {
            if (All.Count > 0 || Roster == null) return;
            foreach (var spec in Roster.Lines)
            {
                var ways = spec.Ways.Select(w => Way.Find(Roster, w)).Where(w => w != null).ToList();
                var broken = ways.Where(w => !w.Usable).ToList();
                foreach (var b in broken) Plugin.Log.LogWarning($"{b.Name} is installed, but a setting for \"{spec.Label}\" wasn't found. It's left alone (new version?).");
                ways = ways.Except(broken).ToList();
                if (ways.Count < 2) continue;
                var line = new Line
                {
                    Spec = spec,
                    Ways = ways,
                    Value = config.Bind(Plugin.Section("Lines"), spec.Id, "", $"{spec.Label}. Set at the terminal (\"{Menu.Command}\"). off, on, or the value. Empty = take it from the mods the first time."),
                    By = config.Bind(Plugin.Section("Lines"), spec.Id + " by", Line.Auto, "Which mod does it: " + string.Join(", ", ways.Select(w => w.Spec.Mod + " = " + w.Name)) + ", or auto."),
                };
                All.Add(line);
                // changed in LethalConfig (or the file) rather than at the terminal: do the same as the terminal does
                EventHandler changed = (_, __) => Safety.Try("changing " + spec.Id, () =>
                {
                    line.Apply(true);
                    if (spec.ForHost && Session.IsHost) Net.SendHostLines();
                });
                line.Value.SettingChanged += changed;
                line.By.SettingChanged += changed;
            }
            Plugin.Log.LogInfo($"{All.Count} things are done by more than one installed mod: " + string.Join(", ", All.Select(l => l.Spec.Id)));
        }

        internal static void ApplyAll(bool save)
        {
            foreach (var line in All) Safety.Try("setting " + line.Spec.Id, () => { line.Seed(); line.Apply(save && line.HostValue == null); });
        }

        internal static Line Get(string id) => All.FirstOrDefault(l => l.Spec.Id == id);
    }

    internal static class Keys
    {
        /// <summary>The same keys GeneralImprovements accepts, so every mod can take them.</summary>
        internal static readonly List<string> All = ("Space Enter Tab Backquote Quote Semicolon Comma Period Slash Backslash LeftBracket RightBracket Minus Equals "
            + "A B C D E F G H I J K L M N O P Q R S T U V W X Y Z Digit1 Digit2 Digit3 Digit4 Digit5 Digit6 Digit7 Digit8 Digit9 Digit0 "
            + "LeftShift RightShift LeftAlt AltGr LeftCtrl RightCtrl CapsLock LeftArrow RightArrow UpArrow DownArrow Backspace PageDown PageUp Home End Insert Delete "
            + "Numpad0 Numpad1 Numpad2 Numpad3 Numpad4 Numpad5 Numpad6 Numpad7 Numpad8 Numpad9 NumpadEnter NumpadPlus NumpadMinus "
            + "F1 F2 F3 F4 F5 F6 F7 F8 F9 F10 F11 F12 MouseMiddle MouseBackButton MouseForwardButton").Split(' ').ToList();
    }
}
