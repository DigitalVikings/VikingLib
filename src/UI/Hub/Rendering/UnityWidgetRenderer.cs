#nullable enable
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VikingLib.Configuration;
using VikingLib.UI.Hub.Core;

namespace VikingLib.UI.Hub.Rendering
{
    /// <summary>
    /// Renders declarative <see cref="HubView"/> widget trees into live Unity uGUI + TextMeshPro
    /// hierarchies styled by <see cref="IHubTheme"/> and <see cref="HubSpriteAtlas"/>.
    /// </summary>
    public sealed class UnityWidgetRenderer
    {
        private bool _reserveChevronGutter;

        private sealed class ScrollFadeController : MonoBehaviour
        {
            public ScrollRect? Scroll;
            public RectMask2D? Mask;
            public float SoftnessHeight = 40f;

            public void Bind(ScrollRect scroll, RectMask2D mask, float softnessHeight)
            {
                Scroll = scroll;
                Mask = mask;
                SoftnessHeight = softnessHeight;
                scroll.onValueChanged.AddListener(_ => UpdateMaskPadding());
                UpdateMaskPadding();
            }

            public void UpdateMaskPadding()
            {
                if (Scroll == null || Mask == null || Scroll.content == null || Scroll.viewport == null) return;

                float contentH = Scroll.content.rect.height;
                float viewportH = Scroll.viewport.rect.height;
                bool canScroll = contentH > viewportH + 1f;
                bool atTop = !canScroll || Scroll.verticalNormalizedPosition >= 0.995f;
                bool atBottom = !canScroll || Scroll.verticalNormalizedPosition <= 0.005f;

                Mask.padding = new Vector4(
                    0f,
                    atBottom ? -SoftnessHeight : 0f,
                    0f,
                    atTop ? -SoftnessHeight : 0f);
            }
        }

        public static IHubTheme ResolveActiveTheme()
        {
            return ModConfig.HubTheme != null && ModConfig.HubTheme.Value == HubThemePreset.BasicPrototype
                ? new BasicPrototypeTheme()
                : new OakBronzeTheme();
        }

        public static TMP_FontAsset? ResolveActiveFont()
        {
            if (ModConfig.HubFont != null && ModConfig.HubFont.Value == HubFontPreset.LiberationSans)
            {
                return TMP_Settings.defaultFontAsset != null
                    ? TMP_Settings.defaultFontAsset
                    : VikingHubTheme.GetValheimFont();
            }

            return VikingHubTheme.GetValheimFont() ?? TMP_Settings.defaultFontAsset;
        }

        public static Color ToUnityColor(HubColor c)
            => new(c.R / 255f, c.G / 255f, c.B / 255f, c.A / 255f);

        public void Render(
            HubView view,
            RectTransform container,
            HubViewContext? ctx = null,
            Action<string>? onPortalClicked = null,
            Action<string>? onButtonClicked = null)
        {
            if (view == null || container == null) return;

            HubSpriteAtlas.EnsureInitialized();
            IHubTheme theme = ResolveActiveTheme();
            TMP_FontAsset? font = ResolveActiveFont();

            // Preserve search input focus/caret and scroll positions across rebuilds
            bool hadSearchFocus = false;
            int searchCaretPos = 0;
            var existingInputs = container.GetComponentsInChildren<TMP_InputField>(true);
            for (int i = 0; i < existingInputs.Length; i++)
            {
                if (existingInputs[i] != null && existingInputs[i].isFocused)
                {
                    hadSearchFocus = true;
                    searchCaretPos = existingInputs[i].caretPosition;
                    break;
                }
            }

            bool resetScroll = ctx != null && ctx.ConsumeResetScrollRequested();
            Dictionary<string, float>? savedScrollY = null;
            if (!resetScroll)
            {
                var existingScrolls = container.GetComponentsInChildren<ScrollRect>(true);
                if (existingScrolls.Length > 0)
                {
                    savedScrollY = new Dictionary<string, float>(existingScrolls.Length, StringComparer.Ordinal);
                    for (int i = 0; i < existingScrolls.Length; i++)
                    {
                        ScrollRect sr = existingScrolls[i];
                        if (sr != null && sr.content != null)
                        {
                            savedScrollY[sr.gameObject.name] = sr.content.anchoredPosition.y;
                        }
                    }
                }
            }

            ClearChildrenImmediate(container);

            if (view.Root != null && view.Root.Visible)
            {
                var rootRt = RenderNode(view.Root, container, theme, font, ctx, onPortalClicked, onButtonClicked);
                if (rootRt != null)
                {
                    StretchToFill(rootRt);
                }
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(container);
            Canvas.ForceUpdateCanvases();

            if (savedScrollY != null && savedScrollY.Count > 0)
            {
                ApplyScrollPositions(container, savedScrollY, clampToBounds: false);
            }

            RefreshScrollFades(container);

            RuntimeLayoutValidator.ValidateIfEnabled(container, view.ViewTitle);

            if (hadSearchFocus)
            {
                var newInputs = container.GetComponentsInChildren<TMP_InputField>(true);
                if (newInputs.Length > 0 && newInputs[0] != null)
                {
                    newInputs[0].ActivateInputField();
                    newInputs[0].caretPosition = Mathf.Clamp(searchCaretPos, 0, newInputs[0].text?.Length ?? 0);
                }
            }
        }

        internal static void ApplyScrollPositions(
            RectTransform container,
            Dictionary<string, float> savedScrollY,
            bool clampToBounds)
        {
            if (container == null || savedScrollY == null || savedScrollY.Count == 0) return;

            var scrolls = container.GetComponentsInChildren<ScrollRect>(true);
            for (int i = 0; i < scrolls.Length; i++)
            {
                ScrollRect sr = scrolls[i];
                if (sr == null || sr.content == null || sr.viewport == null) continue;
                if (!savedScrollY.TryGetValue(sr.gameObject.name, out float y)) continue;

                float maxScroll = Mathf.Max(0f, sr.content.rect.height - sr.viewport.rect.height);
                float targetY = (clampToBounds || maxScroll > 0.01f) ? Mathf.Clamp(y, 0f, maxScroll) : Mathf.Max(0f, y);

                sr.StopMovement();
                Vector2 pos = sr.content.anchoredPosition;
                pos.y = targetY;
                sr.content.anchoredPosition = pos;

                if (maxScroll > 0.01f)
                {
                    sr.verticalNormalizedPosition = Mathf.Clamp01(1f - (targetY / maxScroll));
                }
                else if (clampToBounds)
                {
                    sr.verticalNormalizedPosition = 1f;
                }
            }
        }

        internal static void RefreshScrollFades(RectTransform container)
        {
            if (container == null) return;
            var fadeControllers = container.GetComponentsInChildren<ScrollFadeController>(true);
            for (int i = 0; i < fadeControllers.Length; i++)
            {
                fadeControllers[i]?.UpdateMaskPadding();
            }
        }

        public static void ClearChildrenImmediate(RectTransform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                GameObject child = parent.GetChild(i).gameObject;
                child.SetActive(false);
                child.transform.SetParent(null, false);
                UnityEngine.Object.Destroy(child);
            }
        }

        private RectTransform? RenderNode(
            HubNode node,
            Transform parent,
            IHubTheme theme,
            TMP_FontAsset? font,
            HubViewContext? ctx,
            Action<string>? onPortalClicked,
            Action<string>? onButtonClicked)
        {
            if (!node.Visible) return null;

            return node switch
            {
                MasterDetailNode md => RenderMasterDetail(md, parent, theme, font, ctx, onPortalClicked, onButtonClicked),
                BentoGridNode bg => RenderBentoGrid(bg, parent, theme, font, ctx, onPortalClicked, onButtonClicked),
                FilterBarNode fb => RenderFilterBar(fb, parent, theme, font, ctx),
                SubTabBarNode stb => RenderSubTabBar(stb, parent, theme, font, ctx, onButtonClicked),
                ScrollColumnNode sc => RenderScrollColumn(sc, parent, theme, font, ctx, onPortalClicked, onButtonClicked),
                ScrollGridNode sg => RenderScrollGrid(sg, parent, theme, font, ctx, onPortalClicked, onButtonClicked),
                SplitPaneNode sp => RenderSplitPane(sp, parent, theme, font, ctx, onPortalClicked, onButtonClicked),
                CardNode card => RenderCard(card, parent, theme, font, ctx, onPortalClicked, onButtonClicked),
                IconGridNode ig => RenderIconGrid(ig, parent, theme, font, ctx),
                StatRowNode sr => RenderStatRow(sr, parent, theme, font, ctx),
                ProgressBarNode pb => RenderProgressBar(pb, parent, theme, font, ctx),
                BadgeNode bn => RenderBadge(bn, parent, theme, font),
                PortalTileNode pt => RenderPortalTile(pt, parent, theme, font, onPortalClicked),
                SelectableCardNode scard => RenderSelectableCard(scard, parent, theme, font, ctx, onPortalClicked, onButtonClicked),
                HeroHeaderNode hh => RenderHeroHeader(hh, parent, theme, font),
                ButtonNode btn => RenderButton(btn, parent, theme, font, onButtonClicked),
                TextNode txt => RenderText(txt, parent, theme, font),
                CustomViewNode cv => RenderCustomView(cv, parent),
                _ => null
            };
        }

        private RectTransform RenderCustomView(CustomViewNode node, Transform parent)
        {
            var go = CreateRectObj(string.IsNullOrEmpty(node.Id) ? "CustomView" : node.Id, parent);
            var rt = go.GetComponent<RectTransform>();
            var le = go.AddComponent<LayoutElement>();
            le.flexibleWidth = 1f;
            le.flexibleHeight = 1f;
            if (node.MinHeight.HasValue) le.minHeight = node.MinHeight.Value;
            if (node.FixedHeight.HasValue) le.preferredHeight = node.FixedHeight.Value;

            node.RenderInto?.Invoke(rt);
            return rt;
        }

