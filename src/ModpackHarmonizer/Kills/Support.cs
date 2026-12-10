using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.Kills
{
    /// <summary>Warns about supported mods that use game code that's gone, and about mods we don't support that change enemy deaths:
    /// in the log and on this part's terminal page. Nothing shows on screen. Unsupported mods' patches and settings are never changed.</summary>
    internal static class Support
    {
        static readonly List<string> said = new List<string>();

        /// <summary>For this part's terminal page.</summary>
        internal static IEnumerable<string> Warnings => said;

        internal static void Warn(string text)
        {
            if (said.Contains(text)) return; // once each game
            said.Add(text);
            Plugin.Log.LogWarning(text);
        }

        /// <summary>Mods we've read that patch enemy deaths, but don't need anything from us.</summary>
        static readonly HashSet<string> Read = new HashSet<string>
        {
            "JS03.KeepEnemyPower", "nobutlerhornets.lc.eno.pm", "Ovchinikov.KillableEnemies.Main",
            "nine78.exterminationcrew", // drops vanilla scrap by tier, nothing unique: EnemyLoot keeps its drops (her 5gh rule)
        };

        static IEnumerable<MethodBase> DeathMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(EnemyAI), nameof(EnemyAI.KillEnemy));
            yield return AccessTools.DeclaredMethod(typeof(EnemyAI), nameof(EnemyAI.KillEnemyOnOwnerClient));
            yield return AccessTools.DeclaredMethod(typeof(EnemyAI), nameof(EnemyAI.KillEnemyServerRpc));
            foreach (var t in typeof(EnemyAI).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(EnemyAI))))
                // not AccessTools.DeclaredMethod: it logs a warning for every enemy that doesn't override KillEnemy
                foreach (var m in t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (m.Name == nameof(EnemyAI.KillEnemy)) yield return m;
        }

        /// <summary>Host only, as a lobby starts.</summary>
        internal static void CheckMods()
        {
            if (Safety.Off != null || !Settings.On) return;
            var plan = Plan.Current;
            Plugin.Log.LogInfo("Your kill mods are set to work together." + (plan.Lines.Count > 0 ? " To choose what a kill gives, see \"" + Settings.Menu + "\" in this mod's settings (LethalConfig)." : ""));

            var supported = new HashSet<Assembly>(Roster.InstalledMods.Select(m => Roster.Info(m).Instance.GetType().Assembly));
            var broken = new HashSet<string>();
            var unsupported = new HashSet<string>();
            // every patch of every supported mod, on any method
            foreach (var method in Harmony.GetAllPatchedMethods().ToList())
            {
                var info = Harmony.GetPatchInfo(method);
                if (info == null) continue;
                foreach (var patch in info.Prefixes.Concat(info.Postfixes).Concat(info.Transpilers).Concat(info.Finalizers))
                {
                    var asm = patch.PatchMethod?.DeclaringType?.Assembly;
                    if (asm != null && supported.Contains(asm) && Plugin.Health.Missing(patch.PatchMethod) != null)
                        broken.Add(OtherPlugins.Of(patch.PatchMethod)?.Metadata.Name ?? asm.GetName().Name);
                }
            }
            foreach (var method in DeathMethods())
            {
                var info = method == null ? null : Harmony.GetPatchInfo(method);
                if (info == null) continue;
                foreach (var patch in info.Prefixes.Concat(info.Postfixes).Concat(info.Transpilers))
                {
                    if (patch.owner.StartsWith(HarmonizerPlugin.Guid)) continue; // any part of this mod
                    var mod = OtherPlugins.Of(patch.PatchMethod);
                    if (mod == null || supported.Contains(mod.Instance.GetType().Assembly) || Read.Contains(mod.Metadata.GUID)) continue;
                    unsupported.Add(mod.Metadata.Name);
                }
            }
            if (broken.Count > 0)
                Warn($"These use game code that's gone, so some of what they do when an enemy dies may fail: {string.Join(", ", broken)}. See the log.");
            if (unsupported.Count > 0)
                Warn($"Not supported: {string.Join(", ", unsupported)}. They change what happens when an enemy dies, and might not work with your other kill mods. We haven't changed them.");
        }
    }
}
