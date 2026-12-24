using System;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>One small v81 or bug fix for one other mod (added 2026-12-04 night, from the broken-mods plan, her words: "start working on
    /// all the small/tiny harmonizer patches"). Each is its own part: its own Enabled setting (on by default), its own Harmony name, does
    /// nothing without its mod, and turns itself off (taking out only its own patches) if it can't be set up. The fix itself is the
    /// <see cref="Apply"/> of the subclass, in this folder.</summary>
    internal abstract class ModFix
    {
        /// <summary>Shown in the menu and the start of its settings section.</summary>
        internal abstract string Title { get; }
        /// <summary>The fixed mod's plugin GUID (its BepInPlugin), or null for a guard that protects against any mod (the game's own code never trips it).</summary>
        internal abstract string ModGuid { get; }
        /// <summary>The fixed mod's name, as players know it.</summary>
        internal abstract string ModName { get; }
        /// <summary>The Enabled setting's description: what it fixes and what happens without it.</summary>
        internal abstract string Description { get; }
        /// <summary>The menu page: what it does.</summary>
        internal abstract string MenuText { get; }
        /// <summary>The Harmony name suffix (lowercase, no spaces).</summary>
        internal abstract string Id { get; }

        /// <summary>Patches the mod. Throws when something it needs isn't there (the part then turns off).</summary>
        protected abstract void Apply(Harmony harmony);

        /// <summary>For a fix that also needs a second mod: why there's nothing to do (shown in the menu), or null to go on.
        /// Asked after the fixed mod is found, before the Enabled setting.</summary>
        protected virtual string NothingToDo() => null;

        /// <summary>For a part with more settings than Enabled: binds them in <paramref name="section"/> (before LethalConfig sees the
        /// file) and gives the "Section/Key" of those that take effect without a restart.</summary>
        protected virtual string[] BindMore(ConfigFile config, string section) => null;

        internal string Guid => HarmonizerPlugin.Guid + "." + Id;
        internal string Name => HarmonizerPlugin.Name + ": " + Title;
        internal ManualLogSource Log => log ??= BepInEx.Logging.Logger.CreateLogSource(HarmonizerPlugin.Name + "/" + Id);
        ManualLogSource log;
        internal string Off;
        internal ConfigEntry<bool> Enabled;

        internal void Start(ConfigFile config)
        {
            Enabled = config.Bind(Part.SectionName(Title, "General"), "Enabled", true, Description + " Works from the next game start.");
            var live = BindMore(config, Part.SectionName(Title, "General")) ?? Array.Empty<string>();
            LethalConfigSupport.TryRegister(config, null, Log, live);
            if (ModGuid != null && !Chainloader.PluginInfos.ContainsKey(ModGuid)) { notFound = true; Off = $"{ModName} isn't installed, so there's nothing to do."; Log.LogInfo($"{Name}: {ModName} isn't installed, nothing to do"); return; }
            var nothing = NothingToDo();
            if (nothing != null) { Off = nothing; Log.LogInfo($"{Name}: {nothing}"); return; }
            if (!Enabled.Value) { Off = $"It's OFF in the settings, so {ModName} works as before (from the next game start)."; Log.LogInfo($"{Name}: off in the settings"); return; }
            var harmony = new Harmony(Guid);
            try { Apply(harmony); Log.LogInfo($"{Name} {HarmonizerPlugin.Version} loaded"); }
            catch (Exception e)
            {
                Log.LogError($"The {Title} part couldn't be set up, so it's off. {ModName} works as before: {e}");
                Off = $"It's OFF, because it couldn't be set up (see the log). {ModName} works as before.";
                try { harmony.UnpatchSelf(); } catch (Exception e2) { Log.LogError($"Its patches couldn't be taken out again: {e2}"); }
            }
        }

        /// <summary>Once every mod has loaded: says so when a fix turned itself off because its mod "isn't installed" and that mod loaded after
        /// this one (a missing soft dependency in HarmonizerPlugin). Found 2026-12-19: SCP-3166's and SnowyLib's fixes had done nothing.</summary>
        internal static void WarnLoadedLater()
        {
            foreach (var fix in All)
                if (fix.notFound && Chainloader.PluginInfos.ContainsKey(fix.ModGuid))
                    fix.Log.LogWarning($"{fix.Title}: {fix.ModName} is installed, but it loaded after Modpack Harmonizer, so this fix is off this session. Please report this: Modpack Harmonizer should load after it.");
        }
        bool notFound;

        internal Part ToPart() => new Part { Title = Title, Guid = Guid, Begin = Start, TurnOff = why => Off = why, Off = () => Off, Menu = () => new Menu(this) };

        /// <summary>A type of the fixed mod, by full name, or an exception naming it.</summary>
        protected static Type ModType(string fullName) => TypeFinder.Find(fullName) ?? throw new TypeLoadException(fullName + " wasn't found");

        protected static System.Reflection.MethodInfo Method(Type t, string name, Type[] args = null) => AccessTools.Method(t, name, args) ?? throw new MissingMethodException(t.FullName, name);

        class Menu : PartMenu
        {
            readonly ModFix fix;
            internal Menu(ModFix fix) { this.fix = fix; }
            public override void Initialization()
            {
                var leave = Leave();
                Show(fix.Name, fix.Off ?? fix.MenuText, WithAllParts(leave));
            }
        }

        /// <summary>All of them, in the order they show in the menu.</summary>
        internal static readonly ModFix[] All = { new Scp3199(), new Scp966(), new Observer(), new Scp4666(), new CasinoRoulette(), new Radiation(), new Symbiosis(), new FireExits(), new BrutalWarzone(), new BrutalNames(), new RatsQuit(), new RollingGiantQuit(), new DiceQuit(), new HuntdownRewards(), new Scp4271(), new Seamines(), new TulipPunch(), new FleaHitbox(), new ChuteSlot(), new ChuteBlocked(), new ChuteIds(), new SlotGuard(), new GrabSlotGuard(), new BoomboxBelt(), new Scp498(), new LoudnessCap(), new CookieAtlas(), new DecalNoMaterial(), new LootValues(), new EnemyLootUnique(), new PjonkGooseUtils(), new DeadNetworkPrefabs(), new Posters(), new SnowyEyes(), new CupboardKeep(), new Scp999Feed(), new WeaponHitters(), new MlcToolIcon(), new LasagnaValue(), new MoonNames(), new RouteRefused(), new AutoFlyLanding(), new DeskSale(), new GoneScrap(), new LateJoinScene(), new SpoonDamage(), new Scp1507Flock(), new FairBerserk(), new CoronerStun(), new Scp207Drop(), new DropGuard(), new QuickDropLoop(), new WeaponSlotAll(), new MirageStartup(), new MirageLibraries(), new HandsRehost(), new NightVisionRehost(), new JoinSuitChange(), new SolidLibMusic(), new SoulDevType(), new SigurdRate(), new JoinDeadline(), new QuantumJoin(), new Scp682Path(), new Scp939Spots(), new InteriorRepeat(), new FilterWords(), new TextFontGuard(), new NiceChatFont(), new MenstalkerRoam(), new SpectateZoom(), new LethalPlaytime() };
    }
}
