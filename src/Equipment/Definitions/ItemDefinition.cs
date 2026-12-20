#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using VikingLib.Combat;
using VikingLib.Combat.Attacks;
using VikingLib.UI.Tooltip.Model;

namespace VikingLib.Equipment.Definitions
{
    /// <summary>
    /// Pure-C# damage vector owned by <see cref="ItemDefinition"/> (zero Unity dependencies).
    /// </summary>
    public sealed class DamageValues
    {
        public float Blunt { get; set; }
        public float Slash { get; set; }
        public float Pierce { get; set; }
        public float Chop { get; set; }
        public float Pickaxe { get; set; }
        public float Fire { get; set; }
        public float Frost { get; set; }
        public float Lightning { get; set; }
        public float Poison { get; set; }
        public float Spirit { get; set; }

        public DamageValues ScaledByQuality(DamageValues? perLevel, int quality)
        {
            int bonus = Math.Max(0, quality - 1);
            if (bonus == 0 || perLevel == null)
            {
                return new DamageValues
                {
                    Blunt = Blunt, Slash = Slash, Pierce = Pierce, Chop = Chop, Pickaxe = Pickaxe,
                    Fire = Fire, Frost = Frost, Lightning = Lightning, Poison = Poison, Spirit = Spirit
                };
            }

            return new DamageValues
            {
                Blunt = Blunt + perLevel.Blunt * bonus,
                Slash = Slash + perLevel.Slash * bonus,
                Pierce = Pierce + perLevel.Pierce * bonus,
                Chop = Chop + perLevel.Chop * bonus,
                Pickaxe = Pickaxe + perLevel.Pickaxe * bonus,
                Fire = Fire + perLevel.Fire * bonus,
                Frost = Frost + perLevel.Frost * bonus,
                Lightning = Lightning + perLevel.Lightning * bonus,
                Poison = Poison + perLevel.Poison * bonus,
                Spirit = Spirit + perLevel.Spirit * bonus
            };
        }

        public float TotalAll() => Blunt + Slash + Pierce + Chop + Pickaxe + Fire + Frost + Lightning + Poison + Spirit;
    }

    /// <summary>
    /// Pure-C# resistance modifier entry on wearable items.
    /// </summary>
    public sealed class ResistanceEntry
    {
        public string DamageType { get; set; } = string.Empty;
        public float Multiplier { get; set; } = 1f;
        public string Label { get; set; } = string.Empty;
    }

    /// <summary>
    /// Pure-C# status effect summary owned by an <see cref="ItemDefinition"/>.
    /// </summary>
    public sealed class StatusEffectSummary
    {
        public string Name { get; set; } = string.Empty;
        public float DurationSeconds { get; set; }
        public string Body { get; set; } = string.Empty;
    }

    /// <summary>
    /// Pure-C# attack definition owned by <see cref="WieldableDefinition"/>.
    /// </summary>
    public sealed class AttackDefinition
    {
        public int AttackType { get; set; }
        public string Animation { get; set; } = string.Empty;
        public int ChainLevels { get; set; }
        public float AngleDegrees { get; set; }
        public float ReachMeters { get; set; }
        public float StaminaCost { get; set; }
        public float EitrCost { get; set; }
        public float HealthCost { get; set; }
        public float HealthPercentageCost { get; set; }
        public float DrawStaminaDrain { get; set; }
        public bool BowDraw { get; set; }
        public bool RequiresReload { get; set; }
        public float ReloadStaminaDrain { get; set; }
        public float StaggerMultiplier { get; set; } = 1f;
        public float DamageMultiplier { get; set; } = 1f;
        public float LastChainDamageMultiplier { get; set; } = 1f;
        public bool LowerDamagePerHit { get; set; }
        public bool MultiHit { get; set; } = true;

        public NativeAttackData ToNativeAttackData() => new()
        {
            AttackType = AttackType,
            AttackAnimation = Animation,
            AttackChainLevels = ChainLevels,
            DamageMultiplier = DamageMultiplier,
            LastChainDamageMultiplier = LastChainDamageMultiplier,
            LowerDamagePerHit = LowerDamagePerHit,
            MultiHit = MultiHit
        };
    }

    /// <summary>
    /// Delegate allowing in-game callers to evaluate live player skill/buff damage ranges for a step.
    /// Returns a list of (DamageTypeName, Min, Max) tuples.
    /// </summary>
    public delegate List<DamageComponentInput>? LiveDamageRangeEvaluator(string stepKey, AttackStepModifiers stepMods);

