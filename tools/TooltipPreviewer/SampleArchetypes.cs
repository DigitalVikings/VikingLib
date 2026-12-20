using System;
using System.Collections.Generic;
using System.Globalization;
using VikingLib.UI.Tooltip.Model;

namespace TooltipPreviewer
{
    /// <summary>
    /// Subject payload passed into <see cref="ITooltipContext"/> for item tooltips.
    /// </summary>
    public sealed class TooltipItemSubject
    {
        public TestItemInstance Instance { get; }
        public PrefabDef Prefab { get; }

        public TooltipItemSubject(TestItemInstance instance, PrefabDef prefab)
        {
            Instance = instance;
            Prefab = prefab;
        }
    }

    /// <summary>
    /// Hybrid archetype base class. Maps <see cref="TestItemInstance"/> + <see cref="PrefabDef"/>
    /// into an <see cref="ItemTooltipInput"/> and delegates layout construction to the shared
    /// <see cref="TooltipDocumentBuilder.Build(ItemTooltipInput)"/>.
    /// </summary>
    public abstract class PreviewItemArchetype
    {
        protected virtual QualityDisplayStyle QualityStyle => QualityDisplayStyle.Stars;
        protected virtual TooltipTone HeaderAccent => TooltipTone.Accent;

        public virtual TooltipDocument BuildTooltip(TestItemInstance inst, PrefabDef def)
        {
            var input = BuildInput(inst, def);
            return TooltipDocumentBuilder.Build(input);
        }

        protected virtual ItemTooltipInput BuildInput(TestItemInstance inst, PrefabDef def)
        {
            float? durability01 = null;
            string? durabilityText = null;
            if (def.BaseDurability > 0f && inst.Durability.HasValue)
            {
                float maxDur = def.GetMaxDurability(inst.Quality);
                float curDur = Math.Clamp(inst.Durability.Value, 0f, maxDur);
                durability01 = maxDur > 0f ? curDur / maxDur : 0f;
                durabilityText = string.Format(CultureInfo.InvariantCulture, "{0:0}/{1:0}", curDur, maxDur);
            }

            var input = new ItemTooltipInput
            {
                Title = def.DisplayName,
                Subtitle = def.Subtitle,
                Quality = def.MaxQuality > 1 ? inst.Quality : null,
                MaxQuality = def.MaxQuality > 1 ? def.MaxQuality : null,
                QualityStyle = def.MaxQuality > 1 ? QualityStyle : QualityDisplayStyle.None,
                IconId = def.IconId,
                FlavorText = def.FlavorText,
                Accent = HeaderAccent,
                Stack = def.MaxStack > 1 ? inst.Stack : null,
                MaxStack = def.MaxStack > 1 ? def.MaxStack : null,
                Durability01 = durability01,
                DurabilityText = durabilityText,
                Teleportable = def.Teleportable,
                IsConsumable = def.Category == PrefabCategory.Food,
                MovementModifier = def.MovementModifier,
                Weight = def.Weight * Math.Max(1, inst.Stack),
                UnitWeight = def.Weight,
                Crafter = inst.Crafter,
                ExtendedHint = "[Alt] Details"
            };

            PopulateCombatInput(input, inst, def);
            ConfigureInput(input, inst, def);

            return input;
        }

        protected virtual void ConfigureInput(ItemTooltipInput input, TestItemInstance inst, PrefabDef def)
        {
        }

        private static void PopulateCombatInput(ItemTooltipInput input, TestItemInstance inst, PrefabDef def)
        {
            if (def.AttackCombos.Count > 0)
            {
                var dmg = def.BaseDamage.ScaledByQuality(def.DamagePerLevel, inst.Quality);
                bool isBow = def.Category == PrefabCategory.Bow;

                foreach (var combo in def.AttackCombos)
                {
                    bool isSecondary = string.Equals(combo.ShortTag, "Sec", StringComparison.OrdinalIgnoreCase);
                    float staminaCost = isBow && def.DrawStaminaPerSec > 0f && isSecondary
                        ? def.DrawStaminaPerSec
                        : combo.StaminaCost;
                    bool staminaPerSecond = isBow && def.DrawStaminaPerSec > 0f && isSecondary;

                    var step = new AttackStepInput
                    {
                        IsSecondary = isSecondary,
                        Label = null, // Let TooltipDocumentBuilder assign Primary / Finisher / Secondary
                        AngleDegrees = combo.ArcDegrees,
                        ReachMeters = combo.ReachMeters,
                        StaminaCost = staminaCost,
                        StaminaPerSecond = staminaPerSecond,
                        CleavePercent = combo.CleavePct > 0f ? combo.CleavePct : null,
                        BackstabBonus = def.BackstabBonus,
                        StaggerMultiplier = combo.StaggerMult
                    };

                    float mult = combo.DamageMultiplier;
                    float physical = dmg.Slash + dmg.Pierce + dmg.Blunt;
                    if (physical > 0f)
                    {
                        string physType = combo.DamageIconId is "slash" or "pierce" or "blunt"
                            ? combo.DamageIconId
                            : (dmg.Slash >= dmg.Pierce && dmg.Slash >= dmg.Blunt ? "slash" : dmg.Pierce >= dmg.Blunt ? "pierce" : "blunt");
                        var (min, max) = ComputeSkillDamageRange(physical * mult, inst.SkillLevel);
                        step.DamageComponents.Add(new DamageComponentInput(
                            CultureInfo.InvariantCulture.TextInfo.ToTitleCase(physType),
                            (float)Math.Round(min),
                            (float)Math.Round(max)));
                    }

                    if (dmg.Spirit > 0f)
                    {
                        var (min, max) = ComputeSkillDamageRange(dmg.Spirit * mult, inst.SkillLevel);
                        step.DamageComponents.Add(new DamageComponentInput(
                            "Spirit",
                            (float)Math.Round(min),
                            (float)Math.Round(max)));
                    }

                    if (dmg.Poison > 0f)
                    {
                        var (min, max) = ComputeSkillDamageRange(dmg.Poison * mult, inst.SkillLevel);
                        step.DamageComponents.Add(new DamageComponentInput(
                            "Poison",
                            (float)Math.Round(min),
                            (float)Math.Round(max)));
                    }

                    input.Attacks.Add(step);
                }
            }

            if (def.BlockPower > 0f)
            {
                input.Block = new BlockInput
                {
                    Label = "Block",
                    BlockValue = (int)Math.Round(def.GetBlockPower(inst.Quality)),
                    CanParry = def.ParryBonus > 1f,
                    ParryBonus = def.ParryBonus
                };
            }
        }

