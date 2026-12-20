using System;
using System.Collections.Generic;
using System.Linq;

namespace VikingLib.UI.Tooltip.Model
{
    /// <summary>
    /// Controls when a tooltip block is displayed relative to compact/extended mode.
    /// </summary>
    public enum TooltipVisibility
    {
        Always,
        CompactOnly,
        ExtendedOnly
    }

    /// <summary>
    /// Semantic visual tone mapped by the renderer to theme colors.
    /// </summary>
    public enum TooltipTone
    {
        Neutral,
        Accent,
        Positive,
        Warning,
        Danger,
        Magic,
        Muted
    }

    /// <summary>
    /// Controls how quality or tier values are presented in the tooltip header.
    /// </summary>
    public enum QualityDisplayStyle
    {
        None,
        Stars,
        TierBadge,
        RomanNumerals
    }

    /// <summary>
    /// Header metadata for a <see cref="TooltipDocument"/>.
    /// </summary>
    public sealed class TooltipHeader
    {
        public string Title { get; set; } = string.Empty;
        public string? Subtitle { get; set; }
        public int? Quality { get; set; }
        public int? MaxQuality { get; set; }
        public QualityDisplayStyle QualityStyle { get; set; } = QualityDisplayStyle.None;
        public string IconId { get; set; } = "placeholder";
        public string? FlavorText { get; set; }
        public TooltipTone Accent { get; set; } = TooltipTone.Accent;
        public int? Stack { get; set; }
        public int? MaxStack { get; set; }
        public float? Durability01 { get; set; }
        public string? DurabilityText { get; set; }

        public TooltipHeader()
        {
        }

        public TooltipHeader(
            string title,
            string? subtitle = null,
            int? quality = null,
            int? maxQuality = null,
            QualityDisplayStyle qualityStyle = QualityDisplayStyle.None,
            string iconId = "placeholder",
            string? flavorText = null,
            TooltipTone accent = TooltipTone.Accent,
            int? stack = null,
            int? maxStack = null,
            float? durability01 = null,
            string? durabilityText = null)
        {
            Title = title ?? string.Empty;
            Subtitle = subtitle;
            Quality = quality;
            MaxQuality = maxQuality;
            QualityStyle = qualityStyle;
            IconId = string.IsNullOrEmpty(iconId) ? "placeholder" : iconId;
            FlavorText = flavorText;
            Accent = accent;
            Stack = stack;
            MaxStack = maxStack;
            Durability01 = durability01;
            DurabilityText = durabilityText;
        }
    }

    /// <summary>
    /// Base class for all layout blocks in a <see cref="TooltipDocument"/>.
    /// </summary>
    public abstract class TooltipBlock
    {
        public string? Id { get; set; }
        public TooltipVisibility Visibility { get; set; } = TooltipVisibility.Always;
        public int Order { get; set; } = 0;

        /// <summary>
        /// Returns true if this block should be shown in the given tooltip mode.
        /// </summary>
        public bool IsVisible(bool extended)
        {
            return Visibility switch
            {
                TooltipVisibility.Always => true,
                TooltipVisibility.CompactOnly => !extended,
                TooltipVisibility.ExtendedOnly => extended,
                _ => true
            };
        }
    }

    /// <summary>
    /// A single pill/tag badge rendered inside a <see cref="TagRowBlock"/>.
    /// </summary>
    public sealed class TooltipTag
    {
        public string Label { get; set; } = string.Empty;
        public TooltipTone Tone { get; set; } = TooltipTone.Neutral;
        public string? IconId { get; set; }

        public TooltipTag()
        {
        }

        public TooltipTag(string label, TooltipTone tone = TooltipTone.Neutral, string? iconId = null)
        {
            Label = label ?? string.Empty;
            Tone = tone;
            IconId = iconId;
        }
    }

    /// <summary>
    /// Horizontal wrapping row of semantic tags/badges.
    /// </summary>
    public sealed class TagRowBlock : TooltipBlock
    {
        public List<TooltipTag> Tags { get; set; } = new List<TooltipTag>();

        public TagRowBlock()
        {
        }

        public TagRowBlock(params TooltipTag[] tags)
        {
            if (tags != null)
            {
                Tags.AddRange(tags);
            }
        }

        public TagRowBlock(IEnumerable<TooltipTag> tags)
        {
            if (tags != null)
            {
                Tags.AddRange(tags);
            }
        }
    }

