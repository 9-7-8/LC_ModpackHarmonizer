namespace ModpackHarmonizer.OffMesh
{
    /// <summary>The off-navmesh part's page of the "harmonize" terminal menu: what it covers. Its one setting is in the settings file and LethalConfig.</summary>
    internal class Menu : PartMenu
    {
        public override void Initialization()
        {
            var leave = Leave();
            if (Safety.Off != null) { Show(Plugin.Name, Safety.Off, WithAllParts(leave)); return; }
            Show(Plugin.Name, "Any enemy that ends up off the walkable area while trying to walk somewhere is put back on the nearest walkable spot "
                + "(within 10 m), so it doesn't stand still and fill the log with \"Agent not on nav mesh\" errors. An enemy that asks for a path while it can't walk "
                + "gets \"no path\" straight away, without the \"CalculatePolygonPath\" error (SCP-939 asked on every player's game).", WithAllParts(leave));
        }
    }
}
