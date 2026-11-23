#nullable enable
using System;
using System.Collections.Generic;

namespace VikingLib.UI.Hub.Core
{
    /// <summary>
    /// Axis-aligned rectangle in screen-space pixels (top-left origin).
    /// </summary>
    public readonly struct LayoutRect
    {
        public LayoutRect(float x, float y, float width, float height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public float X { get; }
        public float Y { get; }
        public float Width { get; }
        public float Height { get; }

        public float Right => X + Width;
        public float Bottom => Y + Height;
        public bool IsEmpty => Width <= 0.5f || Height <= 0.5f;

        public LayoutRect Inset(float pad)
            => Inset(pad, pad, pad, pad);

        public LayoutRect Inset(float left, float top, float right, float bottom)
            => new(
                X + left,
                Y + top,
                Math.Max(0f, Width - left - right),
                Math.Max(0f, Height - top - bottom));

        public bool Intersects(LayoutRect other, float epsilon = 0.5f)
        {
            if (IsEmpty || other.IsEmpty)
                return false;

            float overlapX = Math.Min(Right, other.Right) - Math.Max(X, other.X);
            float overlapY = Math.Min(Bottom, other.Bottom) - Math.Max(Y, other.Y);
            return overlapX > epsilon && overlapY > epsilon;
        }

        public override string ToString()
            => $"({X:F1}, {Y:F1}, {Width:F1}x{Height:F1})";
    }

    public enum DiagnosticSeverity
    {
        Warning,
        Error
    }

    public enum DiagnosticKind
    {
        ZeroSizeNode,
        SiblingOverlap,
        TextOverflow
    }

    public sealed class LayoutDiagnostic
    {
        public LayoutDiagnostic(
            DiagnosticKind kind,
            DiagnosticSeverity severity,
            string nodeId,
            string message,
            LayoutRect rect)
        {
            Kind = kind;
            Severity = severity;
            NodeId = nodeId;
            Message = message;
            Rect = rect;
        }

        public DiagnosticKind Kind { get; }
        public DiagnosticSeverity Severity { get; }
        public string NodeId { get; }
        public string Message { get; }
        public LayoutRect Rect { get; }

        public override string ToString()
            => $"[{Severity}] {Kind} ({NodeId}) @ {Rect}: {Message}";
    }

    public sealed class LayoutResult
    {
        public LayoutResult(
            IReadOnlyDictionary<HubNode, LayoutRect> rects,
            IReadOnlyDictionary<HubNode, float> contentHeights,
            IReadOnlyList<LayoutDiagnostic> diagnostics,
            LayoutRect viewportRect,
            LayoutRect panelRect,
            LayoutRect topBarRect,
            LayoutRect contentRect)
        {
            Rects = rects;
            ContentHeights = contentHeights;
            Diagnostics = diagnostics;
            ViewportRect = viewportRect;
            PanelRect = panelRect;
            TopBarRect = topBarRect;
            ContentRect = contentRect;
        }

        public IReadOnlyDictionary<HubNode, LayoutRect> Rects { get; }
        public IReadOnlyDictionary<HubNode, float> ContentHeights { get; }
        public IReadOnlyList<LayoutDiagnostic> Diagnostics { get; }
        public LayoutRect ViewportRect { get; }
        public LayoutRect PanelRect { get; }
        public LayoutRect TopBarRect { get; }
        public LayoutRect ContentRect { get; }

        public bool IsClean => Diagnostics.Count == 0;

        public LayoutRect? GetRect(HubNode node)
            => Rects.TryGetValue(node, out LayoutRect rect) ? rect : null;

        public float GetContentHeight(HubNode node)
            => ContentHeights.TryGetValue(node, out float h) ? h : 0f;
    }

    /// <summary>
    /// Pure-C# deterministic layout solver and structural validator for <see cref="HubView"/>.
    /// </summary>
    public sealed class LayoutSolver
    {
        public LayoutResult Solve(
            HubView view,
            float viewportWidth,
            float viewportHeight,
            IHubTheme theme,
            bool includeTopBarChrome = true,
            Func<string, float, float>? textWidthMeasurer = null)
        {
            if (view == null) throw new ArgumentNullException(nameof(view));
            if (theme == null) throw new ArgumentNullException(nameof(theme));

            Func<string, float, float> measure = textWidthMeasurer ?? DefaultMeasureTextWidth;

            var rects = new Dictionary<HubNode, LayoutRect>();
            var contentHeights = new Dictionary<HubNode, float>();
            var diagnostics = new List<LayoutDiagnostic>();

            var viewportRect = new LayoutRect(0f, 0f, Math.Max(0f, viewportWidth), Math.Max(0f, viewportHeight));
            var panelRect = viewportRect.Inset(theme.OuterMargin);

            LayoutRect topBarRect = includeTopBarChrome
                ? new LayoutRect(panelRect.X, panelRect.Y, panelRect.Width, Math.Min(theme.TopBarHeight, panelRect.Height))
                : new LayoutRect(panelRect.X, panelRect.Y, panelRect.Width, 0f);

            float contentTop = topBarRect.Bottom;
            var contentOuter = new LayoutRect(
                panelRect.X,
                contentTop,
                panelRect.Width,
                Math.Max(0f, panelRect.Bottom - contentTop));
            var contentRect = contentOuter.Inset(theme.PanelPadding);

            rects[view] = panelRect;

            if (view.Root != null && view.Root.Visible)
            {
                SolveNode(view.Root, contentRect, theme, rects, contentHeights);
            }

            ValidateZeroSizes(view, rects, diagnostics);
            ValidateSiblingOverlaps(view, rects, diagnostics);
            ValidateTextOverflows(view, topBarRect, theme, rects, measure, diagnostics, includeTopBarChrome);

            return new LayoutResult(rects, contentHeights, diagnostics, viewportRect, panelRect, topBarRect, contentRect);
        }

        private static float DefaultMeasureTextWidth(string text, float fontSize)
        {
            if (string.IsNullOrEmpty(text))
                return 0f;
            return text.Length * fontSize * 0.54f;
        }

        private float MeasureHeight(HubNode node, float availableWidth, IHubTheme theme)
        {
            if (!node.Visible)
                return 0f;

            if (node.FixedHeight.HasValue)
                return Math.Max(node.FixedHeight.Value, node.MinHeight ?? 0f);

            float height = node switch
            {
                StatRowNode r => MeasureStatRowHeight(r, theme),
                ProgressBarNode p => string.IsNullOrEmpty(p.Label) && string.IsNullOrEmpty(p.ValueText)
                    ? theme.ProgressBarHeight
                    : theme.ProgressBarHeight + theme.FontCaption + theme.SmallGap,
                BadgeNode => theme.BadgeHeight,
                ButtonNode => theme.ButtonHeight,
                TextNode t => GetFontSize(t.Style, theme) * 1.4f,
                FilterBarNode or SubTabBarNode => theme.FilterBarHeight,
                HeroHeaderNode h => MeasureHeroHeight(h, theme),
                CardNode c => MeasureCardHeight(c, availableWidth, theme),
                SelectableCardNode sc => MeasureSelectableCardHeight(sc, availableWidth, theme),
                PortalTileNode => Math.Max(theme.CardPadding * 2f + 96f, 145f),
                IconGridNode ig => MeasureIconGridHeight(ig, theme),
                ScrollColumnNode col => MeasureScrollColumnHeight(col, availableWidth, theme),
                BentoGridNode grid => MeasureBentoGridHeight(grid, availableWidth, theme),
                ScrollGridNode sgrid => MeasureScrollGridHeight(sgrid, availableWidth, theme),
                SplitPaneNode split => MeasureSplitPaneHeight(split, availableWidth, theme),
                MasterDetailNode md => MeasureMasterDetailHeight(md, availableWidth, theme),
                _ => 40f
            };

            return Math.Max(height, node.MinHeight ?? 0f);
        }

        private static float MeasureIconGridHeight(IconGridNode grid, IHubTheme theme)
        {
            if (grid.Items.Count == 0) return 0f;
            int cols = Math.Max(1, grid.Columns);
            int rows = (grid.Items.Count + cols - 1) / cols;
            return rows * grid.TileHeight + Math.Max(0, rows - 1) * theme.SmallGap;
        }

        private static float MeasureStatRowHeight(StatRowNode row, IHubTheme theme)
        {
            if (row.Breakdown == null || !row.IsExpanded)
                return theme.RowHeight;

            int lineCount = row.Breakdown.Entries.Count;
            if (lineCount == 0)
            {
                if (!string.IsNullOrEmpty(row.Breakdown.Tier1Flat)) lineCount++;
                if (!string.IsNullOrEmpty(row.Breakdown.Tier2Increased)) lineCount++;
                if (!string.IsNullOrEmpty(row.Breakdown.Tier3Multiplier)) lineCount++;
                if (lineCount == 0) lineCount = row.Breakdown.Sources.Count;
            }
            if (lineCount == 0) return theme.RowHeight;

            float lineH = theme.FontCaption * 1.45f;
            return theme.RowHeight + 10f + lineCount * lineH;
        }

        private float MeasureHeroHeight(HeroHeaderNode hero, IHubTheme theme)
        {
            float h = theme.CardPadding * 2f + theme.FontTitle * 1.3f;
            if (!string.IsNullOrEmpty(hero.Subtitle))
                h += theme.FontBody * 1.3f + theme.SmallGap;
            if (hero.Progress != null && hero.Progress.Visible)
                h += MeasureHeight(hero.Progress, 400f, theme) + theme.SmallGap;
            if (hero.PassiveBadges.Count > 0)
                h += theme.BadgeHeight + theme.SmallGap;
            return Math.Max(h, theme.HeroHeaderHeight);
        }

        private float MeasureCardHeight(CardNode card, float availableWidth, IHubTheme theme)
        {
            float innerWidth = Math.Max(0f, availableWidth - theme.CardPadding * 2f);
            float h = theme.CardPadding;

            bool hasHeader = !string.IsNullOrEmpty(card.Title) || !string.IsNullOrEmpty(card.HeaderBadge);
            if (hasHeader)
                h += 34f;

            if (!string.IsNullOrEmpty(card.Subtitle))
                h += theme.FontCaption * 1.3f + 6f;

            if (card.IsExpanded)
            {
                int visibleCount = 0;
                foreach (HubNode child in card.Children)
                {
                    if (!child.Visible) continue;
                    if (visibleCount > 0 || hasHeader)
                        h += theme.SmallGap;
                    h += MeasureHeight(child, innerWidth, theme);
                    visibleCount++;
                }
            }

            return h + theme.CardPadding;
        }

        private float MeasureSelectableCardHeight(SelectableCardNode card, float availableWidth, IHubTheme theme)
        {
            float innerWidth = Math.Max(0f, availableWidth - theme.CardPadding * 2f);
            float h = theme.CardPadding * 2f;
            h += Math.Max(theme.FontHeading * 1.35f, theme.BadgeHeight);

            if (!string.IsNullOrEmpty(card.Subtitle))
                h += theme.SmallGap + theme.FontBody * 1.3f;

            if (!string.IsNullOrEmpty(card.StatusLine))
                h += theme.SmallGap + theme.FontBody * 1.3f;

            if (card.Pips.Count > 0)
                h += theme.Gap + theme.BadgeHeight;

            foreach (HubNode child in card.Children)
            {
                if (!child.Visible) continue;
                h += theme.SmallGap + MeasureHeight(child, innerWidth, theme);
            }

            return h;
        }

        private float MeasureScrollColumnHeight(ScrollColumnNode col, float availableWidth, IHubTheme theme)
        {
            float gap = col.ItemGap ?? theme.Gap;
            float h = 0f;
            int count = 0;
            foreach (HubNode child in col.Children)
            {
                if (!child.Visible) continue;
                if (count > 0) h += gap;
                h += MeasureHeight(child, availableWidth, theme);
                count++;
            }
            return h;
        }

        private float MeasureBentoGridHeight(BentoGridNode grid, float availableWidth, IHubTheme theme)
        {
            int cols = Math.Max(1, grid.Columns);
            float cellWidth = Math.Max(0f, (availableWidth - theme.Gap * (cols - 1)) / cols);
            var visible = GetVisibleList(grid.Items);
            if (visible.Count == 0) return 0f;

            bool uniformTileGrid = grid.CellMinHeight.HasValue && grid.CellMaxHeight.HasValue
                && Math.Abs(grid.CellMinHeight.Value - grid.CellMaxHeight.Value) < 1.5f;

            if (!uniformTileGrid)
            {
                var colHeights = new float[cols];
                for (int i = 0; i < visible.Count; i++)
                {
                    int targetCol;
                    if (visible[i].PreferredColumn.HasValue)
                    {
                        targetCol = Math.Max(0, Math.Min(cols - 1, visible[i].PreferredColumn!.Value));
                    }
                    else
                    {
                        targetCol = 0;
                        for (int c = 1; c < cols; c++)
                        {
                            if (colHeights[c] < colHeights[targetCol]) targetCol = c;
                        }
                    }
                    if (colHeights[targetCol] > 0f) colHeights[targetCol] += theme.Gap;
                    colHeights[targetCol] += MeasureHeight(visible[i], cellWidth, theme);
                }

                float maxColH = 0f;
                for (int c = 0; c < cols; c++) maxColH = Math.Max(maxColH, colHeights[c]);
                return maxColH;
            }

            float totalH = 0f;
            int rows = (visible.Count + cols - 1) / cols;
            for (int r = 0; r < rows; r++)
            {
                float rowH = grid.CellMinHeight ?? 0f;
                for (int c = 0; c < cols; c++)
                {
                    int idx = r * cols + c;
                    if (idx >= visible.Count) break;
                    rowH = Math.Max(rowH, MeasureHeight(visible[idx], cellWidth, theme));
                }
                if (r > 0) totalH += theme.Gap;
                totalH += rowH;
            }
            return totalH;
        }

        private float MeasureScrollGridHeight(ScrollGridNode grid, float availableWidth, IHubTheme theme)
        {
            int cols = Math.Max(1, grid.Columns);
            float cellWidth = Math.Max(0f, (availableWidth - theme.Gap * (cols - 1)) / cols);
            var visible = GetVisibleList(grid.Children);
            if (visible.Count == 0) return 0f;

            float uniformRowH = grid.RowHeight ?? 0f;
            if (!grid.RowHeight.HasValue)
            {
                foreach (HubNode item in visible)
                    uniformRowH = Math.Max(uniformRowH, MeasureHeight(item, cellWidth, theme));
            }

            int rows = (visible.Count + cols - 1) / cols;
            return rows * uniformRowH + Math.Max(0, rows - 1) * theme.Gap;
        }

        private float MeasureSplitPaneHeight(SplitPaneNode split, float availableWidth, IHubTheme theme)
        {
            if (split.Horizontal)
            {
                float firstW = Math.Max(0f, (availableWidth - theme.Gap) * split.SplitRatio);
                float secondW = Math.Max(0f, availableWidth - theme.Gap - firstW);
                float h1 = split.First != null ? MeasureHeight(split.First, firstW, theme) : 0f;
                float h2 = split.Second != null ? MeasureHeight(split.Second, secondW, theme) : 0f;
                return Math.Max(h1, h2);
            }

            float v1 = split.First != null ? MeasureHeight(split.First, availableWidth, theme) : 0f;
            float v2 = split.Second != null ? MeasureHeight(split.Second, availableWidth, theme) : 0f;
            return v1 + (v1 > 0f && v2 > 0f ? theme.Gap : 0f) + v2;
        }

        private float MeasureMasterDetailHeight(MasterDetailNode md, float availableWidth, IHubTheme theme)
        {
            float masterW = md.MasterFixedWidth ?? (availableWidth - theme.Gap) * md.MasterRatio;
            masterW = Math.Clamp(masterW, 0f, Math.Max(0f, availableWidth - theme.Gap));
            float detailW = Math.Max(0f, availableWidth - theme.Gap - masterW);
            float h1 = md.Master != null ? MeasureHeight(md.Master, masterW, theme) : 0f;
            float h2 = md.Detail != null ? MeasureHeight(md.Detail, detailW, theme) : 0f;
            return Math.Max(h1, h2);
        }

        private void SolveNode(
            HubNode node,
            LayoutRect bounds,
            IHubTheme theme,
            Dictionary<HubNode, LayoutRect> rects,
            Dictionary<HubNode, float> contentHeights)
        {
            if (!node.Visible)
                return;

            float w = node.FixedWidth.HasValue ? Math.Min(node.FixedWidth.Value, bounds.Width) : bounds.Width;
            float h = node.FixedHeight.HasValue ? node.FixedHeight.Value : bounds.Height;
            var actual = new LayoutRect(bounds.X, bounds.Y, Math.Max(0f, w), Math.Max(0f, h));
            rects[node] = actual;

            switch (node)
            {
                case MasterDetailNode md:
                    SolveMasterDetail(md, actual, theme, rects, contentHeights);
                    break;
                case SplitPaneNode split:
                    SolveSplitPane(split, actual, theme, rects, contentHeights);
                    break;
                case BentoGridNode bento:
                    SolveBentoGrid(bento, actual, theme, rects, contentHeights);
                    break;
                case ScrollGridNode sgrid:
                    SolveScrollGrid(sgrid, actual, theme, rects, contentHeights);
                    break;
                case ScrollColumnNode col:
                    SolveScrollColumn(col, actual, theme, rects, contentHeights);
                    break;
                case CardNode card:
                    SolveCard(card, actual, theme, rects, contentHeights);
                    break;
                case SelectableCardNode sc:
                    SolveSelectableCard(sc, actual, theme, rects, contentHeights);
                    break;
                case HeroHeaderNode hero:
                    SolveHeroHeader(hero, actual, theme, rects, contentHeights);
                    break;
            }
        }

        private void SolveMasterDetail(
            MasterDetailNode md,
            LayoutRect bounds,
            IHubTheme theme,
            Dictionary<HubNode, LayoutRect> rects,
            Dictionary<HubNode, float> contentHeights)
        {
            bool hasMaster = md.Master != null && md.Master.Visible;
            bool hasDetail = md.Detail != null && md.Detail.Visible;

            if (hasMaster && hasDetail)
            {
                float availW = Math.Max(0f, bounds.Width - theme.Gap);
                float masterW = md.MasterFixedWidth ?? availW * Math.Clamp(md.MasterRatio, 0.1f, 0.9f);
                masterW = Math.Clamp(masterW, 0f, availW);
                float detailW = Math.Max(0f, availW - masterW);

                SolveNode(md.Master!, new LayoutRect(bounds.X, bounds.Y, masterW, bounds.Height), theme, rects, contentHeights);
                SolveNode(md.Detail!, new LayoutRect(bounds.X + masterW + theme.Gap, bounds.Y, detailW, bounds.Height), theme, rects, contentHeights);

                float masterH = contentHeights.TryGetValue(md.Master!, out float mh) ? mh : MeasureHeight(md.Master!, masterW, theme);
                float detailH = contentHeights.TryGetValue(md.Detail!, out float dh) ? dh : MeasureHeight(md.Detail!, detailW, theme);
                contentHeights[md] = Math.Max(masterH, detailH);
            }
            else if (hasMaster)
            {
                SolveNode(md.Master!, bounds, theme, rects, contentHeights);
            }
            else if (hasDetail)
            {
                SolveNode(md.Detail!, bounds, theme, rects, contentHeights);
            }
        }

        private void SolveSplitPane(
            SplitPaneNode split,
            LayoutRect bounds,
            IHubTheme theme,
            Dictionary<HubNode, LayoutRect> rects,
            Dictionary<HubNode, float> contentHeights)
        {
            bool hasFirst = split.First != null && split.First.Visible;
            bool hasSecond = split.Second != null && split.Second.Visible;

            if (hasFirst && hasSecond)
            {
                float ratio = Math.Clamp(split.SplitRatio, 0.1f, 0.9f);
                if (split.Horizontal)
                {
                    float availW = Math.Max(0f, bounds.Width - theme.Gap);
                    float firstW = availW * ratio;
                    float secondW = Math.Max(0f, availW - firstW);
                    SolveNode(split.First!, new LayoutRect(bounds.X, bounds.Y, firstW, bounds.Height), theme, rects, contentHeights);
                    SolveNode(split.Second!, new LayoutRect(bounds.X + firstW + theme.Gap, bounds.Y, secondW, bounds.Height), theme, rects, contentHeights);
                }
                else
                {
                    float availH = Math.Max(0f, bounds.Height - theme.Gap);
                    float firstH = availH * ratio;
                    float secondH = Math.Max(0f, availH - firstH);
                    SolveNode(split.First!, new LayoutRect(bounds.X, bounds.Y, bounds.Width, firstH), theme, rects, contentHeights);
                    SolveNode(split.Second!, new LayoutRect(bounds.X, bounds.Y + firstH + theme.Gap, bounds.Width, secondH), theme, rects, contentHeights);
                }
            }
            else if (hasFirst)
            {
                SolveNode(split.First!, bounds, theme, rects, contentHeights);
            }
            else if (hasSecond)
            {
                SolveNode(split.Second!, bounds, theme, rects, contentHeights);
            }
        }

        private void SolveBentoGrid(
            BentoGridNode grid,
            LayoutRect bounds,
            IHubTheme theme,
            Dictionary<HubNode, LayoutRect> rects,
            Dictionary<HubNode, float> contentHeights)
        {
            var visible = GetVisibleList(grid.Items);
            if (visible.Count == 0) return;

            float gridW = grid.MaxWidth.HasValue ? Math.Min(bounds.Width, grid.MaxWidth.Value) : bounds.Width;
            float gridX = grid.CenterHorizontally && gridW < bounds.Width
                ? bounds.X + (bounds.Width - gridW) * 0.5f
                : bounds.X;

            int cols = Math.Max(1, grid.Columns);
            float cellW = Math.Max(0f, (gridW - theme.Gap * (cols - 1)) / cols);

            bool uniformTileGrid = grid.CellMinHeight.HasValue && grid.CellMaxHeight.HasValue
                && Math.Abs(grid.CellMinHeight.Value - grid.CellMaxHeight.Value) < 1.5f;

            if (!uniformTileGrid)
            {
                var colHeights = new float[cols];
                for (int i = 0; i < visible.Count; i++)
                {
                    int targetCol;
                    if (visible[i].PreferredColumn.HasValue)
                    {
                        targetCol = Math.Max(0, Math.Min(cols - 1, visible[i].PreferredColumn!.Value));
                    }
                    else
                    {
                        targetCol = 0;
                        for (int c = 1; c < cols; c++)
                        {
                            if (colHeights[c] < colHeights[targetCol]) targetCol = c;
                        }
                    }

                    float itemH = MeasureHeight(visible[i], cellW, theme);
                    float itemY = bounds.Y + colHeights[targetCol];
                    float itemX = gridX + targetCol * (cellW + theme.Gap);
                    SolveNode(visible[i], new LayoutRect(itemX, itemY, cellW, itemH), theme, rects, contentHeights);
                    colHeights[targetCol] += itemH + theme.Gap;
                }

                float maxColH = 0f;
                for (int c = 0; c < cols; c++)
                {
                    if (colHeights[c] > 0f) maxColH = Math.Max(maxColH, colHeights[c] - theme.Gap);
                }
                contentHeights[grid] = maxColH;
                return;
            }

            int rows = (visible.Count + cols - 1) / cols;

            var rowHeights = new float[rows];
            float totalH = 0f;
            for (int r = 0; r < rows; r++)
            {
                float rowH = grid.CellMinHeight ?? 0f;
                for (int c = 0; c < cols; c++)
                {
                    int idx = r * cols + c;
                    if (idx >= visible.Count) break;
                    rowH = Math.Max(rowH, MeasureHeight(visible[idx], cellW, theme));
                }
                if (grid.CellMaxHeight.HasValue)
                    rowH = Math.Min(rowH, grid.CellMaxHeight.Value);

                rowHeights[r] = rowH;
                if (r > 0) totalH += theme.Gap;
                totalH += rowH;
            }

            contentHeights[grid] = totalH;

            float y = grid.CenterVertically && totalH < bounds.Height
                ? bounds.Y + (bounds.Height - totalH) * 0.5f
                : bounds.Y;

            for (int r = 0; r < rows; r++)
            {
                float rowH = rowHeights[r];
                for (int c = 0; c < cols; c++)
                {
                    int idx = r * cols + c;
                    if (idx >= visible.Count) break;
                    float x = gridX + c * (cellW + theme.Gap);
                    SolveNode(visible[idx], new LayoutRect(x, y, cellW, rowH), theme, rects, contentHeights);
                }

                y += rowH + theme.Gap;
            }
        }

        private void SolveScrollGrid(
            ScrollGridNode grid,
            LayoutRect bounds,
            IHubTheme theme,
            Dictionary<HubNode, LayoutRect> rects,
            Dictionary<HubNode, float> contentHeights)
        {
            var visible = GetVisibleList(grid.Children);
            if (visible.Count == 0) return;

            int cols = Math.Max(1, grid.Columns);
            float cellW = Math.Max(0f, (bounds.Width - theme.Gap * (cols - 1)) / cols);
            float rowH = grid.RowHeight ?? 0f;
            if (!grid.RowHeight.HasValue)
            {
                foreach (HubNode child in visible)
                    rowH = Math.Max(rowH, MeasureHeight(child, cellW, theme));
            }

            int rows = (visible.Count + cols - 1) / cols;
            contentHeights[grid] = rows * rowH + Math.Max(0, rows - 1) * theme.Gap;

            float y = bounds.Y;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int idx = r * cols + c;
                    if (idx >= visible.Count) break;
                    float x = bounds.X + c * (cellW + theme.Gap);
                    SolveNode(visible[idx], new LayoutRect(x, y, cellW, rowH), theme, rects, contentHeights);
                }
                y += rowH + theme.Gap;
            }
        }

