namespace ModpackHarmonizer.ModFixes
{
    /// <summary>The Loudness cap part's built-in list: every modded clip in the friends pack (2026-12-05 measurement,
    /// friends-pack/loudness-2026-12-05.md) whose loudest 0.4 seconds is above -12.25 dBFS, by name and length, leaving out
    /// clips that are copies of a vanilla clip (same name, length and level). Most modded clips are stored compressed, and the game
    /// can't read a compressed clip's samples, so these levels can't be measured while playing. Generated; 288 clips.</summary>
    internal static class LoudClips
    {
        internal readonly struct Clip
        {
            internal readonly string Name; internal readonly float Length, Loudest;
            internal Clip(string name, float length, float loudest) { Name = name; Length = length; Loudest = loudest; }
        }

        internal static readonly Clip[] All =
        {
            new Clip("ExtraLoudAlarm", 11.04f, -1.33f), // ProjectSCP-ItemSCPs
            new Clip("BerthaBoomLouder", 4.50f, -1.62f), // SurfacedTeam-Surfaced
            new Clip("HighAction1", 7.77f, -1.82f), // Inculta-SCP087B_Death_Music_Replacement
            new Clip("HighAction2", 7.77f, -1.82f), // Inculta-SCP087B_Death_Music_Replacement
            new Clip("LowAction", 7.77f, -1.82f), // Inculta-SCP087B_Death_Music_Replacement
            new Clip("BerthaBoom", 4.50f, -2.06f), // SurfacedTeam-Surfaced
            new Clip("dawg", 1.93f, -2.68f), // slayer6409-Emergency_Dice_Updated
            new Clip("roamingNoises", 77.11f, -3.28f), // ProjectSCP-HeavyItemSCPs
            new Clip("EncounterEyelessdog1", 9.67f, -3.35f), // ProjectSCP-SCP2006
            new Clip("death2 1", 1.31f, -3.52f), // YaBoiDucki-men_stalker
            new Clip("alarmcurse", 2.04f, -3.56f), // slayer6409-Emergency_Dice_Updated
            new Clip("NukeExplosion", 31.63f, -4.02f), // bcs4313-Lethal_Nuke
            new Clip("AnnouncementEnemies", 19.45f, -4.05f), // LethalMatt-Bozoros
            new Clip("breathingHaste", 20.30f, -4.16f), // YaBoiDucki-men_stalker
            new Clip("Bonus7", 28.94f, -4.20f), // ProjectSCP-SCP2006
            new Clip("EncounterManstalker1", 28.92f, -4.49f), // ProjectSCP-SCP2006
            new Clip("Bonus5", 24.82f, -4.51f), // ProjectSCP-SCP2006
            new Clip("BerthaBoomFar", 4.50f, -4.59f), // SurfacedTeam-Surfaced
            new Clip("ArachnoheadExplode", 5.41f, -4.89f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("NukeExplosionImmediate", 25.13f, -5.06f), // bcs4313-Lethal_Nuke
            new Clip("rockdeath", 4.71f, -5.20f), // super_fucking_cool_and_badass_team-Biodiversity
            new Clip("scream1", 3.06f, -5.23f), // AuroraBytes-The_Fiend
            new Clip("doorWooshSFX", 2.98f, -5.26f), // ProjectSCP-SCP682
            new Clip("BigMouthScream", 3.97f, -5.31f), // Wexop-BigMouth
            new Clip("scream2", 3.07f, -5.31f), // AuroraBytes-The_Fiend
            new Clip("MantisONEPUNCHLouder", 2.35f, -5.42f), // SurfacedTeam-Surfaced
            new Clip("wendigoBash", 1.46f, -5.53f), // ProjectSCP-HeavyItemSCPs
            new Clip("blood_boil", 41.17f, -5.54f), // Reiko88-BloodWitch
            new Clip("SeamineExplosionClose", 2.11f, -5.60f), // SurfacedTeam-Surfaced
            new Clip("SCPDoorOpenFast", 3.96f, -5.75f), // TamTeam-SCPFoundationDungeonFork
            new Clip("Bonus1", 6.82f, -5.85f), // ProjectSCP-SCP2006
            new Clip("HorseLaunch", 0.55f, -6.04f), // SurfacedTeam-Surfaced
            new Clip("coughHeavy", 4.68f, -6.10f), // ProjectSCP-ItemSCPs
            new Clip("bombinomicon_loop", 21.58f, -6.22f), // 9_7_8-SkullEnemy_v81_Fork
            new Clip("SeamineExplosionFar", 2.11f, -6.31f), // SurfacedTeam-Surfaced
            new Clip("StrangeNoise3_0", 0.65f, -6.37f), // Beaniebe-82_Solitude
            new Clip("Bonus2", 2.98f, -6.49f), // ProjectSCP-SCP2006
            new Clip("MantisONEPUNCH", 2.35f, -6.63f), // SurfacedTeam-Surfaced
            new Clip("BeingHit8", 10.95f, -6.71f), // ProjectSCP-SCP2006
            new Clip("EncounterBaboonhawk1", 5.67f, -6.71f), // ProjectSCP-SCP2006
            new Clip("Bell1", 7.26f, -6.92f), // slayer6409-Emergency_Dice_Updated
            new Clip("growl", 9.54f, -7.06f), // AuroraBytes-The_Fiend
            new Clip("HarpMusic3", 135.05f, -7.08f), // Bob123-Haunted_Harpist
            new Clip("breathinghaste6 1", 16.10f, -7.11f), // YaBoiDucki-men_stalker
            new Clip("SnatcherRam3", 2.34f, -7.12f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("stun", 0.72f, -7.13f), // Bob123-Haunted_Harpist
            new Clip("SnatcherHurt", 1.08f, -7.17f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("ambientInsideMineshaft", 16.52f, -7.19f), // super_fucking_cool_and_badass_team-Biodiversity
            new Clip("cough9", 6.22f, -7.30f), // TestAccount666-PoisonPuffer
            new Clip("ShotgunBlast", 3.03f, -7.31f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("if-you-dont-let-me-in-jon-you-will-101soundboards", 3.24f, -7.44f), // ProjectSCP-SCP3166
            new Clip("die", 1.51f, -7.51f), // Bob123-Haunted_Harpist
            new Clip("OgopogowarningMuffled", 11.96f, -7.69f), // super_fucking_cool_and_badass_team-Biodiversity
            new Clip("SnatcherRam1", 1.59f, -7.69f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("KeepDice", 4.46f, -7.78f), // slayer6409-Emergency_Dice_Updated
            new Clip("Alpha honk 2", 1.20f, -7.79f), // ProjectSCP-SCP1507
            new Clip("DroopmanBuildUp", 1.32f, -7.79f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("fart", 1.18f, -7.79f), // Bob123-Haunted_Harpist
            new Clip("AERoar2", 2.76f, -7.87f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("run-while-you-still-can-101soundboards", 1.99f, -7.87f), // ProjectSCP-SCP3166
            new Clip("bad", 7.05f, -7.89f), // slayer6409-Emergency_Dice_Updated
            new Clip("slash", 0.71f, -8.00f), // YaBoiDucki-men_stalker
            new Clip("Ogopogomovementunderwater(reference)", 4.32f, -8.01f), // super_fucking_cool_and_badass_team-Biodiversity
            new Clip("spawnSFX_48662__sea-fury__monster-compressed-mono", 5.69f, -8.01f), // ProjectSCP-SCP682
            new Clip("doorWoosh", 3.53f, -8.03f), // ProjectSCP-HeavyItemSCPs
            new Clip("ShotgunBlast2", 3.03f, -8.04f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("heartbeat", 0.78f, -8.06f), // slayer6409-Emergency_Dice_Updated
            new Clip("Bonus4", 3.24f, -8.08f), // ProjectSCP-SCP2006
            new Clip("BreakDoor", 2.51f, -8.11f), // ProjectSCP-SCP1507
            new Clip("cough10", 9.58f, -8.12f), // TestAccount666-PoisonPuffer
            new Clip("SnatcherRoar2", 3.70f, -8.13f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("GenericReaction1", 8.20f, -8.26f), // ProjectSCP-SCP2006
            new Clip("Gettinghitsoundmaybeidk", 5.77f, -8.26f), // ProjectSCP-SCP2006
            new Clip("HarpMusic2", 388.13f, -8.27f), // Bob123-Haunted_Harpist
            new Clip("SnatcherRam2", 1.52f, -8.28f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("Worthikids - IN YOUR HEART", 152.11f, -8.30f), // LethalMatt-Bozoros
            new Clip("thump_2", 0.98f, -8.30f), // ProjectSCP-HeavyItemSCPs
            new Clip("skeleton_break", 1.98f, -8.32f), // 9_7_8-SkullEnemy_v81_Fork
            new Clip("voz_sermao_2", 5.88f, -8.33f), // SEXO67-DinguPet
            new Clip("hitting-wall", 0.91f, -8.39f), // ProjectSCP-HeavyItemSCPs
            new Clip("AirRaidSirenEffect", 37.67f, -8.42f), // DrinkableWater-Brutal_Company_Minus
            new Clip("fartwithreverb", 7.73f, -8.44f), // sunnobunno-LandMineFartReverb
            new Clip("panic", 67.00f, -8.46f), // AuroraBytes-Scopophobia
            new Clip("i-cannot-feel-pain-jon", 3.27f, -8.47f), // ProjectSCP-SCP3166
            new Clip("SFXFireworks", 56.18f, -8.52f), // LethalMatt-Bozoros
            new Clip("AERoar1", 1.83f, -8.53f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("WormEmerge", 8.06f, -8.53f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("killplayer053", 6.07f, -8.54f), // ProjectSCP-SCP053
            new Clip("bullets-dont-hurt-me-101soundboards", 2.66f, -8.60f), // ProjectSCP-SCP3166
            new Clip("PlayerFollowingWhileInSneak1", 9.12f, -8.62f), // ProjectSCP-SCP2006
            new Clip("Reactionsucces1", 4.47f, -8.63f), // ProjectSCP-SCP2006
            new Clip("BOOMLeaderCall", 4.77f, -8.64f), // super_fucking_cool_and_badass_team-Biodiversity
            new Clip("iSeeHim2", 7.58f, -8.65f), // ProjectSCP-SCP173
            new Clip("metalDoorSmash", 7.10f, -8.67f), // ProjectSCP-HeavyItemSCPs
            new Clip("SnatcherDie", 4.00f, -8.72f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("cough13", 7.45f, -8.72f), // TestAccount666-PoisonPuffer
            new Clip("CorpseStalkerAttack", 0.68f, -8.79f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("Horror14", 6.40f, -8.81f), // ProjectSCP-HeavyItemSCPs
            new Clip("AEBurst", 6.70f, -8.83f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("gma_water_blast_projectile_spell_04_1299", 1.20f, -8.88f), // Reiko88-BloodWitch
            new Clip("wakeUpSFX", 4.23f, -8.89f), // ProjectSCP-SCP682
            new Clip("SnatcherHurt2", 1.20f, -8.90f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("transformclose", 6.10f, -8.90f), // Reiko88-BloodWitch
            new Clip("BerthaPingFar", 4.82f, -8.92f), // SurfacedTeam-Surfaced
            new Clip("gma_voice_female_b_scream_low_05_1124", 2.88f, -8.92f), // Reiko88-BloodWitch
            new Clip("HarpMusic1", 139.22f, -8.93f), // Bob123-Haunted_Harpist
            new Clip("gma_water_blast_projectile_spell_02_1297", 1.30f, -8.94f), // Reiko88-BloodWitch
            new Clip("ISeeHim4", 3.34f, -8.97f), // ProjectSCP-SCP173
            new Clip("Fran Bow Pills Duotine Music Ambience", 178.74f, -9.04f), // AuroraBytes-The_Fiend
            new Clip("BerthaPing", 4.82f, -9.17f), // SurfacedTeam-Surfaced
            new Clip("Step", 0.30f, -9.17f), // AuroraBytes-The_Fiend
            new Clip("Wall", 1.25f, -9.24f), // enmaai0737-RollerEnemy
            new Clip("locker-reset", 2.78f, -9.26f), // zealsprince-Locker
            new Clip("scav_held_7", 54.33f, -9.26f), // malco-Lategame_Upgrades
            new Clip("scav_held_1", 1.41f, -9.27f), // malco-Lategame_Upgrades
            new Clip("Stun096", 1.32f, -9.31f), // AuroraBytes-Scopophobia
            new Clip("locker-consume", 3.71f, -9.32f), // zealsprince-Locker
            new Clip("AERoar3", 1.67f, -9.35f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("Ambient3", 5.64f, -9.37f), // ProjectSCP-HeavyItemSCPs
            new Clip("horror5", 5.49f, -9.37f), // ProjectSCP-SCP173
            new Clip("SCP173  Chase Ambient sound", 30.67f, -9.46f), // ProjectSCP-SCP173
            new Clip("gma_wind_blizzard_storm_spell_med_02_1329", 4.85f, -9.46f), // Reiko88-BloodWitch
            new Clip("hit4", 0.82f, -9.47f), // Bob123-Haunted_Harpist
            new Clip("OilyStingraySpitLong", 2.71f, -9.49f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("SnatcherRoar1", 2.91f, -9.51f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("HarpPickupNoise", 3.84f, -9.52f), // Bob123-Haunted_Harpist
            new Clip("ObscureNichThing", 9.59f, -9.52f), // ProjectSCP-SCP2006
            new Clip("HangingChase", 5.52f, -9.54f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("eyesAttack", 4.98f, -9.54f), // Wexop-BigEyes
            new Clip("EncounterBunkspider2", 6.71f, -9.58f), // ProjectSCP-SCP2006
            new Clip("random_upset1", 0.98f, -9.60f), // Bob123-Haunted_Harpist
            new Clip("random_upset2", 0.98f, -9.60f), // Bob123-Haunted_Harpist
            new Clip("voz_sermao_1", 12.93f, -9.62f), // SEXO67-DinguPet
            new Clip("laugh_level3plus003", 10.21f, -9.63f), // Reiko88-BloodWitch
            new Clip("OilyStabPoison", 2.71f, -9.65f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("boom", 4.97f, -9.66f), // slayer6409-Emergency_Dice_Updated
            new Clip("bigbigexplosion", 12.05f, -9.71f), // Zeldahu-LethalAnomalies
            new Clip("gma_water_blast_projectile_spell_05_1300", 1.30f, -9.71f), // Reiko88-BloodWitch
            new Clip("gma_water_blast_projectile_spell_01_1296", 1.58f, -9.72f), // Reiko88-BloodWitch
            new Clip("Cheer", 3.88f, -9.73f), // 9_7_8-SellBodiesFixed_v81_Fork
            new Clip("ShockHit", 0.44f, -9.78f), // etherealemil-UsualScrap
            new Clip("096chasecb", 10.17f, -9.88f), // AuroraBytes-Scopophobia
            new Clip("Roll", 4.11f, -9.88f), // enmaai0737-RollerEnemy
            new Clip("shocked3", 1.13f, -9.91f), // Bob123-Haunted_Harpist
            new Clip("dont-underestimate-me-101soundboards", 2.40f, -9.95f), // ProjectSCP-SCP3166
            new Clip("Imprisoned", 240.06f, -9.98f), // AuroraBytes-The_Fiend
            new Clip("NukeWarning2", 8.28f, -10.03f), // bcs4313-Lethal_Nuke
            new Clip("BreakNeck3", 1.57f, -10.04f), // ProjectSCP-SCP173
            new Clip("thump_1", 0.98f, -10.06f), // ProjectSCP-HeavyItemSCPs
            new Clip("locker-activate", 1.86f, -10.12f), // zealsprince-Locker
            new Clip("wiwiwi", 16.77f, -10.15f), // slayer6409-Emergency_Dice_Updated
            new Clip("glitch", 1.44f, -10.17f), // slayer6409-Emergency_Dice_Updated
            new Clip("locker-chasing", 2.43f, -10.18f), // zealsprince-Locker
            new Clip("happymusic", 82.76f, -10.19f), // Wexop-ColorfulJarOfPickles
            new Clip("skelly_giant_03", 1.85f, -10.22f), // 9_7_8-SkullEnemy_v81_Fork
            new Clip("cough11", 6.40f, -10.25f), // TestAccount666-PoisonPuffer
            new Clip("voz_sermao_4", 9.99f, -10.27f), // SEXO67-DinguPet
            new Clip("Gorefield-20250311081419238Z", 1.70f, -10.29f), // ProjectSCP-SCP3166
            new Clip("ShrimpWarn", 10.40f, -10.29f), // SurfacedTeam-Surfaced
            new Clip("Scarlly", 2.35f, -10.32f), // ProjectSCP-SCP053
            new Clip("spawn1", 0.96f, -10.33f), // Bob123-Haunted_Harpist
            new Clip("not-bad-jon-but-ill-need-more", 3.94f, -10.35f), // ProjectSCP-SCP3166
            new Clip("scav_safe_4", 5.04f, -10.38f), // malco-Lategame_Upgrades
            new Clip("heartbeatFast", 5.69f, -10.39f), // ProjectSCP-ItemSCPs
            new Clip("BabyAttackScary1", 2.73f, -10.43f), // SurfacedTeam-Surfaced
            new Clip("killplayer", 3.02f, -10.46f), // AuroraBytes-Scopophobia
            new Clip("Bad1", 1.20f, -10.48f), // slayer6409-Emergency_Dice_Updated
            new Clip("duckQuack1", 0.98f, -10.48f), // super_fucking_cool_and_badass_team-Biodiversity
            new Clip("HeadAngry", 22.48f, -10.49f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("scav_held_5", 2.30f, -10.50f), // malco-Lategame_Upgrades
            new Clip("Fumo", 0.53f, -10.51f), // slayer6409-Emergency_Dice_Updated
            new Clip("eat_player", 63.74f, -10.53f), // ProjectSCP-SCP3166
            new Clip("CorpseStalkerNotice", 3.17f, -10.55f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("DroopAttack", 3.50f, -10.58f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("Horror13", 12.50f, -10.58f), // ProjectSCP-PSCP106
            new Clip("Horror16", 12.50f, -10.58f), // ProjectSCP-HeavyItemSCPs
            new Clip("skelly_giant_02", 1.65f, -10.58f), // 9_7_8-SkullEnemy_v81_Fork
            new Clip("DroopmanStep1", 2.65f, -10.60f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("locker-reactivate", 1.40f, -10.60f), // zealsprince-Locker
            new Clip("BeingHit2", 6.53f, -10.64f), // ProjectSCP-SCP2006
            new Clip("DroopmanStep2", 2.65f, -10.65f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("I3D (5)", 1.95f, -10.66f), // ProjectSCP-HeavyItemSCPs
            new Clip("shocked1", 0.94f, -10.68f), // Bob123-Haunted_Harpist
            new Clip("Pain", 4.64f, -10.69f), // AuroraBytes-The_Fiend
            new Clip("DroopmanStep4", 2.65f, -10.70f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("DroopmanStep3", 2.65f, -10.73f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("skelly_giant_01", 1.60f, -10.74f), // 9_7_8-SkullEnemy_v81_Fork
            new Clip("IcewormRoar2", 5.78f, -10.77f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("hit2", 0.60f, -10.81f), // Bob123-Haunted_Harpist
            new Clip("voz_ajudado_2", 2.83f, -10.81f), // SEXO67-DinguPet
            new Clip("I3D (25)", 1.68f, -10.82f), // ProjectSCP-HeavyItemSCPs
            new Clip("PM_ROCKCrsh_Designed_Rock_Impact_Carsh_Big_Cinematic_67_PMSFX_RI2_3912", 0.85f, -10.82f), // Reiko88-BloodWitch
            new Clip("FatManTubaSong", 2.52f, -10.86f), // Bob123-Haunted_Harpist
            new Clip("SnatcherAttack", 0.75f, -10.87f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("voz_seguir_3", 4.22f, -10.87f), // SEXO67-DinguPet
            new Clip("GoreDrop", 4.07f, -10.89f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("im-losing-my-patience-jon", 2.40f, -10.92f), // ProjectSCP-SCP3166
            new Clip("wip_roar", 4.49f, -10.95f), // ProjectSCP-HeavyItemSCPs
            new Clip("ScaryKikiw", 5.63f, -10.97f), // SurfacedTeam-Surfaced
            new Clip("096screams", 13.08f, -10.98f), // AuroraBytes-Scopophobia
            new Clip("rubberchicken-drown1", 3.07f, -10.99f), // MoonJuice-RubberChicken
            new Clip("PM_ROCKCrsh_Designed_Rock_Impact_Carsh_Big_Cinematic_51_PMSFX_RI2_3896", 1.46f, -11.00f), // Reiko88-BloodWitch
            new Clip("leafHit", 0.44f, -11.00f), // super_fucking_cool_and_badass_team-Biodiversity
            new Clip("old096cbchase", 12.22f, -11.01f), // AuroraBytes-Scopophobia
            new Clip("SCPElevMoving", 10.27f, -11.02f), // TamTeam-SCPFoundationDungeonFork
            new Clip("voz_sermao_3", 8.69f, -11.02f), // SEXO67-DinguPet
            new Clip("1Attack1", 3.89f, -11.04f), // ProjectSCP-SCP939
            new Clip("HeadScare1", 8.94f, -11.04f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("scp_914_refine", 16.42f, -11.04f), // TamTeam-SCPFoundationDungeonFork
            new Clip("Honk", 0.57f, -11.06f), // ProjectSCP-SCP1507
            new Clip("I3D (6)", 0.69f, -11.09f), // ProjectSCP-HeavyItemSCPs
            new Clip("you-are-not-jon-2", 2.19f, -11.09f), // ProjectSCP-SCP3166
            new Clip("AloeInterruptedHealing", 4.08f, -11.10f), // super_fucking_cool_and_badass_team-Biodiversity
            new Clip("mah-boi", 0.63f, -11.10f), // slayer6409-Emergency_Dice_Updated
            new Clip("scptriggered", 35.87f, -11.11f), // AuroraBytes-Scopophobia
            new Clip("scav_lost_3", 2.06f, -11.12f), // malco-Lategame_Upgrades
            new Clip("I3D (2)", 1.33f, -11.13f), // ProjectSCP-HeavyItemSCPs
            new Clip("JanitorIdleSpeak12", 4.07f, -11.15f), // slayer6409-Emergency_Dice_Updated
            new Clip("cough14", 7.22f, -11.17f), // TestAccount666-PoisonPuffer
            new Clip("tuturu", 1.25f, -11.19f), // slayer6409-Emergency_Dice_Updated
            new Clip("scav_safe_2", 2.40f, -11.24f), // malco-Lategame_Upgrades
            new Clip("scav_lost_5", 1.46f, -11.27f), // malco-Lategame_Upgrades
            new Clip("IceCreamEntertainer", 72.19f, -11.30f), // LethalMatt-Bozoros
            new Clip("seclab096trigger", 6.09f, -11.30f), // AuroraBytes-Scopophobia
            new Clip("voz_ficar_3", 4.62f, -11.30f), // SEXO67-DinguPet
            new Clip("SeeingMonsterbeingKilled2", 4.75f, -11.31f), // ProjectSCP-SCP2006
            new Clip("scp939Attack", 3.13f, -11.31f), // ProjectSCP-SCP939
            new Clip("BeingHit3", 4.94f, -11.34f), // ProjectSCP-SCP2006
            new Clip("ISeeHim", 8.57f, -11.34f), // ProjectSCP-SCP173
            new Clip("scream", 8.55f, -11.34f), // ProjectSCP-PSCP106
            new Clip("CorpseStalkerNotice2", 3.17f, -11.36f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("stun2", 0.96f, -11.36f), // Bob123-Haunted_Harpist
            new Clip("SqueezeRubberDuck", 0.76f, -11.38f), // super_fucking_cool_and_badass_team-Biodiversity
            new Clip("rubberchicken-squeeze3", 3.51f, -11.40f), // MoonJuice-RubberChicken
            new Clip("i-wont-hurt-you-jon-as-long-as-you-feed-me-lasagne", 5.56f, -11.43f), // ProjectSCP-SCP3166
            new Clip("Honk 2", 0.50f, -11.44f), // ProjectSCP-SCP1507
            new Clip("AloeFoundV6_8", 4.16f, -11.47f), // super_fucking_cool_and_badass_team-Biodiversity
            new Clip("eat_lasagna", 19.30f, -11.47f), // ProjectSCP-SCP3166
            new Clip("voz_luto_2", 4.66f, -11.48f), // SEXO67-DinguPet
            new Clip("zapsplat_fantasy_magic_dark_water_movement_reversed_spell_002_107627", 2.68f, -11.53f), // Reiko88-BloodWitch
            new Clip("PlayerFollowingWhileInSneak3", 5.80f, -11.56f), // ProjectSCP-SCP2006
            new Clip("old096cbtrigger", 36.75f, -11.56f), // AuroraBytes-Scopophobia
            new Clip("EncounterBunkspider1", 7.42f, -11.59f), // ProjectSCP-SCP2006
            new Clip("voz_sino_2", 3.05f, -11.59f), // SEXO67-DinguPet
            new Clip("Boop", 1.02f, -11.62f), // etherealemil-UsualScrap
            new Clip("Bell2", 2.09f, -11.65f), // slayer6409-Emergency_Dice_Updated
            new Clip("scav_safe_3", 4.21f, -11.65f), // malco-Lategame_Upgrades
            new Clip("AmbiancePartyHorn", 1.03f, -11.66f), // LethalMatt-Bozoros
            new Clip("stun1", 0.55f, -11.69f), // Bob123-Haunted_Harpist
            new Clip("AloeChase", 36.09f, -11.71f), // super_fucking_cool_and_badass_team-Biodiversity
            new Clip("EncounterCoilhead1", 8.59f, -11.71f), // ProjectSCP-SCP2006
            new Clip("lurking-horror-monster-143278", 15.70f, -11.71f), // ProjectSCP-SCP939
            new Clip("MatelDoor", 2.76f, -11.72f), // AuroraBytes-The_Fiend
            new Clip("die3", 3.19f, -11.77f), // Bob123-Haunted_Harpist
            new Clip("Beep", 1.02f, -11.78f), // etherealemil-UsualScrap
            new Clip("final explosion", 46.75f, -11.78f), // loaforc-FacilityMeltdown
            new Clip("CircusFacility_Stinger", 3.26f, -11.79f), // LethalMatt-Bozoros
            new Clip("i-will-devour-you-jon", 2.77f, -11.79f), // ProjectSCP-SCP3166
            new Clip("0Attack1", 2.80f, -11.80f), // ProjectSCP-SCP939
            new Clip("voz_acordar_1", 7.58f, -11.81f), // SEXO67-DinguPet
            new Clip("i-warned-you-jon", 2.22f, -11.82f), // ProjectSCP-SCP3166
            new Clip("laugh1", 2.28f, -11.86f), // Bob123-Haunted_Harpist
            new Clip("gma_voice_female_b_scream_low_07_1126", 2.69f, -11.88f), // Reiko88-BloodWitch
            new Clip("scav_held_4", 2.01f, -11.89f), // malco-Lategame_Upgrades
            new Clip("GenericReaction2", 6.48f, -11.90f), // ProjectSCP-SCP2006
            new Clip("im-infinite-101soundboards", 1.99f, -11.93f), // ProjectSCP-SCP3166
            new Clip("OgopogojumpscareMuffled", 10.01f, -11.95f), // super_fucking_cool_and_badass_team-Biodiversity
            new Clip("shocked2", 1.20f, -11.95f), // Bob123-Haunted_Harpist
            new Clip("laught", 4.13f, -11.96f), // Wexop-CountryRoadCreature
            new Clip("AloeFoundV6_2", 3.94f, -11.97f), // super_fucking_cool_and_badass_team-Biodiversity
            new Clip("voz_sermao_5", 8.34f, -11.98f), // SEXO67-DinguPet
            new Clip("ShardHum", 16.27f, -12.00f), // LethalMatt-Bozoros
            new Clip("voz_danca_2", 4.91f, -12.00f), // SEXO67-DinguPet
            new Clip("AudioTest", 2.30f, -12.01f), // slayer6409-Emergency_Dice_Updated
            new Clip("SpazzmaticaPolka", 96.16f, -12.02f), // slayer6409-Emergency_Dice_Updated
            new Clip("AloeFoundV6_6", 3.89f, -12.04f), // super_fucking_cool_and_badass_team-Biodiversity
            new Clip("CreakerDeath", 2.25f, -12.05f), // Magic_Wesley-Wesleys_Ememy_Variants
            new Clip("BWEnter", 2.05f, -12.06f), // Reiko88-BloodWitch
            new Clip("tornado_teleport", 10.97f, -12.07f), // Bob123-Haunted_Harpist
            new Clip("BagpipeMusic", 246.14f, -12.10f), // Bob123-Haunted_Harpist
            new Clip("GameboyError", 0.33f, -12.12f), // 9_7_8-SellBodiesFixed_v81_Fork
            new Clip("scav_lost_4", 1.44f, -12.16f), // malco-Lategame_Upgrades
            new Clip("aot", 3.31f, -12.18f), // slayer6409-Emergency_Dice_Updated
            new Clip("cough3", 2.45f, -12.19f), // ProjectSCP-ItemSCPs
            new Clip("monsterstep003", 0.62f, -12.19f), // Reiko88-BloodWitch
            new Clip("you-are-safe-for-now-jon", 2.32f, -12.20f), // ProjectSCP-SCP3166
            new Clip("SeeingMonsterbeingKilled1", 3.47f, -12.23f), // ProjectSCP-SCP2006
            new Clip("BerthaCollide", 7.47f, -12.24f), // slayer6409-Emergency_Dice_Updated
        };
    }
}