        private RectTransform RenderMasterDetail(
            MasterDetailNode node,
            Transform parent,
            IHubTheme theme,
            TMP_FontAsset? font,
            HubViewContext? ctx,
            Action<string>? onPortalClicked,
            Action<string>? onButtonClicked)
        {
            var go = CreateRectObj(string.IsNullOrEmpty(node.Id) ? "MasterDetail" : node.Id, parent);
            var hlg = go.AddComponent<HorizontalLayoutGroup>();
            int pad = Mathf.RoundToInt(theme.PanelPadding);
            hlg.padding = new RectOffset(pad, pad, Mathf.RoundToInt(theme.Gap), Mathf.RoundToInt(theme.Gap));
            hlg.spacing = 16f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;

            if (node.Master != null && node.Master.Visible)
            {
                var masterCol = CreateRectObj("MasterPane", go.transform);
                var vlg = masterCol.AddComponent<VerticalLayoutGroup>();
                vlg.spacing = theme.Gap;
                vlg.childControlWidth = true;
                vlg.childControlHeight = true;
                vlg.childForceExpandWidth = true;
                vlg.childForceExpandHeight = false;

                var le = masterCol.AddComponent<LayoutElement>();
                if (node.MasterFixedWidth.HasValue)
                {
                    le.minWidth = node.MasterFixedWidth.Value;
                    le.preferredWidth = node.MasterFixedWidth.Value;
                    le.flexibleWidth = 0f;
                }
                else
                {
                    le.minWidth = 330f;
                    le.flexibleWidth = Mathf.Clamp(node.MasterRatio, 0.15f, 0.7f);
                }
                le.flexibleHeight = 1f;

                RenderNode(node.Master, masterCol.transform, theme, font, ctx, onPortalClicked, onButtonClicked);
            }

            if (node.Detail != null && node.Detail.Visible)
            {
                var detailCol = CreateRectObj("DetailPane", go.transform);
                var vlg = detailCol.AddComponent<VerticalLayoutGroup>();
                vlg.spacing = theme.Gap;
                vlg.childControlWidth = true;
                vlg.childControlHeight = true;
                vlg.childForceExpandWidth = true;
                vlg.childForceExpandHeight = false;

                var le = detailCol.AddComponent<LayoutElement>();
                le.minWidth = 320f;
                le.flexibleWidth = node.MasterFixedWidth.HasValue ? 1f : Mathf.Max(0.2f, 1f - node.MasterRatio);
                le.flexibleHeight = 1f;

                RenderNode(node.Detail, detailCol.transform, theme, font, ctx, onPortalClicked, onButtonClicked);
            }

            return go.GetComponent<RectTransform>();
        }

        private RectTransform RenderBentoGrid(
            BentoGridNode node,
            Transform parent,
            IHubTheme theme,
            TMP_FontAsset? font,
            HubViewContext? ctx,
            Action<string>? onPortalClicked,
            Action<string>? onButtonClicked)
        {
            var outer = CreateRectObj(string.IsNullOrEmpty(node.Id) ? "BentoGrid" : node.Id, parent);
            var outerLe = outer.AddComponent<LayoutElement>();
            outerLe.flexibleWidth = 1f;
            if (node.CenterVertically) outerLe.flexibleHeight = 1f;

            Transform gridHost = outer.transform;
            RectTransform? centerWrapRt = null;

            if (node.CenterHorizontally || node.CenterVertically || node.MaxWidth.HasValue)
            {
                var centerWrap = CreateRectObj("CenteredContainer", outer.transform);
                centerWrapRt = centerWrap.GetComponent<RectTransform>();
                centerWrapRt.anchorMin = new Vector2(0.5f, 0.5f);
                centerWrapRt.anchorMax = new Vector2(0.5f, 0.5f);
                centerWrapRt.pivot = new Vector2(0.5f, 0.5f);
                float maxW = node.MaxWidth ?? 920f;
                centerWrapRt.sizeDelta = new Vector2(maxW, 520f);
                gridHost = centerWrap.transform;
            }

            int cols = Mathf.Max(1, node.Columns);
            bool uniformTileGrid = node.CellMinHeight.HasValue && node.CellMaxHeight.HasValue
                && Mathf.Abs(node.CellMinHeight.Value - node.CellMaxHeight.Value) < 1.5f;

            if (uniformTileGrid)
            {
                var gridObj = CreateRectObj("UniformGrid", gridHost);
                StretchToFill(gridObj.GetComponent<RectTransform>());
                var glg = gridObj.AddComponent<GridLayoutGroup>();
                glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                glg.constraintCount = cols;
                glg.spacing = new Vector2(theme.Gap * 1.5f, theme.Gap * 1.5f);
                glg.childAlignment = TextAnchor.UpperCenter;

                float totalW = node.MaxWidth ?? 920f;
                float cellW = (totalW - glg.spacing.x * (cols - 1)) / cols;
                float cellH = node.CellMinHeight!.Value;
                glg.cellSize = new Vector2(Mathf.Max(140f, cellW), cellH);

                int visibleCount = 0;
                for (int i = 0; i < node.Items.Count; i++)
                {
                    if (node.Items[i].Visible)
                    {
                        visibleCount++;
                        RenderNode(node.Items[i], gridObj.transform, theme, font, ctx, onPortalClicked, onButtonClicked);
                    }
                }

                int rows = visibleCount > 0 ? Mathf.CeilToInt((float)visibleCount / cols) : 0;
                float totalH = rows > 0 ? rows * cellH + (rows - 1) * glg.spacing.y : 0f;
                outerLe.minHeight = totalH;
                outerLe.preferredHeight = totalH;
                if (centerWrapRt != null)
                {
                    centerWrapRt.sizeDelta = new Vector2(totalW, totalH);
                }
            }
            else
            {
                bool isFlowBento = !node.CenterHorizontally && !node.CenterVertically && !node.MaxWidth.HasValue;
                if (isFlowBento)
                {
                    var outerVlg = outer.AddComponent<VerticalLayoutGroup>();
                    outerVlg.childControlWidth = true;
                    outerVlg.childControlHeight = true;
                    outerVlg.childForceExpandWidth = true;
                    outerVlg.childForceExpandHeight = false;

                    var outerCsf = outer.AddComponent<ContentSizeFitter>();
                    outerCsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                    outerCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                }

                var rowObj = CreateRectObj("BentoColumns", gridHost);
                if (!isFlowBento)
                {
                    StretchToFill(rowObj.GetComponent<RectTransform>());
                }

                var hlg = rowObj.AddComponent<HorizontalLayoutGroup>();
                hlg.spacing = theme.Gap;
                hlg.childAlignment = TextAnchor.UpperCenter;
                hlg.childControlWidth = true;
                hlg.childControlHeight = true;
                hlg.childForceExpandWidth = true;
                hlg.childForceExpandHeight = false;

                var csf = rowObj.AddComponent<ContentSizeFitter>();
                csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

                var colTransforms = new Transform[cols];
                for (int c = 0; c < cols; c++)
                {
                    var colGo = CreateRectObj($"Column_{c}", rowObj.transform);
                    var vlg = colGo.AddComponent<VerticalLayoutGroup>();
                    vlg.spacing = theme.Gap;
                    vlg.childAlignment = TextAnchor.UpperCenter;
                    vlg.childControlWidth = true;
                    vlg.childControlHeight = true;
                    vlg.childForceExpandWidth = true;
                    vlg.childForceExpandHeight = false;

                    var colLe = colGo.AddComponent<LayoutElement>();
                    colLe.minWidth = 0f;
                    colLe.preferredWidth = 0f;
                    colLe.flexibleWidth = 1f;
                    colTransforms[c] = colGo.transform;
                }

                var colHeights = new float[cols];
                for (int i = 0; i < node.Items.Count; i++)
                {
                    HubNode item = node.Items[i];
                    if (!item.Visible) continue;

                    int targetCol;
                    if (item.PreferredColumn.HasValue)
                    {
                        targetCol = Mathf.Clamp(item.PreferredColumn.Value, 0, cols - 1);
                    }
                    else
                    {
                        targetCol = 0;
                        for (int c = 1; c < cols; c++)
                        {
                            if (colHeights[c] < colHeights[targetCol])
                            {
                                targetCol = c;
                            }
                        }
                    }

                    RenderNode(item, colTransforms[targetCol], theme, font, ctx, onPortalClicked, onButtonClicked);
                    colHeights[targetCol] += EstimateNodeHeight(item, theme, ignoreExpanded: true) + theme.Gap;
                }
            }

            return outer.GetComponent<RectTransform>();
        }

        private RectTransform RenderFilterBar(
            FilterBarNode node,
            Transform parent,
            IHubTheme theme,
            TMP_FontAsset? font,
            HubViewContext? ctx)
        {
            var bar = CreateRectObj(string.IsNullOrEmpty(node.Id) ? "FilterBar" : node.Id, parent);
            var barLe = bar.AddComponent<LayoutElement>();
            barLe.minHeight = 44f;
            barLe.preferredHeight = 44f;
            barLe.flexibleHeight = 0f;
            barLe.flexibleWidth = 1f;

            var hlg = bar.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(4, 6, 4, 4);
            hlg.spacing = theme.SmallGap;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;

            // Optional search input box
            if (node.ShowSearch && !string.IsNullOrEmpty(node.Placeholder))
            {
                var searchGo = CreateRectObj("SearchBox", bar.transform);
                var searchLe = searchGo.AddComponent<LayoutElement>();
                searchLe.minWidth = 170f;
                searchLe.preferredWidth = 220f;
                searchLe.flexibleWidth = 1f;

                var searchBg = searchGo.AddComponent<Image>();
                ApplySurfaceSprite(searchBg, theme, HubSpriteAtlas.SearchBg, theme.InputBg);

                var textArea = CreateRectObj("Text Area", searchGo.transform);
                var taRt = textArea.GetComponent<RectTransform>();
                taRt.anchorMin = Vector2.zero;
                taRt.anchorMax = Vector2.one;
                taRt.offsetMin = new Vector2(10f, 4f);
                taRt.offsetMax = new Vector2(-10f, -4f);
                textArea.AddComponent<RectMask2D>();

                var placeholderGo = CreateRectObj("Placeholder", textArea.transform);
                StretchToFill(placeholderGo.GetComponent<RectTransform>());
                var placeholderTmp = AddTmp(placeholderGo, font, theme.FontBody, ToUnityColor(theme.TextMuted), TextAlignmentOptions.MidlineLeft);
                placeholderTmp.text = node.Placeholder;
                placeholderTmp.fontStyle = FontStyles.Italic;

                var inputTextGo = CreateRectObj("Text", textArea.transform);
                StretchToFill(inputTextGo.GetComponent<RectTransform>());
                var inputTmp = AddTmp(inputTextGo, font, theme.FontBody, ToUnityColor(theme.TextPrimary), TextAlignmentOptions.MidlineLeft);

                var input = searchGo.AddComponent<TMP_InputField>();
                input.textViewport = taRt;
                input.textComponent = inputTmp;
                input.placeholder = placeholderTmp;
                input.targetGraphic = searchBg;
                input.text = node.SearchText ?? string.Empty;
                input.onValueChanged.AddListener(val => ctx?.SetSearch(val));
            }

            // Category chips
            for (int i = 0; i < node.Chips.Count; i++)
            {
                FilterChip chip = node.Chips[i];
                var chipGo = CreateRectObj($"Chip_{chip.Id}", bar.transform);
                var chipImg = chipGo.AddComponent<Image>();
                Sprite? chipSprite = chip.IsActive ? HubSpriteAtlas.TabActive : HubSpriteAtlas.TabInactive;
                ApplySurfaceSprite(chipImg, theme, chipSprite ?? HubSpriteAtlas.BadgeBg,
                    chip.IsActive ? theme.SelectedCardBg : theme.ButtonBg);

                var chipBtn = chipGo.AddComponent<Button>();
                chipBtn.targetGraphic = chipImg;
                string capturedId = chip.Id;
                bool resetScroll = node.ResetScrollOnFilter;
                chipBtn.onClick.AddListener(() =>
                {
                    if (ctx == null) return;
                    if (resetScroll)
                    {
                        ctx.SetCategory(capturedId);
                    }
                    else
                    {
                        string normalized = string.IsNullOrWhiteSpace(capturedId) ? "all" : capturedId;
                        if (!string.Equals(ctx.ActiveCategory, normalized, StringComparison.OrdinalIgnoreCase))
                        {
                            ctx.ActiveCategory = normalized;
                            ctx.RequestRebuild();
                        }
                    }
                });

                var chipTextGo = CreateRectObj("Label", chipGo.transform);
                StretchToFill(chipTextGo.GetComponent<RectTransform>(), 10f, 4f, 10f, 4f);
                var chipTmp = AddTmp(chipTextGo, font, theme.FontCaption,
                    ToUnityColor(chip.IsActive ? theme.Accent : theme.TextMuted),
                    TextAlignmentOptions.Center);
                chipTmp.text = chip.IsActive ? $"<b>{chip.Label}</b>" : chip.Label;
                chipTmp.textWrappingMode = TextWrappingModes.NoWrap;

                float chipWidth = Mathf.Max(56f, chip.Label.Length * 7.5f + 22f);
                var chipLe = chipGo.AddComponent<LayoutElement>();
                chipLe.minWidth = chipWidth;
                chipLe.preferredWidth = chipWidth;
            }

            return bar.GetComponent<RectTransform>();
        }

