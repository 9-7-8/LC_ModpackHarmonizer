// From our MirrorDecor v81 Patch 81.0.0 (GPL-3.0), unchanged.
using System.Collections.Generic;
using UnityEngine;

namespace ModpackHarmonizer.Mirror
{
    /// <summary>
    /// Replacement for MirrorDecor's <c>Plugin.Resize(RenderTexture renderTexture, int width, int height)</c>.
    /// The original calls <c>renderTexture.Release()</c> while the mirror camera still has the texture as its
    /// <c>Camera.targetTexture</c>, so Unity logs "Releasing render texture that is set as Camera.targetTexture!"
    /// each time MirrorDecor's LethalSettings slider initialises (every time the main menu is built).
    /// </summary>
    internal static class ResizeFix
    {
        // Reused between calls, so dragging the resolution slider doesn't allocate a new list each step.
        private static readonly List<Camera> Users = new List<Camera>();

        /// <summary>
        /// Harmony prefix. Parameter names match the original's. Always returns false: the original never runs.
        /// </summary>
        internal static bool Prefix(RenderTexture renderTexture, int width, int height)
        {
            // Same as the original: nothing to resize.
            if (renderTexture == null)
                return false;

            // Already this size (the usual case when the menu is rebuilt): nothing to release.
            if (renderTexture.width == width && renderTexture.height == height)
                return false;

            // Take the texture away from every camera drawing into it (including inactive ones and the mirror prefab's),
            // release and resize it, then give it back. Unity makes the texture again at the new size when it next renders.
            Users.Clear();
            foreach (var camera in Resources.FindObjectsOfTypeAll<Camera>())
            {
                if (camera != null && camera.targetTexture == renderTexture)
                {
                    Users.Add(camera);
                    camera.targetTexture = null;
                }
            }

            try
            {
                renderTexture.Release();
                renderTexture.width = width;
                renderTexture.height = height;
            }
            finally
            {
                foreach (var camera in Users)
                {
                    if (camera != null)
                        camera.targetTexture = renderTexture;
                }
                Users.Clear();
            }

            return false;
        }
    }
}
