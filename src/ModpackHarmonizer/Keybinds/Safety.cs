using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ModpackHarmonizer.Keybinds
{
    /// <summary>The keybind fixer. At the main menu (MenuManager.Start, every time), it reads:
    /// - the game's own keys: every keyboard and mouse binding of the game's input actions, as the player has set them (SpeedCheat, which
    ///   only acts with Sprint held, and SetFreeCamera, which does nothing in v81, are left out);
    /// - every InputUtils key (LcInputActions of every mod, the keyboard/mouse binding of each action);
    /// - every key setting in other mods' BepInEx configs (KeyCode, InputSystem Key, a KeyboardShortcut without modifiers, or a text setting named "...Key" holding one letter).
    /// The game's keys and the core mods' keys (setting "Core mods", in order) are fixed. Every other key, in the order this part first
    /// saw them (remembered in BepInEx/config/nine78.modpackharmonizer.keybinds.json; new ones after, in the order they are found: InputUtils keys in load order, then config keys), keeps its key
    /// if it's free, and otherwise moves to the free key nearest S, left hand first (her rule, queue 5cf). A key is only moved while it
    /// is at the mod's default (or at the key this part picked before): keys the player set are never touched, only reported. InputUtils
    /// keys move with a binding override (not saved by us; InputUtils saves it if the player saves their controls); config keys are set
    /// in the mod's config (so they stay). Mouse buttons are never moved (too few of them); their clashes are only reported.
    /// It runs again when InputUtils reloads a mod's controls (its controls menu), so a discarded rebind doesn't bring a clash back.</summary>
    internal static class Safety
    {
        internal static string Off;
        internal static bool Checked;
        internal static readonly List<string> Moved = new List<string>();
        internal static readonly List<string> Left = new List<string>();

        static readonly string StatePath = Path.Combine(Paths.ConfigPath, HarmonizerPlugin.Guid + ".keybinds.json");

        internal static void Setup(Harmony harmony)
        {
            try
            {
                var menuStart = AccessTools.Method(typeof(MenuManager), "Start") ?? throw new MissingMethodException("MenuManager.Start");
                harmony.Patch(menuStart, postfix: new HarmonyMethod(typeof(Safety), nameof(Run)));
                // some mods bind their key settings only when a game starts; check again then
                var roundStart = AccessTools.Method(typeof(StartOfRound), "Start");
                if (roundStart != null) harmony.Patch(roundStart, postfix: new HarmonyMethod(typeof(Safety), nameof(Run)));
                var lc = AccessTools.TypeByName("LethalCompanyInputUtils.Api.LcInputActions");
                var load = lc == null ? null : AccessTools.Method(lc, "Load");
                if (load != null) harmony.Patch(load, postfix: new HarmonyMethod(typeof(Safety), nameof(AfterInputUtilsLoad)));
                Plugin.Log.LogInfo("Patched MenuManager.Start, StartOfRound.Start" + (load != null ? " and InputUtils' LcInputActions.Load" : "") + ": clashing keys are moved at the main menu.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"The keybinds part couldn't be set up, so it's off. Keys are as the mods set them: {e}");
                Off = "It's OFF, because it couldn't be set up (see the log). Keys are as the mods set them.";
                try { harmony.UnpatchSelf(); } catch (Exception e2) { Plugin.Log.LogError($"Its patches couldn't be taken out again: {e2}"); }
            }
        }

        static bool running;
        static readonly HashSet<string> logged = new HashSet<string>();

        static void AfterInputUtilsLoad() { if (Checked && !running) Run(); }

        // ---------- keys ----------

        /// <summary>Keyboard positions (column, row) on a US layout, for the distance to S.</summary>
        static readonly Dictionary<string, (float x, float y)> Pos = new Dictionary<string, (float, float)>
        {
            ["backquote"] = (0, 0), ["1"] = (1, 0), ["2"] = (2, 0), ["3"] = (3, 0), ["4"] = (4, 0), ["5"] = (5, 0), ["6"] = (6, 0), ["7"] = (7, 0), ["8"] = (8, 0), ["9"] = (9, 0), ["0"] = (10, 0),
            ["q"] = (1.5f, 1), ["w"] = (2.5f, 1), ["e"] = (3.5f, 1), ["r"] = (4.5f, 1), ["t"] = (5.5f, 1), ["y"] = (6.5f, 1), ["u"] = (7.5f, 1), ["i"] = (8.5f, 1), ["o"] = (9.5f, 1), ["p"] = (10.5f, 1),
            ["a"] = (1.75f, 2), ["s"] = (2.75f, 2), ["d"] = (3.75f, 2), ["f"] = (4.75f, 2), ["g"] = (5.75f, 2), ["h"] = (6.75f, 2), ["j"] = (7.75f, 2), ["k"] = (8.75f, 2), ["l"] = (9.75f, 2),
            ["z"] = (2.25f, 3), ["x"] = (3.25f, 3), ["c"] = (4.25f, 3), ["v"] = (5.25f, 3), ["b"] = (6.25f, 3), ["n"] = (7.25f, 3), ["m"] = (8.25f, 3),
        };
        static readonly HashSet<string> LeftHand = new HashSet<string> { "backquote", "1", "2", "3", "4", "5", "q", "w", "e", "r", "t", "a", "s", "d", "f", "g", "z", "x", "c", "v", "b" };

        /// <summary>Where a moved key may go, best first: the left hand's keys by distance from S, then the rest by distance.</summary>
        static readonly List<string> Candidates = Pos.Keys
            .OrderBy(k => LeftHand.Contains(k) ? 0 : 1)
            .ThenBy(k => Dist(k))
            .Where(k => k != "s").ToList();

        static float Dist(string k) { var (x, y) = Pos[k]; var (sx, sy) = Pos["s"]; return (float)Math.Sqrt((x - sx) * (x - sx) + (y - sy) * (y - sy)); }

        /// <summary>"&lt;Keyboard&gt;/leftAlt" -> {"leftalt"}; "&lt;Keyboard&gt;/shift" -> both shifts; mouse -> "mouse:x". Null when not a key.</summary>
        internal static HashSet<string> Keys(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            string p = path.Trim().ToLowerInvariant();
            if (p.StartsWith("<keyboard>/")) p = p.Substring(11);
            else if (p.StartsWith("<mouse>/")) return new HashSet<string> { "mouse:" + p.Substring(8) };
            else return null;
            if (p == "shift") return new HashSet<string> { "leftshift", "rightshift" };
            if (p == "ctrl") return new HashSet<string> { "leftctrl", "rightctrl" };
            if (p == "alt") return new HashSet<string> { "leftalt", "rightalt" };
            if (p.Length == 0 || p.Contains("/")) return null;
            return new HashSet<string> { p };
        }

        static string Show(string key) => key.StartsWith("mouse:") ? key.Substring(6) + " mouse button" : key.Length == 1 ? key.ToUpperInvariant() : key;

        // ---------- what can hold a key ----------

        abstract class Slot
        {
            internal string Owner, OwnerName, Name, Id;
            internal HashSet<string> Key;
            internal abstract bool AtDefault(string ourPick);
            internal abstract bool Move(string key);
            internal string Label => $"{OwnerName}: {Name}";
        }

        class InputUtilsSlot : Slot
        {
            internal InputAction Action; internal int Index;
            internal override bool AtDefault(string ourPick)
            {
                var b = Action.bindings[Index];
                return string.IsNullOrEmpty(b.overridePath) || (ourPick != null && Keys(b.overridePath)?.SetEquals(new[] { ourPick }) == true);
            }
            internal override bool Move(string key) { Action.ApplyBindingOverride(Index, "<Keyboard>/" + key); return true; }
        }

        class ConfigSlot : Slot
        {
            internal ConfigEntryBase Entry;
            internal override bool AtDefault(string ourPick)
            {
                if (Equals(Entry.BoxedValue, Entry.DefaultValue)) return true;
                return ourPick != null && Key != null && Key.SetEquals(new[] { ourPick });
            }
            internal override bool Move(string key)
            {
                object v = ToValue(Entry.SettingType, key);
                if (v == null) return false;
                Entry.BoxedValue = v;
                return true;
            }
        }

        // config key values <-> key names
        static string FromKeyCode(KeyCode k)
        {
            if (k >= KeyCode.A && k <= KeyCode.Z) return k.ToString().ToLowerInvariant();
            if (k >= KeyCode.Alpha0 && k <= KeyCode.Alpha9) return ((int)(k - KeyCode.Alpha0)).ToString();
            switch (k)
            {
                case KeyCode.BackQuote: return "backquote";
                case KeyCode.LeftAlt: return "leftalt"; case KeyCode.RightAlt: return "rightalt";
                case KeyCode.LeftShift: return "leftshift"; case KeyCode.RightShift: return "rightshift";
                case KeyCode.LeftControl: return "leftctrl"; case KeyCode.RightControl: return "rightctrl";
                case KeyCode.Tab: return "tab"; case KeyCode.Space: return "space"; case KeyCode.Return: return "enter"; case KeyCode.Escape: return "escape";
                case KeyCode.CapsLock: return "capslock";
                case KeyCode.Mouse0: return "mouse:leftbutton"; case KeyCode.Mouse1: return "mouse:rightbutton"; case KeyCode.Mouse2: return "mouse:middlebutton";
            }
            if (k >= KeyCode.F1 && k <= KeyCode.F12) return "f" + (k - KeyCode.F1 + 1);
            return null;
        }

        static string FromKey(Key k)
        {
            if (k >= Key.A && k <= Key.Z) return k.ToString().ToLowerInvariant();
            if (k >= Key.Digit1 && k <= Key.Digit0) return k == Key.Digit0 ? "0" : ((int)(k - Key.Digit1) + 1).ToString();
            switch (k)
            {
                case Key.Backquote: return "backquote";
                case Key.LeftAlt: return "leftalt"; case Key.RightAlt: return "rightalt";
                case Key.LeftShift: return "leftshift"; case Key.RightShift: return "rightshift";
                case Key.LeftCtrl: return "leftctrl"; case Key.RightCtrl: return "rightctrl";
                case Key.Tab: return "tab"; case Key.Space: return "space"; case Key.Enter: return "enter"; case Key.Escape: return "escape";
                case Key.CapsLock: return "capslock";
            }
            if (k >= Key.F1 && k <= Key.F12) return "f" + (k - Key.F1 + 1);
            return null;
        }

        static object ToValue(Type t, string key)
        {
            if (t == typeof(KeyCode))
            {
                if (key.Length == 1 && char.IsLetter(key[0])) return Enum.Parse(typeof(KeyCode), key.ToUpperInvariant());
                if (key.Length == 1 && char.IsDigit(key[0])) return KeyCode.Alpha0 + (key[0] - '0');
                if (key == "backquote") return KeyCode.BackQuote;
                return null;
            }
            if (t == typeof(Key))
            {
                if (key.Length == 1 && char.IsLetter(key[0])) return Enum.Parse(typeof(Key), key.ToUpperInvariant());
                if (key.Length == 1 && char.IsDigit(key[0])) return key == "0" ? Key.Digit0 : Key.Digit1 + (key[0] - '1');
                if (key == "backquote") return Key.Backquote;
                return null;
            }
            // a text setting named like a key ("...Key") holding one letter, e.g. Company R&D's HeadlampKey = H: only letters, written back the same way
            if (t == typeof(string)) return key.Length == 1 && char.IsLetter(key[0]) ? key.ToUpperInvariant() : null;
            if (t == typeof(KeyboardShortcut))
            {
                var code = ToValue(typeof(KeyCode), key);
                return code == null ? null : (object)new KeyboardShortcut((KeyCode)code);
            }
            return null;
        }

        static string ConfigKey(ConfigEntryBase e)
        {
            object v = e.BoxedValue;
            switch (v)
            {
                case KeyCode k: return k == KeyCode.None ? null : FromKeyCode(k);
                case Key k: return k == Key.None ? null : FromKey(k);
                case KeyboardShortcut s: return s.Modifiers.Any() || s.MainKey == KeyCode.None ? null : FromKeyCode(s.MainKey);
                case string t:
                    t = t.Trim();
                    return e.Definition.Key.EndsWith("Key", StringComparison.OrdinalIgnoreCase) && t.Length == 1 && char.IsLetter(t[0]) && t[0] < 128 ? t.ToLowerInvariant() : null;
            }
            return null;
        }

        // ---------- reading everything ----------

        static readonly HashSet<string> IgnoredVanilla = new HashSet<string> { "SpeedCheat", "SetFreeCamera" };

        static Dictionary<string, string> VanillaKeys()
        {
            var keys = new Dictionary<string, string>();
            var assets = new List<InputActionAsset>();
            if (InputSystem.actions != null) assets.Add(InputSystem.actions);
            var settings = IngamePlayerSettings.Instance;
            var pa = settings != null && settings.playerInput != null ? settings.playerInput.actions : null;
            if (pa != null && !assets.Contains(pa)) assets.Add(pa);
            foreach (var asset in assets)
                foreach (var map in asset.actionMaps)
                    foreach (var action in map.actions)
                    {
                        if (IgnoredVanilla.Contains(action.name)) continue;
                        foreach (var b in action.bindings)
                        {
                            if (b.isComposite) continue;
                            var k = Keys(b.effectivePath);
                            if (k == null) continue;
                            foreach (var key in k) if (!keys.ContainsKey(key)) keys[key] = "the game: " + action.name;
                        }
                    }
            return keys;
        }

        static List<Slot> InputUtilsSlots()
        {
            var slots = new List<Slot>();
            var api = AccessTools.TypeByName("LethalCompanyInputUtils.LcInputActionApi");
            var list = api == null ? null : AccessTools.Property(api, "InputActions")?.GetValue(null) as System.Collections.IEnumerable;
            if (list == null) return slots;
            foreach (var la in list)
            {
                var t = la.GetType();
                var asset = AccessTools.Property(t, "Asset")?.GetValue(la) as InputActionAsset;
                var plugin = AccessTools.Property(t, "Plugin")?.GetValue(la) as BepInPlugin;
                if (asset == null || plugin == null) continue;
                foreach (var map in asset.actionMaps)
                    foreach (var action in map.actions)
                        for (int i = 0; i < action.bindings.Count; i++)
                        {
                            var b = action.bindings[i];
                            if (b.isComposite || b.isPartOfComposite) continue;
                            var k = Keys(b.effectivePath);
                            if (k == null) continue;
                            slots.Add(new InputUtilsSlot
                            {
                                Owner = plugin.GUID, OwnerName = plugin.Name, Name = OneLine(string.IsNullOrEmpty(b.name) ? action.name : b.name),
                                Id = $"inpututils|{plugin.GUID}|{map.name}|{action.name}|{i}", Key = k, Action = action, Index = i,
                            });
                        }
            }
            return slots;
        }

        static string OneLine(string s) => s.Replace("\r", "").Replace("\n", " ");

        static List<Slot> ConfigSlots()
        {
            var slots = new List<Slot>();
            foreach (var info in Chainloader.PluginInfos.Values)
            {
                // not Unity's == null: with HideManagerGameObject off the game destroys BepInEx's manager object, but the plugins and their configs live on
                if (ReferenceEquals(info?.Instance, null) || info.Metadata.GUID.StartsWith(HarmonizerPlugin.Guid)) continue;
                ConfigFile cfg;
                try { cfg = info.Instance.Config; } catch { continue; }
                foreach (var kv in cfg)
                {
                    var e = kv.Value;
                    if (e.SettingType != typeof(KeyCode) && e.SettingType != typeof(Key) && e.SettingType != typeof(KeyboardShortcut) && e.SettingType != typeof(string)) continue;
                    var key = ConfigKey(e);
                    if (key == null) continue;
                    slots.Add(new ConfigSlot
                    {
                        Owner = info.Metadata.GUID, OwnerName = info.Metadata.Name, Name = OneLine(kv.Key.Key),
                        Id = $"config|{info.Metadata.GUID}|{kv.Key.Section}|{kv.Key.Key}", Key = new HashSet<string> { key }, Entry = e,
                    });
                }
            }
            return slots;
        }

        // ---------- remembered order and picks ----------

        class State { public List<string> Seen = new List<string>(); public Dictionary<string, string> Picks = new Dictionary<string, string>(); }

        static State Load()
        {
            try { if (File.Exists(StatePath)) return JsonConvert.DeserializeObject<State>(File.ReadAllText(StatePath)) ?? new State(); }
            catch (Exception e) { Plugin.Log.LogWarning($"Couldn't read {StatePath}, starting a new one: {e.Message}"); }
            return new State();
        }

        static void Save(State s)
        {
            try { File.WriteAllText(StatePath, JsonConvert.SerializeObject(s, Formatting.Indented)); }
            catch (Exception e) { Plugin.Log.LogWarning($"Couldn't write {StatePath}: {e.Message}"); }
        }

        // ---------- the pass ----------

        internal static void Run()
        {
            if (running || Off != null) return;
            running = true;
            try
            {
                Moved.Clear(); Left.Clear();
                var state = Load();
                var core = Plugin.Core.Value.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
                var leftAlone = new HashSet<string>(Plugin.LeftAlone.Value.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0));
                var taken = VanillaKeys();   // key -> who has it
                var slots = InputUtilsSlots().Concat(ConfigSlots()).Where(s => !leftAlone.Contains(s.Owner)).ToList();

                foreach (var s in slots) if (!state.Seen.Contains(s.Id)) state.Seen.Add(s.Id);
                int Rank(Slot s) { int c = core.IndexOf(s.Owner); return c >= 0 ? c : int.MaxValue; }
                var ordered = slots.OrderBy(s => Rank(s) == int.MaxValue ? 1 : 0).ThenBy(Rank).ThenBy(s => state.Seen.IndexOf(s.Id)).ToList();

                foreach (var s in ordered)
                {
                    bool isCore = Rank(s) != int.MaxValue;
                    string clash = s.Key.Select(k => taken.TryGetValue(k, out var who) ? who : null).FirstOrDefault(w => w != null);
                    if (clash == null)
                    {
                        foreach (var k in s.Key) taken[k] = s.Label;
                        if (state.Picks.TryGetValue(s.Id, out var kept) && s.Key.SetEquals(new[] { kept }) && s is ConfigSlot) Moved.Add($"{s.Label}: on {Show(kept)} (moved there before)");
                        continue;
                    }
                    bool vanillaClash = clash.StartsWith("the game: ");
                    state.Picks.TryGetValue(s.Id, out var ourPick);
                    if (isCore && vanillaClash) { Left.Add($"{s.Label} ({Show(s.Key.First())}) shares a key with {clash}: a core mod, left as it is"); foreach (var k in s.Key) taken.TryAdd(k, s.Label); continue; }
                    if (s.Key.Any(k => k.StartsWith("mouse:"))) { Left.Add($"{s.Label} ({Show(s.Key.First())}) shares it with {clash}: mouse buttons aren't moved"); continue; }
                    if (!s.AtDefault(ourPick)) { Left.Add($"{s.Label} ({Show(s.Key.First())}) shares a key with {clash}, but it's a key you set, so it stays"); continue; }
                    string to = Candidates.FirstOrDefault(c => !taken.ContainsKey(c) && (s is InputUtilsSlot || ToValue(((ConfigSlot)s).Entry.SettingType, c) != null));
                    if (to == null) { Left.Add($"{s.Label}: no free key left to move it to"); continue; }
                    string from = Show(s.Key.First());
                    if (!s.Move(to)) { Left.Add($"{s.Label}: couldn't be moved"); continue; }
                    state.Picks[s.Id] = to;
                    s.Key = new HashSet<string> { to };
                    taken[to] = s.Label;
                    Moved.Add($"{s.Label}: {from} -> {Show(to)} ({from} is {clash})");
                    Plugin.Log.LogInfo($"Moved {s.Label} from {from} to {Show(to)}: {from} is {clash}.");
                }
                foreach (var l in Left) if (logged.Add(l)) Plugin.Log.LogInfo("Left as it is: " + l);
                Save(state);
                Checked = true;
            }
            catch (Exception e) { Plugin.Log.LogError($"The keybind check went wrong; keys are as they were: {e}"); }
            finally { running = false; }
        }
    }
}
