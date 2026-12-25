using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace ModpackHarmonizer.Tweaks
{
    /// <summary>One supported mod's way of doing a line, if that mod is installed. Reads and changes only that mod's own
    /// settings and patches. The first time a mod's settings file is changed, a copy is kept.</summary>
    internal class Way
    {
        internal readonly RosterWay Spec;
        internal readonly RosterMod Mod;
        internal readonly PluginInfo Info;

        Way(RosterWay spec, RosterMod mod, PluginInfo info) { Spec = spec; Mod = mod; Info = info; }

        /// <summary>Null if the mod isn't installed and running, or something it needs is missing.</summary>
        internal static Way Find(Roster roster, RosterWay spec)
        {
            if (!roster.Mods.TryGetValue(spec.Mod, out var mod)) return null;
            if (!Chainloader.PluginInfos.TryGetValue(mod.Plugin, out var info) || info.Instance is null) return null;
            if (!string.IsNullOrEmpty(spec.Needs) && !Chainloader.PluginInfos.ContainsKey(spec.Needs)) return null;
            return new Way(spec, mod, info);
        }

        internal string Name => Mod.Name;

        ConfigEntryBase Entry(string at)
        {
            if (string.IsNullOrEmpty(at)) return null;
            var parts = at.Split('|');
            var def = new ConfigDefinition(parts[0], parts[1]);
            return Info.Instance.Config.ContainsKey(def) ? Info.Instance.Config[def] : null;
        }

        /// <summary>Whether this mod is doing it now (by its settings, or always for built-in code).</summary>
        internal bool IsOn
        {
            get
            {
                if (Spec.Builtin) return true;
                var onOff = Entry(Spec.Setting ?? Spec.Enable);
                if (onOff != null) return (bool)onOff.BoxedValue != Spec.Invert;
                var value = Entry(Spec.Value);
                return value != null && !Same(value.BoxedValue, Spec.OffValue);
            }
        }

        /// <summary>This mod's value, as text, or null.</summary>
        internal string ValueNow
        {
            get
            {
                if (!string.IsNullOrEmpty(Spec.InputAction)) { var a = Action(); if (a != null) return KeyOfPath(a.bindings.Count > 0 ? a.bindings[0].effectivePath : ""); }
                var e = Entry(Spec.Value);
                return e == null ? null : Convert.ToString(e.BoxedValue, System.Globalization.CultureInfo.InvariantCulture);
            }
        }

        /// <summary>Every setting this way needs exists. Built-in code needs none.</summary>
        internal bool Usable => Spec.Builtin || ((Spec.Setting == null || Entry(Spec.Setting) != null) && (Spec.Enable == null || Entry(Spec.Enable) != null)
            && (Spec.Value == null || Entry(Spec.Value) != null));

        static bool Same(object a, object b) => b != null && string.Equals(Convert.ToString(a, System.Globalization.CultureInfo.InvariantCulture),
            Convert.ToString(b, System.Globalization.CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase);

        /// <summary>Turns this mod's copy on (with the value) or off. Returns what still waits, or "" if it's done now.</summary>
        internal string Set(bool on, string value, bool save)
        {
            if (Spec.Builtin) return "";
            var waits = new List<string>();
            if (save) Backup.Keep(Info.Instance.Config);
            var onOff = Entry(Spec.Setting ?? Spec.Enable);
            if (onOff != null) Put(onOff, on != Spec.Invert, save);
            var holder = Entry(Spec.Value);
            if (holder != null)
            {
                if (on && value != null) Put(holder, value, save);
                else if (!on && Spec.Enable == null && Spec.OffValue != null) Put(holder, Spec.OffValue, save);
            }
            if (Spec.Patch.Count > 0) waits.Add(SetPatches(on));
            if (!string.IsNullOrEmpty(Spec.InputAction)) waits.Add(SetInputAction(on, value));
            if (!string.IsNullOrEmpty(Spec.Cache)) waits.Add(SetCache(on ? value : "None"));
            if (Spec.Patch.Count == 0 && string.IsNullOrEmpty(Spec.Cache))
                waits.Add(Spec.Reads == "live" ? "" : Spec.Reads == "join" ? "after you rejoin" : Spec.Reads == "lobby" ? "in the next lobby" : Spec.Reads == "start" ? "after a restart" : "maybe after a restart");
            return waits.FirstOrDefault(w => w != "") ?? "";
        }

        /// <summary>Settings changed for guests (from the host) are not saved to their files.</summary>
        static void Put(ConfigEntryBase e, object value, bool save)
        {
            object v = value is string s ? TomlTypeConverter.ConvertToValue(s, e.SettingType) : Convert.ChangeType(value, e.SettingType, System.Globalization.CultureInfo.InvariantCulture);
            if (Equals(e.BoxedValue, v)) return;
            var file = e.ConfigFile;
            bool was = file.SaveOnConfigSet;
            file.SaveOnConfigSet = save;
            try { e.BoxedValue = v; }
            finally { file.SaveOnConfigSet = was; }
        }

        // ---- NicheTweaks-style patch classes: patched or unpatched with the mod's own Harmony instance ----

        Harmony OwnHarmony()
        {
            var asm = Info.Instance.GetType().Assembly;
            foreach (var t in AccessTools.GetTypesFromAssembly(asm))
                foreach (var f in t.GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
                    if (f.FieldType == typeof(Harmony) && f.GetValue(null) is Harmony h) return h;
            return null;
        }

        string SetPatches(bool on)
        {
            var harmony = OwnHarmony();
            if (harmony == null) return "after a restart";
            var asm = Info.Instance.GetType().Assembly;
            foreach (var name in Spec.Patch)
            {
                var type = asm.GetType(name);
                if (type == null) { Plugin.Log.LogWarning($"{Name}: {name} wasn't found"); return "after a restart"; }
                bool patched = PatchedMethods(type, harmony.Id).Any();
                if (on && !patched) harmony.PatchAll(type);
                if (!on && patched)
                    foreach (var (original, patch) in PatchedMethods(type, harmony.Id).ToList()) harmony.Unpatch(original, patch);
            }
            return "";
        }

        static IEnumerable<(MethodBase, MethodInfo)> PatchedMethods(Type type, string owner)
        {
            foreach (var original in Harmony.GetAllPatchedMethods().ToList())
            {
                var info = Harmony.GetPatchInfo(original);
                if (info == null) continue;
                foreach (var p in info.Prefixes.Concat(info.Postfixes).Concat(info.Transpilers).Concat(info.Finalizers))
                    if (p.owner == owner && p.PatchMethod.DeclaringType == type) yield return (original, p.PatchMethod);
            }
        }

        // ---- InputUtils keys ----

        InputAction Action()
        {
            var parts = Spec.InputAction.Split('|');
            var type = Info.Instance.GetType().Assembly.GetType(parts[0]);
            var prop = type?.GetProperty("Instance", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            var instance = prop?.GetValue(null);
            if (instance == null) return null; // the mod only makes it at start when the hotkey is on
            var asset = AccessTools.Property(instance.GetType(), "Asset")?.GetValue(instance) as InputActionAsset;
            return asset?.FindAction(parts[1]);
        }

        string SetInputAction(bool on, string key)
        {
            var action = Action();
            if (action == null) return on ? "after a restart" : "";
            if (on && !string.IsNullOrEmpty(key) && key != "None")
            {
                string path = PathOfKey(key);
                if (path == null) return "can't use that key here";
                action.ApplyBindingOverride(0, path);
            }
            return "";
        }

        // ---- a cached key button (GeneralImprovements reads its keys once, when your player connects) ----

        string SetCache(string key)
        {
            int dot = Spec.Cache.LastIndexOf('.');
            var type = Info.Instance.GetType().Assembly.GetType(Spec.Cache.Substring(0, dot));
            var field = type?.GetField(Spec.Cache.Substring(dot + 1), BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (field == null) return "after you rejoin";
            field.SetValue(null, ButtonOf(key));
            return "";
        }

        static ButtonControl ButtonOf(string key)
        {
            if (string.IsNullOrEmpty(key) || key == "None") return null;
            if (key.StartsWith("Mouse"))
            {
                var mouse = Mouse.current;
                if (mouse == null) return null;
                switch (key)
                {
                    case "MouseLeft": return mouse.leftButton;
                    case "MouseRight": return mouse.rightButton;
                    case "MouseMiddle": return mouse.middleButton;
                    case "MouseBackButton": return mouse.backButton;
                    case "MouseForwardButton": return mouse.forwardButton;
                }
                return null;
            }
            return Enum.TryParse<Key>(key, out var k) && Keyboard.current != null ? Keyboard.current[k] : null;
        }

        static readonly Dictionary<string, string> mousePaths = new Dictionary<string, string>
        {
            ["MouseLeft"] = "leftButton",
            ["MouseRight"] = "rightButton",
            ["MouseMiddle"] = "middleButton",
            ["MouseBackButton"] = "backButton",
            ["MouseForwardButton"] = "forwardButton",
        };

        internal static string PathOfKey(string key)
        {
            if (mousePaths.TryGetValue(key, out var m)) return "<Mouse>/" + m;
            var button = ButtonOf(key);
            return button == null ? null : "<Keyboard>/" + button.name;
        }

        internal static string KeyOfPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return "None";
            foreach (var kv in mousePaths) if (path == "<Mouse>/" + kv.Value) return kv.Key;
            if (path.StartsWith("<Keyboard>/") && Keyboard.current != null)
            {
                var control = Keyboard.current.TryGetChildControl<KeyControl>(path.Substring("<Keyboard>/".Length));
                if (control != null) return control.keyCode.ToString();
            }
            return path;
        }
    }

    /// <summary>Keeps a copy of each settings file before the first change, in BepInEx/config/TweaksHarmonizer-backups.</summary>
    internal static class Backup
    {
        static readonly HashSet<string> done = new HashSet<string>();

        internal static void Keep(ConfigFile file)
        {
            string path = file.ConfigFilePath;
            if (!done.Add(path) || !File.Exists(path)) return;
            string dir = Path.Combine(Paths.ConfigPath, "TweaksHarmonizer-backups");
            string copy = Path.Combine(dir, Path.GetFileName(path));
            if (File.Exists(copy)) return; // the first copy is the one from before this mod
            Directory.CreateDirectory(dir);
            File.Copy(path, copy);
            Plugin.Log.LogInfo($"Kept a copy of {Path.GetFileName(path)} before changing it");
        }
    }
}
