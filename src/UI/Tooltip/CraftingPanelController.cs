#nullable enable
using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VikingLib.UI.Hub;
using VikingLib.UI.Hub.Rendering;
using VikingLib.UI.Tooltip.Model;

namespace VikingLib.UI.Tooltip
{
    /// <summary>
    /// Transforms Valheim's <see cref="InventoryGui.m_crafting"/> panel into the 2-column
    /// Wood &amp; Bronze Crafting UI: left Forge/Workbench recipe list, right full-height
    /// unscrolled item dossier (rendered via <see cref="UnityTooltipRenderer"/> in frameless
    /// embed mode), and a full-width flat dark-walnut bottom crafting tray holding the 4
    /// native requirement slots, station level, variant switcher, Craft button, and weight.
    /// </summary>
    internal static class CraftingPanelController
    {
        private const float WindowWidth = 880f;
        private const float WindowHeight = 710f;
        private const float FrameBottomHeight = 114f;
        private const float LeftColLeft = 54f;
        private const float LeftColWidth = 282f;
        private const float RightColLeft = 356f;
        private const float RightColRightPad = 54f;
        private const float TopInset = 70f;

        private static readonly Color ColChampagneGold = new(0.965f, 0.871f, 0.600f, 1f);
        private static readonly Color ColLuminousIvory = new Color32(0xFA, 0xF2, 0xE1, 0xFF);
        private static readonly Color ColButtonFill = new(0.28f, 0.20f, 0.12f, 0.96f);

        private sealed class State
        {
            public bool Initialized;
            public GameObject? TabsRow;
            public RectTransform? StationRowRect;
            public RectTransform? RecipeScrollRect;
            public RectTransform? RecipeScrollbarRect;
            public bool? LastShowTabs;
            public RectTransform? DossierViewport;
            public RectTransform? DossierContent;
            public ScrollRect? DossierScroll;
            public TMP_Text? WeightText;
            public GameObject? WeightGroup;

            public Recipe? LastRecipe;
            public ItemDrop.ItemData? LastUpgradeItem;
            public int LastQuality;
            public int LastAmount;
            public int LastVariant;
            public bool LastExtended;
        }

        private static readonly ConditionalWeakTable<InventoryGui, State> _states = new();

