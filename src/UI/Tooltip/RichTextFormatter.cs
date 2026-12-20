#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using VikingLib.UI.Tooltip.Model;

namespace VikingLib.UI.Tooltip
{
    /// <summary>
    /// Clean Unity rich-text fallback renderer for <see cref="TooltipDocument"/>.
    /// Used for inline crafting descriptions (e.g. <c>InventoryGui.UpdateRecipe</c>)
    /// and when custom uGUI tooltips are disabled.
    /// </summary>
    public static class RichTextFormatter
    {
        private const string HexAmber = "#E5A93C";
        private const string HexGold = "#F5C251";
        private const string HexParchment = "#F2E6D0";
        private const string HexMuted = "#B8A487";
        private const string HexPositive = "#6BA86E";
        private const string HexWarning = "#E5A93C";
        private const string HexDanger = "#C9605A";
        private const string HexMagic = "#5B9BD5";

        /// <summary>
        /// Formats <paramref name="doc"/> into Unity rich text suitable for vanilla TMP/Text fields.
        /// </summary>
        public static string Format(TooltipDocument? doc, bool isExtended)
        {
            if (doc == null) return string.Empty;

            var sb = new StringBuilder(512);
            var header = doc.Header;

            if (!string.IsNullOrWhiteSpace(header.Subtitle))
            {
                AppendLine(sb, $"<color={HexMuted}>{Escape(header.Subtitle!)}</color>");
            }

            if (!string.IsNullOrWhiteSpace(header.FlavorText))
            {
                AppendLine(sb, $"<i><color={HexParchment}>{Escape(header.FlavorText!)}</color></i>");
            }

            if (header.Quality.HasValue && header.MaxQuality.HasValue && header.MaxQuality.Value > 1)
            {
                AppendLine(sb, $"Quality: <color={HexGold}>{header.Quality.Value}/{header.MaxQuality.Value}</color>");
            }

            if (header.Stack.HasValue && header.MaxStack.HasValue && header.MaxStack.Value > 1)
            {
                AppendLine(sb, $"Stack: <color={HexParchment}>{header.Stack.Value}/{header.MaxStack.Value}</color>");
            }

            if (!string.IsNullOrWhiteSpace(header.DurabilityText))
            {
                AppendLine(sb, $"Durability: <color={HexAmber}>{Escape(header.DurabilityText!)}</color>");
            }

            IReadOnlyList<TooltipBlock> blocks = doc.GetVisibleBlocks(isExtended);
            for (int i = 0; i < blocks.Count; i++)
            {
                AppendBlock(sb, blocks[i], isExtended, indent: string.Empty);
            }

            if (doc.Footer.Metrics.Count > 0)
            {
                for (int i = 0; i < doc.Footer.Metrics.Count; i++)
                {
                    var m = doc.Footer.Metrics[i];
                    if (m == null) continue;
                    AppendLine(sb, $"{Escape(m.Label)}: <color={ToneHex(m.Tone)}>{Escape(m.Value)}</color>");
                }
            }

            if (!isExtended && doc.HasExtendedContent() && !string.IsNullOrWhiteSpace(doc.Footer.Hint))
            {
                AppendLine(sb, $"<color={HexMuted}><i>{Escape(doc.Footer.Hint!)}</i></color>");
            }

            return sb.ToString();
        }

