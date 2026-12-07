using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>ItemSCPs 0.1.5 (ProjectSCP), SCP-498, the alarm clock (ItemSCPs.SCP.SCP498Behavior). Two minutes (its "Snooze Time")
    /// after it's snoozed, its Update starts the alarm: audioSource (the clip ExtraLoudAlarm, -1.3 dBFS for its loudest 0.4 s, louder
    /// than any vanilla sound) plus one "audio portal" source behind each entrance (the private audioSources dictionary, made in
    /// CreateAudioSources), all at volume 0, and CalculateVolumes raises them every second to the alarm's intensity, which reaches 1
    /// after "Time To Max Volume" (300 s). ItemSCPs has no setting to silence it. The user's words (2026-12-06): "one of the scps we
    /// picked up is an alarm clock constantly beeping and it's super annoying, see if there's a config way to mute it and if not,
    /// build one into mod harmonizer right now", then "harmonizer mute". The fix: a postfix on SCP498Behavior.Update mutes those sources
    /// (AudioSource.mute, which ItemSCPs never touches, so its own volume changes don't undo it). Nothing else changes: it is still
    /// scrap, its clock still shows, it can still be snoozed, and its other effects (shaking, drunkenness and small damage close to it
    /// at high intensity, the ship leaving early at full intensity) still run. Each player's game mutes its own copy.</summary>
    internal class Scp498 : ModFix
    {
        internal const string ItemScpsGuid = "ProjectSCP.ItemSCPs";
        internal override string Title => "SCP-498 mute";
        internal override string Id => "scp498";
        internal override string ModGuid => ItemScpsGuid;
        internal override string ModName => "ItemSCPs";
        internal override string Description => "ItemSCPs (ProjectSCP), SCP-498: the alarm clock rings two minutes after every snooze and gets louder for five minutes, louder than any vanilla sound, and ItemSCPs has no setting to silence it. With this on, its alarm makes no sound on your game. It is still scrap, can still be snoozed, and its other effects (shaking, damage close to it, the ship leaving early when it's at full intensity) are unchanged. Off: it rings as before.";
        internal override string MenuText => "SCP-498 (ItemSCPs): the alarm clock is silent. Still scrap, still snoozable; its other effects are unchanged.";

        static FieldInfo mainField, portalsField;
        static int told;

        protected override void Apply(Harmony harmony)
        {
            var type = ModType("ItemSCPs.SCP.SCP498Behavior");
            mainField = AccessTools.DeclaredField(type, "audioSource") ?? throw new MissingFieldException(type.FullName, "audioSource");
            portalsField = AccessTools.DeclaredField(type, "audioSources") ?? throw new MissingFieldException(type.FullName, "audioSources");
            if (mainField.FieldType != typeof(AudioSource)) throw new MissingFieldException(type.FullName, "AudioSource audioSource");
            if (!typeof(IDictionary).IsAssignableFrom(portalsField.FieldType)) throw new MissingFieldException(type.FullName, "a dictionary audioSources");
            var update = AccessTools.DeclaredMethod(type, "Update", Type.EmptyTypes) ?? throw new MissingMethodException(type.FullName, "Update");
            harmony.Patch(update, postfix: new HarmonyMethod(typeof(Scp498), nameof(UpdatePostfix)));
            Log.LogInfo("Patched SCP498Behavior.Update: SCP-498's alarm is muted.");
        }

        static void UpdatePostfix(object __instance)
        {
            try
            {
                if (Fix.Off != null || __instance == null) return;
                if (mainField.GetValue(__instance) is AudioSource main && main != null && !main.mute) { main.mute = true; if (told++ == 0) Fix.Log.LogInfo("SCP-498's alarm muted."); }
                if (portalsField.GetValue(__instance) is IDictionary portals)
                    foreach (var value in portals.Values)
                        if (value is AudioSource portal && portal != null && !portal.mute) portal.mute = true;
            }
            catch (Exception e)
            {
                Fix.Log.LogError($"Muting SCP-498 went wrong, so the part is off and it rings as before: {e}");
                Fix.Off = "It's OFF, because muting went wrong (see the log). SCP-498 rings as before.";
            }
        }

        static Scp498 Fix => (Scp498)Array.Find(All, f => f is Scp498);
    }
}
