#nullable enable
namespace VikingLib.Equipment
{
    /// <summary>
    /// Canonical string identifiers for all vanilla Valheim 1.0 item and equipment families.
    /// </summary>
    public static class EquipmentIds
    {
        // Melee Weapons
        public const string Sword1H = "sword_1h";
        public const string Greatsword2H = "greatsword_2h";
        public const string Axe1H = "axe_1h";
        public const string Battleaxe2H = "battleaxe_2h";
        public const string DualAxes = "dual_axes";
        public const string Mace1H = "mace_1h";
        public const string Sledge2H = "sledge_2h";
        public const string Polearm = "polearm";
        public const string Spear1H = "spear_1h";
        public const string Knife1H = "knife_1h";
        public const string DualKnives = "dual_knives";
        public const string Unarmed = "unarmed";
        public const string FistWeapon = "fist_weapon";
        public const string Pickaxe = "pickaxe";
        public const string Torch = "torch";

        // Ranged & Magic Weapons
        public const string Bow = "bow";
        public const string Crossbow = "crossbow";
        public const string ThrownWeapon = "thrown_weapon";
        public const string Staff = "staff";

        // Tools & Handhelds
        public const string BuildTool = "tool_build";
        public const string FarmingTool = "tool_farming";
        public const string FishingRod = "tool_fishing";
        public const string Novelty = "tool_novelty";

        // Shields
        public const string Buckler = "shield_buckler";
        public const string RoundShield = "shield_round";
        public const string TowerShield = "shield_tower";

        // Wearables
        public const string Armor = "wearable_armor";
        public const string Helmet = "wearable_helmet";
        public const string ChestArmor = "wearable_chest";
        public const string LegsArmor = "wearable_legs";
        public const string Cape = "wearable_cape";
        public const string Utility = "wearable_utility";
        public const string Trinket = "wearable_trinket";

        // Non-Equippables
        public const string Food = "consumable_food";
        public const string Mead = "consumable_mead";
        public const string ConsumableMisc = "consumable_misc";
        public const string Arrow = "ammo_arrow";
        public const string Bolt = "ammo_bolt";
        public const string TurretAmmo = "ammo_turret";
        public const string FishingBait = "resource_fishing_bait";
        public const string Material = "resource_material";
        public const string Husbandry = "resource_husbandry";
        public const string KeyAndRelic = "resource_key_relic";
        public const string Trophy = "resource_trophy";
        public const string Misc = "resource_misc";
    }

    /// <summary>
    /// Orthogonal capability and classification tags for <see cref="ItemArchetype"/>.
    /// </summary>
    public static class EquipmentTags
    {
        public const string Melee = "melee";
        public const string Ranged = "ranged";
        public const string Magic = "magic";
        public const string OneHanded = "one_handed";
        public const string TwoHanded = "two_handed";
        public const string DualWield = "dual_wield";
        public const string Offhand = "offhand";
        public const string Woodcutting = "woodcutting";
        public const string Mining = "mining";
        public const string ParryCapable = "parry_capable";

        public const string SlotHelmet = "slot_helmet";
        public const string SlotChest = "slot_chest";
        public const string SlotLegs = "slot_legs";
        public const string SlotCape = "slot_cape";
        public const string SlotUtility = "slot_utility";
        public const string SlotTrinket = "slot_trinket";

        public const string Food = "food";
        public const string Mead = "mead";
        public const string Arrow = "arrow";
        public const string Bolt = "bolt";
        public const string Trophy = "trophy";
        public const string Legacy = "legacy";
    }
}