        private void SolveScrollColumn(
            ScrollColumnNode col,
            LayoutRect bounds,
            IHubTheme theme,
            Dictionary<HubNode, LayoutRect> rects,
            Dictionary<HubNode, float> contentHeights)
        {
            float gap = col.ItemGap ?? theme.Gap;
            float y = bounds.Y;
            float totalH = 0f;
            int count = 0;

            foreach (HubNode child in col.Children)
            {
                if (!child.Visible) continue;

                float childH = MeasureHeight(child, bounds.Width, theme);
                if (IsFlexContainer(child) && !child.FixedHeight.HasValue)
                {
                    float remaining = Math.Max(0f, bounds.Bottom - y);
                    if (remaining > childH)
                        childH = remaining;
                }

                SolveNode(child, new LayoutRect(bounds.X, y, bounds.Width, childH), theme, rects, contentHeights);
                if (count > 0) totalH += gap;
                totalH += childH;
                y += childH + gap;
                count++;
            }

            contentHeights[col] = totalH;
        }

        private void SolveCard(
            CardNode card,
            LayoutRect bounds,
            IHubTheme theme,
            Dictionary<HubNode, LayoutRect> rects,
            Dictionary<HubNode, float> contentHeights)
        {
            if (!card.IsExpanded)
                return;

            var inner = bounds.Inset(theme.CardPadding);
            float y = inner.Y;

            bool hasHeader = !string.IsNullOrEmpty(card.Title) || !string.IsNullOrEmpty(card.HeaderBadge);
            if (hasHeader)
                y = bounds.Y + 34f;

            if (!string.IsNullOrEmpty(card.Subtitle))
                y += theme.FontCaption * 1.3f + 6f;

            if (hasHeader || !string.IsNullOrEmpty(card.Subtitle))
                y += theme.SmallGap;

            bool first = true;
            foreach (HubNode child in card.Children)
            {
                if (!child.Visible) continue;
                if (!first) y += theme.SmallGap;
                float childH = MeasureHeight(child, inner.Width, theme);
                SolveNode(child, new LayoutRect(inner.X, y, inner.Width, childH), theme, rects, contentHeights);
                y += childH;
                first = false;
            }
        }

