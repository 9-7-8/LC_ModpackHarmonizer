namespace ModpackHarmonizer.Quota
{
    /// <summary>The quota page of the "harmonize" terminal menu: what it covers. Its settings are in the settings file and LethalConfig.</summary>
    internal class Menu : PartMenu
    {
        public override void Initialization()
        {
            var leave = Leave();
            if (Safety.Off != null) { Show(Plugin.Name, Safety.Off, WithAllParts(leave)); return; }
            var text = "MoneyForKills keeps the quota until the deadline (deprecated: the 0.1.20 additions were never tested in a game).";
            if (Safety.Covered.Length > 0) text += " " + Safety.Covered + " wait for the new quota that really starts, so the deadline still comes and nothing is given twice.";
            text += " " + (Carryover.Off ?? "Guests get the quota MoneyForKills carries over from the host.");
            text += " " + (CompanyDeadline.Off ?? "Leaving the Company never adds time, and a met quota's last day ends there.");
            Show(Plugin.Name, text, WithAllParts(leave));
        }
    }
}
