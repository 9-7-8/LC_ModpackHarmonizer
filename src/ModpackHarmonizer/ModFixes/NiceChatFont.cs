using System;
using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>NiceChat 1.2.7 (taffyko). Queue "D35 night findings" (2026-12-23 play night): a NullReferenceException in
    /// PlayerControllerB.Update, 20 times, blamed on NiceChat. The stack (host log): NiceChat's Player_Update postfix sets its chat's
    /// ScrollRect.verticalNormalizedPosition, which calls Canvas.ForceUpdateCanvases, which rebuilds every TextMeshPro waiting for a
    /// rebuild; one of them (a world-space TextMeshPro of some other mod) has no font asset, and TMP throws in MaterialReference's
    /// constructor. NiceChat only happens to be the one that asked for the rebuild, but its exception escapes PlayerControllerB.Update,
    /// so the postfixes after it on Update don't run that frame.
    /// The fix: a finalizer on NiceChat's Player_Update. Only for that exception (a NullReferenceException thrown inside TextMeshPro),
    /// it gives every text with no font the game's default TMP font (or the chat's own font) and names each in the log once, so the
    /// text the other mod wanted shows and nothing throws again; the exception is not passed on. Any other exception is passed on as before.</summary>
    internal class NiceChatFont : ModFix
    {
        internal const string NiceChatGuid = "taffyko.NiceChat";
        internal override string Title => "NiceChat and texts with no font";
        internal override string Id => "nicechatfont";
        internal override string ModGuid => NiceChatGuid;
        internal override string ModName => "NiceChat";
        internal override string Description => "NiceChat makes the game redraw its texts when it scrolls the chat. If another mod has a 3D text with no font, that redraw threw an error from NiceChat every frame it happened (and the player update after it was skipped). With this on, such texts get the game's default font (named in the log) and the error stops.";
        internal override string MenuText => "NiceChat: when its chat scroll makes the game redraw a text with no font (another mod's), that text gets the game's default font instead of an error."
            + (given > 0 ? $" Fonts given this session: {given}." : "");

        static int given, told;

        protected override void Apply(Harmony harmony)
        {
            var patches = ModType("NiceChat.Patches");
            var update = AccessTools.DeclaredMethod(patches, "Player_Update") ?? throw new MissingMethodException(patches.FullName, "Player_Update");
            harmony.Patch(update, finalizer: new HarmonyMethod(typeof(NiceChatFont), nameof(Finalizer)));
            Log.LogInfo("Patched NiceChat's Player_Update: a text with no font gets the game's default font instead of an error.");
        }

        static Exception Finalizer(Exception __exception)
        {
            if (__exception == null || Fix.Off != null) return __exception;
            if (!(__exception is NullReferenceException) || (__exception.StackTrace ?? "").IndexOf("TMPro.", StringComparison.Ordinal) < 0) return __exception;
            try
            {
                GiveFonts();
                return null;
            }
            catch (Exception e)
            {
                Fix.Log.LogError($"Giving texts a font went wrong, so the part is off (NiceChat works as before): {e}");
                Fix.Off = "It's OFF, because something went wrong (see the log). NiceChat works as before.";
                return __exception;
            }
        }

        static void GiveFonts()
        {
            var font = TMP_Settings.defaultFontAsset;
            if (font == null) font = HUDManager.Instance?.chatText?.font;
            if (font == null) { if (told++ < 5) Fix.Log.LogWarning("A text has no font and there's no default font to give it: the error is hidden."); return; }
            foreach (var t in Resources.FindObjectsOfTypeAll<TMP_Text>().Where(t => t != null && t.font == null && t.gameObject.scene.IsValid()))
            {
                t.font = font;
                given++;
                if (told++ < 20) Fix.Log.LogWarning($"The text \"{PathOf(t.transform)}\" had no font (NiceChat's chat scroll redrew it and it threw): it now has {font.name}.");
            }
        }

        static string PathOf(Transform t)
        {
            string p = t.name;
            for (var up = t.parent; up != null; up = up.parent) p = up.name + "/" + p;
            return p;
        }

        static NiceChatFont Fix => (NiceChatFont)Array.Find(All, f => f is NiceChatFont);
    }

    /// <summary>men_stalker 3.1.2 (YaBoiDucki, plugin snickerbarYaboiDucki.menstalker_yaboiduckisnickerbar). Queue "D35 night findings"
    /// (2026-12-23): a NullReferenceException in Menstalker_ybdkSKB.DoAIInterval, 4 times. Code read (decompiled 3.1.2): in its roaming
    /// state, when the nearest player is crouching or walking within 14 m, it switches to stalking and then reads roamMap.inProgress
    /// without checking roamMap; roamMap is never set (its own StartSearch call is passed roamMap = null), so that line always throws
    /// (the switch to stalking has already happened by then). Its other use of roamMap checks for null first.
    /// The fix: a prefix on DoAIInterval that gives roamMap an empty search routine (not in progress) while it is null, so that check reads
    /// "not in progress", exactly as its null-checked twin does. Nothing else in the monster changes.</summary>
    internal class MenstalkerRoam : ModFix
    {
        internal const string MenstalkerGuid = "snickerbarYaboiDucki.menstalker_yaboiduckisnickerbar";
        internal override string Title => "Men stalker roaming";
        internal override string Id => "menstalkerroam";
        internal override string ModGuid => MenstalkerGuid;
        internal override string ModName => "men_stalker";
        internal override string Description => "The Men stalker threw an error each time it began stalking a crouching or walking player (it checked a search it never started). With this on, that check reads \"no search\" and the error stops; it stalks the same way.";
        internal override string MenuText => "men_stalker: no error when it starts stalking a crouching or walking player (it checked a search it never started).";

        static System.Reflection.FieldInfo roamMap;

        protected override void Apply(Harmony harmony)
        {
            var ai = ModType("Menstalker_ybdkSKB.Menstalker_ybdkSKB");
            roamMap = AccessTools.DeclaredField(ai, "roamMap") ?? throw new MissingFieldException(ai.FullName, "roamMap");
            if (roamMap.FieldType != typeof(AISearchRoutine)) throw new MissingFieldException(ai.FullName, "AISearchRoutine roamMap");
            var interval = AccessTools.DeclaredMethod(ai, "DoAIInterval", Type.EmptyTypes) ?? throw new MissingMethodException(ai.FullName, "DoAIInterval");
            harmony.Patch(interval, prefix: new HarmonyMethod(typeof(MenstalkerRoam), nameof(Prefix)));
            Log.LogInfo("Patched men_stalker's DoAIInterval: its roaming check no longer reads a search it never started.");
        }

        static void Prefix(object __instance)
        {
            try { if (__instance != null && roamMap.GetValue(__instance) == null) roamMap.SetValue(__instance, new AISearchRoutine()); }
            catch (Exception e) { Fix.Log.LogError($"Setting the Men stalker's search went wrong (it works as before): {e}"); }
        }

        static MenstalkerRoam Fix => (MenstalkerRoam)Array.Find(All, f => f is MenstalkerRoam);
    }

    /// <summary>SpectateEnemies 2.9.1 (AllToasters, plugin SpectateEnemy). Queue "D35 night findings" (2026-12-23): a NullReferenceException in
    /// SpectateEnemies.LateUpdate, 2 times (Outpost 31). IL read: offset 0x261 is its last statement, the zoom:
    /// spectateCameraPivot.GetComponentInChildren&lt;Camera&gt;().transform.localPosition = ...; there was no camera under the pivot that
    /// frame. Everything else in LateUpdate (the pivot's position, the name on screen, the raycast) has already run.
    /// The fix: a finalizer on LateUpdate that drops that one exception (a NullReferenceException while the local player's spectate pivot
    /// has no camera under it), so only the zoom is skipped that frame. Any other exception is passed on as before.</summary>
    internal class SpectateZoom : ModFix
    {
        internal override string Title => "SpectateEnemies zoom with no camera";
        internal override string Id => "spectatezoom";
        internal override string ModGuid => "SpectateEnemy";
        internal override string ModName => "SpectateEnemies";
        internal override string Description => "SpectateEnemies threw an error when the spectate camera wasn't under its pivot for a frame (it sets the zoom last, on that camera). With this on, the zoom is skipped that frame instead.";
        internal override string MenuText => "SpectateEnemies: the zoom is skipped for a frame when the spectate camera isn't there, instead of an error." + (hidden > 0 ? $" Skipped {hidden} time(s) this session." : "");

        static int hidden;

        protected override void Apply(Harmony harmony)
        {
            var spec = ModType("SpectateEnemy.SpectateEnemies");
            var late = AccessTools.DeclaredMethod(spec, "LateUpdate", Type.EmptyTypes) ?? throw new MissingMethodException(spec.FullName, "LateUpdate");
            harmony.Patch(late, finalizer: new HarmonyMethod(typeof(SpectateZoom), nameof(Finalizer)));
            Log.LogInfo("Patched SpectateEnemies' LateUpdate: no error when the spectate camera isn't under its pivot.");
        }

        static Exception Finalizer(Exception __exception)
        {
            if (!(__exception is NullReferenceException)) return __exception;
            try
            {
                var pivot = GameNetworkManager.Instance?.localPlayerController?.spectateCameraPivot;
                if (pivot == null || pivot.GetComponentInChildren<Camera>() != null) return __exception;
                if (hidden++ < 5) Fix.Log.LogInfo("SpectateEnemies: the spectate camera isn't under its pivot this frame, so its zoom is skipped.");
                return null;
            }
            catch { return __exception; }
        }

        static SpectateZoom Fix => (SpectateZoom)Array.Find(All, f => f is SpectateZoom);
    }
}
