#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VikingLib.UI.Hub;
using VikingLib.UI.Hub.Core;
using VikingLib.UI.Hub.Rendering;
using VikingLib.UI.Tooltip.Model;

namespace VikingLib.UI.Tooltip
{
    /// <summary>
    /// Renders a pure-C# <see cref="TooltipDocument"/> into a Wood &amp; Bronze Unity uGUI
    /// hierarchy styled with <see cref="OakBronzeTheme"/>, <see cref="HubSpriteAtlas"/>, and
    /// <see cref="TooltipSpriteAtlas"/>. Every created <see cref="Image"/> and
    /// <see cref="TMP_Text"/> has <c>raycastTarget = false</c> to prevent hover flicker.
    /// </summary>
    public sealed class UnityTooltipRenderer
    {
        private const float DefaultPanelWidth = TooltipLayoutMetrics.PanelWidth;
        private static readonly OakBronzeTheme Theme = new();
        private static TMP_FontAsset? _cachedSerifFont;

        private static readonly Color ColPanelBg = ToColor(Theme.PanelBg);
        private static readonly Color ColCardBg = ToColor(Theme.CardBg);
        private static readonly Color ColBadgeBg = ToColor(Theme.BadgeBg);
        private static readonly Color ColAmber = new(0.965f, 0.871f, 0.600f, 1f);
        private static readonly Color ColGold = new(0.965f, 0.871f, 0.600f, 1f);
        private static readonly Color ColParchment = new(0.961f, 0.925f, 0.847f, 1f);
        private static readonly Color ColMuted = new(0.894f, 0.847f, 0.757f, 1f);
        private static readonly Color ColPositive = ToColor(Theme.PositiveText);
        private static readonly Color ColDanger = ToColor(Theme.NegativeText);
        private static readonly Color ColMagic = ToColor(Theme.InfoText);
        private static readonly Color ColBronzeBorder = new(0.42f, 0.30f, 0.16f, 0.85f);
        private static readonly Color ColArcFill = new(0.95f, 0.74f, 0.30f, 0.92f);
        private static readonly Color ColArcRing = new(0.84f, 0.70f, 0.44f, 0.34f);
        private static readonly Color ColBlockSlate = new(0.32f, 0.35f, 0.38f, 1f);
        private static readonly Color ColParryGold = new(0.71f, 0.54f, 0.22f, 1f);
        private static readonly Color ColFoodHealth = new(0.64f, 0.22f, 0.22f, 1f);
        private static readonly Color ColFoodStamina = new(0.75f, 0.56f, 0.22f, 1f);
        private static readonly Color ColFoodEitr = new(0.49f, 0.30f, 0.66f, 1f);
        private static readonly Color ColBarSeam = new(0.10f, 0.07f, 0.05f, 0.92f);
        private static readonly Color ColLuminousIvory = new Color32(0xFA, 0xF2, 0xE1, 0xFF);
        private static readonly Color32 ColEngravedOutline = new(12, 8, 5, 220);

