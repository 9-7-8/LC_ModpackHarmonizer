using System.Collections.Generic;
using System.Linq;

namespace ModpackHarmonizer.Kills
{
    /// <summary>What's needed for the mods that are installed. Every part needs at least two of them: one mod alone is left as it is.</summary>
    internal class Plan
    {
        internal static Plan Current;

        internal List<string> Installed;
        /// <summary>Enhanced Monsters hides the dead enemy before other mods spawn items where it was.</summary>
        internal bool Void;
        /// <summary>SellBodies, and a mod that removes dead enemies before its body can spawn.</summary>
        internal bool Bodies;
        /// <summary>DeathAnimations, and a mod that removes or hides dead enemies before the animation ends.</summary>
        internal bool Animations;
        internal List<string> BodyRemovers = new List<string>(), AnimationRemovers = new List<string>();
        /// <summary>Menu lines, with the choices the installed mods can give. Empty if there's nothing to choose.</summary>
        internal List<Line> Lines = new List<Line>();

        internal class Line
        {
            internal RosterLine Roster;
            internal List<Choice> Choices = new List<Choice>();
            internal Choice Default => Choices[0];
        }

        internal class Choice
        {
            internal RosterChoice Roster;
            /// <summary>The installed mods that pay something this choice stops.</summary>
            internal List<RosterMod> Stops = new List<RosterMod>();
            internal bool Ready => Stops.All(m => m.Stop == "checked");
            internal string Text => Roster.Text + (Ready ? "" : " (not ready)");
        }

        /// <summary>0.1.36: Extermination Crew is installed (it says which mobs are traps) and a mod pays for kills: a trap's death pays nothing.</summary>
        internal bool Traps;

        internal bool Nothing => !Void && !Bodies && !Animations && Lines.Count == 0 && !Traps;

        internal static Plan Make()
        {
            var p = new Plan { Installed = Roster.InstalledMods.Select(m => m.Key).ToList() };
            bool Has(string key) => p.Installed.Contains(key);
            var mods = Roster.InstalledMods.ToList();

            p.Void = Has("EnhancedMonsters") && (Has("MobDrops") || Has("EnemyLoot") || Has("Huntdown") || Has("LGU"));
            p.BodyRemovers = new[] { "BodyRemover", "ECDA", "TheFluffECD" }.Where(Has).ToList();
            p.Bodies = Has("SellBodies") && p.BodyRemovers.Count > 0;
            p.AnimationRemovers = new[] { "BodyRemover", "ECDA", "TheFluffECD" }.Where(Has).ToList();
            p.Animations = Has("DeathAnimations") && p.AnimationRemovers.Count > 0;

            var givers = mods.Where(m => m.Gives != null).ToList();
            var items = givers.Where(m => m.Gives != "credits").ToList();
            var killers = mods.Where(m => m.Does.Contains("kills")).ToList();
            p.Traps = givers.Count > 0 && Rewards.TrapsKnown;
            foreach (var line in Roster.File.Lines)
            {
                var l = new Line { Roster = line };
                if (line.Id == "gives")
                {
                    // only if two kinds of item can stack on one kill
                    if (items.Select(m => m.Gives).Distinct().Count() < 2) continue;
                    l.Choices.Add(new Choice { Roster = line.Choices.First(c => c.Id == "all") });
                    foreach (var c in line.Choices.Where(c => c.Id != "all" && items.Any(m => m.Gives == c.Id)))
                        l.Choices.Add(new Choice { Roster = c, Stops = items.Where(m => m.Gives != c.Id).ToList() });
                }
                else if (line.Id == "pays")
                {
                    // only if something can kill without a player, and something pays for kills
                    if (killers.Count == 0 || givers.Count == 0) continue;
                    l.Choices.Add(new Choice { Roster = line.Choices.First(c => c.Id == "all") });
                    l.Choices.Add(new Choice { Roster = line.Choices.First(c => c.Id == "players"), Stops = givers });
                }
                if (l.Choices.Count > 1) p.Lines.Add(l);
            }
            return p;
        }

        internal Line LineFor(string id) => Lines.FirstOrDefault(l => l.Roster.Id == id);

        internal IEnumerable<string> Describe()
        {
            if (Void) yield return "items spawned in Enhanced Monsters' hiding place go back to where the enemy died";
            if (Bodies) yield return $"{string.Join(" and ", BodyRemovers)} wait for SellBodies' bodies";
            if (Animations) yield return $"{string.Join(" and ", AnimationRemovers)} wait for DeathAnimations' animations";
            foreach (var l in Lines) yield return $"menu line \"{l.Roster.Label}\" ({string.Join(" / ", l.Choices.Select(c => c.Text))})";
        }
    }
}
