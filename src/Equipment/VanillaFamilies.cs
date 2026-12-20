#nullable enable
namespace VikingLib.Equipment
{
    /// <summary>
    /// Registers the canonical open family instances for all vanilla Valheim 1.0 item &amp; equipment types.
    /// </summary>
    internal static class VanillaFamilies
    {
        public static void RegisterAll()
        {
            // Melee Weapons
            EquipmentRegistry.RegisterFamily(new MeleeWeaponArchetype(
                EquipmentIds.Sword1H, "1H Sword", Skills.SkillType.Swords, EquipmentIds.Sword1H,
                Handedness.OneHanded, tags: new[] { EquipmentTags.OneHanded }));

            EquipmentRegistry.RegisterFamily(new MeleeWeaponArchetype(
                EquipmentIds.Greatsword2H, "2H Greatsword", Skills.SkillType.Swords, EquipmentIds.Greatsword2H,
                Handedness.TwoHanded, tags: new[] { EquipmentTags.TwoHanded }));

            EquipmentRegistry.RegisterFamily(new MeleeWeaponArchetype(
                EquipmentIds.Axe1H, "1H Axe", Skills.SkillType.Axes, EquipmentIds.Axe1H,
                Handedness.OneHanded, tags: new[] { EquipmentTags.OneHanded, EquipmentTags.Woodcutting }));

            EquipmentRegistry.RegisterFamily(new MeleeWeaponArchetype(
                EquipmentIds.Battleaxe2H, "2H Battleaxe", Skills.SkillType.Axes, EquipmentIds.Battleaxe2H,
                Handedness.TwoHanded, tags: new[] { EquipmentTags.TwoHanded, EquipmentTags.Woodcutting }));

            EquipmentRegistry.RegisterFamily(new MeleeWeaponArchetype(
                EquipmentIds.DualAxes, "Dual Axes", Skills.SkillType.Axes, EquipmentIds.DualAxes,
                Handedness.DualWield, tags: new[] { EquipmentTags.TwoHanded, EquipmentTags.DualWield, EquipmentTags.Woodcutting }));

            EquipmentRegistry.RegisterFamily(new MeleeWeaponArchetype(
                EquipmentIds.Mace1H, "1H Mace / Club", Skills.SkillType.Clubs, EquipmentIds.Mace1H,
                Handedness.OneHanded, tags: new[] { EquipmentTags.OneHanded }));

            EquipmentRegistry.RegisterFamily(new MeleeWeaponArchetype(
                EquipmentIds.Sledge2H, "2H Sledge", Skills.SkillType.Clubs, EquipmentIds.Sledge2H,
                Handedness.TwoHanded, tags: new[] { EquipmentTags.TwoHanded }));

            EquipmentRegistry.RegisterFamily(new MeleeWeaponArchetype(
                EquipmentIds.Polearm, "Polearm (Atgeir)", Skills.SkillType.Polearms, EquipmentIds.Polearm,
                Handedness.TwoHanded, tags: new[] { EquipmentTags.TwoHanded }));

            EquipmentRegistry.RegisterFamily(new MeleeWeaponArchetype(
                EquipmentIds.Spear1H, "1H Spear", Skills.SkillType.Spears, EquipmentIds.Spear1H,
                Handedness.OneHanded, tags: new[] { EquipmentTags.OneHanded }));

            EquipmentRegistry.RegisterFamily(new MeleeWeaponArchetype(
                EquipmentIds.Knife1H, "1H Knife", Skills.SkillType.Knives, EquipmentIds.Knife1H,
                Handedness.OneHanded, tags: new[] { EquipmentTags.OneHanded }));

            EquipmentRegistry.RegisterFamily(new MeleeWeaponArchetype(
                EquipmentIds.DualKnives, "Dual Knives", Skills.SkillType.Knives, EquipmentIds.DualKnives,
                Handedness.DualWield, tags: new[] { EquipmentTags.TwoHanded, EquipmentTags.DualWield }));

            EquipmentRegistry.RegisterFamily(new MeleeWeaponArchetype(
                EquipmentIds.Unarmed, "Unarmed", Skills.SkillType.Unarmed, EquipmentIds.Unarmed,
                Handedness.OneHanded, tags: new[] { EquipmentTags.OneHanded }));

            EquipmentRegistry.RegisterFamily(new MeleeWeaponArchetype(
                EquipmentIds.FistWeapon, "Fist / Claw Weapon", Skills.SkillType.Unarmed, EquipmentIds.FistWeapon,
                Handedness.TwoHanded, tags: new[] { EquipmentTags.TwoHanded, EquipmentTags.DualWield }));

            EquipmentRegistry.RegisterFamily(new MeleeWeaponArchetype(
                EquipmentIds.Pickaxe, "Pickaxe", Skills.SkillType.Pickaxes, EquipmentIds.Pickaxe,
                Handedness.TwoHanded, tags: new[] { EquipmentTags.TwoHanded, EquipmentTags.Mining }));

            EquipmentRegistry.RegisterFamily(new MeleeWeaponArchetype(
                EquipmentIds.Torch, "Torch", Skills.SkillType.Clubs, EquipmentIds.Torch,
                Handedness.OneHanded, tags: new[] { EquipmentTags.OneHanded }));

            // Ranged & Magic Weapons
            EquipmentRegistry.RegisterFamily(new RangedWeaponArchetype(
                EquipmentIds.Bow, "Bow", Skills.SkillType.Bows, EquipmentIds.Bow,
                tags: new[] { EquipmentTags.TwoHanded }));

            EquipmentRegistry.RegisterFamily(new RangedWeaponArchetype(
                EquipmentIds.Crossbow, "Crossbow", Skills.SkillType.Crossbows, EquipmentIds.Crossbow,
                tags: new[] { EquipmentTags.TwoHanded }));

            EquipmentRegistry.RegisterFamily(new ThrownWeaponArchetype(
                EquipmentIds.ThrownWeapon, "Thrown / Bomb", Skills.SkillType.None, EquipmentIds.ThrownWeapon,
                tags: new[] { EquipmentTags.OneHanded }));

            EquipmentRegistry.RegisterFamily(new MagicWeaponArchetype(
                EquipmentIds.Staff, "Staff", Skills.SkillType.ElementalMagic, EquipmentIds.Staff,
                Handedness.TwoHanded, tags: new[] { EquipmentTags.TwoHanded }));

            // Tools & Handhelds
            EquipmentRegistry.RegisterFamily(new ToolArchetype(
                EquipmentIds.BuildTool, "Building / Terrain Tool", Skills.SkillType.None, EquipmentIds.BuildTool,
                Handedness.OneHanded));

            EquipmentRegistry.RegisterFamily(new ToolArchetype(
                EquipmentIds.FarmingTool, "Farming / Harvesting Tool", Skills.SkillType.Farming, EquipmentIds.FarmingTool,
                Handedness.TwoHanded));

            EquipmentRegistry.RegisterFamily(new ToolArchetype(
                EquipmentIds.FishingRod, "Fishing Rod", Skills.SkillType.Fishing, EquipmentIds.FishingRod,
                Handedness.TwoHanded));

            EquipmentRegistry.RegisterFamily(new ToolArchetype(
                EquipmentIds.Novelty, "Light & Novelty", Skills.SkillType.None, EquipmentIds.Novelty,
                Handedness.OneHanded));

            // Shields
            EquipmentRegistry.RegisterFamily(new ShieldArchetype(
                EquipmentIds.Buckler, "Buckler", canParry: true));

            EquipmentRegistry.RegisterFamily(new ShieldArchetype(
                EquipmentIds.RoundShield, "Round Shield", canParry: true));

            EquipmentRegistry.RegisterFamily(new ShieldArchetype(
                EquipmentIds.TowerShield, "Tower Shield", canParry: false));

            // Wearables
            EquipmentRegistry.RegisterFamily(new WearableArchetype(
                EquipmentIds.Armor, "Armor", EquipSlot.Chest));

            EquipmentRegistry.RegisterFamily(new WearableArchetype(
                EquipmentIds.Helmet, "Helmet", EquipSlot.Helmet, tags: new[] { EquipmentTags.SlotHelmet }));

            EquipmentRegistry.RegisterFamily(new WearableArchetype(
                EquipmentIds.ChestArmor, "Chest Armor", EquipSlot.Chest, tags: new[] { EquipmentTags.SlotChest }));

            EquipmentRegistry.RegisterFamily(new WearableArchetype(
                EquipmentIds.LegsArmor, "Leg Armor", EquipSlot.Legs, tags: new[] { EquipmentTags.SlotLegs }));

            EquipmentRegistry.RegisterFamily(new WearableArchetype(
                EquipmentIds.Cape, "Cape", EquipSlot.Cape, tags: new[] { EquipmentTags.SlotCape }));

            EquipmentRegistry.RegisterFamily(new UtilityArchetype(
                EquipmentIds.Utility, "Utility", tags: new[] { EquipmentTags.SlotUtility }));

            EquipmentRegistry.RegisterFamily(new TrinketArchetype(
                EquipmentIds.Trinket, "Trinket", tags: new[] { EquipmentTags.SlotTrinket }));

            // Non-Equippables
            EquipmentRegistry.RegisterFamily(new FoodArchetype(
                EquipmentIds.Food, "Food", tags: new[] { EquipmentTags.Food }));

            EquipmentRegistry.RegisterFamily(new MeadArchetype(
                EquipmentIds.Mead, "Mead / Potion", tags: new[] { EquipmentTags.Mead }));

            EquipmentRegistry.RegisterFamily(new ConsumableArchetype(
                EquipmentIds.ConsumableMisc, "Other Consumable"));

            EquipmentRegistry.RegisterFamily(new AmmoArchetype(
                EquipmentIds.Arrow, "Arrow", tags: new[] { EquipmentTags.Arrow }));

            EquipmentRegistry.RegisterFamily(new AmmoArchetype(
                EquipmentIds.Bolt, "Bolt", tags: new[] { EquipmentTags.Bolt }));

            EquipmentRegistry.RegisterFamily(new AmmoArchetype(
                EquipmentIds.TurretAmmo, "Turret Ammo", tags: new[] { EquipmentTags.Bolt }));

            EquipmentRegistry.RegisterFamily(new ResourceArchetype(
                EquipmentIds.FishingBait, "Fishing Bait", isStackable: true));

            EquipmentRegistry.RegisterFamily(new ResourceArchetype(
                EquipmentIds.Material, "Material", isStackable: true));

            EquipmentRegistry.RegisterFamily(new ResourceArchetype(
                EquipmentIds.Husbandry, "Husbandry / Saddle", isStackable: true));

            EquipmentRegistry.RegisterFamily(new ResourceArchetype(
                EquipmentIds.KeyAndRelic, "Key / Boss Summon", isStackable: true));

            EquipmentRegistry.RegisterFamily(new ResourceArchetype(
                EquipmentIds.Trophy, "Trophy", isStackable: true, tags: new[] { EquipmentTags.Trophy }));

            EquipmentRegistry.RegisterFamily(new ResourceArchetype(
                EquipmentIds.Misc, "Misc", isStackable: true));
        }
    }
}