        private RectTransform RenderSubTabBar(
            SubTabBarNode node,
            Transform parent,
            IHubTheme theme,
            TMP_FontAsset? font,
            HubViewContext? ctx,
            Action<string>? onButtonClicked)
        {
            var bar = CreateRectObj(string.IsNullOrEmpty(node.Id) ? "SubTabBar" : node.Id, parent);
            var barLe = bar.AddComponent<LayoutElement>();
            barLe.minHeight = 44f;
            barLe.preferredHeight = 44f;
            barLe.flexibleHeight = 0f;
            barLe.flexibleWidth = 1f;

            var hlg = bar.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(4, 6, 4, 4);
            hlg.spacing = theme.SmallGap;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;

            for (int i = 0; i < node.Tabs.Count; i++)
            {
                FilterChip tab = node.Tabs[i];
                var tabGo = CreateRectObj($"SubTab_{tab.Id}", bar.transform);
                var tabImg = tabGo.AddComponent<Image>();
                Sprite? tabSprite = tab.IsActive ? HubSpriteAtlas.TabActive : HubSpriteAtlas.TabInactive;
                ApplySurfaceSprite(tabImg, theme, tabSprite ?? HubSpriteAtlas.BadgeBg,
                    tab.IsActive ? theme.SelectedCardBg : theme.ButtonBg);

                var tabBtn = tabGo.AddComponent<Button>();
                tabBtn.targetGraphic = tabImg;
                string capturedId = tab.Id;
                tabBtn.onClick.AddListener(() =>
                {
                    if (node.OnTabSelected != null)
                    {
                        node.OnTabSelected(capturedId);
                        ctx?.RequestScrollReset();
                        ctx?.RequestRebuild();
                    }
                    else if (onButtonClicked != null)
                    {
                        onButtonClicked(capturedId);
                    }
                    else
                    {
                        ctx?.SetCategory(capturedId);
                    }
                });

                var tabTextGo = CreateRectObj("Label", tabGo.transform);
                StretchToFill(tabTextGo.GetComponent<RectTransform>(), 12f, 4f, 12f, 4f);
                var tabTmp = AddTmp(tabTextGo, font, theme.FontCaption,
                    ToUnityColor(tab.IsActive ? theme.Accent : theme.TextMuted),
                    TextAlignmentOptions.Center);
                tabTmp.text = tab.IsActive ? $"<b>{tab.Label}</b>" : tab.Label;
                tabTmp.textWrappingMode = TextWrappingModes.NoWrap;

                float tabWidth = Mathf.Max(84f, tab.Label.Length * 7.5f + 28f);
                var tabLe = tabGo.AddComponent<LayoutElement>();
                tabLe.minWidth = tabWidth;
                tabLe.preferredWidth = tabWidth;
            }

            if (!string.IsNullOrWhiteSpace(node.SummaryText))
            {
                var spacerGo = CreateRectObj("Spacer", bar.transform);
                var spacerLe = spacerGo.AddComponent<LayoutElement>();
                spacerLe.flexibleWidth = 1f;

                var sumGo = CreateRectObj("SummaryBadge", bar.transform);
                var sumLe = sumGo.AddComponent<LayoutElement>();
                sumLe.minWidth = 0f;
                var sumImg = sumGo.AddComponent<Image>();
                if (theme.UseNineSliceSprites && HubSpriteAtlas.BadgeBg != null)
                {
                    sumImg.sprite = HubSpriteAtlas.BadgeBg;
                    sumImg.type = Image.Type.Sliced;
                }
                else
                {
                    sumImg.sprite = HubSpriteAtlas.WhitePixel;
                    sumImg.type = Image.Type.Simple;
                }
                sumImg.color = ToUnityColor(HubColor.FromHex("#2A1C12").WithAlpha(245));
                sumImg.raycastTarget = false;

                var sumTextGo = CreateRectObj("Text", sumGo.transform);
                var sumTextLe = sumTextGo.AddComponent<LayoutElement>();
                sumTextLe.minWidth = 0f;
                var sumHlg = sumGo.AddComponent<HorizontalLayoutGroup>();
                sumHlg.padding = new RectOffset(10, 10, 4, 4);
                sumHlg.childAlignment = TextAnchor.MiddleCenter;
                sumHlg.childControlWidth = true;
                sumHlg.childControlHeight = true;
                sumHlg.childForceExpandWidth = false;
                sumHlg.childForceExpandHeight = false;

                Color sumColor = ResolveToneColor(node.SummaryToneKey, theme, theme.TextPrimary);
                var sumTmp = AddTmp(sumTextGo, font, theme.FontCaption, sumColor, TextAlignmentOptions.Center);
                sumTmp.text = node.SummaryText!;
                sumTmp.textWrappingMode = TextWrappingModes.NoWrap;
            }

            return bar.GetComponent<RectTransform>();
        }

        private RectTransform RenderScrollColumn(
            ScrollColumnNode node,
            Transform parent,
            IHubTheme theme,
            TMP_FontAsset? font,
            HubViewContext? ctx,
            Action<string>? onPortalClicked,
            Action<string>? onButtonClicked)
        {
            var scrollGo = CreateRectObj(string.IsNullOrEmpty(node.Id) ? "ScrollColumn" : node.Id, parent);
            var scrollLe = scrollGo.AddComponent<LayoutElement>();
            scrollLe.flexibleWidth = 1f;
            scrollLe.flexibleHeight = 1f;

            var scroll = scrollGo.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 140f;
            scroll.decelerationRate = 0.05f;
            scroll.verticalScrollbar = null;

            var vpGo = CreateRectObj("Viewport", scrollGo.transform);
            StretchToFill(vpGo.GetComponent<RectTransform>());
            var vpImg = vpGo.AddComponent<Image>();
            vpImg.color = Color.clear;
            vpImg.raycastTarget = true;
            var mask = vpGo.AddComponent<RectMask2D>();
            mask.softness = new Vector2Int(0, 40);
            scroll.viewport = vpGo.GetComponent<RectTransform>();
            var fadeCtrl = scrollGo.AddComponent<ScrollFadeController>();

            var contentGo = CreateRectObj("Content", vpGo.transform);
            var contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0f, 100f);

            var vlg = contentGo.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(2, 2, 10, 20);
            vlg.spacing = node.ItemGap ?? theme.Gap;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var csf = contentGo.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.content = contentRt;

            for (int i = 0; i < node.Children.Count; i++)
            {
                if (node.Children[i].Visible)
                {
                    RenderNode(node.Children[i], contentGo.transform, theme, font, ctx, onPortalClicked, onButtonClicked);
                }
            }

            fadeCtrl.Bind(scroll, mask, 40f);
            return scrollGo.GetComponent<RectTransform>();
        }

        private RectTransform RenderScrollGrid(
            ScrollGridNode node,
            Transform parent,
            IHubTheme theme,
            TMP_FontAsset? font,
            HubViewContext? ctx,
            Action<string>? onPortalClicked,
            Action<string>? onButtonClicked)
        {
            var scrollGo = CreateRectObj(string.IsNullOrEmpty(node.Id) ? "ScrollGrid" : node.Id, parent);
            var scrollLe = scrollGo.AddComponent<LayoutElement>();
            scrollLe.flexibleWidth = 1f;
            scrollLe.flexibleHeight = 1f;

            var scroll = scrollGo.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 140f;
            scroll.decelerationRate = 0.05f;

            var vpGo = CreateRectObj("Viewport", scrollGo.transform);
            StretchToFill(vpGo.GetComponent<RectTransform>());
            var vpImg = vpGo.AddComponent<Image>();
            vpImg.color = Color.clear;
            vpImg.raycastTarget = true;
            var mask = vpGo.AddComponent<RectMask2D>();
            mask.softness = new Vector2Int(0, 40);
            scroll.viewport = vpGo.GetComponent<RectTransform>();
            var fadeCtrl = scrollGo.AddComponent<ScrollFadeController>();

            var contentGo = CreateRectObj("Content", vpGo.transform);
            var contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;

            var glg = contentGo.AddComponent<GridLayoutGroup>();
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = Mathf.Max(1, node.Columns);
            glg.spacing = new Vector2(theme.Gap, theme.Gap);
            glg.cellSize = new Vector2(220f, node.RowHeight ?? 110f);

            var csf = contentGo.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.content = contentRt;

            for (int i = 0; i < node.Children.Count; i++)
            {
                if (node.Children[i].Visible)
                {
                    RenderNode(node.Children[i], contentGo.transform, theme, font, ctx, onPortalClicked, onButtonClicked);
                }
            }

            fadeCtrl.Bind(scroll, mask, 40f);
            return scrollGo.GetComponent<RectTransform>();
        }

