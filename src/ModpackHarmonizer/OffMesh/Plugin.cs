using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace ModpackHarmonizer.OffMesh
{
    /// <summary>The off-navmesh part (added 2026-12-04 night, queue item 5ak; her choice: "All enemies, all moons (Recommended)"): a modded
    /// enemy or moon can leave an enemy's NavMeshAgent off the navmesh (a Surfaced Horse on 1983 Pizzeria logged "Agent 'Horse' #4: Agent
    /// not on nav mesh when trying to set destination" 2,280 times and stood still). When the game is about to log that error, this puts
    /// the enemy back on the nearest navmesh, on any moon. Enemies whose agent is turned off (flying, burrowing, carried) are left alone,
    /// and so is any enemy that isn't trying to walk somewhere.</summary>
    internal static class Plugin
    {
        public const string Guid = HarmonizerPlugin.Guid + ".offmesh", Name = HarmonizerPlugin.Name + ": Enemies off the navmesh", Version = HarmonizerPlugin.Version;
        internal const string Title = "Enemies off the navmesh";
        internal static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource(HarmonizerPlugin.Name + "/OffMesh");

        internal static string Section(string section) => Part.SectionName(Title, section);

        internal static ConfigEntry<bool> Enabled;

        internal static void Start(ConfigFile config)
        {
            Enabled = config.Bind(Section("General"), "Enabled", true,
                "Any enemy on any moon: when an enemy that is trying to walk somewhere has ended up off the walkable area (the navmesh), it is put back on the nearest walkable spot within 10 m, so it moves again instead of standing still and logging \"Agent not on nav mesh when trying to set destination\" several times a second. Enemies with their walking turned off (flying, burrowing, carried) are left alone. Also: an enemy that asks for a path while it is off the navmesh or its walking is turned off gets the answer \"no path\" straight away (what the game answers anyway), without the \"CalculatePolygonPath can only be called on an active agent\" error (SCP-939 asks on every player's game). Runs on the game that controls the enemy (the path answer on every game). Works from the next game start.");
            LethalConfigSupport.TryRegister(config, null, Log);
            if (!Enabled.Value) { Safety.Off = "It's OFF in the settings, so enemies left off the navmesh stay where they are (from the next game start)."; Log.LogInfo($"{Name}: off in the settings"); return; }
            Safety.Setup(new Harmony(Guid));
            Log.LogInfo($"{Name} {Version} loaded");
        }

        internal static void TurnOff(string why) => Safety.Off = why;
    }
}