    /// <summary>
    /// Key-value metric cell with optional subtext, normalized progress meter, sort order, and inline badge.
    /// </summary>
    public sealed class TooltipMetric
    {
        public string Label { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
        public string? SubText { get; set; }
        public TooltipTone Tone { get; set; } = TooltipTone.Neutral;
        public float? Meter01 { get; set; }
        public string? IconId { get; set; }
        public int Order { get; set; } = 0;
        public string? InlineBadge { get; set; }
        public string? InlineBadgeIconId { get; set; }

        public TooltipMetric()
        {
        }

        public TooltipMetric(
            string label,
            string value,
            string? subText = null,
            TooltipTone tone = TooltipTone.Neutral,
            float? meter01 = null,
            string? iconId = null,
            int order = 0,
            string? inlineBadge = null,
            string? inlineBadgeIconId = null)
        {
            Label = label ?? string.Empty;
            Value = value ?? string.Empty;
            SubText = subText;
            Tone = tone;
            Meter01 = meter01;
            IconId = iconId;
            Order = order;
            InlineBadge = inlineBadge;
            InlineBadgeIconId = inlineBadgeIconId;
        }
    }

    /// <summary>
    /// Multi-column grid of <see cref="TooltipMetric"/> cells with an optional section title.
    /// </summary>
    public sealed class MetricGridBlock : TooltipBlock
    {
        public string? Title { get; set; }
        public int Columns { get; set; } = 2;
        public List<TooltipMetric> Metrics { get; set; } = new List<TooltipMetric>();

        public MetricGridBlock()
        {
        }

        public MetricGridBlock(string? title = null, int columns = 2, params TooltipMetric[] metrics)
        {
            Title = title;
            Columns = columns > 0 ? columns : 1;
            if (metrics != null)
            {
                Metrics.AddRange(metrics);
            }
        }

        public MetricGridBlock(string? title, int columns, IEnumerable<TooltipMetric> metrics)
        {
            Title = title;
            Columns = columns > 0 ? columns : 1;
            if (metrics != null)
            {
                Metrics.AddRange(metrics);
            }
        }

        /// <summary>
        /// Returns all non-null metrics stably sorted by <see cref="TooltipMetric.Order"/>.
        /// </summary>
        public IReadOnlyList<TooltipMetric> GetOrderedMetrics()
        {
            return Metrics
                .Where(m => m != null)
                .OrderBy(m => m.Order)
                .ToList();
        }
    }

    /// <summary>
    /// Describes the swing arc angle and reach for an <see cref="AttackRowBlock"/>.
    /// </summary>
    public sealed class ArcConeSpec
    {
        public float AngleDegrees { get; set; }
        public float ReachMeters { get; set; }
        public string? Label { get; set; }

        public ArcConeSpec()
        {
        }

        public ArcConeSpec(float angleDegrees, float reachMeters, string? label = null)
        {
            AngleDegrees = angleDegrees;
            ReachMeters = reachMeters;
            Label = label ?? FormatDefaultLabel(angleDegrees, reachMeters);
        }

        public string GetDisplayLabel()
        {
            return string.IsNullOrEmpty(Label)
                ? FormatDefaultLabel(AngleDegrees, ReachMeters)
                : Label!;
        }

        private static string FormatDefaultLabel(float angleDegrees, float reachMeters)
        {
            return string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "{0:0}° · {1:0.0}m",
                angleDegrees,
                reachMeters);
        }
    }

    /// <summary>
    /// Single damage-type segment within a stacked attack bar.
    /// </summary>
    public sealed class StackedBarSegment
    {
        public string IconId { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public float MinValue { get; set; }
        public float MaxValue { get; set; }
        public string ColorHex { get; set; } = "#FFFFFF";

        public StackedBarSegment()
        {
        }

        public StackedBarSegment(
            string iconId,
            string label,
            float minValue,
            float maxValue,
            string colorHex = "#FFFFFF")
        {
            IconId = iconId ?? string.Empty;
            Label = label ?? string.Empty;
            MinValue = minValue;
            MaxValue = maxValue;
            ColorHex = string.IsNullOrEmpty(colorHex) ? "#FFFFFF" : colorHex;
        }
    }