    /// <summary>
    /// Per-instance runtime state passed to <see cref="ItemDefinition.BuildTooltip"/>.
    /// Defaults represent a pristine Level-0, Quality-1 item (used directly by offline previewers).
    /// </summary>
    public sealed class ItemRuntimeState
    {
        public int Quality { get; set; } = 1;
        public int Stack { get; set; } = 1;
        public float? CurrentDurability { get; set; }
        public string? Crafter { get; set; }
        public bool? TeleportableOverride { get; set; }
        public float? MovementModifierOverride { get; set; }
        public int EquippedSetCount { get; set; }
        public float? WeightOverride { get; set; }
        public float? UnitWeightOverride { get; set; }

        // Combat & Skill live overrides (null in offline Level-0 previewer)
        public WeaponAttackProfile? AttackProfileOverride { get; set; }
        public LiveDamageRangeEvaluator? DamageRangeEvaluator { get; set; }
        public float RollMin { get; set; } = 0.25f;
        public float RollMax { get; set; } = 0.55f;
        public float? BlockPowerOverride { get; set; }
        public float? DrawStaminaOverride { get; set; }
        public float? ReloadStaminaOverride { get; set; }

        // Optional live shield poise retaliation callout (in-game VikingLib config)
        public string? ShieldPoiseRetaliationBody { get; set; }

        public static ItemRuntimeState CreateDefault(
            WeaponAttackProfile? profileOverride = null,
            float rollMin = 0.25f,
            float rollMax = 0.55f,
            float? movementModifierOverride = null) => new()
        {
            Quality = 1,
            Stack = 1,
            AttackProfileOverride = profileOverride,
            RollMin = rollMin,
            RollMax = rollMax,
            MovementModifierOverride = movementModifierOverride
        };
    }

