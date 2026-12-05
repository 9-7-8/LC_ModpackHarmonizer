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
            ["GiantKiwi"] = (false, "Giant Sapsucker: defends its nest and eggs, doesn't seek players out"),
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

        internal static bool IsDangerous(EnemyType type)
        {
            if (type == null) return false;
            if (lastAlso != Plugin.AlsoHold.Value) { lastAlso = Plugin.AlsoHold.Value; also = Parse(lastAlso); }
            if (lastNever != Plugin.NeverHold.Value) { lastNever = Plugin.NeverHold.Value; never = Parse(lastNever); }
            string name = type.enemyName ?? type.name;
            if (never.Contains(name) || never.Contains(type.name)) return false;
            if (also.Contains(name) || also.Contains(type.name)) return true;
            if (!IsOutsideMonster(type)) return false;
            if (Known.TryGetValue(name, out var k)) return k.Hold;
            return !type.isDaytimeEnemy;
        }

        /// <summary>An outside monster: marked outside or daytime by its mod, or in any moon's outside or daytime spawn list.</summary>
        internal static bool IsOutsideMonster(EnemyType type)
        {
            if (type.isOutsideEnemy || type.isDaytimeEnemy) return true;
            var levels = StartOfRound.Instance?.levels;
            if (levels == null) return false;
            foreach (var level in levels)
            {
                if (level == null) continue;
                if (Listed(level.OutsideEnemies, type) || Listed(level.DaytimeEnemies, type)) return true;
            }
            return false;
        }

        static bool Listed(List<SpawnableEnemyWithRarity> list, EnemyType type)
        {
            if (list == null) return false;
            foreach (var s in list) if (s != null && s.enemyType == type) return true;
            return false;
        }
    }
}
