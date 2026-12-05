using System;
using System.Reflection;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Observer 2.1.0 (Reiko888): ObserversAI.PlayAtmosphereClientRpc plays its sound through spectreVoice, which is only set on
    /// the chaser that spawned the shared Observer object (in its spawn ClientRpc). The other chasers get activeObserver from it but not
    /// spectreVoice, so when one of them becomes master and plays the atmosphere, it throws a NullReferenceException on every client and the
    /// sound is lost. A prefix fills spectreVoice the way the spawner does (the AtmosphereAudioSourceIndex-th AudioSource under
    /// activeObserver) when it's missing; if there's no Observer object at all, the received call is skipped (nothing to play from).</summary>
    internal class Observer : ModFix
    {
        internal override string Title => "Observer";
        internal override string Id => "observer";
        internal override string ModGuid => "Reiko888.Observer";
        internal override string ModName => "Observer";
        internal override string Description => "Observer (Reiko888): when a chaser other than the one that spawned the Observer plays its atmosphere sound, the sound source is missing, so it throws an error and the sound is lost. This gives that chaser the Observer's sound source.";
        internal override string MenuText => "Observer: every chaser can play the Observer's atmosphere sound (only the first one had its sound source, the others threw an error).";

        static FieldInfo voice, observer, index;
        static readonly FieldInfo stage = AccessTools.Field(typeof(NetworkBehaviour), "__rpc_exec_stage");

        protected override void Apply(Harmony harmony)
        {
            var type = ModType("Observers.ObserversAI");
            voice = AccessTools.Field(type, "spectreVoice") ?? throw new MissingFieldException(type.FullName, "spectreVoice");
            observer = AccessTools.Field(type, "activeObserver") ?? throw new MissingFieldException(type.FullName, "activeObserver");
            index = AccessTools.Field(type, "AtmosphereAudioSourceIndex") ?? throw new MissingFieldException(type.FullName, "AtmosphereAudioSourceIndex");
            if (stage == null) throw new MissingFieldException("NetworkBehaviour", "__rpc_exec_stage");
            harmony.Patch(Method(type, "PlayAtmosphereClientRpc"), prefix: new HarmonyMethod(typeof(Observer), nameof(Prefix)));
            Log.LogInfo("Patched ObserversAI.PlayAtmosphereClientRpc: every chaser has the Observer's sound source.");
        }

        static bool Prefix(NetworkBehaviour __instance)
        {
            try
            {
                if (voice.GetValue(__instance) is UnityEngine.Object v && v != null) return true;
                var obj = observer.GetValue(__instance) as GameObject;
                if (obj != null)
                {
                    var sources = obj.GetComponentsInChildren(voice.FieldType);   // AudioSource
                    int i = (int)index.GetValue(__instance);
                    if (i >= 0 && i < sources.Length) { voice.SetValue(__instance, sources[i]); return true; }
                }
                // no sound source to play from: skip the received call (the host's send still goes out)
                if (Convert.ToInt32(stage.GetValue(__instance)) != 1) return true;   // 1 = Execute: the call arrived here
                stage.SetValue(__instance, Enum.ToObject(stage.FieldType, 0));        // what the method itself does before playing (back to Send)
                return false;
            }
            catch (Exception e) { HarmonizerPlugin.Log.LogError($"Observer's sound-source check went wrong; it runs as before: {e}"); return true; }
        }
    }
}
