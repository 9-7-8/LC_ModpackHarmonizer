using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;

namespace ModpackHarmonizer.Suits
{
    /// <summary>Which suit pack each More Suits suit comes from. More Suits keeps no record, so this looks the same way it does:
    /// every "moresuits" folder under BepInEx/plugins, each PNG a suit named after its file. A pack is the plugin folder the
    /// picture is in (the mod manager names it Author-Mod).</summary>
    internal static class Packs
    {
        /// <summary>Suit name (lower case) -> every pack that has a picture of that name.</summary>
        internal static readonly Dictionary<string, List<string>> ByName = new Dictionary<string, List<string>>();
        internal static readonly List<string> All = new List<string>();
        internal static int Pictures;
        static bool scanned;

        internal static void ScanOnce()
        {
            if (scanned) return;
            scanned = true;
            Safety.Try("looking through the suit packs", Scan);
        }

        static void Scan()
        {
            string root = Path.GetFullPath(Paths.PluginPath);
            foreach (var dir in Directory.GetDirectories(root, "moresuits", SearchOption.AllDirectories).OrderBy(d => d, StringComparer.Ordinal))
            {
                string pack = PackOf(root, dir);
                foreach (var png in Directory.GetFiles(dir, "*.png"))
                {
                    string name = Path.GetFileNameWithoutExtension(png).ToLowerInvariant();
                    if (name == "default") continue;
                    Pictures++;
                    if (!ByName.TryGetValue(name, out var list)) ByName[name] = list = new List<string>();
                    if (!list.Contains(pack)) list.Add(pack);
                    if (!All.Contains(pack)) All.Add(pack);
                }
            }
            foreach (var kv in Duplicates) Plugin.Log.LogWarning($"Two suit packs have a suit called \"{kv.Key}\" ({string.Join(", ", kv.Value)}). More Suits loads both under the same name, so which is which can differ between players. Rename or disable one (More Suits' \"Disabled Suit List\").");
            Plugin.Log.LogInfo($"{Pictures} suit pictures in {All.Count} pack(s): {string.Join(", ", All)}");
        }

        internal static IEnumerable<KeyValuePair<string, List<string>>> Duplicates => ByName.Where(kv => kv.Value.Count > 1);

        /// <summary>The first folder under plugins (the mod's own folder), or "plugins" for loose files.</summary>
        static string PackOf(string root, string dir)
        {
            string rel = dir.Substring(root.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            int cut = rel.IndexOfAny(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar });
            string first = cut < 0 ? rel : rel.Substring(0, cut);
            return first.Equals("moresuits", StringComparison.OrdinalIgnoreCase) ? "plugins" : first;
        }

        /// <summary>The pack a loaded suit comes from (More Suits may have put " suit" after its name), or null.</summary>
        internal static string Of(string suitName)
        {
            if (suitName == null) return null;
            string n = suitName.ToLowerInvariant();
            if (ByName.TryGetValue(n, out var l) || (n.EndsWith(" suit") && ByName.TryGetValue(n.Substring(0, n.Length - 5), out l))) return l[0];
            return null;
        }

        /// <summary>The host's PackOrder setting as a list.</summary>
        internal static List<string> Chosen => (Settings.PackOrder.Value ?? "").Split(',').Select(s => s.Trim()).Where(s => s != "").ToList();
    }
}
