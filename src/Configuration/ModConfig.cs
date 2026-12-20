using BepInEx.Configuration;
using UnityEngine;
using VikingLib.Combat.Telemetry;

namespace VikingLib.Configuration
{
    public enum StaminaRegenMode
    {
        Vanilla = 0,
        Flat = 1,
        AlwaysOn = 2,
        Custom = 3
    }

    public static class ModConfig
    {
        public static ConfigEntry<bool> ModEnabled { get; private set; } = null!;
        public static ConfigEntry<bool> CustomTooltipEnabled { get; private set; } = null!;
        public static ConfigEntry<KeyCode> TooltipExpandKey { get; private set; } = null!;
        public static ConfigEntry<TooltipExpandBehavior> TooltipExpandBehavior { get; private set; } = null!;
        public static ConfigEntry<bool> PersistStatusEffectsAcrossLogout { get; private set; } = null!;
        public static bool IsTooltipToggleActive { get; set; } = false;
        public static ConfigEntry<DamageLoggingMode> LoggingMode { get; private set; } = null!;
        public static ConfigEntry<DamageLogFormat> LogFormat { get; private set; } = null!;
        public static ConfigEntry<bool> ShowCombatChatFeedback { get; private set; } = null!;
        public static ConfigEntry<float> DefaultPlayerCritChance { get; private set; } = null!;
        public static ConfigEntry<float> DefaultCritMultiplier { get; private set; } = null!;
        public static ConfigEntry<CleaveScalingMode> CleaveMode { get; private set; } = null!;
        public static ConfigEntry<bool> TerrainReducesCleaveDamage { get; private set; } = null!;
        public static ConfigEntry<ArmorMitigationModel> ArmorModel { get; private set; } = null!;
        public static ConfigEntry<float> ArmorScaleConstant { get; private set; } = null!;
        public static ConfigEntry<float> ElementalArmorAbsorptionRatio { get; private set; } = null!;
        public static ConfigEntry<bool> EnableCharacterStats { get; private set; } = null!;
        public static ConfigEntry<float> HealthRegenCombatDelay { get; private set; } = null!;
        public static ConfigEntry<float> HealthRegenCombatCooldownMultiplier { get; private set; } = null!;
        public static ConfigEntry<StaminaRegenMode> StaminaRegenPreset { get; private set; } = null!;
        public static ConfigEntry<float> StaminaRegenBase { get; private set; } = null!;
        public static ConfigEntry<float> StaminaRegenLowMultiplier { get; private set; } = null!;
        public static ConfigEntry<float> StaminaRegenLockoutDelay { get; private set; } = null!;
        public static ConfigEntry<bool> ShowStatsInGlossary { get; private set; } = null!;
        public static ConfigEntry<float> GlossaryRefreshInterval { get; private set; } = null!;
        public static ConfigEntry<bool> StaggerOverhaulEnabled { get; private set; } = null!;
        public static ConfigEntry<bool> EnemyPhysicalInflictsStagger { get; private set; } = null!;
        public static ConfigEntry<bool> EnablePiercePrecision { get; private set; } = null!;
        public static ConfigEntry<bool> EnableSlashBleed { get; private set; } = null!;
        public static ConfigEntry<StaggerBarDisplayMode> EnemyStaggerBarMode { get; private set; } = null!;
        public static ConfigEntry<float> PiercePrecisionMultiplier { get; private set; } = null!;
        public static ConfigEntry<float> SlashBleedPercent { get; private set; } = null!;
        public static ConfigEntry<BleedRefreshModel> BleedRefreshMode { get; private set; } = null!;
        public static ConfigEntry<BleedRefreshModel> BleedRefreshModel => BleedRefreshMode;
        public static ConfigEntry<float> BleedMaxDpsAbsolute { get; private set; } = null!;
        public static ConfigEntry<float> BleedMaxDpsMaxHealthRatio { get; private set; } = null!;
        public static ConfigEntry<float> StaggerLingerSeconds { get; private set; } = null!;
        public static ConfigEntry<float> StaggerDecayRate { get; private set; } = null!;
        public static ConfigEntry<float> StaggerDropoffSeconds { get; private set; } = null!;
        public static ConfigEntry<float> StaggerThresholdMultiplier { get; private set; } = null!;
        public static ConfigEntry<float> CreatureStaggerCoefficient { get; private set; } = null!;
        public static ConfigEntry<float> StaggerDurationSeconds { get; private set; } = null!;
        public static ConfigEntry<bool> ShieldPoiseRetaliationEnabled { get; private set; } = null!;
        public static ConfigEntry<float> ShieldBlockPoiseRatio { get; private set; } = null!;
        public static ConfigEntry<float> ShieldParryPoiseMultiplier { get; private set; } = null!;
        public static ConfigEntry<StaggerBarDisplayMode> EnemyStatusEffectsMode { get; private set; } = null!;
        public static ConfigEntry<bool> EnemyStatusEffectsShowText { get; private set; } = null!;
        public static ConfigEntry<bool> LogDropYields { get; private set; } = null!;
        public static ConfigEntry<bool> DossiersInCompendiumEnabled { get; private set; } = null!;
        public static ConfigEntry<bool> DossiersRequireTrophy { get; private set; } = null!;

