using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Late join on a modded moon (2026-12-18, live play: a guest joined while the ship was landed on 112 Aquatis, with
    /// LateLanding 1.0.5, LethalLevelLoader 1.7.13 and DawnLib 0.9.27). Two problems, in the decompiled code:
    /// 1. LethalLevelLoader registers the scenes from its moon bundles with Netcode by NAME only (LethalBundleManager.NetworkRegisterCustomScenes
    ///    -> NetworkScenePatcher.AddScenePath(sceneName); its GenerateScenesInBuild hook adds XXHash32(name) to HashToBuildIndex, and its
    ///    IL hook on NetworkSceneManager.SceneHashFromNameOrPath looks names up in scenePathToBuildIndex). A landing asks by name
    ///    (LoadScene(sceneName)), so it works. But when a client joins while a moon is loaded, NetworkSceneManager.SynchronizeNetworkObjects
    ///    asks for every loaded scene by its full PATH (Scene.path, "Assets/LethalCompany/Mods/sfDesat/AquatisPlanetScene.unity").
    ///    DawnLib's hook (DawnNetworkSceneManager.HashFromScene) only knows the scenes registered with it, so it falls through to Netcode's
    ///    own code, which LethalLevelLoader's lookup can't answer for a path: "Scene '...' couldn't be loaded because it has not been added
    ///    to the build settings scenes in build list." Every LethalLevelLoader moon from a bundle does this; DawnLib's own moons
    ///    (CustomMoonSceneInfo registers the full path) and the game's moons don't.
    /// 2. That exception leaves NetworkConnectionManager.HandleConnectionApproval after AddClient has run. ProcessPendingApprovals catches
    ///    it, logs it, and only removes approvals that finished, so next frame it tries again: AddClient throws "An item with the same key
    ///    has already been added" every frame, for good, and the joiner never gets in (RemovePendingClient already stopped its time-out).
    /// The fix: (1) a finalizer on SceneHashFromNameOrPath: only when it threw for a full scene path, it asks again with that scene's name,
    /// the way the landing asked, and uses that hash (the one every game already knows for the moon); if the name isn't known either, the
    /// error goes on as before. (2) A finalizer on HandleConnectionApproval: when letting a client in throws on the host, the error is
    /// logged once, the join counts as handled (so Netcode drops it from its list instead of retrying every frame), and right after
    /// ProcessPendingApprovals that client is disconnected, so they can try again and the error stops. The host's own approval is
    /// never touched.
    /// 3. (2026-12-19, a two-copy test on Aquatis) With the host fixed, the guest failed instead: LethalLevelLoader unloads every moon's scene
    ///    bundle after starting up and loads the current moon's again only once its NetworkBundleManager has spawned (Refresh /
    ///    RefreshLoadStatus), which is after Netcode has already asked for the moon's scene: "Scene 'AquatisPlanetScene' couldn't be loaded
    ///    because ... the AssetBundle has not been loaded". So OnClientBeginSync waits, before it takes anything off its list, until
    ///    LethalLevelLoader has loaded the bundles of the scenes about to be synced (60 s at most; then Netcode goes on as before).</summary>
    internal class LateJoinScene : ModFix
    {
        internal override string Title => "Late join on a modded moon";
        internal override string Id => "latejoinscene";
        internal override string ModGuid => null;
        internal override string ModName => "LethalLevelLoader and DawnLib moons";
        internal override string Description => "A player who joins while the ship is landed on a LethalLevelLoader moon (with a late-join mod such as LateLanding) made Netcode throw \"Scene ... couldn't be loaded because it has not been added to the build settings\", and then \"An item with the same key has already been added\" every frame: the joiner never got in. With this on, the moon's scene is found by its name, as when the ship landed, and the joiner's game loads the moon's file before the moon (LethalLevelLoader did that too late), so the joiner can get in; and if letting a player in still goes wrong, that join is dropped and the player disconnected once (they can join again) instead of the error every frame. Off: as before.";
        internal override string MenuText => "A player joining while the ship is landed on a modded moon gets the moon's scene by its name (as the landing did), and a join that still goes wrong is dropped once instead of failing every frame."
            + (Fix.found > 0 ? $" Scenes found by name this session: {Fix.found}." : "")
            + (Fix.dropped > 0 ? $" Joins dropped after an error: {Fix.dropped}." : "");

        protected override string NothingToDo()
            => Chainloader.PluginInfos.ContainsKey(MoonFilter.Plugin.DawnLibGuid) || Chainloader.PluginInfos.ContainsKey(Tokucade.Plugin.LethalLevelLoaderGuid)
                ? null : "Neither LethalLevelLoader nor DawnLib is installed, so there are no modded moon scenes and nothing to do.";

        long found, dropped;
        [ThreadStatic] static bool asking;
        static readonly HashSet<string> toldPaths = new HashSet<string>();
        static readonly List<ulong> toDrop = new List<ulong>();
        static int toldDrops;

        protected override void Apply(Harmony harmony)
        {
            var hash = AccessTools.DeclaredMethod(typeof(NetworkSceneManager), "SceneHashFromNameOrPath", new[] { typeof(string) })
                ?? throw new MissingMethodException("NetworkSceneManager", "SceneHashFromNameOrPath(string)");
            var manager = TypeFinder.Find("Unity.Netcode.NetworkConnectionManager")
                ?? throw new TypeLoadException("Unity.Netcode.NetworkConnectionManager wasn't found");
            var approve = AccessTools.DeclaredMethod(manager, "HandleConnectionApproval", new[] { typeof(ulong), typeof(NetworkManager.ConnectionApprovalResponse) })
                ?? throw new MissingMethodException("NetworkConnectionManager", "HandleConnectionApproval(ulong, ConnectionApprovalResponse)");
            var pending = AccessTools.DeclaredMethod(manager, "ProcessPendingApprovals", Type.EmptyTypes)
                ?? throw new MissingMethodException("NetworkConnectionManager", "ProcessPendingApprovals()");
            begin = AccessTools.DeclaredMethod(typeof(NetworkSceneManager), "OnClientBeginSync", new[] { typeof(uint) })
                ?? throw new MissingMethodException("NetworkSceneManager", "OnClientBeginSync(uint)");
            if (Chainloader.PluginInfos.ContainsKey(Tokucade.Plugin.LethalLevelLoaderGuid))
                harmony.Patch(begin, prefix: new HarmonyMethod(typeof(LateJoinScene), nameof(BeginSyncPrefix)));
            harmony.Patch(hash, finalizer: new HarmonyMethod(typeof(LateJoinScene), nameof(HashFinalizer)));
            harmony.Patch(approve, finalizer: new HarmonyMethod(typeof(LateJoinScene), nameof(ApprovalFinalizer)));
            harmony.Patch(pending, postfix: new HarmonyMethod(typeof(LateJoinScene), nameof(PendingPostfix)));
            Log.LogInfo("Patched NetworkSceneManager.SceneHashFromNameOrPath (a modded moon's scene asked for by its path is found by its name) and NetworkConnectionManager.HandleConnectionApproval / ProcessPendingApprovals (a join that throws is dropped once, not retried every frame), and NetworkSceneManager.OnClientBeginSync (a joining player's game loads the moon's file before the moon).");
        }

        /// <summary>The scene's name from a full scene path ("Assets/.../AquatisPlanetScene.unity" -> "AquatisPlanetScene"), as Netcode's own
        /// GetSceneNameFromPath cuts it; null when it isn't a path.</summary>
        static string NameFromPath(string path)
        {
            int slash = path.LastIndexOf("/", StringComparison.Ordinal) + 1;
            int dot = path.LastIndexOf(".", StringComparison.Ordinal);
            if (slash <= 0 || dot <= slash || !path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase)) return null;
            return path.Substring(slash, dot - slash);
        }

        static Exception HashFinalizer(Exception __exception, NetworkSceneManager __instance, string sceneNameOrPath, ref uint __result, MethodBase __originalMethod)
        {
            if (__exception == null || asking || Fix.Off != null || string.IsNullOrEmpty(sceneNameOrPath)) return __exception;
            string name = null;
            try
            {
                name = NameFromPath(sceneNameOrPath);
                if (name == null) return __exception;
                uint hash;
                asking = true;
                try { hash = (uint)__originalMethod.Invoke(__instance, new object[] { name }); }
                finally { asking = false; }
                __result = hash;
                Fix.found++;
                if (toldPaths.Add(sceneNameOrPath) && toldPaths.Count < 50)
                    Fix.Log.LogInfo($"Netcode asked for the scene \"{sceneNameOrPath}\" by its path (a player joining while it's loaded), but it was registered by its name only (LethalLevelLoader). Used the name's scene hash {hash}, the one the landing used.");
                return null;
            }
            catch (Exception e)
            {
                if (toldPaths.Add(sceneNameOrPath) && toldPaths.Count < 50)
                    Fix.Log.LogWarning($"The scene \"{sceneNameOrPath}\" isn't known by its name \"{name}\" either; Netcode's error goes on as before. ({(e is TargetInvocationException t && t.InnerException != null ? t.InnerException.Message : e.Message)})");
                return __exception;
            }
        }

        static MethodInfo begin;
        static readonly HashSet<uint> waiting = new HashSet<uint>(), gaveUp = new HashSet<uint>();

        /// <summary>A guest, before the next scene of the join is loaded. Nothing has been taken off Netcode's list yet, so it can simply
        /// run again later with the same id. False: not now (the coroutine runs it again).</summary>
        static bool BeginSyncPrefix(NetworkSceneManager __instance, uint sceneEventId)
        {
            if (Fix.Off != null) return true;
            try
            {
                var nm = NetworkManager.Singleton;
                if (nm == null || nm.IsServer || nm.SceneManager != __instance || gaveUp.Remove(sceneEventId)) return true;
                if (waiting.Contains(sceneEventId)) return false;
                var names = Unloaded(__instance, sceneEventId);
                if (names.Count == 0) return true;
                waiting.Add(sceneEventId);
                nm.StartCoroutine(LoadThenSync(nm, __instance, sceneEventId, names));
                return false;
            }
            catch (Exception e)
            {
                waiting.Remove(sceneEventId);
                Fix.Log.LogError($"Loading the moon's file before joining went wrong; the join goes on as before: {e}");
                return true;
            }
        }

        /// <summary>The scenes this join still has to load whose LethalLevelLoader bundle isn't loaded.</summary>
        static List<string> Unloaded(NetworkSceneManager scenes, uint id)
        {
            var names = new List<string>();
            var store = Traverse.Create(scenes).Field("SceneEventDataStore").GetValue() as System.Collections.IDictionary;
            if (store == null || !store.Contains(id)) return names;
            var hashes = Traverse.Create(store[id]).Field("ScenesToSynchronize").GetValue<Queue<uint>>();
            if (hashes == null) return names;
            foreach (var hash in hashes.ToArray())
            {
                string name;
                try { name = Traverse.Create(scenes).Method("SceneNameFromHash", new[] { typeof(uint) }, new object[] { hash }).GetValue<string>(); }
                catch (Exception) { continue; /* Netcode will say so itself when it gets there */ }
                if (string.IsNullOrEmpty(name)) continue;
                name = NameFromPath(name) ?? name;
                if (Bundles.Of(name).Count > 0 && !Bundles.Ready(name)) names.Add(name);
            }
            return names;
        }

        static System.Collections.IEnumerator LoadThenSync(NetworkManager nm, NetworkSceneManager scenes, uint id, List<string> names)
        {
            string what = string.Join(", ", names);
            Fix.Log.LogInfo($"Joining a landed ship: loading the moon's file first ({what}).");
            float start = Time.realtimeSinceStartup, ask = 0f;
            bool ready = false;
            while (!ready && Time.realtimeSinceStartup - start < 60f)
            {
                if (nm == null || !nm.IsListening || nm.ShutdownInProgress || nm.SceneManager != scenes) { waiting.Remove(id); yield break; }
                try
                {
                    ready = names.TrueForAll(Bundles.Ready);
                    if (!ready && Time.realtimeSinceStartup >= ask) { ask = Time.realtimeSinceStartup + 1f; names.ForEach(Bundles.Load); }
                }
                catch (Exception e) { Fix.Log.LogError($"Loading the moon's file before joining went wrong; the join goes on as before: {e}"); break; }
                if (!ready) yield return null;
            }
            waiting.Remove(id);
            if (nm == null || !nm.IsListening || nm.ShutdownInProgress || nm.SceneManager != scenes) yield break;
            if (ready) Fix.Log.LogInfo($"The moon's file is loaded after {Time.realtimeSinceStartup - start:0.0} s; the join goes on.");
            else { gaveUp.Add(id); Fix.Log.LogWarning($"The moon's file ({what}) wasn't loaded after {Time.realtimeSinceStartup - start:0} s; the join goes on as before."); }
            try { begin.Invoke(scenes, new object[] { id }); }
            catch (TargetInvocationException e) { Fix.Log.LogError($"Netcode's join went wrong after the moon's file was loaded: {e.InnerException}"); }
        }

        /// <summary>LethalLevelLoader's bundle groups, by reflection (it isn't a hard dependency).</summary>
        static class Bundles
        {
            static readonly Type loader = TypeFinder.Find("LethalLevelLoader.AssetBundles.AssetBundleLoader");

            internal static List<object> Of(string scene)
            {
                var found = new List<object>();
                var instance = loader == null ? null : Traverse.Create(loader).Property("Instance").GetValue() ?? Traverse.Create(loader).Field("Instance").GetValue();
                if (instance == null) return found;
                var t = Traverse.Create(instance);
                var groups = (t.Property("AssetBundleGroups").GetValue() ?? t.Field("AssetBundleGroups").GetValue()) as System.Collections.IEnumerable;
                if (groups == null) return found;
                foreach (var group in groups)
                    if (Traverse.Create(group).Method("GetSceneNames").GetValue() is IEnumerable<string> has)
                        foreach (var name in has) if (name == scene) { found.Add(group); break; }
                return found;
            }

            internal static bool Ready(string scene) => Of(scene).TrueForAll(g => Traverse.Create(g).Property("LoadedStatus").GetValue().ToString() == "Loaded");

            internal static void Load(string scene)
            {
                foreach (var g in Of(scene))
                    if (Traverse.Create(g).Property("LoadingStatus").GetValue().ToString() == "None") Traverse.Create(g).Method("TryLoadGroup").GetValue();
            }
        }

        static Exception ApprovalFinalizer(Exception __exception, ulong ownerClientId)
        {
            if (__exception == null || Fix.Off != null || ownerClientId == 0) return __exception;
            try
            {
                var nm = NetworkManager.Singleton;
                if (nm == null || !nm.IsServer) return __exception;
                Fix.dropped++;
                if (!toDrop.Contains(ownerClientId)) toDrop.Add(ownerClientId);
                if (toldDrops++ < 20)
                    Fix.Log.LogError($"Letting client {ownerClientId} join went wrong, so their join is dropped and they are disconnected (they can join again); without this, Netcode would retry it every frame and they would never get in: {__exception}");
                return null;
            }
            catch (Exception e)
            {
                Fix.Log.LogError($"Dropping a join that went wrong went wrong itself; Netcode's error goes on as before: {e}");
                return __exception;
            }
        }

        /// <summary>After ProcessPendingApprovals (it has taken the dropped joins off its list): disconnects them. Not done in the finalizer,
        /// which runs while Netcode is still going through that list.</summary>
        static void PendingPostfix(object __instance)
        {
            if (toDrop.Count == 0) return;
            var ids = toDrop.ToArray();
            toDrop.Clear();
            var nm = NetworkManager.Singleton;
            foreach (var id in ids)
            {
                try
                {
                    if (nm == null || !nm.IsServer || nm.ShutdownInProgress) return;
                    // Netcode's own disconnect takes the half-added client out again (OnClientDisconnectFromServer: ConnectedClients,
                    // ConnectedClientsList, ConnectedClientIds, the transport and the pending list), so no half-added client stays behind
                    nm.DisconnectClient(id, "The host couldn't let you in this time. Please try joining again.");
                    Fix.Log.LogInfo($"Client {id} disconnected after their join went wrong.");
                }
                catch (Exception e) { Fix.Log.LogError($"Disconnecting client {id} after their join went wrong didn't work: {e}"); }
                try { ClearLeftovers(__instance, id); }
                catch (Exception e) { Fix.Log.LogError($"Clearing what was left of client {id}'s join didn't work: {e}"); }
            }
        }

        /// <summary>In case the disconnect didn't (or couldn't) clear them: takes the dropped client out of Netcode's approval list and
        /// connected lists, so a "same key" AddClient can't happen again for that id.</summary>
        static void ClearLeftovers(object manager, ulong id)
        {
            if (manager == null) return;
            var t = Traverse.Create(manager);
            bool cleared = false;
            var approve = t.Field("ClientsToApprove").GetValue() as System.Collections.IDictionary;
            if (approve != null && approve.Contains(id)) { approve.Remove(id); cleared = true; }
            var clients = t.Field("ConnectedClients").GetValue<Dictionary<ulong, NetworkClient>>();
            if (clients != null && clients.TryGetValue(id, out var client))
            {
                t.Field("ConnectedClientsList").GetValue<List<NetworkClient>>()?.Remove(client);
                clients.Remove(id);
                cleared = true;
            }
            var idsList = t.Field("ConnectedClientIds").GetValue<List<ulong>>();
            if (idsList != null && idsList.Remove(id)) cleared = true;
            if (cleared) Fix.Log.LogWarning($"Client {id}'s half-finished join was still in Netcode's lists after the disconnect; taken out.");
        }

        static LateJoinScene Fix => (LateJoinScene)Array.Find(All, f => f is LateJoinScene);
    }
}