        private void SolveSelectableCard(
            SelectableCardNode card,
            LayoutRect bounds,
            IHubTheme theme,
            Dictionary<HubNode, LayoutRect> rects,
            Dictionary<HubNode, float> contentHeights)
        {
            if (card.Children.Count == 0)
                return;

            var inner = bounds.Inset(theme.CardPadding);
            float y = inner.Y + Math.Max(theme.FontHeading * 1.35f, theme.BadgeHeight);
            if (!string.IsNullOrEmpty(card.Subtitle))
                y += theme.SmallGap + theme.FontBody * 1.3f;
            if (!string.IsNullOrEmpty(card.StatusLine))
                y += theme.SmallGap + theme.FontBody * 1.3f;
            if (card.Pips.Count > 0)
                y += theme.Gap + theme.BadgeHeight;

            foreach (HubNode child in card.Children)
            {
                if (!child.Visible) continue;
                y += theme.SmallGap;
                float childH = MeasureHeight(child, inner.Width, theme);
                SolveNode(child, new LayoutRect(inner.X, y, inner.Width, childH), theme, rects, contentHeights);
                y += childH;
            }
        }

        private void SolveHeroHeader(
            HeroHeaderNode hero,
            LayoutRect bounds,
            IHubTheme theme,
            Dictionary<HubNode, LayoutRect> rects,
            Dictionary<HubNode, float> contentHeights)
        {
            var inner = bounds.Inset(theme.CardPadding);
            float iconSize = string.IsNullOrEmpty(hero.IconKey) ? 0f : 56f;
            float leftOffset = iconSize > 0f ? iconSize + theme.Gap : 0f;
            float bodyX = inner.X + leftOffset;
            float bodyW = Math.Max(0f, inner.Width - leftOffset);

            float y = inner.Y + theme.FontTitle * 1.3f;
            if (!string.IsNullOrEmpty(hero.Subtitle))
                y += theme.FontBody * 1.3f + theme.SmallGap;

            if (hero.Progress != null && hero.Progress.Visible)
            {
                float progH = MeasureHeight(hero.Progress, bodyW, theme);
                SolveNode(hero.Progress, new LayoutRect(bodyX, y, bodyW, progH), theme, rects, contentHeights);
                y += progH + theme.SmallGap;
            }

            if (hero.PassiveBadges.Count > 0)
            {
                float bx = bodyX;
                foreach (BadgeNode badge in hero.PassiveBadges)
                {
                    if (!badge.Visible) continue;
                    float bw = Math.Min(Math.Max(64f, badge.Text.Length * theme.FontCaption * 0.62f + 18f), Math.Max(0f, bodyX + bodyW - bx));
                    SolveNode(badge, new LayoutRect(bx, y, bw, theme.BadgeHeight), theme, rects, contentHeights);
                    bx += bw + theme.SmallGap;
                }
            }
        }