    /// <summary>
    /// Compact icon + value + label pill rendered beneath an attack row.
    /// </summary>
    public sealed class TooltipPill
    {
        public string IconId { get; set; } = string.Empty;
        public string ValueText { get; set; } = string.Empty;
        public string LabelText { get; set; } = string.Empty;
        public TooltipTone Tone { get; set; } = TooltipTone.Neutral;

        public TooltipPill()
        {
        }

        public TooltipPill(
            string iconId,
            string valueText,
            string labelText,
            TooltipTone tone = TooltipTone.Neutral)
        {
            IconId = iconId ?? string.Empty;
            ValueText = valueText ?? string.Empty;
            LabelText = labelText ?? string.Empty;
            Tone = tone;
        }
    }

    /// <summary>
    /// First-class weapon attack row displaying swing arc, stacked damage bar, and trait pills.
    /// </summary>
    /// <summary>
    /// Compact keystone or passive effect attached directly underneath a specific attack row.
    /// </summary>
    public sealed class AttackEffectNote
    {
        public string Title { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public string? IconId { get; set; }

        public AttackEffectNote()
        {
        }

        public AttackEffectNote(string title, string body, string? iconId = "keystone")
        {
            Title = title ?? string.Empty;
            Body = body ?? string.Empty;
            IconId = iconId;
        }
    }

    public sealed class AttackRowBlock : TooltipBlock
    {
        public string Title { get; set; } = string.Empty;
        public ArcConeSpec? Arc { get; set; }
        public string? LeftIconId { get; set; }
        public string? SpellDescription { get; set; }
        public List<StackedBarSegment> Segments { get; set; } = new List<StackedBarSegment>();
        public float? ReferenceScale { get; set; }
        public List<TooltipPill> Pills { get; set; } = new List<TooltipPill>();
        public List<TooltipPill> SpecialTraits { get; set; } = new List<TooltipPill>();
        public List<AttackEffectNote> Effects { get; set; } = new List<AttackEffectNote>();

        public AttackRowBlock()
        {
        }

        public AttackRowBlock(
            string title,
            ArcConeSpec? arc = null,
            IEnumerable<StackedBarSegment>? segments = null,
            float? referenceScale = null,
            IEnumerable<TooltipPill>? pills = null,
            IEnumerable<TooltipPill>? specialTraits = null)
        {
            Title = title ?? string.Empty;
            Arc = arc;
            ReferenceScale = referenceScale;
            if (segments != null)
            {
                Segments.AddRange(segments);
            }

            if (pills != null)
            {
                Pills.AddRange(pills);
            }

            if (specialTraits != null)
            {
                SpecialTraits.AddRange(specialTraits);
            }
        }
    }

    /// <summary>
    /// First-class shield/weapon block and parry summary row.
    /// </summary>
    public sealed class BlockRowBlock : TooltipBlock
    {
        public string Label { get; set; } = "Block";
        public int BlockValue { get; set; }
        public string? ParryText { get; set; }
        public bool CanParry { get; set; }
        public float ParryMultiplier { get; set; }

        public int ParryBonusBlock => CanParry && ParryMultiplier > 1f
            ? (int)Math.Round(BlockValue * (ParryMultiplier - 1f))
            : 0;

        public int ParryTotalBlock => BlockValue + ParryBonusBlock;

        public BlockRowBlock()
        {
        }

        public BlockRowBlock(
            int blockValue,
            string? parryText = null,
            bool canParry = false,
            string label = "Block",
            float parryMultiplier = 1f)
        {
            Label = string.IsNullOrEmpty(label) ? "Block" : label;
            BlockValue = blockValue;
            ParryText = parryText;
            CanParry = canParry;
            ParryMultiplier = parryMultiplier;
        }
    }

    /// <summary>
    /// Titled container card grouping nested <see cref="TooltipBlock"/> children.
    /// </summary>
    public sealed class GroupCardBlock : TooltipBlock
    {
        public string Title { get; set; } = string.Empty;
        public string? Badge { get; set; }
        public TooltipTone Tone { get; set; } = TooltipTone.Neutral;
        public string? IconId { get; set; }
        public string? VisualType { get; set; }
        public Dictionary<string, float>? VisualHints { get; set; }
        public List<TooltipBlock> Children { get; set; } = new List<TooltipBlock>();

        public GroupCardBlock()
        {
        }

        public GroupCardBlock(
            string title,
            string? badge = null,
            TooltipTone tone = TooltipTone.Neutral,
            string? iconId = null,
            string? visualType = null)
        {
            Title = title ?? string.Empty;
            Badge = badge;
            Tone = tone;
            IconId = iconId;
            VisualType = visualType;
        }