        private RectTransform RenderSplitPane(
            SplitPaneNode node,
            Transform parent,
            IHubTheme theme,
            TMP_FontAsset? font,
            HubViewContext? ctx,
            Action<string>? onPortalClicked,
            Action<string>? onButtonClicked)
        {
            var go = CreateRectObj(string.IsNullOrEmpty(node.Id) ? "SplitPane" : node.Id, parent);
            var le = go.AddComponent<LayoutElement>();
            le.flexibleWidth = 1f;
            le.flexibleHeight = 1f;

            if (node.Horizontal)
            {
                var hlg = go.AddComponent<HorizontalLayoutGroup>();
                hlg.spacing = 16f;
                hlg.childControlWidth = true;
                hlg.childControlHeight = true;
                hlg.childForceExpandWidth = true;
                hlg.childForceExpandHeight = true;
            }
            else
            {
                var vlg = go.AddComponent<VerticalLayoutGroup>();
                vlg.spacing = theme.Gap;
                vlg.childControlWidth = true;
                vlg.childControlHeight = true;
                vlg.childForceExpandWidth = true;
                vlg.childForceExpandHeight = false;
            }

            if (node.First != null && node.First.Visible)
            {
                var firstRt = RenderNode(node.First, go.transform, theme, font, ctx, onPortalClicked, onButtonClicked);
                if (firstRt != null)
                {
                    var fLe = firstRt.gameObject.GetComponent<LayoutElement>() ?? firstRt.gameObject.AddComponent<LayoutElement>();
                    if (node.Horizontal)
                    {
                        fLe.minWidth = 0f;
                        fLe.preferredWidth = 0f;
                        fLe.flexibleWidth = node.SplitRatio;
                        fLe.flexibleHeight = 1f;
                        var fCsf = firstRt.gameObject.GetComponent<ContentSizeFitter>();
                        if (fCsf != null) fCsf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
                    }
                    else
                    {
                        fLe.flexibleWidth = 1f;
                        if (node.First is not FilterBarNode && node.First is not SubTabBarNode)
                        {
                            fLe.flexibleHeight = node.SplitRatio;
                        }
                    }
                }
            }

            if (node.Second != null && node.Second.Visible)
            {
                var secondRt = RenderNode(node.Second, go.transform, theme, font, ctx, onPortalClicked, onButtonClicked);
                if (secondRt != null)
                {
                    var sLe = secondRt.gameObject.GetComponent<LayoutElement>() ?? secondRt.gameObject.AddComponent<LayoutElement>();
                    if (node.Horizontal)
                    {
                        sLe.minWidth = 0f;
                        sLe.preferredWidth = 0f;
                        sLe.flexibleWidth = 1f - node.SplitRatio;
                        sLe.flexibleHeight = 1f;
                        var sCsf = secondRt.gameObject.GetComponent<ContentSizeFitter>();
                        if (sCsf != null) sCsf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
                    }
                    else
                    {
                        sLe.flexibleWidth = 1f;
                        sLe.flexibleHeight = 1f - node.SplitRatio;
                    }
                }
            }

            return go.GetComponent<RectTransform>();
        }

        private RectTransform RenderCard(
            CardNode node,
            Transform parent,
            IHubTheme theme,
            TMP_FontAsset? font,
            HubViewContext? ctx,
            Action<string>? onPortalClicked,
            Action<string>? onButtonClicked)
        {
            var cardGo = CreateRectObj(string.IsNullOrEmpty(node.Id) ? $"Card_{node.Title}" : node.Id, parent);
            var cardLe = cardGo.AddComponent<LayoutElement>();
            cardLe.minWidth = 0f;
            var bg = cardGo.AddComponent<Image>();
            ApplySurfaceSprite(bg, theme, HubSpriteAtlas.CardBg, theme.CardBg);

            int pad = Mathf.RoundToInt(theme.CardPadding);
            var vlg = cardGo.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(pad, pad, pad, pad);
            vlg.spacing = theme.SmallGap;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var csf = cardGo.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            if (!string.IsNullOrWhiteSpace(node.Title))
            {
                var headerRow = CreateRectObj("HeaderBanner", cardGo.transform);
                var headerLe = headerRow.AddComponent<LayoutElement>();
                headerLe.minHeight = 26f;
                headerLe.preferredHeight = 26f;

                var hlg = headerRow.AddComponent<HorizontalLayoutGroup>();
                hlg.spacing = 6f;
                hlg.childAlignment = TextAnchor.MiddleCenter;
                hlg.childControlWidth = true;
                hlg.childControlHeight = true;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;

                Sprite? icon = HubSpriteAtlas.GetIcon(node.IconKey);
                if (icon != null)
                {
                    var iconGo = CreateRectObj("Icon", headerRow.transform);
                    var iconLe = iconGo.AddComponent<LayoutElement>();
                    iconLe.minWidth = 18f;
                    iconLe.minHeight = 18f;
                    iconLe.preferredWidth = 18f;
                    iconLe.preferredHeight = 18f;
                    var iconImg = iconGo.AddComponent<Image>();
                    iconImg.sprite = icon;
                    iconImg.preserveAspect = true;
                    iconImg.raycastTarget = false;
                }

                var titleGo = CreateRectObj("Title", headerRow.transform);
                var titleLe = titleGo.AddComponent<LayoutElement>();
                titleLe.minWidth = 0f;
                var titleTmp = AddTmp(titleGo, font, theme.FontSubheading, ToUnityColor(theme.Accent), TextAlignmentOptions.Center);
                titleTmp.text = $"<b>{node.Title!.ToUpperInvariant()}</b>";
                titleTmp.textWrappingMode = TextWrappingModes.NoWrap;
                EnableAutoScaleDown(titleTmp, 10f);

                if (!string.IsNullOrWhiteSpace(node.HeaderBadge))
                {
                    RenderBadge(new BadgeNode(node.HeaderBadge!, "accent"), headerRow.transform, theme, font);
                }

                var divGo = CreateRectObj("Divider", cardGo.transform);
                var divLe = divGo.AddComponent<LayoutElement>();
                divLe.minHeight = 4f;
                divLe.preferredHeight = 4f;
                var divImg = divGo.AddComponent<Image>();
                Sprite? divSprite = theme.UseNineSliceSprites ? HubSpriteAtlas.Divider : null;
                divImg.sprite = divSprite ?? HubSpriteAtlas.WhitePixel;
                divImg.type = divSprite != null ? Image.Type.Sliced : Image.Type.Simple;
                divImg.color = divSprite != null ? Color.white : ToUnityColor(theme.Border);
                divImg.raycastTarget = false;
            }

            if (node.IsExpanded)
            {
                bool prevReserve = _reserveChevronGutter;
                _reserveChevronGutter = HasAnyExpandableStatRow(node.Children);
                try
                {
                    for (int i = 0; i < node.Children.Count; i++)
                    {
                        if (node.Children[i].Visible)
                        {
                            RenderNode(node.Children[i], cardGo.transform, theme, font, ctx, onPortalClicked, onButtonClicked);
                        }
                    }
                }
                finally
                {
                    _reserveChevronGutter = prevReserve;
                }
            }

            return cardGo.GetComponent<RectTransform>();
        }