    /// <summary>
    /// Pure-C# root of the VikingLib Item Genealogy.
    /// Single source of truth for ALL item metadata and tooltip generation in both game and previewer.
    /// </summary>
    public abstract class ItemDefinition
    {
        public string PrefabId { get; set; } = string.Empty;
        public string RawName { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string FamilyId { get; set; } = string.Empty;
        public string FamilyDisplayName { get; set; } = string.Empty;
        public int RawItemType { get; set; }
        public int RawSkillType { get; set; }
        public bool IsLegacy { get; set; }

        public int MaxQuality { get; set; } = 1;
        public int MaxStack { get; set; } = 1;
        public float Weight { get; set; }
        public bool Teleportable { get; set; } = true;
        public bool UseDurability { get; set; }
        public float MaxDurability { get; set; }
        public float DurabilityPerLevel { get; set; }
        public float MovementModifier { get; set; }

        public StatusEffectSummary? EquipStatusEffect { get; set; }
        public string SetName { get; set; } = string.Empty;
        public int SetSize { get; set; }
        public StatusEffectSummary? SetStatusEffect { get; set; }
        public float MaxAdrenaline { get; set; }
        public StatusEffectSummary? FullAdrenalineStatusEffect { get; set; }

        public abstract string ArchetypeName { get; }
        public abstract string[] InheritanceChain { get; }
        public virtual string FallbackIconId => "weight";

        public float GetMaxDurability(int quality) =>
            UseDurability ? MaxDurability + DurabilityPerLevel * Math.Max(0, quality - 1) : 0f;

        /// <summary>
        /// Single unified tooltip builder shared 1:1 by in-game UI and offline TooltipPreviewer.
        /// </summary>
        public virtual TooltipDocument BuildTooltip(ItemRuntimeState? state = null)
        {
            state ??= ItemRuntimeState.CreateDefault();
            var input = CreateBaseInput(state);
            PopulateSpecificInput(input, state);
            AppendStatusEffectCallouts(input, state);
            var doc = TooltipDocumentBuilder.Build(input);
            PostProcessDocument(doc, state);
            return doc;
        }

        protected ItemTooltipInput CreateBaseInput(ItemRuntimeState state)
        {
            int quality = Math.Max(1, state.Quality);
            int stack = Math.Max(1, state.Stack);
            float maxDur = GetMaxDurability(quality);
            float curDur = state.CurrentDurability ?? maxDur;
            float? dur01 = maxDur > 0f ? Math.Max(0f, Math.Min(1f, curDur / maxDur)) : null;
            string? durText = maxDur > 0f
                ? string.Format(CultureInfo.InvariantCulture, "{0:0}/{1:0}", Math.Max(0f, curDur), maxDur)
                : null;

            float unitWeight = state.UnitWeightOverride ?? Weight;
            float totalWeight = state.WeightOverride ?? (unitWeight * stack);

            return new ItemTooltipInput
            {
                Title = string.IsNullOrWhiteSpace(DisplayName) ? PrefabId : DisplayName,
                Subtitle = FamilyDisplayName,
                Quality = MaxQuality > 1 ? quality : null,
                MaxQuality = MaxQuality > 1 ? MaxQuality : null,
                QualityStyle = MaxQuality > 1 ? QualityDisplayStyle.Stars : QualityDisplayStyle.None,
                IconId = FallbackIconId,
                FlavorText = string.IsNullOrWhiteSpace(Description) ? null : Description,
                Stack = MaxStack > 1 ? stack : null,
                MaxStack = MaxStack > 1 ? MaxStack : null,
                Durability01 = dur01,
                DurabilityText = durText,
                Teleportable = state.TeleportableOverride ?? Teleportable,
                IsConsumable = this is ConsumableDefinition,
                MovementModifier = state.MovementModifierOverride ?? MovementModifier,
                Weight = totalWeight,
                UnitWeight = unitWeight,
                Crafter = !string.IsNullOrWhiteSpace(state.Crafter) ? state.Crafter : null
            };
        }

        protected virtual void PopulateSpecificInput(ItemTooltipInput input, ItemRuntimeState state) { }
        protected virtual void PostProcessDocument(TooltipDocument doc, ItemRuntimeState state) { }

        protected void AppendStatusEffectCallouts(ItemTooltipInput input, ItemRuntimeState state)
        {
            if (EquipStatusEffect != null && !string.IsNullOrWhiteSpace(EquipStatusEffect.Body))
            {
                string eqTitle = !string.IsNullOrWhiteSpace(EquipStatusEffect.Name)
                    ? EquipStatusEffect.Name
                    : "Equip Effect";
                input.Callouts.Add(new CalloutInput(eqTitle, EquipStatusEffect.Body, null, TooltipTone.Magic, "keystone", order: 60));
            }

            if (SetSize > 0 && SetStatusEffect != null)
            {
                string setTitleName = !string.IsNullOrWhiteSpace(SetStatusEffect.Name)
                    ? SetStatusEffect.Name
                    : SetName;
                string setBody = !string.IsNullOrWhiteSpace(SetStatusEffect.Body)
                    ? SetStatusEffect.Body
                    : "Grants set bonus when worn together.";
                TooltipTone setTone = state.EquippedSetCount >= SetSize ? TooltipTone.Positive : TooltipTone.Accent;
                input.Callouts.Add(new CalloutInput(
                    $"Set: {setTitleName} ({state.EquippedSetCount}/{SetSize})",
                    setBody,
                    null,
                    setTone,
                    "armor",
                    order: 65));
            }

            if (FullAdrenalineStatusEffect != null && !string.IsNullOrWhiteSpace(FullAdrenalineStatusEffect.Body))
            {
                string seName = FullAdrenalineStatusEffect.Name;
                string title = MaxAdrenaline > 0.01f
                    ? (string.IsNullOrWhiteSpace(seName)
                        ? $"Adrenaline ({MaxAdrenaline:0.#})"
                        : $"Adrenaline ({MaxAdrenaline:0.#}): {seName}")
                    : (!string.IsNullOrWhiteSpace(seName) ? seName : "Adrenaline");
                input.Callouts.Add(new CalloutInput(title, FullAdrenalineStatusEffect.Body, null, TooltipTone.Accent, "keystone", order: 62));
            }
        }
    }

    public abstract class EquippableDefinition : ItemDefinition { }

    public abstract class HandheldDefinition : EquippableDefinition { }

    public abstract class WieldableDefinition : HandheldDefinition
    {
        public DamageValues BaseDamages { get; set; } = new();
        public DamageValues DamagesPerLevel { get; set; } = new();
        public float BackstabBonus { get; set; } = 3f;
        public float Knockback { get; set; }
        public float BlockPower { get; set; }
        public float BlockPowerPerLevel { get; set; }
        public float TimedBlockBonus { get; set; }
        public AttackDefinition? PrimaryAttack { get; set; }
        public AttackDefinition? SecondaryAttack { get; set; }

        public virtual bool? AllowsSecondaryAttack => null;
        public virtual bool PrimaryIsRanged => false;
        public virtual bool SecondaryIsRanged => false;

        /// <summary>
        /// Synthesizes this weapon's canonical vanilla <see cref="WeaponAttackProfile"/> purely from
        /// its own <see cref="PrimaryAttack"/> and <see cref="SecondaryAttack"/> definitions.
        /// </summary>
        public WeaponAttackProfile BuildBaseAttackProfile() =>
            NativeAttackSynthesizer.Synthesize(
                PrimaryAttack?.ToNativeAttackData(),
                SecondaryAttack?.ToNativeAttackData(),
                PrimaryIsRanged,
                SecondaryIsRanged,
                allowSecondary: AllowsSecondaryAttack ?? true);

