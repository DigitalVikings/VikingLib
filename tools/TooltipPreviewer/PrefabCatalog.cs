using System;
using System.Collections.Generic;

namespace TooltipPreviewer
{
    public enum PrefabCategory
    {
        Sword1H,
        Knife,
        Battleaxe2H,
        TowerShield,
        Armor,
        Food,
        Bow,
        Resource
    }

    public sealed class DamageProfile
    {
        public float Slash { get; init; }
        public float Pierce { get; init; }
        public float Blunt { get; init; }
        public float Spirit { get; init; }
        public float Poison { get; init; }
        public float Chop { get; init; }
        public float Pickaxe { get; init; }

        public float Total => Slash + Pierce + Blunt + Spirit + Poison;

        public DamageProfile ScaledByQuality(DamageProfile perLevel, int quality)
        {
            int bonusLevels = Math.Max(0, quality - 1);
            return new DamageProfile
            {
                Slash = Slash + perLevel.Slash * bonusLevels,
                Pierce = Pierce + perLevel.Pierce * bonusLevels,
                Blunt = Blunt + perLevel.Blunt * bonusLevels,
                Spirit = Spirit + perLevel.Spirit * bonusLevels,
                Poison = Poison + perLevel.Poison * bonusLevels,
                Chop = Chop + perLevel.Chop * bonusLevels,
                Pickaxe = Pickaxe + perLevel.Pickaxe * bonusLevels
            };
        }
    }

    public sealed class AttackCombo
    {
        public string Name { get; init; } = string.Empty;
        public string ShortTag { get; init; } = string.Empty;
        public string Pattern { get; init; } = string.Empty;
        public float DamageMultiplier { get; init; } = 1f;
        public float StaminaCost { get; init; }
        public float ArcDegrees { get; init; } = 90f;
        public float ReachMeters { get; init; } = 2.4f;
        public float StaggerMult { get; init; } = 1.0f;
        public float CleavePct { get; init; } = 75f;
        public float SpeedMult { get; init; } = 1.0f;
        public string? DamageIconId { get; init; }
        public string? Note { get; init; }
    }

    /// <summary>
    /// Static ObjectDB / <c>ItemDrop.ItemData.SharedData</c> equivalent for offline tooltip previewing.
    /// </summary>
    public sealed class PrefabDef
    {
        public string PrefabId { get; init; } = string.Empty;
        public string DisplayName { get; init; } = string.Empty;
        public string Subtitle { get; init; } = string.Empty;
        public PrefabCategory Category { get; init; }
        public string IconId { get; init; } = "placeholder";
        public string FlavorText { get; init; } = string.Empty;

        public int MaxQuality { get; init; } = 1;
        public int MaxStack { get; init; } = 1;
        public float Weight { get; init; }
        public bool Teleportable { get; init; } = true;

        public float BaseDurability { get; init; }
        public float DurabilityPerLevel { get; init; }

        public DamageProfile BaseDamage { get; init; } = new();
        public DamageProfile DamagePerLevel { get; init; } = new();
        public float Knockback { get; init; }
        public float BackstabBonus { get; init; } = 1f;

        public float BlockPower { get; init; }
        public float BlockPowerPerLevel { get; init; }
        public float ParryBonus { get; init; } = 1f;

        public float Armor { get; init; }
        public float ArmorPerLevel { get; init; }
        public float MovementModifier { get; init; }

        public float FoodHp { get; init; }
        public float FoodStamina { get; init; }
        public float FoodDurationSec { get; init; }
        public float FoodRegenHp { get; init; }

        public float DrawStaminaPerSec { get; init; }
        public string? SkillName { get; init; }
        public bool SilverForged { get; init; }

        public IReadOnlyList<AttackCombo> AttackCombos { get; init; } = Array.Empty<AttackCombo>();

        public float GetMaxDurability(int quality) =>
            BaseDurability + DurabilityPerLevel * Math.Max(0, quality - 1);

        public float GetBlockPower(int quality) =>
            BlockPower + BlockPowerPerLevel * Math.Max(0, quality - 1);

        public float GetArmor(int quality) =>
            Armor + ArmorPerLevel * Math.Max(0, quality - 1);
    }