        public static void UpdateCraftingPanel(
            InventoryGui gui,
            UnityTooltipRenderer renderer,
            Player? player,
            Recipe? recipe,
            ItemDrop.ItemData? upgradeItem,
            int targetQuality,
            int craftAmount,
            int variant,
            bool isExtended)
        {
            if (gui == null || gui.m_crafting == null || gui.m_recipeDecription == null) return;

            if (!_states.TryGetValue(gui, out var state))
            {
                state = new State();
                _states.Add(gui, state);
            }

            if (!state.Initialized)
            {
                InitializeLayout(gui, state);
                state.Initialized = true;
            }

            SyncTabsRowVisibility(gui, state);

            if (recipe == null || recipe.m_item == null || recipe.m_item.m_itemData == null)
            {
                if (state.DossierContent != null && state.DossierContent.childCount > 0)
                {
                    ClearChildren(state.DossierContent);
                }
                if (state.WeightGroup != null) state.WeightGroup.SetActive(false);
                state.LastRecipe = null;
                return;
            }

            // Always hide redundant vanilla icon, name, and text description
            gui.m_recipeDecription.enabled = false;
            if (gui.m_recipeIcon != null) gui.m_recipeIcon.enabled = false;
            if (gui.m_recipeName != null) gui.m_recipeName.enabled = false;
            if (gui.m_qualityPanel != null) gui.m_qualityPanel.gameObject.SetActive(false);

            // Zero per-frame allocations: only rebuild dossier when selection/quality/amount/variant changes
            if (state.DossierContent != null &&
                state.LastRecipe == recipe &&
                ReferenceEquals(state.LastUpgradeItem, upgradeItem) &&
                state.LastQuality == targetQuality &&
                state.LastAmount == craftAmount &&
                state.LastVariant == variant &&
                state.LastExtended == isExtended &&
                state.DossierContent.childCount > 0)
            {
                return;
            }

            state.LastRecipe = recipe;
            state.LastUpgradeItem = upgradeItem;
            state.LastQuality = targetQuality;
            state.LastAmount = craftAmount;
            state.LastVariant = variant;
            state.LastExtended = isExtended;

            if (state.DossierContent == null || state.DossierViewport == null || state.DossierScroll == null)
            {
                return;
            }

            ClearChildren(state.DossierContent);

            ItemDrop.ItemData sourceItem = upgradeItem ?? recipe.m_item.m_itemData;
            ItemDrop.ItemData previewItem = sourceItem.Clone();
            previewItem.m_quality = Mathf.Max(1, targetQuality);
            if (previewItem.m_shared != null && previewItem.m_shared.m_useDurability)
            {
                previewItem.m_durability = previewItem.GetMaxDurability();
            }

            int? stackOverride = craftAmount > 1 ? craftAmount : (int?)null;
            TooltipDocument? doc = TooltipDocumentPipeline.BuildDocument(
                previewItem,
                player ?? Player.m_localPlayer,
                isExtended,
                stackOverride: stackOverride,
                qualityOverride: targetQuality);
            if (doc == null) return;

            if (recipe.m_requireOnlyOneIngredient && Localization.instance != null)
            {
                doc.AddCallout(
                    title: "Crafting",
                    body: Localization.instance.Localize("$inventory_onlyoneingredient"),
                    tag: null,
                    tone: TooltipTone.Warning,
                    visibility: TooltipVisibility.Always,
                    order: 95);
            }

            Sprite? itemSprite = null;
            var icons = recipe.m_item.m_itemData.m_shared?.m_icons;
            if (icons != null && icons.Length > 0)
            {
                int safeIdx = Mathf.Clamp(variant, 0, icons.Length - 1);
                itemSprite = icons[safeIdx];
            }
            itemSprite ??= previewItem.GetIcon();

            // Reclaim top 20px when m_itemCraftType banner is empty/hidden (Craft tab)
            bool showCraftType = gui.m_itemCraftType != null &&
                                 gui.m_itemCraftType.gameObject.activeInHierarchy &&
                                 !string.IsNullOrWhiteSpace(gui.m_itemCraftType.text);
            state.DossierViewport.offsetMax = new Vector2(0f, showCraftType ? -22f : 0f);

            float availW = state.DossierViewport.rect.width;
            if (availW < 200f) availW = WindowWidth - RightColLeft - RightColRightPad;
            float availH = state.DossierViewport.rect.height;
            if (availH < 200f) availH = WindowHeight - TopInset - (FrameBottomHeight + 6f) - (showCraftType ? 22f : 0f);

            RectTransform panelRect = renderer.Render(
                doc,
                itemSprite,
                state.DossierContent,
                isExtended,
                TooltipLayoutMetrics.PanelWidth,
                embedFrameless: true);

            panelRect.anchorMin = new Vector2(0f, 1f);
            panelRect.anchorMax = new Vector2(0f, 1f);
            panelRect.pivot = new Vector2(0f, 1f);
            panelRect.localScale = Vector3.one;

            LayoutRebuilder.ForceRebuildLayoutImmediate(panelRect);

            float naturalH = panelRect.rect.height;
            float scaleByW = availW / TooltipLayoutMetrics.PanelWidth;
            float scaleByH = naturalH > 1f ? (availH / naturalH) : 1f;
            float scale = Mathf.Clamp(Mathf.Min(scaleByW, scaleByH), 0.78f, 0.96f);

            float scaledW = TooltipLayoutMetrics.PanelWidth * scale;
            float scaledH = naturalH * scale;
            float xOffset = Mathf.Max(0f, (availW - scaledW) * 0.5f);

            panelRect.localScale = new Vector3(scale, scale, 1f);
            panelRect.anchoredPosition = new Vector2(xOffset, 0f);

            state.DossierContent.sizeDelta = new Vector2(availW, scaledH);
            state.DossierScroll.verticalNormalizedPosition = 1f;

            // Update bottom-right weight readout beside the Craft button
            if (state.WeightGroup != null && state.WeightText != null)
            {
                float totalW = previewItem.GetWeight(craftAmount);
                float unitW = previewItem.GetWeight(1);
                string wText = craftAmount > 1
                    ? string.Format(CultureInfo.InvariantCulture, "{0:0.#} ({1:0.#})", totalW, unitW)
                    : string.Format(CultureInfo.InvariantCulture, "{0:0.#}", totalW);
                state.WeightText.text = wText;
                state.WeightGroup.SetActive(true);
            }
        }

