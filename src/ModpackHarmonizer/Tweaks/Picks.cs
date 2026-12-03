using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using Newtonsoft.Json;

namespace ModpackHarmonizer.Tweaks
{
    /// <summary>A choice between mods that can't both run and have no setting to turn their part off: the ones not picked
    /// have their game patches removed when the game starts. Changing a pick works after a restart.</summary>
    internal class RosterPick
    {
        [JsonProperty("id")] public string Id { get; set; }
        [JsonProperty("group")] public string Group { get; set; }
        [JsonProperty("label")] public string Label { get; set; }
        /// <summary>Shown only when every one of these plugins is installed...</summary>
        [JsonProperty("when")] public List<string> When { get; set; } = new List<string>();
        /// <summary>...and at least one of these (if any are listed).</summary>
        [JsonProperty("whenAny")] public List<string> WhenAny { get; set; } = new List<string>();
        [JsonProperty("default")] public string Default { get; set; }
        [JsonProperty("why")] public string Why { get; set; }
        [JsonProperty("options")] public List<RosterPickOption> Options { get; set; } = new List<RosterPickOption>();
    }

    internal class RosterPickOption
    {
        [JsonProperty("id")] public string Id { get; set; }
        [JsonProperty("label")] public string Label { get; set; }
        /// <summary>Offered only if this plugin is installed.</summary>
        [JsonProperty("needs")] public string Needs { get; set; }
        [JsonProperty("off")] public List<RosterOff> Off { get; set; } = new List<RosterOff>();
    }

    /// <summary>Patches to remove: every patch the Harmony id <see cref="Owner"/> put on the game, or only those on
    /// methods of the game type <see cref="Type"/>. <see cref="Hooks"/> names a static collection of MonoMod hooks
    /// ("Namespace.Class:Member") to dispose as well.</summary>
    internal class RosterOff
    {
        [JsonProperty("owner")] public string Owner { get; set; }
        [JsonProperty("type")] public string Type { get; set; }
        [JsonProperty("hooks")] public string Hooks { get; set; }
        [JsonProperty("mod")] public string Mod { get; set; }
    }

    internal static class Picks
    {
        internal class Pick
        {
            internal RosterPick Spec;
            internal ConfigEntry<string> Entry;
            internal List<RosterPickOption> Options;
            internal RosterPickOption Now => Options.FirstOrDefault(o => o.Id == Entry.Value) ?? Options.First(o => o.Id == Spec.Default);
            /// <summary>What was picked when the game started: that is what runs until a restart.</summary>
            internal string AtStart;
        }

        internal static readonly List<Pick> All = new List<Pick>();
        static bool applied;

        static bool Has(string guid) => Chainloader.PluginInfos.ContainsKey(guid);

        /// <summary>Binds a setting for each pick whose mods are installed (in Awake, so LethalConfig shows them).</summary>
        internal static void Bind(ConfigFile config, Roster roster)
        {
            foreach (var spec in roster.Picks)
            {
                if (!spec.When.All(Has) || (spec.WhenAny.Count > 0 && !spec.WhenAny.Any(Has))) continue;
                var options = spec.Options.Where(o => o.Needs == null || Has(o.Needs)).ToList();
                if (options.Count < 2 || !options.Any(o => o.Id == spec.Default)) continue;
                var text = spec.Label + ". Works after a restart. " + spec.Why + " Choices: " + string.Join("; ", options.Select(o => o.Id + " = " + o.Label));
                var entry = config.Bind(Plugin.Section("Picks"), spec.Id, spec.Default, new ConfigDescription(text, new AcceptableValueList<string>(options.Select(o => o.Id).ToArray())));
                All.Add(new Pick { Spec = spec, Entry = entry, Options = options, AtStart = entry.Value });
            }
        }

        /// <summary>Removes the patches of the mods not picked. Once, when the main menu first opens: every mod has
        /// patched the game by then and nobody is playing yet.</summary>
        internal static void ApplyOnce()
        {
            if (applied) return;
            applied = true;
            foreach (var pick in All)
                Safety.Try("pick " + pick.Spec.Id, () =>
                {
                    var now = pick.Now;
                    pick.AtStart = now.Id;
                    foreach (var off in now.Off)
                    {
                        int n = Unpatch(off);
                        Plugin.Log.LogInfo($"{pick.Spec.Label}: {now.Label}. Removed {n} game patch(es) of {off.Mod ?? off.Owner}" + (off.Type != null ? $" on {off.Type}" : "") + ".");
                    }
                });
        }

        static int Unpatch(RosterOff off)
        {
            var ours = new Harmony(Plugin.Guid);
            int n = 0;
            foreach (var original in Harmony.GetAllPatchedMethods().ToList())
            {
                if (off.Type != null && original.DeclaringType?.Name != off.Type) continue;
                var info = Harmony.GetPatchInfo(original);
                if (info == null || !info.Owners.Contains(off.Owner)) continue;
                ours.Unpatch(original, HarmonyPatchType.All, off.Owner);
                n++;
            }
            if (off.Hooks != null)
            {
                var parts = off.Hooks.Split(':');
                var type = AccessTools.TypeByName(parts[0]);
                var member = type == null ? null : (object)AccessTools.Property(type, parts[1]) ?? AccessTools.Field(type, parts[1]);
                var value = member is PropertyInfo p ? p.GetValue(null) : (member as FieldInfo)?.GetValue(null);
                if (value is IEnumerable hooks)
                    foreach (var hook in hooks.Cast<object>().ToList()) { (hook as IDisposable)?.Dispose(); n++; }
                else Plugin.Log.LogWarning($"Couldn't find {off.Hooks} to turn its hooks off.");
            }
            return n;
        }
    }
}
