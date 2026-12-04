// From our MirrorDecor v81 Patch 81.0.0 (GPL-3.0), unchanged.
using UnityEngine;

namespace ModpackHarmonizer.Mirror
{
    /// <summary>
    /// Added to the camera inside MirrorDecor's mirror prefab, whose own <c>targetTexture</c> is cleared at load.
    /// Only a live mirror (an instance in a scene, while enabled) draws into MirrorDecor's render texture; the prefab asset
    /// never holds it, and a mirror hands it back before it is disabled or destroyed (scene unload, going back to the menu).
    /// Holds no serialized data, so it clones cleanly with the prefab.
    /// </summary>
    internal sealed class MirrorCameraTarget : MonoBehaviour
    {
        /// <summary>MirrorDecor's render texture (<c>Assets/Mirror/Materials/Mirror.renderTexture</c>), set by <see cref="Safety"/> at load.</summary>
        internal static RenderTexture MirrorTexture;

        private Camera mirrorCamera;

        private void Awake()
        {
            mirrorCamera = GetComponent<Camera>();
        }

        private void OnEnable()
        {
            // The prefab asset has no valid scene: it must never hold the texture again.
            if (mirrorCamera != null && MirrorTexture != null && gameObject.scene.IsValid())
                mirrorCamera.targetTexture = MirrorTexture;
        }

        private void OnDisable() => Detach();

        private void OnDestroy() => Detach();

        private void Detach()
        {
            if (mirrorCamera != null && MirrorTexture != null && mirrorCamera.targetTexture == MirrorTexture)
                mirrorCamera.targetTexture = null;
        }
    }
}
