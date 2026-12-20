using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace VikingLib.UI.Tooltip.Model
{
    /// <summary>
    /// Single damage-type component belonging to an <see cref="AttackStepInput"/>.
    /// </summary>
    public sealed class DamageComponentInput
    {
        public string DamageType { get; set; } = string.Empty;
        public string? IconId { get; set; }
        public string? Label { get; set; }
        public float MinValue { get; set; }
        public float MaxValue { get; set; }
        public string? ColorHex { get; set; }

        public DamageComponentInput()
        {
        }

        public DamageComponentInput(
            string damageType,
            float minValue,
            float maxValue,
            string? iconId = null,
            string? label = null,
            string? colorHex = null)
        {
            DamageType = damageType ?? string.Empty;
            MinValue = minValue;
            MaxValue = maxValue;
            IconId = iconId;
            Label = label;
            ColorHex = colorHex;
        }
    }

    /// <summary>
    /// Single attack step (primary combo hit or secondary attack) for weapon tooltip generation.
    /// </summary>
    public sealed class AttackStepInput
    {
        public bool IsSecondary { get; set; }
        public string? Label { get; set; }
        public float AngleDegrees { get; set; }
        public float ReachMeters { get; set; }
        public string? ArcLabel { get; set; }
        public string? LeftIconId { get; set; }
        public string? SpellDescription { get; set; }
        public List<DamageComponentInput> DamageComponents { get; set; } = new List<DamageComponentInput>();
        public float StaminaCost { get; set; }
        public bool StaminaPerSecond { get; set; }
        public float? CleavePercent { get; set; }
        public float BackstabBonus { get; set; } = 3f;
        public float StaggerMultiplier { get; set; } = 1f;
        public List<TooltipPill> TraitPills { get; set; } = new List<TooltipPill>();
    }

    /// <summary>
    /// Shield or weapon blocking &amp; parrying parameters.
    /// </summary>
    public sealed class BlockInput
    {
        public string Label { get; set; } = "Block";
        public int BlockValue { get; set; }
        public bool CanParry { get; set; }
        public float ParryBonus { get; set; } = 1.5f;
    }

    /// <summary>
    /// Consumable food/mead stats for <c>core_stats</c> grid generation.
    /// </summary>
    public sealed class ConsumableInput
    {
        public float Health { get; set; }
        public float HealthRegen { get; set; }
        public float Stamina { get; set; }
        public float DurationSeconds { get; set; }
    }

    /// <summary>
    /// Armor rating and resistance metrics for <c>core_stats</c> grid generation.
    /// </summary>
    public sealed class ArmorInput
    {
        public float Armor { get; set; }
        public List<TooltipMetric> Resistances { get; set; } = new List<TooltipMetric>();
    }

    /// <summary>
    /// Concise mechanic callout input.
    /// </summary>
    public sealed class CalloutInput
    {
        public string Title { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public string? Tag { get; set; }
        public TooltipTone Tone { get; set; } = TooltipTone.Neutral;
        public string? IconId { get; set; }
        public TooltipVisibility Visibility { get; set; } = TooltipVisibility.Always;
        public int Order { get; set; } = 0;

        public CalloutInput()
        {
        }

        public CalloutInput(
            string title,
            string body,
            string? tag = null,
            TooltipTone tone = TooltipTone.Neutral,
            string? iconId = null,
            TooltipVisibility visibility = TooltipVisibility.Always,
            int order = 0)
        {
            Title = title ?? string.Empty;
            Body = body ?? string.Empty;
            Tag = tag;
            Tone = tone;
            IconId = iconId;
            Visibility = visibility;
            Order = order;
        }
    }

    /// <summary>
    /// Pure-C# item input DTO consumed by <see cref="TooltipDocumentBuilder"/> for both
    /// in-game <c>ItemArchetype</c> and out-of-game <c>TooltipPreviewer</c>.
    /// </summary>
    public sealed class ItemTooltipInput
    {
        public string Title { get; set; } = string.Empty;
        public string? Subtitle { get; set; }
        public int? Quality { get; set; }
        public int? MaxQuality { get; set; }
        public QualityDisplayStyle QualityStyle { get; set; } = QualityDisplayStyle.Stars;
        public string IconId { get; set; } = "placeholder";
        public string? FlavorText { get; set; }
        public TooltipTone Accent { get; set; } = TooltipTone.Accent;
        public int? Stack { get; set; }
        public int? MaxStack { get; set; }
        public float? Durability01 { get; set; }
        public string? DurabilityText { get; set; }

        public bool Teleportable { get; set; } = true;
        public bool IsConsumable { get; set; }

        /// <summary>
        /// Fractional movement speed modifier (e.g. <c>-0.05f</c> for <c>-5%</c>, <c>-0.20f</c> for <c>-20%</c>).
        /// </summary>
        public float MovementModifier { get; set; }

        public List<TooltipTag> Tags { get; set; } = new List<TooltipTag>();
        public List<AttackStepInput> Attacks { get; set; } = new List<AttackStepInput>();
        public BlockInput? Block { get; set; }
        public ConsumableInput? Consumable { get; set; }
        public ArmorInput? Armor { get; set; }
        public List<CalloutInput> Callouts { get; set; } = new List<CalloutInput>();

        public float? Weight { get; set; }
        public float? UnitWeight { get; set; }
        public string? Crafter { get; set; }
        public string? ExtendedHint { get; set; } = "[Alt] Details";
    }

    /// <summary>
    /// Shared pure-C# builder that transforms an <see cref="ItemTooltipInput"/> into a
    /// structured <see cref="TooltipDocument"/>.
    /// </summary>
    public static class TooltipDocumentBuilder
    {
        public const string CoreStatsBlockId = "core_stats";
        public const string TagsBlockId = "tags";
        public const string BlockRowId = "block";
        public const float MinimumAttackReferenceScale = 40f;

        private const float FloatEpsilon = 0.01f;
        private const float DefaultBackstabBonus = 3f;
        private const float DefaultCleavePercent = 37.5f;

        public static TooltipDocument Build(ItemTooltipInput input)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));

            var header = BuildHeader(input);
            var doc = new TooltipDocument(header);

            AddTagStrip(doc, input);
            AddAttackRows(doc, input.Attacks);
            AddBlockRow(doc, input.Block);
            AddCoreStats(doc, input.Consumable, input.Armor);
            AddCallouts(doc, input.Callouts);
            PopulateFooter(doc, input);

            return doc;
        }

        private static TooltipHeader BuildHeader(ItemTooltipInput input)
        {
            bool hasQuality = input.MaxQuality.HasValue && input.MaxQuality.Value > 1;
            int? quality = hasQuality ? input.Quality : null;
            int? maxQuality = hasQuality ? input.MaxQuality : null;
            QualityDisplayStyle qualityStyle = hasQuality
                ? (input.QualityStyle == QualityDisplayStyle.None ? QualityDisplayStyle.Stars : input.QualityStyle)
                : QualityDisplayStyle.None;

            bool isStackable = input.MaxStack.HasValue && input.MaxStack.Value > 1;
            int? stack = isStackable ? input.Stack : null;
            int? maxStack = isStackable ? input.MaxStack : null;

            return new TooltipHeader(
                title: input.Title,
                subtitle: input.Subtitle,
                quality: quality,
                maxQuality: maxQuality,
                qualityStyle: qualityStyle,
                iconId: input.IconId,
                flavorText: input.FlavorText,
                accent: input.Accent,
                stack: stack,
                maxStack: maxStack,
                durability01: input.Durability01,
                durabilityText: input.DurabilityText);
        }

        private static void AddTagStrip(TooltipDocument doc, ItemTooltipInput input)
        {
            var tags = new List<TooltipTag>();

            if (!input.Teleportable)
            {
                tags.Add(new TooltipTag("No Teleport", TooltipTone.Warning, "no_teleport"));
            }

            if (input.IsConsumable || input.Consumable != null)
            {
                tags.Add(new TooltipTag("Consumable", TooltipTone.Neutral, "consumable"));
            }

            if (input.Armor != null)
            {
                if (input.Armor.Armor > 0f)
                {
                    tags.Add(new TooltipTag(FormatNumber(input.Armor.Armor), TooltipTone.Neutral, "armor"));
                }

                if (input.Armor.Resistances != null)
                {
                    foreach (var res in input.Armor.Resistances)
                    {
                        if (res == null) continue;
                        string resLabel = string.IsNullOrWhiteSpace(res.Value)
                            ? res.Label
                            : (string.IsNullOrWhiteSpace(res.Label) ? res.Value : $"{res.Label} {res.Value}");
                        tags.Add(new TooltipTag(resLabel, res.Tone, res.IconId));
                    }
                }
            }

            if (Math.Abs(input.MovementModifier) > 0.0001f)
            {
                float percent = input.MovementModifier * 100f;
                string sign = percent > 0f ? "+" : string.Empty;
                string label = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}{1:0.#}%",
                    sign,
                    percent);
                TooltipTone tone = percent < 0f ? TooltipTone.Warning : TooltipTone.Positive;
                tags.Add(new TooltipTag(label, tone, "speed"));
            }

            if (input.Tags != null)
            {
                foreach (var tag in input.Tags)
                {
                    if (tag != null)
                    {
                        tags.Add(tag);
                    }
                }
            }

            if (tags.Count > 0)
            {
                doc.AddTagRow(tags, TooltipVisibility.Always, order: 10, id: TagsBlockId);
            }
        }

        private static void AddAttackRows(TooltipDocument doc, List<AttackStepInput>? attacks)
        {
            if (attacks == null || attacks.Count == 0)
            {
                return;
            }

            var primarySteps = attacks.Where(a => a != null && !a.IsSecondary).ToList();
            var secondarySteps = attacks.Where(a => a != null && a.IsSecondary).ToList();

            var emittedRows = new List<AttackRowBlock>();
            int order = 20;

            if (primarySteps.Count > 0)
            {
                var collapsedRuns = CollapseConsecutiveSteps(primarySteps);

                if (collapsedRuns.Count == 1)
                {
                    var step = collapsedRuns[0];
                    string title = string.IsNullOrEmpty(step.Label) ? "Primary" : step.Label!;
                    emittedRows.Add(CreateAttackRowBlock(title, step, order++, "attack_primary"));
                }
                else
                {
                    for (int i = 0; i < collapsedRuns.Count; i++)
                    {
                        var step = collapsedRuns[i];
                        string defaultTitle = i == 0
                            ? "Primary"
                            : (i == collapsedRuns.Count - 1 ? "Finisher" : string.Format(CultureInfo.InvariantCulture, "Combo {0}", i + 1));
                        string title = string.IsNullOrEmpty(step.Label) ? defaultTitle : step.Label!;
                        string id = i == 0
                            ? "attack_primary"
                            : (i == collapsedRuns.Count - 1 ? "attack_finisher" : $"attack_combo_{i + 1}");
                        emittedRows.Add(CreateAttackRowBlock(title, step, order++, id));
                    }
                }
            }

            for (int i = 0; i < secondarySteps.Count; i++)
            {
                var step = secondarySteps[i];
                string title = string.IsNullOrEmpty(step.Label) ? "Secondary" : step.Label!;
                string id = i == 0 ? "attack_secondary" : $"attack_secondary_{i + 1}";
                emittedRows.Add(CreateAttackRowBlock(title, step, order++, id));
            }

            if (emittedRows.Count == 0)
            {
                return;
            }

            float maxRowSum = 0f;
            foreach (var row in emittedRows)
            {
                float rowSum = row.Segments.Sum(s => Math.Max(s.MaxValue, s.MinValue));
                if (rowSum > maxRowSum)
                {
                    maxRowSum = rowSum;
                }
            }

            float referenceScale = Math.Max(maxRowSum, MinimumAttackReferenceScale);
            foreach (var row in emittedRows)
            {
                row.ReferenceScale = referenceScale;
                doc.AddBlock(row);
            }
        }

        private static List<AttackStepInput> CollapseConsecutiveSteps(List<AttackStepInput> steps)
        {
            var result = new List<AttackStepInput>();
            foreach (var step in steps)
            {
                if (result.Count == 0 || !AreAttackStepsEquivalent(result[result.Count - 1], step))
                {
                    result.Add(step);
                }
            }

            return result;
        }

        private static bool AreAttackStepsEquivalent(AttackStepInput a, AttackStepInput b)
        {
            if (Math.Abs(a.AngleDegrees - b.AngleDegrees) > FloatEpsilon) return false;
            if (Math.Abs(a.ReachMeters - b.ReachMeters) > FloatEpsilon) return false;
            if (!string.Equals(a.ArcLabel, b.ArcLabel, StringComparison.Ordinal)) return false;
            if (Math.Abs(a.StaminaCost - b.StaminaCost) > FloatEpsilon) return false;
            if (a.StaminaPerSecond != b.StaminaPerSecond) return false;
            if (a.CleavePercent.HasValue != b.CleavePercent.HasValue) return false;
            if (a.CleavePercent.HasValue && Math.Abs(a.CleavePercent.Value - b.CleavePercent!.Value) > FloatEpsilon) return false;
            if (Math.Abs(a.BackstabBonus - b.BackstabBonus) > FloatEpsilon) return false;
            if (Math.Abs(a.StaggerMultiplier - b.StaggerMultiplier) > FloatEpsilon) return false;

            if (a.DamageComponents.Count != b.DamageComponents.Count) return false;
            for (int i = 0; i < a.DamageComponents.Count; i++)
            {
                var da = a.DamageComponents[i];
                var db = b.DamageComponents[i];
                if (!string.Equals(da.DamageType, db.DamageType, StringComparison.Ordinal)) return false;
                if (!string.Equals(da.IconId, db.IconId, StringComparison.Ordinal)) return false;
                if (!string.Equals(da.Label, db.Label, StringComparison.Ordinal)) return false;
                if (!string.Equals(da.ColorHex, db.ColorHex, StringComparison.Ordinal)) return false;
                if (Math.Abs(da.MinValue - db.MinValue) > FloatEpsilon) return false;
                if (Math.Abs(da.MaxValue - db.MaxValue) > FloatEpsilon) return false;
            }

            if (a.TraitPills.Count != b.TraitPills.Count) return false;
            for (int i = 0; i < a.TraitPills.Count; i++)
            {
                var pa = a.TraitPills[i];
                var pb = b.TraitPills[i];
                if (!string.Equals(pa.IconId, pb.IconId, StringComparison.Ordinal)) return false;
                if (!string.Equals(pa.ValueText, pb.ValueText, StringComparison.Ordinal)) return false;
                if (!string.Equals(pa.LabelText, pb.LabelText, StringComparison.Ordinal)) return false;
                if (pa.Tone != pb.Tone) return false;
            }

            return true;
        }

        private static AttackRowBlock CreateAttackRowBlock(string title, AttackStepInput step, int order, string id)
        {
            ArcConeSpec? arc = (step.AngleDegrees > 0f || step.ReachMeters > 0f)
                ? new ArcConeSpec(step.AngleDegrees, step.ReachMeters, step.ArcLabel)
                : null;

            var segments = new List<StackedBarSegment>();
            if (step.DamageComponents != null)
            {
                var orderedComponents = step.DamageComponents
                    .Where(dc => dc != null && (dc.MaxValue > 0f || dc.MinValue > 0f))
                    .OrderBy(dc => IsUtilityDamageType(dc.DamageType) ? 1 : 0)
                    .ThenByDescending(dc => Math.Max(dc.MaxValue, dc.MinValue));

                foreach (var dc in orderedComponents)
                {
                    string iconId = string.IsNullOrEmpty(dc.IconId)
                        ? ResolveDamageIconId(dc.DamageType)
                        : dc.IconId!;
                    string label = string.IsNullOrEmpty(dc.Label) ? dc.DamageType : dc.Label!;
                    string colorHex = string.IsNullOrEmpty(dc.ColorHex)
                        ? ResolveDamageColorHex(dc.DamageType)
                        : dc.ColorHex!;

                    segments.Add(new StackedBarSegment(iconId, label, dc.MinValue, dc.MaxValue, colorHex));
                }
            }

            var pills = new List<TooltipPill>();
            if (step.StaminaCost > 0f)
            {
                string staminaVal = step.StaminaPerSecond
                    ? string.Format(CultureInfo.InvariantCulture, "{0}/s", FormatNumber(step.StaminaCost))
                    : FormatNumber(step.StaminaCost);
                pills.Add(new TooltipPill("stamina", staminaVal, string.Empty, TooltipTone.Neutral));
            }

            if (step.CleavePercent.HasValue && step.CleavePercent.Value > 0f &&
                Math.Abs(step.CleavePercent.Value - DefaultCleavePercent) > 0.5f)
            {
                TooltipTone cleaveTone = step.CleavePercent.Value > DefaultCleavePercent
                    ? TooltipTone.Positive
                    : TooltipTone.Danger;
                pills.Add(new TooltipPill(
                    "cleave",
                    string.Format(CultureInfo.InvariantCulture, "{0}%", Math.Round(step.CleavePercent.Value, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture)),
                    string.Empty,
                    cleaveTone));
            }

            if (Math.Abs(step.BackstabBonus - DefaultBackstabBonus) > FloatEpsilon)
            {
                TooltipTone backstabTone = step.BackstabBonus > DefaultBackstabBonus
                    ? TooltipTone.Positive
                    : TooltipTone.Danger;
                pills.Add(new TooltipPill(
                    "backstab_knife",
                    string.Format(CultureInfo.InvariantCulture, "{0}x", FormatNumber(step.BackstabBonus)),
                    string.Empty,
                    backstabTone));
            }

            bool dealsBlunt = segments.Any(s => string.Equals(s.Label, "Blunt", StringComparison.OrdinalIgnoreCase));
            if (dealsBlunt && step.StaggerMultiplier > 1.01f)
            {
                pills.Add(new TooltipPill(
                    "stagger",
                    string.Format(CultureInfo.InvariantCulture, "{0}x", FormatNumber(step.StaggerMultiplier)),
                    string.Empty,
                    TooltipTone.Positive));
            }

            var specialTraits = new List<TooltipPill>();
            if (step.TraitPills != null)
            {
                foreach (var trait in step.TraitPills)
                {
                    if (trait != null)
                    {
                        specialTraits.Add(trait);
                    }
                }
            }

            return new AttackRowBlock(title, arc, segments, null, pills, specialTraits)
            {
                LeftIconId = step.LeftIconId,
                SpellDescription = step.SpellDescription,
                Order = order,
                Id = id
            };
        }

        private static void AddBlockRow(TooltipDocument doc, BlockInput? block)
        {
            if (block == null || block.BlockValue <= 0)
            {
                return;
            }

            string parryText = block.CanParry
                ? string.Format(CultureInfo.InvariantCulture, "{0}x Parry", FormatNumber(block.ParryBonus))
                : "No Parry";

            doc.AddBlockRow(
                blockValue: block.BlockValue,
                parryText: parryText,
                canParry: block.CanParry,
                label: string.IsNullOrEmpty(block.Label) ? "Block" : block.Label,
                visibility: TooltipVisibility.Always,
                order: 30,
                id: BlockRowId,
                parryMultiplier: block.ParryBonus);
        }

        private static void AddCoreStats(TooltipDocument doc, ConsumableInput? consumable, ArmorInput? armor)
        {
            // Armor attributes are rendered as header pills in AddTagStrip (no lower body section).
            if (consumable == null)
            {
                return;
            }

            var metrics = new List<TooltipMetric>();

            if (consumable.Health > 0f)
            {
                metrics.Add(new TooltipMetric(
                    label: "Health",
                    value: FormatNumber(consumable.Health),
                    tone: TooltipTone.Danger,
                    iconId: "health",
                    order: 10));
            }

            if (consumable.HealthRegen > 0f)
            {
                // Valheim m_foodRegen is HP per 10-second tick -> convert to hp/s
                float hpPerSec = consumable.HealthRegen / 10f;
                metrics.Add(new TooltipMetric(
                    label: "HP Regen",
                    value: string.Format(CultureInfo.InvariantCulture, "{0:0.##} hp/s", hpPerSec),
                    tone: TooltipTone.Positive,
                    iconId: "hp_regen",
                    order: 20));
            }

            if (consumable.Stamina > 0f)
            {
                metrics.Add(new TooltipMetric(
                    label: "Stamina",
                    value: FormatNumber(consumable.Stamina),
                    tone: TooltipTone.Warning,
                    iconId: "stamina",
                    order: 30));
            }

            // Order = 40 is reserved for downstream Special stat contributors.
            if (consumable.DurationSeconds > 0f)
            {
                metrics.Add(new TooltipMetric(
                    label: "Duration",
                    value: FormatDuration(consumable.DurationSeconds),
                    tone: TooltipTone.Neutral,
                    iconId: "duration",
                    order: 50));
            }

            if (metrics.Count > 0)
            {
                doc.AddMetricGrid(
                    title: null,
                    columns: 2,
                    metrics: metrics,
                    visibility: TooltipVisibility.Always,
                    order: 40,
                    id: CoreStatsBlockId);
            }
        }

        private static void AddCallouts(TooltipDocument doc, List<CalloutInput>? callouts)
        {
            if (callouts == null || callouts.Count == 0)
            {
                return;
            }

            for (int i = 0; i < callouts.Count; i++)
            {
                var c = callouts[i];
                if (c == null) continue;

                doc.AddCallout(
                    title: c.Title,
                    body: c.Body,
                    tag: c.Tag,
                    tone: c.Tone,
                    visibility: c.Visibility,
                    order: c.Order != 0 ? c.Order : 50 + i,
                    iconId: c.IconId);
            }
        }

        private static void PopulateFooter(TooltipDocument doc, ItemTooltipInput input)
        {
            if (input.Weight.HasValue)
            {
                bool showUnitWeight = input.Stack.HasValue && input.Stack.Value > 1 && input.UnitWeight.HasValue && input.UnitWeight.Value > 0f;
                string weightText = showUnitWeight
                    ? string.Format(CultureInfo.InvariantCulture, "{0} ({1})", FormatNumber(input.Weight.Value), FormatNumber(input.UnitWeight!.Value))
                    : FormatNumber(input.Weight.Value);
                doc.AddFooterMetric(
                    label: "Weight",
                    value: weightText,
                    iconId: "weight");
            }

            if (!string.IsNullOrWhiteSpace(input.Crafter))
            {
                doc.AddFooterMetric(
                    label: "Crafter",
                    value: input.Crafter!,
                    iconId: "crafter");
            }

            if (doc.HasExtendedContent())
            {
                doc.Footer.Hint = string.IsNullOrEmpty(input.ExtendedHint) ? "[Alt] Details" : input.ExtendedHint;
            }
        }

        private static string FormatNumber(float value)
        {
            return value.ToString("0.#", CultureInfo.InvariantCulture);
        }

        private static string FormatDuration(float totalSeconds)
        {
            int rounded = (int)Math.Round(totalSeconds);
            if (rounded >= 60)
            {
                int minutes = rounded / 60;
                int seconds = rounded % 60;
                return seconds > 0
                    ? string.Format(CultureInfo.InvariantCulture, "{0}m {1}s", minutes, seconds)
                    : string.Format(CultureInfo.InvariantCulture, "{0}m", minutes);
            }

            return string.Format(CultureInfo.InvariantCulture, "{0}s", rounded);
        }

        private static bool IsUtilityDamageType(string? damageType)
        {
            string norm = (damageType ?? string.Empty).Trim().ToLowerInvariant();
            return norm is "chop" or "pickaxe";
        }

        private static string ResolveDamageIconId(string damageType)
        {
            return (damageType ?? string.Empty).Trim().ToLowerInvariant() switch
            {
                "slash" => "damage_slash",
                "pierce" => "damage_pierce",
                "blunt" => "damage_blunt",
                "fire" => "damage_fire",
                "frost" => "damage_frost",
                "lightning" => "damage_lightning",
                "poison" => "damage_poison",
                "spirit" => "damage_spirit",
                "chop" => "damage_chop",
                "pickaxe" => "damage_pickaxe",
                _ => "damage_physical"
            };
        }

        private static string ResolveDamageColorHex(string damageType)
        {
            return (damageType ?? string.Empty).Trim().ToLowerInvariant() switch
            {
                "slash" => "#8C97A4",
                "pierce" => "#B68B44",
                "blunt" => "#9B7856",
                "fire" => "#C46334",
                "frost" => "#5AA9D6",
                "lightning" => "#7A5CE0",
                "poison" => "#529944",
                "spirit" => "#D4C4F5",
                "chop" => "#A98467",
                "pickaxe" => "#8D99AE",
                _ => "#D9D9D9"
            };
        }
    }
}
