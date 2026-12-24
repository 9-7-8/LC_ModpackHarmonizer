using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>No interior twice in a row (added 2026-12-23, 0.1.56). The owner's words: "make sure that we never get the same interior
    /// twice in a row if we have any modded interiors installed". Read in the decompiled LethalLevelLoader 1.7.13 and the game:
    /// - LethalLevelLoader's transpiler on RoundManager.GenerateNewLevelClientRpc swaps the game's GenerateNewFloor call for its own
    ///   DungeonLoader.SelectDungeon on moons that have an interior (spawnEnemiesAndScrap; the Company building has none and never gets
    ///   here). On the host that calls LethalLevelLoaderNetworkManager.GetRandomExtendedDungeonFlowServerRpc, which asks
    ///   DungeonManager.GetValidExtendedDungeonFlows(level) for the moon's eligible interiors (each with its weight, matched by its
    ///   LevelMatchingProperties; DawnLib hooks that matching for its own weights) and sends their flow names and weights to every
    ///   player (SetRandomExtendedDungeonFlowClientRpc). Each game then puts that list in the moon's dungeonFlowTypes and runs the game's
    ///   GenerateNewFloor, which picks one by weight with the shared level seed (LevelRandom), so every player gets the same interior.
    /// - The fix acts only where the host decides: a postfix on GetValidExtendedDungeonFlows, only while the host runs that server RPC,
    ///   takes the last interior out of the list when another one with a weight above 0 is left, so the pick is made from the others with
    ///   their own weights (the same odds as picking again until it differs). With no other choice the list is left alone. The changed
    ///   list goes to everyone, so all games still pick the same interior. Removing it (instead of a weight of 0) also holds against
    ///   DawnLib's GenerateNewFloor hook, which rewrites the weights of the entries in the list.
    /// - Only with a modded interior (LethalLevelLoader's PatchedContent.CustomExtendedDungeonFlows not empty).
    /// - The last interior: a postfix on RoundManager.GenerateNewFloor, on the host, keeps the flow's name in the save file
    ///   (ES3 key below), so it holds after a reload; each save file has its own.</summary>
    internal class InteriorRepeat : ModFix
    {
        internal const string LethalLevelLoaderGuid = "imabatby.lethallevelloader";
        const string SaveKey = "ModpackHarmonizer_LastInterior";
        internal override string Title => "No interior twice in a row";
        internal override string Id => "interiorrepeat";
        internal override string ModGuid => LethalLevelLoaderGuid;
        internal override string ModName => "LethalLevelLoader";
        internal override string Description => "With at least one modded interior installed (LethalLevelLoader), the host never picks the interior of the last landing again while the moon has another interior it can pick: the pick is made from the others, with their own weights. If it is the moon's only interior, it can come again. The last interior is kept in each save file. Everyone gets the same interior, as before. Does nothing without modded interiors, or at the Company.";
        internal override string MenuText => "No interior twice in a row: with modded interiors installed, the host leaves the last landing's interior out of the next pick when the moon has another one (weights unchanged otherwise). A moon with only one interior still gets it. Kept per save file; everyone gets the same interior.";

        static PropertyInfo customFlows, flowAsset, flowTitle;
        static FieldInfo entryFlow, entryRarity;
        static int picking;
        static readonly Dictionary<string, string> last = new Dictionary<string, string>();

        protected override void Apply(Harmony harmony)
        {
            var net = ModType("LethalLevelLoader.LethalLevelLoaderNetworkManager");
            var manager = ModType("LethalLevelLoader.DungeonManager");
            var content = ModType("LethalLevelLoader.PatchedContent");
            var flow = ModType("LethalLevelLoader.ExtendedDungeonFlow");
            var entry = ModType("LethalLevelLoader.ExtendedDungeonFlowWithRarity");
            customFlows = AccessTools.Property(content, "CustomExtendedDungeonFlows") ?? throw new MissingMemberException(content.FullName, "CustomExtendedDungeonFlows");
            flowAsset = AccessTools.Property(flow, "DungeonFlow") ?? throw new MissingMemberException(flow.FullName, "DungeonFlow");
            flowTitle = AccessTools.Property(flow, "DungeonName");
            entryFlow = AccessTools.Field(entry, "extendedDungeonFlow") ?? throw new MissingFieldException(entry.FullName, "extendedDungeonFlow");
            entryRarity = AccessTools.Field(entry, "rarity") ?? throw new MissingFieldException(entry.FullName, "rarity");
            var valid = Method(manager, "GetValidExtendedDungeonFlows");
            if (!typeof(IList).IsAssignableFrom(valid.ReturnType)) throw new MissingMethodException(manager.FullName, "GetValidExtendedDungeonFlows (returns " + valid.ReturnType + ")");
            harmony.Patch(Method(net, "GetRandomExtendedDungeonFlowServerRpc", Type.EmptyTypes),
                prefix: new HarmonyMethod(typeof(InteriorRepeat), nameof(PickPrefix)), finalizer: new HarmonyMethod(typeof(InteriorRepeat), nameof(PickFinalizer)));
            harmony.Patch(valid, postfix: new HarmonyMethod(typeof(InteriorRepeat), nameof(ValidPostfix)) { priority = Priority.Last });
            harmony.Patch(Method(typeof(RoundManager), "GenerateNewFloor", Type.EmptyTypes), postfix: new HarmonyMethod(typeof(InteriorRepeat), nameof(FloorPostfix)));
            Log.LogInfo("Patched LethalLevelLoader's interior pick (GetRandomExtendedDungeonFlowServerRpc, GetValidExtendedDungeonFlows) and RoundManager.GenerateNewFloor: the last interior is left out of the next pick when there's another.");
        }

        static void PickPrefix() => picking++;
        static Exception PickFinalizer(Exception __exception) { if (picking > 0) picking--; return __exception; }

        static string SaveFile => GameNetworkManager.Instance?.currentSaveFileName;

        static bool AtCompany(RoundManager round)
        {
            var level = round?.currentLevel ?? StartOfRound.Instance?.currentLevel;
            return level == null || !level.spawnEnemiesAndScrap || level.levelID == 3;
        }

        static string Last()
        {
            var file = SaveFile;
            if (string.IsNullOrEmpty(file)) return null;
            if (last.TryGetValue(file, out var name)) return name;
            try { name = ES3.KeyExists(SaveKey, file) ? ES3.Load<string>(SaveKey, file) : null; }
            catch (Exception e) { Fix.Log.LogWarning($"The last interior couldn't be read from {file}: {e.Message}"); name = null; }
            last[file] = name;
            return name;
        }

        static string FlowName(object entry) => (flowAsset.GetValue(entryFlow.GetValue(entry)) as UnityEngine.Object)?.name;

        static string Shown(object entry)
        {
            var flow = entryFlow.GetValue(entry);
            var title = flowTitle?.GetValue(flow) as string;
            return string.IsNullOrEmpty(title) ? (flowAsset.GetValue(flow) as UnityEngine.Object)?.name : title;
        }

        static void ValidPostfix(object __result)
        {
            if (picking <= 0 || Fix.Off != null) return;
            try
            {
                if (!Session.IsHost || !(__result is IList list) || list.Count < 2 || AtCompany(RoundManager.Instance)) return;
                if (!(customFlows.GetValue(null) is ICollection custom) || custom.Count == 0) return;
                var previous = Last();
                if (string.IsNullOrEmpty(previous)) return;
                int others = 0, same = 0;
                string title = previous;
                foreach (var entry in list)
                {
                    if (entry == null) continue;
                    if (FlowName(entry) == previous) { same++; title = Shown(entry) ?? previous; }
                    else if ((int)entryRarity.GetValue(entry) > 0) others++;
                }
                if (same == 0) return;
                if (others == 0) { Fix.Log.LogInfo($"The last interior, {title}, is the only one this moon can have, so it can come again."); return; }
                for (int i = list.Count - 1; i >= 0; i--)
                    if (list[i] != null && FlowName(list[i]) == previous) list.RemoveAt(i);
                Fix.Log.LogInfo($"The last interior was {title}: picking again from the other {others} this moon can have, with their own weights.");
            }
            catch (Exception e) { Fix.Log.LogError($"Leaving out the last interior went wrong; LethalLevelLoader picks as before: {e}"); }
        }

        static void FloorPostfix(RoundManager __instance)
        {
            if (Fix.Off != null) return;
            try
            {
                if (!Session.IsHost || AtCompany(__instance)) return;
                var name = (Traverse.Create(__instance).Field("dungeonGenerator").Field("Generator").Field("DungeonFlow").GetValue() as UnityEngine.Object)?.name;   // DunGen types, read by name (no reference to its DLL)
                var file = SaveFile;
                if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(file)) return;
                if (last.TryGetValue(file, out var had) && had == name) return;
                last[file] = name;
                ES3.Save(SaveKey, name, file);
            }
            catch (Exception e) { Fix.Log.LogError($"The interior of this landing couldn't be kept: {e}"); }
        }

        static InteriorRepeat Fix => (InteriorRepeat)Array.Find(All, f => f is InteriorRepeat);
    }
}