        private static bool IsFlexContainer(HubNode node) => node is
            BentoGridNode or
            MasterDetailNode or
            SplitPaneNode or
            ScrollGridNode;

        private static List<HubNode> GetVisibleList(IEnumerable<HubNode> source)
        {
            var list = new List<HubNode>();
            foreach (HubNode item in source)
            {
                if (item.Visible)
                    list.Add(item);
            }
            return list;
        }

        private static float GetFontSize(TextStyle style, IHubTheme theme) => style switch
        {
            TextStyle.Title => theme.FontTitle,
            TextStyle.Heading => theme.FontHeading,
            TextStyle.Subheading => theme.FontSubheading,
            TextStyle.Caption or TextStyle.Muted => theme.FontCaption,
            _ => theme.FontBody
        };

        private static string GetNodeLabel(HubNode node)
            => string.IsNullOrEmpty(node.Id) ? node.GetType().Name : $"{node.GetType().Name}#{node.Id}";

        private static void ValidateZeroSizes(
            HubNode node,
            Dictionary<HubNode, LayoutRect> rects,
            List<LayoutDiagnostic> diagnostics)
        {
            if (!node.Visible)
                return;

            if (rects.TryGetValue(node, out LayoutRect rect))
            {
                if (rect.IsEmpty)
                {
                    diagnostics.Add(new LayoutDiagnostic(
                        DiagnosticKind.ZeroSizeNode,
                        DiagnosticSeverity.Error,
                        GetNodeLabel(node),
                        "Visible node resolved to zero width or height.",
                        rect));
                }
            }

            foreach (HubNode child in node.GetChildren())
                ValidateZeroSizes(child, rects, diagnostics);
        }

