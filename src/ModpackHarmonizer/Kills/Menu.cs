using System.Collections.Generic;
using System.Linq;
using InteractiveTerminalAPI.UI;
using InteractiveTerminalAPI.UI.Cursor;
using InteractiveTerminalAPI.UI.Screen;

namespace ModpackHarmonizer.Kills
{
    /// <summary>This part's page under "harmonize". It only shows what's being done and the host's choices: as in Kill Enemies
    /// Harmonizer, they're changed in LethalConfig (or the settings file), not at the terminal. It has no command of its own.</summary>
    internal class Menu : PartMenu
    {
        public override void Initialization() => Main();

        void Main()
        {
            var lines = new List<CursorElement> { CursorElement.Create("Leave", "", () => UnityEngine.Object.Destroy(InteractiveTerminalManager.Instance.gameObject)) };
            AddAllParts(lines);
            var menu = CursorMenu<CursorElement>.Create(0, '>', lines.ToArray());
            SwitchScreen(BoxedScreen.Create(Plugin.Title, new ITextElement[] { TextElement.Create(Text()), TextElement.Create(" "), menu }), menu, false);
        }

        static string Text()
        {
            if (Safety.Off != null) return Safety.Off;
            var plan = Plan.Current;
            if (plan == null) return "There's nothing to do. This part needs two or more mods that change what happens when an enemy dies.";
            var text = "Working: " + string.Join("; ", plan.Describe()) + ".";
            if (plan.Lines.Count == 0) return text;
            text += "\n\n" + string.Join("\n", plan.Lines.Select(l =>
            {
                string id = Settings.Choice(l.Roster.Id);
                return $"{l.Roster.Label}: {l.Choices.FirstOrDefault(c => c.Roster.Id == id)?.Roster.Text ?? id}";
            }));
            return text + $"\n\nThe host changes these in LethalConfig (or the settings file), in \"{Plugin.Section(Settings.Menu)}\". Guests follow the host.";
        }
    }
}