        protected static (float Min, float Max) ComputeSkillDamageRange(float baseVal, int? skillLevel)
        {
            if (!skillLevel.HasValue) return (baseVal, baseVal);
            float sf = Math.Clamp(skillLevel.Value, 0, 100) / 100f;
            float minMult = 0.25f + 0.60f * sf;
            float maxMult = Math.Min(1.0f, 0.55f + 0.75f * sf);
            return (baseVal * minMult, baseVal * maxMult);
        }
    }

    public class Sword1HArchetype : PreviewItemArchetype
    {
        protected override QualityDisplayStyle QualityStyle => QualityDisplayStyle.Stars;
    }

    public sealed class SilverSwordArchetype : Sword1HArchetype
    {
        protected override QualityDisplayStyle QualityStyle => QualityDisplayStyle.Stars;
        protected override TooltipTone HeaderAccent => TooltipTone.Magic;
    }

    public sealed class KnifeArchetype : PreviewItemArchetype
    {
        protected override QualityDisplayStyle QualityStyle => QualityDisplayStyle.Stars;
        protected override TooltipTone HeaderAccent => TooltipTone.Accent;
    }

    public sealed class Battleaxe2HArchetype : PreviewItemArchetype
    {
        protected override QualityDisplayStyle QualityStyle => QualityDisplayStyle.TierBadge;
        protected override TooltipTone HeaderAccent => TooltipTone.Warning;
    }

    public sealed class TowerShieldArchetype : PreviewItemArchetype
    {
        protected override QualityDisplayStyle QualityStyle => QualityDisplayStyle.TierBadge;
    }

    public sealed class ArmorArchetype : PreviewItemArchetype
    {
        protected override QualityDisplayStyle QualityStyle => QualityDisplayStyle.RomanNumerals;

        protected override void ConfigureInput(ItemTooltipInput input, TestItemInstance inst, PrefabDef def)
        {
            input.Armor = new ArmorInput
            {
                Armor = def.GetArmor(inst.Quality)
            };
        }
    }

    public sealed class FoodArchetype : PreviewItemArchetype
    {
        protected override QualityDisplayStyle QualityStyle => QualityDisplayStyle.None;
        protected override TooltipTone HeaderAccent => TooltipTone.Positive;

        protected override void ConfigureInput(ItemTooltipInput input, TestItemInstance inst, PrefabDef def)
        {
            input.Consumable = new ConsumableInput
            {
                Health = def.FoodHp,
                HealthRegen = def.FoodRegenHp,
                Stamina = def.FoodStamina,
                DurationSeconds = def.FoodDurationSec
            };
        }
    }

    public sealed class BowArchetype : PreviewItemArchetype
    {
        protected override QualityDisplayStyle QualityStyle => QualityDisplayStyle.Stars;
    }

    public sealed class ResourceArchetype : PreviewItemArchetype
    {
        protected override QualityDisplayStyle QualityStyle => QualityDisplayStyle.None;
        protected override TooltipTone HeaderAccent => TooltipTone.Neutral;
    }

    public static class ArchetypeRegistry
    {
        private static readonly Dictionary<string, PreviewItemArchetype> _itemOverrides =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["SwordSilver"] = new SilverSwordArchetype()
            };

        private static readonly Dictionary<PrefabCategory, PreviewItemArchetype> _categoryArchetypes = new()
        {
            [PrefabCategory.Sword1H] = new Sword1HArchetype(),
            [PrefabCategory.Knife] = new KnifeArchetype(),
            [PrefabCategory.Battleaxe2H] = new Battleaxe2HArchetype(),
            [PrefabCategory.TowerShield] = new TowerShieldArchetype(),
            [PrefabCategory.Armor] = new ArmorArchetype(),
            [PrefabCategory.Food] = new FoodArchetype(),
            [PrefabCategory.Bow] = new BowArchetype(),
            [PrefabCategory.Resource] = new ResourceArchetype()
        };

        public static PreviewItemArchetype Resolve(PrefabDef def)
        {
            if (_itemOverrides.TryGetValue(def.PrefabId, out var specific))
            {
                return specific;
            }
            return _categoryArchetypes[def.Category];
        }
    }
}