        private static void ValidateSiblingOverlaps(
            HubNode node,
            Dictionary<HubNode, LayoutRect> rects,
            List<LayoutDiagnostic> diagnostics)
        {
            if (!node.Visible)
                return;

            var children = new List<HubNode>();
            foreach (HubNode child in node.GetChildren())
            {
                if (child.Visible && rects.ContainsKey(child))
                    children.Add(child);
            }

            for (int i = 0; i < children.Count; i++)
            {
                LayoutRect rA = rects[children[i]];
                for (int j = i + 1; j < children.Count; j++)
                {
                    LayoutRect rB = rects[children[j]];
                    if (rA.Intersects(rB, 0.5f))
                    {
                        diagnostics.Add(new LayoutDiagnostic(
                            DiagnosticKind.SiblingOverlap,
                            DiagnosticSeverity.Error,
                            GetNodeLabel(children[i]),
                            $"Overlaps sibling {GetNodeLabel(children[j])} ({rB}).",
                            rA));
                    }
                }
            }

            foreach (HubNode child in children)
                ValidateSiblingOverlaps(child, rects, diagnostics);
        }

        private static void ValidateTextOverflows(
            HubView view,
            LayoutRect topBarRect,
            IHubTheme theme,
            Dictionary<HubNode, LayoutRect> rects,
            Func<string, float, float> measure,
            List<LayoutDiagnostic> diagnostics,
            bool includeTopBarChrome)
        {
            if (includeTopBarChrome && view.Tabs.Count > 0 && !topBarRect.IsEmpty)
            {
                float reservedChromeW = (view.ShowBackToHub ? 110f : 0f) + 180f + 44f + 72f;
                float availableTabStripW = Math.Max(0f, topBarRect.Width - reservedChromeW);
                float neededW = 0f;
                foreach (HubTabItem tab in view.Tabs)
                    neededW += measure(tab.Label, theme.FontBody) + 28f;

                if (availableTabStripW < 60f && neededW > 0f)
                {
                    diagnostics.Add(new LayoutDiagnostic(
                        DiagnosticKind.TextOverflow,
                        DiagnosticSeverity.Warning,
                        "TopBar.TabStrip",
                        "TopBar tab strip has insufficient width for navigation.",
                        topBarRect));
                }
            }

            foreach (var kvp in rects)
            {
                HubNode node = kvp.Key;
                LayoutRect rect = kvp.Value;
                if (!node.Visible || rect.IsEmpty)
                    continue;

                switch (node)
                {
                    case StatRowNode row:
                    {
                        float prefixW = (!string.IsNullOrEmpty(row.IconKey) ? 24f : 0f) + (row.Breakdown != null ? 16f : 0f);
                        float sourceW = string.IsNullOrEmpty(row.SingleSource) ? 0f : measure($" ({row.SingleSource})", theme.FontCaption);
                        float labelW = measure(row.Label, theme.FontBody) + prefixW + sourceW;
                        string valText = string.IsNullOrEmpty(row.Unit) ? row.Value : $"{row.Value} {row.Unit}";
                        float valW = measure(valText, theme.FontBody);
                        if (labelW + valW + 12f > rect.Width)
                        {
                            diagnostics.Add(new LayoutDiagnostic(
                                DiagnosticKind.TextOverflow,
                                DiagnosticSeverity.Error,
                                GetNodeLabel(row),
                                $"StatRow '{row.Label}' + '{valText}' ({labelW + valW:F0}px) overflows width ({rect.Width:F0}px).",
                                rect));
                        }
                        break;
                    }
                    case PortalTileNode tile:
                    {
                        float iconW = Math.Min(128f, Math.Max(76f, rect.Height - theme.CardPadding * 2f));
                        float innerW = Math.Max(0f, rect.Width - theme.CardPadding * 2f - iconW - theme.Gap);
                        float badgeW = string.IsNullOrEmpty(tile.AlertBadge) ? 0f : measure(tile.AlertBadge!, theme.FontCaption) + 22f;
                        float titleW = measure(tile.Title, theme.FontHeading);
                        if (titleW + badgeW > innerW + 1f)
                        {
                            diagnostics.Add(new LayoutDiagnostic(
                                DiagnosticKind.TextOverflow,
                                DiagnosticSeverity.Warning,
                                GetNodeLabel(tile),
                                $"PortalTile '{tile.Title}' overflows text column width ({innerW:F0}px).",
                                rect));
                        }
                        break;
                    }
                    case TextNode text:
                    {
                        float w = measure(text.Text, GetFontSize(text.Style, theme));
                        if (w > rect.Width + 1f)
                        {
                            diagnostics.Add(new LayoutDiagnostic(
                                DiagnosticKind.TextOverflow,
                                DiagnosticSeverity.Warning,
                                GetNodeLabel(text),
                                $"Text '{text.Text}' ({w:F0}px) overflows width ({rect.Width:F0}px).",
                                rect));
                        }
                        break;
                    }
                    case ButtonNode btn:
                    {
                        float w = measure(btn.Label, theme.FontBody) + 16f;
                        if (w > rect.Width + 1f)
                        {
                            diagnostics.Add(new LayoutDiagnostic(
                                DiagnosticKind.TextOverflow,
                                DiagnosticSeverity.Error,
                                GetNodeLabel(btn),
                                $"Button '{btn.Label}' ({w:F0}px) overflows width ({rect.Width:F0}px).",
                                rect));
                        }
                        break;
                    }
                    case BadgeNode badge:
                    {
                        float w = measure(badge.Text, theme.FontCaption) + 14f;
                        if (w > rect.Width + 1f)
                        {
                            diagnostics.Add(new LayoutDiagnostic(
                                DiagnosticKind.TextOverflow,
                                DiagnosticSeverity.Error,
                                GetNodeLabel(badge),
                                $"Badge '{badge.Text}' ({w:F0}px) overflows width ({rect.Width:F0}px).",
                                rect));
                        }
                        break;
                    }
                    case CardNode card when !string.IsNullOrEmpty(card.Title):
                    {
                        float iconW = !string.IsNullOrEmpty(card.IconKey) ? 28f : 0f;
                        float titleW = measure(card.Title!, theme.FontHeading) + iconW;
                        float badgeW = string.IsNullOrEmpty(card.HeaderBadge) ? 0f : measure(card.HeaderBadge!, theme.FontCaption) + 22f;
                        float innerW = Math.Max(0f, rect.Width - theme.CardPadding * 2f);
                        if (titleW + badgeW > innerW + 1f)
                        {
                            diagnostics.Add(new LayoutDiagnostic(
                                DiagnosticKind.TextOverflow,
                                DiagnosticSeverity.Warning,
                                GetNodeLabel(card),
                                $"Card header '{card.Title}' overflows inner width ({innerW:F0}px).",
                                rect));
                        }
                        break;
                    }
                    case SelectableCardNode sc:
                    {
                        float innerW = Math.Max(0f, rect.Width - theme.CardPadding * 2f);
                        float badgeW = string.IsNullOrEmpty(sc.AlertBadge) ? 0f : measure(sc.AlertBadge!, theme.FontCaption) + 24f;
                        float titleW = measure(sc.Title, theme.FontHeading);
                        if (titleW + badgeW > innerW + 1f)
                        {
                            diagnostics.Add(new LayoutDiagnostic(
                                DiagnosticKind.TextOverflow,
                                DiagnosticSeverity.Warning,
                                GetNodeLabel(sc),
                                $"SelectableCard '{sc.Title}' header overflows inner width ({innerW:F0}px).",
                                rect));
                        }
                        break;
                    }
                }
            }
        }
    }
}