        private static void AppendBlock(StringBuilder sb, TooltipBlock block, bool isExtended, string indent)
        {
            switch (block)
            {
                case TagRowBlock tagRow when tagRow.Tags.Count > 0:
                {
                    var parts = new List<string>(tagRow.Tags.Count);
                    for (int i = 0; i < tagRow.Tags.Count; i++)
                    {
                        var t = tagRow.Tags[i];
                        if (t == null || string.IsNullOrWhiteSpace(t.Label)) continue;
                        parts.Add($"<color={ToneHex(t.Tone)}>[{Escape(t.Label)}]</color>");
                    }
                    if (parts.Count > 0)
                    {
                        AppendLine(sb, indent + string.Join(" ", parts));
                    }
                    break;
                }

                case AttackRowBlock attackRow:
                {
                    var headerParts = new StringBuilder();
                    headerParts.Append(indent);
                    headerParts.Append($"<b><color={HexGold}>{Escape(attackRow.Title)}</color></b>");
                    if (attackRow.Arc != null)
                    {
                        headerParts.Append($" <color={HexMuted}>({Escape(attackRow.Arc.GetDisplayLabel())})</color>");
                    }

                    if (attackRow.Segments.Count > 0)
                    {
                        var segParts = new List<string>(attackRow.Segments.Count);
                        for (int i = 0; i < attackRow.Segments.Count; i++)
                        {
                            var seg = attackRow.Segments[i];
                            if (seg == null) continue;
                            string range = FormatRange(seg.MinValue, seg.MaxValue);
                            string hex = string.IsNullOrWhiteSpace(seg.ColorHex) ? HexParchment : seg.ColorHex;
                            segParts.Add($"<color={hex}>{Escape(seg.Label)} {range}</color>");
                        }
                        if (segParts.Count > 0)
                        {
                            headerParts.Append(": ");
                            headerParts.Append(string.Join(" + ", segParts));
                        }
                    }

                    AppendLine(sb, headerParts.ToString());

                    if (attackRow.Pills.Count > 0)
                    {
                        var pillParts = new List<string>(attackRow.Pills.Count);
                        for (int i = 0; i < attackRow.Pills.Count; i++)
                        {
                            var p = attackRow.Pills[i];
                            if (p == null) continue;
                            pillParts.Add($"<color={ToneHex(p.Tone)}>{Escape(p.ValueText)} {Escape(p.LabelText)}</color>");
                        }
                        if (pillParts.Count > 0)
                        {
                            AppendLine(sb, indent + "  " + string.Join(" · ", pillParts));
                        }
                    }
                    break;
                }

                case BlockRowBlock blockRow:
                {
                    string parryPart = !string.IsNullOrWhiteSpace(blockRow.ParryText)
                        ? $" <color={(blockRow.CanParry ? HexGold : HexMuted)}>({Escape(blockRow.ParryText!)})</color>"
                        : string.Empty;
                    AppendLine(sb, $"{indent}<b>{Escape(blockRow.Label)}</b>: <color={HexAmber}>{blockRow.BlockValue}</color>{parryPart}");
                    break;
                }

                case MetricGridBlock grid:
                {
                    if (!string.IsNullOrWhiteSpace(grid.Title))
                    {
                        AppendLine(sb, $"{indent}<b><color={HexGold}>{Escape(grid.Title!)}</color></b>");
                    }

                    IReadOnlyList<TooltipMetric> ordered = grid.GetOrderedMetrics();
                    for (int i = 0; i < ordered.Count; i++)
                    {
                        var m = ordered[i];
                        string badge = !string.IsNullOrWhiteSpace(m.InlineBadge)
                            ? $" <color={HexPositive}>[{Escape(m.InlineBadge!)}]</color>"
                            : string.Empty;
                        string sub = !string.IsNullOrWhiteSpace(m.SubText)
                            ? $" <color={HexMuted}>({Escape(m.SubText!)})</color>"
                            : string.Empty;
                        AppendLine(sb, $"{indent}{Escape(m.Label)}: <color={ToneHex(m.Tone)}>{Escape(m.Value)}</color>{badge}{sub}");
                    }
                    break;
                }

                case GroupCardBlock group:
                {
                    string badge = !string.IsNullOrWhiteSpace(group.Badge)
                        ? $" <color={HexMuted}>[{Escape(group.Badge!)}]</color>"
                        : string.Empty;
                    AppendLine(sb, $"{indent}<b><color={ToneHex(group.Tone)}>{Escape(group.Title)}</color></b>{badge}");
                    IReadOnlyList<TooltipBlock> children = group.GetVisibleChildren(isExtended);
                    for (int i = 0; i < children.Count; i++)
                    {
                        AppendBlock(sb, children[i], isExtended, indent + "  ");
                    }
                    break;
                }

                case CalloutBlock callout:
                {
                    string tag = !string.IsNullOrWhiteSpace(callout.Tag)
                        ? $" <color={HexMuted}>[{Escape(callout.Tag!)}]</color>"
                        : string.Empty;
                    AppendLine(sb, $"{indent}<b><color={ToneHex(callout.Tone)}>{Escape(callout.Title)}</color></b>{tag}: {Escape(callout.Body)}");
                    break;
                }

                case MatrixBlock matrix:
                {
                    if (!string.IsNullOrWhiteSpace(matrix.Title))
                    {
                        AppendLine(sb, $"{indent}<b><color={HexGold}>{Escape(matrix.Title!)}</color></b>");
                    }
                    for (int i = 0; i < matrix.Rows.Count; i++)
                    {
                        var r = matrix.Rows[i];
                        if (r == null) continue;
                        string cells = r.Cells.Count > 0 ? ": " + string.Join(" | ", r.Cells) : string.Empty;
                        AppendLine(sb, $"{indent}<color={ToneHex(r.Tone)}>{Escape(r.RowLabel)}</color>{cells}");
                    }
                    break;
                }

                case TextBlock text:
                {
                    string formatted = text.Italic ? $"<i>{Escape(text.Text)}</i>" : Escape(text.Text);
                    AppendLine(sb, $"{indent}<color={ToneHex(text.Tone)}>{formatted}</color>");
                    break;
                }

                case DividerBlock:
                    AppendLine(sb, $"{indent}<color={HexMuted}>────────</color>");
                    break;
            }
        }

        private static string FormatRange(float min, float max)
        {
            string minStr = MathfRound(min).ToString("0.#", CultureInfo.InvariantCulture);
            string maxStr = MathfRound(max).ToString("0.#", CultureInfo.InvariantCulture);
            return string.Equals(minStr, maxStr, StringComparison.Ordinal)
                ? minStr
                : $"{minStr}–{maxStr}";
        }

        private static float MathfRound(float value) => (float)Math.Round(value, 1);

        private static string ToneHex(TooltipTone tone)
        {
            return tone switch
            {
                TooltipTone.Accent => HexAmber,
                TooltipTone.Positive => HexPositive,
                TooltipTone.Warning => HexWarning,
                TooltipTone.Danger => HexDanger,
                TooltipTone.Magic => HexMagic,
                TooltipTone.Muted => HexMuted,
                _ => HexParchment
            };
        }

        private static void AppendLine(StringBuilder sb, string line)
        {
            if (sb.Length > 0)
            {
                sb.Append('\n');
            }
            sb.Append(line);
        }

        private static string Escape(string text)
        {
            return Localization.instance != null ? Localization.instance.Localize(text) : text;
        }
    }
}