        protected virtual string? ResolveAttackLeftIconId(bool isProjectile) =>
            isProjectile ? "ranged" : null;

        protected virtual string? ResolveSpellDescription() => null;

        protected override void PopulateSpecificInput(ItemTooltipInput input, ItemRuntimeState state)
        {
            WeaponAttackProfile profile = state.AttackProfileOverride ?? BuildBaseAttackProfile();
            DamageValues scaledBase = BaseDamages.ScaledByQuality(DamagesPerLevel, state.Quality);

            // Primary attacks
            if (PrimaryAttack != null && PrimaryAttack.AttackType != 3)
            {
                int chain = Math.Max(1, profile.PrimaryChainLength);
                for (int i = 1; i <= chain; i++)
                {
                    string stepKey = $"primary_{i}";
                    var step = BuildAttackStep(PrimaryAttack, scaledBase, profile.GetStep(stepKey), stepKey, isSecondary: false, state);
                    if (step != null) input.Attacks.Add(step);
                }
            }

            // Secondary attacks: strictly enforce native validity unless profile injects a new secondary (e.g. Sledge Haft Jab)
            bool nativeHasSecondary = SecondaryAttack != null && SecondaryAttack.ToNativeAttackData().IsValidAttack;
            bool allowsSecondary = AllowsSecondaryAttack ?? true;
            bool hasSecondary = profile.AddsSecondaryToPrefab || (allowsSecondary && nativeHasSecondary);

            if (hasSecondary)
            {
                var secAtk = SecondaryAttack ?? PrimaryAttack;
                if (secAtk != null)
                {
                    var secKeys = profile.GetSecondaryStepKeys().ToList();
                    if (secKeys.Count == 0) secKeys.Add("secondary");

                    foreach (string secKey in secKeys)
                    {
                        var step = BuildAttackStep(secAtk, scaledBase, profile.GetStep(secKey), secKey, isSecondary: true, state);
                        if (step != null) input.Attacks.Add(step);
                    }
                }
            }

            if (BlockPower > 0f)
            {
                float bp = state.BlockPowerOverride ?? (BlockPower + BlockPowerPerLevel * Math.Max(0, state.Quality - 1));
                input.Block = new BlockInput
                {
                    Label = "Block",
                    BlockValue = (int)Math.Round(bp, MidpointRounding.AwayFromZero),
                    CanParry = TimedBlockBonus > 1.01f,
                    ParryBonus = TimedBlockBonus
                };
            }
        }

        private AttackStepInput? BuildAttackStep(
            AttackDefinition atk,
            DamageValues scaledBase,
            AttackStepModifiers stepMods,
            string stepKey,
            bool isSecondary,
            ItemRuntimeState state)
        {
            bool classRanged = isSecondary ? SecondaryIsRanged : PrimaryIsRanged;
            bool isProjectile = stepMods.IsRanged ?? (classRanged || atk.AttackType is 2 or 5);

            List<DamageComponentInput> comps =
                state.DamageRangeEvaluator?.Invoke(stepKey, stepMods)
                ?? BuildDamageComponents(scaledBase, stepMods, state.RollMin, state.RollMax);

            float stamina = stepMods.StaminaCost ?? atk.StaminaCost;
            bool stamPerSec = false;
            if (atk.DrawStaminaDrain > 0f && (atk.BowDraw || RawSkillType == 8))
            {
                stamina = state.DrawStaminaOverride ?? atk.DrawStaminaDrain;
                stamPerSec = true;
            }
            else if (atk.RequiresReload && atk.ReloadStaminaDrain > 0f)
            {
                stamina = state.ReloadStaminaOverride ?? atk.ReloadStaminaDrain;
                stamPerSec = true;
            }

            float staggerMult = stepMods.StaggerMultiplier ?? (atk.StaggerMultiplier > 0.01f ? atk.StaggerMultiplier : 1f);

            var pills = new List<TooltipPill>();
            float eitrCost = stepMods.EitrCost ?? atk.EitrCost;
            if (eitrCost > 0f)
            {
                pills.Add(new TooltipPill("eitr", eitrCost.ToString("0.#", CultureInfo.InvariantCulture), "Eitr", TooltipTone.Magic));
            }
            if (atk.HealthPercentageCost > 0f)
            {
                pills.Add(new TooltipPill("blood_magic", $"{atk.HealthPercentageCost:0.#}%", "Health", TooltipTone.Danger));
            }
            else if (atk.HealthCost > 0f)
            {
                pills.Add(new TooltipPill("blood_magic", atk.HealthCost.ToString("0.#", CultureInfo.InvariantCulture), "Health", TooltipTone.Danger));
            }

            if (comps.Count == 0 && eitrCost <= 0f && atk.HealthCost <= 0f && atk.HealthPercentageCost <= 0f)
            {
                return null;
            }

            if (!string.IsNullOrWhiteSpace(stepMods.TraitLabel) && !string.IsNullOrWhiteSpace(stepMods.TraitValue))
            {
                bool duplicatesStagger = staggerMult > 1.01f &&
                                         stepMods.TraitLabel!.IndexOf("Stagger", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!duplicatesStagger)
                {
                    pills.Add(new TooltipPill("stagger", stepMods.TraitValue!, stepMods.TraitLabel!, TooltipTone.Accent));
                }
            }

            bool canCleave = !isProjectile && stepMods.Cleave > 0.001f;

            return new AttackStepInput
            {
                IsSecondary = isSecondary,
                AngleDegrees = isProjectile ? 0f : (stepMods.AngleDegrees ?? atk.AngleDegrees),
                ReachMeters = isProjectile ? 0f : (stepMods.ReachMeters ?? atk.ReachMeters),
                LeftIconId = ResolveAttackLeftIconId(isProjectile),
                SpellDescription = comps.Count == 0 ? ResolveSpellDescription() : null,
                DamageComponents = comps,
                StaminaCost = stamina,
                StaminaPerSecond = stamPerSec,
                CleavePercent = canCleave ? stepMods.Cleave * 100f : null,
                BackstabBonus = BackstabBonus > 0.01f ? BackstabBonus : 3f,
                StaggerMultiplier = staggerMult,
                TraitPills = pills
            };
        }

