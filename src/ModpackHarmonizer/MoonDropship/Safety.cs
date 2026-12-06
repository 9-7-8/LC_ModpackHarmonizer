using System;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.MoonDropship
{
    /// <summary>The fix. A postfix on ItemDropship.Start (it runs on every game, once per moon, before the dropship's first Update).
    /// v81's ItemDropship.Update starts with:
    ///   if (ropes[0].gameObject.activeInHierarchy) for each i: ropes[i].SetPosition(1, ..ropeDestinations[i].position)
    /// A moon scene saved before v55 has no ropes or ropeDestinations, so both are null and that line throws every frame. When the
    /// dropship's ropes are missing (null, empty, or a missing entry), this puts in one stand-in: a LineRenderer on an inactive child
    /// object, so ropes[0].gameObject.activeInHierarchy is false and the game skips the rope loop, as it does on a vanilla moon whose
    /// ropes are hidden. A missing rope destination gets the dropship's own transform (only ever read for an active rope). Ropes and
    /// destinations that are there are kept as they are.</summary>
    internal static class Safety
    {
        internal static string Off;
        internal static string Done;
        static int told;

        internal static void Setup(Harmony harmony)
        {
            try
            {
                var start = AccessTools.Method(typeof(ItemDropship), "Start") ?? throw new MissingMethodException("ItemDropship.Start");
                harmony.Patch(start, postfix: new HarmonyMethod(typeof(Safety), nameof(Postfix)));
                Plugin.Log.LogInfo("Patched ItemDropship.Start: a moon's dropship with no ropes gets a hidden stand-in.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"The older moons' dropship part couldn't be set up, so it's off: {e}");
                Off = "It's OFF, because it couldn't be set up (see the log). Older moons' dropships throw an error every frame as before.";
                try { harmony.UnpatchSelf(); } catch (Exception e2) { Plugin.Log.LogError($"Its patches couldn't be taken out again: {e2}"); }
            }
        }

        static void Postfix(ItemDropship __instance)
        {
            if (Off != null || __instance == null) return;
            try { Fill(__instance); }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Giving a dropship its stand-in rope went wrong, so this part is off now: {e}");
                Off = "It's OFF, because it went wrong (see the log). Older moons' dropships throw an error every frame as before.";
            }
        }

        static void Fill(ItemDropship ship)
        {
            var ropes = ship.ropes;
            int count = ropes == null || ropes.Length == 0 ? 1 : ropes.Length;
            bool changed = false;
            LineRenderer standIn = null;
            if (ropes == null || ropes.Length == 0) { ropes = new LineRenderer[1]; changed = true; }
            for (int i = 0; i < ropes.Length; i++)
            {
                // "== null" is meant here: a rope from an object that's gone counts as missing too
                if (ropes[i] != null) continue;
                ropes[i] = standIn ??= StandIn(ship);
                changed = true;
            }

            var ends = ship.ropeDestinations;
            if (ends == null || ends.Length < count)
            {
                var longer = new Transform[count];
                if (ends != null) Array.Copy(ends, longer, ends.Length);
                ends = longer;
                changed = true;
            }
            for (int i = 0; i < ends.Length; i++)
            {
                if (ends[i] != null) continue;
                ends[i] = ship.transform;
                changed = true;
            }

            if (!changed) return;
            ship.ropes = ropes;
            ship.ropeDestinations = ends;
            string moon = StartOfRound.Instance?.currentLevel?.PlanetName ?? ship.gameObject.scene.name;
            Done = $"Last fixed: the dropship on {moon}.";
            if (told++ < 20) Plugin.Log.LogInfo($"The dropship on {moon} had no ropes (a moon made before the Company Cruiser update); gave it a hidden stand-in, so it doesn't throw every frame.");
        }

        static LineRenderer StandIn(ItemDropship ship)
        {
            var holder = new GameObject("ModpackHarmonizer stand-in rope");
            holder.SetActive(false);   // before anything else: the game only moves ropes whose object is active
            holder.transform.SetParent(ship.transform, false);
            var line = holder.AddComponent<LineRenderer>();
            line.enabled = false;
            line.positionCount = 2;
            return line;
        }
    }
}
