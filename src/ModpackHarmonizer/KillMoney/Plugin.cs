using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace ModpackHarmonizer.KillMoney
{
    /// <summary>The kill money part (added 2026-12-04, 0.1.5): MoneyForKills 1.4.4 (Plotection) pays in a postfix on EnemyAI.KillEnemy
    /// (LC_MoneyForKills.Patches.MoneyPatch.KillEnemyPatch) with no check at all, so it pays for every call: the game despawning daytime
    /// enemies when they leave (Manticoils, Tulip Snakes, bees: KillEnemyOnOwnerClient(overrideDestroy: true), so KillEnemy(destroy: true),
    /// which only despawns them), other mods removing enemies the same way, calls that kill nothing (an enemy that can't die), and a
    /// second call on an enemy that's already dead. Her friends session, 2026-12-04: most of the bounties were for daytime enemies
    /// leaving at dusk. Her choice (2026-12-04): "Any real death": it pays for a real death from any cause (players, traps, landmines,
    /// other monsters), never for a despawn, and only once per enemy. This part skips MoneyForKills' method for everything else.
    /// Nothing changes without MoneyForKills.</summary>
    internal static class Plugin
    {
        public const string Guid = HarmonizerPlugin.Guid + ".killmoney", Name = HarmonizerPlugin.Name + ": Kill money", Version = HarmonizerPlugin.Version;
        internal const string Title = "Kill money";
        internal const string MoneyForKillsGuid = "Jack.MoneyForKills";
        internal static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource(HarmonizerPlugin.Name + "/KillMoney");

        internal static string Section(string section) => Part.SectionName(Title, section);

        internal static ConfigEntry<bool> Enabled;

        internal static void Start(ConfigFile config)
        {
            Enabled = config.Bind(Section("General"), "Enabled", true,
                "MoneyForKills pays for every call of the game's KillEnemy, so it also paid when daytime enemies (Manticoils, Tulip Snakes, bees) fly away at dusk, when the game or another mod removes an enemy, and twice for an enemy that was already dead. With this on, it pays only for a real death, from any cause (players, traps, landmines, other monsters), once per enemy. Everyone should have the same setting. Does nothing without MoneyForKills. Works from the next game start.");
            LethalConfigSupport.TryRegister(config, null, Log);
            if (!Chainloader.PluginInfos.ContainsKey(MoneyForKillsGuid)) { Safety.Off = "MoneyForKills isn't installed, so there's nothing to do."; Log.LogInfo($"{Name}: MoneyForKills isn't installed, nothing to do"); return; }
            if (!Enabled.Value) { Safety.Off = "It's OFF in the settings, so MoneyForKills pays for every KillEnemy call, as before (from the next game start)."; Log.LogInfo($"{Name}: off in the settings"); return; }
            Safety.Setup(new Harmony(Guid));
            Log.LogInfo($"{Name} {Version} loaded");
        }

        internal static void TurnOff(string why) => Safety.Off = why;
    }
}