        private static List<DamageComponentInput> BuildDamageComponents(
            DamageValues d,
            AttackStepModifiers mods,
            float rollMin,
            float rollMax)
        {
            var list = new List<DamageComponentInput>();

            void Add(string name, float val, DamageType dt)
            {
                float scaled = val * mods.GetMultiplier(dt);
                if (scaled <= 0.01f) return;
                float min = (float)Math.Round(scaled * rollMin, MidpointRounding.AwayFromZero);
                float max = (float)Math.Round(scaled * rollMax, MidpointRounding.AwayFromZero);
                list.Add(new DamageComponentInput(name, min, max));
            }

            if (mods.OverrideDamageType is DamageType ov)
            {
                float phys = d.Slash + d.Pierce + d.Blunt;
                Add(ov.ToString(), phys, ov);
            }
            else
            {
                Add("Slash", d.Slash, DamageType.Slash);
                Add("Pierce", d.Pierce, DamageType.Pierce);
                Add("Blunt", d.Blunt, DamageType.Blunt);
            }

            Add("Chop", d.Chop, DamageType.Chop);
            Add("Pickaxe", d.Pickaxe, DamageType.Pickaxe);
            Add("Fire", d.Fire, DamageType.Fire);
            Add("Frost", d.Frost, DamageType.Frost);
            Add("Lightning", d.Lightning, DamageType.Lightning);
            Add("Poison", d.Poison, DamageType.Poison);
            Add("Spirit", d.Spirit, DamageType.Spirit);
            return list;
        }
    }

    public sealed class MeleeWeaponDefinition : WieldableDefinition
    {
        private static readonly string[] Chain =
            { "ItemArchetype", "EquippableArchetype", "HandheldArchetype", "WieldableArchetype", "MeleeWeaponArchetype" };

        public override string ArchetypeName => "MeleeWeaponArchetype";
        public override string[] InheritanceChain => Chain;
        public override string FallbackIconId => "damage_slash";
        public override bool SecondaryIsRanged => string.Equals(FamilyId, EquipmentIds.Spear1H, StringComparison.OrdinalIgnoreCase);
    }

    public class RangedWeaponDefinition : WieldableDefinition
    {
        private static readonly string[] Chain =
            { "ItemArchetype", "EquippableArchetype", "HandheldArchetype", "WieldableArchetype", "RangedWeaponArchetype" };

        public override string ArchetypeName => "RangedWeaponArchetype";
        public override string[] InheritanceChain => Chain;
        public override string FallbackIconId => "ranged";
        public override bool? AllowsSecondaryAttack => false;
        public override bool PrimaryIsRanged => true;
    }

    public sealed class ThrownWeaponDefinition : RangedWeaponDefinition
    {
        private static readonly string[] Chain =
            { "ItemArchetype", "EquippableArchetype", "HandheldArchetype", "WieldableArchetype", "RangedWeaponArchetype", "ThrownWeaponArchetype" };