        private RectTransform RenderIconGrid(
            IconGridNode node,
            Transform parent,
            IHubTheme theme,
            TMP_FontAsset? font,
            HubViewContext? ctx = null)
        {
            var wrapperGo = CreateRectObj(string.IsNullOrEmpty(node.Id) ? "IconGrid" : node.Id, parent);
            var wrapVlg = wrapperGo.AddComponent<VerticalLayoutGroup>();
            wrapVlg.spacing = theme.SmallGap;
            wrapVlg.childControlWidth = true;
            wrapVlg.childControlHeight = true;
            wrapVlg.childForceExpandWidth = true;
            wrapVlg.childForceExpandHeight = false;

            var wrapCsf = wrapperGo.AddComponent<ContentSizeFitter>();
            wrapCsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            wrapCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var gridGo = CreateRectObj("Grid", wrapperGo.transform);
            int cols = Mathf.Max(1, node.Columns);
            var glg = gridGo.AddComponent<GridLayoutGroup>();
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = cols;
            glg.spacing = new Vector2(theme.SmallGap, theme.SmallGap);
            glg.childAlignment = TextAnchor.UpperCenter;
            float cellW = cols >= 4 ? 72f : 98f;
            glg.cellSize = new Vector2(cellW, node.TileHeight);

            var csf = gridGo.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            for (int i = 0; i < node.Items.Count; i++)
            {
                IconTileItem item = node.Items[i];
                bool hasBreakdown = item.Breakdown != null && (item.Breakdown.Entries.Count > 0 || item.Breakdown.Sources.Count > 0);
                bool isHighlighted = item.IsSearchMatch || item.IsExpanded;

                var tileGo = CreateRectObj($"Tile_{item.Label}", gridGo.transform);
                var tileBg = tileGo.AddComponent<Image>();
                ApplySurfaceSprite(tileBg, theme, isHighlighted ? HubSpriteAtlas.CardSelected : HubSpriteAtlas.CardBg,
                    isHighlighted ? theme.SelectedCardBg : theme.CardBg);

                if (hasBreakdown && !string.IsNullOrEmpty(item.Id))
                {
                    var btn = tileGo.AddComponent<Button>();
                    btn.targetGraphic = tileBg;
                    string capturedId = item.Id;
                    btn.onClick.AddListener(() => ctx?.ToggleExpanded(capturedId));
                }

                if (item.IsDimmed)
                {
                    var cg = tileGo.AddComponent<CanvasGroup>();
                    cg.alpha = 0.35f;
                }

                var vlg = tileGo.AddComponent<VerticalLayoutGroup>();
                vlg.padding = new RectOffset(6, 6, 6, 6);
                vlg.spacing = 3f;
                vlg.childAlignment = TextAnchor.MiddleCenter;
                vlg.childControlWidth = true;
                vlg.childControlHeight = true;
                vlg.childForceExpandWidth = true;
                vlg.childForceExpandHeight = false;

                Sprite? icon = HubSpriteAtlas.GetIcon(item.IconKey);
                if (icon != null)
                {
                    var iconGo = CreateRectObj("Icon", tileGo.transform);
                    var iconLe = iconGo.AddComponent<LayoutElement>();
                    iconLe.minHeight = 26f;
                    iconLe.preferredHeight = 26f;
                    var iconImg = iconGo.AddComponent<Image>();
                    iconImg.sprite = icon;
                    iconImg.preserveAspect = true;
                    iconImg.raycastTarget = false;
                }

                var lblGo = CreateRectObj("Label", tileGo.transform);
                var lblTmp = AddTmp(lblGo, font, theme.FontCaption, ToUnityColor(theme.TextMuted), TextAlignmentOptions.Center);
                lblTmp.text = item.Label;
                lblTmp.textWrappingMode = TextWrappingModes.NoWrap;

                var valGo = CreateRectObj("Value", tileGo.transform);
                Color valColor = ResolveToneColor(item.ToneKey, theme, theme.TextPrimary);
                var valTmp = AddTmp(valGo, font, theme.FontBody, valColor, TextAlignmentOptions.Center);
                valTmp.text = $"<b>{item.Value}</b>";
                valTmp.textWrappingMode = TextWrappingModes.NoWrap;
            }

            for (int i = 0; i < node.Items.Count; i++)
            {
                IconTileItem item = node.Items[i];
                if (!item.IsExpanded || item.Breakdown == null) continue;
                if (item.Breakdown.Entries.Count == 0 && item.Breakdown.Sources.Count == 0) continue;

                var stripGo = CreateRectObj($"Breakdown_{item.Label}", wrapperGo.transform);
                var stripLe = stripGo.AddComponent<LayoutElement>();
                stripLe.minWidth = 0f;

                var stripVlg = stripGo.AddComponent<VerticalLayoutGroup>();
                stripVlg.padding = new RectOffset(2, 2, 4, 2);
                stripVlg.spacing = 3f;
                stripVlg.childControlWidth = true;
                stripVlg.childControlHeight = true;
                stripVlg.childForceExpandWidth = true;
                stripVlg.childForceExpandHeight = false;

                var divGo = CreateRectObj("Divider", stripGo.transform);
                var divLe = divGo.AddComponent<LayoutElement>();
                divLe.minHeight = 2f;
                divLe.preferredHeight = 2f;
                var divImg = divGo.AddComponent<Image>();
                Sprite? divSprite = theme.UseNineSliceSprites ? HubSpriteAtlas.Divider : null;
                divImg.sprite = divSprite ?? HubSpriteAtlas.WhitePixel;
                divImg.type = divSprite != null ? Image.Type.Sliced : Image.Type.Simple;
                divImg.color = divSprite != null ? new Color(1f, 1f, 1f, 0.7f) : ToUnityColor(theme.Border.WithAlpha(140));
                divImg.raycastTarget = false;

                var hdrGo = CreateRectObj("Header", stripGo.transform);
                var hdrLe = hdrGo.AddComponent<LayoutElement>();
                hdrLe.minWidth = 0f;
                hdrLe.minHeight = 24f;
                var hdrBg = hdrGo.AddComponent<Image>();
                hdrBg.sprite = HubSpriteAtlas.WhitePixel;
                hdrBg.color = ToUnityColor(theme.Accent.WithAlpha(24));
                hdrBg.raycastTarget = false;

                var hdrHlg = hdrGo.AddComponent<HorizontalLayoutGroup>();
                hdrHlg.padding = new RectOffset(6, 6, 3, 3);
                hdrHlg.spacing = 6f;
                hdrHlg.childAlignment = TextAnchor.MiddleLeft;
                hdrHlg.childControlWidth = true;
                hdrHlg.childControlHeight = true;
                hdrHlg.childForceExpandWidth = false;
                hdrHlg.childForceExpandHeight = false;

                Sprite? elemIcon = HubSpriteAtlas.GetIcon(item.IconKey);
                if (elemIcon != null)
                {
                    var elemIconGo = CreateRectObj("Icon", hdrGo.transform);
                    var elemIconLe = elemIconGo.AddComponent<LayoutElement>();
                    elemIconLe.minWidth = 18f;
                    elemIconLe.preferredWidth = 18f;
                    elemIconLe.minHeight = 18f;
                    elemIconLe.preferredHeight = 18f;
                    var elemIconImg = elemIconGo.AddComponent<Image>();
                    elemIconImg.sprite = elemIcon;
                    elemIconImg.preserveAspect = true;
                    elemIconImg.raycastTarget = false;
                }

                var hdrLblGo = CreateRectObj("Label", hdrGo.transform);
                var hdrLblLe = hdrLblGo.AddComponent<LayoutElement>();
                hdrLblLe.minWidth = 0f;
                hdrLblLe.flexibleWidth = 1f;
                var hdrLblTmp = AddTmp(hdrLblGo, font, theme.FontCaption, ToUnityColor(theme.Accent), TextAlignmentOptions.MidlineLeft);
                hdrLblTmp.text = $"<b>{item.Label}</b>";
                EnableAutoScaleDown(hdrLblTmp, 9f);

                var hdrValGo = CreateRectObj("NetValue", hdrGo.transform);
                var hdrValLe = hdrValGo.AddComponent<LayoutElement>();
                hdrValLe.minWidth = 0f;
                Color hdrValColor = ResolveToneColor(item.ToneKey, theme, theme.Accent);
                var hdrValTmp = AddTmp(hdrValGo, font, theme.FontCaption, hdrValColor, TextAlignmentOptions.MidlineRight);
                hdrValTmp.text = $"<b>{item.Value}</b>";
                hdrValTmp.textWrappingMode = TextWrappingModes.NoWrap;
                EnableAutoScaleDown(hdrValTmp, 9f);

                RenderBreakdownEntries(stripGo.transform, item.Breakdown, theme, font, leftPadding: 10);
            }

            return wrapperGo.GetComponent<RectTransform>();
        }

        private RectTransform RenderStatRow(
            StatRowNode node,
            Transform parent,
            IHubTheme theme,
            TMP_FontAsset? font,
            HubViewContext? ctx)
        {
            var wrapper = CreateRectObj(string.IsNullOrEmpty(node.Id) ? $"Stat_{node.Label}" : node.Id, parent);
            var wrapVlg = wrapper.AddComponent<VerticalLayoutGroup>();
            wrapVlg.spacing = 2f;
            wrapVlg.childControlWidth = true;
            wrapVlg.childControlHeight = true;
            wrapVlg.childForceExpandWidth = true;
            wrapVlg.childForceExpandHeight = false;

            if (node.IsDimmed)
            {
                var cg = wrapper.AddComponent<CanvasGroup>();
                cg.alpha = 0.32f;
            }

            bool hasBreakdown = HasStatBreakdown(node);
            bool showChevronGutter = hasBreakdown || _reserveChevronGutter;
            var rowGo = CreateRectObj("Row", wrapper.transform);
            var rowLe = rowGo.AddComponent<LayoutElement>();
            rowLe.minHeight = theme.RowHeight;

            if (hasBreakdown)
            {
                var hitImg = rowGo.AddComponent<Image>();
                hitImg.sprite = HubSpriteAtlas.WhitePixel;
                hitImg.color = node.IsSearchMatch ? ToUnityColor(theme.Accent.WithAlpha(28)) : Color.clear;

                var btn = rowGo.AddComponent<Button>();
                btn.targetGraphic = hitImg;
                string capturedId = node.Id;
                btn.onClick.AddListener(() => ctx?.ToggleExpanded(capturedId));
            }
            else if (node.IsSearchMatch)
            {
                var bgImg = rowGo.AddComponent<Image>();
                bgImg.sprite = HubSpriteAtlas.WhitePixel;
                bgImg.color = ToUnityColor(theme.Accent.WithAlpha(28));
                bgImg.raycastTarget = false;
            }

            var hlg = rowGo.AddComponent<HorizontalLayoutGroup>();
            int padX = showChevronGutter ? 4 : 0;
            hlg.padding = new RectOffset(padX, padX, 2, 2);
            hlg.spacing = 6f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            // Disclosure chevron or spacer (only when card has expandable rows)
            if (showChevronGutter)
            {
                var chevGo = CreateRectObj("Chevron", rowGo.transform);
                var chevLe = chevGo.AddComponent<LayoutElement>();
                chevLe.minWidth = 12f;
                chevLe.preferredWidth = 12f;
                chevLe.minHeight = 12f;
                chevLe.preferredHeight = 12f;
                if (hasBreakdown)
                {
                    var chevImg = chevGo.AddComponent<Image>();
                    chevImg.sprite = node.IsExpanded ? HubSpriteAtlas.ChevronDown : HubSpriteAtlas.ChevronRight;
                    chevImg.color = ToUnityColor(theme.Accent);
                    chevImg.preserveAspect = true;
                    chevImg.raycastTarget = false;
                }
            }

            // Label
            bool isModified = node.Highlight || hasBreakdown;
            Color labelColor = node.IsSearchMatch || isModified
                ? ToUnityColor(theme.Accent)
                : ToUnityColor(theme.TextPrimary);

            var lblGo = CreateRectObj("Label", rowGo.transform);
            var lblLe = lblGo.AddComponent<LayoutElement>();
            lblLe.minWidth = 0f;
            lblLe.flexibleWidth = 1f;
            var lblTmp = AddTmp(lblGo, font, theme.FontBody, labelColor, TextAlignmentOptions.MidlineLeft);
            lblTmp.text = node.Label;
            EnableAutoScaleDown(lblTmp, 9f);

            // Optional single-source attribution
            if (!string.IsNullOrWhiteSpace(node.SingleSource))
            {
                var srcGo = CreateRectObj("Source", rowGo.transform);
                var srcLe = srcGo.AddComponent<LayoutElement>();
                srcLe.minWidth = 0f;
                var srcTmp = AddTmp(srcGo, font, theme.FontCaption, ToUnityColor(theme.TextMuted), TextAlignmentOptions.MidlineRight);
                srcTmp.text = $"[{node.SingleSource}]";
                srcTmp.textWrappingMode = TextWrappingModes.NoWrap;
                EnableAutoScaleDown(srcTmp, 8f);
            }

            // Right-aligned tabular value
            string fullValue = string.IsNullOrEmpty(node.Unit) ? node.Value : $"{node.Value} {node.Unit}";
            Color valColor = ResolveToneColor(node.ToneKey, theme, isModified ? theme.Accent : theme.TextPrimary);
            var valGo = CreateRectObj("Value", rowGo.transform);
            var valLe = valGo.AddComponent<LayoutElement>();
            valLe.minWidth = 0f;
            var valTmp = AddTmp(valGo, font, theme.FontBody, valColor, TextAlignmentOptions.MidlineRight);
            valTmp.text = $"<b>{fullValue}</b>";
            valTmp.textWrappingMode = TextWrappingModes.NoWrap;
            EnableAutoScaleDown(valTmp, 9f);

            // Expanded breakdown rows (clean indented rows without tree glyphs)
            if (node.IsExpanded && hasBreakdown && node.Breakdown != null)
            {
                RenderBreakdownEntries(wrapper.transform, node.Breakdown, theme, font, leftPadding: 22);
            }

            return wrapper.GetComponent<RectTransform>();
        }

