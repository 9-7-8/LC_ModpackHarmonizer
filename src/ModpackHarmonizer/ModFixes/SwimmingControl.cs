using System;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using GameNetcodeStuff;
using HarmonyLib;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Swimming Lessons + Company R&D: who controls swimming (her ask, 2026-12-08, SPEC-raw.md end).
    /// Swimming Lessons lets the crew swim in water and float out of quicksand once they buy its lessons. Company R&D's Float
    /// Vest (researched at a robot) also deals with water and quicksand: you sink and lose air more slowly. With both, players
    /// choose who decides whether you can swim:
    /// - SwimmingLessons (default; installing Swimming Lessons means you want it, else it does nothing): its own rules, bought
    ///   in the store or Lategame Upgrades' menu, or free by its own settings. The Float Vest works as before on top.
    /// - CompanyRnD: swimming (and swimming in sand) unlocks with the Float Vest research; the lessons aren't sold.
    /// - Free: everyone can swim from the start; the lessons aren't sold.
    /// It sets Swimming Lessons' public hook (SwimmingLessonsMod.Api) by reflection; the host's choice counts for everyone
    /// (Swimming Lessons sends it with its own settings). No patches.</summary>
    internal class SwimmingControl : ModFix
    {
        internal enum Who { SwimmingLessons, CompanyRnD, Free }

        internal override string Title => "Swimming Lessons and Company R&D";
        internal override string Id => "swimming";
        internal override string ModGuid => "nine78.swimminglessons";
        internal override string ModName => "Swimming Lessons";
        internal override string Description => "Swimming Lessons lets the crew swim (and float up out of quicksand) once they buy its lessons. Company R&D's Float Vest research also deals with water: you sink and lose air more slowly. This part lets you choose which one decides whether you can swim (setting SwimmingUnlockedBy). Off: Swimming Lessons decides, as if this part weren't there.";
        internal override string MenuText => Choice == null ? "" : Choice.Value switch
        {
            Who.CompanyRnD => "Swimming (and swimming in sand) unlocks with Company R&D's Float Vest research. Swimming Lessons and Sand Lessons aren't sold. Change it with the setting SwimmingUnlockedBy.",
            Who.Free => "Everyone can swim and swim in sand from the start; the lessons aren't sold. Company R&D's Float Vest still makes you sink and lose air more slowly. Change it with the setting SwimmingUnlockedBy.",
            _ => "Swimming Lessons decides: buy Swimming Lessons and Sand Lessons (or make them free in its settings). Company R&D's Float Vest still makes you sink and lose air more slowly. Change it with the setting SwimmingUnlockedBy.",
        } + " The host's choice counts for everyone.";

        static ConfigEntry<Who> Choice;
        static Type api;
        static Func<PlayerControllerB, string, float> levelOf;

        protected override string NothingToDo() =>
            Chainloader.PluginInfos.ContainsKey("nine78.companyrnd") ? null : "Company R&D isn't installed, so Swimming Lessons decides alone: nothing to do.";

        protected override string[] BindMore(ConfigFile config, string section)
        {
            Choice = config.Bind(section, "SwimmingUnlockedBy", Who.SwimmingLessons,
                "With both Swimming Lessons and Company R&D installed, which one decides whether you can swim (in water and in quicksand). " +
                "SwimmingLessons: buy Swimming Lessons and Sand Lessons in the store or Lategame Upgrades' menu (or free by Swimming Lessons' own settings). " +
                "CompanyRnD: swimming unlocks with Company R&D's Float Vest research; the lessons aren't sold. " +
                "Free: everyone can swim from the start; the lessons aren't sold. " +
                "Company R&D's Float Vest (sink and lose air more slowly) works in all three. The host's choice counts for everyone.");
            return new[] { section + "/SwimmingUnlockedBy" };
        }

        protected override void Apply(Harmony harmony)
        {
            api = ModType("SwimmingLessonsMod.Api");
            var effects = ModType("CompanyRnD.Effects");
            var m = Method(effects, "LevelOf", new[] { typeof(PlayerControllerB), typeof(string) });
            levelOf = (Func<PlayerControllerB, string, float>)Delegate.CreateDelegate(typeof(Func<PlayerControllerB, string, float>), m);
            Set();
            Choice.SettingChanged += (_, __) => Set();
        }

        void Set()
        {
            var control = AccessTools.Field(api, "ControlledBy") ?? throw new MissingFieldException(api.FullName, "ControlledBy");
            int value = Choice.Value switch { Who.Free => 1, Who.CompanyRnD => 2, _ => 0 };
            control.SetValue(null, Enum.ToObject(control.FieldType, value));
            AccessTools.Field(api, "OtherModName").SetValue(null, "Company R&D's Float Vest research");
            AccessTools.Field(api, "OtherModUnlocks").SetValue(null, (Func<string, bool>)FloatVest);
            Log.LogInfo($"Swimming is controlled by: {Choice.Value}");
        }

        /// <summary>CompanyRnD mode: both lessons unlock with the Float Vest research (it already covers water and quicksand).</summary>
        static bool FloatVest(string lesson)
        {
            var me = GameNetworkManager.Instance?.localPlayerController;
            return me != null && levelOf(me, "floatvest") > 0f;
        }
    }
}