        public DamageValues? AoeDamages { get; set; }
        public float AoeRadius { get; set; }
        public float AoeDurationSeconds { get; set; }
        public bool AoeIsCloud { get; set; }
        public bool AoeIsFuse { get; set; }
        public string? AoeStatusEffect { get; set; }
        public string? ImpactDescription { get; set; }

        public override string ArchetypeName => "ThrownWeaponArchetype";
        public override string[] InheritanceChain => Chain;

        protected override void PopulateSpecificInput(ItemTooltipInput input, ItemRuntimeState state)
        {
            if (AoeDamages == null && string.IsNullOrWhiteSpace(ImpactDescription))
            {
                base.PopulateSpecificInput(input, state);
                return;
            }

            float stamina = PrimaryAttack?.StaminaCost ?? 0f;
            var pills = new List<TooltipPill>();
            if (AoeRadius > 0.01f)
            {
                pills.Add(new TooltipPill("ranged", string.Format(CultureInfo.InvariantCulture, "{0:0.#}m", AoeRadius), "Radius", TooltipTone.Accent));
            }
            if (AoeIsCloud && AoeDurationSeconds > 0.01f)
            {
                pills.Add(new TooltipPill(string.Empty, string.Format(CultureInfo.InvariantCulture, "{0:0.#}s", AoeDurationSeconds), "Cloud", TooltipTone.Positive));
            }
            else if (AoeIsFuse && AoeDurationSeconds > 0.01f)
            {
                pills.Add(new TooltipPill(string.Empty, string.Format(CultureInfo.InvariantCulture, "{0:0.#}s", AoeDurationSeconds), "Fuse", TooltipTone.Accent));
            }
            if (!string.IsNullOrWhiteSpace(AoeStatusEffect))
            {
                pills.Add(new TooltipPill("keystone", AoeStatusEffect!, "Effect", TooltipTone.Magic));
            }

            var comps = new List<DamageComponentInput>();
            if (AoeDamages != null)
            {
                void Add(string name, float val)
                {
                    if (val > 0.01f) comps.Add(new DamageComponentInput(name, val, val));
                }
                Add("Blunt", AoeDamages.Blunt);
                Add("Slash", AoeDamages.Slash);
                Add("Pierce", AoeDamages.Pierce);
                Add("Fire", AoeDamages.Fire);
                Add("Frost", AoeDamages.Frost);
                Add("Lightning", AoeDamages.Lightning);
                Add("Poison", AoeDamages.Poison);
                Add("Spirit", AoeDamages.Spirit);
                Add("Chop", AoeDamages.Chop);
                Add("Pickaxe", AoeDamages.Pickaxe);
            }

            input.Attacks.Add(new AttackStepInput
            {
                IsSecondary = false,
                LeftIconId = "ranged",
                DamageComponents = comps,
                SpellDescription = comps.Count == 0 ? ImpactDescription : null,
                StaminaCost = stamina,
                BackstabBonus = 3f,
                StaggerMultiplier = 1f,
                TraitPills = pills
            });
        }
    }

    public sealed class MagicWeaponDefinition : WieldableDefinition
    {
        private static readonly string[] Chain =
            { "ItemArchetype", "EquippableArchetype", "HandheldArchetype", "WieldableArchetype", "MagicWeaponArchetype" };

        public override string ArchetypeName => "MagicWeaponArchetype";
        public override string[] InheritanceChain => Chain;
        public override string FallbackIconId => "eitr";
        public override bool? AllowsSecondaryAttack => false;
        public override bool PrimaryIsRanged => true;

        protected override string? ResolveAttackLeftIconId(bool isProjectile) =>
            RawSkillType == 10 ? "blood_magic" : "eitr";

        protected override string? ResolveSpellDescription() => PrefabId switch
        {
            "StaffShield" => "Casts a protective magic barrier around nearby allies.",
            "StaffSkeleton" => "Raises a friendly skeleton warrior to fight for you.",
            "StaffRedTroll" => "Summons a hostile charred troll at the target location.",
            "StaffFrostOrbs" => "Conjures orbiting frost orbs that chill nearby foes.",
            "StaffOrbofAhri" => "Releases an arcane orb that channels magic at the target.",
            "StaffSpiritCaller" => "Summons an ethereal spirit to aid you in battle.",
            _ => "Channels a magical spell."
        };
    }

    public sealed class ToolDefinition : HandheldDefinition
    {
        private static readonly string[] Chain =
            { "ItemArchetype", "EquippableArchetype", "HandheldArchetype", "ToolArchetype" };