        public GroupCardBlock WithVisualHint(string key, float value)
        {
            if (string.IsNullOrEmpty(key)) throw new ArgumentException("Visual hint key cannot be null or empty.", nameof(key));
            VisualHints ??= new Dictionary<string, float>();
            VisualHints[key] = value;
            return this;
        }

        public GroupCardBlock AddChild(TooltipBlock child)
        {
            if (child == null) throw new ArgumentNullException(nameof(child));
            Children.Add(child);
            return this;
        }

        public IReadOnlyList<TooltipBlock> GetVisibleChildren(bool extended)
        {
            return Children
                .Where(c => c != null && c.IsVisible(extended))
                .OrderBy(c => c.Order)
                .ToList();
        }
    }

    /// <summary>
    /// Highlighted callout banner with title, body text, and optional right-aligned tag.
    /// </summary>
    public sealed class CalloutBlock : TooltipBlock
    {
        public string Title { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public string? Tag { get; set; }
        public TooltipTone Tone { get; set; } = TooltipTone.Neutral;
        public string? IconId { get; set; }

        public CalloutBlock()
        {
        }

        public CalloutBlock(
            string title,
            string body,
            string? tag = null,
            TooltipTone tone = TooltipTone.Neutral,
            string? iconId = null)
        {
            Title = title ?? string.Empty;
            Body = body ?? string.Empty;
            Tag = tag;
            Tone = tone;
            IconId = iconId;
        }
    }

    /// <summary>
    /// Column definition for a <see cref="MatrixBlock"/>.
    /// </summary>
    public sealed class MatrixColumn
    {
        public string? IconId { get; set; }
        public string Label { get; set; } = string.Empty;

        public MatrixColumn()
        {
        }

        public MatrixColumn(string label, string? iconId = null)
        {
            Label = label ?? string.Empty;
            IconId = iconId;
        }
    }

    /// <summary>
    /// Row entry for a <see cref="MatrixBlock"/>.
    /// </summary>
    public sealed class MatrixRow
    {
        public string RowLabel { get; set; } = string.Empty;
        public string? Badge { get; set; }
        public List<string> Cells { get; set; } = new List<string>();
        public TooltipTone Tone { get; set; } = TooltipTone.Neutral;

        public MatrixRow()
        {
        }

        public MatrixRow(
            string rowLabel,
            IEnumerable<string>? cells = null,
            string? badge = null,
            TooltipTone tone = TooltipTone.Neutral)
        {
            RowLabel = rowLabel ?? string.Empty;
            Badge = badge;
            Tone = tone;
            if (cells != null)
            {
                Cells.AddRange(cells);
            }
        }
    }

    /// <summary>
    /// Compact tabular/icon-header comparison matrix block.
    /// </summary>
    public sealed class MatrixBlock : TooltipBlock
    {
        public string? Title { get; set; }
        public List<MatrixColumn> Columns { get; set; } = new List<MatrixColumn>();
        public List<MatrixRow> Rows { get; set; } = new List<MatrixRow>();

        public MatrixBlock()
        {
        }

        public MatrixBlock(
            string? title = null,
            IEnumerable<MatrixColumn>? columns = null,
            IEnumerable<MatrixRow>? rows = null)
        {
            Title = title;
            if (columns != null)
            {
                Columns.AddRange(columns);
            }

            if (rows != null)
            {
                Rows.AddRange(rows);
            }
        }

        public MatrixBlock AddColumn(string label, string? iconId = null)
        {
            Columns.Add(new MatrixColumn(label, iconId));
            return this;
        }

        public MatrixBlock AddRow(
            string rowLabel,
            IEnumerable<string>? cells = null,
            string? badge = null,
            TooltipTone tone = TooltipTone.Neutral)
        {
            Rows.Add(new MatrixRow(rowLabel, cells, badge, tone));
            return this;
        }
    }

    /// <summary>
    /// Plain or italic styled paragraph block.
    /// </summary>
    public sealed class TextBlock : TooltipBlock
    {
        public string Text { get; set; } = string.Empty;
        public TooltipTone Tone { get; set; } = TooltipTone.Neutral;
        public bool Italic { get; set; }

        public TextBlock()
        {
        }

