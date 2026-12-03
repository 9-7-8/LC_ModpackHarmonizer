using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.Kills
{
    /// <summary>Tells the host what's being made to work together, warns about supported mods that use game code that's gone, and about
    /// mods we don't support that change enemy deaths. Unsupported mods' patches and settings are never changed.</summary>
    internal static class Support
    {
        static readonly List<string> said = new List<string>();
        static readonly Queue<(string text, bool warning)> toShow = new Queue<(string, bool)>();

        internal static void Warn(string text)
        {
            if (said.Contains(text)) return; // once each game
            said.Add(text);
            toShow.Enqueue((text, true));
            Plugin.Log.LogWarning(text);
        }

        static void Tell(string text)
        {
            if (said.Contains(text)) return;
            said.Add(text);
            toShow.Enqueue((text, false));
            Plugin.Log.LogInfo(text);
        }

        /// <summary>Shows messages on this player's screen, one at a time, once they're in the ship.</summary>
        internal static IEnumerator ShowMessages()
        {
            StartOfRound lobby = null;
            while (true)
            {
                yield return new WaitForSecondsRealtime(2f);
                var ship = StartOfRound.Instance;
                if (ship == null || ship.localPlayerController == null || HUDManager.Instance == null) continue;
                if (ship != lobby)
                {
                    lobby = ship;
                    yield return new WaitForSecondsRealtime(10f); // after the game's own opening messages
                    continue;
                }
                if (toShow.Count == 0 || ship.localPlayerController.isPlayerDead) continue;
                var (text, warning) = toShow.Dequeue();
                if (text.Length > 170) text = text.Substring(0, 167) + "...";
                HUDManager.Instance.DisplayTip(Plugin.Name, text, warning);
                yield return new WaitForSecondsRealtime(8f);
            }
        }

        /// <summary>Mods we've read that patch enemy deaths, but don't need anything from us.</summary>
        static readonly HashSet<string> Read = new HashSet<string>
        {
            "JS03.KeepEnemyPower", "nobutlerhornets.lc.eno.pm", "Ovchinikov.KillableEnemies.Main",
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

        static PluginInfo PluginOf(MethodInfo patch)
        {
            var asm = patch?.DeclaringType?.Assembly;
            return Chainloader.PluginInfos.Values.FirstOrDefault(p => !(p.Instance is null) && p.Instance.GetType().Assembly == asm);
        }

        /// <summary>Host only, as a lobby starts.</summary>
        internal static void CheckMods()
        {
            if (Safety.Off != null || !Settings.On) return;
            var plan = Plan.Current;
            Tell("Your kill mods are set to work together." + (plan.Lines.Count > 0 ? " To choose what a kill gives, see \"" + Settings.Menu + "\" in this mod's settings (LethalConfig)." : ""));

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
                        broken.Add(PluginOf(patch.PatchMethod)?.Metadata.Name ?? asm.GetName().Name);
                }
            }
            foreach (var method in DeathMethods())
            {
                var info = method == null ? null : Harmony.GetPatchInfo(method);
                if (info == null) continue;
                foreach (var patch in info.Prefixes.Concat(info.Postfixes).Concat(info.Transpilers))
                {
                    if (patch.owner.StartsWith(HarmonizerPlugin.Guid)) continue; // any part of this mod
                    var mod = PluginOf(patch.PatchMethod);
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