        public override string ArchetypeName => "ToolArchetype";
        public override string[] InheritanceChain => Chain;
        public override string FallbackIconId => "crafter";
    }

    public sealed class ShieldDefinition : HandheldDefinition
    {
        private static readonly string[] Chain =
            { "ItemArchetype", "EquippableArchetype", "HandheldArchetype", "ShieldArchetype" };

        public bool CanParry { get; set; }
        public float BlockPower { get; set; }
        public float BlockPowerPerLevel { get; set; }
        public float TimedBlockBonus { get; set; }

        public override string ArchetypeName => "ShieldArchetype";
        public override string[] InheritanceChain => Chain;
        public override string FallbackIconId => "block";

        protected override void PopulateSpecificInput(ItemTooltipInput input, ItemRuntimeState state)
        {
            float bp = state.BlockPowerOverride ?? (BlockPower + BlockPowerPerLevel * Math.Max(0, state.Quality - 1));
            input.Block = new BlockInput
            {
                Label = "Block",
                BlockValue = (int)Math.Round(bp, MidpointRounding.AwayFromZero),
                CanParry = CanParry && TimedBlockBonus > 1.01f,
                ParryBonus = TimedBlockBonus
            };

            if (!string.IsNullOrWhiteSpace(state.ShieldPoiseRetaliationBody))
            {
                input.Callouts.Add(new CalloutInput(
                    "Poise Retaliation",
                    state.ShieldPoiseRetaliationBody!,
                    "Defense",
                    TooltipTone.Accent,
                    "stagger",
                    TooltipVisibility.Always));
            }
        }
    }

    public class WearableDefinition : EquippableDefinition
    {
        private static readonly string[] Chain =
            { "ItemArchetype", "EquippableArchetype", "WearableArchetype" };

        public float Armor { get; set; }
        public float ArmorPerLevel { get; set; }
        public List<ResistanceEntry> Resistances { get; set; } = new();

        public virtual bool GrantsBodyArmor => RawItemType is 6 or 7 or 11 or 17;
        public override string ArchetypeName => "WearableArchetype";
        public override string[] InheritanceChain => Chain;
        public override string FallbackIconId => "armor";

        protected override void PopulateSpecificInput(ItemTooltipInput input, ItemRuntimeState state)
        {
            float armorVal = GrantsBodyArmor
                ? Armor + ArmorPerLevel * Math.Max(0, state.Quality - 1)
                : 0f;

            var resList = new List<TooltipMetric>();
            foreach (var r in Resistances)
            {
                TooltipTone tone = r.Multiplier > 1.001f ? TooltipTone.Danger : TooltipTone.Positive;
                resList.Add(new TooltipMetric(
                    string.Empty,
                    r.Label,
                    tone: tone,
                    iconId: $"damage_{r.DamageType.ToLowerInvariant()}"));
            }

            if (armorVal > 0f || resList.Count > 0)
            {
                input.Armor = new ArmorInput { Armor = armorVal, Resistances = resList };
            }
        }
    }

    public sealed class UtilityDefinition : WearableDefinition
    {
        private static readonly string[] Chain =
            { "ItemArchetype", "EquippableArchetype", "WearableArchetype", "UtilityArchetype" };

        public override bool GrantsBodyArmor => false;
        public override string ArchetypeName => "UtilityArchetype";
        public override string[] InheritanceChain => Chain;
    }

    public sealed class TrinketDefinition : WearableDefinition
    {
        private static readonly string[] Chain =
            { "ItemArchetype", "EquippableArchetype", "WearableArchetype", "TrinketArchetype" };

        public override bool GrantsBodyArmor => false;
        public override string ArchetypeName => "TrinketArchetype";
        public override string[] InheritanceChain => Chain;
    }

    public class ConsumableDefinition : ItemDefinition
    {
        private static readonly string[] Chain = { "ItemArchetype", "ConsumableArchetype" };

        public StatusEffectSummary? ConsumeStatusEffect { get; set; }

        public override string ArchetypeName => "ConsumableArchetype";
        public override string[] InheritanceChain => Chain;
        public override string FallbackIconId => "nutrition";

