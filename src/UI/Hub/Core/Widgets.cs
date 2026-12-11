#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;

namespace VikingLib.UI.Hub.Core
{
    public enum TextStyle
    {
        Title,
        Heading,
        Subheading,
        Body,
        Caption,
        Muted
    }

    public enum TextAlign
    {
        Left,
        Center,
        Right
    }

    /// <summary>
    /// Base class for all pure-C# VikingHub UI widget nodes.
    /// </summary>
    public abstract class HubNode
    {
        public string Id { get; set; } = string.Empty;
        public bool Visible { get; set; } = true;
        public float? FixedWidth { get; set; }
        public float? FixedHeight { get; set; }
        public float? MinHeight { get; set; }
        public int? PreferredColumn { get; set; }
        public float FlexWeight { get; set; } = 1f;
        public string? Tag { get; set; }

        public virtual IEnumerable<HubNode> GetChildren() => Array.Empty<HubNode>();
    }

    /// <summary>
    /// Tab descriptor rendered in the Hub top bar chrome.
    /// </summary>
    public sealed class HubTabItem
    {
        public HubTabItem(string id, string label, bool isActive = false, string? badge = null)
        {
            Id = id ?? string.Empty;
            Label = label ?? string.Empty;
            IsActive = isActive;
            Badge = badge;
        }

        public string Id { get; set; }
        public string Label { get; set; }
        public bool IsActive { get; set; }
        public string? Badge { get; set; }
    }

    /// <summary>
    /// Top-level view model representing a complete Hub screen and its top navigation chrome.
    /// </summary>
    public sealed class HubView : HubNode
    {
        public string ViewTitle { get; set; } = "VikingHub";
        public bool ShowBackToHub { get; set; } = true;
        public List<HubTabItem> Tabs { get; } = new();
        public HubNode? Root { get; set; }

        public override IEnumerable<HubNode> GetChildren()
        {
            if (Root != null)
                yield return Root;
        }
    }

    /// <summary>
    /// Two-column master-detail layout (left master pane + right detail pane).
    /// </summary>
    public sealed class MasterDetailNode : HubNode
    {
        public HubNode? Master { get; set; }
        public HubNode? Detail { get; set; }
        public float MasterRatio { get; set; } = 0.34f;
        public float? MasterFixedWidth { get; set; }

        public override IEnumerable<HubNode> GetChildren()
        {
            if (Master != null) yield return Master;
            if (Detail != null) yield return Detail;
        }
    }

    /// <summary>
    /// Multi-column Bento card grid that arranges items in balanced rows.
    /// </summary>
    public sealed class BentoGridNode : HubNode
    {
        public int Columns { get; set; } = 2;
        public float? CellMinHeight { get; set; }
        public float? CellMaxHeight { get; set; }
        public float? MaxWidth { get; set; }
        public bool CenterHorizontally { get; set; }
        public bool CenterVertically { get; set; }
        public List<HubNode> Items { get; } = new();

        public override IEnumerable<HubNode> GetChildren() => Items;
    }

    /// <summary>
    /// Compact icon-led tile item used inside <see cref="IconGridNode"/> (e.g., elemental resistances).
    /// </summary>
    public sealed class IconTileItem
    {
        public IconTileItem(string iconKey, string label, string value, string? toneKey = null)
        {
            IconKey = iconKey ?? string.Empty;
            Label = label ?? string.Empty;
            Value = value ?? string.Empty;
            ToneKey = toneKey;
        }

        public string IconKey { get; set; }
        public string Label { get; set; }
        public string Value { get; set; }
        public string? ToneKey { get; set; }
        public bool IsDimmed { get; set; }
        public bool IsSearchMatch { get; set; }
        public string Id { get; set; } = string.Empty;
        public StatBreakdown? Breakdown { get; set; }
        public bool IsExpanded { get; set; }
    }

    /// <summary>
    /// Uniform grid of compact icon-led tiles (e.g., 3x2 Resistances grid).
    /// </summary>
    public sealed class IconGridNode : HubNode
    {
        public int Columns { get; set; } = 3;
        public float TileHeight { get; set; } = 84f;
        public List<IconTileItem> Items { get; } = new();
    }