        private static void RenderBreakdownEntries(
            Transform parent,
            StatBreakdown breakdown,
            IHubTheme theme,
            TMP_FontAsset? font,
            int leftPadding)
        {
            var entries = BuildBreakdownLines(breakdown);
            for (int i = 0; i < entries.Count; i++)
            {
                var (source, val, tone) = entries[i];

                var subGo = CreateRectObj($"Breakdown_{i}", parent);
                var subLe = subGo.AddComponent<LayoutElement>();
                subLe.minWidth = 0f;
                var subHlg = subGo.AddComponent<HorizontalLayoutGroup>();
                subHlg.padding = new RectOffset(leftPadding, 4, 1, 1);
                subHlg.spacing = 6f;
                subHlg.childAlignment = TextAnchor.MiddleLeft;
                subHlg.childControlWidth = true;
                subHlg.childControlHeight = true;
                subHlg.childForceExpandWidth = false;
                subHlg.childForceExpandHeight = false;

                var subLblGo = CreateRectObj("Source", subGo.transform);
                var subLblLe = subLblGo.AddComponent<LayoutElement>();
                subLblLe.minWidth = 0f;
                subLblLe.flexibleWidth = 1f;
                var subLblTmp = AddTmp(subLblGo, font, theme.FontCaption, ToUnityColor(theme.TextMuted), TextAlignmentOptions.MidlineLeft);
                subLblTmp.text = source;
                EnableAutoScaleDown(subLblTmp, 8f);

                if (!string.IsNullOrEmpty(val))
                {
                    var subValGo = CreateRectObj("Value", subGo.transform);
                    var subValLe = subValGo.AddComponent<LayoutElement>();
                    subValLe.minWidth = 0f;
                    Color subColor = ResolveBreakdownToneColor(tone, theme);
                    var subValTmp = AddTmp(subValGo, font, theme.FontCaption, subColor, TextAlignmentOptions.MidlineRight);
                    subValTmp.text = val;
                    subValTmp.textWrappingMode = TextWrappingModes.NoWrap;
                    EnableAutoScaleDown(subValTmp, 8f);
                }
            }
        }

        private static List<(string Source, string Value, string Tone)> BuildBreakdownLines(StatBreakdown breakdown)
        {
            var list = new List<(string, string, string)>();
            if (breakdown.Entries.Count > 0)
            {
                for (int i = 0; i < breakdown.Entries.Count; i++)
                {
                    StatBreakdownEntry e = breakdown.Entries[i];
                    list.Add((e.Source, e.Value, e.ToneKey));
                }
            }
            else
            {
                for (int i = 0; i < breakdown.Sources.Count; i++)
                {
                    list.Add((breakdown.Sources[i], string.Empty, "flat"));
                }
            }
            return list;
        }

        private RectTransform RenderProgressBar(
            ProgressBarNode node,
            Transform parent,
            IHubTheme theme,
            TMP_FontAsset? font,
            HubViewContext? ctx = null)
        {
            var go = CreateRectObj(string.IsNullOrEmpty(node.Id) ? $"Bar_{node.Label}" : node.Id, parent);
            var vlg = go.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 3f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            bool hasBreakdown = node.Breakdown != null && (node.Breakdown.Entries.Count > 0 || node.Breakdown.Sources.Count > 0);
            bool isClickable = hasBreakdown && !string.IsNullOrEmpty(node.Id) && ctx != null;

            if (!string.IsNullOrWhiteSpace(node.Label) || !string.IsNullOrWhiteSpace(node.ValueText))
            {
                var topRow = CreateRectObj("Labels", go.transform);
                var hlg = topRow.AddComponent<HorizontalLayoutGroup>();
                hlg.spacing = 4f;
                hlg.childAlignment = TextAnchor.MiddleLeft;
                hlg.childControlWidth = true;
                hlg.childControlHeight = true;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;

                if (isClickable)
                {
                    var hitImg = topRow.AddComponent<Image>();
                    hitImg.sprite = HubSpriteAtlas.WhitePixel;
                    hitImg.color = Color.clear;

                    var btn = topRow.AddComponent<Button>();
                    btn.targetGraphic = hitImg;
                    string capturedId = node.Id;
                    btn.onClick.AddListener(() => ctx!.ToggleExpanded(capturedId));

                    var chevGo = CreateRectObj("Chevron", topRow.transform);
                    var chevLe = chevGo.AddComponent<LayoutElement>();
                    chevLe.minWidth = 10f;
                    chevLe.preferredWidth = 10f;
                    chevLe.minHeight = 10f;
                    chevLe.preferredHeight = 10f;
                    var chevImg = chevGo.AddComponent<Image>();
                    chevImg.sprite = node.IsExpanded ? HubSpriteAtlas.ChevronDown : HubSpriteAtlas.ChevronRight;
                    chevImg.color = ToUnityColor(theme.Accent);
                    chevImg.preserveAspect = true;
                    chevImg.raycastTarget = false;
                }

                var lblGo = CreateRectObj("Label", topRow.transform);
                var lblLe = lblGo.AddComponent<LayoutElement>();
                lblLe.minWidth = 0f;
                lblLe.flexibleWidth = 1f;
                Color lblColor = isClickable ? ToUnityColor(theme.Accent) : ToUnityColor(theme.TextPrimary);
                var lblTmp = AddTmp(lblGo, font, theme.FontCaption, lblColor, TextAlignmentOptions.MidlineLeft);
                lblTmp.text = node.Label ?? string.Empty;
                EnableAutoScaleDown(lblTmp, 8f);

                var valGo = CreateRectObj("ValueText", topRow.transform);
                var valLe = valGo.AddComponent<LayoutElement>();
                valLe.minWidth = 0f;
                var valTmp = AddTmp(valGo, font, theme.FontCaption, ToUnityColor(theme.TextMuted), TextAlignmentOptions.MidlineRight);
                valTmp.text = node.ValueText ?? $"{node.Value:F0}/{node.Max:F0}";
                valTmp.textWrappingMode = TextWrappingModes.NoWrap;
                EnableAutoScaleDown(valTmp, 8f);
            }

            if (node.IsExpanded && hasBreakdown && node.Breakdown != null)
            {
                var boxGo = CreateRectObj("BreakdownBox", go.transform);
                var boxLe = boxGo.AddComponent<LayoutElement>();
                boxLe.minWidth = 0f;
                var boxBg = boxGo.AddComponent<Image>();
                ApplySurfaceSprite(boxBg, theme, HubSpriteAtlas.BarTrack, theme.ProgressTrack);
                boxBg.raycastTarget = false;

                var boxVlg = boxGo.AddComponent<VerticalLayoutGroup>();
                boxVlg.padding = new RectOffset(6, 6, 4, 4);
                boxVlg.spacing = 1f;
                boxVlg.childControlWidth = true;
                boxVlg.childControlHeight = true;
                boxVlg.childForceExpandWidth = true;
                boxVlg.childForceExpandHeight = false;

                RenderBreakdownEntries(boxGo.transform, node.Breakdown, theme, font, leftPadding: 4);
            }

            var trackGo = CreateRectObj("Track", go.transform);
            var trackLe = trackGo.AddComponent<LayoutElement>();
            trackLe.minHeight = theme.ProgressBarHeight;
            trackLe.preferredHeight = theme.ProgressBarHeight;

            var trackImg = trackGo.AddComponent<Image>();
            ApplySurfaceSprite(trackImg, theme, HubSpriteAtlas.BarTrack, theme.ProgressTrack);

            float ratio = node.Max > 0.0001f ? Mathf.Clamp01(node.Value / node.Max) : 0f;
            if (ratio > 0.001f)
            {
                var fillGo = CreateRectObj("Fill", trackGo.transform);
                var fillRt = fillGo.GetComponent<RectTransform>();
                fillRt.anchorMin = Vector2.zero;
                fillRt.anchorMax = new Vector2(ratio, 1f);
                fillRt.offsetMin = new Vector2(1f, 1f);
                fillRt.offsetMax = new Vector2(-1f, -1f);

                var fillImg = fillGo.AddComponent<Image>();
                Sprite? fillSprite = theme.UseNineSliceSprites ? HubSpriteAtlas.BarFill : null;
                fillImg.sprite = fillSprite ?? HubSpriteAtlas.WhitePixel;
                fillImg.type = fillSprite != null ? Image.Type.Sliced : Image.Type.Simple;
                fillImg.color = ResolveBarToneColor(node.ToneKey, theme);
                fillImg.raycastTarget = false;
            }

            return go.GetComponent<RectTransform>();
        }

        private RectTransform RenderBadge(
            BadgeNode node,
            Transform parent,
            IHubTheme theme,
            TMP_FontAsset? font)
        {
            var go = CreateRectObj("Badge", parent);
            var le = go.AddComponent<LayoutElement>();
            le.minHeight = theme.BadgeHeight;
            le.preferredHeight = theme.BadgeHeight;

            (Color pillCol, Color textCol) = ResolveBadgePalette(node.ToneKey);

            var img = go.AddComponent<Image>();
            if (theme.UseNineSliceSprites && HubSpriteAtlas.BadgeBg != null)
            {
                img.sprite = HubSpriteAtlas.BadgeBg;
                img.type = Image.Type.Sliced;
            }
            else
            {
                img.sprite = HubSpriteAtlas.WhitePixel;
                img.type = Image.Type.Simple;
            }
            img.color = pillCol;
            img.raycastTarget = false;

            var txtGo = CreateRectObj("Text", go.transform);
            StretchToFill(txtGo.GetComponent<RectTransform>(), 8f, 2f, 8f, 2f);
            var tmp = AddTmp(txtGo, font, theme.FontCaption, textCol, TextAlignmentOptions.Center);
            tmp.text = $"<b>{node.Text}</b>";
            tmp.textWrappingMode = TextWrappingModes.NoWrap;

            float width = Mathf.Max(36f, node.Text.Length * 7.5f + 18f);
            le.minWidth = width;
            le.preferredWidth = width;

            return go.GetComponent<RectTransform>();
        }

        private static (Color Pill, Color Text) ResolveBadgePalette(string? toneKey)
        {
            string key = string.IsNullOrWhiteSpace(toneKey) ? string.Empty : toneKey!.Trim().ToLowerInvariant();
            return key switch
            {
                "gold" or "accent" or "info" or "alert" => (
                    ToUnityColor(HubColor.FromHex("#6E4716").WithAlpha(250)),
                    ToUnityColor(HubColor.FromHex("#F7E3B5"))),
                "positive" => (
                    ToUnityColor(HubColor.FromHex("#1F3B24").WithAlpha(245)),
                    ToUnityColor(HubColor.FromHex("#98D19B"))),
                "negative" => (
                    ToUnityColor(HubColor.FromHex("#451D1B").WithAlpha(245)),
                    ToUnityColor(HubColor.FromHex("#E58C86"))),
                "muted" => (
                    ToUnityColor(HubColor.FromHex("#1C130D").WithAlpha(235)),
                    ToUnityColor(HubColor.FromHex("#9A8870"))),
                _ => (
                    ToUnityColor(HubColor.FromHex("#2A1C12").WithAlpha(245)),
                    ToUnityColor(HubColor.FromHex("#E8D9BE")))
            };
        }

