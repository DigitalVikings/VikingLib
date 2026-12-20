#nullable enable
namespace VikingLib.Equipment
{
    /// <summary>
    /// Explicit wiring of vanilla Valheim 1.0 weapons, shields, and tools to their canonical families.
    /// Audited against live ObjectDB on boot via <see cref="EquipmentRegistry.AuditObjectDB"/>.
    /// </summary>
    internal static class VanillaEquipmentCatalog
    {
        public static void RegisterAll()
        {
            // 1H Swords
            Bind(EquipmentIds.Sword1H,
                "SwordWood", "SwordBronze", "SwordIron", "SwordIronFire", "SwordSilver",
                "SwordBlackmetal", "SwordMistwalker", "SwordCheat",
                "SwordNiedhogg", "SwordNiedhoggBlood", "SwordNiedhoggLightning", "SwordNiedhoggNature",
                "SwordDyrnwyn", "SwordGold", "SwordGold_BloodLightning", "SwordGold_FrostFire");

            // 2H Greatswords
            Bind(EquipmentIds.Greatsword2H,
                "THSwordKrom", "THSwordSlayer", "THSwordSlayerBlood", "THSwordSlayerLightning", "THSwordSlayerNature",
                "THSwordGold", "THSwordGold_BloodLightning", "THSwordGold_FrostFire", "THSwordGoldUncooked", "THSwordWood");

            // 1H Axes
            Bind(EquipmentIds.Axe1H,
                "AxeWood", "AxeStone", "AxeFlint", "AxeBronze", "AxeIron", "AxeBlackMetal", "AxeJotunBane",
                "AxeGold", "AxeGold_BloodLightning", "AxeGold_FrostFire");

            // 2H Battleaxes
            Bind(EquipmentIds.Battleaxe2H,
                "BattleaxeWood", "Battleaxe", "BattleaxeCrystal", "BattleaxeBlackmetal", "BattleaxeSkullSplittur",
                "BattleaxeGold", "BattleaxeGold_BloodLightning", "BattleaxeGold_FrostFire");

            // Dual Axes
            Bind(EquipmentIds.DualAxes,
                "AxeEarly", "AxeBerzerkr", "AxeBerzerkrBlood", "AxeBerzerkrLightning", "AxeBerzerkrNature");

            // 1H Clubs & Maces
            Bind(EquipmentIds.Mace1H,
                "Club", "MaceWood", "MaceBronze", "MaceIron", "MaceSilver", "MaceNeedle",
                "MaceEldner", "MaceEldnerBlood", "MaceEldnerLightning", "MaceEldnerNature",
                "MaceGold", "MaceGold_BloodLightning", "MaceGold_FrostFire");

            // 2H Sledges
            Bind(EquipmentIds.Sledge2H,
                "SledgeStagbreaker", "SledgeIron", "SledgeDemolisher", "SledgeCheat", "SledgeWood",
                "SledgeGold", "SledgeGold_BloodLightning", "SledgeGold_FrostFire", "SledgeGoldUncooked");

            // Polearms (Atgeirs)
            Bind(EquipmentIds.Polearm,
                "AtgeirWood", "AtgeirBronze", "AtgeirIron", "AtgeirBlackmetal", "AtgeirHimminAfl",
                "AtgeirGold", "AtgeirGold_BloodLightning", "AtgeirGold_FrostFire");

            // 1H Spears
            Bind(EquipmentIds.Spear1H,
                "SpearWood", "SpearFlint", "SpearBronze", "SpearElderbark", "SpearWolfFang", "SpearChitin",
                "SpearCarapace", "SpearSplitner", "SpearSplitnerBlood", "SpearSplitnerLightning", "SpearSplitnerNature",
                "SpearSplitner_Blood", "SpearSplitner_Lightning", "SpearSplitner_Nature",
                "SpearGold", "SpearGold_BloodLightning", "SpearGold_FrostFire");

            // 1H Knives
            Bind(EquipmentIds.Knife1H,
                "KnifeFlint", "KnifeCopper", "KnifeChitin", "KnifeSilver", "KnifeBlackMetal",
                "KnifeWood", "KnifeVoid", "KnifeGold", "KnifeGold_BloodLightning", "KnifeGold_FrostFire");

            // Dual Knives
            Bind(EquipmentIds.DualKnives,
                "KnifeSkollAndHati");

            // Unarmed & Fist/Claw Weapons
            Bind(EquipmentIds.Unarmed, "PlayerUnarmed", "Unarmed");
            Bind(EquipmentIds.FistWeapon,
                "FistFenrirClaw", "FistBjornClaw", "FistBjornUndeadClaw",
                "FistGold", "FistGold_BloodLightning", "FistGold_FrostFire", "FistGoldUncooked");

            // Pickaxes
            Bind(EquipmentIds.Pickaxe,
                "PickaxeStone", "PickaxeAntler", "PickaxeBronze", "PickaxeIron", "PickaxeBlackMetal");

            // Torches (melee light-source weapons)
            Bind(EquipmentIds.Torch, "Torch", "TorchMist");

            // Bows
            Bind(EquipmentIds.Bow,
                "Bow", "BowFineWood", "BowHuntsman", "BowDraugrFang", "BowSpineSnap",
                "BowAshlands", "BowAshlandsBlood", "BowAshlandsRoot", "BowAshlandsStorm",
                "BowGold", "BowGold_BloodLightning", "BowGold_FrostFire");

            // Crossbows
            Bind(EquipmentIds.Crossbow,
                "CrossbowArbalest", "CrossbowRipper", "CrossbowRipperBlood", "CrossbowRipperLightning", "CrossbowRipperNature",
                "CrossbowGold", "CrossbowGold_BloodLightning", "CrossbowGold_FrostFire");

            // Staffs
            Bind(EquipmentIds.Staff,
                "StaffFireball", "StaffIceShards", "StaffShield", "StaffSkeleton",
                "StaffClusterbomb", "StaffGreenRoots", "StaffLightning", "StaffRedTroll",
                "StaffFrostOrbs", "StaffOrbofAhri", "StaffSpiritCaller", "StaffThunderBlood");

            // Thrown Weapons & Bombs (13)
            Bind(EquipmentIds.ThrownWeapon,
                "BombBile", "BombBlob_Frost", "BombBlob_Lava", "BombBlob_Morkhalla", "BombBlob_Poison",
                "BombBlob_PoisonElite", "BombBlob_Tar", "BombDynamite", "BombLava", "BombOoze", "BombSmoke",
                "Snowball", "SnowballBig");

            // Tools & Handhelds
            Bind(EquipmentIds.BuildTool, "Hammer", "Hoe", "Cultivator", "Feaster", "GrapplingHook", "Shovel");
            Bind(EquipmentIds.FarmingTool, "Scythe", "KnifeButcher");
            Bind(EquipmentIds.FishingRod, "FishingRod");
            Bind(EquipmentIds.Novelty, "Lantern", "Lantern_DN", "Lantern_hooded", "Sparkler", "Tankard", "Tankard_dvergr", "TankardAnniversary", "TankardOdin");

            // Bucklers
            Bind(EquipmentIds.Buckler,
                "ShieldBronzeBuckler", "ShieldIronBuckler", "ShieldCarapaceBuckler", "ShieldGoldBuckler");

            // Round Shields
            Bind(EquipmentIds.RoundShield,
                "ShieldWood", "ShieldBanded", "ShieldSilver", "ShieldBlackmetal",
                "ShieldCarapace", "ShieldFlametal", "ShieldKnight", "ShieldGold");

            // Tower Shields
            Bind(EquipmentIds.TowerShield,
                "ShieldWoodTower", "ShieldBoneTower", "ShieldIronTower", "ShieldIronSquare",
                "ShieldSerpentscale", "ShieldBlackmetalTower", "ShieldFlametalTower", "ShieldRoots", "ShieldGoldTower");

            // Helmets
            Bind(EquipmentIds.Helmet,
                "HelmetLeather", "HelmetTrollLeather", "HelmetBronze", "HelmetIron", "HelmetRoot",
                "HelmetDrake", "HelmetFenring", "HelmetPadded", "HelmetCarapace", "HelmetMage",
                "HelmetFlametal", "HelmetAshlandsMediumHood", "HelmetMage_Ashlands",
                "HelmetBerserkerHood", "HelmetBerserkerUndead",
                "HelmetDNHeavy", "HelmetDNMage", "HelmetDNMediumHood", "HelmetLox",
                "HelmetDverger", "HelmetFishingHat", "HelmetMidsummerCrown", "HelmetOdin",
                "HelmetPointyHat", "HelmetRootCrown", "HelmetStrawHat", "HelmetSweatBand", "HelmetYule",
                "HelmetCelebration", "HelmetCrownofValheim",
                "HelmetHat1", "HelmetHat2", "HelmetHat3", "HelmetHat4", "HelmetHat5",
                "HelmetHat6", "HelmetHat7", "HelmetHat8", "HelmetHat9", "HelmetHat10");

            // Chest Armor
            Bind(EquipmentIds.ChestArmor,
                "ArmorRagsChest", "ArmorLeatherChest", "ArmorTrollLeatherChest", "ArmorBronzeChest",
                "ArmorIronChest", "ArmorRootChest", "ArmorWolfChest", "ArmorFenringChest",
                "ArmorPaddedCuirass", "ArmorCarapaceChest", "ArmorMageChest",
                "ArmorFlametalChest", "ArmorAshlandsMediumChest", "ArmorMageChest_Ashlands",
                "ArmorBerserkerChest", "ArmorBerserkerUndeadChest",
                "ArmorDeepNorthHeavyChest", "ArmorDeepNorthMageChest", "ArmorDeepNorthMediumChest", "ArmorLoxChest",
                "ArmorHarvester1", "ArmorHarvester2",
                "ArmorDress1", "ArmorDress2", "ArmorDress3", "ArmorDress4", "ArmorDress5",
                "ArmorDress6", "ArmorDress7", "ArmorDress8", "ArmorDress9", "ArmorDress10",
                "ArmorTunic1", "ArmorTunic2", "ArmorTunic3", "ArmorTunic4", "ArmorTunic5",
                "ArmorTunic6", "ArmorTunic7", "ArmorTunic8", "ArmorTunic9", "ArmorTunic10",
                "SP_ArmorDress1", "SP_ArmorTunic5");

            // Leg Armor
            Bind(EquipmentIds.LegsArmor,
                "ArmorRagsLegs", "ArmorLeatherLegs", "ArmorTrollLeatherLegs", "ArmorBronzeLegs",
                "ArmorIronLegs", "ArmorRootLegs", "ArmorWolfLegs", "ArmorFenringLegs",
                "ArmorPaddedGreaves", "ArmorCarapaceLegs", "ArmorMageLegs",
                "ArmorFlametalLegs", "ArmorAshlandsMediumlegs", "ArmorMageLegs_Ashlands",
                "ArmorBerserkerLegs", "ArmorBerserkerUndeadLegs",
                "ArmorDeepNorthHeavylegs", "ArmorDeepNorthMagelegs", "ArmorDeepNorthMediumlegs", "ArmorLoxLegs",
                "SP_ArmorLeatherLegs");

            // Capes & Cloaks
            Bind(EquipmentIds.Cape,
                "CapeDeerHide", "CapeTrollHide", "CapeWolf", "CapeLox", "CapeLinen", "CapeFeather",
                "CapeAsksvin", "CapeAsh", "CapeDeepNorth", "CapeDeepNorthMage", "CapeOdin", "CapeTest");

            // Utilities
            Bind(EquipmentIds.Utility,
                "BeltStrength", "Demister", "IceShoes", "IceSkates", "Wishbone");

            // Trinkets
            Bind(EquipmentIds.Trinket,
                "TrinketBlackDamageHealth", "TrinketBlackStamina", "TrinketBloodGoldHealth", "TrinketBloodGoldStamina",
                "TrinketBronzeHealth", "TrinketBronzeStamina", "TrinketCarapaceEitr", "TrinketChitinSwim",
                "TrinketFlametalEitr", "TrinketFlametalStaminaHealth", "TrinketIronHealth", "TrinketIronStamina",
                "TrinketScaleStaminaDamage", "TrinketSilverDamage", "TrinketSilverResist");
            // Food (88)
            Bind(EquipmentIds.Food,
                "BakedPoteitr", "BlackSoup", "BloodPudding", "Blueberries", "BoarJerky", "Bread",
                "Carrot", "CarrotSoup", "Cloudberry", "CookedAsksvinMeat", "CookedBjornMeat", "CookedBoneMawSerpentMeat",
                "CookedBugMeat", "CookedChickenMeat", "CookedDeerMeat", "CookedEgg", "CookedHareMeat", "CookedLoxMeat",
                "CookedMeat", "CookedMooseMeat", "CookedSealBlubber", "CookedVoltureMeat", "CookedWolfMeat", "DeerStew",
                "Eyescream", "Fiddleheadfern", "FierySvinstew", "FishAndBread", "FishCooked", "FishSoup",
                "FishWraps", "GlowWorm", "Honey", "HoneyGlazedChicken", "Kale", "KaleChips",
                "Lingonberry", "Lingondricka", "LoxPie", "MagicallyStuffedShroom", "MarinatedGreens", "MashedMeat",
                "MeatballsMashedPoteitr", "MeatPlatter", "MinceMeatSauce", "MisthareSupreme", "MooseKebab", "Mushroom",
                "MushroomBlue", "MushroomJotunPuffs", "MushroomMagecap", "MushroomOmelette", "MushroomSmokePuff", "MushroomYellow",
                "NeckTailGrilled", "Oat", "OatmealLingonberryJam", "OatMilk", "Onion", "OnionSoup",
                "OvenPancake", "Pancakes", "PiquantPie", "Poteitr", "PulledBear", "QueensJam",
                "Raspberry", "RoastedCrustPie", "RoyalJelly", "Salad", "Sausages", "ScorchingMedley",
                "SealSoup", "SeekerAspic", "SerpentMeatCooked", "SerpentStew", "ShocklateSmoothie", "SizzlingBerryBroth",
                "SmokedFish", "SmokedMooseMeat", "SparklingShroomshake", "SpicyMarmalade", "TurnipStew", "VikingCupcake",
                "Vineberry", "WolfJerky", "WolfMeatSkewer", "YggdrasilPorridge");

            // Mead / Potion (21)
            Bind(EquipmentIds.Mead,
                "BarleyWine", "MeadBugRepellent", "MeadBzerker", "MeadEitrLingering", "MeadEitrMinor", "MeadFrostResist",
                "MeadHasty", "MeadHealthLingering", "MeadHealthMajor", "MeadHealthMedium", "MeadHealthMinor", "MeadLightfoot",
                "MeadPoisonResist", "MeadStaminaLingering", "MeadStaminaMedium", "MeadStaminaMinor", "MeadStrength", "MeadSwimmer",
                "MeadTamer", "MeadTasty", "MeadTrollPheromones");

            // Other Consumables (8)
            Bind(EquipmentIds.ConsumableMisc,
                "HealthUpgrade_Bonemass", "HealthUpgrade_GDKing", "MushroomBzerker", "Pukeberries",
                "RottenMeat", "StaminaUpgrade_Greydwarf", "StaminaUpgrade_Troll", "StaminaUpgrade_Wraith");

            // Arrow (13)
            Bind(EquipmentIds.Arrow,
                "ArrowBloodGold", "ArrowBronze", "ArrowCarapace", "ArrowCharred", "ArrowFire", "ArrowFlint",
                "ArrowFrost", "ArrowIron", "ArrowNeedle", "ArrowObsidian", "ArrowPoison", "ArrowSilver",
                "ArrowWood");

            // FishingBait (9)
            Bind(EquipmentIds.FishingBait,
                "FishingBait", "FishingBaitAshlands", "FishingBaitCave", "FishingBaitDeepNorth", "FishingBaitForest",
                "FishingBaitMistlands", "FishingBaitOcean", "FishingBaitPlains", "FishingBaitSwamp");

            // Bolt (6)
            Bind(EquipmentIds.Bolt,
                "BoltBlackmetal", "BoltBloodGold", "BoltBone", "BoltCarapace", "BoltCharred", "BoltIron");

            // TurretAmmo (5)
            Bind(EquipmentIds.TurretAmmo,
                "TurretBolt", "TurretBoltBloodgold", "TurretBoltBone", "TurretBoltFlametal", "TurretBoltWood");

            // Trophy (71)
            Bind(EquipmentIds.Trophy,
                "TrophyAbomination", "TrophyAsksvin", "TrophyBarka", "TrophyBjorn", "TrophyBjornUndead", "TrophyBlob",
                "TrophyBlob_Frost", "TrophyBlob_Lava", "TrophyBlob_Morkhalla", "TrophyBoar", "TrophyBonemass", "TrophyBonemawSerpent",
                "TrophyCharredArcher", "TrophyCharredMage", "TrophyCharredMelee", "TrophyCultist", "TrophyCultist_Hildir", "TrophyDeathsquito",
                "TrophyDeer", "TrophyDeerWhite", "TrophyDragonQueen", "TrophyDraugr", "TrophyDraugrElite", "TrophyDraugrFem",
                "TrophyDvergr", "TrophyEikthyr", "TrophyElaking", "TrophyFader", "TrophyFallenValkyrie", "TrophyFenring",
                "TrophyForestTroll", "TrophyFrostTroll", "TrophyGhost", "TrophyGjall", "TrophyGoblin", "TrophyGoblinBrute",
                "TrophyGoblinBruteBrosBrute", "TrophyGoblinBruteBrosShaman", "TrophyGoblinKing", "TrophyGoblinShaman", "TrophyGreydwarf", "TrophyGreydwarfBrute",
                "TrophyGreydwarfShaman", "TrophyGrowth", "TrophyHare", "TrophyHatchling", "TrophyJotunWarrior", "TrophyJotunWitch",
                "TrophyLeech", "TrophyLox", "TrophyMole", "TrophyMoose", "TrophyMorgen", "TrophyNeck",
                "TrophySeal", "TrophySeeker", "TrophySeekerBrute", "TrophySeekerQueen", "TrophySerpent", "TrophySGolem",
                "TrophySkeleton", "TrophySkeletonHildir", "TrophySkeletonPoison", "TrophySurtling", "TrophyTheElder", "TrophyTick",
                "TrophyUlv", "TrophyVolture", "TrophyWolf", "TrophyWraith", "TrophyWrithan");

            // Material (326)
            Bind(EquipmentIds.Material,
                "Acorn", "Amber", "AmberPearl", "AncientCoin", "AncientGemstoneBlack", "AncientGemstoneGreen",
                "AncientGemstoneOrange", "AncientGemstonePurple", "ArmorGoldHeavyChestUncooked", "ArmorGoldHeavyHelmetUncooked", "ArmorGoldHeavyLegsUncooked", "ArmorGoldMageChestUncooked",
                "ArmorGoldMageHelmetUncooked", "ArmorGoldMageLegsUncooked", "ArmorGoldMediumChestUncooked", "ArmorGoldMediumHelmetUncooked", "ArmorGoldMediumLegsUncooked", "AskBladder",
                "AskHide", "AsksvinCarrionNeck", "AsksvinCarrionPelvic", "AsksvinCarrionRibcage", "AsksvinCarrionSkull", "AsksvinMeat",
                "AtgeirGoldUncooked", "AxeGoldUncooked", "AxeHead1", "AxeHead2", "BakedPoteitrUncooked", "BarkaBranch",
                "Barley", "BarleyWineBase", "BattleaxeGoldUncooked", "BeechSeeds", "BellFragment", "Bilebag",
                "BirchSeeds", "BjornHide", "BjornMeat", "BjornPaw", "BlackCore", "BlackMarble",
                "BlackMetal", "BlackMetalScrap", "Blackwood", "BlobVial", "Bloodbag", "BombSiege",
                "BoneFragments", "BoneMawSerpentMeat", "BonemawSerpentScale", "BonemawSerpentTooth", "BowGoldUncooked", "BreadDough",
                "Bronze", "BronzeNails", "BronzeScrap", "BugMeat", "CandleWick", "Carapace",
                "CarrotSeeds", "CelestialFeather", "CeramicPlate", "Chain", "CharcoalResin", "CharredBone",
                "CharredCogwheel", "Charredskull", "ChickenMeat", "Chitin", "Coal", "Coins",
                "Copper", "CopperOre", "CopperScrap", "CrossbowGoldUncooked", "CrownJewel", "Crystal",
                "CuredSquirrelHamstring", "Dandelion", "DeerHide", "DeerMeat", "DvergrKeyFragment", "DvergrNeedle",
                "DyrnwynBladeFragment", "DyrnwynHiltFragment", "DyrnwynTipFragment", "Ectoplasm", "Eitr", "ElakingHairBundle",
                "ElderBark", "Entrails", "FaderDrop", "FaderEmber", "FeastAshlands_Material", "FeastBlackforest_Material",
                "FeastDeepNorth_Material", "FeastMeadows_Material", "FeastMistlands_Material", "FeastMountains_Material", "FeastOceans_Material", "FeastPlains_Material",
                "FeastSwamps_Material", "Feathers", "FineWood", "FirCone", "FirConeFrost", "FireworksRocket_Blue",
                "FireworksRocket_Cyan", "FireworksRocket_Green", "FireworksRocket_Purple", "FireworksRocket_Red", "FireworksRocket_White", "FireworksRocket_Yellow",
                "FishAndBreadUncooked", "FishAnglerRaw", "FishRaw", "Flametal", "FlametalNew", "FlametalOre",
                "FlametalOreNew", "Flax", "Flint", "FragrantBundle", "FreezeGland", "FreshSeaweed",
                "FrostCore", "Frostwood", "FrozenFuel", "FrozenKingDrop", "GemstoneBlue", "GemstoneGreen",
                "GemstoneRed", "GenericMoldUncooked", "GiantBloodSack", "Gold", "GoldOre", "Grausten",
                "GreydwarfEye", "Guck", "HardAntler", "HareMeat", "HoneyGlazedChickenUncooked", "Hook",
                "Ice", "Iron", "IronNails", "IronOre", "Ironpit", "IronScrap",
                "JuteBlue", "JuteRed", "KaleChipsUncooked", "KaleSeeds", "KeysGoldUncooked", "KnifeGoldUncooked",
                "Larva", "LeatherScraps", "Leatherstraps", "LinenThread", "LoxMeat", "LoxPelt",
                "LoxPieUncooked", "MaceGoldUncooked", "MagicallyStuffedShroomUncooked", "Mandible", "MeadBaseBugRepellent", "MeadBaseBzerker",
                "MeadBaseEitrLingering", "MeadBaseEitrMinor", "MeadBaseFrostResist", "MeadBaseHasty", "MeadBaseHealthLingering", "MeadBaseHealthMajor",
                "MeadBaseHealthMedium", "MeadBaseHealthMinor", "MeadBaseLightFoot", "MeadBasePoisonResist", "MeadBaseStaminaLingering", "MeadBaseStaminaMedium",
                "MeadBaseStaminaMinor", "MeadBaseStrength", "MeadBaseSwimmer", "MeadBaseTamer", "MeadBaseTasty", "MeatPlatterUncooked",
                "MechanicalSpring", "MemorialCoal", "MisthareSupremeUncooked", "MoldArmorGoldChest", "MoldArmorGoldHelmet", "MoldArmorGoldLegs",
                "MoldArmorMageChest", "MoldArmorMageHelmet", "MoldArmorMageLegs", "MoldArmormediumChest", "MoldArmorMediumHelmet", "MoldArmorMediumLegs",
                "MoldAtgeir", "MoldAxe", "MoldAxe2H", "MoldBow", "MoldCrossbow", "MoldFistweapon",
                "MoldKeys", "MoldKnife", "MoldMace", "MoldMace2H", "MoldShieldBuckler", "MoldShieldRound",
                "MoldShieldTower", "MoldSmallParts", "MoldSpear", "MoldStafffrostorbs", "MoldStaffOrbofAhri", "MoldStaffspiritcaller",
                "MoldStaffthunderblood", "MoldSword", "MoldSword2H", "MoleClaws", "MoltenCore", "MooseHide",
                "MooseMeat", "MooseSinew", "MorgenHeart", "MorgenSinew", "NeckTail", "Needle",
                "NornThread", "OatSeeds", "Obsidian", "OnionSeeds", "Ooze", "OozeMork",
                "OrbFrostFire", "OrbThunderBlood", "OvenPancakeUncooked", "PineCone", "PiquantPieUncooked", "Pot_Shard_Green",
                "Pot_Shard_Red", "PoteitrSeeds", "PowderedDragonEgg", "ProustitePowder", "PungentPebbles", "QueenBee",
                "QueenDrop", "RawMeat", "Resin", "RoastedCrustPieUncooked", "Root", "RoundLog",
                "Ruby", "Sap", "ScaleHide", "SealBlubber", "SealHide", "SerpentMeat",
                "SerpentScale", "SharpeningStone", "ShieldBucklerGoldUncooked", "ShieldCore", "ShieldRoundGoldUncooked", "ShieldTowerGoldUncooked",
                "Silver", "SilverNecklace", "SilverOre", "SmallPartsGoldUncooked", "Softtissue", "SpearGoldUncooked",
                "SpiceAshlands", "SpiceDeepNorth", "SpiceForests", "SpiceMistlands", "SpiceMountains", "SpiceOceans",
                "SpicePlains", "StaffFrostOrbsUncooked", "StaffOrbofAhriUncooked", "StaffSpiritCallerUncooked", "StaffThunderbloodUncooked", "Stone",
                "StoneRock", "SulfurStone", "SurtlingCore", "SwordGoldUncooked", "Tar", "Thistle",
                "Thunderstone", "Tin", "TinOre", "TrollHide", "Turnip", "TurnipSeeds",
                "UndeadBjornRibcage", "Upgrader0Armor", "Upgrader0Weapon", "Upgrader1Armor", "Upgrader1Weapon", "Upgrader2Armor",
                "Upgrader2Weapon", "Upgrader3Armor", "Upgrader3Weapon", "Upgrader4Armor", "Upgrader4Weapon", "Upgrader5Armor",
                "Upgrader5Weapon", "Upgrader6Armor", "Upgrader6Weapon", "Upgrader7Armor", "Upgrader7Weapon", "VegvisirShard_Bonemass",
                "VikingCupcakeUncooked", "Voidplasm", "VoltureMeat", "Wisp", "WitheredBone", "WolfClaw",
                "WolfFang", "WolfHairBundle", "WolfMeat", "WolfPelt", "Wood", "WrithanRoots",
                "YggdrasilWood", "YmirRemains",
                "BarberKit", "BarleyFlour", "BarrelRings", "DragonTear", "OatFlour", "ScytheHandle", "YagluthDrop");

            // Husbandry & Saddles (6)
            Bind(EquipmentIds.Husbandry,
                "AsksvinEgg", "ChickenEgg", "SaddleAsksvin", "SaddleLox", "SaddleMoose", "VoltureEgg");

            // Keys & Boss Summons (11)
            Bind(EquipmentIds.KeyAndRelic,
                "AncientSeed", "Bell", "BloodGoldKey", "CryptKey", "DragonEgg", "DvergrKey",
                "GoblinTotem", "HatefulBlood", "HildirKey_forestcrypt", "HildirKey_mountaincave", "HildirKey_plainsfortress");

        }

        private static void Bind(string familyId, params string[] prefabNames)
        {
            foreach (var name in prefabNames)
            {
                EquipmentRegistry.BindPrefab(name, familyId);
            }
        }
    }
}