        // 10 - VikingHub UI
        public static ConfigEntry<HubThemePreset> HubTheme { get; private set; } = null!;
        public static ConfigEntry<KeyboardShortcut> HubToggleHotkey { get; private set; } = null!;
        public static ConfigEntry<bool> EnableBackdropBlur { get; private set; } = null!;
        public static ConfigEntry<bool> PauseInSingleplayer { get; private set; } = null!;
        public static ConfigEntry<HubFontPreset> HubFont { get; private set; } = null!;
        public static ConfigEntry<bool> EnableLayoutValidator { get; private set; } = null!;
        public static event System.Action? OnHubAppearanceChanged;

        public static void Init(ConfigFile config)
        {
            var orphanedEntries = ConfigHelper.GetOrphanedEntries(config);
            bool migratedAny = false;

            ModEnabled = ConfigHelper.Bind(
                config,
                "01 - General",
                "Enabled",
                true,
                "Master switch to enable or disable all features of VikingLib.",
                orphanedEntries,
                ref migratedAny,
                order: 100,
                isAdminOnly: true,
                legacySections: "1 - General"
            );

            CustomTooltipEnabled = ConfigHelper.Bind(
                config,
                "01 - General",
                "CustomTooltipEnabled",
                true,
                "If true, item tooltips display practical damage ranges calculated through VikingLib's modifier pipeline instead of vanilla's format.",
                orphanedEntries,
                ref migratedAny,
                order: 95,
                isAdminOnly: false,
                legacySections: "1 - General"
            );

            TooltipExpandKey = ConfigHelper.Bind(
                config,
                "01 - General",
                "TooltipExpandKey",
                KeyCode.LeftShift,
                "Key to hold to expand the attack and combo scaling breakdown table on weapon tooltips. Default is LeftShift.",
                orphanedEntries,
                ref migratedAny,
                order: 93,
                isAdminOnly: false,
                legacySections: "1 - General"
            );

            TooltipExpandBehavior = ConfigHelper.Bind(
                config,
                "01 - General",
                "TooltipExpandBehavior",
                Configuration.TooltipExpandBehavior.Toggle,
                "Behavior of the TooltipExpandKey: 'Hold' displays the extended combat matrix while key is pressed down; 'Toggle' flips the view between standard and extended with each key press.",
                orphanedEntries,
                ref migratedAny,
                order: 92,
                isAdminOnly: false,
                legacySections: "1 - General"
            );

            PersistStatusEffectsAcrossLogout = ConfigHelper.Bind(
                config,
                "01 - General",
                "PersistStatusEffectsAcrossLogout",
                true,
                "If true, preserves active temporary status effects (Forsaken powers, meads, potions, and custom VikingLib buffs) across world logout and reconnection.",
                orphanedEntries,
                ref migratedAny,
                order: 91,
                isAdminOnly: false,
                legacySections: "1 - General"
            );

            LoggingMode = ConfigHelper.Bind(
                config,
                "02 - Telemetry",
                "DamageLoggingMode",
                DamageLoggingMode.PlayerOnly,
                "Combat inspection logging mode. PlayerOnly logs all hits involving the local player to the BepInEx console. AllCombat logs all hits. Off disables logging with zero overhead.",
                orphanedEntries,
                ref migratedAny,
                order: 90,
                isAdminOnly: false,
                legacySections: "2 - Telemetry"
            );

            LogFormat = ConfigHelper.Bind(
                config,
                "02 - Telemetry",
                "DamageLogFormat",
                DamageLogFormat.Tree,
                "Visual style for combat inspection telemetry. Tree = hierarchical breakdown with indented tier sub-nodes; Compact = dense one-line tier summaries; Audit = itemized receipt card.",
                orphanedEntries,
                ref migratedAny,
                order: 88,
                isAdminOnly: false,
                legacySections: "2 - Telemetry"
            );

            ShowCombatChatFeedback = ConfigHelper.Bind(
                config,
                "02 - Telemetry",
                "ShowCombatChatFeedback",
                false,
                "If true, shows a concise one-line damage summary in the top-left HUD message when the player deals damage.",
                orphanedEntries,
                ref migratedAny,
                order: 85,
                isAdminOnly: false,
                legacySections: "2 - Telemetry"
            );

            LogDropYields = ConfigHelper.Bind(
                config,
                "02 - Telemetry",
                "LogDropYields",
                true,
                "If true, logs extra drop yield calculations, bonus roll chances, and roll outcomes to the BepInEx console when items are dropped or gathered with an active yield multiplier.",
                orphanedEntries,
                ref migratedAny,
                order: 84,
                isAdminOnly: false,
                legacySections: "2 - Telemetry"
            );

            DefaultPlayerCritChance = ConfigHelper.Bind(
                config,
                "03 - Combat Defaults",
                "DefaultPlayerCritChance",
                0.0f,
                "Base critical strike chance for players (0.0 = 0%). Defaults to 0% to match vanilla. Can be raised if random crits are desired.",
                orphanedEntries,
                ref migratedAny,
                order: 80,
                acceptableValues: new AcceptableValueRange<float>(0f, 1f),
                isAdminOnly: true,
                legacySections: "3 - Combat Defaults"
            );

            DefaultCritMultiplier = ConfigHelper.Bind(
                config,
                "03 - Combat Defaults",
                "DefaultCritMultiplier",
                2.0f,
                "Base damage multiplier applied on a critical strike (e.g. 2.0 = 200% damage). Used for random crits, stagger punishes, and sneak attacks.",
                orphanedEntries,
                ref migratedAny,
                order: 75,
                acceptableValues: new AcceptableValueRange<float>(1.0f, 5.0f),
                isAdminOnly: true,
                legacySections: "3 - Combat Defaults"
            );

            CleaveMode = ConfigHelper.Bind(
                config,
                "03 - Combat Defaults",
                "CleaveScalingMode",
                CleaveScalingMode.Geometric,
                "Multi-target damage scaling formula. Geometric = Target 0 takes 100%, Target 1 takes Cleave, Target 2 takes Cleave^2 in blade sweep order. Continuous = 1 / (Cleave + (1 - Cleave) * N). Vanilla = legacy 4 / (3 * N).",
                orphanedEntries,
                ref migratedAny,
                order: 70,
                isAdminOnly: true,
                legacySections: "3 - Combat Defaults"
            );

            TerrainReducesCleaveDamage = ConfigHelper.Bind(
                config,
                "03 - Combat Defaults",
                "TerrainReducesCleaveDamage",
                true,
                "If true, melee attacks that collide with terrain/ground count the terrain as a hit target in multi-target scaling, reducing damage to subsequent targets in the swing (vanilla behavior). If false, terrain collisions still occur and log telemetry, but do not reduce damage to enemies or objects.",
                orphanedEntries,
                ref migratedAny,
                order: 68,
                isAdminOnly: true,
                legacySections: "3 - Combat Defaults"
            );

            ArmorModel = ConfigHelper.Bind(
                config,
                "03 - Combat Defaults",
                "ArmorMitigationModel",
                ArmorMitigationModel.LinearEHP,
                "Physical armor mitigation model. LinearEHP: Asymptotic linear effective health scaling (Damage = Incoming / (1 + Armor / K + Eff)). VanillaPiecewise: Native piecewise threshold scaling (Damage = Incoming^2 / (4*Armor) or Incoming - Armor).",
                orphanedEntries,
                ref migratedAny,
                order: 67,
                isAdminOnly: true,
                legacySections: "3 - Combat Defaults"
            );

            ArmorScaleConstant = ConfigHelper.Bind(
                config,
                "03 - Combat Defaults",
                "ArmorScaleConstant",
                60.0f,
                "Armor scale constant K used in LinearEHP mitigation mode (BaseEff = EffectiveArmor / K). Default 60 means 60 armor grants +100% effective HP against physical damage (50% damage reduction).",
                orphanedEntries,
                ref migratedAny,
                order: 66,
                acceptableValues: new AcceptableValueRange<float>(1.0f, 500.0f),
                isAdminOnly: true,
                legacySections: "3 - Combat Defaults"
            );

            ElementalArmorAbsorptionRatio = ConfigHelper.Bind(
                config,
                "03 - Combat Defaults",
                "ElementalArmorAbsorptionRatio",
                1.0f,
                "Ratio of physical body armor applied to absorb incoming elemental and magical damage (Fire, Frost, Lightning, Poison, Spirit). In vanilla Valheim, 100% of armor is pooled and mitigates all incoming damage types equally including elemental. Set to 1.0 for vanilla behavior, or 0.0 to make elemental damage fully bypass armor.",
                orphanedEntries,
                ref migratedAny,
                order: 65,
                acceptableValues: new AcceptableValueRange<float>(0.0f, 1.0f),
                isAdminOnly: true,
                legacySections: "3 - Combat Defaults"
            );

            EnableCharacterStats = ConfigHelper.Bind(
                config,
                "04 - Character Stats",
                "EnableCharacterStats",
                true,
                "Master switch for VikingLib's 3-Tier Character Stat Engine. When false, all character stats revert to 100% native vanilla mechanics.",
                orphanedEntries,
                ref migratedAny,
                order: 65,
                isAdminOnly: true,
                legacySections: "4 - Character Stats"
            );

            HealthRegenCombatDelay = ConfigHelper.Bind(
                config,
                "04 - Character Stats",
                "HealthRegenCombatDelay",
                15.0f,
                "Cooldown delay in seconds after taking direct physical or attacker combat damage during which continuous health regeneration is reduced. Fully blocked/parried hits and recurring damage-over-time ticks do not trigger or refresh this cooldown.",
                orphanedEntries,
                ref migratedAny,
                order: 64,
                acceptableValues: new AcceptableValueRange<float>(0.0f, 60.0f),
                isAdminOnly: true,
                legacySections: "4 - Character Stats"
            );

            HealthRegenCombatCooldownMultiplier = ConfigHelper.Bind(
                config,
                "04 - Character Stats",
                "HealthRegenCombatCooldownMultiplier",
                0.333f,
                "Fraction of health regeneration remaining while under the combat cooldown delay (default 0.333 = one third regen rate). Set to 0.0 to completely pause regen.",
                orphanedEntries,
                ref migratedAny,
                order: 63,
                acceptableValues: new AcceptableValueRange<float>(0.0f, 1.0f),
                isAdminOnly: true,
                legacySections: "4 - Character Stats"
            );

            ShowStatsInGlossary = ConfigHelper.Bind(
                config,
                "04 - Character Stats",
                "ShowStatsInGlossary",
                true,
                "If true, adds a 'Character Stats' entry into Hugin's Compendium (TextsDialog), showing real-time character statistics and itemized 3-tier modifier breakdowns.",
                orphanedEntries,
                ref migratedAny,
                order: 63,
                isAdminOnly: false,
                legacySections: "4 - Character Stats"
            );

            GlossaryRefreshInterval = ConfigHelper.Bind(
                config,
                "04 - Character Stats",
                "GlossaryRefreshInterval",
                1.5f,
                "Refresh interval in seconds for the live Character Stats page in Hugin's Compendium.",
                orphanedEntries,
                ref migratedAny,
                order: 62,
                acceptableValues: new AcceptableValueRange<float>(0.2f, 10.0f),
                isAdminOnly: false,
                legacySections: "4 - Character Stats"
            );

            StaminaRegenPreset = ConfigHelper.Bind(
                config,
                "04 - Character Stats",
                "StaminaRegenMode",
                StaminaRegenMode.Vanilla,
                "Stamina regeneration profile. Vanilla: (6.0 pts/s, 1.0x low-stamina bonus, 1.0s lockout). Flat: (9.0 pts/s, 0.0x low-stamina bonus, 1.0s lockout). AlwaysOn: (3.0 pts/s, 0.0x low-stamina bonus, 0.0s lockout). Custom: uses StaminaRegenBase, StaminaRegenLowMultiplier, and StaminaRegenLockoutDelay.",
                orphanedEntries,
                ref migratedAny,
                order: 61,
                isAdminOnly: true
            );

            StaminaRegenBase = ConfigHelper.Bind(
                config,
                "04 - Character Stats",
                "StaminaRegenBase",
                6.0f,
                "Base stamina regeneration rate in pts/s (used when StaminaRegenMode = Custom; vanilla is 6.0 pts/s).",
                orphanedEntries,
                ref migratedAny,
                order: 60,
                acceptableValues: new AcceptableValueRange<float>(1.0f, 30.0f),
                isAdminOnly: true
            );

            StaminaRegenLowMultiplier = ConfigHelper.Bind(
                config,
                "04 - Character Stats",
                "StaminaRegenLowMultiplier",
                1.0f,
                "Extra stamina regeneration multiplier when stamina is empty (x; used when StaminaRegenMode = Custom). 0.0 = flat regen at all stamina levels; 1.0 = vanilla 2x regen at 0% stamina.",
                orphanedEntries,
                ref migratedAny,
                order: 59,
                acceptableValues: new AcceptableValueRange<float>(0.0f, 3.0f),
                isAdminOnly: true
            );

            StaminaRegenLockoutDelay = ConfigHelper.Bind(
                config,
                "04 - Character Stats",
                "StaminaRegenLockoutDelay",
                1.0f,
                "Lockout delay in seconds after spending stamina before regeneration resumes (s; used when StaminaRegenMode = Custom). 0.0 = always ticks with no lockout; 1.0 = vanilla.",
                orphanedEntries,
                ref migratedAny,
                order: 58,
                acceptableValues: new AcceptableValueRange<float>(0.0f, 5.0f),
                isAdminOnly: true
            );

            StaggerOverhaulEnabled = ConfigHelper.Bind(
                config,
                "05 - Stagger & Physical Triad",
                "StaggerOverhaulEnabled",
                true,
                "Master switch for the decoupled Stagger & Physical Damage Triad Overhaul. Blunt deals poise damage, Slash inflicts post-mitigation bleed, Pierce gains +18% damage, and stagger is pure crowd control (1.0x damage).",
                orphanedEntries,
                ref migratedAny,
                order: 60,
                isAdminOnly: true,
                legacySections: "5 - Stagger & Physical Triad"
            );

            EnemyStaggerBarMode = ConfigHelper.Bind(
                config,
                "05 - Stagger & Physical Triad",
                "EnemyStaggerBarMode",
                StaggerBarDisplayMode.AllEnemies,
                "Controls the display of the amber poise bar under enemy and boss health bars in EnemyHud.",
                orphanedEntries,
                ref migratedAny,
                order: 58,
                isAdminOnly: false,
                legacySections: "5 - Stagger & Physical Triad"
            );

            EnemyStatusEffectsMode = ConfigHelper.Bind(
                config,
                "06 - UI & Tooltips",
                "EnemyStatusEffectsMode",
                StaggerBarDisplayMode.AllEnemies,
                "Controls the display of active status effect chips (Bleed, Vulnerable, Crippled, Burning, etc.) under enemy and boss health bars in EnemyHud.",
                orphanedEntries,
                ref migratedAny,
                order: 60,
                isAdminOnly: false,
                legacySections: "4 - UI & Tooltips"
            );

            EnemyStatusEffectsShowText = ConfigHelper.Bind(
                config,
                "06 - UI & Tooltips",
                "EnemyStatusEffectsShowText",
                true,
                "If true, displays values and timers on enemy status effect chips (e.g. remaining bleed damage, vulnerable percent, burning duration).",
                orphanedEntries,
                ref migratedAny,
                order: 59,
                isAdminOnly: false,
                legacySections: "4 - UI & Tooltips"
            );

            EnemyPhysicalInflictsStagger = ConfigHelper.Bind(
                config,
                "05 - Stagger & Physical Triad",
                "EnemyPhysicalInflictsStagger",
                true,
                "If true, non-player enemies inflict poise/stagger damage with all physical damage types (Blunt, Slash, Pierce), and do not gain bonus pierce precision or inflict bleed on hit.",
                orphanedEntries,
                ref migratedAny,
                order: 58,
                isAdminOnly: true,
                legacySections: "5 - Stagger & Physical Triad"
            );

            EnablePiercePrecision = ConfigHelper.Bind(
                config,
                "05 - Stagger & Physical Triad",
                "EnablePiercePrecision",
                true,
                "If true, player melee pierce attacks gain the Pierce Precision multiplier (+25% damage) and do not inflict stagger. If false, player pierce attacks deal normal damage and inflict stagger damage.",
                orphanedEntries,
                ref migratedAny,
                order: 57,
                isAdminOnly: true,
                legacySections: "5 - Stagger & Physical Triad"
            );

            PiercePrecisionMultiplier = ConfigHelper.Bind(
                config,
                "05 - Stagger & Physical Triad",
                "PiercePrecisionMultiplier",
                1.25f,
                "Innate Tier 3 damage multiplier applied across melee piercing damage hits (1.25 = +25%). Ranged attacks (Bows/Crossbows) are excluded.",
                orphanedEntries,
                ref migratedAny,
                order: 56,
                acceptableValues: new AcceptableValueRange<float>(1.0f, 3.0f),
                isAdminOnly: true,
                legacySections: "5 - Stagger & Physical Triad"
            );

            EnableSlashBleed = ConfigHelper.Bind(
                config,
                "05 - Stagger & Physical Triad",
                "EnableSlashBleed",
                true,
                "If true, player slash attacks apply post-mitigation bleed slices and do not inflict stagger. If false, player slash attacks do not bleed and inflict stagger damage.",
                orphanedEntries,
                ref migratedAny,
                order: 55,
                isAdminOnly: true,
                legacySections: "5 - Stagger & Physical Triad"
            );

            SlashBleedPercent = ConfigHelper.Bind(
                config,
                "05 - Stagger & Physical Triad",
                "SlashBleedPercent",
                0.25f,
                "Base percentage of post-mitigation slash damage applied as a 10-second bleeding slice (0.25 = 25%).",
                orphanedEntries,
                ref migratedAny,
                order: 54,
                acceptableValues: new AcceptableValueRange<float>(0.0f, 2.0f),
                isAdminOnly: true,
                legacySections: "5 - Stagger & Physical Triad"
            );

            BleedRefreshMode = ConfigHelper.Bind(
                config,
                "05 - Stagger & Physical Triad",
                "BleedRefreshModel",
                Configuration.BleedRefreshModel.SeverityGatedRefresh,
                "Governs the stacking and refresh behavior of bleeding status effect slices. Independent creates concurrent slices on individual timers. SeverityGatedRefresh refreshes duration and remaining damage of equal-or-lower DPS slices while leaving higher-DPS wounds intact.",
                orphanedEntries,
                ref migratedAny,
                order: 53,
                isAdminOnly: true,
                legacySections: "5 - Stagger & Physical Triad"
            );

            BleedMaxDpsAbsolute = ConfigHelper.Bind(
                config,
                "05 - Stagger & Physical Triad",
                "BleedMaxDpsAbsolute",
                100.0f,
                "Maximum total bleed damage per second an entity can suffer across all combined bleed slices (default 100.0). Set to 0 to disable absolute cap.",
                orphanedEntries,
                ref migratedAny,
                order: 47,
                acceptableValues: new AcceptableValueRange<float>(0.0f, 10000.0f),
                isAdminOnly: true,
                legacySections: "5 - Stagger & Physical Triad"
            );

            BleedMaxDpsMaxHealthRatio = ConfigHelper.Bind(
                config,
                "05 - Stagger & Physical Triad",
                "BleedMaxDpsMaxHealthRatio",
                0.05f,
                "Maximum total bleed damage per second an entity can suffer as a fraction of target's max HP (0.05 = 5% max HP/s). Set to 0 to disable relative cap.",
                orphanedEntries,
                ref migratedAny,
                order: 46,
                acceptableValues: new AcceptableValueRange<float>(0.0f, 1.0f),
                isAdminOnly: true,
                legacySections: "5 - Stagger & Physical Triad"
            );

            StaggerLingerSeconds = ConfigHelper.Bind(
                config,
                "05 - Stagger & Physical Triad",
                "StaggerLingerSeconds",
                8.0f,
                "Duration in seconds before accumulated poise begins decaying after the last blunt hit.",
                orphanedEntries,
                ref migratedAny,
                order: 52,
                acceptableValues: new AcceptableValueRange<float>(0.5f, 30.0f),
                isAdminOnly: true,
                legacySections: "5 - Stagger & Physical Triad"
            );

            StaggerDecayRate = ConfigHelper.Bind(
                config,
                "05 - Stagger & Physical Triad",
                "StaggerDecayRate",
                0.15f,
                "Decay rate per second for accumulated poise after the linger period (0.15 = 15%/s).",
                orphanedEntries,
                ref migratedAny,
                order: 50,
                acceptableValues: new AcceptableValueRange<float>(0.01f, 1.0f),
                isAdminOnly: true,
                legacySections: "5 - Stagger & Physical Triad"
            );

            StaggerDropoffSeconds = ConfigHelper.Bind(
                config,
                "05 - Stagger & Physical Triad",
                "StaggerDropoffSeconds",
                30.0f,
                "Maximum time in seconds without taking blunt damage before all accumulated poise drops to zero completely.",
                orphanedEntries,
                ref migratedAny,
                order: 48,
                acceptableValues: new AcceptableValueRange<float>(5.0f, 120.0f),
                isAdminOnly: true,
                legacySections: "5 - Stagger & Physical Triad"
            );

            StaggerThresholdMultiplier = ConfigHelper.Bind(
                config,
                "05 - Stagger & Physical Triad",
                "StaggerThresholdMultiplier",
                1.0f,
                "Global scaling factor applied to all creature poise thresholds (0.5 = 50% threshold / easier stagger; 2.0 = 200% threshold / harder stagger).",
                orphanedEntries,
                ref migratedAny,
                order: 46,
                acceptableValues: new AcceptableValueRange<float>(0.1f, 5.0f),
                isAdminOnly: true,
                legacySections: "5 - Stagger & Physical Triad"
            );

            CreatureStaggerCoefficient = ConfigHelper.Bind(
                config,
                "05 - Stagger & Physical Triad",
                "CreatureStaggerCoefficient",
                6.0f,
                "Base mathematical formula scaling coefficient (k) for calculating creature poise thresholds from MaxHealth: Poise = k * sqrt(MaxHealth) * MultiplierOffset.",
                orphanedEntries,
                ref migratedAny,
                order: 45,
                acceptableValues: new AcceptableValueRange<float>(2.0f, 15.0f),
                isAdminOnly: true,
                legacySections: "5 - Stagger & Physical Triad"
            );

            StaggerDurationSeconds = ConfigHelper.Bind(
                config,
                "05 - Stagger & Physical Triad",
                "StaggerDurationSeconds",
                5.0f,
                "Uniform duration in seconds that a staggered creature or player remains stunned / immobilized.",
                orphanedEntries,
                ref migratedAny,
                order: 44,
                acceptableValues: new AcceptableValueRange<float>(1.0f, 15.0f),
                isAdminOnly: true,
                legacySections: "5 - Stagger & Physical Triad"
            );

            ShieldPoiseRetaliationEnabled = ConfigHelper.Bind(
                config,
                "05 - Stagger & Physical Triad",
                "ShieldPoiseRetaliationEnabled",
                true,
                "If true, blocking attacks with any shield retaliates with poise damage against the attacker (tower shields build up poise reliably over repeated blocks; non-tower shields retaliate modestly on block and burst heavily on parry).",
                orphanedEntries,
                ref migratedAny,
                order: 44,
                isAdminOnly: true,
                legacySections: "5 - Stagger & Physical Triad"
            );

            ShieldBlockPoiseRatio = ConfigHelper.Bind(
                config,
                "05 - Stagger & Physical Triad",
                "ShieldBlockPoiseRatio",
                0.15f,
                "Ratio of shield block armor converted to baseline retaliatory poise damage when successfully blocking an attack (0.5 = 50% of block power).",
                orphanedEntries,
                ref migratedAny,
                order: 43,
                acceptableValues: new AcceptableValueRange<float>(0.0f, 2.0f),
                isAdminOnly: true,
                legacySections: "5 - Stagger & Physical Triad"
            );

            ShieldParryPoiseMultiplier = ConfigHelper.Bind(
                config,
                "05 - Stagger & Physical Triad",
                "ShieldParryPoiseMultiplier",
                1.0f,
                "Multiplier applied to shield block power when executing a timed parry with parry-capable shields (amplified further by the shield's timed block bonus and parry poise stat).",
                orphanedEntries,
                ref migratedAny,
                order: 42,
                acceptableValues: new AcceptableValueRange<float>(1.0f, 10.0f),
                isAdminOnly: true,
                legacySections: "5 - Stagger & Physical Triad"
            );

            DossiersInCompendiumEnabled = ConfigHelper.Bind(
                config,
                "09 - UI & Compendium",
                "DossiersInCompendiumEnabled",
                true,
                "Integrate Creature Combat Dossiers into the Compendium topics list.",
                orphanedEntries,
                ref migratedAny,
                order: 26,
                isAdminOnly: false,
                legacySections: "9 - UI & Auga Integration,09 - UI & Auga Integration"
            );

            DossiersRequireTrophy = ConfigHelper.Bind(
                config,
                "09 - UI & Compendium",
                "DossiersRequireTrophy",
                true,
                "If true, creature dossiers only unlock in the Compendium once the player has acquired that creature's trophy or slain it. False reveals all creature dossiers immediately.",
                orphanedEntries,
                ref migratedAny,
                order: 25,
                isAdminOnly: false,
                legacySections: "9 - UI & Auga Integration,09 - UI & Auga Integration"
            );

            HubTheme = ConfigHelper.Bind(
                config,
                "10 - VikingHub UI",
                "HubTheme",
                HubThemePreset.OakBronze,
                "Visual theme preset for the unified VikingHub UI. Hot-switches immediately while the Hub is open.",
                order: 100,
                isAdminOnly: false
            );

            HubToggleHotkey = ConfigHelper.Bind(
                config,
                "10 - VikingHub UI",
                "HubToggleHotkey",
                new KeyboardShortcut(KeyCode.H),
                "Direct hotkey to toggle the unified VikingHub UI in-game.",
                order: 95,
                isAdminOnly: false
            );

            EnableBackdropBlur = ConfigHelper.Bind(
                config,
                "10 - VikingHub UI",
                "EnableBackdropBlur",
                true,
                "Capture and softly blur the game world behind the VikingHub UI when opened.",
                order: 92,
                isAdminOnly: false
            );

            PauseInSingleplayer = ConfigHelper.Bind(
                config,
                "10 - VikingHub UI",
                "PauseInSingleplayer",
                true,
                "Pause the game in singleplayer while the VikingHub UI is open. Multiplayer sessions continue running normally.",
                order: 91,
                isAdminOnly: false
            );

            HubFont = ConfigHelper.Bind(
                config,
                "10 - VikingHub UI",
                "HubFont",
                HubFontPreset.Averia,
                "Typography font used across VikingHub UI panels. Defaults to Valheim's native Averia TMP font; hot-switches immediately.",
                order: 90,
                isAdminOnly: false
            );

            EnableLayoutValidator = ConfigHelper.Bind(
                config,
                "10 - VikingHub UI",
                "EnableLayoutValidator",
                false,
                "Developer diagnostic toggle: inspects built RectTransforms after Hub layout rebuilds and logs warnings for 0x0 collapses, sibling overlaps, or truncated TMP_Text.",
                order: 80,
                isAdminOnly: false
            );

            HubTheme.SettingChanged += (_, _) => OnHubAppearanceChanged?.Invoke();
            HubFont.SettingChanged += (_, _) => OnHubAppearanceChanged?.Invoke();

            ConfigHelper.SaveIfMigrated(config, migratedAny);
        }
    }