        private RectTransform RenderPortalTile(
            PortalTileNode node,
            Transform parent,
            IHubTheme theme,
            TMP_FontAsset? font,
            Action<string>? onPortalClicked)
        {
            var tileGo = CreateRectObj($"Portal_{node.Id}", parent);
            var bg = tileGo.AddComponent<Image>();
            Sprite? sprite = node.IsSelected ? HubSpriteAtlas.CardSelected : HubSpriteAtlas.CardBg;
            ApplySurfaceSprite(bg, theme, sprite, node.IsSelected ? theme.SelectedCardBg : theme.CardBg);

            var btn = tileGo.AddComponent<Button>();
            btn.targetGraphic = bg;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.14f, 1.08f, 0.96f, 1f);
            colors.pressedColor = new Color(0.84f, 0.80f, 0.76f, 1f);
            colors.selectedColor = Color.white;
            btn.colors = colors;

            string capturedId = node.Id;
            btn.onClick.AddListener(() => onPortalClicked?.Invoke(capturedId));

            int pad = Mathf.Max(12, Mathf.RoundToInt(theme.CardPadding));
            var vlg = tileGo.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(pad, pad, pad, pad);
            vlg.spacing = 4f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // Icon
            Sprite? icon = HubSpriteAtlas.GetIcon(node.IconKey);
            var iconWrap = CreateRectObj("IconWrap", tileGo.transform);
            var iconWrapLe = iconWrap.AddComponent<LayoutElement>();
            iconWrapLe.minHeight = 68f;
            iconWrapLe.preferredHeight = 68f;

            if (icon != null)
            {
                var iconGo = CreateRectObj("Icon", iconWrap.transform);
                var iconRt = iconGo.GetComponent<RectTransform>();
                iconRt.anchorMin = new Vector2(0.5f, 0.5f);
                iconRt.anchorMax = new Vector2(0.5f, 0.5f);
                iconRt.sizeDelta = new Vector2(68f, 68f);
                var iconImg = iconGo.AddComponent<Image>();
                iconImg.sprite = icon;
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;
            }
            else
            {
                var fallbackTmp = AddTmp(iconWrap, font, 36f, ToUnityColor(theme.Accent), TextAlignmentOptions.Center);
                fallbackTmp.text = string.IsNullOrEmpty(node.Title) ? "?" : $"<b>{char.ToUpperInvariant(node.Title[0])}</b>";
            }

            // Title
            var titleGo = CreateRectObj("Title", tileGo.transform);
            var titleTmp = AddTmp(titleGo, font, theme.FontHeading, ToUnityColor(theme.Accent), TextAlignmentOptions.Center);
            titleTmp.text = $"<b>{node.Title.ToUpperInvariant()}</b>";
            titleTmp.textWrappingMode = TextWrappingModes.NoWrap;

            // Description / status line (no "Open ->" button)
            if (!string.IsNullOrWhiteSpace(node.Description))
            {
                var descGo = CreateRectObj("Description", tileGo.transform);
                var descTmp = AddTmp(descGo, font, theme.FontBody, ToUnityColor(theme.TextMuted), TextAlignmentOptions.Center);
                descTmp.text = node.Description;
            }

            // Optional alert badge anchored in top-right overlay so it never shifts medallion/title/status
            if (!string.IsNullOrWhiteSpace(node.AlertBadge))
            {
                var badgeWrap = CreateRectObj("AlertOverlay", tileGo.transform);
                var badgeLe = badgeWrap.AddComponent<LayoutElement>();
                badgeLe.ignoreLayout = true;

                var badgeRt = badgeWrap.GetComponent<RectTransform>();
                badgeRt.anchorMin = new Vector2(1f, 1f);
                badgeRt.anchorMax = new Vector2(1f, 1f);
                badgeRt.pivot = new Vector2(1f, 1f);
                badgeRt.anchoredPosition = new Vector2(-pad, -pad);

                var badgeHlg = badgeWrap.AddComponent<HorizontalLayoutGroup>();
                badgeHlg.childAlignment = TextAnchor.MiddleRight;
                badgeHlg.childControlWidth = true;
                badgeHlg.childControlHeight = true;
                badgeHlg.childForceExpandWidth = false;
                badgeHlg.childForceExpandHeight = false;

                var badgeCsf = badgeWrap.AddComponent<ContentSizeFitter>();
                badgeCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                badgeCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

                RenderBadge(new BadgeNode(node.AlertBadge!, "alert"), badgeWrap.transform, theme, font);
            }

