using System;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>LethalPlaytime 1.3.6 and SmilingCritters 2.1.2 (Nuclear_Fox, both deprecated in 2024) on v81 (added 0.1.58, the owner's
    /// pick, 2026-12-24: "more fixes" in the harmonizer rather than a separate mod). Two halves, both behind this part's one setting:
    /// <list type="bullet">
    /// <item>Before they load, the preloader's v81 call fixer (CallFixer.cs, <c>CallFixer.PlaytimeSection</c>) loads fixed copies of the
    /// two DLLs: the old-signature calls (TargetClosestPlayer, PlayerIsTargetable, HasLineOfSightToPosition, DropAllHeldItems,
    /// ChooseFarthestNodeFromPosition), RPCs registered the v81 way, and Assembly.Location pointed at the original so their asset bundles
    /// are found. Their own files are never written to.</item>
    /// <item>Here, two run-time guards on Miss Delight: LethalPlaytime's door postfix (<c>DoorLockMissDelight.OnTriggerStay</c>) walks
    /// three parents up from the door and one up from the collider without a null check, so it throws on every physics frame for
    /// colliders or doors without that chain (modded doors); a prefix skips it when the chain isn't there (it can't be her then). And
    /// her light flicker (<c>MissDelightAI.fastFlickerLights</c>, from an animation event several times a second near you) is heavy on
    /// v81 (frame drops): a prefix lets it run at most once a second.</item>
    /// </list>
    /// No code of theirs is copied: the patches reach their types and methods by name. Does nothing without LethalPlaytime.</summary>
    internal class LethalPlaytime : ModFix
    {
        internal const string PlaytimeGuid = "Nuclear_Fox.LethalPlaytime";
        internal override string Title => "LethalPlaytime v81 fixes";
        internal override string Id => "lethalplaytime";
        internal override string ModGuid => PlaytimeGuid;
        internal override string ModName => "LethalPlaytime";
        internal override string Description => "LethalPlaytime 1.3.6 and SmilingCritters 2.1.2 (Nuclear_Fox) were made before v81: their monsters' AI calls game methods v81 changed (errors every frame) and their network messages use a format v81 no longer reads (grabs, jumpscares, animations, Boxy Boo's music box and Huggy's roar never reach other players). With this on, fixed copies of both load from BepInEx/cache (their own files aren't touched), Miss Delight's door check no longer throws on doors it can't use, and her light flicker runs at most once a second (it caused frame drops). Off: both load as they are.";
        internal override string MenuText => "LethalPlaytime and SmilingCritters load as v81-fixed copies (calls, network messages); Miss Delight's door check skips doors it can't use, and her light flicker runs at most once a second.";

        static float lastFlicker = -100f;
        const float FlickerGap = 1f;

        protected override void Apply(Harmony harmony)
        {
            var door = Method(ModType("LethalPlaytime.DoorLockMissDelight"), "OnTriggerStay");
            harmony.Patch(door, prefix: new HarmonyMethod(typeof(LethalPlaytime), nameof(DoorGuard)));
            var flicker = Method(ModType("LethalPlaytime.MissDelightAI"), "fastFlickerLights");
            harmony.Patch(flicker, prefix: new HarmonyMethod(typeof(LethalPlaytime), nameof(FlickerGate)));
            Log.LogInfo("Patched Miss Delight's door check and light flicker.");
        }

        // The patched method is LethalPlaytime's own static postfix (DoorLock __instance, Collider other), so its arguments by position.
        static bool DoorGuard(DoorLock __0, Collider __1)
        {
            try
            {
                if (Fix.Off != null) return true;
                if (__0 == null || __1 == null || __1.transform.parent == null) return false;
                var up = __0.transform.parent;
                return up != null && up.parent != null && up.parent.parent != null;
            }
            catch (Exception e) { Fix.Off = "It's OFF, because the door guard went wrong (see the log)."; Fix.Log.LogError(e); return true; }
        }

        static bool FlickerGate()
        {
            if (Fix.Off != null) return true;
            if (Time.time - lastFlicker < FlickerGap) return false;
            lastFlicker = Time.time;
            return true;
        }

        static LethalPlaytime Fix => (LethalPlaytime)Array.Find(All, f => f is LethalPlaytime);
    }
}