        protected override void PopulateSpecificInput(ItemTooltipInput input, ItemRuntimeState state)
        {
            input.IsConsumable = true;
            if (ConsumeStatusEffect != null && !string.IsNullOrWhiteSpace(ConsumeStatusEffect.Body))
            {
                string seTitle = !string.IsNullOrWhiteSpace(ConsumeStatusEffect.Name)
                    ? ConsumeStatusEffect.Name
                    : "Effect";
                if (ConsumeStatusEffect.DurationSeconds > 0.5f)
                {
                    float ttl = ConsumeStatusEffect.DurationSeconds;
                    string durStr = ttl >= 60f
                        ? $"{(int)Math.Round(ttl / 60f, MidpointRounding.AwayFromZero)}m"
                        : $"{(int)Math.Round(ttl, MidpointRounding.AwayFromZero)}s";
                    seTitle = $"{seTitle} ({durStr})";
                }
                input.Callouts.Add(new CalloutInput(seTitle, ConsumeStatusEffect.Body, null, TooltipTone.Positive, "consumable"));
            }
        }
    }

    public sealed class FoodDefinition : ConsumableDefinition
    {
        private static readonly string[] Chain = { "ItemArchetype", "ConsumableArchetype", "FoodArchetype" };

        public float FoodHealth { get; set; }
        public float FoodStamina { get; set; }
        public float FoodEitr { get; set; }
        public float FoodRegen { get; set; }
        public float FoodBurnTime { get; set; }

        public override string ArchetypeName => "FoodArchetype";
        public override string[] InheritanceChain => Chain;

        protected override void PopulateSpecificInput(ItemTooltipInput input, ItemRuntimeState state)
        {
            base.PopulateSpecificInput(input, state);
            if (FoodHealth > 0f || FoodStamina > 0f || FoodEitr > 0f)
            {
                input.Consumable = new ConsumableInput
                {
                    Health = FoodHealth,
                    HealthRegen = FoodRegen,
                    Stamina = FoodStamina,
                    DurationSeconds = FoodBurnTime
                };
            }
        }

        protected override void PostProcessDocument(TooltipDocument doc, ItemRuntimeState state)
        {
            if (FoodEitr > 0f)
            {
                var coreGrid = doc.Blocks.OfType<MetricGridBlock>().FirstOrDefault(b => b.Id == TooltipDocumentBuilder.CoreStatsBlockId);
                if (coreGrid == null)
                {
                    coreGrid = new MetricGridBlock(null, 2) { Id = TooltipDocumentBuilder.CoreStatsBlockId, Order = 40 };
                    doc.AddBlock(coreGrid);
                }
                coreGrid.Metrics.Add(new TooltipMetric("Eitr", FoodEitr.ToString("0.#", CultureInfo.InvariantCulture), tone: TooltipTone.Magic, iconId: "eitr", order: 35));
            }
        }
    }

    public sealed class MeadDefinition : ConsumableDefinition
    {
        private static readonly string[] Chain = { "ItemArchetype", "ConsumableArchetype", "MeadArchetype" };

        public override string ArchetypeName => "MeadArchetype";
        public override string[] InheritanceChain => Chain;
    }

    public sealed class AmmoDefinition : ItemDefinition
    {
        private static readonly string[] Chain = { "ItemArchetype", "AmmoArchetype" };

        public DamageValues BaseDamages { get; set; } = new();

        public override string ArchetypeName => "AmmoArchetype";
        public override string[] InheritanceChain => Chain;
        public override string FallbackIconId => "ranged";

        protected override void PopulateSpecificInput(ItemTooltipInput input, ItemRuntimeState state)
        {
            var comps = new List<DamageComponentInput>();
            void Add(string name, float val)
            {
                if (val > 0.01f) comps.Add(new DamageComponentInput(name, val, val));
            }

            Add("Slash", BaseDamages.Slash);
            Add("Pierce", BaseDamages.Pierce);
            Add("Blunt", BaseDamages.Blunt);
            Add("Chop", BaseDamages.Chop);
            Add("Pickaxe", BaseDamages.Pickaxe);
            Add("Fire", BaseDamages.Fire);
            Add("Frost", BaseDamages.Frost);
            Add("Lightning", BaseDamages.Lightning);
            Add("Poison", BaseDamages.Poison);
            Add("Spirit", BaseDamages.Spirit);

            if (comps.Count > 0)
            {
                input.Attacks.Add(new AttackStepInput
                {
                    Label = "Ammo",
                    IsSecondary = false,
                    AngleDegrees = 0f,
                    ReachMeters = 0f,
                    DamageComponents = comps,
                    StaminaCost = 0f,
                    BackstabBonus = 3f,
                    StaggerMultiplier = 1f
                });
            }
        }
    }

    public sealed class ResourceDefinition : ItemDefinition
    {
        private static readonly string[] Chain = { "ItemArchetype", "ResourceArchetype" };

        public override string ArchetypeName => "ResourceArchetype";
        public override string[] InheritanceChain => Chain;
    }
}
