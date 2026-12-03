using System.Collections.Generic;
using System.IO;
using System.Text;
using BepInEx;
using BepInEx.Configuration;

namespace ModpackHarmonizer
{
    /// <summary>The first time it runs (no settings file of its own yet), it copies every value from the older harmonizers'
    /// settings files (BepInEx/config/&lt;old GUID&gt;.cfg) to the same setting in its own file, under the part's section. The
    /// settings and their values are the same as before; only the section names start with the part's title. The old files are
    /// only read, never changed or deleted.</summary>
    internal static class Migration
    {
        /// <summary>Settings whose values aren't written in the log.</summary>
        static readonly HashSet<string> Secret = new HashSet<string> { "Terminal/Pin" };

        internal static void Run(ConfigFile config, IEnumerable<Part> parts)
        {
            if (File.Exists(config.ConfigFilePath)) return; // not the first run
            var text = new StringBuilder("## Settings file was created by " + HarmonizerPlugin.Name + " " + HarmonizerPlugin.Version
                + ", with the values copied from the older harmonizers' settings files.\n\n");
            int copied = 0;
            foreach (var part in parts)
            {
                if (part.OldGuid == null) continue;   // a new part: nothing to copy
                string old = Path.Combine(Paths.ConfigPath, part.OldGuid + ".cfg");
                if (!File.Exists(old)) continue;
                int before = copied;
                string section = null;
                foreach (string raw in File.ReadAllLines(old))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    if (line.StartsWith("[") && line.EndsWith("]"))
                    {
                        section = line.Substring(1, line.Length - 2).Trim();
                        text.Append("\n[").Append(part.Section(section)).Append("]\n\n");
                        continue;
                    }
                    int eq = line.IndexOf('=');
                    if (section == null || eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim(), value = line.Substring(eq + 1).Trim();
                    text.Append(key).Append(" = ").Append(value).Append('\n');
                    copied++;
                    HarmonizerPlugin.Log.LogInfo($"Copied from {Path.GetFileName(old)}: [{section}] {key} = "
                        + (Secret.Contains(section + "/" + key) ? "(not shown)" : value) + $"  ->  [{part.Section(section)}] {key}");
                }
                HarmonizerPlugin.Log.LogInfo($"Copied {copied - before} setting(s) of {part.OldName} to the \"{part.Title}\" part. {Path.GetFileName(old)} is kept as it was.");
            }
            if (copied == 0) return;
            Directory.CreateDirectory(Path.GetDirectoryName(config.ConfigFilePath));
            File.WriteAllText(config.ConfigFilePath, text.ToString());
            // the copied values wait in the file until each part binds its settings, and are used then
            config.Reload();
        }
    }
}