            return tileGo.GetComponent<RectTransform>();
        }

        private RectTransform RenderSelectableCard(
            SelectableCardNode node,
            Transform parent,
            IHubTheme theme,
            TMP_FontAsset? font,
            HubViewContext? ctx,
            Action<string>? onPortalClicked,
            Action<string>? onButtonClicked)
        {
            var cardGo = CreateRectObj(string.IsNullOrEmpty(node.Id) ? $"SelCard_{node.Title}" : node.Id, parent);
            var cardLe = cardGo.AddComponent<LayoutElement>();
            cardLe.minWidth = 0f;
            if (node.MinHeight.HasValue)
            {
                cardLe.minHeight = node.MinHeight.Value;
            }

            var bg = cardGo.AddComponent<Image>();
            ApplySurfaceSprite(bg, theme,
                node.IsSelected ? HubSpriteAtlas.CardSelected : HubSpriteAtlas.CardBg,
                node.IsSelected ? theme.SelectedCardBg : theme.CardBg);

            if (node.IsDimmed)
            {
                var cg = cardGo.AddComponent<CanvasGroup>();
                cg.alpha = 0.55f;
            }

            if (node.OnClick != null)
            {
                var btn = cardGo.AddComponent<Button>();
                btn.targetGraphic = bg;
                Action capturedClick = node.OnClick;
                btn.onClick.AddListener(() => capturedClick());
            }

            int pad = Mathf.RoundToInt(theme.CardPadding);
            var vlg = cardGo.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(pad, pad, Mathf.Max(6, pad - 2), Mathf.Max(6, pad - 2));
            vlg.spacing = 4f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var csf = cardGo.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var headerRow = CreateRectObj("HeaderRow", cardGo.transform);
            var hlg = headerRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            Sprite? icon = HubSpriteAtlas.GetIcon(node.IconKey);
            if (icon != null)
            {
                var iconGo = CreateRectObj("Icon", headerRow.transform);
                var iconLe = iconGo.AddComponent<LayoutElement>();
                iconLe.minWidth = 22f;
                iconLe.preferredWidth = 22f;
                iconLe.minHeight = 22f;
                iconLe.preferredHeight = 22f;
                var iconImg = iconGo.AddComponent<Image>();
                iconImg.sprite = icon;
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;
            }

            var titleGo = CreateRectObj("Title", headerRow.transform);
            var titleLe = titleGo.AddComponent<LayoutElement>();
            titleLe.minWidth = 0f;
            titleLe.flexibleWidth = 1f;
            Color titleColor = node.IsSelected ? ToUnityColor(theme.Accent) : ToUnityColor(theme.TextPrimary);
            var titleTmp = AddTmp(titleGo, font, theme.FontBody, titleColor, TextAlignmentOptions.MidlineLeft);
            titleTmp.text = $"<b>{node.Title}</b>";
            titleTmp.textWrappingMode = TextWrappingModes.NoWrap;
            EnableAutoScaleDown(titleTmp, 9f);

            if (!string.IsNullOrWhiteSpace(node.AlertBadge))
            {
                string badgeTone = node.IsSelected ? "accent" : "muted";
                RenderBadge(new BadgeNode(node.AlertBadge!, badgeTone), headerRow.transform, theme, font);
            }

            if (!string.IsNullOrWhiteSpace(node.Subtitle))
            {
                var subGo = CreateRectObj("Subtitle", cardGo.transform);
                var subLe = subGo.AddComponent<LayoutElement>();
                subLe.minWidth = 0f;
                var subTmp = AddTmp(subGo, font, theme.FontCaption, ToUnityColor(theme.TextMuted), TextAlignmentOptions.MidlineLeft);
                subTmp.text = node.Subtitle;
            }

            if (!string.IsNullOrWhiteSpace(node.StatusLine))
            {
                var stGo = CreateRectObj("StatusLine", cardGo.transform);
                var stLe = stGo.AddComponent<LayoutElement>();
                stLe.minWidth = 0f;
                var stTmp = AddTmp(stGo, font, theme.FontCaption, ToUnityColor(theme.TextMuted), TextAlignmentOptions.MidlineLeft);
                stTmp.text = node.StatusLine;
            }

            bool prevReserve = _reserveChevronGutter;
            _reserveChevronGutter = HasAnyExpandableStatRow(node.Children);
            try
            {
                for (int i = 0; i < node.Children.Count; i++)
                {
                    if (node.Children[i].Visible)
                    {
                        RenderNode(node.Children[i], cardGo.transform, theme, font, ctx, onPortalClicked, onButtonClicked);
                    }
                }
            }
            finally
            {
                _reserveChevronGutter = prevReserve;
            }

            return cardGo.GetComponent<RectTransform>();
        }

        private static bool HasStatBreakdown(StatRowNode node)
            => node.Breakdown != null && (node.Breakdown.Entries.Count > 0 || node.Breakdown.Sources.Count > 0);

        private static bool HasAnyExpandableStatRow(IReadOnlyList<HubNode> children)
        {
            for (int i = 0; i < children.Count; i++)
            {
                if (children[i] is StatRowNode sr && sr.Visible && HasStatBreakdown(sr))
                {
                    return true;
                }
            }
            return false;
        }

        private RectTransform RenderHeroHeader(
            HeroHeaderNode node,
            Transform parent,
            IHubTheme theme,
            TMP_FontAsset? font)
        {
            var cardGo = CreateRectObj(string.IsNullOrEmpty(node.Id) ? "HeroHeader" : node.Id, parent);
            var cardLe = cardGo.AddComponent<LayoutElement>();
            cardLe.minWidth = 0f;

            var bg = cardGo.AddComponent<Image>();
            ApplySurfaceSprite(bg, theme, HubSpriteAtlas.CardBg, theme.CardBg);

            int pad = Mathf.RoundToInt(theme.CardPadding);
            var vlg = cardGo.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(pad, pad, pad, pad);
            vlg.spacing = theme.SmallGap;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var csf = cardGo.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var topRow = CreateRectObj("TopRow", cardGo.transform);
            var topHlg = topRow.AddComponent<HorizontalLayoutGroup>();
            topHlg.spacing = 10f;
            topHlg.childAlignment = TextAnchor.MiddleLeft;
            topHlg.childControlWidth = true;
            topHlg.childControlHeight = true;
            topHlg.childForceExpandWidth = false;
            topHlg.childForceExpandHeight = false;

            Sprite? icon = HubSpriteAtlas.GetIcon(node.IconKey);
            if (icon != null)
            {
                var iconGo = CreateRectObj("Icon", topRow.transform);
                var iconLe = iconGo.AddComponent<LayoutElement>();
                iconLe.minWidth = 40f;
                iconLe.preferredWidth = 40f;
                iconLe.minHeight = 40f;
                iconLe.preferredHeight = 40f;
                var iconImg = iconGo.AddComponent<Image>();
                iconImg.sprite = icon;
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;
            }

            var textCol = CreateRectObj("TitleCol", topRow.transform);
            var textColLe = textCol.AddComponent<LayoutElement>();
            textColLe.minWidth = 0f;
            textColLe.flexibleWidth = 1f;
            var textVlg = textCol.AddComponent<VerticalLayoutGroup>();
            textVlg.spacing = 2f;
            textVlg.childControlWidth = true;
            textVlg.childControlHeight = true;
            textVlg.childForceExpandWidth = true;
            textVlg.childForceExpandHeight = false;

            var titleGo = CreateRectObj("Title", textCol.transform);
            var titleTmp = AddTmp(titleGo, font, theme.FontHeading, ToUnityColor(theme.Accent), TextAlignmentOptions.MidlineLeft);
            titleTmp.text = $"<b>{node.Title}</b>";

            if (!string.IsNullOrWhiteSpace(node.Subtitle))
            {
                var subGo = CreateRectObj("Subtitle", textCol.transform);
                var subTmp = AddTmp(subGo, font, theme.FontCaption, ToUnityColor(theme.TextMuted), TextAlignmentOptions.MidlineLeft);
                subTmp.text = node.Subtitle;
            }

            if (node.Progress != null)
            {
                RenderProgressBar(node.Progress, cardGo.transform, theme, font);
            }

            if (node.PassiveBadges.Count > 0)
            {
                const int perRow = 3;
                for (int i = 0; i < node.PassiveBadges.Count; i += perRow)
                {
                    var badgeRow = CreateRectObj($"PassiveRow_{i / perRow}", cardGo.transform);
                    var bHlg = badgeRow.AddComponent<HorizontalLayoutGroup>();
                    bHlg.spacing = 6f;
                    bHlg.childAlignment = TextAnchor.MiddleLeft;
                    bHlg.childControlWidth = true;
                    bHlg.childControlHeight = true;
                    bHlg.childForceExpandWidth = false;
                    bHlg.childForceExpandHeight = false;

                    int end = Mathf.Min(i + perRow, node.PassiveBadges.Count);
                    for (int j = i; j < end; j++)
                    {
                        RenderBadge(node.PassiveBadges[j], badgeRow.transform, theme, font);
                    }
                }
            }

            return cardGo.GetComponent<RectTransform>();
        }

        private RectTransform RenderButton(
            ButtonNode node,
            Transform parent,
            IHubTheme theme,
            TMP_FontAsset? font,
            Action<string>? onButtonClicked)
        {
            var go = CreateRectObj(string.IsNullOrEmpty(node.Id) ? $"Btn_{node.Label}" : node.Id, parent);
            var le = go.AddComponent<LayoutElement>();
            le.minHeight = theme.ButtonHeight;
            le.preferredHeight = theme.ButtonHeight;

            var img = go.AddComponent<Image>();
            ApplySurfaceSprite(img, theme, HubSpriteAtlas.ButtonBg, node.IsPrimary ? theme.AccentMuted : theme.ButtonBg);

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.None;
            btn.interactable = !node.IsDisabled;
            if (node.IsDisabled)
            {
                img.color = new Color(img.color.r * 0.65f, img.color.g * 0.65f, img.color.b * 0.65f, img.color.a * 0.75f);
            }
            string capturedId = node.Id;
            Action? capturedOnClick = node.OnClick;
            btn.onClick.AddListener(() =>
            {
                capturedOnClick?.Invoke();
                onButtonClicked?.Invoke(capturedId);
            });

            var txtGo = CreateRectObj("Label", go.transform);
            StretchToFill(txtGo.GetComponent<RectTransform>(), 10f, 4f, 10f, 4f);
            var tmp = AddTmp(txtGo, font, theme.FontBody, ToUnityColor(theme.TextPrimary), TextAlignmentOptions.Center);
            tmp.text = $"<b>{node.Label}</b>";

            return go.GetComponent<RectTransform>();
        }

        private RectTransform RenderText(
            TextNode node,
            Transform parent,
            IHubTheme theme,
            TMP_FontAsset? font)
        {
            var go = CreateRectObj(string.IsNullOrEmpty(node.Id) ? "Text" : node.Id, parent);

            float size = node.Style switch
            {
                TextStyle.Title => theme.FontTitle,
                TextStyle.Heading => theme.FontHeading,
                TextStyle.Subheading => theme.FontSubheading,
                TextStyle.Caption => theme.FontCaption,
                _ => theme.FontBody
            };

            Color color = node.Style == TextStyle.Muted
                ? ToUnityColor(theme.TextMuted)
                : ToUnityColor(theme.TextPrimary);

            TextAlignmentOptions align = node.Align switch
            {
                TextAlign.Center => TextAlignmentOptions.Center,
                TextAlign.Right => TextAlignmentOptions.MidlineRight,
                _ => TextAlignmentOptions.MidlineLeft
            };

            var tmp = AddTmp(go, font, size, color, align);
            tmp.text = node.Text;
            return go.GetComponent<RectTransform>();
        }

        private static void ApplySurfaceSprite(Image img, IHubTheme theme, Sprite? nineSlice, HubColor flatColor)
        {
            if (theme.UseNineSliceSprites && nineSlice != null)
            {
                img.sprite = nineSlice;
                img.type = Image.Type.Sliced;
                img.color = Color.white;
            }
            else
            {
                img.sprite = HubSpriteAtlas.WhitePixel;
                img.type = Image.Type.Simple;
                img.color = ToUnityColor(flatColor);
            }
        }

        private static Color ResolveToneColor(string? toneKey, IHubTheme theme, HubColor fallback)
        {
            if (string.IsNullOrEmpty(toneKey)) return ToUnityColor(fallback);
            return toneKey!.ToLowerInvariant() switch
            {
                "positive" => ToUnityColor(theme.PositiveText),
                "negative" => ToUnityColor(theme.NegativeText),
                "info" => ToUnityColor(theme.InfoText),
                "accent" => ToUnityColor(theme.Accent),
                "muted" => ToUnityColor(theme.TextMuted),
                _ => ToUnityColor(fallback)
            };
        }

        private static Color ResolveBreakdownToneColor(string? toneKey, IHubTheme theme)
        {
            if (string.IsNullOrEmpty(toneKey)) return ToUnityColor(theme.TextPrimary);
            return toneKey!.ToLowerInvariant() switch
            {
                "positive" => ToUnityColor(theme.PositiveText),
                "increased" => ToUnityColor(theme.InfoText),
                "multiplier" => ToUnityColor(theme.Accent),
                "negative" => ToUnityColor(theme.NegativeText),
                "muted" => ToUnityColor(theme.TextMuted),
                _ => ToUnityColor(theme.TextPrimary)
            };
        }

        private static Color ResolveBarToneColor(string? toneKey, IHubTheme theme)
        {
            if (string.IsNullOrEmpty(toneKey)) return ToUnityColor(theme.ProgressFill);
            return toneKey!.ToLowerInvariant() switch
            {
                "health" => ToUnityColor(theme.HealthBarFill),
                "stamina" => ToUnityColor(theme.StaminaBarFill),
                "eitr" => ToUnityColor(theme.EitrBarFill),
                "weight" => ToUnityColor(theme.WeightBarFill),
                _ => ToUnityColor(theme.ProgressFill)
            };
        }

        internal static TextMeshProUGUI AddTmp(
            GameObject go,
            TMP_FontAsset? font,
            float fontSize,
            Color color,
            TextAlignmentOptions alignment)
        {
            bool wasActive = go.activeSelf;
            if (wasActive) go.SetActive(false);

            var tmp = go.AddComponent<TextMeshProUGUI>();
            ConfigureText(tmp, font, fontSize, color, alignment);

            if (wasActive) go.SetActive(true);
            return tmp;
        }

        private static void ConfigureText(
            TMP_Text tmp,
            TMP_FontAsset? font,
            float fontSize,
            Color color,
            TextAlignmentOptions alignment)
        {
            if (font != null) tmp.font = font;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.richText = true;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.Normal;
        }

        private static float EstimateNodeHeight(HubNode node, IHubTheme theme, bool ignoreExpanded = false)
        {
            switch (node)
            {
                case CardNode card:
                {
                    float h = theme.CardPadding * 2f;
                    if (!string.IsNullOrWhiteSpace(card.Title)) h += 32f + theme.SmallGap;
                    for (int i = 0; i < card.Children.Count; i++)
                    {
                        if (card.Children[i].Visible)
                        {
                            h += EstimateNodeHeight(card.Children[i], theme, ignoreExpanded) + theme.SmallGap;
                        }
                    }
                    return h;
                }
                case SelectableCardNode sc:
                {
                    float h = theme.CardPadding * 2f + 24f;
                    if (!string.IsNullOrWhiteSpace(sc.Subtitle)) h += 18f;
                    if (!string.IsNullOrWhiteSpace(sc.StatusLine)) h += 18f;
                    for (int i = 0; i < sc.Children.Count; i++)
                    {
                        if (sc.Children[i].Visible)
                        {
                            h += EstimateNodeHeight(sc.Children[i], theme, ignoreExpanded) + 4f;
                        }
                    }
                    return h;
                }
                case StatRowNode sr:
                {
                    float h = theme.RowHeight;
                    if (!ignoreExpanded && sr.IsExpanded && sr.Breakdown != null)
                    {
                        int count = sr.Breakdown.Entries.Count > 0 ? sr.Breakdown.Entries.Count : sr.Breakdown.Sources.Count;
                        h += count * 16f + 4f;
                    }
                    return h;
                }
                case ProgressBarNode pb:
                {
                    float h = theme.ProgressBarHeight + 18f;
                    if (!ignoreExpanded && pb.IsExpanded && pb.Breakdown != null)
                    {
                        int count = pb.Breakdown.Entries.Count > 0 ? pb.Breakdown.Entries.Count : pb.Breakdown.Sources.Count;
                        h += count * 16f + 10f;
                    }
                    return h;
                }
                case IconGridNode ig:
                {
                    int cols = Math.Max(1, ig.Columns);
                    int rows = (ig.Items.Count + cols - 1) / cols;
                    return rows * ig.TileHeight + Math.Max(0, rows - 1) * theme.SmallGap;
                }
                case HeroHeaderNode:
                    return theme.HeroHeaderHeight;
                case BadgeNode:
                    return theme.BadgeHeight;
                case ButtonNode:
                    return theme.ButtonHeight;
                case TextNode:
                    return 22f;
                default:
                    return 36f;
            }
        }

        private static GameObject CreateRectObj(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void StretchToFill(RectTransform rt, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        private static void EnableAutoScaleDown(TMP_Text tmp, float minSize = 9f)
        {
            tmp.overflowMode = TextOverflowModes.Truncate;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMax = tmp.fontSize;
            tmp.fontSizeMin = Mathf.Min(minSize, tmp.fontSize);
        }
    }
}
