using System;
using System.Collections.Generic;
using System.Linq;

namespace ModpackHarmonizer.OutsideHold
{
    /// <summary>Which monsters are held. Only outside monsters (fixed 2026-12-05 after the MB-MHSmall run held inside monsters a test plugin put outside):
    /// a monster the game marks as outside or daytime, or that any moon lists among its outside or daytime spawns. Inside monsters
    /// (Coil-head, Nutcracker, Hygrodere ...) are never touched, wherever a mod puts them. Of those, only the "dangerous" ones are held (her definition, 2026-12-04: "it actively pursues the player in some way AND can deal direct
    /// damage to the player"). Read from each monster's code (Claude's reading, by: claude, reviewed: no). Monsters not in the table: held
    /// unless the game marks them as daytime creatures (passive by design), because letting a dangerous one in early is the bug being
    /// fixed and holding a harmless one only delays it. "Also hold" and "Never hold" in the settings override the table.</summary>
    internal static class Danger
    {
        /// <summary>The earliest in-game hour at which vanilla's own outside spawning can bring a monster on the vanilla moons. From v81's
        /// RoundManager (decompiled): batches run when TimeOfDay.hour passes RoundManager.currentHour, which then goes up by
        /// hourTimeBetweenEnemySpawnBatches (2), so batches come at 7:00 (currentHour 2), 9:00 (4), 11:00 (6), ... (18 hours of 60 s from 6:00).
        /// SpawnEnemiesOutside spawns Clamp(Random((int)(c + d - 3), (int)(c + 3)), minOutsideEnemiesToSpawn, 20) monsters, c = the moon's
        /// outsideEnemySpawnChanceThroughDay at currentHour / 18, so one can come only once c >= -1. On the vanilla moons' curves (read in game
        /// 2026-12-04, test-logs/2026-12-04-night-MHSmall) that's first at currentHour 6 on Artifice (c = -0.35), i.e. 11:00; Assurance, Rend,
        /// Offense, Titan, Liquidation and Embrion 13:00; Vow, March, Adamance, Dine 15:00; Experimentation 19:00. An eclipse
        /// (EclipseWeather sets minOutsideEnemiesToSpawn) brings them from 7:00, so the hold doesn't apply then (Safety.Holding).</summary>
        internal const int VanillaHour = 11;

        /// <summary>Name (EnemyType.enemyName) → (dangerous, why). Kept in the README's part section too.</summary>
        internal static readonly Dictionary<string, (bool Hold, string Why)> Known = new Dictionary<string, (bool, string)>(StringComparer.OrdinalIgnoreCase)
        {
            // vanilla, outside and daytime
            ["ForestGiant"] = (true, "Forest Keeper: chases players it sees, grabs and eats them"),
            ["MouthDog"] = (true, "Eyeless Dog: hunts by sound, kills with a bite"),
            ["RadMech"] = (true, "Old Bird: hunts players, shoots, grabs and burns them"),
            ["Earth Leviathan"] = (true, "goes for the player it targets underground and kills them when it surfaces"),
            ["Bush Wolf"] = (true, "Kidnapper Fox: stalks a player, drags them off and bites them"),
            ["Feiopar"] = (true, "stalks players and attacks them"),
            ["Baboon hawk"] = (true, "groups go after players and hit them"),
            ["Manticoil"] = (false, "passive bird, flies off"),
            ["Docile Locust Bees"] = (false, "harmless swarm, scatters"),
            ["Red Locust Bees"] = (false, "only defends its hive; chases only whoever takes it"),
            // decided 2026-12-05 (Q15): hold the Giant Sapsucker and the Hoarding bug; not the Red Locust Bees, Puffer or Tulip Snake
            ["GiantKiwi"] = (true, "Giant Sapsucker: charges players near its nest and pecks them"),
            ["Hoarding bug"] = (true, "chases a player who takes its loot and bites them (held only where a moon lists it outside; decided 2026-12-05)"),
            ["Puffer"] = (false, "Spore Lizard: bites only when cornered, doesn't go after players"),
            ["Tulip Snake"] = (false, "carries players off; no direct damage (only a fall can hurt)"),
            ["Cadaver Growths"] = (false, "a plant: doesn't move after players"),
            // modded, read from their code
            ["SCP-323-1"] = (true, "ProjectSCP Wendigo: hunts players and attacks them"),
            ["SCP-427-1"] = (true, "ProjectSCP Flesh Beast: chases players and attacks them"),
            ["Nemo"] = (false, "Surfaced clownfish: gives effects, doesn't hurt"),
            ["Horse"] = (false, "Surfaced horse: wanders, a mount"),
            ["Duck"] = (false, "a companion"),
            ["VileVendingMachine"] = (false, "stands still"),
        };