        public TextBlock(string text, TooltipTone tone = TooltipTone.Neutral, bool italic = false)
        {
            Text = text ?? string.Empty;
            Tone = tone;
            Italic = italic;
        }
    }

    /// <summary>
    /// Horizontal visual separator between blocks.
    /// </summary>
    public sealed class DividerBlock : TooltipBlock
    {
    }

    /// <summary>
    /// Footer bar containing summary metrics and an optional interaction hint.
    /// </summary>
    public sealed class TooltipFooter
    {
        public List<TooltipMetric> Metrics { get; set; } = new List<TooltipMetric>();
        public string? Hint { get; set; }

        public TooltipFooter()
        {
        }

        public TooltipFooter(string? hint, params TooltipMetric[] metrics)
        {
            Hint = hint;
            if (metrics != null)
            {
                Metrics.AddRange(metrics);
            }
        }
    }

    /// <summary>
    /// Pure-C#, item-agnostic structured tooltip document model.
    /// </summary>
    public sealed class TooltipDocument
    {
        public TooltipHeader Header { get; set; } = new TooltipHeader();
        public List<TooltipBlock> Blocks { get; set; } = new List<TooltipBlock>();
        public TooltipFooter Footer { get; set; } = new TooltipFooter();

        public TooltipDocument()
        {
        }

        public TooltipDocument(TooltipHeader header)
        {
            Header = header ?? throw new ArgumentNullException(nameof(header));
        }

        public TooltipDocument AddBlock(TooltipBlock block)
        {
            if (block == null) throw new ArgumentNullException(nameof(block));
            Blocks.Add(block);
            return this;
        }

        public TooltipDocument AddTagRow(params TooltipTag[] tags)
        {
            return AddBlock(new TagRowBlock(tags));
        }

        public TooltipDocument AddTagRow(
            IEnumerable<TooltipTag> tags,
            TooltipVisibility visibility = TooltipVisibility.Always,
            int order = 0,
            string? id = null)
        {
            return AddBlock(new TagRowBlock(tags)
            {
                Visibility = visibility,
                Order = order,
                Id = id
            });
        }

        public TooltipDocument AddMetricGrid(
            string? title,
            int columns,
            IEnumerable<TooltipMetric> metrics,
            TooltipVisibility visibility = TooltipVisibility.Always,
            int order = 0,
            string? id = null)
        {
            return AddBlock(new MetricGridBlock(title, columns, metrics)
            {
                Visibility = visibility,
                Order = order,
                Id = id
            });
        }

        public TooltipDocument AddAttackRow(
            string title,
            ArcConeSpec? arc = null,
            IEnumerable<StackedBarSegment>? segments = null,
            float? referenceScale = null,
            IEnumerable<TooltipPill>? pills = null,
            TooltipVisibility visibility = TooltipVisibility.Always,
            int order = 0,
            string? id = null,
            IEnumerable<TooltipPill>? specialTraits = null)
        {
            return AddBlock(new AttackRowBlock(title, arc, segments, referenceScale, pills, specialTraits)
            {
                Visibility = visibility,
                Order = order,
                Id = id
            });
        }

        public TooltipDocument AddBlockRow(
            int blockValue,
            string? parryText = null,
            bool canParry = false,
            string label = "Block",
            TooltipVisibility visibility = TooltipVisibility.Always,
            int order = 0,
            string? id = null,
            float parryMultiplier = 1f)
        {
            return AddBlock(new BlockRowBlock(blockValue, parryText, canParry, label, parryMultiplier)
            {
                Visibility = visibility,
                Order = order,
                Id = id
            });
        }

        public TooltipDocument AddGroupCard(
            string title,
            string? badge = null,
            TooltipTone tone = TooltipTone.Neutral,
            Action<GroupCardBlock>? configure = null,
            TooltipVisibility visibility = TooltipVisibility.Always,
            int order = 0,
            string? id = null,
            string? iconId = null,
            string? visualType = null)
        {
            var card = new GroupCardBlock(title, badge, tone, iconId, visualType)
            {
                Visibility = visibility,
                Order = order,
                Id = id
            };
            configure?.Invoke(card);
            return AddBlock(card);
        }

        public TooltipDocument AddCallout(
            string title,
            string body,
            string? tag = null,
            TooltipTone tone = TooltipTone.Neutral,
            TooltipVisibility visibility = TooltipVisibility.Always,
            int order = 0,
            string? id = null,
            string? iconId = null)
        {
            return AddBlock(new CalloutBlock(title, body, tag, tone, iconId)
            {
                Visibility = visibility,
                Order = order,
                Id = id
            });
        }