    /// <summary>
    /// Two-region horizontal or vertical split container.
    /// </summary>
    public sealed class SplitPaneNode : HubNode
    {
        public bool Horizontal { get; set; } = true;
        public float SplitRatio { get; set; } = 0.5f;
        public HubNode? First { get; set; }
        public HubNode? Second { get; set; }

        public override IEnumerable<HubNode> GetChildren()
        {
            if (First != null) yield return First;
            if (Second != null) yield return Second;
        }
    }

    /// <summary>
    /// Vertical scrollable stack of child nodes.
    /// </summary>
    public sealed class ScrollColumnNode : HubNode
    {
        public float? ItemGap { get; set; }
        public List<HubNode> Children { get; } = new();

        public override IEnumerable<HubNode> GetChildren() => Children;
    }

    /// <summary>
    /// Uniform scrollable grid of child nodes.
    /// </summary>
    public sealed class ScrollGridNode : HubNode
    {
        public int Columns { get; set; } = 2;
        public float? RowHeight { get; set; }
        public List<HubNode> Children { get; } = new();

        public override IEnumerable<HubNode> GetChildren() => Children;
    }

    /// <summary>
    /// Category chip inside a <see cref="FilterBarNode"/>.
    /// </summary>
    public sealed class FilterChip
    {
        public FilterChip(string id, string label, bool isActive = false)
        {
            Id = id ?? string.Empty;
            Label = label ?? string.Empty;
            IsActive = isActive;
        }

        public string Id { get; set; }
        public string Label { get; set; }
        public bool IsActive { get; set; }
    }

    /// <summary>
    /// Search input + category filter chips bar.
    /// </summary>
    public sealed class FilterBarNode : HubNode
    {
        public bool ShowSearch { get; set; } = true;
        public bool ResetScrollOnFilter { get; set; } = true;
        public string SearchText { get; set; } = string.Empty;
        public string Placeholder { get; set; } = "Search...";
        public List<FilterChip> Chips { get; } = new();
    }

    /// <summary>
    /// Sub-tab switcher bar with optional right-aligned summary text/badge.
    /// </summary>
    public sealed class SubTabBarNode : HubNode
    {
        public List<FilterChip> Tabs { get; } = new();
        public string? SummaryText { get; set; }
        public string? SummaryToneKey { get; set; }
        public Action<string>? OnTabSelected { get; set; }
    }

    /// <summary>
    /// Prominent header with icon, title, progress bar, and stacked passive bonus badges.
    /// </summary>
    public sealed class HeroHeaderNode : HubNode
    {
        public string IconKey { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string? Subtitle { get; set; }
        public ProgressBarNode? Progress { get; set; }
        public List<BadgeNode> PassiveBadges { get; } = new();

        public override IEnumerable<HubNode> GetChildren()
        {
            if (Progress != null) yield return Progress;
            foreach (BadgeNode badge in PassiveBadges)
                yield return badge;
        }
    }

    /// <summary>
    /// Framed card container with optional icon, title, subtitle, header badge, and expandable body.
    /// </summary>
    public sealed class CardNode : HubNode
    {
        public string? IconKey { get; set; }
        public string? Title { get; set; }
        public string? Subtitle { get; set; }
        public string? HeaderBadge { get; set; }
        public bool IsExpandable { get; set; }
        public bool IsExpanded { get; set; } = true;
        public List<HubNode> Children { get; } = new();

        public override IEnumerable<HubNode> GetChildren() => IsExpanded ? Children : Array.Empty<HubNode>();
    }

    /// <summary>
    /// Decorative icon-led mod portal tile used in the Command-Deck Landing grid.
    /// </summary>
    public sealed class PortalTileNode : HubNode
    {
        public string IconKey { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string? AlertBadge { get; set; }
        public string ActionLabel { get; set; } = "Open ->";
        public bool IsSelected { get; set; }
    }