        static string lastAlso, lastNever;
        static HashSet<string> also = new HashSet<string>(StringComparer.OrdinalIgnoreCase), never = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        static HashSet<string> Parse(string s) => new HashSet<string>((s ?? "").Split(',').Select(x => x.Trim()).Where(x => x.Length > 0), StringComparer.OrdinalIgnoreCase);

        internal static bool IsDangerous(EnemyType type) => HoldReason(type) != null;

        /// <summary>Why a monster is held (for the log), or null if it isn't. Read it after the monster's EnemyAI.Start has returned, never
        /// during it: DawnLib's hook on EnemyAI.Start (EnsureCorrectEnemyVariables) sets the type's isOutsideEnemy to true for the length of
        /// Start whenever the monster stands nearer an outside AI node, and sets it back afterwards. A Start postfix sees that borrowed flag;
        /// that's how the 2026-12-05 rerun held the Observer, an inside monster that a test plugin had spawned outside.</summary>
        internal static string HoldReason(EnemyType type)
        {
            if (type == null) return null;
            if (lastAlso != Plugin.AlsoHold.Value) { lastAlso = Plugin.AlsoHold.Value; also = Parse(lastAlso); }
            if (lastNever != Plugin.NeverHold.Value) { lastNever = Plugin.NeverHold.Value; never = Parse(lastNever); }
            string name = type.enemyName ?? type.name;
            if (never.Contains(name) || never.Contains(type.name)) return null;
            if (also.Contains(name) || also.Contains(type.name)) return "listed in Also hold";
            string outside = OutsideReason(type);
            if (outside == null) return null;
            if (Known.TryGetValue(name, out var k)) return k.Hold ? $"an outside monster ({outside}) that hunts and hurts players" : null;
            return type.isDaytimeEnemy ? null : $"an outside monster ({outside}), not a daytime one";
        }

        /// <summary>An outside monster: marked outside or daytime by its mod, or able to spawn from some moon's outside or daytime list
        /// (in it with a weight above 0). Moons' lists hold monsters with weight 0 that can't spawn there (SCP-4666 sits in every moon's
        /// outside list at 0), so a 0 weight doesn't count. Like <see cref="HoldReason"/>, read it after EnemyAI.Start
        /// has returned.</summary>
        internal static bool IsOutsideMonster(EnemyType type) => OutsideReason(type) != null;

        /// <summary>Why a monster counts as an outside one (for the log), or null if it doesn't.</summary>
        internal static string OutsideReason(EnemyType type)
        {
            if (type == null) return null;
            if (type.isOutsideEnemy) return "marked as an outside monster";
            if (type.isDaytimeEnemy) return "marked as a daytime monster";
            var levels = StartOfRound.Instance?.levels;
            if (levels == null) return null;
            foreach (var level in levels)
            {
                if (level == null) continue;
                int w = Weight(level.OutsideEnemies, type);
                if (w > 0) return $"in {level.PlanetName}'s outside spawns (weight {w})";
                w = Weight(level.DaytimeEnemies, type);
                if (w > 0) return $"in {level.PlanetName}'s daytime spawns (weight {w})";
            }
            return null;
        }

        static int Weight(List<SpawnableEnemyWithRarity> list, EnemyType type)
        {
            if (list == null) return 0;
            foreach (var s in list) if (s != null && s.enemyType == type && s.rarity > 0) return s.rarity;
            return 0;
        }
    }
}