    /// <summary>
    /// Governs how multi-target damage falloff is computed.
    /// </summary>
    public enum CleaveScalingMode
    {
        /// <summary>
        /// Continuous smooth scaling: DamagePerTarget(N) = 1 / (Cleave + (1 - Cleave) * N).
        /// </summary>
        Continuous,

        /// <summary>
        /// Geometric progression in blade sweep order: Target 0 takes 100%, Target 1 takes Cleave, Target 2 takes Cleave^2, etc.
        /// </summary>
        Geometric,

        /// <summary>
        /// Vanilla fallback: If Cleave &lt; 1.0f, applies vanilla 4 / (3 * N); if Cleave &gt;= 1.0f, applies 1.0x.
        /// </summary>
        Vanilla
    }

    /// <summary>
    /// Controls how the tooltip expand key triggers the combat matrix.
    /// </summary>
    public enum TooltipExpandBehavior
    {
        /// <summary>
        /// Extended combat matrix is displayed while the key is held down.
        /// </summary>
        Hold,

        /// <summary>
        /// Pressing the key toggles between standard view and the extended combat matrix.
        /// </summary>
        Toggle
    }

    /// <summary>
    /// Governs the mathematical armor mitigation model used in Phase 3 (Mitigation).
    /// </summary>
    public enum ArmorMitigationModel
    {
        /// <summary>
        /// Asymptotic linear effective health scaling: BaseEff = EffectiveArmor / ArmorScaleConstant.
        /// Mitigated = Incoming / (1 + BaseEff + ArmorEfficiency + TypeEfficiency).
        /// </summary>
        LinearEHP,