    /// <summary>
    /// Static ObjectDB fixture holding authentic Valheim prefab definitions.
    /// </summary>
    public static class PrefabCatalog
    {
        private static readonly Dictionary<string, PrefabDef> _defs = new(StringComparer.OrdinalIgnoreCase)
        {
            ["SwordSilver"] = new PrefabDef
            {
                PrefabId = "SwordSilver",
                DisplayName = "Silver Sword",
                Subtitle = "One-Handed Sword",
                Category = PrefabCategory.Sword1H,
                IconId = "sword_silver",
                FlavorText = "Purest silver, nothing unclean can abide its touch.",
                MaxQuality = 4,
                Weight = 1.0f,
                Teleportable = true,
                BaseDurability = 200f,
                DurabilityPerLevel = 50f,
                BaseDamage = new DamageProfile { Slash = 75f, Spirit = 30f },
                DamagePerLevel = new DamageProfile { Slash = 6f, Spirit = 5f },
                Knockback = 40f,
                BackstabBonus = 3f,
                BlockPower = 43f,
                BlockPowerPerLevel = 0f,
                ParryBonus = 2f,
                MovementModifier = -0.05f,
                SkillName = "Swords",
                SilverForged = true,
                AttackCombos = new[]
                {
                    new AttackCombo { Name = "Slash Combo 1–2", ShortTag = "1–2", Pattern = "Horizontal Sweeps", DamageMultiplier = 1.0f, StaminaCost = 14f, ArcDegrees = 120f, ReachMeters = 2.4f, StaggerMult = 1.0f, CleavePct = 75f, SpeedMult = 1.10f, DamageIconId = "slash" },
                    new AttackCombo { Name = "Finisher 3", ShortTag = "3", Pattern = "Heavy Diagonal", DamageMultiplier = 2.0f, StaminaCost = 14f, ArcDegrees = 100f, ReachMeters = 2.5f, StaggerMult = 1.5f, CleavePct = 75f, SpeedMult = 0.90f, DamageIconId = "slash" },
                    new AttackCombo { Name = "Secondary Thrust", ShortTag = "Sec", Pattern = "Lunging Stab", DamageMultiplier = 3.0f, StaminaCost = 28f, ArcDegrees = 30f, ReachMeters = 3.1f, StaggerMult = 2.0f, CleavePct = 0f, SpeedMult = 0.80f, DamageIconId = "pierce" }
                }
            },
            ["KnifeBlackmetal"] = new PrefabDef
            {
                PrefabId = "KnifeBlackmetal",
                DisplayName = "Blackmetal Knife",
                Subtitle = "Knife",
                Category = PrefabCategory.Knife,
                IconId = "knife_blackmetal",
                FlavorText = "A dark, wickedly sharp blade balanced for silent strikes.",
                MaxQuality = 4,
                Weight = 0.3f,
                Teleportable = true,
                BaseDurability = 200f,
                DurabilityPerLevel = 50f,
                BaseDamage = new DamageProfile { Slash = 18f, Pierce = 18f },
                DamagePerLevel = new DamageProfile { Slash = 2f, Pierce = 2f },
                Knockback = 12f,
                BackstabBonus = 6f,
                BlockPower = 24f,
                BlockPowerPerLevel = 0f,
                ParryBonus = 4f,
                SkillName = "Knives",
                AttackCombos = new[]
                {
                    new AttackCombo { Name = "Primary", ShortTag = "1–2", Pattern = "Quick Slashes", DamageMultiplier = 1.0f, StaminaCost = 6f, ArcDegrees = 90f, ReachMeters = 1.8f, StaggerMult = 1.0f, CleavePct = 50f, SpeedMult = 1.35f, DamageIconId = "slash" },
                    new AttackCombo { Name = "Primary", ShortTag = "1–2", Pattern = "Quick Slashes", DamageMultiplier = 1.0f, StaminaCost = 6f, ArcDegrees = 90f, ReachMeters = 1.8f, StaggerMult = 1.0f, CleavePct = 50f, SpeedMult = 1.35f, DamageIconId = "slash" },
                    new AttackCombo { Name = "Finisher", ShortTag = "3", Pattern = "Reverse-Grip Thrust", DamageMultiplier = 2.0f, StaminaCost = 6f, ArcDegrees = 60f, ReachMeters = 2.0f, StaggerMult = 1.5f, CleavePct = 0f, SpeedMult = 1.15f, DamageIconId = "pierce" },
                    new AttackCombo { Name = "Secondary", ShortTag = "Sec", Pattern = "Lunge", DamageMultiplier = 3.0f, StaminaCost = 18f, ArcDegrees = 35f, ReachMeters = 2.8f, StaggerMult = 2.0f, CleavePct = 0f, SpeedMult = 1.00f, DamageIconId = "pierce" }
                }
            },
            ["SwordBronze"] = new PrefabDef
            {
                PrefabId = "SwordBronze",
                DisplayName = "Bronze Sword",
                Subtitle = "One-Handed Sword",
                Category = PrefabCategory.Sword1H,
                IconId = "sword_bronze",
                FlavorText = "A hero's sidearm, cast in gleaming bronze.",
                MaxQuality = 4,
                Weight = 0.8f,
                Teleportable = true,
                BaseDurability = 200f,
                DurabilityPerLevel = 50f,
                BaseDamage = new DamageProfile { Slash = 35f },
                DamagePerLevel = new DamageProfile { Slash = 6f },
                Knockback = 40f,
                BackstabBonus = 3f,
                BlockPower = 15f,
                BlockPowerPerLevel = 0f,
                ParryBonus = 2f,
                SkillName = "Swords",
                AttackCombos = new[]
                {
                    new AttackCombo { Name = "Slash Combo 1–2", ShortTag = "1–2", Pattern = "Horizontal Sweeps", DamageMultiplier = 1.0f, StaminaCost = 8f, ArcDegrees = 120f, ReachMeters = 2.4f, StaggerMult = 1.0f, CleavePct = 75f, SpeedMult = 1.15f, DamageIconId = "slash" },
                    new AttackCombo { Name = "Finisher 3", ShortTag = "3", Pattern = "Heavy Diagonal", DamageMultiplier = 2.0f, StaminaCost = 8f, ArcDegrees = 100f, ReachMeters = 2.5f, StaggerMult = 1.5f, CleavePct = 75f, SpeedMult = 0.92f, DamageIconId = "slash" },
                    new AttackCombo { Name = "Secondary Thrust", ShortTag = "Sec", Pattern = "Lunging Stab", DamageMultiplier = 3.0f, StaminaCost = 16f, ArcDegrees = 30f, ReachMeters = 3.0f, StaggerMult = 2.0f, CleavePct = 0f, SpeedMult = 0.82f, DamageIconId = "pierce" }
                }
            },
            ["BattleaxeBlackmetal"] = new PrefabDef
            {
                PrefabId = "BattleaxeBlackmetal",
                DisplayName = "Blackmetal Battleaxe",
                Subtitle = "Two-Handed Cleaver",
                Category = PrefabCategory.Battleaxe2H,
                IconId = "battleaxe_blackmetal",
                FlavorText = "A brutal crescent of dark-forged iron, balanced for wide cleaves.",
                MaxQuality = 4,
                Weight = 2.5f,
                Teleportable = true,
                BaseDurability = 250f,
                DurabilityPerLevel = 50f,
                BaseDamage = new DamageProfile { Slash = 105f, Chop = 40f },
                DamagePerLevel = new DamageProfile { Slash = 6f },
                Knockback = 70f,
                BackstabBonus = 3f,
                BlockPower = 52f,
                BlockPowerPerLevel = 0f,
                ParryBonus = 2f,
                MovementModifier = -0.15f,
                SkillName = "Axes",
                AttackCombos = new[]
                {
                    new AttackCombo { Name = "Cleave Combo 1–2", ShortTag = "1–2", Pattern = "Wide Sweeps", DamageMultiplier = 1.0f, StaminaCost = 18f, ArcDegrees = 160f, ReachMeters = 2.8f, StaggerMult = 1.5f, CleavePct = 100f, SpeedMult = 0.85f, DamageIconId = "slash" },
                    new AttackCombo { Name = "Overhead 3", ShortTag = "3", Pattern = "Crushing Chop", DamageMultiplier = 1.5f, StaminaCost = 18f, ArcDegrees = 90f, ReachMeters = 2.9f, StaggerMult = 2.0f, CleavePct = 100f, SpeedMult = 0.75f, DamageIconId = "slash" },
                    new AttackCombo { Name = "Haft Poke", ShortTag = "Sec", Pattern = "Interrupt Jab", DamageMultiplier = 0.5f, StaminaCost = 10f, ArcDegrees = 35f, ReachMeters = 2.2f, StaggerMult = 2.5f, CleavePct = 0f, SpeedMult = 1.30f, DamageIconId = "blunt" }
                }
            },
            ["ShieldBlackmetalTower"] = new PrefabDef
            {
                PrefabId = "ShieldBlackmetalTower",
                DisplayName = "Blackmetal Tower Shield",
                Subtitle = "Tower Shield",
                Category = PrefabCategory.TowerShield,
                IconId = "shield_blackmetal_tower",
                FlavorText = "A wall of dark iron forged to break charges rather than turn blades.",
                MaxQuality = 3,
                Weight = 5.0f,
                Teleportable = true,
                BaseDurability = 250f,
                DurabilityPerLevel = 50f,
                Knockback = 100f,
                BlockPower = 105f,
                BlockPowerPerLevel = 6f,
                ParryBonus = 1.0f,
                MovementModifier = -0.20f,
                SkillName = "Blocking"
            },
            ["ArmorPaddedCuirass"] = new PrefabDef
            {
                PrefabId = "ArmorPaddedCuirass",
                DisplayName = "Padded Cuirass",
                Subtitle = "Chest Armor",
                Category = PrefabCategory.Armor,
                IconId = "armor_padded_cuirass",
                FlavorText = "Finely wrought iron plates quilted over thick linen.",
                MaxQuality = 4,
                Weight = 10.0f,
                Teleportable = true,
                BaseDurability = 1000f,
                DurabilityPerLevel = 200f,
                Armor = 26f,
                ArmorPerLevel = 2f,
                MovementModifier = -0.05f
            },
            ["BloodPudding"] = new PrefabDef
            {
                PrefabId = "BloodPudding",
                DisplayName = "Blood Pudding",
                Subtitle = "Plains Provision",
                Category = PrefabCategory.Food,
                IconId = "food_blood_pudding",
                FlavorText = "Rich, dark, and sustaining. Not for the faint of stomach.",
                MaxQuality = 1,
                MaxStack = 10,
                Weight = 1.0f,
                Teleportable = true,
                FoodHp = 25f,
                FoodStamina = 75f,
                FoodDurationSec = 1800f,
                FoodRegenHp = 2f
            },
            ["BowDraugrFang"] = new PrefabDef
            {
                PrefabId = "BowDraugrFang",
                DisplayName = "Draugr Fang",
                Subtitle = "Longbow",
                Category = PrefabCategory.Bow,
                IconId = "bow_draugr_fang",
                FlavorText = "Sinew and ancient wood, weeping a virulent green venom.",
                MaxQuality = 4,
                Weight = 1.5f,
                Teleportable = true,
                BaseDurability = 100f,
                DurabilityPerLevel = 50f,
                BaseDamage = new DamageProfile { Pierce = 47f, Poison = 5f },
                DamagePerLevel = new DamageProfile { Pierce = 3f, Poison = 5f },
                Knockback = 20f,
                BackstabBonus = 3f,
                BlockPower = 12f,
                DrawStaminaPerSec = 10f,
                SkillName = "Bows",
                SilverForged = true,
                AttackCombos = new[]
                {
                    new AttackCombo { Name = "Snap Shot", ShortTag = "1–2", Pattern = "Partial Draw", DamageMultiplier = 0.6f, StaminaCost = 6f, ArcDegrees = 18f, ReachMeters = 18.0f, StaggerMult = 0.6f, CleavePct = 0f, SpeedMult = 1.40f, DamageIconId = "pierce" },
                    new AttackCombo { Name = "Full Draw", ShortTag = "Sec", Pattern = "Max Tension", DamageMultiplier = 1.0f, StaminaCost = 12f, ArcDegrees = 10f, ReachMeters = 32.0f, StaggerMult = 1.2f, CleavePct = 0f, SpeedMult = 0.85f, DamageIconId = "pierce" }
                }
            },
            ["SilverOre"] = new PrefabDef
            {
                PrefabId = "SilverOre",
                DisplayName = "Silver Ore",
                Subtitle = "Raw Metal",
                Category = PrefabCategory.Resource,
                IconId = "ore_silver",
                FlavorText = "Unrefined silver vein ore, heavy with mountain stone.",
                MaxQuality = 1,
                MaxStack = 30,
                Weight = 14.0f,
                Teleportable = false
            }
        };

        public static PrefabDef GetRequired(string prefabId)
        {
            if (_defs.TryGetValue(prefabId, out var def)) return def;
            throw new KeyNotFoundException($"Unknown prefab '{prefabId}' in PrefabCatalog.");
        }
    }
}