        private static void InitializeLayout(InventoryGui gui, State state)
        {
            HubSpriteAtlas.EnsureInitialized();
            RectTransform craftingRect = gui.m_crafting;

            // Expand crafting window cleanly to accommodate 2-column layout without scrolling
            craftingRect.sizeDelta = new Vector2(WindowWidth, WindowHeight);
            Utils.ClampUIToScreen(craftingRect);

            // Hide vanilla gray background frames on m_crafting and its immediate decorative containers
            DisableBackgroundImages(craftingRect);

            // Layer 0: Split aspect-true dark walnut wood panels (left recipe list + right item dossier)
            // meeting cleanly behind the vertical bronze mullion so the wood grain has zero horizontal stretch.
            float dividerX = LeftColLeft + LeftColWidth + 10f;
            int frameSiblingIdx = 0;
            if (TooltipSpriteAtlas.WoodSlab != null)
            {
                Texture2D woodTex = TooltipSpriteAtlas.WoodSlab.texture;

                GameObject leftWoodGo = new("VikingCraftWoodSlabLeft", typeof(RectTransform), typeof(RawImage));
                leftWoodGo.transform.SetParent(craftingRect, false);
                leftWoodGo.transform.SetSiblingIndex(frameSiblingIdx++);
                var lwRect = (RectTransform)leftWoodGo.transform;
                lwRect.anchorMin = new Vector2(0f, 0f);
                lwRect.anchorMax = new Vector2(0f, 1f);
                lwRect.offsetMin = new Vector2(24f, FrameBottomHeight - 6f);
                lwRect.offsetMax = new Vector2(dividerX, -24f);
                var lwRaw = leftWoodGo.GetComponent<RawImage>();
                lwRaw.raycastTarget = false;
                lwRaw.texture = woodTex;
                lwRaw.color = Color.white;
                // Left panel is ~324px wide vs 516px native wood slab -> 0.63 horizontal crop (zero stretch)
                lwRaw.uvRect = new Rect(0.18f, 0.24f, 0.63f, 0.72f);

                GameObject rightWoodGo = new("VikingCraftWoodSlabRight", typeof(RectTransform), typeof(RawImage));
                rightWoodGo.transform.SetParent(craftingRect, false);
                rightWoodGo.transform.SetSiblingIndex(frameSiblingIdx++);
                var rwRect = (RectTransform)rightWoodGo.transform;
                rwRect.anchorMin = new Vector2(0f, 0f);
                rwRect.anchorMax = new Vector2(1f, 1f);
                rwRect.offsetMin = new Vector2(dividerX, FrameBottomHeight - 6f);
                rwRect.offsetMax = new Vector2(-24f, -24f);
                var rwRaw = rightWoodGo.GetComponent<RawImage>();
                rwRaw.raycastTarget = false;
                rwRaw.texture = woodTex;
                rwRaw.color = Color.white;
                // Right panel is ~536px wide vs 516px native wood slab -> 1.0 horizontal crop (1:1 aspect)
                rwRaw.uvRect = new Rect(0f, 0.26f, 1f, 0.72f);
            }

            // Layer 1: Native 880x710 landscape hollow Wood & Bronze crafting frame (zero 9-slice stretching)
            GameObject frameGo = new("VikingCraftHollowFrame", typeof(RectTransform), typeof(Image));
            frameGo.transform.SetParent(craftingRect, false);
            frameGo.transform.SetSiblingIndex(frameSiblingIdx);
            var frameRect = (RectTransform)frameGo.transform;
            frameRect.anchorMin = Vector2.zero;
            frameRect.anchorMax = Vector2.one;
            frameRect.offsetMin = Vector2.zero;
            frameRect.offsetMax = Vector2.zero;
            var frameImg = frameGo.GetComponent<Image>();
            frameImg.raycastTarget = false;
            if (TooltipSpriteAtlas.CraftingFrameHollow != null)
            {
                frameImg.sprite = TooltipSpriteAtlas.CraftingFrameHollow;
                frameImg.type = Image.Type.Simple;
                frameImg.preserveAspect = false;
                frameImg.color = Color.white;
            }
            else if (TooltipSpriteAtlas.FrameHollow != null)
            {
                frameImg.sprite = TooltipSpriteAtlas.FrameHollow;
                frameImg.type = Image.Type.Sliced;
                frameImg.color = Color.white;
                Canvas? canvas = craftingRect.GetComponentInParent<Canvas>();
                float refPpu = canvas != null && canvas.referencePixelsPerUnit > 0f ? canvas.referencePixelsPerUnit : 100f;
                float spritePpu = TooltipSpriteAtlas.FrameHollow.pixelsPerUnit > 0f ? TooltipSpriteAtlas.FrameHollow.pixelsPerUnit : 100f;
                frameImg.pixelsPerUnitMultiplier = (154f * refPpu) / (spritePpu * FrameBottomHeight);
            }

            // Vertical sculpted bronze mullion divider between left recipe column and right item dossier
            GameObject vDivGo = new("VikingCraftColumnDivider", typeof(RectTransform), typeof(Image));
            vDivGo.transform.SetParent(craftingRect, false);
            var vDivRect = (RectTransform)vDivGo.transform;
            vDivRect.anchorMin = new Vector2(0f, 0f);
            vDivRect.anchorMax = new Vector2(0f, 1f);
            vDivRect.pivot = new Vector2(0.5f, 0.5f);
            vDivRect.offsetMin = new Vector2(LeftColLeft + LeftColWidth + 9f, FrameBottomHeight + 6f);
            vDivRect.offsetMax = new Vector2(LeftColLeft + LeftColWidth + 11f, -TopInset);
            var vDivImg = vDivGo.GetComponent<Image>();
            vDivImg.raycastTarget = false;
            vDivImg.color = new Color(0.48f, 0.35f, 0.20f, 0.65f);

            // ---------------- LEFT COLUMN: Tabs, Station Header, Recipe List ----------------
            GameObject leftColGo = new("VikingCraftLeftCol", typeof(RectTransform));
            leftColGo.transform.SetParent(craftingRect, false);
            var leftRect = (RectTransform)leftColGo.transform;
            leftRect.anchorMin = new Vector2(0f, 0f);
            leftRect.anchorMax = new Vector2(0f, 1f);
            leftRect.offsetMin = new Vector2(LeftColLeft, FrameBottomHeight + 8f);
            leftRect.offsetMax = new Vector2(LeftColLeft + LeftColWidth, -TopInset);

            // Top Tabs Row (Craft | Upgrade)
            GameObject tabsRow = CreateStretchBar("VikingCraftTabsRow", leftRect, topOffset: 0f, height: 38f);
            var tabsHlg = tabsRow.AddComponent<HorizontalLayoutGroup>();
            tabsHlg.spacing = 8f;
            tabsHlg.childControlWidth = true;
            tabsHlg.childControlHeight = true;
            tabsHlg.childForceExpandWidth = true;
            tabsHlg.childForceExpandHeight = true;

            ReparentAndStyleButton(gui.m_tabCraft, tabsRow.transform);
            ReparentAndStyleButton(gui.m_tabUpgrade, tabsRow.transform);
            state.TabsRow = tabsRow;

            // Station Header Bar (Icon + Forge/Workbench + Lvl + Repair)
            GameObject stationRow = CreateStretchBar("VikingCraftStationRow", leftRect, topOffset: 44f, height: 42f);
            state.StationRowRect = (RectTransform)stationRow.transform;
            var stHlg = stationRow.AddComponent<HorizontalLayoutGroup>();
            stHlg.spacing = 8f;
            stHlg.padding = new RectOffset(4, 4, 2, 2);
            stHlg.childAlignment = TextAnchor.MiddleLeft;
            stHlg.childControlWidth = true;
            stHlg.childControlHeight = true;
            stHlg.childForceExpandWidth = false;
            stHlg.childForceExpandHeight = false;

            if (gui.m_craftingStationIcon != null)
            {
                gui.m_craftingStationIcon.transform.SetParent(stationRow.transform, false);
                var le = GetOrAdd<LayoutElement>(gui.m_craftingStationIcon.gameObject);
                le.preferredWidth = 32f;
                le.preferredHeight = 32f;
                le.minWidth = 32f;
                le.minHeight = 32f;
            }
            if (gui.m_craftingStationName != null)
            {
                gui.m_craftingStationName.transform.SetParent(stationRow.transform, false);
                gui.m_craftingStationName.color = ColChampagneGold;
                gui.m_craftingStationName.fontSize = 18f;
                gui.m_craftingStationName.alignment = TextAlignmentOptions.MidlineLeft;
                // Disable any stray decorative underline/separator images nested under the vanilla station name
                foreach (var subImg in gui.m_craftingStationName.GetComponentsInChildren<Image>(true))
                {
                    subImg.enabled = false;
                }
                var le = GetOrAdd<LayoutElement>(gui.m_craftingStationName.gameObject);
                le.flexibleWidth = 1f;
                le.preferredHeight = 32f;
            }
            if (gui.m_craftingStationLevelRoot != null)
            {
                gui.m_craftingStationLevelRoot.SetParent(stationRow.transform, false);
                var le = GetOrAdd<LayoutElement>(gui.m_craftingStationLevelRoot.gameObject);
                le.preferredWidth = 36f;
                le.preferredHeight = 32f;
            }
            if (gui.m_repairPanel != null || gui.m_repairButton != null)
            {
                // Keep m_repairPanel, m_repairButton, and m_repairButtonGlow together in a 38x38 bronze-framed slot
                // so InventoryGui.UpdateRepair() toggles them cleanly with a crisp ivory hammer icon.
                GameObject repairSlot = new("VikingCraftRepairSlot", typeof(RectTransform), typeof(LayoutElement));
                repairSlot.transform.SetParent(stationRow.transform, false);
                var rLe = repairSlot.GetComponent<LayoutElement>();
                rLe.preferredWidth = 38f;
                rLe.preferredHeight = 38f;
                rLe.minWidth = 38f;
                rLe.minHeight = 38f;

                if (gui.m_repairPanel != null)
                {
                    gui.m_repairPanel.SetParent(repairSlot.transform, false);
                    StretchFill((RectTransform)gui.m_repairPanel);
                    var rpImg = gui.m_repairPanel.GetComponent<Image>();
                    if (rpImg != null) rpImg.enabled = false;
                }
                if (gui.m_repairPanelSelection != null && gui.m_repairPanelSelection.parent != gui.m_repairPanel)
                {
                    gui.m_repairPanelSelection.SetParent(repairSlot.transform, false);
                    StretchFill((RectTransform)gui.m_repairPanelSelection);
                    // Suppress stray yellow gamepad corner brackets on mouse+keyboard
                    foreach (var selImg in gui.m_repairPanelSelection.GetComponentsInChildren<Image>(true))
                    {
                        selImg.enabled = false;
                    }
                }
                if (gui.m_repairButton != null)
                {
                    gui.m_repairButton.transform.SetParent(repairSlot.transform, false);
                    StretchFill((RectTransform)gui.m_repairButton.transform);

                    // Vanilla m_repairButton uses SpriteSwap which swaps in the dark gray slashed disabledSprite.
                    // Switch to ColorTint so our forged-bronze bezel and ivory hammer stay crisp in both states.
                    gui.m_repairButton.transition = Selectable.Transition.ColorTint;
                    StyleBronzeButton(gui.m_repairButton);

                    var cb = gui.m_repairButton.colors;
                    cb.normalColor = Color.white;
                    cb.highlightedColor = new Color(1.12f, 1.06f, 0.92f, 1f);
                    cb.pressedColor = new Color(0.85f, 0.78f, 0.65f, 1f);
                    cb.disabledColor = new Color(0.55f, 0.50f, 0.45f, 0.72f);
                    gui.m_repairButton.colors = cb;

                    // Hide vanilla child icon/frame images (keep m_repairButtonGlow intact for pulsing gold feedback)
                    for (int i = 0; i < gui.m_repairButton.transform.childCount; i++)
                    {
                        Transform ch = gui.m_repairButton.transform.GetChild(i);
                        if (gui.m_repairButtonGlow != null && ch == gui.m_repairButtonGlow.transform) continue;
                        foreach (var subIm in ch.GetComponentsInChildren<Image>(true))
                        {
                            subIm.enabled = false;
                        }
                    }

                    // Add our own dedicated centered sculpted ivory hammer icon
                    if (TooltipSpriteAtlas.StatCrafter != null)
                    {
                        GameObject iconGo = new("VikingRepairIcon", typeof(RectTransform), typeof(Image));
                        iconGo.transform.SetParent(gui.m_repairButton.transform, false);
                        var iconRt = (RectTransform)iconGo.transform;
                        iconRt.anchorMin = new Vector2(0.5f, 0.5f);
                        iconRt.anchorMax = new Vector2(0.5f, 0.5f);
                        iconRt.pivot = new Vector2(0.5f, 0.5f);
                        iconRt.anchoredPosition = Vector2.zero;
                        iconRt.sizeDelta = new Vector2(22f, 22f);
                        var iconImg = iconGo.GetComponent<Image>();
                        iconImg.raycastTarget = false;
                        iconImg.sprite = TooltipSpriteAtlas.StatCrafter;
                        iconImg.color = ColLuminousIvory;
                        iconImg.preserveAspect = true;
                    }
                }
                if (gui.m_repairButtonGlow != null &&
                    gui.m_repairButton != null &&
                    !gui.m_repairButtonGlow.transform.IsChildOf(gui.m_repairButton.transform))
                {
                    gui.m_repairButtonGlow.transform.SetParent(repairSlot.transform, false);
                    StretchFill(gui.m_repairButtonGlow.rectTransform);
                }
            }

            // Native Recipe List ScrollRect + its sibling Scrollbar cleanly aligned inside leftRect
            const float scrollbarWidth = 12f;
            const float scrollbarGap = 4f;
            float recipeListWidth = LeftColWidth - scrollbarWidth - scrollbarGap;

            ScrollRect? recipeScroll = gui.m_recipeListRoot != null
                ? gui.m_recipeListRoot.GetComponentInParent<ScrollRect>()
                : null;
            if (recipeScroll != null)
            {
                recipeScroll.transform.SetParent(leftRect, false);
                var srRect = (RectTransform)recipeScroll.transform;
                srRect.anchorMin = Vector2.zero;
                srRect.anchorMax = Vector2.one;
                srRect.offsetMin = new Vector2(0f, 0f);
                srRect.offsetMax = new Vector2(-(scrollbarWidth + scrollbarGap), -92f);
                state.RecipeScrollRect = srRect;
                var srBg = recipeScroll.GetComponent<Image>();
                if (srBg != null) srBg.color = new Color(0.06f, 0.04f, 0.025f, 0.35f);

                if (recipeScroll.viewport != null && recipeScroll.viewport != srRect)
                {
                    StretchFill(recipeScroll.viewport);
                }
            }

            if (gui.m_recipeListScroll != null)
            {
                gui.m_recipeListScroll.transform.SetParent(leftRect, false);
                var sbRect = (RectTransform)gui.m_recipeListScroll.transform;
                sbRect.anchorMin = new Vector2(1f, 0f);
                sbRect.anchorMax = new Vector2(1f, 1f);
                sbRect.pivot = new Vector2(1f, 0.5f);
                sbRect.offsetMin = new Vector2(-scrollbarWidth, 0f);
                sbRect.offsetMax = new Vector2(0f, -92f);
                state.RecipeScrollbarRect = sbRect;
            }

            if (gui.m_recipeListRoot != null)
            {
                gui.m_recipeListRoot.anchorMin = new Vector2(0f, 1f);
                gui.m_recipeListRoot.anchorMax = new Vector2(1f, 1f);
                gui.m_recipeListRoot.pivot = new Vector2(0f, 1f);
                gui.m_recipeListRoot.offsetMin = new Vector2(0f, gui.m_recipeListRoot.offsetMin.y);
                gui.m_recipeListRoot.offsetMax = new Vector2(0f, gui.m_recipeListRoot.offsetMax.y);
            }

            // Widen recipe element prefab (and any already-instantiated rows) to fill the left column cleanly
            float rowWidth = recipeListWidth - 4f;
            if (gui.m_recipeElementPrefab != null)
            {
                WidenRecipeElement(gui.m_recipeElementPrefab, rowWidth);
            }
            if (gui.m_recipeListRoot != null)
            {
                for (int i = 0; i < gui.m_recipeListRoot.childCount; i++)
                {
                    WidenRecipeElement(gui.m_recipeListRoot.GetChild(i).gameObject, rowWidth);
                }
            }

            // ---------------- RIGHT COLUMN: Full-Height Unscrolled Item Dossier ----------------
            GameObject rightColGo = new("VikingCraftRightCol", typeof(RectTransform));
            rightColGo.transform.SetParent(craftingRect, false);
            var rightRect = (RectTransform)rightColGo.transform;
            rightRect.anchorMin = new Vector2(0f, 0f);
            rightRect.anchorMax = new Vector2(1f, 1f);
            rightRect.offsetMin = new Vector2(RightColLeft, FrameBottomHeight + 6f);
            rightRect.offsetMax = new Vector2(-RightColRightPad, -TopInset);

            float dossierTopPad = 0f;
            if (gui.m_itemCraftType != null)
            {
                gui.m_itemCraftType.transform.SetParent(rightRect, false);
                var ctRect = gui.m_itemCraftType.rectTransform;
                ctRect.anchorMin = new Vector2(0f, 1f);
                ctRect.anchorMax = new Vector2(1f, 1f);
                ctRect.pivot = new Vector2(0.5f, 1f);
                ctRect.anchoredPosition = Vector2.zero;
                ctRect.sizeDelta = new Vector2(0f, 20f);
                gui.m_itemCraftType.fontSize = 13f;
                gui.m_itemCraftType.color = ColChampagneGold;
                gui.m_itemCraftType.alignment = TextAlignmentOptions.Center;
                dossierTopPad = 20f;
            }

            GameObject viewportGo = new("VikingCraftDossierViewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            viewportGo.transform.SetParent(rightRect, false);
            var vpRect = (RectTransform)viewportGo.transform;
            vpRect.anchorMin = Vector2.zero;
            vpRect.anchorMax = Vector2.one;
            vpRect.offsetMin = Vector2.zero;
            vpRect.offsetMax = new Vector2(0f, -dossierTopPad);

            var vpHit = viewportGo.GetComponent<Image>();
            vpHit.color = new Color(0f, 0f, 0f, 0f);
            vpHit.raycastTarget = true;

            GameObject contentGo = new("Content", typeof(RectTransform));
            contentGo.transform.SetParent(viewportGo.transform, false);
            var contentRect = (RectTransform)contentGo.transform;
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(0f, 1f);
            contentRect.pivot = new Vector2(0f, 1f);
            contentRect.anchoredPosition = Vector2.zero;

            var scroll = viewportGo.GetComponent<ScrollRect>();
            scroll.viewport = vpRect;
            scroll.content = contentRect;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = true;
            scroll.decelerationRate = 0.135f;
            scroll.scrollSensitivity = 28f;

            state.DossierViewport = vpRect;
            state.DossierContent = contentRect;
            state.DossierScroll = scroll;

            // ---------------- FULL-WIDTH BOTTOM CRAFTING TRAY ----------------
            GameObject trayGo = new("VikingCraftBottomTray", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            trayGo.transform.SetParent(craftingRect, false);
            var trayRect = (RectTransform)trayGo.transform;
            trayRect.anchorMin = new Vector2(0f, 0f);
            trayRect.anchorMax = new Vector2(1f, 0f);
            trayRect.pivot = new Vector2(0.5f, 0f);
            trayRect.offsetMin = new Vector2(56f, 16f);
            trayRect.offsetMax = new Vector2(-56f, FrameBottomHeight - 16f);

            var trayHlg = trayGo.GetComponent<HorizontalLayoutGroup>();
            trayHlg.spacing = 12f;
            trayHlg.childAlignment = TextAnchor.MiddleLeft;
            trayHlg.childControlWidth = true;
            trayHlg.childControlHeight = true;
            trayHlg.childForceExpandWidth = false;
            trayHlg.childForceExpandHeight = false;

            // 4 Native Requirement Slots (64x64 native proportions so icon + name + count never overlap)
            if (gui.m_recipeRequirementList != null)
            {
                for (int i = 0; i < gui.m_recipeRequirementList.Length; i++)
                {
                    GameObject req = gui.m_recipeRequirementList[i];
                    if (req == null) continue;
                    req.transform.SetParent(trayGo.transform, false);
                    var le = GetOrAdd<LayoutElement>(req);
                    le.preferredWidth = 66f;
                    le.preferredHeight = 64f;
                    le.minWidth = 64f;
                    le.minHeight = 62f;
                }
            }

            // Flexible spacer pushes station req, variant, Craft button, and weight to the right
            GameObject spacer = new("TraySpacer", typeof(RectTransform), typeof(LayoutElement));
            spacer.transform.SetParent(trayGo.transform, false);
            spacer.GetComponent<LayoutElement>().flexibleWidth = 1f;

            if (gui.m_minStationLevelIcon != null)
            {
                gui.m_minStationLevelIcon.transform.SetParent(trayGo.transform, false);
                var le = GetOrAdd<LayoutElement>(gui.m_minStationLevelIcon.gameObject);
                le.preferredWidth = 42f;
                le.preferredHeight = 42f;
            }

            if (gui.m_variantButton != null)
            {
                ReparentAndStyleButton(gui.m_variantButton, trayGo.transform, width: 78f, height: 40f);
            }

            // Craft button + progress bar container
            GameObject craftSlot = new("CraftActionSlot", typeof(RectTransform), typeof(LayoutElement), typeof(RectMask2D));
            craftSlot.transform.SetParent(trayGo.transform, false);
            var craftSlotLe = craftSlot.GetComponent<LayoutElement>();
            craftSlotLe.preferredWidth = 148f;
            craftSlotLe.preferredHeight = 44f;
            craftSlotLe.minWidth = 148f;
            craftSlotLe.minHeight = 44f;

            if (gui.m_craftButton != null)
            {
                gui.m_craftButton.transform.SetParent(craftSlot.transform, false);
                StretchFill((RectTransform)gui.m_craftButton.transform);
            }

            if (gui.m_craftProgressPanel != null)
            {
                gui.m_craftProgressPanel.SetParent(craftSlot.transform, false);
                StretchFill((RectTransform)gui.m_craftProgressPanel);

                // Valheim's GuiBar caches m_width from m_bar.sizeDelta.x (the old ~350px vanilla width).
                // Re-anchor and resize both the bar container and m_bar to match our 148px CraftActionSlot.
                if (gui.m_craftProgressBar != null)
                {
                    if (gui.m_craftProgressBar.transform is RectTransform barContainerRt &&
                        barContainerRt != gui.m_craftProgressPanel)
                    {
                        barContainerRt.anchorMin = Vector2.zero;
                        barContainerRt.anchorMax = Vector2.one;
                        barContainerRt.offsetMin = new Vector2(4f, 4f);
                        barContainerRt.offsetMax = new Vector2(-4f, -4f);
                    }

                    const float targetBarWidth = 140f;
                    if (gui.m_craftProgressBar.m_bar != null)
                    {
                        RectTransform barRt = gui.m_craftProgressBar.m_bar;
                        barRt.anchorMin = new Vector2(0f, 0f);
                        barRt.anchorMax = new Vector2(0f, 1f);
                        barRt.pivot = new Vector2(0f, 0.5f);
                        barRt.anchoredPosition = Vector2.zero;
                        barRt.sizeDelta = new Vector2(targetBarWidth, 0f);
                    }
                    gui.m_craftProgressBar.SetWidth(targetBarWidth);
                }
            }

            // Crisp warm-ivory Weight readout right beside the Craft button
            GameObject weightGo = new("CraftWeight", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            weightGo.transform.SetParent(trayGo.transform, false);
            var wHlg = weightGo.GetComponent<HorizontalLayoutGroup>();
            wHlg.spacing = 6f;
            wHlg.childAlignment = TextAnchor.MiddleLeft;
            wHlg.childControlWidth = true;
            wHlg.childControlHeight = true;
            wHlg.childForceExpandWidth = false;
            wHlg.childForceExpandHeight = false;

            GameObject wIconGo = new("WeightIcon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            wIconGo.transform.SetParent(weightGo.transform, false);
            var wIconLe = wIconGo.GetComponent<LayoutElement>();
            wIconLe.preferredWidth = 26f;
            wIconLe.preferredHeight = 26f;
            var wIconImg = wIconGo.GetComponent<Image>();
            wIconImg.raycastTarget = false;
            wIconImg.sprite = TooltipSpriteAtlas.StatWeight ?? TooltipSpriteAtlas.WhitePixel;
            wIconImg.color = Color.white;
            wIconImg.preserveAspect = true;

            GameObject wTxtGo = new("WeightVal", typeof(RectTransform));
            wTxtGo.SetActive(false);
            wTxtGo.transform.SetParent(weightGo.transform, false);
            var wTmp = wTxtGo.AddComponent<TextMeshProUGUI>();
            TMP_FontAsset? font = VikingHubTheme.GetValheimFont() ?? TMP_Settings.defaultFontAsset;
            if (font != null) wTmp.font = font;
            wTmp.raycastTarget = false;
            wTmp.fontSize = 18f;
            wTmp.fontStyle = FontStyles.Bold;
            wTmp.color = ColLuminousIvory;
            wTmp.textWrappingMode = TextWrappingModes.NoWrap;
            wTxtGo.SetActive(true);

            state.WeightGroup = weightGo;
            state.WeightText = wTmp;

            // Hide any leftover orphaned vanilla decorative children directly under m_crafting
            // (eliminates stray translucent boxes, tab borders, and unused vanilla containers).
            HideOrphanedVanillaChildren(gui, craftingRect);
        }

        /// <summary>
        /// Hides the Craft/Upgrade tab strip when only a single tab is active (e.g., Tab hand-crafting
        /// away from a station where m_tabUpgrade is hidden and m_tabCraft is non-interactable) and
        /// shifts the station header + recipe list up to reclaim the 44px row cleanly.
        /// Uses <see cref="GameObject.activeSelf"/> (not activeInHierarchy) so hiding TabsRow never
        /// masks Valheim's own SetActive toggles on m_tabCraft / m_tabUpgrade.
        /// </summary>
        private static void SyncTabsRowVisibility(InventoryGui gui, State state)
        {
            if (state.TabsRow == null) return;

            bool showTabs = (gui.m_tabCraft != null && gui.m_tabCraft.gameObject.activeSelf) &&
                            (gui.m_tabUpgrade != null && gui.m_tabUpgrade.gameObject.activeSelf);

            if (state.LastShowTabs.HasValue && state.LastShowTabs.Value == showTabs)
            {
                return;
            }
            state.LastShowTabs = showTabs;

            state.TabsRow.SetActive(showTabs);

            float stationTop = showTabs ? 44f : 0f;
            float listTop = showTabs ? 92f : 48f;

            if (state.StationRowRect != null)
            {
                state.StationRowRect.offsetMin = new Vector2(0f, -(stationTop + 42f));
                state.StationRowRect.offsetMax = new Vector2(0f, -stationTop);
            }
            if (state.RecipeScrollRect != null)
            {
                state.RecipeScrollRect.offsetMax = new Vector2(state.RecipeScrollRect.offsetMax.x, -listTop);
            }
            if (state.RecipeScrollbarRect != null)
            {
                state.RecipeScrollbarRect.offsetMax = new Vector2(state.RecipeScrollbarRect.offsetMax.x, -listTop);
            }
        }

        private static void HideOrphanedVanillaChildren(InventoryGui gui, RectTransform craftingRoot)
        {
            for (int i = 0; i < craftingRoot.childCount; i++)
            {
                Transform child = craftingRoot.GetChild(i);
                if (child.name.StartsWith("VikingCraft", StringComparison.Ordinal)) continue;
                if (gui.m_variantDialog != null && child == gui.m_variantDialog.transform) continue;
                if (gui.m_craftCancelButton != null &&
                    (child == gui.m_craftCancelButton.transform || gui.m_craftCancelButton.transform.IsChildOf(child)))
                {
                    continue;
                }
                child.gameObject.SetActive(false);
            }
        }

        private static void WidenRecipeElement(GameObject element, float targetWidth)
        {
            if (element == null) return;
            var rt = element.transform as RectTransform;
            if (rt != null)
            {
                rt.sizeDelta = new Vector2(targetWidth, rt.sizeDelta.y);
            }

            Transform? sel = element.transform.Find("selected");
            if (sel is RectTransform selRt)
            {
                selRt.anchorMin = Vector2.zero;
                selRt.anchorMax = Vector2.one;
                selRt.offsetMin = Vector2.zero;
                selRt.offsetMax = Vector2.zero;
            }

            Transform? nameTf = element.transform.Find("name");
            if (nameTf is RectTransform nameRt)
            {
                nameRt.anchorMin = new Vector2(0f, 0f);
                nameRt.anchorMax = new Vector2(1f, 1f);
                nameRt.offsetMin = new Vector2(36f, 0f);
                nameRt.offsetMax = new Vector2(-34f, 0f);
                var tmp = nameTf.GetComponent<TMP_Text>();
                if (tmp != null)
                {
                    tmp.textWrappingMode = TextWrappingModes.NoWrap;
                    // Valheim-AveriaSerifLibre has no U+2026 ellipsis glyph; use Truncate + auto-sizing to avoid TMP warnings.
                    tmp.overflowMode = TextOverflowModes.Truncate;
                    tmp.enableAutoSizing = true;
                    tmp.fontSizeMin = 11f;
                    tmp.fontSizeMax = tmp.fontSize > 11f ? tmp.fontSize : 16f;
                }
            }

            // Re-anchor Upgrade tab's QualityLevel badge cleanly to the far right edge so it never overlaps the item name
            Transform? qualTf = element.transform.Find("QualityLevel");
            if (qualTf is RectTransform qualRt)
            {
                qualRt.anchorMin = new Vector2(1f, 0f);
                qualRt.anchorMax = new Vector2(1f, 1f);
                qualRt.pivot = new Vector2(1f, 0.5f);
                qualRt.offsetMin = new Vector2(-32f, 0f);
                qualRt.offsetMax = new Vector2(-8f, 0f);
                var qTmp = qualTf.GetComponent<TMP_Text>();
                if (qTmp != null)
                {
                    qTmp.alignment = TextAlignmentOptions.MidlineRight;
                }
            }
        }

        private static void DisableBackgroundImages(RectTransform craftingRoot)
        {
            var rootImg = craftingRoot.GetComponent<Image>();
            if (rootImg != null) rootImg.enabled = false;

            for (int i = 0; i < craftingRoot.childCount; i++)
            {
                Transform child = craftingRoot.GetChild(i);
                string n = child.name;
                if (n.IndexOf("Decription", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Description", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("TabBorder", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Bkg", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Panel", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    var img = child.GetComponent<Image>();
                    if (img != null) img.enabled = false;
                }
            }
        }

        private static GameObject CreateStretchBar(string name, RectTransform parent, float topOffset, float height)
        {
            GameObject go = new(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(0f, -(topOffset + height));
            rt.offsetMax = new Vector2(0f, -topOffset);
            return go;
        }

        private static void ReparentAndStyleButton(Button? btn, Transform parent, float? width = null, float? height = null)
        {
            if (btn == null) return;
            btn.transform.SetParent(parent, false);
            var le = GetOrAdd<LayoutElement>(btn.gameObject);
            if (width.HasValue) { le.preferredWidth = width.Value; le.minWidth = width.Value; }
            if (height.HasValue) { le.preferredHeight = height.Value; le.minHeight = height.Value; }
            StyleBronzeButton(btn);
        }

        private static void StyleBronzeButton(Button btn)
        {
            var img = btn.GetComponent<Image>();
            if (img != null)
            {
                if (TooltipSpriteAtlas.BarFrame != null)
                {
                    img.sprite = TooltipSpriteAtlas.BarFrame;
                    img.type = Image.Type.Sliced;
                    img.color = Color.white;
                }
                else
                {
                    img.color = ColButtonFill;
                }
            }

            var txt = btn.GetComponentInChildren<TMP_Text>(true);
            if (txt != null)
            {
                txt.color = ColChampagneGold;
            }
        }

        private static void StretchFill(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            return go.GetComponent<T>() ?? go.AddComponent<T>();
        }

        private static void ClearChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.Destroy(parent.GetChild(i).gameObject);
            }
        }
    }
}
