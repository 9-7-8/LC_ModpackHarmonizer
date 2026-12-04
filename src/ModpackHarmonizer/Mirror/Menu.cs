namespace ModpackHarmonizer.Mirror
{
    /// <summary>The MirrorDecor page of the "harmonize" terminal menu: what it covers. Its one setting is in the settings file and LethalConfig.</summary>
    internal class Menu : PartMenu
    {
        public override void Initialization()
        {
            var leave = Leave();
            if (Safety.Off != null) { Show(Plugin.Name, Safety.Off, WithAllParts(leave)); return; }
            Show(Plugin.Name, "MirrorDecor: only a mirror in the ship draws into the mirror's picture, and changing its resolution takes the picture off "
                + "the camera first, so it no longer logs \"Releasing render texture that is set as Camera.targetTexture!\".", WithAllParts(leave));
        }
    }
}