        /// <summary>
        /// Builds the tooltip panel inside <paramref name="parent"/> and returns its root <see cref="RectTransform"/>.
        /// When <paramref name="embedFrameless"/> is <c>true</c>, renders only the interior dossier content
        /// directly onto the host background (skipping the outer wood slab, hollow frame, and bottom footer rail)
        /// for seamless embedding inside the Wood &amp; Bronze Crafting UI.
        /// </summary>
        public RectTransform Render(
            TooltipDocument doc,
            Sprite? itemIcon,
            Transform parent,
            bool isExtended,
            float width = DefaultPanelWidth,
            bool embedFrameless = false)
        {
            if (doc == null) throw new ArgumentNullException(nameof(doc));
            if (parent == null) throw new ArgumentNullException(nameof(parent));

            HubSpriteAtlas.EnsureInitialized();
            TMP_FontAsset? font = GetTooltipFont();

            GameObject rootGo = new("VikingTooltipPanel", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            rootGo.transform.SetParent(parent, false);

            var rootRect = (RectTransform)rootGo.transform;
            rootRect.pivot = new Vector2(0f, 1f);
            rootRect.anchorMin = new Vector2(0f, 1f);
            rootRect.anchorMax = new Vector2(0f, 1f);
            rootRect.sizeDelta = new Vector2(width, 0f);

            RawImage? woodSlabRaw = null;
            if (!embedFrameless)
            {
                // Layer 1: Continuous 512x910 dark-walnut wood slab cropped 1:1 (zero stretching, zero tiling seams)
                if (TooltipSpriteAtlas.WoodSlab != null)
                {
                    GameObject woodGo = new("WoodSlabBg", typeof(RectTransform), typeof(RawImage), typeof(LayoutElement));
                    woodGo.transform.SetParent(rootGo.transform, false);
                    woodGo.GetComponent<LayoutElement>().ignoreLayout = true;
                    var woodRect = (RectTransform)woodGo.transform;
                    woodRect.anchorMin = Vector2.zero;
                    woodRect.anchorMax = Vector2.one;
                    woodRect.offsetMin = new Vector2(10f, 10f);
                    woodRect.offsetMax = new Vector2(-10f, -10f);
                    woodSlabRaw = woodGo.GetComponent<RawImage>();
                    woodSlabRaw.raycastTarget = false;
                    woodSlabRaw.texture = TooltipSpriteAtlas.WoodSlab.texture;
                    woodSlabRaw.color = Color.white;
                }

                // Layer 2: Asymmetric hollow wood & riveted-bronze frame (with wider flat bottom footer rail + inner vignette)
                GameObject frameGo = new("HollowFrameOverlay", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                frameGo.transform.SetParent(rootGo.transform, false);
                frameGo.GetComponent<LayoutElement>().ignoreLayout = true;
                var frameRect = (RectTransform)frameGo.transform;
                frameRect.anchorMin = Vector2.zero;
                frameRect.anchorMax = Vector2.one;
                frameRect.offsetMin = Vector2.zero;
                frameRect.offsetMax = Vector2.zero;
                var frameImg = frameGo.GetComponent<Image>();
                frameImg.raycastTarget = false;
                Sprite? frameSprite = TooltipSpriteAtlas.FrameHollow ?? TooltipSpriteAtlas.PanelWood ?? TooltipSpriteAtlas.PanelOuter;
                ApplyNineSlice(frameImg, frameSprite, ColPanelBg);
                if (TooltipSpriteAtlas.FrameHollow != null)
                {
                    Canvas? parentCanvas = rootGo.GetComponentInParent<Canvas>();
                    float refPpu = parentCanvas != null && parentCanvas.referencePixelsPerUnit > 0f
                        ? parentCanvas.referencePixelsPerUnit
                        : 100f;
                    float spritePpu = TooltipSpriteAtlas.FrameHollow.pixelsPerUnit > 0f
                        ? TooltipSpriteAtlas.FrameHollow.pixelsPerUnit
                        : 100f;
                    frameImg.pixelsPerUnitMultiplier = (154f * refPpu) / (spritePpu * TooltipLayoutMetrics.FrameBorderBottom);
                }
                else if (TooltipSpriteAtlas.PanelWood != null)
                {
                    frameImg.pixelsPerUnitMultiplier = 112f / TooltipLayoutMetrics.PanelCornerBorder;
                }
            }

            var rootLayout = rootGo.GetComponent<VerticalLayoutGroup>();
            rootLayout.padding = embedFrameless
                ? new RectOffset(6, 6, 4, 6)
                : new RectOffset(
                    TooltipLayoutMetrics.PanelPaddingH,
                    TooltipLayoutMetrics.PanelPaddingH,
                    TooltipLayoutMetrics.PanelPaddingTop,
                    TooltipLayoutMetrics.PanelPaddingBottom);
            rootLayout.spacing = TooltipLayoutMetrics.SectionGap;
            rootLayout.childControlWidth = true;
            rootLayout.childControlHeight = true;
            rootLayout.childForceExpandWidth = true;
            rootLayout.childForceExpandHeight = false;

            var fitter = rootGo.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            IReadOnlyList<TooltipBlock> blocks = doc.GetVisibleBlocks(isExtended);
            TagRowBlock? headerTagRow = null;
            var lowerBlocks = new List<TooltipBlock>(blocks.Count);
            float maxReach = TooltipLayoutMetrics.DefaultCompassMaxMeters;
            for (int i = 0; i < blocks.Count; i++)
            {
                TooltipBlock b = blocks[i];
                if (headerTagRow == null && b is TagRowBlock tr && string.Equals(tr.Id, TooltipDocumentBuilder.TagsBlockId, StringComparison.Ordinal))
                {
                    headerTagRow = tr;
                    continue;
                }

                if (b is AttackRowBlock atk && atk.Arc != null && atk.Arc.ReachMeters > maxReach)
                {
                    maxReach = Mathf.Ceil(atk.Arc.ReachMeters);
                }

                lowerBlocks.Add(b);
            }

            RenderHeader(doc.Header, itemIcon, headerTagRow, rootGo.transform, font);

            if (lowerBlocks.Count > 0)
            {
                RenderCarvedDivider(rootGo.transform);
                for (int i = 0; i < lowerBlocks.Count; i++)
                {
                    RenderBlock(lowerBlocks[i], rootGo.transform, font, isExtended, maxReach);
                }
            }

            if (!embedFrameless)
            {
                RenderFooter(doc, rootGo.transform, font, isExtended);
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(rootRect);

            // Compute exact 1:1 unstretched vertical UV crop for the wood slab
            if (woodSlabRaw != null && woodSlabRaw.texture != null && woodSlabRaw.texture.height > 0)
            {
                float innerW = Mathf.Max(1f, rootRect.rect.width - 20f);
                float innerH = Mathf.Max(1f, rootRect.rect.height - 20f);
                float texAspect = (float)woodSlabRaw.texture.width / woodSlabRaw.texture.height;
                float uvH = Mathf.Clamp01((innerH / innerW) * texAspect);
                woodSlabRaw.uvRect = new Rect(0f, 1f - uvH, 1f, uvH);
            }

            return rootRect;
        }

        private static void RenderHeader(TooltipHeader header, Sprite? itemIcon, TagRowBlock? headerTags, Transform parent, TMP_FontAsset? font)
        {
            GameObject headerRow = CreateHorizontalRow("Header", parent, spacing: 14f, childForceExpandWidth: false);
            headerRow.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.UpperLeft;

            // Chunky riveted forged-bronze icon socket
            GameObject socketGo = new("IconSocket", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            socketGo.transform.SetParent(headerRow.transform, false);
            var socketLayout = socketGo.GetComponent<LayoutElement>();
            socketLayout.preferredWidth = TooltipLayoutMetrics.HeroIconSize;
            socketLayout.preferredHeight = TooltipLayoutMetrics.HeroIconSize;
            socketLayout.minWidth = TooltipLayoutMetrics.HeroIconSize;
            socketLayout.minHeight = TooltipLayoutMetrics.HeroIconSize;
            socketLayout.flexibleWidth = 0f;
            socketLayout.flexibleHeight = 0f;
            var socketBg = socketGo.GetComponent<Image>();
            socketBg.raycastTarget = false;
            Sprite? socketSprite = TooltipSpriteAtlas.IconSocket ?? TooltipSpriteAtlas.CardBg;
            ApplyNineSlice(socketBg, socketSprite, ColCardBg);
            if (TooltipSpriteAtlas.IconSocket != null)
            {
                socketBg.type = Image.Type.Simple;
                socketBg.preserveAspect = true;
            }

            Sprite? resolvedIcon = itemIcon != null ? itemIcon : TooltipSpriteAtlas.ResolveIcon(header.IconId);
            if (resolvedIcon != null)
            {
                GameObject iconGo = new("ItemIcon", typeof(RectTransform), typeof(Image));
                iconGo.transform.SetParent(socketGo.transform, false);
                var iconRect = (RectTransform)iconGo.transform;
                iconRect.anchorMin = Vector2.zero;
                iconRect.anchorMax = Vector2.one;
                iconRect.offsetMin = new Vector2(13f, 13f);
                iconRect.offsetMax = new Vector2(-13f, -13f);
                var iconImg = iconGo.GetComponent<Image>();
                iconImg.raycastTarget = false;
                iconImg.sprite = resolvedIcon;
                iconImg.color = Color.white;
                iconImg.preserveAspect = true;
            }

            // Right column: Title + Stars, Subtitle + Durability, Flavor Text, Top Tags
            GameObject infoCol = CreateVerticalColumn("HeaderInfo", headerRow.transform, spacing: 5f, flexibleWidth: 1f);

            GameObject titleRow = CreateHorizontalRow("TitleRow", infoCol.transform, spacing: 8f, childForceExpandWidth: false);
            titleRow.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            var titleText = CreateText("Title", titleRow.transform, header.Title, TooltipLayoutMetrics.TitleFontSize, ColGold, font, FontStyles.Bold);
            titleText.textWrappingMode = TextWrappingModes.NoWrap;
            titleText.enableAutoSizing = true;
            titleText.fontSizeMin = 14f;
            titleText.fontSizeMax = TooltipLayoutMetrics.TitleFontSize;
            ApplyEngravedOutline(titleText, 0.14f, ColEngravedOutline);
            var titleLe = titleText.gameObject.AddComponent<LayoutElement>();
            titleLe.flexibleWidth = 1f;

            if (header.Stack.HasValue && header.MaxStack.HasValue && header.MaxStack.Value > 1)
            {
                string stackLabel = string.Format(CultureInfo.InvariantCulture, "{0} / {1}", header.Stack.Value, header.MaxStack.Value);
                var stackTmp = CreateText("StackText", titleRow.transform, stackLabel, 17f, ColLuminousIvory, font, FontStyles.Bold);
                ApplyEngravedOutline(stackTmp, 0.14f, ColEngravedOutline);
            }

            if (header.Quality.HasValue && header.MaxQuality.HasValue && header.MaxQuality.Value > 1)
            {
                RenderQualityStars(titleRow.transform, header.Quality.Value, header.MaxQuality.Value, font);
            }

            bool hasSubtitle = !string.IsNullOrWhiteSpace(header.Subtitle);
            bool hasDurability = header.Durability01.HasValue || !string.IsNullOrWhiteSpace(header.DurabilityText);
            if (hasSubtitle || hasDurability)
            {
                GameObject subRow = CreateHorizontalRow("SubRow", infoCol.transform, spacing: 8f, childForceExpandWidth: false);
                subRow.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;

                if (hasSubtitle)
                {
                    var subText = CreateText("Subtitle", subRow.transform, header.Subtitle!, TooltipLayoutMetrics.SubtitleFontSize, ColMuted, font);
                    var subLe = subText.gameObject.AddComponent<LayoutElement>();
                    subLe.flexibleWidth = 1f;
                }
                else
                {
                    AddFlexibleSpacer(subRow.transform);
                }

                if (hasDurability)
                {
                    RenderDurabilityRow(subRow.transform, header.Durability01 ?? 1f, header.DurabilityText ?? string.Empty, font);
                }
            }

            if (!string.IsNullOrWhiteSpace(header.FlavorText))
            {
                var flavor = CreateText("FlavorText", infoCol.transform, $"\"{header.FlavorText!}\"", TooltipLayoutMetrics.FlavorFontSize, ColMuted, font, FontStyles.Italic);
                flavor.textWrappingMode = TextWrappingModes.Normal;
            }

            if (headerTags != null && headerTags.Tags.Count > 0)
            {
                RenderTagRow(headerTags, infoCol.transform, font);
            }
        }

        private static void RenderQualityStars(Transform parent, int quality, int maxQuality, TMP_FontAsset? font)
        {
            Sprite? starSprite = TooltipSpriteAtlas.StatStar;
            if (starSprite != null && maxQuality <= 6)
            {
                int litCount = Math.Max(0, Math.Min(quality, maxQuality));
                if (litCount <= 0) return;
                GameObject starsRow = CreateHorizontalRow("QualityStars", parent, spacing: 2f, childForceExpandWidth: false);
                starsRow.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleRight;
                for (int i = 0; i < litCount; i++)
                {
                    CreateIcon($"Star_{i}", starsRow.transform, starSprite, TooltipLayoutMetrics.StarIconSize, Color.white);
                }
            }
            else
            {
                CreateBadge("QualityBadge", parent, starSprite, string.Format(CultureInfo.InvariantCulture, "Q{0}/{1}", quality, maxQuality), ColGold, font, 11f);
            }
        }

        private static void RenderDurabilityRow(Transform parent, float durability01, string text, TMP_FontAsset? font)
        {
            GameObject row = CreateHorizontalRow("DurabilityRow", parent, spacing: 5f, childForceExpandWidth: false);
            row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;

            CreateIcon("DurabilityIcon", row.transform, TooltipSpriteAtlas.StatDurabilityAnvil, TooltipLayoutMetrics.DurabilityIconSize, Color.white);

            GameObject trackGo = new("DurabilityTrack", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            trackGo.transform.SetParent(row.transform, false);
            var trackLe = trackGo.GetComponent<LayoutElement>();
            trackLe.preferredWidth = TooltipLayoutMetrics.DurabilityBarWidth;
            trackLe.minWidth = TooltipLayoutMetrics.DurabilityBarWidth;
            trackLe.flexibleWidth = 0f;
            trackLe.preferredHeight = TooltipLayoutMetrics.DurabilityBarHeight;
            trackLe.minHeight = TooltipLayoutMetrics.DurabilityBarHeight;
            var trackImg = trackGo.GetComponent<Image>();
            trackImg.raycastTarget = false;
            ApplyNineSlice(trackImg, TooltipSpriteAtlas.BarTrack, new Color(0.08f, 0.055f, 0.04f, 1f));

            float clamped = Mathf.Clamp01(durability01);
            Color fillCol = clamped > 0.5f ? Color.white : (clamped > 0.2f ? new Color(0.95f, 0.62f, 0.25f, 1f) : ColDanger);
            if (clamped > 0.001f)
            {
                GameObject fillGo = new("DurabilityFill", typeof(RectTransform), typeof(Image));
                fillGo.transform.SetParent(trackGo.transform, false);
                var fillRect = (RectTransform)fillGo.transform;
                fillRect.anchorMin = Vector2.zero;
                fillRect.anchorMax = new Vector2(clamped, 1f);
                fillRect.offsetMin = new Vector2(1f, 1f);
                fillRect.offsetMax = new Vector2(-1f, -1f);
                var fillImg = fillGo.GetComponent<Image>();
                fillImg.raycastTarget = false;
                ApplyNineSlice(fillImg, TooltipSpriteAtlas.BarFill, fillCol);
                fillImg.color = fillCol;
            }

            if (!string.IsNullOrWhiteSpace(text))
            {
                CreateText("DurabilityText", row.transform, text, TooltipLayoutMetrics.StatFontSize, ColParchment, font);
            }
        }

        private static void RenderBlock(TooltipBlock block, Transform parent, TMP_FontAsset? font, bool isExtended, float compassMaxMeters)
        {
            switch (block)
            {
                case TagRowBlock tagRow:
                    RenderTagRow(tagRow, parent, font);
                    break;
                case AttackRowBlock attackRow:
                    RenderAttackRow(attackRow, parent, font, compassMaxMeters);
                    break;
                case BlockRowBlock blockRow:
                    RenderBlockRow(blockRow, parent, font);
                    break;
                case MetricGridBlock grid:
                    RenderMetricGrid(grid, parent, font);
                    break;
                case GroupCardBlock group:
                    RenderGroupCard(group, parent, font, isExtended, compassMaxMeters);
                    break;
                case CalloutBlock callout:
                    RenderCallout(callout, parent, font);
                    break;
                case MatrixBlock matrix:
                    RenderMatrix(matrix, parent, font);
                    break;
                case TextBlock text:
                    RenderTextBlock(text, parent, font);
                    break;
                case DividerBlock:
                    break;
            }
        }

        private static void RenderTagRow(TagRowBlock tagRow, Transform parent, TMP_FontAsset? font)
        {
            if (tagRow.Tags.Count == 0) return;

            const int maxPerRow = 4;
            for (int start = 0; start < tagRow.Tags.Count; start += maxPerRow)
            {
                GameObject row = CreateHorizontalRow("TagRow", parent, spacing: 16f, childForceExpandWidth: false);
                row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
                int end = Math.Min(start + maxPerRow, tagRow.Tags.Count);
                for (int i = start; i < end; i++)
                {
                    var tag = tagRow.Tags[i];
                    if (tag == null || string.IsNullOrWhiteSpace(tag.Label)) continue;

                    Sprite? icon = TooltipSpriteAtlas.ResolveIcon(tag.IconId);
                    CreateInlineStat($"Tag_{i}", row.transform, icon, TooltipLayoutMetrics.TagIconSize + 4, tag.Label, ToneColor(tag.Tone), font, 18f, FontStyles.Bold);
                }
            }
        }

        private static void RenderAttackRow(AttackRowBlock block, Transform parent, TMP_FontAsset? font, float compassMaxMeters)
        {
            GameObject row = CreateHorizontalRow("AttackRow", parent, spacing: TooltipLayoutMetrics.AttackRowGap, childForceExpandWidth: false);
            row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.UpperLeft;

            bool hasArc = block.Arc != null && block.Arc.AngleDegrees > 0f;
            if (hasArc)
            {
                RenderArcCone(row.transform, block.Title, block.Arc!, compassMaxMeters, font);
            }
            else
            {
                RenderRangedLeftColumn(row.transform, block.Title, block.LeftIconId, font);
            }

            GameObject rightCol = CreateVerticalColumn("AttackDetails", row.transform, spacing: 14f, flexibleWidth: 1f);

            if (block.Segments.Count > 0)
            {
                RenderStackedDamageBar(rightCol.transform, block.Segments, block.ReferenceScale, font);
            }
            else if (!string.IsNullOrWhiteSpace(block.SpellDescription))
            {
                var spellTmp = CreateText("SpellDescription", rightCol.transform, block.SpellDescription!, TooltipLayoutMetrics.BodyFontSize, ColLuminousIvory, font, FontStyles.Italic);
                spellTmp.textWrappingMode = TextWrappingModes.Normal;
            }

            if (block.Pills.Count > 0)
            {
                const int maxPillsPerRow = 4;
                for (int start = 0; start < block.Pills.Count; start += maxPillsPerRow)
                {
                    GameObject pillRow = CreateHorizontalRow("AttackPills", rightCol.transform, spacing: 16f, childForceExpandWidth: false);
                    pillRow.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
                    int end = Math.Min(start + maxPillsPerRow, block.Pills.Count);
                    for (int i = start; i < end; i++)
                    {
                        var pill = block.Pills[i];
                        if (pill == null) continue;
                        string text = string.IsNullOrEmpty(pill.LabelText)
                            ? pill.ValueText
                            : string.IsNullOrEmpty(pill.ValueText)
                                ? pill.LabelText
                                : $"{pill.ValueText} {pill.LabelText}";
                        Sprite? icon = TooltipSpriteAtlas.ResolveIcon(pill.IconId);
                        CreateInlineStat($"Pill_{i}", pillRow.transform, icon, TooltipLayoutMetrics.StatIconSize, text, AttackPillToneColor(pill.Tone), font, TooltipLayoutMetrics.StatFontSize, FontStyles.Bold);
                    }
                }
            }

            if (block.SpecialTraits.Count > 0)
            {
                GameObject traitRow = CreateHorizontalRow("SpecialTraits", rightCol.transform, spacing: 10f, childForceExpandWidth: false);
                traitRow.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
                for (int i = 0; i < block.SpecialTraits.Count; i++)
                {
                    var trait = block.SpecialTraits[i];
                    if (trait == null) continue;
                    string traitText = string.IsNullOrEmpty(trait.LabelText)
                        ? trait.ValueText
                        : string.IsNullOrEmpty(trait.ValueText)
                            ? trait.LabelText
                            : $"{trait.ValueText} {trait.LabelText}";
                    Sprite? icon = TooltipSpriteAtlas.ResolveIcon(trait.IconId);
                    CreateInlineStat($"Trait_{i}", traitRow.transform, icon, 18f, traitText, ColGold, font, TooltipLayoutMetrics.SpecialTraitFontSize);
                }
            }

            if (block.Effects.Count > 0)
            {
                for (int i = 0; i < block.Effects.Count; i++)
                {
                    var fx = block.Effects[i];
                    if (fx == null) continue;
                    GameObject fxRow = CreateHorizontalRow($"AttackEffect_{i}", rightCol.transform, spacing: 6f, childForceExpandWidth: false);
                    fxRow.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.UpperLeft;

                    Sprite? fxIcon = TooltipSpriteAtlas.ResolveIcon(fx.IconId ?? "keystone");
                    if (fxIcon != null)
                    {
                        CreateIcon("EffectIcon", fxRow.transform, fxIcon, 14f, Color.white);
                    }

                    string rich = !string.IsNullOrWhiteSpace(fx.Title)
                        ? $"<b><color=#F6DE99>{fx.Title}:</color></b> {fx.Body}"
                        : fx.Body;
                    var fxTmp = CreateText("EffectBody", fxRow.transform, rich, TooltipLayoutMetrics.FlavorFontSize, ColMuted, font);
                    fxTmp.textWrappingMode = TextWrappingModes.Normal;
                    var fxLe = fxTmp.gameObject.AddComponent<LayoutElement>();
                    fxLe.flexibleWidth = 1f;
                }
            }
        }

        private static void RenderRangedLeftColumn(Transform parent, string title, string? leftIconId, TMP_FontAsset? font)
        {
            GameObject col = CreateVerticalColumn("RangedCol", parent, spacing: 6f, flexibleWidth: 0f);
            var colVlg = col.GetComponent<VerticalLayoutGroup>();
            colVlg.childForceExpandWidth = false;
            colVlg.childForceExpandHeight = false;
            colVlg.childControlWidth = true;
            colVlg.childControlHeight = true;
            colVlg.childAlignment = TextAnchor.UpperCenter;
            var colLe = col.AddComponent<LayoutElement>();
            colLe.preferredWidth = TooltipLayoutMetrics.LeftColWidth;
            colLe.minWidth = TooltipLayoutMetrics.LeftColWidth;
            colLe.flexibleWidth = 0f;

            if (!string.IsNullOrWhiteSpace(title))
            {
                var titleTmp = CreateText("AttackTitle", col.transform, title, TooltipLayoutMetrics.SectionTitleFontSize, ColGold, font, FontStyles.Bold);
                titleTmp.alignment = TextAlignmentOptions.Top;
                titleTmp.margin = Vector4.zero;
            }

            Sprite? leftSprite = !string.IsNullOrWhiteSpace(leftIconId)
                ? (TooltipSpriteAtlas.ResolveIcon(leftIconId) ?? TooltipSpriteAtlas.StatRanged)
                : TooltipSpriteAtlas.StatRanged;
            CreateIcon("RangedIcon", col.transform, leftSprite, TooltipLayoutMetrics.BlockShieldIconSize, Color.white);
        }

        private static void RenderArcCone(Transform parent, string title, ArcConeSpec arc, float compassMaxMeters, TMP_FontAsset? font)
        {
            GameObject col = CreateVerticalColumn("ArcCone", parent, spacing: 3f, flexibleWidth: 0f);
            var colVlg = col.GetComponent<VerticalLayoutGroup>();
            colVlg.childForceExpandWidth = false;
            colVlg.childForceExpandHeight = false;
            colVlg.childControlWidth = true;
            colVlg.childControlHeight = true;
            colVlg.childAlignment = TextAnchor.UpperCenter;
            var colLe = col.AddComponent<LayoutElement>();
            colLe.preferredWidth = TooltipLayoutMetrics.LeftColWidth;
            colLe.minWidth = TooltipLayoutMetrics.LeftColWidth;
            colLe.flexibleWidth = 0f;

            if (!string.IsNullOrWhiteSpace(title))
            {
                var titleTmp = CreateText("AttackTitle", col.transform, title, TooltipLayoutMetrics.SectionTitleFontSize, ColGold, font, FontStyles.Bold);
                titleTmp.alignment = TextAlignmentOptions.Top;
                titleTmp.margin = Vector4.zero;
            }

            GameObject discGo = new("ArcDisc", typeof(RectTransform), typeof(LayoutElement));
            discGo.transform.SetParent(col.transform, false);
            var discLe = discGo.GetComponent<LayoutElement>();
            discLe.preferredWidth = TooltipLayoutMetrics.ArcDiscSize;
            discLe.minWidth = TooltipLayoutMetrics.ArcDiscSize;
            discLe.flexibleWidth = 0f;
            discLe.preferredHeight = TooltipLayoutMetrics.ArcDiscSize;
            discLe.minHeight = TooltipLayoutMetrics.ArcDiscSize;
            discLe.flexibleHeight = 0f;

            Sprite? ringSprite = TooltipSpriteAtlas.ArcRing ?? TooltipSpriteAtlas.WhitePixel;
            Sprite? glowSprite = TooltipSpriteAtlas.ArcGlow ?? TooltipSpriteAtlas.ArcCircle ?? TooltipSpriteAtlas.WhitePixel;

            // Fixed 1m-per-ring concentric etched-bronze compass (e.g. 1m, 2m, 3m, 4m)
            int rings = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(compassMaxMeters, TooltipLayoutMetrics.DefaultCompassMaxMeters)), 2, 6);
            for (int r = 1; r <= rings; r++)
            {
                float scale = (float)r / rings;
                GameObject ringGo = new($"RangeRing_{r}", typeof(RectTransform), typeof(Image));
                ringGo.transform.SetParent(discGo.transform, false);
                var ringRect = (RectTransform)ringGo.transform;
                ringRect.anchorMin = new Vector2(0.5f - 0.5f * scale, 0.5f - 0.5f * scale);
                ringRect.anchorMax = new Vector2(0.5f + 0.5f * scale, 0.5f + 0.5f * scale);
                ringRect.offsetMin = Vector2.zero;
                ringRect.offsetMax = Vector2.zero;
                var ringImg = ringGo.GetComponent<Image>();
                ringImg.raycastTarget = false;
                ringImg.sprite = ringSprite;
                ringImg.preserveAspect = true;
                ringImg.color = ColArcRing;
            }

            // Procedural Radial360 luminous swing-arc cone scaled proportionally to ReachMeters / rings
            float clampedAngle = Mathf.Clamp(arc.AngleDegrees, 5f, 360f);
            float reachScale = Mathf.Clamp(arc.ReachMeters / rings, 0.22f, 1f);
            GameObject coneGo = new("ArcFill", typeof(RectTransform), typeof(Image));
            coneGo.transform.SetParent(discGo.transform, false);
            var coneRect = (RectTransform)coneGo.transform;
            coneRect.anchorMin = new Vector2(0.5f - 0.5f * reachScale, 0.5f - 0.5f * reachScale);
            coneRect.anchorMax = new Vector2(0.5f + 0.5f * reachScale, 0.5f + 0.5f * reachScale);
            coneRect.offsetMin = Vector2.zero;
            coneRect.offsetMax = Vector2.zero;
            coneRect.localEulerAngles = new Vector3(0f, 0f, clampedAngle * 0.5f);

            var coneImg = coneGo.GetComponent<Image>();
            coneImg.raycastTarget = false;
            coneImg.sprite = glowSprite;
            coneImg.preserveAspect = true;
            coneImg.type = Image.Type.Filled;
            coneImg.fillMethod = Image.FillMethod.Radial360;
            coneImg.fillOrigin = (int)Image.Origin360.Top;
            coneImg.fillClockwise = true;
            coneImg.fillAmount = clampedAngle / 360f;
            coneImg.color = TooltipSpriteAtlas.ArcGlow != null ? Color.white : ColArcFill;

            var label = CreateText("ArcLabel", col.transform, arc.GetDisplayLabel(), TooltipLayoutMetrics.ArcLabelFontSize, ColMuted, font);
            label.alignment = TextAlignmentOptions.Center;
        }

        private static GameObject CreateForgedBarContainer(Transform parent, string name, float fillFlex, float emptyFlex)
        {
            GameObject trackGo = new(name, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            trackGo.transform.SetParent(parent, false);
            var trackLe = trackGo.GetComponent<LayoutElement>();
            trackLe.preferredHeight = TooltipLayoutMetrics.BarHeight;
            trackLe.minHeight = TooltipLayoutMetrics.BarHeight;
            trackLe.flexibleHeight = 0f;

            var trackHlg = trackGo.GetComponent<HorizontalLayoutGroup>();
            trackHlg.padding = new RectOffset(0, 0, 0, 0);
            trackHlg.spacing = 0f;
            trackHlg.childControlWidth = true;
            trackHlg.childControlHeight = true;
            trackHlg.childForceExpandWidth = false;
            trackHlg.childForceExpandHeight = true;

            // Forged bronze outer bezel wrapping only the filled portion
            GameObject bezelGo = new("ForgedBarBezel", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            bezelGo.transform.SetParent(trackGo.transform, false);
            var bezelImg = bezelGo.GetComponent<Image>();
            bezelImg.raycastTarget = false;
            if (TooltipSpriteAtlas.BarFrame != null)
            {
                bezelImg.sprite = TooltipSpriteAtlas.BarFrame;
                bezelImg.type = Image.Type.Sliced;
                bezelImg.color = Color.white;
                bezelImg.pixelsPerUnitMultiplier = 2.6f;
            }
            else
            {
                bezelImg.sprite = TooltipSpriteAtlas.WhitePixel;
                bezelImg.type = Image.Type.Simple;
                bezelImg.color = ColBronzeBorder;
            }

            var bezelHlg = bezelGo.GetComponent<HorizontalLayoutGroup>();
            int pad = TooltipLayoutMetrics.BarFramePad;
            bezelHlg.padding = new RectOffset(pad, pad, pad, pad);
            bezelHlg.spacing = 2f;
            bezelHlg.childControlWidth = true;
            bezelHlg.childControlHeight = true;
            bezelHlg.childForceExpandWidth = false;
            bezelHlg.childForceExpandHeight = true;

            var bezelLe = bezelGo.GetComponent<LayoutElement>();
            bezelLe.flexibleWidth = Mathf.Max(1f, fillFlex);

            if (emptyFlex > 0.01f)
            {
                GameObject spacerGo = new("ScaleSpacer", typeof(RectTransform), typeof(LayoutElement));
                spacerGo.transform.SetParent(trackGo.transform, false);
                spacerGo.GetComponent<LayoutElement>().flexibleWidth = emptyFlex;
            }

            return bezelGo;
        }

        private static bool IsNonCombatBarSegment(string? iconId)
        {
            if (string.IsNullOrEmpty(iconId)) return false;
            string k = iconId!.Trim().ToLowerInvariant();
            return k == "chop" || k == "damage_chop" || k == "pickaxe" || k == "damage_pickaxe";
        }

        private static void RenderStackedDamageBar(Transform parent, List<StackedBarSegment> segments, float? referenceScale, TMP_FontAsset? font)
        {
            // Exclude Chop and Pickaxe from the visual combat damage bar (they remain in the medallion rail below).
            List<StackedBarSegment> barSegments = new(segments.Count);
            float sumMax = 0f;
            for (int i = 0; i < segments.Count; i++)
            {
                var seg = segments[i];
                if (seg == null) continue;
                float val = Mathf.Max(seg.MaxValue, seg.MinValue);
                if (val <= 0f) continue;
                if (IsNonCombatBarSegment(seg.IconId)) continue;
                barSegments.Add(seg);
                sumMax += val;
            }

            if (barSegments.Count > 0)
            {
                float fillFraction = TooltipLayoutMetrics.ComputeBarFillFraction(sumMax, TooltipLayoutMetrics.BarHalfScaleDamage);
                const float trackWidthPx = 306f;
                float fillPx = trackWidthPx * fillFraction;

                // 1) 32px Forged Bronze Inlaid Trough (22px inner height, weathered mitered BarFrame + specular bevel highlights)
                const float innerHeightPx = 22f;
                GameObject troughOuter = new("DamageTroughOuter", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
                troughOuter.transform.SetParent(parent, false);
                var troughLe = troughOuter.GetComponent<LayoutElement>();
                troughLe.preferredHeight = 32f;
                troughLe.minHeight = 32f;
                troughLe.flexibleHeight = 0f;

                var troughBg = troughOuter.GetComponent<Image>();
                troughBg.raycastTarget = false;
                troughBg.sprite = TooltipSpriteAtlas.WhitePixel;
                troughBg.color = new Color(0.06f, 0.04f, 0.025f, 0.96f);

                var troughHlg = troughOuter.GetComponent<HorizontalLayoutGroup>();
                troughHlg.padding = new RectOffset(5, 5, 5, 5);
                troughHlg.spacing = 0f;
                troughHlg.childControlWidth = true;
                troughHlg.childControlHeight = true;
                troughHlg.childForceExpandWidth = false;
                troughHlg.childForceExpandHeight = true;

                GameObject fillGroup = new("DamageTroughFill", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
                fillGroup.transform.SetParent(troughOuter.transform, false);
                var fillHlg = fillGroup.GetComponent<HorizontalLayoutGroup>();
                fillHlg.spacing = 1.5f;
                fillHlg.childControlWidth = true;
                fillHlg.childControlHeight = true;
                fillHlg.childForceExpandWidth = false;
                fillHlg.childForceExpandHeight = true;
                var fillLe = fillGroup.GetComponent<LayoutElement>();
                fillLe.flexibleWidth = Mathf.Max(0.01f, fillFraction);

                for (int i = 0; i < barSegments.Count; i++)
                {
                    var seg = barSegments[i];
                    float val = Mathf.Max(seg.MaxValue, seg.MinValue);

                    float share = sumMax > 0.01f ? (val / sumMax) : 1f;
                    float estSegPx = fillPx * share;
                    Texture2D? barTex = TooltipSpriteAtlas.ResolveBarTexture(seg.IconId);

                    GameObject segGo = new($"Seg_{i}", typeof(RectTransform), typeof(RawImage), typeof(LayoutElement));
                    segGo.transform.SetParent(fillGroup.transform, false);
                    var raw = segGo.GetComponent<RawImage>();
                    raw.raycastTarget = false;
                    if (barTex != null)
                    {
                        raw.texture = barTex;
                        raw.color = Color.white;
                        float nativeFullW = innerHeightPx * ((float)barTex.width / Math.Max(1f, barTex.height));
                        raw.uvRect = new Rect(0f, 0f, Mathf.Clamp(estSegPx / Math.Max(1f, nativeFullW), 0.04f, 1f), 1f);
                    }
                    else
                    {
                        raw.texture = TooltipSpriteAtlas.WhitePixel.texture;
                        raw.color = ParseHex(seg.ColorHex, ColAmber);
                    }

                    var segLe = segGo.GetComponent<LayoutElement>();
                    segLe.minWidth = 6f;
                    segLe.preferredWidth = 0f;
                    segLe.flexibleWidth = val;

                    AttachSegmentBevelHighlight(segGo.transform);
                }

                if (1f - fillFraction > 0.01f)
                {
                    GameObject emptyGo = new("TroughEmptySpacer", typeof(RectTransform), typeof(LayoutElement));
                    emptyGo.transform.SetParent(troughOuter.transform, false);
                    emptyGo.GetComponent<LayoutElement>().flexibleWidth = 1f - fillFraction;
                }

                // Mitered weathered forged-bronze frame overlay on top of the trough
                AttachForgedBarFrameOverlay(troughOuter.transform, ppuMult: 3.0f);
            }

            // 2) Single-row 1xN Color-Filled Circular Medallions (dynamic downscaling for 1-2, 3, and 4 types)
            int segCount = segments.Count;
            float socketSize = segCount >= 4 ? 19f : (segCount == 3 ? 24f : 28f);
            float iconSize = segCount >= 4 ? 13f : (segCount == 3 ? 17f : 20f);
            float fontSize = segCount >= 4 ? 11.5f : (segCount == 3 ? 15f : 17.5f);
            float itemGap = segCount >= 4 ? 6f : (segCount == 3 ? 10f : 16f);
            float innerGap = segCount >= 4 ? 3f : 6f;

            GameObject railRow = CreateHorizontalRow("MedallionRail", parent, spacing: itemGap, childForceExpandWidth: false);
            railRow.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;

            for (int i = 0; i < segCount; i++)
            {
                var seg = segments[i];
                if (seg == null) continue;
                float val = Mathf.Max(seg.MaxValue, seg.MinValue);
                if (val <= 0f) continue;

                GameObject itemGo = CreateHorizontalRow($"Med_{i}", railRow.transform, spacing: innerGap, childForceExpandWidth: false);
                itemGo.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;

                Color elemCol = ParseHex(seg.ColorHex, ColAmber);
                Color deepCol = new Color(elemCol.r * 0.42f, elemCol.g * 0.42f, elemCol.b * 0.42f, 0.92f);
                CreateCircularMedallion($"MedSocket_{i}", itemGo.transform, TooltipSpriteAtlas.ResolveIcon(seg.IconId), socketSize, iconSize, deepCol, elemCol);

                string rangeText = FormatDamageRange(seg.MinValue, seg.MaxValue);
                var valTmp = CreateText("MedValue", itemGo.transform, rangeText, fontSize, ColLuminousIvory, font, FontStyles.Bold);
                valTmp.textWrappingMode = TextWrappingModes.NoWrap;
                valTmp.overflowMode = TextOverflowModes.Truncate;
                ApplyEngravedOutline(valTmp, 0.14f, ColEngravedOutline);
            }
        }

        private static void AttachForgedBarFrameOverlay(Transform troughParent, float ppuMult)
        {
            if (TooltipSpriteAtlas.BarFrame == null) return;
            GameObject frameGo = new("ForgedFrameOverlay", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            frameGo.transform.SetParent(troughParent, false);
            frameGo.GetComponent<LayoutElement>().ignoreLayout = true;
            var rt = (RectTransform)frameGo.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = frameGo.GetComponent<Image>();
            img.raycastTarget = false;
            img.sprite = TooltipSpriteAtlas.BarFrame;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
            img.pixelsPerUnitMultiplier = ppuMult;
        }

        private static void AttachSegmentBevelHighlight(Transform segTransform)
        {
            // Crisp bright top-edge specular gleam matching the mockup's beveled bar inlays
            GameObject topGlow = new("TopSpec", typeof(RectTransform), typeof(Image));
            topGlow.transform.SetParent(segTransform, false);
            var rt = (RectTransform)topGlow.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(0f, 1.5f);
            var img = topGlow.GetComponent<Image>();
            img.raycastTarget = false;
            img.sprite = TooltipSpriteAtlas.WhitePixel;
            img.color = new Color(1f, 0.97f, 0.90f, 0.56f);

            GameObject botShade = new("BotShade", typeof(RectTransform), typeof(Image));
            botShade.transform.SetParent(segTransform, false);
            var brt = (RectTransform)botShade.transform;
            brt.anchorMin = new Vector2(0f, 0f);
            brt.anchorMax = new Vector2(1f, 0f);
            brt.pivot = new Vector2(0.5f, 0f);
            brt.anchoredPosition = Vector2.zero;
            brt.sizeDelta = new Vector2(0f, 1.5f);
            var bimg = botShade.GetComponent<Image>();
            bimg.raycastTarget = false;
            bimg.sprite = TooltipSpriteAtlas.WhitePixel;
            bimg.color = new Color(0f, 0f, 0f, 0.52f);
        }

        private static void CreateCircularMedallion(Transform parent, string name, Sprite? icon, float socketSize, float iconSize, Color fillTint, Color rimTint)
            => CreateCircularMedallion(name, parent, icon, socketSize, iconSize, fillTint, rimTint);

        private static void CreateCircularMedallion(string name, Transform parent, Sprite? icon, float socketSize, float iconSize, Color fillTint, Color rimTint)
        {
            GameObject sockGo = new(name, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            sockGo.transform.SetParent(parent, false);
            var le = sockGo.GetComponent<LayoutElement>();
            le.preferredWidth = socketSize;
            le.preferredHeight = socketSize;
            le.minWidth = socketSize;
            le.minHeight = socketSize;

            var bgImg = sockGo.GetComponent<Image>();
            bgImg.raycastTarget = false;
            bgImg.sprite = TooltipSpriteAtlas.ArcCircle ?? TooltipSpriteAtlas.WhitePixel;
            bgImg.color = fillTint;
            bgImg.preserveAspect = true;

            if (TooltipSpriteAtlas.ArcRing != null)
            {
                GameObject rimGo = new("Rim", typeof(RectTransform), typeof(Image));
                rimGo.transform.SetParent(sockGo.transform, false);
                var rimRt = (RectTransform)rimGo.transform;
                rimRt.anchorMin = Vector2.zero;
                rimRt.anchorMax = Vector2.one;
                rimRt.offsetMin = Vector2.zero;
                rimRt.offsetMax = Vector2.zero;
                var rimImg = rimGo.GetComponent<Image>();
                rimImg.raycastTarget = false;
                rimImg.sprite = TooltipSpriteAtlas.ArcRing;
                rimImg.color = rimTint;
                rimImg.preserveAspect = true;
            }

            if (icon != null)
            {
                GameObject icoGo = new("Icon", typeof(RectTransform), typeof(Image));
                icoGo.transform.SetParent(sockGo.transform, false);
                var icoRt = (RectTransform)icoGo.transform;
                icoRt.anchorMin = new Vector2(0.5f, 0.5f);
                icoRt.anchorMax = new Vector2(0.5f, 0.5f);
                icoRt.pivot = new Vector2(0.5f, 0.5f);
                icoRt.anchoredPosition = Vector2.zero;
                icoRt.sizeDelta = new Vector2(iconSize, iconSize);
                var icoImg = icoGo.GetComponent<Image>();
                icoImg.raycastTarget = false;
                icoImg.sprite = icon;
                icoImg.color = ColLuminousIvory;
                icoImg.preserveAspect = true;
            }
        }

        private static void RenderBlockRow(BlockRowBlock block, Transform parent, TMP_FontAsset? font)
        {
            GameObject row = CreateHorizontalRow("BlockCompactRow", parent, spacing: 10f, childForceExpandWidth: false);
            row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;

            // 1) Direct Ivory Viking Shield Icon (no circular medallion wrapper so the shield silhouette is unmistakable)
            CreateIcon("BlockShieldIcon", row.transform, TooltipSpriteAtlas.StatBlockShield, 36f, Color.white);

            // 2) Proportional Cropped Painterly Block/Parry Trough
            bool hasParry = block.CanParry && block.ParryBonusBlock > 0;
            int parryTotal = hasParry ? Math.Max(block.BlockValue, block.ParryTotalBlock) : block.BlockValue;
            float fillFraction = TooltipLayoutMetrics.ComputeBarFillFraction(parryTotal, TooltipLayoutMetrics.BarHalfScaleBlock);
            const float blockTrackPx = 240f;
            const float blockInnerH = 20f;
            float fillPx = blockTrackPx * fillFraction;

            GameObject troughOuter = new("BlockTroughOuter", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            troughOuter.transform.SetParent(row.transform, false);
            var tLe = troughOuter.GetComponent<LayoutElement>();
            tLe.preferredHeight = 30f;
            tLe.minHeight = 30f;
            tLe.flexibleWidth = 1f;

            var tBg = troughOuter.GetComponent<Image>();
            tBg.raycastTarget = false;
            tBg.sprite = TooltipSpriteAtlas.WhitePixel;
            tBg.color = new Color(0.06f, 0.04f, 0.025f, 0.96f);

            var tHlg = troughOuter.GetComponent<HorizontalLayoutGroup>();
            tHlg.padding = new RectOffset(5, 5, 5, 5);
            tHlg.spacing = 0f;
            tHlg.childControlWidth = true;
            tHlg.childControlHeight = true;
            tHlg.childForceExpandWidth = false;
            tHlg.childForceExpandHeight = true;

            GameObject fillGroup = new("BlockTroughFill", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            fillGroup.transform.SetParent(troughOuter.transform, false);
            var fHlg = fillGroup.GetComponent<HorizontalLayoutGroup>();
            fHlg.spacing = 1.5f;
            fHlg.childControlWidth = true;
            fHlg.childControlHeight = true;
            fHlg.childForceExpandWidth = false;
            fHlg.childForceExpandHeight = true;
            fillGroup.GetComponent<LayoutElement>().flexibleWidth = Mathf.Max(0.01f, fillFraction);

            float blkShare = parryTotal > 0 ? ((float)block.BlockValue / parryTotal) : 1f;
            Texture2D? blkTex = TooltipSpriteAtlas.ResolveBarTexture("block");
            GameObject blkGo = new("BlockSeg", typeof(RectTransform), typeof(RawImage), typeof(LayoutElement));
            blkGo.transform.SetParent(fillGroup.transform, false);
            var blkRaw = blkGo.GetComponent<RawImage>();
            blkRaw.raycastTarget = false;
            if (blkTex != null)
            {
                blkRaw.texture = blkTex;
                blkRaw.color = Color.white;
                float nativeFullW = blockInnerH * ((float)blkTex.width / Math.Max(1f, blkTex.height));
                blkRaw.uvRect = new Rect(0f, 0f, Mathf.Clamp((fillPx * blkShare) / Math.Max(1f, nativeFullW), 0.04f, 1f), 1f);
            }
            else
            {
                blkRaw.texture = TooltipSpriteAtlas.WhitePixel.texture;
                blkRaw.color = ColBlockSlate;
            }
            var blkLe = blkGo.GetComponent<LayoutElement>();
            blkLe.minWidth = 6f;
            blkLe.preferredWidth = 0f;
            blkLe.flexibleWidth = Math.Max(1f, block.BlockValue);
            AttachSegmentBevelHighlight(blkGo.transform);

            if (hasParry)
            {
                float parShare = parryTotal > 0 ? ((float)block.ParryBonusBlock / parryTotal) : 0.5f;
                Texture2D? parTex = TooltipSpriteAtlas.ResolveBarTexture("parry");
                GameObject parGo = new("ParrySeg", typeof(RectTransform), typeof(RawImage), typeof(LayoutElement));
                parGo.transform.SetParent(fillGroup.transform, false);
                var parRaw = parGo.GetComponent<RawImage>();
                parRaw.raycastTarget = false;
                if (parTex != null)
                {
                    parRaw.texture = parTex;
                    parRaw.color = Color.white;
                    float nativeFullW = blockInnerH * ((float)parTex.width / Math.Max(1f, parTex.height));
                    parRaw.uvRect = new Rect(0f, 0f, Mathf.Clamp((fillPx * parShare) / Math.Max(1f, nativeFullW), 0.04f, 1f), 1f);
                }
                else
                {
                    parRaw.texture = TooltipSpriteAtlas.WhitePixel.texture;
                    parRaw.color = ColParryGold;
                }
                var parLe = parGo.GetComponent<LayoutElement>();
                parLe.minWidth = 6f;
                parLe.preferredWidth = 0f;
                parLe.flexibleWidth = Math.Max(1f, block.ParryBonusBlock);
                AttachSegmentBevelHighlight(parGo.transform);
            }

            if (1f - fillFraction > 0.01f)
            {
                GameObject emptyGo = new("BlockEmptySpacer", typeof(RectTransform), typeof(LayoutElement));
                emptyGo.transform.SetParent(troughOuter.transform, false);
                emptyGo.GetComponent<LayoutElement>().flexibleWidth = 1f - fillFraction;
            }

            AttachForgedBarFrameOverlay(troughOuter.transform, ppuMult: 3.0f);

            // 3) Absolute Block | Parry Readout Plaque (e.g. "66 | 132" or "66")
            GameObject readoutGo = new("BlockReadout", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup));
            readoutGo.transform.SetParent(row.transform, false);
            var rBg = readoutGo.GetComponent<Image>();
            rBg.raycastTarget = false;
            rBg.sprite = TooltipSpriteAtlas.WhitePixel;
            rBg.color = new Color(0.07f, 0.05f, 0.03f, 0.94f);
            var rHlg = readoutGo.GetComponent<HorizontalLayoutGroup>();
            rHlg.padding = new RectOffset(9, 9, 4, 4);
            rHlg.spacing = 5f;
            rHlg.childAlignment = TextAnchor.MiddleCenter;
            rHlg.childControlWidth = true;
            rHlg.childControlHeight = true;
            rHlg.childForceExpandWidth = false;
            rHlg.childForceExpandHeight = false;

            var bVal = CreateText("BlockValue", readoutGo.transform, block.BlockValue.ToString(CultureInfo.InvariantCulture), 14.5f, ColLuminousIvory, font, FontStyles.Bold);
            bVal.textWrappingMode = TextWrappingModes.NoWrap;
            if (hasParry)
            {
                var sep = CreateText("BlockSep", readoutGo.transform, "|", 14.5f, new Color(0.49f, 0.39f, 0.25f, 1f), font, FontStyles.Normal);
                sep.textWrappingMode = TextWrappingModes.NoWrap;
                var pVal = CreateText("ParryValue", readoutGo.transform, parryTotal.ToString(CultureInfo.InvariantCulture), 14.5f, ColGold, font, FontStyles.Bold);
                pVal.textWrappingMode = TextWrappingModes.NoWrap;
            }
            AttachForgedBarFrameOverlay(readoutGo.transform, ppuMult: 3.6f);
        }

        private static void RenderMetricGrid(MetricGridBlock grid, Transform parent, TMP_FontAsset? font)
        {
            IReadOnlyList<TooltipMetric> metrics = grid.GetOrderedMetrics();
            if (metrics.Count == 0) return;

            if (string.Equals(grid.Id, TooltipDocumentBuilder.CoreStatsBlockId, StringComparison.Ordinal) &&
                TryRenderFoodSummary(metrics, parent, font))
            {
                return;
            }

            if (!string.IsNullOrWhiteSpace(grid.Title))
            {
                CreateText("GridTitle", parent, grid.Title!, 12.5f, ColGold, font, FontStyles.Bold);
            }

            int cols = Math.Max(1, grid.Columns);
            for (int start = 0; start < metrics.Count; start += cols)
            {
                GameObject row = CreateHorizontalRow($"MetricRow_{start}", parent, spacing: 6f, childForceExpandWidth: true);
                int end = Math.Min(start + cols, metrics.Count);
                for (int i = start; i < end; i++)
                {
                    RenderMetricCell(metrics[i], row.transform, font);
                }

                // Fill trailing empty cells so column widths stay balanced
                for (int pad = end - start; pad < cols; pad++)
                {
                    GameObject empty = new("EmptyCell", typeof(RectTransform), typeof(LayoutElement));
                    empty.transform.SetParent(row.transform, false);
                    empty.GetComponent<LayoutElement>().flexibleWidth = 1f;
                }
            }
        }

        private static void RenderMetricCell(TooltipMetric metric, Transform parent, TMP_FontAsset? font)
        {
            GameObject cell = CreateCard("MetricCell", parent, padding: new RectOffset(8, 8, 6, 6), spacing: 3f);
            var cellLe = cell.AddComponent<LayoutElement>();
            cellLe.flexibleWidth = 1f;

            GameObject top = CreateHorizontalRow("MetricTop", cell.transform, spacing: 4f, childForceExpandWidth: false);
            top.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            Sprite? icon = TooltipSpriteAtlas.ResolveIcon(metric.IconId);
            if (icon != null)
            {
                CreateIcon("MetricIcon", top.transform, icon, 13f, Color.white);
            }
            CreateText("MetricLabel", top.transform, metric.Label, 11f, ColMuted, font);

            GameObject valRow = CreateHorizontalRow("MetricValueRow", cell.transform, spacing: 5f, childForceExpandWidth: false);
            valRow.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            CreateText("MetricValue", valRow.transform, metric.Value, 13f, ToneColor(metric.Tone), font, FontStyles.Bold);

            if (!string.IsNullOrWhiteSpace(metric.InlineBadge))
            {
                Sprite? badgeIcon = TooltipSpriteAtlas.ResolveIcon(metric.InlineBadgeIconId);
                CreateBadge("InlineBadge", valRow.transform, badgeIcon, metric.InlineBadge!, ColPositive, font, 10f);
            }

            if (!string.IsNullOrWhiteSpace(metric.SubText))
            {
                CreateText("MetricSub", cell.transform, metric.SubText!, 10.5f, ColMuted, font);
            }
        }

        private static bool TryRenderFoodSummary(IReadOnlyList<TooltipMetric> metrics, Transform parent, TMP_FontAsset? font)
        {
            var barEntries = new List<(TooltipMetric metric, float numVal, Color color)>();
            TooltipMetric? hpRegen = null;
            var specials = new List<TooltipMetric>();
            TooltipMetric? duration = null;

            for (int i = 0; i < metrics.Count; i++)
            {
                var m = metrics[i];
                if (m == null) continue;
                string iconKey = (m.IconId ?? string.Empty).Trim().ToLowerInvariant();
                if (iconKey is "health" or "stamina" or "eitr")
                {
                    float num = ParseLeadingFloat(m.Value);
                    if (num > 0f)
                    {
                        Color col = iconKey == "health" ? ColFoodHealth : (iconKey == "eitr" ? ColFoodEitr : ColFoodStamina);
                        barEntries.Add((m, num, col));
                        continue;
                    }
                }

                if (iconKey == "hp_regen")
                {
                    hpRegen = m;
                }
                else if (iconKey == "duration")
                {
                    duration = m;
                }
                else
                {
                    specials.Add(m);
                }
            }

            if (barEntries.Count == 0) return false;

            GameObject foodCol = CreateVerticalColumn("FoodSummary", parent, spacing: 12f, flexibleWidth: 1f);

            // 1. Forged Bronze Inlaid Food Trough (Health | Stamina | Eitr) scaled by pure x / (x + c)
            float sum = 0f;
            for (int i = 0; i < barEntries.Count; i++) sum += barEntries[i].numVal;
            float fillFraction = TooltipLayoutMetrics.ComputeBarFillFraction(sum, TooltipLayoutMetrics.BarHalfScaleFood);
            const float foodTrackWidthPx = 420f;
            const float foodInnerH = 22f;
            float fillPx = foodTrackWidthPx * fillFraction;

            GameObject troughOuter = new("FoodTroughOuter", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            troughOuter.transform.SetParent(foodCol.transform, false);
            var troughLe = troughOuter.GetComponent<LayoutElement>();
            troughLe.preferredHeight = 32f;
            troughLe.minHeight = 32f;
            troughLe.flexibleHeight = 0f;

            var troughBg = troughOuter.GetComponent<Image>();
            troughBg.raycastTarget = false;
            troughBg.sprite = TooltipSpriteAtlas.WhitePixel;
            troughBg.color = new Color(0.06f, 0.04f, 0.025f, 0.96f);

            var troughHlg = troughOuter.GetComponent<HorizontalLayoutGroup>();
            troughHlg.padding = new RectOffset(5, 5, 5, 5);
            troughHlg.spacing = 0f;
            troughHlg.childControlWidth = true;
            troughHlg.childControlHeight = true;
            troughHlg.childForceExpandWidth = false;
            troughHlg.childForceExpandHeight = true;

            GameObject fillGroup = new("FoodTroughFill", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            fillGroup.transform.SetParent(troughOuter.transform, false);
            var fillHlg = fillGroup.GetComponent<HorizontalLayoutGroup>();
            fillHlg.spacing = 1.5f;
            fillHlg.childControlWidth = true;
            fillHlg.childControlHeight = true;
            fillHlg.childForceExpandWidth = false;
            fillHlg.childForceExpandHeight = true;
            fillGroup.GetComponent<LayoutElement>().flexibleWidth = Mathf.Max(0.01f, fillFraction);

            for (int i = 0; i < barEntries.Count; i++)
            {
                var entry = barEntries[i];
                float share = sum > 0.01f ? (entry.numVal / sum) : 1f;
                float estSegPx = fillPx * share;
                Texture2D? barTex = TooltipSpriteAtlas.ResolveBarTexture(entry.metric.IconId);

                GameObject segGo = new($"FoodSeg_{i}", typeof(RectTransform), typeof(RawImage), typeof(LayoutElement));
                segGo.transform.SetParent(fillGroup.transform, false);
                var raw = segGo.GetComponent<RawImage>();
                raw.raycastTarget = false;
                if (barTex != null)
                {
                    raw.texture = barTex;
                    raw.color = Color.white;
                    float nativeFullW = foodInnerH * ((float)barTex.width / Math.Max(1f, barTex.height));
                    raw.uvRect = new Rect(0f, 0f, Mathf.Clamp(estSegPx / Math.Max(1f, nativeFullW), 0.04f, 1f), 1f);
                }
                else
                {
                    raw.texture = TooltipSpriteAtlas.WhitePixel.texture;
                    raw.color = entry.color;
                }

                var segLe = segGo.GetComponent<LayoutElement>();
                segLe.minWidth = 6f;
                segLe.preferredWidth = 0f;
                segLe.flexibleWidth = entry.numVal;

                AttachSegmentBevelHighlight(segGo.transform);
            }

            if (1f - fillFraction > 0.01f)
            {
                GameObject emptyGo = new("FoodEmptySpacer", typeof(RectTransform), typeof(LayoutElement));
                emptyGo.transform.SetParent(troughOuter.transform, false);
                emptyGo.GetComponent<LayoutElement>().flexibleWidth = 1f - fillFraction;
            }

            AttachForgedBarFrameOverlay(troughOuter.transform, ppuMult: 3.0f);

            // 1b. Single-row 1xN Color-Filled Circular Medallions directly underneath the food trough
            int entryCount = barEntries.Count;
            float socketSize = entryCount >= 3 ? 24f : 28f;
            float iconSize = entryCount >= 3 ? 17f : 20f;
            float valFontSize = entryCount >= 3 ? 15f : 17.5f;
            float itemGap = entryCount >= 3 ? 12f : 16f;

            GameObject railRow = CreateHorizontalRow("FoodMedallionRail", foodCol.transform, spacing: itemGap, childForceExpandWidth: false);
            railRow.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;

            for (int i = 0; i < entryCount; i++)
            {
                var entry = barEntries[i];
                GameObject itemGo = CreateHorizontalRow($"FoodMed_{i}", railRow.transform, spacing: 6f, childForceExpandWidth: false);
                itemGo.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;

                Color elemCol = entry.color;
                Color deepCol = new Color(elemCol.r * 0.42f, elemCol.g * 0.42f, elemCol.b * 0.42f, 0.92f);
                CreateCircularMedallion($"FoodMedSocket_{i}", itemGo.transform, TooltipSpriteAtlas.ResolveIcon(entry.metric.IconId), socketSize, iconSize, deepCol, elemCol);

                var valTmp = CreateText("FoodMedValue", itemGo.transform, entry.metric.Value, valFontSize, ColLuminousIvory, font, FontStyles.Bold);
                valTmp.textWrappingMode = TextWrappingModes.NoWrap;
                ApplyEngravedOutline(valTmp, 0.14f, ColEngravedOutline);
            }

            // 2. Row 1 below bar: HP Regen + Special (wheat icon marks nourishing)
            if (hpRegen != null || specials.Count > 0)
            {
                GameObject midRow = CreateHorizontalRow("FoodMidRow", foodCol.transform, spacing: 14f, childForceExpandWidth: false);
                midRow.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;

                if (hpRegen != null)
                {
                    CreateInlineStat("FoodHpRegen", midRow.transform, TooltipSpriteAtlas.ResolveIcon(hpRegen.IconId), TooltipLayoutMetrics.StatIconSize, hpRegen.Value, ColLuminousIvory, font, TooltipLayoutMetrics.StatFontSize, FontStyles.Bold);
                }

                for (int i = 0; i < specials.Count; i++)
                {
                    var sp = specials[i];
                    string spText = string.IsNullOrWhiteSpace(sp.Label) ? sp.Value : $"{sp.Value} {sp.Label}";
                    CreateInlineStat($"FoodSpecial_{i}", midRow.transform, TooltipSpriteAtlas.ResolveIcon(sp.IconId), TooltipLayoutMetrics.StatIconSize, spText, ColGold, font, TooltipLayoutMetrics.StatFontSize, FontStyles.Bold);
                }
            }

            // 3. Row 2 below: Duration (always on its own safe row so long special stats never collide)
            if (duration != null)
            {
                GameObject durRow = CreateHorizontalRow("FoodDurationRow", foodCol.transform, spacing: 8f, childForceExpandWidth: false);
                durRow.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
                CreateInlineStat("FoodDuration", durRow.transform, TooltipSpriteAtlas.ResolveIcon(duration.IconId), TooltipLayoutMetrics.StatIconSize, duration.Value, ColLuminousIvory, font, TooltipLayoutMetrics.StatFontSize, FontStyles.Bold);
            }

            return true;
        }

        private static float ParseLeadingFloat(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return 0f;
            string s = text!.Trim();
            int end = 0;
            while (end < s.Length && (char.IsDigit(s[end]) || s[end] == '.' || (end == 0 && (s[end] == '+' || s[end] == '-'))))
            {
                end++;
            }
            return end > 0 && float.TryParse(s.Substring(0, end), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : 0f;
        }

        private static void RenderGroupCard(GroupCardBlock group, Transform parent, TMP_FontAsset? font, bool isExtended, float compassMaxMeters)
        {
            GameObject card = CreateCard("GroupCard", parent, padding: new RectOffset(10, 10, 8, 8), spacing: 5f);
            GameObject header = CreateHorizontalRow("GroupHeader", card.transform, spacing: 6f, childForceExpandWidth: false);
            Sprite? icon = TooltipSpriteAtlas.ResolveIcon(group.IconId);
            if (icon != null)
            {
                CreateIcon("GroupIcon", header.transform, icon, 14f, Color.white);
            }
            var title = CreateText("GroupTitle", header.transform, group.Title, 12.5f, ToneColor(group.Tone), font, FontStyles.Bold);
            title.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            if (!string.IsNullOrWhiteSpace(group.Badge))
            {
                CreateBadge("GroupBadge", header.transform, null, group.Badge!, ColAmber, font, 10.5f);
            }

            IReadOnlyList<TooltipBlock> children = group.GetVisibleChildren(isExtended);
            for (int i = 0; i < children.Count; i++)
            {
                RenderBlock(children[i], card.transform, font, isExtended, compassMaxMeters);
            }
        }

        private static void RenderCallout(CalloutBlock callout, Transform parent, TMP_FontAsset? font)
        {
            // Carved dark-bronze recessed plaque with a clean left accent bar (no redundant right-side tag pill)
            GameObject plaque = new("CalloutPlaque", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup));
            plaque.transform.SetParent(parent, false);
            var pImg = plaque.GetComponent<Image>();
            pImg.raycastTarget = false;
            pImg.sprite = TooltipSpriteAtlas.WhitePixel;
            pImg.color = new Color(0.05f, 0.035f, 0.02f, 0.56f);

            var pHlg = plaque.GetComponent<HorizontalLayoutGroup>();
            pHlg.padding = new RectOffset(0, 10, 0, 0);
            pHlg.spacing = 10f;
            pHlg.childControlWidth = true;
            pHlg.childControlHeight = true;
            pHlg.childForceExpandWidth = false;
            pHlg.childForceExpandHeight = true;

            Color accentColor = callout.Tone is TooltipTone.Danger or TooltipTone.Positive or TooltipTone.Magic
                ? ToneColor(callout.Tone)
                : ColGold;

            GameObject accentBar = new("AccentBar", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            accentBar.transform.SetParent(plaque.transform, false);
            var barImg = accentBar.GetComponent<Image>();
            barImg.raycastTarget = false;
            barImg.sprite = TooltipSpriteAtlas.WhitePixel;
            barImg.color = accentColor;
            var barLe = accentBar.GetComponent<LayoutElement>();
            barLe.preferredWidth = 3f;
            barLe.minWidth = 3f;
            barLe.flexibleWidth = 0f;

            GameObject container = CreateVerticalColumn("CalloutBlock", plaque.transform, spacing: 4f, flexibleWidth: 1f);
            container.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(0, 0, 7, 7);

            GameObject header = CreateHorizontalRow("CalloutHeader", container.transform, spacing: 6f, childForceExpandWidth: false);
            header.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;

            Sprite? icon = TooltipSpriteAtlas.ResolveIcon(callout.IconId);
            if (icon != null)
            {
                CreateIcon("CalloutIcon", header.transform, icon, 18f, Color.white);
            }

            var title = CreateText("CalloutTitle", header.transform, callout.Title, 14.5f, accentColor, font, FontStyles.Bold);
            title.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            if (!string.IsNullOrWhiteSpace(callout.Body))
            {
                var body = CreateText("CalloutBody", container.transform, callout.Body, TooltipLayoutMetrics.FlavorFontSize, ColParchment, font);
                body.textWrappingMode = TextWrappingModes.Normal;
            }
        }

        private static void RenderMatrix(MatrixBlock matrix, Transform parent, TMP_FontAsset? font)
        {
            GameObject card = CreateCard("MatrixCard", parent, padding: new RectOffset(10, 10, 8, 8), spacing: 4f);
            if (!string.IsNullOrWhiteSpace(matrix.Title))
            {
                CreateText("MatrixTitle", card.transform, matrix.Title!, 12.5f, ColGold, font, FontStyles.Bold);
            }

            for (int i = 0; i < matrix.Rows.Count; i++)
            {
                var r = matrix.Rows[i];
                if (r == null) continue;
                GameObject row = CreateHorizontalRow($"MatrixRow_{i}", card.transform, spacing: 6f, childForceExpandWidth: false);
                var lbl = CreateText("RowLabel", row.transform, r.RowLabel, 11.5f, ToneColor(r.Tone), font);
                lbl.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
                if (r.Cells.Count > 0)
                {
                    CreateText("RowCells", row.transform, string.Join(" · ", r.Cells), 11.5f, ColParchment, font);
                }
            }
        }

        private static void RenderTextBlock(TextBlock text, Transform parent, TMP_FontAsset? font)
        {
            var tmp = CreateText("TextBlock", parent, text.Text, TooltipLayoutMetrics.BodyFontSize, ToneColor(text.Tone), font, text.Italic ? FontStyles.Italic : FontStyles.Normal);
            tmp.textWrappingMode = TextWrappingModes.Normal;
        }

        private static void RenderCarvedDivider(Transform parent)
        {
            GameObject divGo = new("CarvedDivider", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            divGo.transform.SetParent(parent, false);
            var le = divGo.GetComponent<LayoutElement>();
            le.preferredHeight = TooltipLayoutMetrics.CarvedDividerHeight;
            le.minHeight = TooltipLayoutMetrics.CarvedDividerHeight;
            le.flexibleHeight = 0f;
            var img = divGo.GetComponent<Image>();
            img.raycastTarget = false;
            if (TooltipSpriteAtlas.DividerCarved != null)
            {
                img.sprite = TooltipSpriteAtlas.DividerCarved;
                img.type = Image.Type.Simple;
                img.preserveAspect = true;
                img.color = Color.white;
            }
            else
            {
                img.sprite = TooltipSpriteAtlas.WhitePixel;
                img.type = Image.Type.Simple;
                img.color = new Color(0.45f, 0.33f, 0.20f, 0.45f);
            }
        }

        private static void RenderFooter(TooltipDocument doc, Transform parent, TMP_FontAsset? font, bool isExtended)
        {
            bool showHint = !isExtended && doc.HasExtendedContent() && !string.IsNullOrWhiteSpace(doc.Footer.Hint);

            // Footer sits directly inside the wider flat bottom timber rail between the bottom bronze brackets
            GameObject footerRow = CreateHorizontalRow("Footer", parent, spacing: 8f, childForceExpandWidth: false);
            var footerLe = footerRow.AddComponent<LayoutElement>();
            footerLe.preferredHeight = TooltipLayoutMetrics.FooterRailHeight;
            footerLe.minHeight = TooltipLayoutMetrics.FooterRailHeight;
            footerLe.flexibleHeight = 0f;
            var footerHlg = footerRow.GetComponent<HorizontalLayoutGroup>();
            footerHlg.childAlignment = TextAnchor.MiddleCenter;
            footerHlg.padding = new RectOffset(28, 28, 18, 0);

            if (doc.Footer.Metrics.Count == 0 && !showHint) return;

            // Evenly distribute footer items across the bottom timber rail
            AddFlexibleSpacer(footerRow.transform);
            for (int i = 0; i < doc.Footer.Metrics.Count; i++)
            {
                var m = doc.Footer.Metrics[i];
                if (m == null) continue;
                GameObject item = CreateHorizontalRow($"FooterMetric_{i}", footerRow.transform, spacing: 7f, childForceExpandWidth: false);
                item.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
                Sprite? icon = TooltipSpriteAtlas.ResolveIcon(m.IconId);
                if (icon != null)
                {
                    CreateIcon("FooterIcon", item.transform, icon, TooltipLayoutMetrics.FooterIconSize, Color.white);
                }
                CreateText("FooterVal", item.transform, m.Value, TooltipLayoutMetrics.FooterFontSize, ColLuminousIvory, font, FontStyles.Bold);
                AddFlexibleSpacer(footerRow.transform);
            }

            if (showHint)
            {
                CreateText("ExpandHint", footerRow.transform, doc.Footer.Hint!, TooltipLayoutMetrics.FooterFontSize, ColMuted, font, FontStyles.Italic);
                AddFlexibleSpacer(footerRow.transform);
            }
        }

        private static GameObject CreateCard(string name, Transform parent, RectOffset padding, float spacing)
        {
            GameObject go = new(name, typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            ApplyNineSlice(img, TooltipSpriteAtlas.CardBg, ColCardBg);

            var vlg = go.GetComponent<VerticalLayoutGroup>();
            vlg.padding = padding;
            vlg.spacing = spacing;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            return go;
        }

        private static GameObject CreateHorizontalRow(string name, Transform parent, float spacing, bool childForceExpandWidth)
        {
            GameObject go = new(name, typeof(RectTransform), typeof(HorizontalLayoutGroup));
            go.transform.SetParent(parent, false);
            var hlg = go.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = spacing;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = childForceExpandWidth;
            hlg.childForceExpandHeight = false;
            return go;
        }

        private static GameObject CreateVerticalColumn(string name, Transform parent, float spacing, float flexibleWidth)
        {
            GameObject go = new(name, typeof(RectTransform), typeof(VerticalLayoutGroup));
            go.transform.SetParent(parent, false);
            if (flexibleWidth > 0f)
            {
                go.AddComponent<LayoutElement>().flexibleWidth = flexibleWidth;
            }
            var vlg = go.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = spacing;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            return go;
        }

        private static void CreateInlineStat(string name, Transform parent, Sprite? icon, float iconSize, string label, Color textColor, TMP_FontAsset? font, float fontSize, FontStyles style = FontStyles.Normal)
        {
            GameObject go = CreateHorizontalRow(name, parent, spacing: 5f, childForceExpandWidth: false);
            go.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;

            if (icon != null)
            {
                CreateIcon("StatIcon", go.transform, icon, iconSize, Color.white);
            }

            CreateText("StatText", go.transform, label, fontSize, textColor, font, style);
        }

        private static TMP_FontAsset? GetTooltipFont()
        {
            if (_cachedSerifFont != null) return _cachedSerifFont;

            try
            {
                var fonts = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
                for (int i = 0; i < fonts.Length; i++)
                {
                    TMP_FontAsset f = fonts[i];
                    if (f == null || string.IsNullOrEmpty(f.name)) continue;
                    if (f.name.IndexOf("Norse", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    if (f.name.IndexOf("AveriaSerifLibre", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        _cachedSerifFont = f;
                        return _cachedSerifFont;
                    }
                }
            }
            catch
            {
                // Non-fatal in headless test environments
            }

            return VikingHubTheme.GetValheimFont() ?? TMP_Settings.defaultFontAsset;
        }

        private static void CreateBadge(string name, Transform parent, Sprite? icon, string label, Color textColor, TMP_FontAsset? font, float fontSize)
        {
            GameObject go = new(name, typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup));
            go.transform.SetParent(parent, false);
            var bg = go.GetComponent<Image>();
            bg.raycastTarget = false;
            ApplyNineSlice(bg, TooltipSpriteAtlas.BadgeBg, ColBadgeBg);

            var hlg = go.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(6, 6, 2, 2);
            hlg.spacing = 4f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            if (icon != null)
            {
                CreateIcon("BadgeIcon", go.transform, icon, fontSize + 1f, Color.white);
            }

            CreateText("BadgeText", go.transform, label, fontSize, textColor, font, FontStyles.Bold);
        }

        private static Image CreateIcon(string name, Transform parent, Sprite? sprite, float size, Color tint)
        {
            GameObject go = new(name, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var le = go.GetComponent<LayoutElement>();
            le.preferredWidth = size;
            le.preferredHeight = size;
            le.minWidth = size;
            le.minHeight = size;

            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            img.sprite = sprite ?? TooltipSpriteAtlas.WhitePixel;
            img.color = tint;
            img.preserveAspect = true;
            return img;
        }

        private static TMP_Text CreateText(string name, Transform parent, string text, float fontSize, Color color, TMP_FontAsset? font, FontStyles style = FontStyles.Normal)
        {
            GameObject go = new(name, typeof(RectTransform));
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            if (font != null)
            {
                tmp.font = font;
            }
            tmp.raycastTarget = false;
            tmp.text = text ?? string.Empty;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.fontStyle = style;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            go.SetActive(true);
            return tmp;
        }

        private static void ApplyEngravedOutline(TMP_Text tmp, float width, Color32 color)
        {
            if (tmp == null) return;
            try
            {
                // Use a clean UI Shadow instead of TMP outlineWidth (which erodes glyph stroke thickness!)
                var shadow = tmp.gameObject.GetComponent<Shadow>() ?? tmp.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0.04f, 0.025f, 0.015f, 0.88f);
                shadow.effectDistance = new Vector2(1.2f, -1.5f);
            }
            catch
            {
                // Non-fatal in headless test environments
            }
        }

        private static void AddFlexibleSpacer(Transform parent)
        {
            GameObject go = new("Spacer", typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().flexibleWidth = 1f;
        }

        private static void ApplyNineSlice(Image img, Sprite? sprite, Color fallbackColor)
        {
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = Image.Type.Sliced;
                img.color = Color.white;
            }
            else
            {
                img.sprite = TooltipSpriteAtlas.WhitePixel;
                img.type = Image.Type.Simple;
                img.color = fallbackColor;
            }
        }

        private static string FormatDamageRange(float min, float max)
        {
            string minStr = Math.Round(min, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture);
            string maxStr = Math.Round(max, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture);
            return string.Equals(minStr, maxStr, StringComparison.Ordinal) ? minStr : $"{minStr}–{maxStr}";
        }

        private static Color AttackPillToneColor(TooltipTone tone)
        {
            return tone switch
            {
                TooltipTone.Positive => new Color32(0xD4, 0xE8, 0xC4, 0xFF),
                TooltipTone.Danger => new Color32(0xE8, 0xB7, 0xA6, 0xFF),
                TooltipTone.Accent => new Color32(0xF5, 0xE0, 0xA8, 0xFF),
                TooltipTone.Magic => new Color32(0xDF, 0xD2, 0xFA, 0xFF),
                _ => ColLuminousIvory
            };
        }

        private static Color ToneColor(TooltipTone tone)
        {
            return tone switch
            {
                TooltipTone.Accent => ColAmber,
                TooltipTone.Positive => ColPositive,
                TooltipTone.Warning => ColGold,
                TooltipTone.Danger => ColDanger,
                TooltipTone.Magic => ColMagic,
                TooltipTone.Muted => ColMuted,
                _ => ColParchment
            };
        }

        private static Color ParseHex(string? hex, Color fallback)
        {
            if (!string.IsNullOrWhiteSpace(hex) && ColorUtility.TryParseHtmlString(hex, out Color parsed))
            {
                return parsed;
            }
            return fallback;
        }

        private static Color ToColor(HubColor c) => new(c.R / 255f, c.G / 255f, c.B / 255f, c.A / 255f);
    }
}