    /// <summary>
    /// Interactive portal or list-item card supporting selection highlight, status line, alert badge, and pips.
    /// </summary>
    public sealed class SelectableCardNode : HubNode
    {
        public string? IconKey { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Subtitle { get; set; }
        public string? StatusLine { get; set; }
        public string? AlertBadge { get; set; }
        public bool IsSelected { get; set; }
        public bool IsDimmed { get; set; }
        public Action? OnClick { get; set; }
        public List<HubPortalPip> Pips { get; } = new();
        public List<HubNode> Children { get; } = new();

        public override IEnumerable<HubNode> GetChildren() => Children;
    }

    /// <summary>
    /// Single source entry inside a <see cref="StatBreakdown"/> tree.
    /// </summary>
    public sealed class StatBreakdownEntry
    {
        public StatBreakdownEntry(string source, string value, string toneKey = "flat")
        {
            Source = source ?? string.Empty;
            Value = value ?? string.Empty;
            ToneKey = toneKey ?? "flat";
        }

        public string Source { get; set; }
        public string Value { get; set; }
        public string ToneKey { get; set; }
    }

    /// <summary>
    /// 3-tier mathematical breakdown disclosed beneath an expanded <see cref="StatRowNode"/>.
    /// </summary>
    public sealed class StatBreakdown
    {
        public string? Tier1Flat { get; set; }
        public string? Tier2Increased { get; set; }
        public string? Tier3Multiplier { get; set; }
        public List<string> Sources { get; } = new();
        public List<StatBreakdownEntry> Entries { get; } = new();
    }

    /// <summary>
    /// Single stat row with optional icon, left-aligned label, optional single-source attribution,
    /// right-aligned tabular value, and optional 3-tier disclosure.
    /// </summary>
    public sealed class StatRowNode : HubNode
    {
        public string? IconKey { get; set; }
        public string Label { get; set; } = string.Empty;
        public string? SingleSource { get; set; }
        public string Value { get; set; } = string.Empty;
        public string? Unit { get; set; }
        public string? ToneKey { get; set; }
        public bool Highlight { get; set; }
        public bool IsDimmed { get; set; }
        public bool IsSearchMatch { get; set; }
        public StatBreakdown? Breakdown { get; set; }
        public bool IsExpanded { get; set; }
    }

    /// <summary>
    /// Horizontal progress bar with optional label and formatted value text.
    /// </summary>
    public sealed class ProgressBarNode : HubNode
    {
        public string? Label { get; set; }
        public float Value { get; set; }
        public float Max { get; set; } = 1f;
        public string? ValueText { get; set; }
        public string? ToneKey { get; set; }
        public StatBreakdown? Breakdown { get; set; }
        public bool IsExpanded { get; set; }
    }

    /// <summary>
    /// Compact pill badge.
    /// </summary>
    public sealed class BadgeNode : HubNode
    {
        public BadgeNode() { }
        public BadgeNode(string text, string? toneKey = null)
        {
            Text = text ?? string.Empty;
            ToneKey = toneKey;
        }

        public string Text { get; set; } = string.Empty;
        public string? ToneKey { get; set; }
    }

    /// <summary>
    /// Clickable button widget.
    /// </summary>
    public sealed class ButtonNode : HubNode
    {
        public ButtonNode() { }
        public ButtonNode(string label, bool isPrimary = false)
        {
            Label = label ?? string.Empty;
            IsPrimary = isPrimary;
        }

        public string Label { get; set; } = string.Empty;
        public bool IsPrimary { get; set; }
        public bool IsDisabled { get; set; }
        public Action? OnClick { get; set; }
    }

    /// <summary>
    /// Styled text leaf node.
    /// </summary>
    public sealed class TextNode : HubNode
    {
        public TextNode() { }
        public TextNode(string text, TextStyle style = TextStyle.Body, TextAlign align = TextAlign.Left)
        {
            Text = text ?? string.Empty;
            Style = style;
            Align = align;
        }

        public string Text { get; set; } = string.Empty;
        public TextStyle Style { get; set; } = TextStyle.Body;
        public TextAlign Align { get; set; } = TextAlign.Left;
    }

    /// <summary>
    /// Host node allowing a tab to render custom Unity UI directly inside a structured layout.
    /// </summary>
    public sealed class CustomViewNode : HubNode
    {
        public Action<RectTransform>? RenderInto { get; set; }
    }
}