        /// <summary>
        /// Valheim piecewise threshold scaling: ScaledArmor = EffectiveArmor * (1 + ArmorEfficiency + TypeEfficiency).
        /// If Incoming &lt; 2 * ScaledArmor: Incoming^2 / (4 * ScaledArmor). Else: Incoming - ScaledArmor.
        /// </summary>
        VanillaPiecewise
    }

    /// <summary>
    /// Governs the display of the amber stagger/poise bar in EnemyHud.
    /// </summary>
    public enum StaggerBarDisplayMode
    {
        /// <summary>
        /// Amber poise meter is rendered under all enemy and boss health bars.
        /// </summary>
        AllEnemies,

        /// <summary>
        /// Amber poise meter is rendered exclusively under boss health bars.
        /// </summary>
        BossesOnly,

        /// <summary>
        /// Stagger bar rendering is completely disabled.
        /// </summary>
        Off
    }

    /// <summary>
    /// Governs the stacking and refresh behavior of bleeding status effect slices.
    /// </summary>
    public enum BleedRefreshModel
    {
        /// <summary>
        /// Each bleeding hit adds an independent slice that ticks down concurrently on its own timer.
        /// </summary>
        Independent,

        /// <summary>
        /// An incoming bleed slice refreshes the duration and remaining damage of active slices whose DPS is less than or equal to the incoming slice. Active slices with higher DPS continue ticking down without refresh.
        /// </summary>
        SeverityGatedRefresh
    }

    /// <summary>
    /// Visual theme preset for the unified VikingHub UI.
    /// </summary>
    public enum HubThemePreset
    {
        /// <summary>
        /// Carved Oak &amp; Hammered Bronze theme backed by embedded 9-slice sprites.
        /// </summary>
        OakBronze,

        /// <summary>
        /// Clean minimal flat dark-slate theme for rapid structural prototyping.
        /// </summary>
        BasicPrototype
    }

    /// <summary>
    /// Font preset for the unified VikingHub UI.
    /// </summary>
    public enum HubFontPreset
    {
        /// <summary>
        /// Valheim's native Averia Serif Libre TMP font.
        /// </summary>
        Averia,

        /// <summary>
        /// Clean sans-serif TMP fallback (LiberationSans / TMP default).
        /// </summary>
        LiberationSans
    }
}