        /// <summary>
        /// Attaches an attack-specific keystone or passive effect directly underneath the matching
        /// <see cref="AttackRowBlock"/> (e.g. <c>"Primary"</c>, <c>"Finisher"</c>, <c>"Secondary"</c>).
        /// Falls back to a bottom <see cref="CalloutBlock"/> if no matching attack row exists.
        /// </summary>
        public TooltipDocument AddAttackEffect(
            string targetAttackTitle,
            string title,
            string body,
            string? iconId = "keystone",
            TooltipTone tone = TooltipTone.Accent,
            TooltipVisibility visibility = TooltipVisibility.Always,
            int fallbackOrder = 62)
        {
            if (!string.IsNullOrWhiteSpace(targetAttackTitle))
            {
                for (int i = 0; i < Blocks.Count; i++)
                {
                    if (Blocks[i] is AttackRowBlock row &&
                        string.Equals(row.Title, targetAttackTitle, StringComparison.OrdinalIgnoreCase))
                    {
                        row.Effects.Add(new AttackEffectNote(title, body, iconId));
                        return this;
                    }
                }
            }

            return AddCallout(title, body, tag: null, tone: tone, visibility: visibility, order: fallbackOrder, iconId: iconId);
        }

        public TooltipDocument AddMatrix(
            string? title = null,
            IEnumerable<MatrixColumn>? columns = null,
            IEnumerable<MatrixRow>? rows = null,
            Action<MatrixBlock>? configure = null,
            TooltipVisibility visibility = TooltipVisibility.Always,
            int order = 0,
            string? id = null)
        {
            var matrix = new MatrixBlock(title, columns, rows)
            {
                Visibility = visibility,
                Order = order,
                Id = id
            };
            configure?.Invoke(matrix);
            return AddBlock(matrix);
        }

        public TooltipDocument AddText(
            string text,
            TooltipTone tone = TooltipTone.Neutral,
            bool italic = false,
            TooltipVisibility visibility = TooltipVisibility.Always,
            int order = 0,
            string? id = null)
        {
            return AddBlock(new TextBlock(text, tone, italic)
            {
                Visibility = visibility,
                Order = order,
                Id = id
            });
        }

        public TooltipDocument AddDivider(
            TooltipVisibility visibility = TooltipVisibility.Always,
            int order = 0,
            string? id = null)
        {
            return AddBlock(new DividerBlock
            {
                Visibility = visibility,
                Order = order,
                Id = id
            });
        }

        public TooltipDocument AddFooterMetric(
            string label,
            string value,
            string? subText = null,
            TooltipTone tone = TooltipTone.Neutral,
            float? meter01 = null,
            string? iconId = null)
        {
            Footer.Metrics.Add(new TooltipMetric(label, value, subText, tone, meter01, iconId));
            return this;
        }

        public TooltipDocument AddFooterMetric(TooltipMetric metric)
        {
            if (metric == null) throw new ArgumentNullException(nameof(metric));
            Footer.Metrics.Add(metric);
            return this;
        }

        /// <summary>
        /// Returns all blocks visible for the requested mode, stably sorted by <see cref="TooltipBlock.Order"/>.
        /// </summary>
        public IReadOnlyList<TooltipBlock> GetVisibleBlocks(bool extended)
        {
            return Blocks
                .Where(b => b != null && b.IsVisible(extended))
                .OrderBy(b => b.Order)
                .ToList();
        }

        /// <summary>
        /// Returns true if this document contains any block (including nested <see cref="GroupCardBlock.Children"/>)
        /// with <see cref="TooltipBlock.Visibility"/> set to <see cref="TooltipVisibility.ExtendedOnly"/>.
        /// </summary>
        public bool HasExtendedContent()
        {
            return HasExtendedContent(Blocks);
        }

        private static bool HasExtendedContent(IEnumerable<TooltipBlock>? blocks)
        {
            if (blocks == null) return false;

            foreach (var block in blocks)
            {
                if (block == null) continue;
                if (block.Visibility == TooltipVisibility.ExtendedOnly)
                {
                    return true;
                }

                if (block is GroupCardBlock group && HasExtendedContent(group.Children))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
