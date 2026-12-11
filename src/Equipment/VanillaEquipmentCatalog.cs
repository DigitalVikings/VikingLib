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
                "KnifeFlint", "KnifeCopper", "KnifeChitin", "KnifeSilver", "KnifeBlackMetal", "KnifeButcher",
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

            // Torches & Lanterns
            Bind(EquipmentIds.Torch, "Torch", "TorchMist", "Lantern", "Lantern_DN", "Lantern_hooded", "Sparkler");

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

            // Tools & Misc Handhelds
            Bind(EquipmentIds.BuildTool, "Hammer", "Hoe", "Cultivator", "Feaster");
            Bind(EquipmentIds.FarmingTool, "Scythe");
            Bind(EquipmentIds.FishingRod, "FishingRod");
            Bind(EquipmentIds.Misc,
                "Shovel", "Snowball", "SnowballBig", "Tankard", "Tankard_dvergr", "TankardAnniversary", "TankardOdin",
                "BombBile", "BombBlob_Frost", "BombBlob_Lava", "BombBlob_Morkhalla", "BombBlob_Poison",
                "BombBlob_PoisonElite", "BombBlob_Tar", "BombDynamite", "BombLava", "BombOoze", "BombSmoke");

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
