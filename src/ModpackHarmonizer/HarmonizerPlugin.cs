using System;
using System.Linq;
using BepInEx;
using BepInEx.Logging;

namespace ModpackHarmonizer
{
    /// <summary>Makes mods in a modpack work together. It has three parts, each the code of an older harmonizer that it replaces:
    /// firing and team wipes (was Firing &amp; Team Wipe Patcher), kill enemies (was Kill Enemies Harmonizer) and tweaks (was Tweaks
    /// Harmonizer). Each part has its own patches, settings, messages and safety switch, so one part going wrong turns off only
    /// that part. It has no rules, items or rewards of its own, and does nothing without the mods it supports.</summary>
    [BepInPlugin(Guid, Name, Version)]
    [BepInDependency("WhiteSpike.InteractiveTerminalAPI")]
    [BepInDependency("ainavt.lc.lethalconfig", BepInDependency.DependencyFlags.SoftDependency)]
    // the older harmonizers: if one is installed too, it loads first, so the matching part sees it and stays off
    [BepInDependency(Firing.Plugin.OldGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Kills.Plugin.OldGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Tweaks.Plugin.OldGuid, BepInDependency.DependencyFlags.SoftDependency)]
    // every supported mod of every part, so they've all loaded (and added their patches and settings) before this one starts
    [BepInDependency("Entity378.sellbodies", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.velddev.enhancedmonsters", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.malco.lethalcompany.moreshipupgrades", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("LateLanding", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("GoldenKitten.GetLootForKills", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.MamboDancer.MobDrops", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("SilasMeyer.EnemyLoot", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("Jack.MoneyForKills", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("doggosuki.Huntdown", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("deadbegone", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("nwnt.EverythingCanDieAlternative", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("nwnt.EverythingCanDie", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.chillosophia.deathanimations", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("GoldenKitten.FairAI", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.elitemastereric.coroner", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("fandovec03.NaturalSelection", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("JacobG5.LostEnemyFix", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("ShaosilGaming.GeneralImprovements", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("MrHat.NicheTweaks", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("butterystancakes.lethalcompany.butteryfixes", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("ScienceBird.ScienceBirdTweaks", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("uk.1a3.lethalfixes", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("local.SimonTendo.LCLocalFixes", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("mattymatty.MattyFixes", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("umno.QualityCompany", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("LethalHUD", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("TestAccount666.GoodItemScan", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.seeya.configurablequota", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("impulse.CustomDeathPenalty", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("Hypick.BetterShotgun", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("TestAccount666.ShipWindows", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("VeryLateCompany", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("mattymatty.LobbyControl", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("ScanFix", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("HexiBetterShotgun", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("ThePotato-scanFixForItemsFix", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("nine78.companyrnd", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("butterystancakes.lethalcompany.meleefixes", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("x753.More_Suits", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("TooManySuits", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("FlipMods.ReservedItemSlotCore", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Startup.Plugin.FastStartupGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Soundboard.Plugin.MemeSoundboardGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Mirror.Plugin.MirrorDecorGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Tokucade.Plugin.LethalLevelLoaderGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Brackens.Plugin.CreepyBrackensGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Dropship.Plugin.FasterItemDropshipGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(RouteRandom.Plugin.RouteRandomGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Quota.Plugin.ProgressiveDeadlineGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Quota.Plugin.EmergencyDiceGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Deadline.Plugin.ConfigurableQuotaGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Deadline.Plugin.ExtraDaysGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Deadline.Plugin.ExtendDeadlineGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Clownfish.Plugin.SurfacedGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(MoonPage.Plugin.BrutalGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(MoonFilter.Plugin.DawnLibGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(ModFixes.Seamines.HazardControlGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("SlapitNow.LethalHands", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("ProjectSCP.SCP3199", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("ProjectSCP.SCP966", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(ModFixes.Scp1507Flock.Scp1507Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(ModFixes.Scp682Path.Scp682Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(ModFixes.Scp939Spots.Scp939Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("Reiko888.Observer", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("ProjectSCP.SCP4666", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("ProjectSCP.HeavyItemSCPs", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("mrgrm7.LethalCasino", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.jori.lethalcasinov81patch", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("LethalRadiation", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("niceh.Symbiosis", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("OreoM.FairerFireExits", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("Drinkable.BrutalCompanyMinus", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("Snowlance.Rats", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("nomnomab.rollinggiant", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("Theronguard.EmergencyDice", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(ModFixes.ChuteSlot.ShipInventoryGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(ModFixes.NiceChatFont.NiceChatGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(ModFixes.MenstalkerRoam.MenstalkerGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("SpectateEnemy", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(ModFixes.CupboardKeep.SssGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("KoderTech.BoomboxController", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(ModFixes.Scp498.ItemScpsGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(ModFixes.LethalPlaytime.PlaytimeGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("PjonkGoose", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(ModFixes.Posters.LethalPostersGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(ModFixes.Posters.CustomPostersGuid, BepInDependency.DependencyFlags.SoftDependency)]
    // Scp999Feed and WeaponHitters: their mods load first, so their types are there
    [BepInDependency("ProjectSCP.SCP999", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("nine78.exterminationcrew", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.github.zehsteam.Hitmarker", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("Emil.UsualScrap", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("LCGoldScrapMod", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("JacobG5.JLLItemModule", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.github.biodiversitylc.Biodiversity", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("qwbarch.Mirage", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(ModFixes.SolidLibMusic.SolidGuid, BepInDependency.DependencyFlags.SoftDependency)]   // its prefix is in place before ours replaces it
    [BepInDependency(ModFixes.SoulDevType.SoulGuid, BepInDependency.DependencyFlags.SoftDependency)]   // its types are registered before ours checks them
    [BepInDependency(ModFixes.QuickDropLoop.QuickDropGuid, BepInDependency.DependencyFlags.SoftDependency)]   // its patch class is loaded before ours patches it
    [BepInDependency(ModFixes.WeaponSlotAll.WeaponSlotGuid, BepInDependency.DependencyFlags.SoftDependency)]   // its weapon slot exists before ours adds to it
    // these loaded after this one in some packs, so their fixes said "isn't installed" and did nothing (2026-12-19)
    [BepInDependency("ProjectSCP.SCP3166", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("Snowlance.SnowyLib", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(ModFixes.RouteRefused.AutoFlyGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(ModFixes.MlcToolIcon.MlcGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(ModFixes.JoinSuitChange.SuitSaverGuid, BepInDependency.DependencyFlags.SoftDependency)]
    // our old v81 Patches of those two: if one is installed too, it loads first, so the matching part sees it and stays off
    [BepInDependency(Soundboard.Plugin.OldGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Mirror.Plugin.OldGuid, BepInDependency.DependencyFlags.SoftDependency)]
    public class HarmonizerPlugin : BaseUnityPlugin
    {
        /// <summary>The plugin's BepInEx GUID (also the settings file's name and the start of every part's Harmony id), its name, and its version.</summary>
        public const string Guid = "nine78.modpackharmonizer", Name = "Modpack Harmonizer", Version = "0.1.63";
        /// <summary>Every network message's name starts with this, then the part's name.</summary>
        internal const string NetPrefix = "ModpackHarmonizer.";
        internal const string Description = "Makes the mods in a modpack work together: firing and team wipes, killing enemies, tweaks several mods share, suit packs (the same suit IDs for everyone, and the rack order), save hooks that fail while the game quits, FastStartup in big packs, and small v81 fixes for MemeSoundboard, MirrorDecor, Tokucade Scrap, CreepyBrackens, FasterItemDropship and RouteRandomRedexed, MoneyForKills keeping the quota until the deadline with ProgressiveDeadline, Lategame Upgrades and Emergency Dice (and its carried-over quota sent to guests, and its last day no longer looping at the Company), MoneyForKills paying only for real deaths, Surfaced clownfish effects that stayed for good, a line on the moons page explaining Brutal Company Minus' numbers, enemies left off the navmesh put back on it, older moons' item dropships that threw an error every frame, one mod's broken join or leave handler that stopped the others (and the game's own, so a joiner got no body), the terminal left busy for everyone by a player who left while at it, a player left frozen after killing HeavyItemSCPs' SCP-427-1, dangerous monsters kept from arriving outside before vanilla's hour, Lategame Upgrades' Life Insurance applied on top of CustomDeathPenalty's fines, no end-of-day penalty window when CustomDeathPenalty's fines take nothing, LethalLevelLoader's \"filter weather\" and \"filter price\" through DawnLib's filter command, Surfaced's sea mines set off by monsters like HazardControl's landmines, LethalHands' punches reaching Tulip Snakes, ShipInventoryUpdated's chute removing the slot the stored item is really in, Boombox Controller's pick-up tip knowing the v81 belt slot, a guard so a mod asking to remove an item from a slot that doesn't exist can't break every player's game, ItemSCPs' SCP-498 alarm clock muted, modded sounds kept no louder than the game's own (a replaced game sound at most 3 dB louder than the one it replaces, a new one no louder than the game's loudest sound of its kind), EnemyLoot dropping loot only for enemies without their own GetLootForKills drop, Gnomes and PjonkGoose working on v81, and LethalPosters leaving the ship alone when CustomPosters has replaced its poster board. Does nothing on its own; most choices are made at the ship terminal (\"" + HarmonizeMenu.Command + "\").";
        internal static ManualLogSource Log;

        /// <summary>The frame after every mod has loaded.</summary>
        void Start() => ModFixes.ModFix.WarnLoadedLater();

        void Awake()
        {
            Log = Logger;
            // before anything is bound, so the parts read the copied values
            try { Migration.Run(Config, Part.All); }
            catch (Exception e) { Log.LogError("Copying the settings of the older harmonizers went wrong. Nothing was deleted, and the parts start with their own defaults: " + e); }
            LethalConfigSupport.TryRegister(Config, Description, Logger);
            var slow = new System.Collections.Generic.List<string>();
            var all = System.Diagnostics.Stopwatch.StartNew();
            foreach (var part in Part.All)
            {
                var took = System.Diagnostics.Stopwatch.StartNew();
                part.Start(Config);
                if (took.ElapsedMilliseconds >= 250) slow.Add($"{part.Title} {took.ElapsedMilliseconds} ms");
            }
            Log.LogInfo($"Setting up the parts took {all.ElapsedMilliseconds} ms" + (slow.Count > 0 ? "; slowest: " + string.Join(", ", slow) : ""));
            try { HarmonizeMenu.Register(); }
            catch (Exception e) { Log.LogError("The \"" + HarmonizeMenu.Command + "\" terminal menu couldn't be added: " + e); }
            Log.LogInfo($"{Name} {Version} loaded. " + string.Join("; ", Part.All.Select(p => p.Title + ": " + (p.Off() == null ? "on" : "off"))));
        }
    }
}
