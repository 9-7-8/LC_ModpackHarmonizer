using System;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.Mirror
{
    /// <summary>Sets up the two fixes (from our MirrorDecor v81 Patch 81.0.0). If one can't be added, this part is off and MirrorDecor
    /// works as before.
    /// 1. MirrorDecor's mirror prefab (in its asset bundle) has a Camera whose targetTexture is the mirror's render texture, so the
    ///    texture stays "set as Camera.targetTexture" even when no mirror exists. Clear it on the prefab and let
    ///    <see cref="MirrorCameraTarget"/> give it only to live mirrors.
    /// 2. MirrorDecor.Plugin.Resize(RenderTexture, int, int) is replaced by <see cref="ResizeFix.Prefix"/>, which never releases
    ///    the texture while a camera still draws into it.</summary>
    internal static class Safety
    {
        internal static string Off;
        internal static int Detached;

        const string MirrorDecorPlugin = "MirrorDecor.Plugin";
        const string ResizeMethod = MirrorDecorPlugin + ":Resize";
        const string MirrorTexturePath = "Assets/Mirror/Materials/Mirror.renderTexture";

        internal static void Setup(Harmony harmony)
        {
            try
            {
                var resize = AccessTools.Method(ResizeMethod, new[] { typeof(RenderTexture), typeof(int), typeof(int) })
                    ?? throw new MissingMethodException(ResizeMethod + "(RenderTexture, int, int) (a MirrorDecor version this part doesn't know)");
                var bundle = AccessTools.Field(AccessTools.TypeByName(MirrorDecorPlugin), "Bundle")?.GetValue(null) as AssetBundle;
                if (bundle == null) throw new MissingFieldException(MirrorDecorPlugin + ".Bundle wasn't found or isn't loaded");
                var texture = bundle.LoadAsset<RenderTexture>(MirrorTexturePath);
                if (texture == null) throw new MissingFieldException(MirrorTexturePath + " isn't in MirrorDecor's bundle");

                harmony.Patch(resize, prefix: new HarmonyMethod(typeof(ResizeFix), nameof(ResizeFix.Prefix)));
                MirrorCameraTarget.MirrorTexture = texture;
                foreach (var prefab in bundle.LoadAllAssets<GameObject>())
                    foreach (var camera in prefab.GetComponentsInChildren<Camera>(true))
                    {
                        if (camera.targetTexture != texture) continue;
                        camera.targetTexture = null;
                        if (camera.GetComponent<MirrorCameraTarget>() == null) camera.gameObject.AddComponent<MirrorCameraTarget>();
                        Detached++;
                    }
                if (Detached == 0) Plugin.Log.LogWarning("No camera in MirrorDecor's prefabs uses the mirror texture; the mirror prefab wasn't changed.");
                else Plugin.Log.LogInfo($"Mirror prefab: {Detached} camera(s) now take the mirror texture only while a mirror is in the ship.");
                Plugin.Log.LogInfo($"Patched {ResizeMethod}: the mirror's render texture is no longer released while a camera uses it.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"The MirrorDecor part couldn't be set up, so it's off. MirrorDecor works as before: {e}");
                Off = "It's OFF, because it couldn't be set up (see the log). MirrorDecor works as before.";
                try { harmony.UnpatchSelf(); } catch (Exception e2) { Plugin.Log.LogError($"Its patches couldn't be taken out again: {e2}"); }
            }
        }
    }
}
