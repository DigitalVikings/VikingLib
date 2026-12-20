using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using VikingLib.UI.Tooltip.Model;

namespace TooltipPreviewer
{
    public sealed class PreviewItemPayload
    {
        public string PrefabId { get; init; } = string.Empty;
        public string DisplayName { get; init; } = string.Empty;
        public string Category { get; init; } = string.Empty;
        public string ArchetypeName { get; init; } = string.Empty;
        public string? IconDataUri { get; init; }
        public Dictionary<string, TooltipDocument> DocumentsByMask { get; init; } = new();
    }

    public static class HtmlPreviewGenerator
    {
        private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();

        private static JsonSerializerOptions CreateJsonOptions()
        {
            var opts = new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                WriteIndented = false,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
            };
            opts.Converters.Add(new JsonStringEnumConverter());
            opts.Converters.Add(new TooltipBlockJsonConverter());
            return opts;
        }

        private static string? ResolveProjectDirectory()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "TooltipPreviewer.csproj")))
                {
                    return dir.FullName;
                }
                dir = dir.Parent;
            }

            if (File.Exists(Path.Combine(Directory.GetCurrentDirectory(), "TooltipPreviewer.csproj")))
            {
                return Directory.GetCurrentDirectory();
            }

            return null;
        }

        private static string? ResolveIconsDirectory(string? projectDir)
        {
            if (!string.IsNullOrEmpty(projectDir))
            {
                var candidate = Path.Combine(projectDir, "icons");
                if (Directory.Exists(candidate)) return candidate;
            }

            var cwdIcons = Path.Combine(Directory.GetCurrentDirectory(), "icons");
            return Directory.Exists(cwdIcons) ? cwdIcons : null;
        }

        private static string? ResolveAssetsDirectory(string? projectDir)
        {
            if (!string.IsNullOrEmpty(projectDir))
            {
                var candidate = Path.GetFullPath(Path.Combine(projectDir, "..", "..", "assets"));
                if (Directory.Exists(candidate)) return candidate;
            }

            var cwdAssets = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "VikingLib", "assets"));
            return Directory.Exists(cwdAssets) ? cwdAssets : null;
        }

        private static Dictionary<string, string> LoadEmbeddedSprites(string? assetsDir)
        {
            var sprites = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(assetsDir) || !Directory.Exists(assetsDir))
            {
                return sprites;
            }

            var iconsSubdir = Path.Combine(assetsDir, "icons");
            if (Directory.Exists(iconsSubdir))
            {
                foreach (var pattern in new[] { "stat_*.png", "elem_*.png" })
                {
                    foreach (var file in Directory.EnumerateFiles(iconsSubdir, pattern))
                    {
                        var key = Path.GetFileNameWithoutExtension(file);
                        sprites[key] = ToPngDataUri(file);
                    }
                }
            }

            var uiSubdir = Path.Combine(assetsDir, "ui");
            if (Directory.Exists(uiSubdir))
            {
                foreach (var uiFile in new[]
                {
                    "panel_outer.png",
                    "tooltip_panel_wood.png",
                    "tooltip_frame_hollow.png",
                    "tooltip_wood_slab.png",
                    "tooltip_icon_socket.png",
                    "tooltip_bar_frame.png",
                    "tooltip_divider_carved.png",
                    "tooltip_divider_knotwork.png",
                    "card_bg.png",
                    "bar_track.png",
                    "bar_fill.png",
                    "tooltip_bar_fill_white.png",
                    "tooltip_rock_button.png",
                    "divider.png",
                    "badge_bg.png",
                    "tooltip_arc_circle.png",
                    "tooltip_arc_glow.png",
                    "tooltip_arc_ring.png"
                })
                {
                    var fullPath = Path.Combine(uiSubdir, uiFile);
                    if (File.Exists(fullPath))
                    {
                        var key = Path.GetFileNameWithoutExtension(fullPath);
                        sprites[key] = ToPngDataUri(fullPath);
                    }
                }

                var barsSubdir = Path.Combine(uiSubdir, "bars");
                if (Directory.Exists(barsSubdir))
                {
                    foreach (var file in Directory.EnumerateFiles(barsSubdir, "bar_*.png"))
                    {
                        var key = Path.GetFileNameWithoutExtension(file);
                        sprites[key] = ToPngDataUri(file);
                    }
                }
            }

            return sprites;
        }

        private static string ToPngDataUri(string filePath)
        {
            var bytes = File.ReadAllBytes(filePath);
            return $"data:image/png;base64,{Convert.ToBase64String(bytes)}";
        }

        private static string? TryLoadIconDataUri(string? iconsDir, string prefabId)
        {
            if (string.IsNullOrEmpty(iconsDir) || string.IsNullOrEmpty(prefabId)) return null;

            var exactPath = Path.Combine(iconsDir, $"{prefabId}.png");
            string? foundPath = File.Exists(exactPath) ? exactPath : null;
            if (foundPath == null)
            {
                foundPath = Directory.EnumerateFiles(iconsDir, "*.png")
                    .FirstOrDefault(f => string.Equals(
                        Path.GetFileNameWithoutExtension(f),
                        prefabId,
                        StringComparison.OrdinalIgnoreCase));
            }

            if (foundPath == null) return null;
            return ToPngDataUri(foundPath);
        }

        public static string GenerateHtml(
            IReadOnlyList<TestItemInstance> items,
            IReadOnlyList<INamedPreviewContributor> contributors)
        {
            var projectDir = ResolveProjectDirectory();
            var iconsDir = ResolveIconsDirectory(projectDir);
            var assetsDir = ResolveAssetsDirectory(projectDir);
            var sprites = LoadEmbeddedSprites(assetsDir);

            var payloads = new List<PreviewItemPayload>(items.Count);
            int maskCount = 1 << contributors.Count;

            foreach (var inst in items)
            {
                var def = PrefabCatalog.GetRequired(inst.Prefab);
                var archetype = ArchetypeRegistry.Resolve(def);
                var docsByMask = new Dictionary<string, TooltipDocument>();

                for (int mask = 0; mask < maskCount; mask++)
                {
                    var doc = archetype.BuildTooltip(inst, def);
                    var subject = new TooltipItemSubject(inst, def);
                    var ctx = new TooltipContext(
                        subject: subject,
                        subjectKind: "item",
                        subjectId: def.PrefabId,
                        isExtended: true);

                    var activeContribs = new List<INamedPreviewContributor>();
                    for (int i = 0; i < contributors.Count; i++)
                    {
                        if ((mask & (1 << i)) != 0)
                        {
                            activeContribs.Add(contributors[i]);
                        }
                    }

                    foreach (var contrib in activeContribs.OrderBy(c => c.Priority))
                    {
                        if (contrib.CanContribute(ctx))
                        {
                            contrib.Contribute(doc, ctx);
                        }
                    }

                    docsByMask[mask.ToString()] = doc;
                }

                payloads.Add(new PreviewItemPayload
                {
                    PrefabId = def.PrefabId,
                    DisplayName = def.DisplayName,
                    Category = def.Category.ToString(),
                    ArchetypeName = archetype.GetType().Name,
                    IconDataUri = TryLoadIconDataUri(iconsDir, def.PrefabId),
                    DocumentsByMask = docsByMask
                });
            }

            var genealogy = GenealogyCatalog.BuildFromCatalog(projectDir ?? Directory.GetCurrentDirectory(), iconsDir);

            var dataJson = JsonSerializer.Serialize(new
            {
                contributors = contributors.Select((c, idx) => new { id = c.Id, name = c.DisplayName, bit = 1 << idx }),
                sprites,
                items = payloads,
                genealogy
            }, JsonOptions);

            return BuildHtmlTemplate(dataJson, sprites);
        }

        private static string BuildHtmlTemplate(string dataJson, IReadOnlyDictionary<string, string> sprites)
        {
            static string CssUrl(IReadOnlyDictionary<string, string> map, string key) =>
                map.TryGetValue(key, out var uri) && !string.IsNullOrEmpty(uri) ? $"url('{uri}')" : "none";

            var panelOuterCss = CssUrl(sprites, "panel_outer");
            var panelWoodCss = CssUrl(sprites, "tooltip_panel_wood");
            var frameHollowCss = CssUrl(sprites, "tooltip_frame_hollow");
            var woodSlabCss = CssUrl(sprites, "tooltip_wood_slab");
            var iconSocketCss = CssUrl(sprites, "tooltip_icon_socket");
            var barFrameCss = CssUrl(sprites, "tooltip_bar_frame");
            var dividerCarvedCss = CssUrl(sprites, "tooltip_divider_carved");
            var dividerKnotworkCss = CssUrl(sprites, "tooltip_divider_knotwork");
            var cardBgCss = CssUrl(sprites, "card_bg");
            var barTrackCss = CssUrl(sprites, "bar_track");
            var barFillCss = CssUrl(sprites, "bar_fill");
            var barFillWhiteCss = CssUrl(sprites, "tooltip_bar_fill_white");
            var rockButtonCss = CssUrl(sprites, "tooltip_rock_button");
            var dividerCss = CssUrl(sprites, "divider");
            var badgeBgCss = CssUrl(sprites, "badge_bg");

            var sb = new StringBuilder(32768);
            sb.Append(@"<!DOCTYPE html>
<html lang=""en"">
<head>
<meta charset=""utf-8"" />
<meta name=""viewport"" content=""width=device-width, initial-scale=1.0"" />
<title>VikingLib TooltipDocument Previewer</title>
<style>
  :root {
    --peat-backdrop: #0F0D0A;
    --dark-wood: #140F0D;
    --panel-wood: #1F1712;
    --card-wood: #241C14;
    --button-normal: #291F17;
    --button-hover: #423324;
    --bronze-border: rgba(107, 82, 51, 0.72);
    --bronze-rule: rgba(122, 92, 56, 0.85);
    --norse-amber: #E5A93C;
    --norse-gold: #F5C251;
    --parchment: #F2EBE0;
    --muted-parchment: #B8A99A;
    --subtle-text: #9A8D80;

    --tone-neutral: #F2EBE0;
    --tone-accent: #E5A93C;
    --tone-positive: #7BC96F;
    --tone-warning: #E5A93C;
    --tone-danger: #E06C60;
    --tone-magic: #7EC8E3;
    --tone-muted: #9A8D80;

    --dmg-slash-text: #d8dce2;
    --dmg-spirit-text: #67d4f2;
    --dmg-pierce-text: #e0b973;
    --dmg-poison-text: #7ed957;
    --dmg-blunt-text: #c9a882;

    --sprite-panel-outer: ");
            sb.Append(panelOuterCss);
            sb.Append(@";
    --sprite-panel-wood: ");
            sb.Append(panelWoodCss);
            sb.Append(@";
    --sprite-frame-hollow: ");
            sb.Append(frameHollowCss);
            sb.Append(@";
    --sprite-wood-slab: ");
            sb.Append(woodSlabCss);
            sb.Append(@";
    --sprite-icon-socket: ");
            sb.Append(iconSocketCss);
            sb.Append(@";
    --sprite-bar-frame: ");
            sb.Append(barFrameCss);
            sb.Append(@";
    --sprite-divider-carved: ");
            sb.Append(dividerCarvedCss);
            sb.Append(@";
    --sprite-divider-knotwork: ");
            sb.Append(dividerKnotworkCss);
            sb.Append(@";
    --sprite-card-bg: ");
            sb.Append(cardBgCss);
            sb.Append(@";
    --sprite-bar-track: ");
            sb.Append(barTrackCss);
            sb.Append(@";
    --sprite-bar-fill: ");
            sb.Append(barFillCss);
            sb.Append(@";
    --sprite-bar-fill-white: ");
            sb.Append(barFillWhiteCss);
            sb.Append(@";
    --sprite-rock-button: ");
            sb.Append(rockButtonCss);
            sb.Append(@";
    --sprite-divider: ");
            sb.Append(dividerCss);
            sb.Append(@";
    --sprite-badge-bg: ");
            sb.Append(badgeBgCss);
            sb.Append($@";

    /* 1:1 Layout Metrics from TooltipLayoutMetrics */
    --tt-panel-width: {TooltipLayoutMetrics.PanelWidth}px;
    --tt-frame-top: {TooltipLayoutMetrics.FrameBorderTop}px;
    --tt-frame-side: {TooltipLayoutMetrics.FrameBorderSide}px;
    --tt-frame-bottom: {TooltipLayoutMetrics.FrameBorderBottom}px;
    --tt-panel-corner-border: {TooltipLayoutMetrics.PanelCornerBorder}px;
    --tt-panel-padding-h: {TooltipLayoutMetrics.PanelPaddingH}px;
    --tt-panel-padding-top: {TooltipLayoutMetrics.PanelPaddingTop}px;
    --tt-panel-padding-bottom: {TooltipLayoutMetrics.PanelPaddingBottom}px;
    --tt-footer-rail-height: {TooltipLayoutMetrics.FooterRailHeight}px;
    --tt-footer-body-gap: {TooltipLayoutMetrics.FooterBodyGap}px;
    --tt-section-gap: {TooltipLayoutMetrics.SectionGap}px;
    --tt-attack-row-gap: {TooltipLayoutMetrics.AttackRowGap}px;
    --tt-left-col-width: {TooltipLayoutMetrics.LeftColWidth}px;
    --tt-arc-disc-size: {TooltipLayoutMetrics.ArcDiscSize}px;
    --tt-hero-icon-size: {TooltipLayoutMetrics.HeroIconSize}px;
    --tt-star-icon-size: {TooltipLayoutMetrics.StarIconSize}px;
    --tt-durability-icon-size: {TooltipLayoutMetrics.DurabilityIconSize}px;
    --tt-durability-bar-width: {TooltipLayoutMetrics.DurabilityBarWidth}px;
    --tt-durability-bar-height: {TooltipLayoutMetrics.DurabilityBarHeight}px;
    --tt-carved-divider-height: {TooltipLayoutMetrics.CarvedDividerHeight}px;
    --tt-tag-icon-size: {TooltipLayoutMetrics.TagIconSize}px;
    --tt-stat-icon-size: {TooltipLayoutMetrics.StatIconSize}px;
    --tt-bar-height: {TooltipLayoutMetrics.BarHeight}px;
    --tt-bar-frame-pad: {TooltipLayoutMetrics.BarFramePad}px;
    --tt-bar-icon-size: {TooltipLayoutMetrics.BarIconSize}px;
    --tt-block-shield-icon-size: {TooltipLayoutMetrics.BlockShieldIconSize}px;
    --tt-footer-icon-size: {TooltipLayoutMetrics.FooterIconSize}px;
    --tt-title-font-size: {TooltipLayoutMetrics.TitleFontSize}px;
    --tt-subtitle-font-size: {TooltipLayoutMetrics.SubtitleFontSize}px;
    --tt-flavor-font-size: {TooltipLayoutMetrics.FlavorFontSize}px;
    --tt-section-title-font-size: {TooltipLayoutMetrics.SectionTitleFontSize}px;
    --tt-bar-font-size: {TooltipLayoutMetrics.BarFontSize}px;
    --tt-stat-font-size: {TooltipLayoutMetrics.StatFontSize}px;
    --tt-special-trait-font-size: {TooltipLayoutMetrics.SpecialTraitFontSize}px;
    --tt-body-font-size: {TooltipLayoutMetrics.BodyFontSize}px;
    --tt-footer-font-size: {TooltipLayoutMetrics.FooterFontSize}px;
    --tt-arc-label-font-size: {TooltipLayoutMetrics.ArcLabelFontSize.ToString("0.##", CultureInfo.InvariantCulture)}px;
  }}");
            sb.Append(@"

  * { box-sizing: border-box; margin: 0; padding: 0; }

  body {
    background-color: var(--peat-backdrop);
    color: var(--parchment);
    font-family: 'Segoe UI', system-ui, -apple-system, sans-serif;
    min-height: 100vh;
    display: flex;
    flex-direction: column;
  }

  .topbar {
    background-color: var(--dark-wood);
    border-bottom: 1px solid var(--bronze-rule);
    padding: 12px 20px;
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 16px;
  }
  .topbar-title {
    font-size: 16px;
    font-weight: 700;
    color: var(--norse-gold);
    letter-spacing: 0.4px;
  }
  .topbar-sub {
    font-size: 12px;
    color: var(--subtle-text);
  }

  .workspace {
    display: grid;
    grid-template-columns: 300px 1fr;
    flex: 1;
    min-height: 0;
  }

  .sidebar {
    background-color: var(--dark-wood);
    border-right: 1px solid var(--bronze-border);
    padding: 16px;
    display: flex;
    flex-direction: column;
    gap: 16px;
    overflow-y: auto;
  }

  .control-group h3 {
    font-size: 11px;
    text-transform: uppercase;
    letter-spacing: 0.9px;
    color: var(--norse-amber);
    margin-bottom: 8px;
    border-bottom: 1px solid var(--bronze-border);
    padding-bottom: 4px;
  }

  .item-list {
    display: flex;
    flex-direction: column;
    gap: 4px;
  }
  .item-btn {
    text-align: left;
    background-color: var(--button-normal);
    color: var(--parchment);
    border: 1px solid var(--bronze-border);
    border-radius: 4px;
    padding: 7px 10px;
    cursor: pointer;
    display: flex;
    justify-content: space-between;
    align-items: center;
    font-size: 13px;
  }
  .item-btn:hover { background-color: var(--button-hover); }
  .item-btn.active {
    background-color: #33261A;
    border-color: var(--norse-amber);
    color: var(--norse-gold);
    font-weight: 600;
  }
  .item-btn small {
    font-size: 11px;
    color: var(--subtle-text);
  }

  .seg-row {
    display: flex;
    flex-wrap: wrap;
    gap: 4px;
  }
  .seg-btn {
    flex: 1 1 auto;
    background-color: var(--button-normal);
    color: var(--muted-parchment);
    border: 1px solid var(--bronze-border);
    border-radius: 4px;
    padding: 6px 8px;
    font-size: 12px;
    cursor: pointer;
    text-align: center;
  }
  .seg-btn:hover { background-color: var(--button-hover); }
  .seg-btn.active {
    background-color: #38291B;
    border-color: var(--norse-amber);
    color: var(--norse-gold);
    font-weight: 600;
  }

  .check-list {
    display: flex;
    flex-direction: column;
    gap: 6px;
  }
  .check-item {
    display: flex;
    align-items: center;
    gap: 8px;
    font-size: 13px;
    color: var(--parchment);
    cursor: pointer;
  }
  .check-item input { accent-color: var(--norse-amber); }

  .stage {
    padding: 28px;
    display: flex;
    flex-direction: column;
    align-items: center;
    gap: 18px;
    overflow-y: auto;
  }

  .stage-meta {
    display: flex;
    gap: 10px;
    align-items: center;
    font-size: 12px;
    color: var(--subtle-text);
  }
  .pill-badge {
    background-color: var(--card-wood);
    border: 1px solid var(--bronze-border);
    border-radius: 4px;
    padding: 2px 8px;
    color: var(--muted-parchment);
  }

  /* Wood & Bronze Tooltip Panel (9-sliced charred-oak plaque with riveted bronze corners) */
  .tooltip-panel {
    width: 392px;
    max-width: 100%;
    background-color: var(--panel-wood);
    border: 2px solid var(--bronze-rule);
    border-radius: 6px;
    padding: 13px;
    display: flex;
    flex-direction: column;
    gap: 8px;
  }
  .tt-wood-inner {
    display: flex;
    flex-direction: column;
    gap: 8px;
  }
  .tooltip-panel.style-wood-bronze {
    --parchment: #F5ECD8;
    --muted-parchment: #E4D8C1;
    --subtle-text: #E4D8C1;
    --tone-neutral: #F5ECD8;
    --tone-muted: #E4D8C1;
    --norse-gold: #F6DE99;
    --norse-amber: #F6DE99;
    --tone-accent: #F6DE99;
    --tone-warning: #F6DE99;
    position: relative;
    font-family: ""Palatino Linotype"", ""Book Antiqua"", Georgia, serif;
    color: #EAE0CC;
    text-shadow: 0 1px 2px rgba(0, 0, 0, 0.88);
    width: var(--tt-panel-width);
    background: transparent;
    border: none;
    border-radius: 0;
    padding: 0;
    filter: drop-shadow(0 18px 36px rgba(0, 0, 0, 0.86));
  }
  /* Layer 1: Continuous 512x910 dark-walnut slab cropped 1:1 (zero stretching, zero tiling seams) */
  .tooltip-panel.style-wood-bronze::before {
    content: '';
    position: absolute;
    inset: 10px;
    z-index: 0;
    pointer-events: none;
    background-color: #18110C;
    background-image: var(--sprite-wood-slab);
    background-size: 100% auto;
    background-position: top center;
    background-repeat: no-repeat;
  }
  /* Layer 2: Asymmetric hollow wood & riveted-bronze frame with wider flat bottom footer rail */
  .tooltip-panel.style-wood-bronze::after {
    content: '';
    position: absolute;
    inset: 0;
    z-index: 1;
    pointer-events: none;
    border-style: solid;
    border-width: var(--tt-frame-top) var(--tt-frame-side) var(--tt-frame-bottom) var(--tt-frame-side);
    border-color: transparent;
    border-image-source: var(--sprite-frame-hollow);
    border-image-slice: 108 94 154 94 fill;
    border-image-width: var(--tt-frame-top) var(--tt-frame-side) var(--tt-frame-bottom) var(--tt-frame-side);
    border-image-repeat: stretch;
  }
  .tooltip-panel.style-wood-bronze .tt-wood-inner {
    position: relative;
    z-index: 2;
    margin: 0;
    padding: var(--tt-panel-padding-top) var(--tt-panel-padding-h) var(--tt-panel-padding-bottom);
    gap: var(--tt-section-gap);
  }
  .tooltip-panel.style-wood-bronze.preset-tabular {
    width: var(--tt-panel-width);
  }
  .tooltip-panel.style-wood-bronze.preset-tabular .tt-wood-inner {
    gap: var(--tt-section-gap);
  }
  .tooltip-panel.style-wood-bronze.preset-dossier {
    width: calc(var(--tt-panel-width) + 28px);
  }

  /* Carved-Serif Typography */
  .tooltip-panel.style-wood-bronze .tt-title-row {
    align-items: center;
    gap: 10px;
  }
  .tooltip-panel.style-wood-bronze .tt-title {
    font-family: ""Palatino Linotype"", ""Book Antiqua"", Georgia, serif;
    font-size: var(--tt-title-font-size);
    font-weight: 700;
    line-height: 1.18;
    color: #F6DE99 !important;
    white-space: nowrap;
    min-width: 0;
    flex: 1;
    text-shadow: 0 1px 2px rgba(0, 0, 0, 0.88);
    letter-spacing: 0.2px;
  }
  .tooltip-panel.style-wood-bronze .tt-subtitle-row {
    display: flex;
    justify-content: space-between;
    align-items: center;
    gap: 8px;
    margin-top: 4px;
  }
  .tooltip-panel.style-wood-bronze .tt-subtitle {
    font-size: var(--tt-subtitle-font-size);
    white-space: nowrap;
  }
  .tooltip-panel.style-wood-bronze .tt-flavor {
    font-size: var(--tt-flavor-font-size);
  }
  .tooltip-panel.style-wood-bronze .atk-arc-caption {
    font-size: var(--tt-arc-label-font-size);
  }
  .tooltip-panel.style-wood-bronze .tt-subtitle,
  .tooltip-panel.style-wood-bronze .tt-flavor,
  .tooltip-panel.style-wood-bronze .atk-arc-caption {
    color: #E4D8C1;
    text-shadow: 0 1px 2px rgba(0, 0, 0, 0.88);
  }

  /* Chunky Riveted Bronze Hero Icon Socket */
  .tooltip-panel.style-wood-bronze .tt-icon {
    width: var(--tt-hero-icon-size);
    height: var(--tt-hero-icon-size);
    background-color: transparent;
    background-image: var(--sprite-icon-socket);
    background-size: 100% 100%;
    background-repeat: no-repeat;
    border: none;
    border-image: none;
    border-radius: 0;
    padding: 13px;
    filter: drop-shadow(0 4px 8px rgba(0, 0, 0, 0.78));
  }
  .tooltip-panel.style-wood-bronze .tt-header {
    gap: 14px;
    border-bottom: none;
    padding-bottom: 0;
  }
  .tooltip-panel.style-wood-bronze .tt-header-main {
    display: flex;
    flex-direction: column;
    gap: 5px;
  }
  .tooltip-panel.style-wood-bronze .tt-header-main .tt-flavor {
    padding: 1px 0 0 0;
  }
  .tooltip-panel.style-wood-bronze .tt-header-main .tt-tags {
    margin-top: 2px;
  }

  /* Single Carved-Wood Norse Knotwork Separator (pure alpha carved relief, zero horizontal box) */
  .tt-carved-divider {
    width: 100%;
    height: var(--tt-carved-divider-height);
    background-image: var(--sprite-divider-carved);
    background-size: contain;
    background-position: center;
    background-repeat: no-repeat;
    margin: 0;
    opacity: 0.96;
  }
  .tooltip-panel.style-plain .tt-carved-divider {
    background-image: none;
    height: 1px;
    background-color: #BBBBBB;
    margin: 4px 0;
  }

  /* De-Boxed Interior: AttackRow, BlockRow, Callout sit directly on charred-oak wood grain */
  .tooltip-panel.style-wood-bronze .atk-arc-card,
  .tooltip-panel.style-wood-bronze .atk-strip {
    background: transparent;
    border: none;
    border-image: none;
    border-radius: 0;
    padding: 2px 0;
    gap: var(--tt-attack-row-gap);
    align-items: flex-start;
  }
  .tooltip-panel.style-wood-bronze .blk-row-card {
    background: transparent;
    border: none;
    border-image: none;
    border-radius: 0;
    padding: 2px 0;
    gap: var(--tt-attack-row-gap);
    align-items: flex-start;
  }
  .tooltip-panel.style-wood-bronze .atk-bars {
    gap: 14px;
  }
  .tooltip-panel.style-wood-bronze .atk-arc-box,
  .tooltip-panel.style-wood-bronze .blk-left {
    width: var(--tt-left-col-width);
  }
  .tooltip-panel.style-wood-bronze .atk-arc-box svg {
    width: var(--tt-arc-disc-size);
    height: var(--tt-arc-disc-size);
  }
  .tooltip-panel.style-wood-bronze .tt-callout {
    background: rgba(12, 8, 5, 0.56);
    border: 1px solid rgba(154, 118, 68, 0.30);
    border-left: 3px solid #C89B4B;
    border-image: none;
    border-radius: 3px;
    padding: 8px 11px;
    gap: 4px;
  }
  .tooltip-panel.style-wood-bronze .tt-callout-title {
    font-family: ""Palatino Linotype"", ""Book Antiqua"", Georgia, serif;
    font-size: 14.5px;
    font-weight: 700;
    color: #F6DE99 !important;
    text-shadow: 0 1px 2px rgba(0, 0, 0, 0.88);
  }
  .tooltip-panel.style-wood-bronze .tt-callout-title .tt-sprite-icon,
  .tooltip-panel.style-wood-bronze .tt-callout-title .tt-sprite-icon img {
    width: 18px;
    height: 18px;
  }
  .tooltip-panel.style-wood-bronze .tt-callout-body {
    color: #E4D8C1;
    font-size: var(--tt-flavor-font-size);
    line-height: 1.38;
    white-space: pre-line;
    text-shadow: 0 1px 2px rgba(0, 0, 0, 0.88);
  }
  .tooltip-panel.style-wood-bronze .tt-section-title {
    font-size: var(--tt-section-title-font-size);
  }
  .tooltip-panel.style-wood-bronze .tt-text-block {
    font-size: var(--tt-body-font-size);
  }
  .tooltip-panel.style-wood-bronze .tt-card {
    background: rgba(12, 8, 6, 0.30);
    border: 1px solid rgba(138, 104, 62, 0.28);
    border-image: none;
    border-radius: 3px;
    padding: 6px 8px;
  }
  .tooltip-panel.style-wood-bronze .tt-metric {
    background: rgba(12, 8, 6, 0.30);
    border: 1px solid rgba(138, 104, 62, 0.28);
    border-image: none;
    border-radius: 3px;
    padding: 3px 7px;
  }
  .tooltip-panel.style-wood-bronze.preset-tabular .tt-metric {
    padding: 2px 7px;
  }
  .tooltip-panel.style-wood-bronze .tt-footer {
    border-top: none;
    margin-top: var(--tt-footer-body-gap);
    height: var(--tt-footer-rail-height);
    padding: 18px 28px 0;
    font-size: var(--tt-footer-font-size);
    display: flex;
    align-items: center;
    justify-content: space-evenly;
  }
  .tooltip-panel.style-wood-bronze .tt-footer-metrics {
    display: flex;
    flex: 1;
    justify-content: space-evenly;
    align-items: center;
    gap: 12px;
  }
  .tooltip-panel.style-wood-bronze .tt-footer-item {
    gap: 8px;
    color: #FAF2E1;
  }
  .tooltip-panel.style-wood-bronze .tt-footer-item strong {
    color: #FAF2E1 !important;
    text-shadow: 0 1px 3px rgba(0, 0, 0, 0.95);
  }
  .tooltip-panel.style-wood-bronze .tt-footer-item .tt-sprite-icon,
  .tooltip-panel.style-wood-bronze .tt-footer-item .tt-svg-icon {
    width: var(--tt-footer-icon-size);
    height: var(--tt-footer-icon-size);
  }
  .tooltip-panel.style-wood-bronze .tt-divider {
    height: 1px;
    width: 100%;
    background: linear-gradient(90deg, transparent 0%, rgba(196, 154, 88, 0.32) 15%, rgba(196, 154, 88, 0.32) 85%, transparent 100%);
    opacity: 1;
  }

  /* Forged Beveled Bronze Bar Bezel + Brushed Metallic Segments (shared by Attacks & Block) */
  .tooltip-panel.style-wood-bronze .atk-stacked-track {
    height: var(--tt-bar-height);
    background: transparent;
    border: none;
    border-image: none;
    border-radius: 0;
    overflow: visible;
  }
  .tooltip-panel.style-wood-bronze .atk-stacked-fill {
    height: var(--tt-bar-height);
    border-style: solid;
    border-width: 4px;
    border-color: transparent;
    border-image-source: var(--sprite-bar-frame);
    border-image-slice: 16;
    border-image-width: 5px;
    border-image-repeat: stretch;
    background-color: #16100B;
    border-radius: 0;
    gap: 2px;
    overflow: hidden;
    box-shadow: 0 4px 10px rgba(0, 0, 0, 0.80), 0 1px 2px rgba(0, 0, 0, 0.92);
  }
  .tooltip-panel.style-wood-bronze .atk-seg {
    font-size: var(--tt-bar-font-size);
    font-weight: 700;
    color: #FAF2E1;
    padding: 0 7px;
    border-right: none;
    box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.44), inset 0 -2px 4px rgba(0, 0, 0, 0.65);
    text-shadow: 0 1px 2px rgba(0, 0, 0, 0.96);
  }
  .tooltip-panel.style-wood-bronze .atk-seg .tt-sprite-icon {
    width: var(--tt-bar-icon-size);
    height: var(--tt-bar-icon-size);
  }

  /* Header Durability & Stars */
  .tooltip-panel.style-wood-bronze .tt-dur-inline {
    font-size: var(--tt-subtitle-font-size);
    color: #F5ECD8;
  }
  .tooltip-panel.style-wood-bronze .tt-dur-inline .tt-sprite-icon {
    width: var(--tt-durability-icon-size);
    height: var(--tt-durability-icon-size);
  }
  .tooltip-panel.style-wood-bronze .tt-dur-bar {
    width: var(--tt-durability-bar-width);
    height: 13px;
    padding: 0;
    box-sizing: border-box;
    background-color: #120C08;
    border-style: solid;
    border-width: 3px;
    border-color: transparent;
    border-image-source: var(--sprite-bar-frame);
    border-image-slice: 16;
    border-image-width: 3px;
    border-image-repeat: stretch;
    box-shadow: inset 0 1px 3px rgba(0,0,0,0.85), 0 1px 2px rgba(0,0,0,0.65);
  }
  .tooltip-panel.style-wood-bronze .tt-dur-fill {
    background-image: var(--sprite-bar-fill);
    background-size: 100% 100%;
    background-repeat: no-repeat;
    background-color: transparent !important;
    box-shadow: inset 0 1px 0 rgba(255,250,230,0.55);
  }
  .tt-star-icon {
    width: var(--tt-star-icon-size);
    height: var(--tt-star-icon-size);
    object-fit: contain;
    display: inline-block;
    vertical-align: middle;
  }
  .tt-star-icon.tt-star-empty {
    opacity: 0.24;
    filter: grayscale(0.85);
  }
  .tt-quality-stars {
    display: inline-flex;
    align-items: center;
    gap: 2px;
    color: var(--norse-gold);
    font-size: 13px;
    letter-spacing: 1px;
    white-space: nowrap;
  }

  /* De-Boxed Attack Titles, Pills & Special Traits */
  .tooltip-panel.style-wood-bronze .atk-badge {
    background: transparent;
    border: none;
    border-radius: 0;
    padding: 0;
    margin-top: -2px;
    line-height: 1.0;
    font-family: ""Palatino Linotype"", ""Book Antiqua"", Georgia, serif;
    font-size: var(--tt-section-title-font-size);
    font-weight: 700;
    color: #F6DE99;
    text-shadow: 0 1px 2px rgba(0, 0, 0, 0.88);
  }
  .tooltip-panel.style-wood-bronze .atk-meta-pills {
    gap: 14px;
  }
  .tooltip-panel.style-wood-bronze .atk-pill {
    background: transparent;
    border: none;
    border-radius: 0;
    padding: 0;
    font-size: var(--tt-stat-font-size);
    font-weight: 700;
    color: var(--parchment) !important;
    gap: 5px;
    text-shadow: 0 1px 2px rgba(0, 0, 0, 0.75);
  }
  .tooltip-panel.style-wood-bronze .atk-pill .tt-sprite-icon,
  .tooltip-panel.style-wood-bronze .atk-pill .tt-svg-icon {
    width: var(--tt-stat-icon-size);
    height: var(--tt-stat-icon-size);
  }
  .tooltip-panel.style-wood-bronze .atk-special-traits {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 10px;
    font-size: var(--tt-special-trait-font-size);
    font-weight: 600;
    color: #F0C869;
    text-shadow: 0 1px 2px rgba(0, 0, 0, 0.85);
  }
  .tooltip-panel.style-wood-bronze .atk-special-trait {
    display: inline-flex;
    align-items: center;
    gap: 5px;
    color: #F0C869;
  }
  .tooltip-panel.style-wood-bronze .atk-special-trait .tt-sprite-icon,
  .tooltip-panel.style-wood-bronze .atk-special-trait .tt-svg-icon {
    width: 16px;
    height: 16px;
  }
  .tooltip-panel.style-wood-bronze .tt-stack-badge,
  .tooltip-panel.style-wood-bronze .tt-card-badge {
    position: relative;
    background-color: transparent;
    border: none;
    border-radius: 0;
    z-index: 0;
  }
  .tooltip-panel.style-wood-bronze .tt-stack-badge::before,
  .tooltip-panel.style-wood-bronze .tt-card-badge::before {
    content: '';
    position: absolute;
    inset: 0;
    z-index: -1;
    border-style: solid;
    border-width: 5px;
    border-color: transparent;
    border-image-source: var(--sprite-badge-bg);
    border-image-slice: 10 fill;
    border-image-width: 5px;
    border-image-repeat: stretch;
    filter: brightness(0.24) sepia(0.65) saturate(1.5) contrast(1.15);
    pointer-events: none;
  }
  .tooltip-panel.style-wood-bronze .tt-stack-badge {
    background: transparent;
    border: none;
    border-image: none;
    border-radius: 0;
    padding: 0;
    font-size: 17px;
    font-weight: 700;
    color: #FAF2E1;
    text-shadow: 0 1px 3px rgba(0, 0, 0, 0.92);
  }
  .tooltip-panel.style-wood-bronze .tt-stack-badge::before {
    display: none;
  }
  .tooltip-panel.style-wood-bronze .food-summary {
    display: flex;
    flex-direction: column;
    gap: 12px;
  }
  .tooltip-panel.style-wood-bronze .food-mid-row,
  .tooltip-panel.style-wood-bronze .food-dur-row {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 12px;
  }
  .tooltip-panel.style-wood-bronze .food-special-badge {
    display: inline-flex;
    align-items: center;
    gap: 5px;
    background-color: #1A120C;
    border-style: solid;
    border-width: 3px;
    border-color: transparent;
    border-image-source: var(--sprite-bar-frame);
    border-image-slice: 16;
    border-image-width: 4px;
    border-image-repeat: stretch;
    padding: 2px 8px;
    font-size: 13px;
    font-weight: 700;
    color: #F6DE99;
    text-shadow: 0 1px 2px rgba(0, 0, 0, 0.88);
  }
  .tooltip-panel.style-wood-bronze .food-special-badge .tt-sprite-icon {
    width: 18px;
    height: 18px;
  }
  .tooltip-panel.style-wood-bronze .tt-tags {
    gap: 16px;
  }
  .tooltip-panel.style-wood-bronze .tt-tag {
    background: transparent;
    border: none;
    border-image: none;
    border-radius: 0;
    padding: 0;
    font-size: 18px;
    font-weight: 700;
    gap: 6px;
    text-shadow: 0 1px 3px rgba(0, 0, 0, 0.92);
    box-shadow: none;
  }
  .tooltip-panel.style-wood-bronze .tt-tag .tt-sprite-icon,
  .tooltip-panel.style-wood-bronze .tt-tag .tt-svg-icon {
    width: 28px;
    height: 28px;
  }
  .tooltip-panel.style-wood-bronze .atk-ranged-icon .tt-sprite-icon,
  .tooltip-panel.style-wood-bronze .atk-ranged-icon .tt-svg-icon {
    width: var(--tt-block-shield-icon-size);
    height: var(--tt-block-shield-icon-size);
  }
  .tooltip-panel.style-wood-bronze .blk-left {
    display: flex;
    flex-direction: column;
    align-items: center;
    justify-content: center;
    gap: 4px;
    flex-shrink: 0;
  }
  .tooltip-panel.style-wood-bronze .blk-title {
    font-family: ""Palatino Linotype"", ""Book Antiqua"", Georgia, serif;
    font-size: var(--tt-section-title-font-size);
    font-weight: 700;
    line-height: 1.0;
    margin-top: -2px;
    color: #F6DE99;
    text-shadow: 0 1px 2px rgba(0, 0, 0, 0.88);
    text-align: center;
  }
  .tooltip-panel.style-wood-bronze .tt-quality-badge {
    background-color: #1A120C;
    border-style: solid;
    border-width: 3px;
    border-color: transparent;
    border-image-source: var(--sprite-bar-frame);
    border-image-slice: 16;
    border-image-width: 4px;
    border-image-repeat: stretch;
    border-radius: 0;
    padding: 2px 8px;
    font-size: 12px;
    font-weight: 700;
    color: #F6DE99;
    text-shadow: 0 1px 2px rgba(0, 0, 0, 0.88);
  }
  .tooltip-panel.style-wood-bronze .blk-left .tt-sprite-icon,
  .tooltip-panel.style-wood-bronze .blk-left .tt-svg-icon {
    width: var(--tt-block-shield-icon-size);
    height: var(--tt-block-shield-icon-size);
  }
  .tooltip-panel.style-wood-bronze .blk-right {
    flex: 1;
    min-width: 0;
    display: flex;
    align-items: center;
    gap: 10px;
  }
  .tooltip-panel.style-wood-bronze .tt-rock-plaque {
    min-width: 54px;
    height: var(--tt-bar-height);
    padding: 0 10px;
    font-size: var(--tt-bar-font-size);
    font-weight: 700;
  }
  .tooltip-panel.style-wood-bronze .blk-bar-group {
    display: flex;
    align-items: stretch;
    height: var(--tt-bar-height);
    gap: 2px;
    min-width: fit-content;
  }
  .tooltip-panel.style-wood-bronze .blk-parry-seg {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    gap: 5px;
    min-width: 82px;
    height: var(--tt-bar-height);
    padding: 0 9px;
    border-radius: 3px;
    background: linear-gradient(180deg, #9E7334 0%, #6A491D 100%);
    box-shadow: inset 0 1px 0 rgba(255, 232, 175, 0.32), inset 0 -1px 0 rgba(0, 0, 0, 0.6), 0 2px 6px rgba(0, 0, 0, 0.65);
    font-size: var(--tt-bar-font-size);
    font-weight: 700;
    color: #FAF2E1;
    white-space: nowrap;
    text-shadow: 0 1px 2px rgba(0, 0, 0, 0.92);
  }
  .tooltip-panel.style-wood-bronze .blk-parry-seg .tt-sprite-icon,
  .tooltip-panel.style-wood-bronze .blk-parry-seg .tt-svg-icon {
    width: var(--tt-bar-icon-size);
    height: var(--tt-bar-icon-size);
  }
  .tooltip-panel.style-wood-bronze .blk-no-parry {
    font-size: var(--tt-stat-font-size);
    font-weight: 600;
    color: var(--muted-parchment);
    white-space: nowrap;
  }

  /* Plain HTML/CSS Structural Fallback (clean monochrome layout for unit-testing) */
  .tooltip-panel.style-plain {
    --dark-wood: #FFFFFF;
    --panel-wood: #F7F7F7;
    --card-wood: #FFFFFF;
    --bronze-border: #CCCCCC;
    --bronze-rule: #888888;
    --norse-amber: #222222;
    --norse-gold: #111111;
    --parchment: #111111;
    --muted-parchment: #444444;
    --subtle-text: #666666;
    --tone-neutral: #111111;
    --tone-accent: #111111;
    --tone-positive: #1F6B2E;
    --tone-warning: #8A5300;
    --tone-danger: #9B1C1C;
    --tone-magic: #1D4ED8;
    --tone-muted: #666666;
    background: #F7F7F7;
    border: 1px solid #888888;
    border-radius: 2px;
    color: #111111;
    font-family: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace;
  }
  .tooltip-panel.style-plain .atk-seg {
    color: #111111;
    border-right: 1px solid #666666;
  }

  .tt-header {
    display: flex;
    gap: 10px;
    align-items: flex-start;
    padding-bottom: 8px;
    border-bottom: 1px solid var(--bronze-border);
  }
  .tt-icon {
    width: 46px;
    height: 46px;
    flex-shrink: 0;
    background-color: var(--dark-wood);
    border: 1px solid var(--bronze-rule);
    border-radius: 4px;
    display: flex;
    align-items: center;
    justify-content: center;
    font-size: 11px;
    font-weight: 700;
    color: var(--norse-amber);
    text-align: center;
    padding: 2px;
  }
  .tt-header-main {
    flex: 1;
    min-width: 0;
  }
  .tt-title-row {
    display: flex;
    justify-content: space-between;
    align-items: flex-start;
    gap: 8px;
  }
  .tt-header-right-col {
    display: flex;
    flex-direction: column;
    align-items: flex-end;
    gap: 3px;
    flex-shrink: 0;
  }
  .tt-header-right {
    display: flex;
    align-items: center;
    gap: 6px;
    flex-shrink: 0;
  }
  .tt-title {
    font-size: 16px;
    font-weight: 700;
    line-height: 1.2;
  }
  .tt-subtitle-row {
    display: flex;
    justify-content: space-between;
    align-items: center;
    gap: 8px;
    margin-top: 3px;
  }
  .tt-subtitle {
    font-size: 12px;
    color: var(--muted-parchment);
  }
  .tt-stack-badge {
    background-color: var(--dark-wood);
    border: 1px solid var(--norse-amber);
    color: var(--norse-gold);
    border-radius: 3px;
    padding: 1px 7px;
    font-size: 12px;
    font-weight: 700;
    white-space: nowrap;
  }
  .tt-dur-inline {
    display: inline-flex;
    align-items: center;
    gap: 5px;
    font-size: 11px;
    color: var(--muted-parchment);
    white-space: nowrap;
  }
  .tt-dur-bar {
    width: 46px;
    height: 6px;
    background-color: var(--dark-wood);
    border: 1px solid var(--bronze-border);
    border-radius: 2px;
    overflow: hidden;
  }
  .tt-dur-fill {
    height: 100%;
  }
  .tt-svg-icon {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    width: 14px;
    height: 14px;
    flex-shrink: 0;
  }
  .tt-svg-icon svg {
    width: 100%;
    height: 100%;
    display: block;
  }
  .tt-sprite-icon {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    width: 15px;
    height: 15px;
    flex-shrink: 0;
  }
  .tt-sprite-icon img {
    width: 100%;
    height: 100%;
    object-fit: contain;
    display: block;
  }
  .tt-icon svg {
    width: 26px;
    height: 26px;
    display: block;
  }
  .tt-icon img {
    width: 100%;
    height: 100%;
    object-fit: contain;
    image-rendering: pixelated;
    display: block;
  }
  .tt-quality-stars {
    color: var(--norse-gold);
    font-size: 13px;
    letter-spacing: 1px;
    white-space: nowrap;
  }
  .tt-quality-badge {
    background-color: var(--dark-wood);
    border: 1px solid var(--norse-amber);
    color: var(--norse-gold);
    border-radius: 3px;
    padding: 1px 6px;
    font-size: 11px;
    font-weight: 700;
    white-space: nowrap;
  }

  .tt-flavor {
    font-size: 12px;
    font-style: italic;
    color: var(--muted-parchment);
    line-height: 1.35;
    padding: 2px 0;
  }

  .tt-tags {
    display: flex;
    flex-wrap: wrap;
    gap: 5px;
  }
  .tt-tag {
    font-size: 11px;
    font-weight: 600;
    padding: 2px 7px;
    border-radius: 3px;
    background-color: var(--dark-wood);
    border: 1px solid var(--bronze-border);
    display: inline-flex;
    align-items: center;
    gap: 4px;
  }

  .tt-section-title {
    font-size: 11px;
    font-weight: 700;
    text-transform: uppercase;
    letter-spacing: 0.7px;
    color: var(--norse-amber);
    margin-bottom: 5px;
  }

  .tt-grid {
    display: grid;
    gap: 6px;
  }
  .tt-metric {
    background-color: var(--card-wood);
    border: 1px solid var(--bronze-border);
    border-radius: 4px;
    padding: 6px 8px;
    display: flex;
    flex-direction: column;
    gap: 2px;
  }
  .tt-inline-badge {
    display: inline-flex;
    align-items: center;
    align-self: flex-start;
    gap: 3px;
    font-size: 10px;
    font-weight: 600;
    line-height: 1.2;
    padding: 1px 6px;
    border-radius: 999px;
    background-color: var(--dark-wood);
    border: 1px solid var(--bronze-border);
    color: var(--tone-positive);
    margin-top: 2px;
  }
  .tooltip-panel.preset-tabular .tt-inline-badge {
    align-self: center;
    margin-left: 6px;
    margin-top: 0;
  }
  .tt-metric-top {
    display: flex;
    justify-content: space-between;
    align-items: baseline;
    gap: 6px;
  }
  .tt-metric-label {
    font-size: 11px;
    color: var(--muted-parchment);
    display: inline-flex;
    align-items: center;
    gap: 4px;
  }
  .tt-metric-value {
    font-size: 13px;
    font-weight: 700;
  }
  .tt-metric-sub {
    font-size: 11px;
    color: var(--subtle-text);
  }
  .tt-meter-track {
    height: 4px;
    background-color: var(--dark-wood);
    border-radius: 2px;
    overflow: hidden;
    margin-top: 3px;
  }
  .tt-meter-fill {
    height: 100%;
    background-color: var(--norse-amber);
  }

  .tt-card {
    background-color: var(--card-wood);
    border: 1px solid var(--bronze-border);
    border-radius: 4px;
    padding: 8px;
    display: flex;
    flex-direction: column;
    gap: 6px;
  }
  .tt-card-head {
    display: flex;
    justify-content: space-between;
    align-items: center;
    border-bottom: 1px solid var(--bronze-border);
    padding-bottom: 4px;
  }
  .tt-card-title {
    font-size: 12px;
    font-weight: 700;
  }
  .tt-card-badge {
    font-size: 10px;
    padding: 1px 6px;
    border-radius: 3px;
    background-color: var(--dark-wood);
    border: 1px solid var(--bronze-border);
    color: var(--muted-parchment);
  }

  .tt-callout {
    background-color: var(--dark-wood);
    border: 1px solid var(--bronze-border);
    border-left-width: 3px;
    border-radius: 4px;
    padding: 7px 9px;
    display: flex;
    flex-direction: column;
    gap: 3px;
  }
  .tt-callout-head {
    display: flex;
    justify-content: space-between;
    align-items: center;
    gap: 6px;
  }
  .tt-callout-title {
    font-size: 12px;
    font-weight: 700;
  }
  .tt-callout-tag {
    font-size: 10px;
    color: var(--subtle-text);
    border: 1px solid var(--bronze-border);
    border-radius: 3px;
    padding: 1px 5px;
  }
  .tt-callout-body {
    font-size: 12px;
    color: var(--parchment);
    line-height: 1.35;
  }

  .tt-divider {
    height: 1px;
    background-color: var(--bronze-border);
    width: 100%;
  }

  .tt-footer {
    border-top: 1px solid var(--bronze-border);
    padding-top: 7px;
    display: flex;
    justify-content: space-between;
    align-items: center;
    flex-wrap: wrap;
    gap: 8px;
    font-size: 11px;
    color: var(--subtle-text);
  }
  .tt-footer-metrics {
    display: flex;
    gap: 12px;
    align-items: center;
  }
  .tt-footer-item {
    display: inline-flex;
    align-items: center;
    gap: 4px;
  }

  /* AttackRowBlock & BlockRowBlock */
  .atk-arc-card {
    background-color: var(--card-wood);
    border: 1px solid var(--bronze-border);
    border-radius: 4px;
    padding: 7px 9px;
    display: flex;
    align-items: center;
    gap: 10px;
  }
  .atk-arc-box {
    width: 68px;
    flex-shrink: 0;
    display: flex;
    flex-direction: column;
    align-items: center;
    gap: 2px;
  }
  .atk-badge {
    min-width: 34px;
    text-align: center;
    font-size: 10.5px;
    font-weight: 700;
    padding: 1px 6px;
    border-radius: 3px;
    background-color: var(--dark-wood);
    border: 1px solid var(--bronze-rule);
    color: var(--norse-gold);
    flex-shrink: 0;
  }
  .atk-arc-caption {
    font-size: 10px;
    color: var(--muted-parchment);
    white-space: nowrap;
  }
  .atk-bars {
    flex: 1;
    display: flex;
    flex-direction: column;
    gap: 6px;
    min-width: 0;
  }
  .atk-stacked-row {
    display: flex;
    align-items: center;
    gap: 6px;
  }
  .atk-stacked-track {
    flex: 1;
    height: 24px;
    background-color: var(--dark-wood);
    border: 1px solid var(--bronze-border);
    border-radius: 3px;
    overflow: hidden;
    display: flex;
    align-items: stretch;
  }
  .atk-stacked-fill {
    display: flex;
    align-items: stretch;
    height: 100%;
    min-width: fit-content;
  }
  .atk-seg {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    gap: 3px;
    padding: 0 6px;
    font-size: 11px;
    font-weight: 800;
    color: #120E0B;
    white-space: nowrap;
    border-right: 1px solid rgba(18, 14, 11, 0.35);
    min-width: fit-content;
  }
  .atk-seg:last-child {
    border-right: none;
  }
  .atk-seg .tt-svg-icon {
    width: 12px;
    height: 12px;
    color: #120E0B;
  }
  .atk-seg .tt-sprite-icon {
    width: 13px;
    height: 13px;
  }
  .atk-meta-pills {
    display: flex;
    align-items: center;
    gap: 5px;
    flex-wrap: wrap;
  }
  .atk-pill {
    display: inline-flex;
    align-items: center;
    gap: 4px;
    font-size: 11px;
    font-weight: 600;
    padding: 2px 6px;
    border-radius: 3px;
    background-color: var(--dark-wood);
    border: 1px solid var(--bronze-border);
    color: var(--parchment);
  }
  .atk-special-traits {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 8px;
    font-size: 11px;
    font-weight: 600;
    color: var(--norse-amber);
  }
  .atk-special-trait {
    display: inline-flex;
    align-items: center;
    gap: 4px;
  }

  /* BlockRowBlock */
  .blk-row-card {
    background-color: var(--card-wood);
    border: 1px solid var(--bronze-border);
    border-radius: 4px;
    padding: 7px 10px;
    display: flex;
    align-items: center;
    gap: 10px;
  }
  .blk-left {
    width: 68px;
    flex-shrink: 0;
    display: flex;
    flex-direction: column;
    align-items: center;
    gap: 3px;
    font-size: 11px;
    font-weight: 700;
    color: var(--norse-gold);
  }
  .blk-left .tt-sprite-icon,
  .blk-left .tt-svg-icon {
    width: 22px;
    height: 22px;
  }
  .blk-right {
    flex: 1;
    min-width: 0;
    display: flex;
    align-items: center;
    gap: 8px;
  }
  .blk-bar-group {
    display: flex;
    align-items: stretch;
    height: 28px;
    gap: 2px;
    min-width: fit-content;
  }
  .blk-parry-seg {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    gap: 4px;
    min-width: 72px;
    height: 28px;
    padding: 0 8px;
    font-size: 12px;
    font-weight: 700;
    color: var(--norse-gold);
    background-color: var(--dark-wood);
    border: 1px solid var(--bronze-rule);
    border-radius: 4px;
    white-space: nowrap;
  }
  .blk-no-parry {
    font-size: 11.5px;
    font-weight: 600;
    color: var(--subtle-text);
    white-space: nowrap;
  }
  .tt-rock-plaque {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    min-width: 52px;
    height: 28px;
    padding: 0 12px;
    font-size: 13px;
    font-weight: 800;
    color: var(--norse-gold);
    background-color: var(--dark-wood);
    border: 1px solid var(--bronze-rule);
    border-radius: 4px;
  }
  .tooltip-panel.style-wood-bronze .tt-rock-plaque {
    background-color: transparent;
    background-image: var(--sprite-rock-button);
    background-size: 100% 100%;
    background-repeat: no-repeat;
    border: none;
    color: #F7EFE2;
    text-shadow: 0 1px 2px rgba(0, 0, 0, 0.85);
  }

  /* Strip & Matrix alternate attack views */
  .atk-strip {
    background-color: var(--card-wood);
    border: 1px solid var(--bronze-border);
    border-radius: 4px;
    padding: 5px 8px;
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 6px;
  }
  .atk-dmg-list {
    display: flex;
    align-items: center;
    gap: 6px;
    flex-wrap: wrap;
  }
  .atk-dmg-pill {
    display: inline-flex;
    align-items: center;
    gap: 4px;
    font-size: 13px;
    font-weight: 700;
    min-width: 56px;
  }
  .atk-pills {
    display: flex;
    align-items: center;
    gap: 5px;
    flex-wrap: wrap;
    justify-content: flex-end;
  }
  .atk-matrix {
    width: 100%;
    border-collapse: collapse;
    background-color: var(--card-wood);
    border: 1px solid var(--bronze-border);
    border-radius: 4px;
    overflow: hidden;
    font-size: 11.5px;
  }
  .atk-matrix th {
    background-color: var(--dark-wood);
    border-bottom: 1px solid var(--bronze-rule);
    padding: 5px 6px;
    text-align: center;
    color: var(--norse-amber);
    font-weight: 700;
  }
  .atk-matrix th:first-child {
    text-align: left;
    font-size: 10px;
    text-transform: uppercase;
    letter-spacing: 0.6px;
  }
  .atk-matrix td {
    padding: 5px 6px;
    text-align: center;
    border-bottom: 1px solid var(--bronze-border);
    font-weight: 600;
  }
  .atk-matrix tr:last-child td {
    border-bottom: none;
  }
  .atk-matrix td:first-child {
    text-align: left;
  }
  .tt-footer-hint {
    color: var(--norse-amber);
    font-size: 11px;
  }
  .seg-group-dim {
    opacity: 0.48;
  }

  /* Layout Preset 2: Compact Tabular */
  .tooltip-panel.preset-tabular {
    width: 368px;
    padding: 11px;
    gap: 8px;
  }
  .tooltip-panel.preset-tabular .tt-grid {
    grid-template-columns: 1fr !important;
    gap: 4px;
  }
  .tooltip-panel.preset-tabular .tt-metric {
    flex-direction: row;
    justify-content: space-between;
    align-items: center;
    padding: 4px 8px;
    background-color: var(--dark-wood);
  }
  .tooltip-panel.preset-tabular .tt-metric-top {
    flex: 1;
  }
  .tooltip-panel.preset-tabular .tt-metric-sub {
    display: none;
  }

  /* Layout Preset 3: Tactical Dossier */
  .tooltip-panel.preset-dossier {
    width: 424px;
    border-color: var(--norse-amber);
    padding: 14px;
    gap: 10px;
  }
  .tooltip-panel.preset-dossier .tt-metric {
    border-left: 3px solid var(--bronze-rule);
  }
  .tooltip-panel.preset-dossier .tt-card {
    border-left: 3px solid var(--norse-amber);
  }

  /* Inspector Drawer */
  .inspector {
    width: 100%;
    max-width: 780px;
    background-color: var(--dark-wood);
    border: 1px solid var(--bronze-border);
    border-radius: 6px;
    overflow: hidden;
  }
  .inspector-bar {
    padding: 8px 12px;
    background-color: var(--panel-wood);
    border-bottom: 1px solid var(--bronze-border);
    display: flex;
    justify-content: space-between;
    align-items: center;
    cursor: pointer;
    font-size: 12px;
    font-weight: 600;
    color: var(--norse-gold);
  }
  .inspector pre {
    padding: 12px;
    font-family: Consolas, 'Courier New', monospace;
    font-size: 11.5px;
    line-height: 1.4;
    color: var(--muted-parchment);
    max-height: 360px;
    overflow: auto;
    display: none;
  }
  .inspector.open pre { display: block; }

  /* ================= GENEALOGY TREE EXPLORER ================= */
  .sidebar { width: 390px !important; max-width: 42vw; }
  .genealogy-panel { display: flex; flex-direction: column; gap: 8px; }
  .genealogy-search {
    width: 100%;
    padding: 7px 10px;
    border-radius: 6px;
    border: 1px solid rgba(212,163,90,0.32);
    background: rgba(14,10,7,0.82);
    color: #FAF2E1;
    font-size: 13px;
    outline: none;
  }
  .genealogy-search:focus { border-color: #E0A854; }
  .genealogy-filters {
    display: flex;
    flex-wrap: wrap;
    gap: 5px;
  }
  .g-filter-btn {
    padding: 4px 8px;
    border-radius: 5px;
    border: 1px solid rgba(255,255,255,0.12);
    background: rgba(255,255,255,0.04);
    color: #CFC3AF;
    font-size: 11px;
    cursor: pointer;
  }
  .g-filter-btn.active {
    background: rgba(212,163,90,0.22);
    border-color: #D4A35A;
    color: #F6DE99;
    font-weight: 600;
  }
  .g-tree-actions {
    display: flex;
    justify-content: space-between;
    align-items: center;
    font-size: 11px;
    color: #A79882;
  }
  .g-tree-actions button {
    background: none;
    border: none;
    color: #D4A35A;
    cursor: pointer;
    font-size: 11px;
    padding: 2px 5px;
  }
  .g-tree-actions button:hover { text-decoration: underline; }
  .g-tree-scroll {
    max-height: 460px;
    overflow-y: auto;
    border: 1px solid rgba(255,255,255,0.08);
    border-radius: 8px;
    background: rgba(12,9,6,0.55);
    padding: 6px 4px;
  }
  .g-node-row {
    display: flex;
    align-items: center;
    gap: 6px;
    padding: 4px 6px;
    border-radius: 5px;
    cursor: pointer;
    user-select: none;
    font-size: 12px;
    color: #E8DEC8;
  }
  .g-node-row:hover { background: rgba(255,255,255,0.06); }
  .g-caret {
    width: 12px;
    font-size: 10px;
    color: #9A8B74;
    text-align: center;
    flex-shrink: 0;
  }
  .g-kind-badge {
    font-size: 9px;
    text-transform: uppercase;
    letter-spacing: 0.04em;
    padding: 1px 5px;
    border-radius: 3px;
    flex-shrink: 0;
  }
  .g-kind-abstract { background: rgba(140,120,210,0.2); color: #C5B4FF; border: 1px solid rgba(140,120,210,0.35); }
  .g-kind-archetype { background: rgba(212,163,90,0.2); color: #F6DE99; border: 1px solid rgba(212,163,90,0.4); }
  .g-kind-family { background: rgba(95,175,130,0.18); color: #9CE0B8; border: 1px solid rgba(95,175,130,0.35); }
  .g-node-label { flex: 1; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
  .g-count {
    font-size: 10px;
    color: #A79882;
    background: rgba(255,255,255,0.06);
    padding: 1px 6px;
    border-radius: 10px;
    flex-shrink: 0;
  }
  .g-children {
    margin-left: 13px;
    padding-left: 6px;
    border-left: 1px solid rgba(212,163,90,0.16);
  }
  .g-item-row {
    display: flex;
    align-items: center;
    gap: 6px;
    width: 100%;
    text-align: left;
    background: transparent;
    border: none;
    padding: 4px 6px;
    border-radius: 5px;
    cursor: pointer;
    color: #DDD2BE;
    font-size: 12px;
  }
  .g-item-row:hover { background: rgba(255,255,255,0.07); }
  .g-item-row.active {
    background: rgba(212,163,90,0.24);
    color: #FFF4D4;
    font-weight: 600;
  }
  .g-item-name { flex: 1; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
  .g-item-prefab { font-size: 10px; color: #8E7F69; max-width: 110px; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
  .g-dot {
    width: 15px; height: 15px;
    border-radius: 3px;
    font-size: 9px; font-weight: 700;
    display: inline-flex; align-items: center; justify-content: center;
    flex-shrink: 0;
  }
  .g-dot-exp { background: rgba(95,175,130,0.22); color: #8EE0B0; }
  .g-dot-heu { background: rgba(120,165,220,0.2); color: #9AC4F5; }
  .g-dot-warn { background: rgba(235,140,65,0.28); color: #FFB36B; }

  .genealogy-breadcrumb {
    width: 100%;
    max-width: 520px;
    background: rgba(20,15,11,0.88);
    border: 1px solid rgba(212,163,90,0.32);
    border-radius: 10px;
    padding: 10px 14px;
    margin-bottom: 14px;
    color: #E8DEC8;
    font-size: 12px;
  }
  .gb-chain {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 5px;
    margin-bottom: 6px;
  }
  .gb-crumb {
    padding: 2px 7px;
    border-radius: 4px;
    background: rgba(255,255,255,0.06);
    color: #D8CCB6;
    font-family: Consolas, monospace;
    font-size: 11px;
  }
  .gb-crumb.leaf {
    background: rgba(212,163,90,0.22);
    color: #F6DE99;
    font-weight: 600;
    font-family: inherit;
  }
  .gb-sep { color: #85745C; font-size: 11px; }
  .gb-meta {
    display: flex;
    flex-wrap: wrap;
    gap: 10px;
    font-size: 11px;
    color: #B4A58E;
  }
  .gb-meta strong { color: #FAF2E1; }
  .gb-anomalies {
    margin-top: 7px;
    padding: 6px 9px;
    border-radius: 6px;
    background: rgba(220,110,45,0.16);
    border: 1px solid rgba(235,140,65,0.4);
    color: #FFC68A;
    font-size: 11px;
  }
  .atk-stacked-track { overflow: hidden; max-width: 100%; }
  .atk-stacked-fill { overflow: hidden; max-width: 100%; }
  .atk-seg { min-width: 0 !important; overflow: hidden; }
  .atk-seg-compact { font-size: 12.5px !important; padding: 0 4px !important; gap: 3px !important; }
  .atk-seg-compact .icon-svg, .atk-seg-compact .icon-sprite { width: 14px !important; height: 14px !important; }
  .atk-seg-dense { font-size: 10.5px !important; padding: 0 3px !important; gap: 2px !important; }
  .atk-seg-dense .icon-svg, .atk-seg-dense .icon-sprite { width: 12px !important; height: 12px !important; }
  .atk-seg-minor { min-width: 24px !important; padding: 0 2px !important; font-size: 11px !important; }
  .atk-seg-micro { min-width: 22px !important; padding: 0 1px !important; font-size: 9.5px !important; }
  .atk-spell-desc {
    font-size: 13.5px;
    font-style: italic;
    color: #EFE5CE;
    line-height: 1.38;
    padding: 4px 2px 2px 2px;
  }

  /* ================= VIEW #1: FORGED GAUGE + VALUE RAIL ================= */
  .atk-gauge-wrap { display: flex; flex-direction: column; gap: 6px; width: 100%; }
  .atk-gauge-track {
    width: 100%;
    height: 13px;
    border-radius: 3px;
    background: rgba(10,7,4,0.62);
    box-shadow: inset 0 1px 3px rgba(0,0,0,0.85);
    overflow: hidden;
    display: flex;
  }
  .atk-gauge-fill {
    height: 100%;
    display: flex;
    border: 1.5px solid #967240;
    border-radius: 3px;
    box-sizing: border-box;
    overflow: hidden;
    box-shadow: 0 1px 3px rgba(0,0,0,0.65);
    min-width: 14px;
  }
  .atk-gauge-seg {
    height: 100%;
    min-width: 4px;
    border-right: 1px solid rgba(18,12,8,0.65);
    box-shadow: inset 0 1px 0 rgba(255,255,255,0.28);
  }
  .atk-gauge-seg:last-child { border-right: none; }
  .atk-value-rail {
    display: flex;
    flex-wrap: nowrap;
    align-items: center;
    gap: 10px;
    min-height: 22px;
    overflow: hidden;
  }
  .atk-value-rail.rail-dense { gap: 6px; }
  .atk-rail-chip {
    display: inline-flex;
    align-items: center;
    gap: 4px;
    padding-bottom: 2px;
    border-bottom: 2px solid transparent;
    color: #FAF2E1;
    font-size: 13.5px;
    font-weight: 700;
    font-variant-numeric: tabular-nums;
    white-space: nowrap;
    text-shadow: 0 1px 2px rgba(0,0,0,0.9);
  }
  .atk-value-rail.rail-dense .atk-rail-chip { font-size: 11.5px; gap: 3px; }
  .atk-rail-chip .icon-svg, .atk-rail-chip .icon-sprite { width: 15px; height: 15px; flex-shrink: 0; }
  .atk-value-rail.rail-dense .atk-rail-chip .icon-svg,
  .atk-value-rail.rail-dense .atk-rail-chip .icon-sprite { width: 13px; height: 13px; }

  /* ================= VIEW #3: 2x2 MICRO-METER GRID ================= */
  .atk-micro-grid {
    display: grid;
    grid-template-columns: 149px 149px;
    gap: 6px 8px;
    width: 306px;
    max-width: 100%;
  }
  .atk-micro-cell {
    display: flex;
    align-items: center;
    gap: 5px;
    height: 20px;
    width: 149px;
    box-sizing: border-box;
  }
  .atk-micro-cell .icon-svg, .atk-micro-cell .icon-sprite { width: 15px; height: 15px; flex-shrink: 0; }
  .atk-micro-track {
    width: 68px;
    height: 11px;
    border-radius: 3px;
    background: rgba(10,7,4,0.72);
    border: 1px solid rgba(150,114,64,0.65);
    box-shadow: inset 0 1px 2px rgba(0,0,0,0.85);
    overflow: hidden;
    flex-shrink: 0;
  }
  .atk-micro-fill {
    height: 100%;
    min-width: 4px;
    border-radius: 2px;
    box-shadow: inset 0 1px 0 rgba(255,255,255,0.28);
  }
  .atk-micro-val {
    flex: 1;
    text-align: right;
    color: #FAF2E1;
    font-size: 12.5px;
    font-weight: 700;
    font-variant-numeric: tabular-nums;
    white-space: nowrap;
    text-shadow: 0 1px 2px rgba(0,0,0,0.9);
  }

  /* ================= FORGED BRONZE TROUGH + INLAID MEDALLIONS ================= */
  .atk-trough-wrap { display: flex; flex-direction: column; gap: 7px; width: 100%; }
  .atk-trough-outer {
    position: relative;
    width: 100%;
    height: 32px;
    padding: 0;
    box-sizing: border-box;
    background: linear-gradient(180deg, #0D0805 0%, #17100A 100%);
    border-style: solid;
    border-width: 5px;
    border-color: transparent;
    border-image-source: var(--sprite-bar-frame);
    border-image-slice: 16;
    border-image-width: 5px;
    border-image-repeat: stretch;
    box-shadow: 0 2px 6px rgba(0,0,0,0.78), inset 0 2px 5px rgba(0,0,0,0.92);
    overflow: hidden;
  }
  .atk-trough-fill {
    position: relative;
    height: 100%;
    display: flex;
    overflow: hidden;
    min-width: 12px;
    box-shadow: 2px 0 5px rgba(0,0,0,0.85);
  }
  .atk-trough-seg {
    height: 100%;
    min-width: 6px;
    border-right: 1.5px solid #24170E;
    box-shadow:
      inset 0 1.5px 0 rgba(255,248,230,0.62),
      inset 1.5px 0 0 rgba(255,248,230,0.36),
      inset -1.5px 0 0 rgba(0,0,0,0.48),
      inset 0 -1.5px 2px rgba(0,0,0,0.62);
    background-repeat: no-repeat;
    background-size: auto 100%;
    background-position: left center;
  }
  .atk-trough-seg:last-of-type { border-right: none; }

  .atk-medallion-rail {
    display: flex;
    flex-wrap: nowrap;
    align-items: center;
    gap: 16px;
  }
  .atk-medallion-rail.med-3 { gap: 10px; }
  .atk-medallion-rail.med-4 { gap: 6px; }
  .atk-medallion-item {
    display: inline-flex;
    align-items: center;
    gap: 6px;
    white-space: nowrap;
  }
  .atk-medallion-rail.med-4 .atk-medallion-item { gap: 3px; }
  .atk-med-socket {
    width: 28px;
    height: 28px;
    border-radius: 50%;
    display: inline-flex;
    align-items: center;
    justify-content: center;
    background: radial-gradient(circle at 45% 38%, var(--med-glow, rgba(212,163,90,0.45)) 0%, var(--med-deep, rgba(24,16,10,0.92)) 78%);
    border: 1.5px solid var(--med-rim, #9A7644);
    box-shadow: inset 0 1px 3px rgba(0,0,0,0.75), 0 1px 3px rgba(0,0,0,0.7);
    flex-shrink: 0;
  }

  /* ================= COMPACT HORIZONTAL BLOCK ROW ================= */
  .blk-compact-row {
    display: flex;
    align-items: center;
    gap: 10px;
    padding: 4px 0 2px 0;
    width: 100%;
  }
  .blk-shield-icon {
    width: 36px;
    height: 36px;
    display: inline-flex;
    align-items: center;
    justify-content: center;
    flex-shrink: 0;
    filter: drop-shadow(0 2px 4px rgba(0, 0, 0, 0.85));
  }
  .blk-shield-icon .tt-sprite-icon,
  .blk-shield-icon .tt-sprite-icon img,
  .blk-shield-icon .tt-svg-icon,
  .blk-shield-icon .tt-svg-icon svg {
    width: 34px !important;
    height: 34px !important;
  }
  .atk-effects {
    display: flex;
    flex-direction: column;
    gap: 3px;
    margin-top: 2px;
  }
  .atk-effect-note {
    display: flex;
    align-items: flex-start;
    gap: 6px;
    font-size: var(--tt-flavor-font-size);
    line-height: 1.32;
    color: #E4D8C1;
    text-shadow: 0 1px 2px rgba(0, 0, 0, 0.88);
  }
  .atk-effect-note .tt-sprite-icon,
  .atk-effect-note .tt-sprite-icon img,
  .atk-effect-note .tt-svg-icon,
  .atk-effect-note .tt-svg-icon svg {
    width: 14px !important;
    height: 14px !important;
    flex-shrink: 0;
  }
  .atk-effect-note .tt-sprite-icon,
  .atk-effect-note .tt-svg-icon {
    margin-top: 2px;
  }
  .atk-effect-title {
    font-weight: 700;
    color: #F6DE99;
  }
  .blk-compact-bar-wrap {
    flex: 1;
    min-width: 0;
  }
  .blk-compact-bar-wrap .atk-trough-outer { height: 30px; }
  .blk-compact-readout {
    display: inline-flex;
    align-items: center;
    gap: 5px;
    padding: 2px 9px;
    background: linear-gradient(180deg, #16100B 0%, #0E0A06 100%);
    border-style: solid;
    border-width: 3px;
    border-color: transparent;
    border-image-source: var(--sprite-bar-frame);
    border-image-slice: 16;
    border-image-width: 3px;
    border-image-repeat: stretch;
    box-shadow: 0 2px 4px rgba(0,0,0,0.75), inset 0 1px 3px rgba(0,0,0,0.85);
    font-size: 14.5px;
    font-weight: 700;
    font-variant-numeric: tabular-nums;
    white-space: nowrap;
    flex-shrink: 0;
  }
  .blk-readout-block { color: #FAF2E1; }
  .blk-readout-sep { color: #7C6340; font-weight: 400; }
  .blk-readout-parry { color: #F6DE99; }
  .atk-med-socket .icon-svg, .atk-med-socket .icon-sprite { width: 20px; height: 20px; }
  .atk-med-val {
    color: #FAF2E1;
    font-size: 17.5px;
    font-weight: 700;
    font-variant-numeric: tabular-nums;
    text-shadow: 0 1.5px 2.5px rgba(0,0,0,0.95);
    letter-spacing: 0.01em;
  }
  .atk-medallion-rail.med-3 .atk-med-socket { width: 24px; height: 24px; }
  .atk-medallion-rail.med-3 .atk-med-socket .icon-svg,
  .atk-medallion-rail.med-3 .atk-med-socket .icon-sprite { width: 17px; height: 17px; }
  .atk-medallion-rail.med-3 .atk-med-val { font-size: 15px; }
  .atk-medallion-rail.med-4 .atk-med-socket { width: 19px; height: 19px; }
  .atk-medallion-rail.med-4 .atk-med-socket .icon-svg,
  .atk-medallion-rail.med-4 .atk-med-socket .icon-sprite { width: 13px; height: 13px; }
  .atk-medallion-rail.med-4 .atk-med-val { font-size: 11.5px; letter-spacing: -0.01em; }

  /* Subtle ivory-harmonious pill tones (never loud neon) */
  .style-wood-bronze .atk-pill.tone-positive { color: #D4E8C4 !important; }
  .style-wood-bronze .atk-pill.tone-danger { color: #E8B7A6 !important; }
  .style-wood-bronze .atk-pill.tone-neutral { color: #FAF2E1 !important; }
  .style-wood-bronze .atk-pill.tone-accent { color: #F5E0A8 !important; }
  .style-wood-bronze .atk-pill.tone-magic { color: #DFD2FA !important; }

  /* ================= SIDE-BY-SIDE COMPARISON STAGE ================= */
  .compare-stage {
    width: 100%;
    display: flex;
    flex-direction: column;
    gap: 28px;
    align-items: center;
    padding-bottom: 40px;
  }
  .compare-row-block {
    display: flex;
    flex-direction: column;
    gap: 10px;
    align-items: center;
  }
  .compare-row-title {
    font-size: 15px;
    font-weight: 700;
    color: #F6DE99;
    letter-spacing: 0.04em;
    text-transform: uppercase;
  }
  .compare-pair {
    display: flex;
    flex-wrap: wrap;
    gap: 24px;
    justify-content: center;
    align-items: flex-start;
  }
  .compare-col {
    display: flex;
    flex-direction: column;
    gap: 8px;
    align-items: center;
  }
  .compare-col-label {
    font-size: 12px;
    font-weight: 600;
    color: #CFC3AF;
    padding: 3px 10px;
    border-radius: 12px;
    background: rgba(255,255,255,0.06);
    border: 1px solid rgba(212,163,90,0.28);
  }
  .compare-col-label.highlight {
    color: #F6DE99;
    background: rgba(212,163,90,0.18);
    border-color: #D4A35A;
  }
</style>
</head>
<body>
  <header class=""topbar"">
    <div>
      <div class=""topbar-title"">VikingLib TooltipDocument Previewer</div>
      <div class=""topbar-sub"">1:1 mirror of shared TooltipDocumentBuilder + embedded Wood &amp; Bronze PNG sprites</div>
    </div>
    <div class=""stage-meta"">
      <span class=""pill-badge"" id=""metaArchetype"">-</span>
      <span class=""pill-badge"" id=""metaStyle"">Wood &amp; Bronze</span>
      <span class=""pill-badge"" id=""metaMode"">Unified Single View</span>
    </div>
  </header>

  <div class=""workspace"">
    <aside class=""sidebar"">
      <div class=""control-group"">
        <h3>Item Source</h3>
        <div class=""seg-row"" id=""sourceModeControls"">
          <button class=""seg-btn active"" data-source=""compare"">Side-by-Side Mockup</button>
          <button class=""seg-btn"" data-source=""genealogy"">Genealogy Tree</button>
          <button class=""seg-btn"" data-source=""samples"">Samples</button>
        </div>
      </div>

      <div class=""control-group"" id=""genealogyGroup"">
        <h3>Valheim 1.0 Item Genealogy</h3>
        <div class=""genealogy-panel"">
          <input class=""genealogy-search"" id=""genealogySearch"" type=""text"" placeholder=""Search name, prefab, family, or class..."" />
          <div class=""genealogy-filters"" id=""genealogyFilters"">
            <button class=""g-filter-btn active"" data-gfilter=""all"">All</button>
            <button class=""g-filter-btn"" data-gfilter=""explicit"">Explicit</button>
            <button class=""g-filter-btn"" data-gfilter=""heuristic"">Heuristic</button>
            <button class=""g-filter-btn"" data-gfilter=""anomalies"">Anomalies</button>
            <button class=""g-filter-btn"" data-gfilter=""legacy"">Legacy</button>
          </div>
          <div class=""g-tree-actions"">
            <span id=""genealogySummary"">-</span>
            <span>
              <button type=""button"" id=""btnExpandAll"">Expand</button>
              <button type=""button"" id=""btnCollapseAll"">Collapse</button>
            </span>
          </div>
          <div class=""g-tree-scroll"" id=""genealogyTree""></div>
        </div>
      </div>

      <div class=""control-group"" id=""sampleItemsGroup"" style=""display:none;"">
        <h3>Test Items (test-items.yaml)</h3>
        <div class=""item-list"" id=""itemList""></div>
      </div>

      <div class=""control-group"">
        <h3>Render Style</h3>
        <div class=""seg-row"" id=""styleControls"">
          <button class=""seg-btn active"" data-style=""wood-bronze"">Wood &amp; Bronze</button>
          <button class=""seg-btn"" data-style=""plain"">Plain HTML/CSS</button>
        </div>
      </div>

      <div class=""control-group"">
        <h3>View Mode</h3>
        <div class=""seg-row"" id=""viewModeControls"">
          <button class=""seg-btn active"" data-viewmode=""unified"">Unified Single View</button>
          <button class=""seg-btn"" data-viewmode=""split"">Compact + [Alt] Split</button>
        </div>
      </div>

      <div class=""control-group seg-group-dim"" id=""detailModeGroup"">
        <h3>Detail Mode (Hold [Alt])</h3>
        <div class=""seg-row"" id=""modeControls"">
          <button class=""seg-btn active"" data-mode=""compact"">Compact</button>
          <button class=""seg-btn"" data-mode=""extended"">Extended [Alt]</button>
        </div>
      </div>

      <div class=""control-group"">
        <h3>Damage Bar View</h3>
        <div class=""seg-row"" id=""barStyleControls"">
          <button class=""seg-btn active"" data-barstyle=""trough-medallions"">Forged Trough + Medallions</button>
          <button class=""seg-btn"" data-barstyle=""gauge-rail"">#1 Thin Gauge + Rail</button>
          <button class=""seg-btn"" data-barstyle=""micro-grid"">#3 2×2 Grid</button>
        </div>
      </div>

      <div class=""control-group"">
        <h3>Flavor Text Placement</h3>
        <div class=""seg-row"" id=""flavorControls"">
          <button class=""seg-btn active"" data-flavor=""header"">Under Header</button>
          <button class=""seg-btn"" data-flavor=""footer"">Above Footer</button>
          <button class=""seg-btn"" data-flavor=""hidden"">Hidden</button>
        </div>
      </div>

      <div class=""control-group"">
        <h3>Cross-Mod Contributors</h3>
        <div class=""check-list"" id=""contribList""></div>
      </div>
    </aside>

    <main class=""stage"">
      <div class=""compare-stage"" id=""compareStage"" style=""display:none;""></div>
      <div class=""genealogy-breadcrumb"" id=""genealogyBreadcrumb"" style=""display:none;""></div>
      <div class=""tooltip-panel style-wood-bronze preset-tabular"" id=""tooltipRoot""></div>

      <div class=""inspector"" id=""inspectorDrawer"">
        <div class=""inspector-bar"" id=""inspectorToggle"">
          <span>Inspect TooltipDocument (Raw C# JSON)</span>
          <span id=""inspectorArrow"">Show ▼</span>
        </div>
        <pre id=""inspectorJson""></pre>
      </div>
    </main>
  </div>

<script>
const PREVIEW_DATA = ");
            sb.Append(dataJson);
            sb.Append(@";

const TONE_COLORS = {
  Neutral: 'var(--tone-neutral)',
  Accent: 'var(--tone-accent)',
  Positive: 'var(--tone-positive)',
  Warning: 'var(--tone-warning)',
  Danger: 'var(--tone-danger)',
  Magic: 'var(--tone-magic)',
  Muted: 'var(--tone-muted)'
};

const SPRITE_MAP = {
  durability: 'stat_durability_anvil',
  backstab_knife: 'stat_backstab_knife',
  cleave: 'stat_cleave',
  stamina: 'stat_stamina',
  stagger: 'stat_stagger',
  block: 'stat_block_shield',
  armor: 'stat_armor',
  parry: 'stat_parry',
  weight: 'stat_weight',
  crafter: 'stat_crafter',
  speed: 'stat_speed',
  health: 'stat_health',
  hp_regen: 'stat_hp_regen',
  insulation: 'stat_insulation',
  climate: 'stat_insulation',
  eitr: 'stat_eitr',
  ranged: 'stat_ranged',
  projectile: 'stat_ranged',
  bleed: 'stat_bleed',
  knockback: 'stat_knockback',
  attack_speed: 'stat_attack_speed',
  bow_draw: 'stat_bow_draw',
  stealth: 'stat_stealth',
  keystone: 'stat_keystone',
  warmth: 'stat_warmth',
  wet: 'stat_wet',
  wind: 'stat_wind',
  portal: 'stat_portal',
  blood_magic: 'stat_blood_magic',
  carry_weight: 'stat_carry_weight',
  rested: 'stat_rested',
  tame: 'stat_tame',
  nutrition: 'stat_nutrition',
  duration: 'stat_duration',
  no_teleport: 'stat_no_teleport',
  consumable: 'stat_consumable',
  star: 'stat_star',
  damage_slash: 'elem_slash',
  slash: 'elem_slash',
  damage_pierce: 'elem_pierce',
  pierce: 'elem_pierce',
  damage_blunt: 'elem_blunt',
  blunt: 'elem_blunt',
  damage_fire: 'elem_fire',
  fire: 'elem_fire',
  damage_frost: 'elem_frost',
  frost: 'elem_frost',
  damage_lightning: 'elem_lightning',
  lightning: 'elem_lightning',
  damage_poison: 'elem_poison',
  poison: 'elem_poison',
  damage_spirit: 'elem_spirit',
  spirit: 'elem_spirit',
  damage_physical: 'elem_physical',
  physical: 'elem_physical',
  damage_chop: 'elem_physical',
  chop: 'elem_physical',
  damage_pickaxe: 'elem_pickaxe',
  pickaxe: 'elem_pickaxe'
};

const urlParams = new URLSearchParams(window.location.search);
const initItem = parseInt(urlParams.get('item') || '0', 10);
const initSource = urlParams.get('source') || (PREVIEW_DATA.genealogy ? 'compare' : 'samples');
const state = {
  sourceMode: initSource,
  itemIndex: (!isNaN(initItem) && initItem >= 0 && initItem < PREVIEW_DATA.items.length) ? initItem : 0,
  genealogyIndex: 0,
  treeQuery: '',
  treeFilter: 'all',
  collapsedNodes: new Set(),
  style: 'wood-bronze',
  viewMode: 'unified',
  preset: 'tabular',
  extended: false,
  altHeld: false,
  attackView: 'arcbars',
  barStyle: 'trough-medallions',
  flavor: 'header',
  contribMask: 0
};

if (PREVIEW_DATA.genealogy && PREVIEW_DATA.genealogy.items.length > 0) {
  const defaultIdx = PREVIEW_DATA.genealogy.items.findIndex(x => x.prefabId === 'SwordSilver');
  state.genealogyIndex = defaultIdx >= 0 ? defaultIdx : 0;
  // Collapse all family leaf folders initially except the one containing the default selected item
  const defaultFam = PREVIEW_DATA.genealogy.items[state.genealogyIndex].familyId;
  (function collapseFamilies(node) {
    if (node.kind === 'family' && node.familyId !== defaultFam) {
      state.collapsedNodes.add(node.id);
    }
    (node.children || []).forEach(collapseFamilies);
  })(PREVIEW_DATA.genealogy.root);
}

PREVIEW_DATA.contributors.forEach(c => { state.contribMask |= c.bit; });

const ICONS = {
  damage_slash: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.6"" stroke-linecap=""round""><path d=""M3 13L13 3M9.5 3.5L12.5 6.5M2.5 10.5L5.5 13.5""/></svg>',
  slash: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.6"" stroke-linecap=""round""><path d=""M3 13L13 3M9.5 3.5L12.5 6.5M2.5 10.5L5.5 13.5""/></svg>',
  damage_pierce: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.6"" stroke-linecap=""round"" stroke-linejoin=""round""><path d=""M2 14L13 3M8 3h5v5""/></svg>',
  pierce: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.6"" stroke-linecap=""round"" stroke-linejoin=""round""><path d=""M2 14L13 3M8 3h5v5""/></svg>',
  damage_blunt: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.6"" stroke-linecap=""round"" stroke-linejoin=""round""><path d=""M3 13l6-6M7 4l5 5-2 2-5-5 2-2z""/></svg>',
  blunt: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.6"" stroke-linecap=""round"" stroke-linejoin=""round""><path d=""M3 13l6-6M7 4l5 5-2 2-5-5 2-2z""/></svg>',
  damage_spirit: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.5"" stroke-linecap=""round"" stroke-linejoin=""round""><path d=""M8 2l1.6 4.2L14 8l-4.4 1.8L8 14l-1.6-4.2L2 8l4.4-1.8z""/></svg>',
  spirit: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.5"" stroke-linecap=""round"" stroke-linejoin=""round""><path d=""M8 2l1.6 4.2L14 8l-4.4 1.8L8 14l-1.6-4.2L2 8l4.4-1.8z""/></svg>',
  damage_poison: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.5"" stroke-linecap=""round"" stroke-linejoin=""round""><path d=""M8 2.2C6 5.2 4 7.4 4 10a4 4 0 008 0c0-2.6-2-4.8-4-7.8z""/></svg>',
  poison: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.5"" stroke-linecap=""round"" stroke-linejoin=""round""><path d=""M8 2.2C6 5.2 4 7.4 4 10a4 4 0 008 0c0-2.6-2-4.8-4-7.8z""/></svg>',
  armor: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.5"" stroke-linejoin=""round""><path d=""M8 2L3 4v4c0 3.2 2.2 5.3 5 6 2.8-.7 5-2.8 5-6V4L8 2z""/></svg>',
  block: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.6"" stroke-linejoin=""round""><path d=""M3 3h10v5c0 3.3-2.2 5.2-5 6-2.8-.8-5-2.7-5-6V3z""/></svg>',
  parry: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.6"" stroke-linecap=""round""><path d=""M3 12L12 3M4 4l8 8M10 3h3v3""/></svg>',
  stamina: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.6"" stroke-linecap=""round"" stroke-linejoin=""round""><path d=""M9.5 2L4 9h4l-1.5 5L12 7H8l1.5-5z""/></svg>',
  health: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.5"" stroke-linejoin=""round""><path d=""M8 13.5S2.5 9.8 2.5 5.8A3 3 0 018 4a3 3 0 015.5 1.8c0 4-5.5 7.7-5.5 7.7z""/></svg>',
  hp_regen: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.6"" stroke-linecap=""round""><path d=""M8 3v10M3 8h10""/></svg>',
  duration: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.5"" stroke-linecap=""round""><circle cx=""8"" cy=""8"" r=""5.5""/><path d=""M8 5v3.2l2.2 1.3""/></svg>',
  durability: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.5"" stroke-linecap=""round"" stroke-linejoin=""round""><path d=""M3 13l5-5M6.5 4.5l3-2 4 4-2 3-5-5z""/></svg>',
  weight: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.5"" stroke-linejoin=""round""><path d=""M5.5 5.5a2.5 2.5 0 015 0M3 6h10l1 7.5H2L3 6z""/></svg>',
  crafter: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.5"" stroke-linecap=""round"" stroke-linejoin=""round""><path d=""M2.5 10.5h11l-1.5 3h-8l-1.5-3zM5 10.5V7h6v3.5M8 2.5v2.5""/></svg>',
  cleave: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.6"" stroke-linecap=""round""><path d=""M3 12A7 7 0 0113 4""/><path d=""M5 13A5 5 0 0112 7""/></svg>',
  backstab_knife: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.6"" stroke-linecap=""round"" stroke-linejoin=""round""><path d=""M12 2L5 9l2 2 7-7-2-2zM5 9l-3 5 5-3""/></svg>',
  stagger: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.6"" stroke-linecap=""round"" stroke-linejoin=""round""><path d=""M8 2l1.8 3.6L14 6l-3 3 .8 4.5L8 11.4 4.2 13.5 5 9 2 6l4.2-.4z""/></svg>',
  arc: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.6"" stroke-linecap=""round""><path d=""M8 13L3 5M8 13l5-8M3.5 5.5a7 7 0 019 0""/></svg>',
  speed: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.6"" stroke-linecap=""round""><path d=""M2 5h8M4 8h10M2 11h7""/></svg>',
  no_teleport: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.5"" stroke-linecap=""round""><circle cx=""8"" cy=""8"" r=""5.5""/><path d=""M4.2 4.2l7.6 7.6""/></svg>',
  consumable: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.5"" stroke-linecap=""round"" stroke-linejoin=""round""><path d=""M6 2h4v2.5l2.5 5.5a2 2 0 01-1.8 2.8H5.3A2 2 0 013.5 10L6 4.5V2z""/></svg>',
  nutrition: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.5"" stroke-linecap=""round"" stroke-linejoin=""round""><path d=""M4 2v5a2 2 0 004 0V2M6 2v12M11.5 2v12M11.5 2c1.5 1 2 3 2 5h-2""/></svg>',
  climate: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.5"" stroke-linecap=""round""><path d=""M8 2v12M3.5 4.5l9 7M12.5 4.5l-9 7""/></svg>',
  keystone: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.5"" stroke-linejoin=""round""><path d=""M8 2l5 4-5 8-5-8 5-4z""/></svg>',
  sword_silver: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.5"" stroke-linecap=""round""><path d=""M3 13L13 3M9 4l3 3M4 9l3 3""/></svg>',
  sword_bronze: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.5"" stroke-linecap=""round""><path d=""M3 13L13 3M9 4l3 3M4 9l3 3""/></svg>',
  knife_blackmetal: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.5"" stroke-linecap=""round"" stroke-linejoin=""round""><path d=""M3 13l3-3M6 10l7-7-2 5-3 2-2 0z""/></svg>',
  battleaxe_blackmetal: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.5"" stroke-linecap=""round"" stroke-linejoin=""round""><path d=""M3 13L12 4M8 3c3 0 5 2 5 5l-3-1-2-4z""/></svg>',
  shield_blackmetal_tower: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.5"" stroke-linejoin=""round""><path d=""M3 2.5h10v6c0 3.3-2.2 4.8-5 5.5-2.8-.7-5-2.2-5-5.5v-6z""/></svg>',
  armor_padded_cuirass: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.5"" stroke-linejoin=""round""><path d=""M5 2.5L2.5 5 4 7v6.5h8V7l1.5-2L11 2.5a3 3 0 01-6 0z""/></svg>',
  food_blood_pudding: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.5"" stroke-linejoin=""round""><path d=""M3 10.5c0-3 2.2-5.5 5-5.5s5 2.5 5 5.5H3zM2 12.5h12""/></svg>',
  ore_silver: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.5"" stroke-linejoin=""round""><path d=""M4 12L2.5 8 6 4l5.5 1 2 4.5L10.5 12H4z""/></svg>',
  bow_draugr_fang: '<svg viewBox=""0 0 16 16"" fill=""none"" stroke=""currentColor"" stroke-width=""1.5"" stroke-linecap=""round""><path d=""M4 2.5c5 2.5 5 8.5 0 11M4 2.5v11M4 8h9M11 6l2 2-2 2""/></svg>'
};

function renderIcon(iconId, color) {
  if (!iconId) return '';
  if (state.style === 'wood-bronze') {
    const spriteKey = SPRITE_MAP[iconId] || SPRITE_MAP[iconId.toLowerCase()];
    const spriteUri = spriteKey && PREVIEW_DATA.sprites ? PREVIEW_DATA.sprites[spriteKey] : null;
    if (spriteUri) {
      return `<span class=""tt-sprite-icon"" title=""${esc(iconId)}""><img src=""${spriteUri}"" alt=""${esc(iconId)}"" /></span>`;
    }
  }
  const svg = ICONS[iconId] || ICONS[iconId.toLowerCase()];
  if (!svg) return '';
  const style = color ? ` style=""color:${color}""` : '';
  return `<span class=""tt-svg-icon""${style} title=""${esc(iconId)}"">${svg}</span>`;
}

function esc(str) {
  if (str == null) return '';
  return String(str)
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/""/g, '&quot;');
}

function toRoman(n) {
  const map = [[10,'X'],[9,'IX'],[5,'V'],[4,'IV'],[1,'I']];
  let res = '';
  for (const [v, s] of map) {
    while (n >= v) { res += s; n -= v; }
  }
  return res || String(n);
}

function renderQuality(header) {
  if (!header.quality || header.qualityStyle === 'None') return '';
  if (header.qualityStyle === 'Stars') {
    const max = header.maxQuality || header.quality;
    if (state.style === 'wood-bronze' && PREVIEW_DATA.sprites && PREVIEW_DATA.sprites.stat_star) {
      const starUri = PREVIEW_DATA.sprites.stat_star;
      let starsHtml = '';
      for (let i = 0; i < header.quality; i++) {
        starsHtml += `<img class=""tt-star-icon"" src=""${starUri}"" alt=""★"" />`;
      }
      return `<span class=""tt-quality-stars"">${starsHtml}</span>`;
    }
    const filled = '★'.repeat(header.quality);
    return `<span class=""tt-quality-stars"">${filled}</span>`;
  }
  if (header.qualityStyle === 'TierBadge') {
    return `<span class=""tt-quality-badge"">TIER ${header.quality}</span>`;
  }
  if (header.qualityStyle === 'RomanNumerals') {
    return `<span class=""tt-quality-badge"">${toRoman(header.quality)}</span>`;
  }
  return '';
}

function isBlockVisible(block, isExt) {
  if (block.visibility === 'CompactOnly') return !isExt;
  if (block.visibility === 'ExtendedOnly') return isExt;
  return true;
}

function formatSegRange(seg) {
  const minV = Math.round(seg.minValue || 0);
  const maxV = Math.round(seg.maxValue || 0);
  return minV === maxV ? `${maxV}` : `${minV}\u2013${maxV}`;
}

function renderArcSvg(arcSpec, color, compassMaxMeters) {
  const deg = Math.max(5, Math.min(360, (arcSpec && arcSpec.angleDegrees) || 90));
  const reachM = Math.max(0.5, (arcSpec && arcSpec.reachMeters) || 2.0);
  const rad = (deg * Math.PI) / 180;
  const maxR = 23;
  const cx = 28, cy = 28;
  const isWood = state.style === 'wood-bronze';

  // Fixed 1m-per-ring etched-bronze compass (e.g. 1m, 2m, 3m, 4m)
  const rings = Math.max(2, Math.min(6, Math.ceil(Math.max(compassMaxMeters || 4, 4))));
  const ringColor = isWood ? 'rgba(214, 178, 112, 0.36)' : 'rgba(0, 0, 0, 0.22)';

  let ringsHtml = '';
  for (let i = 1; i <= rings; i++) {
    const rr = (i / rings) * maxR;
    ringsHtml += `<circle cx=""${cx}"" cy=""${cy}"" r=""${rr.toFixed(1)}"" fill=""none"" stroke=""${ringColor}"" stroke-width=""1"" />`;
  }

  // Cone radius strictly proportional to reachM / rings
  const coneR = maxR * Math.max(0.22, Math.min(1.0, reachM / rings));
  const isFullCircle = deg >= 359.5;
  const startAngle = -Math.PI / 2 - rad / 2;
  const endAngle = -Math.PI / 2 + rad / 2;
  const x1 = (cx + coneR * Math.cos(startAngle)).toFixed(1);
  const y1 = (cy + coneR * Math.sin(startAngle)).toFixed(1);
  const x2 = (cx + coneR * Math.cos(endAngle)).toFixed(1);
  const y2 = (cy + coneR * Math.sin(endAngle)).toFixed(1);
  const largeArc = deg > 180 ? 1 : 0;

  const wedgePath = (fill, stroke, strokeW, extraAttrs) => isFullCircle
    ? `<circle cx=""${cx}"" cy=""${cy}"" r=""${coneR.toFixed(1)}"" fill=""${fill}"" stroke=""${stroke}"" stroke-width=""${strokeW}""${extraAttrs || ''} />`
    : `<path d=""M ${cx} ${cy} L ${x1} ${y1} A ${coneR.toFixed(1)} ${coneR.toFixed(1)} 0 ${largeArc} 1 ${x2} ${y2} Z"" fill=""${fill}"" stroke=""${stroke}"" stroke-width=""${strokeW}"" stroke-linejoin=""round""${extraAttrs || ''} />`;

  if (isWood) {
    const gradId = 'arcGlow_' + Math.round(deg) + '_' + Math.round(reachM * 10);
    return `<svg width=""56"" height=""56"" viewBox=""0 0 56 56"">
      <defs>
        <radialGradient id=""${gradId}"" cx=""${cx}"" cy=""${cy}"" r=""${coneR.toFixed(1)}"" gradientUnits=""userSpaceOnUse"">
          <stop offset=""0%"" stop-color=""#E5A93C"" stop-opacity=""0.28""/>
          <stop offset=""70%"" stop-color=""#F0BC52"" stop-opacity=""0.68""/>
          <stop offset=""100%"" stop-color=""#FFF0B8"" stop-opacity=""0.95""/>
        </radialGradient>
      </defs>
      ${ringsHtml}
      ${wedgePath(`url(#${gradId})`, '#FFE699', '1.4')}
      <circle cx=""${cx}"" cy=""${cy}"" r=""2.2"" fill=""#F5C251""/>
    </svg>`;
  }

  return `<svg width=""56"" height=""56"" viewBox=""0 0 56 56"">
    ${ringsHtml}
    ${wedgePath(color, color, '1.4', ' fill-opacity=""0.28""')}
    <circle cx=""${cx}"" cy=""${cy}"" r=""2.0"" fill=""var(--parchment)""/>
  </svg>`;
}

const BAR_HALF_DAMAGE = 90;
const BAR_HALF_BLOCK = 70;
const BAR_HALF_FOOD = 60;

function computeBarPct(x, c) {
  if (!x || x <= 0) return 0;
  const f = Math.max(0, Math.min(1, x / (x + Math.max(1, c))));
  return Math.round(f * 1000) / 10;
}

function resolvePaintedBarUri(iconKey) {
  if (!PREVIEW_DATA.sprites) return null;
  const k = (iconKey || '').replace(/^damage_/, '').toLowerCase();
  return PREVIEW_DATA.sprites['bar_' + k] || null;
}

function isNonCombatBarSegment(seg) {
  const k = ((seg && seg.iconId) || '').replace(/^damage_/, '').toLowerCase();
  return k === 'chop' || k === 'pickaxe';
}

function renderAttackRow(block, compassMaxMeters) {
  const segs = block.segments || [];
  const barSegs = segs.filter(s => !isNonCombatBarSegment(s));
  const pills = block.pills || [];
  const arc = block.arc;
  const toneColor = 'var(--tone-accent)';

  const rowSum = barSegs.reduce((s, x) => s + Math.max(x.maxValue || 0, x.minValue || 0), 0);
  const barPct = computeBarPct(rowSum, BAR_HALF_DAMAGE);

  const SEGMENT_GRADIENTS = {
    damage_slash: ['#B3BDC9', '#5A636E'],
    slash: ['#B3BDC9', '#5A636E'],
    damage_frost: ['#7AD8FA', '#266E9C'],
    frost: ['#7AD8FA', '#266E9C'],
    damage_spirit: ['#E6D6FF', '#8966C7'],
    spirit: ['#E6D6FF', '#8966C7'],
    damage_lightning: ['#A385FF', '#4C2E9E'],
    lightning: ['#A385FF', '#4C2E9E'],
    damage_fire: ['#F08B42', '#9E3818'],
    fire: ['#F08B42', '#9E3818'],
    damage_pierce: ['#DC9B52', '#7B4A1B'],
    pierce: ['#DC9B52', '#7B4A1B'],
    damage_poison: ['#72C75E', '#2F6624'],
    poison: ['#72C75E', '#2F6624'],
    damage_blunt: ['#BC9873', '#694B30'],
    blunt: ['#BC9873', '#694B30'],
    damage_chop: ['#C29C78', '#6B4C32'],
    chop: ['#C29C78', '#6B4C32'],
    damage_pickaxe: ['#A5B2C6', '#566070'],
    pickaxe: ['#A5B2C6', '#566070']
  };
  const segCount = segs.length;
  const estBarPx = 306 * (barPct / 100);
  const densityCls = segCount >= 4 ? ' atk-seg-dense' : (segCount === 3 ? ' atk-seg-compact' : '');
  const segsHtml = segs.map(s => {
    const segText = formatSegRange(s);
    const segVal = Math.max(1, s.maxValue || s.minValue || 1);
    const share = rowSum > 0.01 ? (segVal / rowSum) : 1;
    const estSegPx = estBarPx * share;
    const isMinor = segCount > 1 && estSegPx < 62;
    const isMicro = segCount > 1 && estSegPx < 36;
    const minorCls = isMicro ? ' atk-seg-micro' : (isMinor ? ' atk-seg-minor' : '');
    const iconKey = (s.iconId || '').toLowerCase();
    const grad = state.style === 'wood-bronze' ? SEGMENT_GRADIENTS[iconKey] : null;
    const bgStyle = grad
      ? `linear-gradient(180deg, ${grad[0]} 0%, ${grad[1]} 100%)`
      : (s.colorHex || '#D9D9D9');
    const iconColor = state.style === 'wood-bronze' ? '#FAF2E1' : '#120E0B';
    const iconPart = isMinor ? '' : renderIcon(s.iconId, iconColor);
    return `<div class=""atk-seg${densityCls}${minorCls}"" style=""flex:${segVal} 1 0%;background:${bgStyle}"" title=""${esc(s.label)}: ${segText}"">
      ${iconPart}<span>${segText}</span>
    </div>`;
  }).join('');

  const pillsHtml = pills.map(p => {
    const toneKey = (p.tone || 'Neutral').toLowerCase();
    const pColor = TONE_COLORS[p.tone] || TONE_COLORS.Neutral;
    const text = p.labelText ? `${p.valueText} ${p.labelText}` : p.valueText;
    return `<span class=""atk-pill tone-${toneKey}"" style=""color:${pColor}"">${renderIcon(p.iconId, pColor)}<span>${esc(text)}</span></span>`;
  }).join('');

  const specialTraits = block.specialTraits || [];
  const traitsHtml = specialTraits.map(t => {
    const text = t.labelText ? `${t.valueText} ${t.labelText}`.trim() : (t.valueText || '');
    return `<span class=""atk-special-trait"">${renderIcon(t.iconId, '#F0C869')}<span>${esc(text)}</span></span>`;
  }).join('');

  const effects = block.effects || [];
  const effectsHtml = effects.map(fx => {
    const titlePart = fx.title ? `<span class=""atk-effect-title"">${esc(fx.title)}:</span> ` : '';
    return `<div class=""atk-effect-note"">${renderIcon(fx.iconId || 'keystone', '#F6DE99')}<span>${titlePart}${esc(fx.body || '')}</span></div>`;
  }).join('');

  const leftIconKey = block.leftIconId || 'ranged';
  const arcHtml = arc && arc.angleDegrees > 0
    ? `${renderArcSvg(arc, toneColor, compassMaxMeters)}<span class=""atk-arc-caption"">${esc(arc.label || '')}</span>`
    : `<span class=""atk-ranged-icon"">${renderIcon(leftIconKey, '#FAF2E1')}</span>`;

  let barHtml = '';
  if (segs.length > 0) {
    if (state.barStyle === 'trough-medallions') {
      const troughSegsHtml = barSegs.map(s => {
        const segVal = Math.max(1, s.maxValue || s.minValue || 1);
        const iconKey = (s.iconId || '').toLowerCase();
        const grad = state.style === 'wood-bronze' ? SEGMENT_GRADIENTS[iconKey] : null;
        const barUri = state.style === 'wood-bronze' ? resolvePaintedBarUri(iconKey) : null;
        const bgStyle = barUri
          ? `url('${barUri}') left center / auto 100% no-repeat`
          : (grad ? `linear-gradient(180deg, ${grad[0]} 0%, ${grad[1]} 100%)` : (s.colorHex || '#D9D9D9'));
        return `<div class=""atk-trough-seg"" style=""flex:${segVal} 1 0%;background:${bgStyle}"" title=""${esc(s.label)}: ${formatSegRange(s)}""></div>`;
      }).join('');
      const troughHtml = barSegs.length > 0
        ? `<div class=""atk-trough-outer"">
          <div class=""atk-trough-fill"" style=""width:${barPct}%"">${troughSegsHtml}</div>
        </div>`
        : '';
      const railModeCls = segs.length >= 4 ? ' med-4' : (segs.length === 3 ? ' med-3' : '');
      const medChipsHtml = segs.map(s => {
        const segText = formatSegRange(s);
        const iconKey = (s.iconId || '').toLowerCase();
        const grad = SEGMENT_GRADIENTS[iconKey];
        const rimCol = grad ? grad[0] : (s.colorHex || '#D4A35A');
        const glowCol = grad ? `${grad[0]}66` : 'rgba(212,163,90,0.38)';
        const deepCol = grad ? `${grad[1]}CC` : 'rgba(24,16,10,0.92)';
        return `<span class=""atk-medallion-item"" title=""${esc(s.label)}"">
          <span class=""atk-med-socket"" style=""--med-rim:${rimCol};--med-glow:${glowCol};--med-deep:${deepCol}"">${renderIcon(s.iconId, '#FAF2E1')}</span>
          <span class=""atk-med-val"">${segText}</span>
        </span>`;
      }).join('');
      barHtml = `<div class=""atk-trough-wrap"">
        ${troughHtml}
        <div class=""atk-medallion-rail${railModeCls}"">${medChipsHtml}</div>
      </div>`;
    } else if (state.barStyle === 'gauge-rail') {
      const gaugeSegsHtml = segs.map(s => {
        const segVal = Math.max(1, s.maxValue || s.minValue || 1);
        const iconKey = (s.iconId || '').toLowerCase();
        const grad = state.style === 'wood-bronze' ? SEGMENT_GRADIENTS[iconKey] : null;
        const bgStyle = grad ? `linear-gradient(180deg, ${grad[0]} 0%, ${grad[1]} 100%)` : (s.colorHex || '#D9D9D9');
        return `<div class=""atk-gauge-seg"" style=""flex:${segVal} 1 0%;background:${bgStyle}"" title=""${esc(s.label)}: ${formatSegRange(s)}""></div>`;
      }).join('');
      const railDense = segs.length >= 4 ? ' rail-dense' : '';
      const railChipsHtml = segs.map(s => {
        const segText = formatSegRange(s);
        const iconKey = (s.iconId || '').toLowerCase();
        const grad = SEGMENT_GRADIENTS[iconKey];
        const accentCol = grad ? grad[0] : (s.colorHex || '#D9D9D9');
        return `<span class=""atk-rail-chip"" style=""border-bottom-color:${accentCol}"" title=""${esc(s.label)}"">
          ${renderIcon(s.iconId, '#FAF2E1')}<span>${segText}</span>
        </span>`;
      }).join('');
      barHtml = `<div class=""atk-gauge-wrap"">
        <div class=""atk-gauge-track""><div class=""atk-gauge-fill"" style=""width:${barPct}%"">${gaugeSegsHtml}</div></div>
        <div class=""atk-value-rail${railDense}"">${railChipsHtml}</div>
      </div>`;
    } else if (state.barStyle === 'micro-grid') {
      const sortedSegs = [...segs].sort((a, b) => Math.max(b.maxValue || 0, b.minValue || 0) - Math.max(a.maxValue || 0, a.minValue || 0));
      const cellsHtml = sortedSegs.map(s => {
        const segText = formatSegRange(s);
        const segVal = Math.max(1, s.maxValue || s.minValue || 1);
        const cellPct = Math.round(Math.max(6, Math.min(100, (segVal / (segVal + 80)) * 100)));
        const iconKey = (s.iconId || '').toLowerCase();
        const grad = state.style === 'wood-bronze' ? SEGMENT_GRADIENTS[iconKey] : null;
        const bgStyle = grad ? `linear-gradient(180deg, ${grad[0]} 0%, ${grad[1]} 100%)` : (s.colorHex || '#D9D9D9');
        return `<div class=""atk-micro-cell"" title=""${esc(s.label)}: ${segText}"">
          ${renderIcon(s.iconId, '#FAF2E1')}
          <div class=""atk-micro-track""><div class=""atk-micro-fill"" style=""width:${cellPct}%;background:${bgStyle}""></div></div>
          <span class=""atk-micro-val"">${segText}</span>
        </div>`;
      }).join('');
      barHtml = `<div class=""atk-micro-grid"">${cellsHtml}</div>`;
    } else {
      barHtml = `<div class=""atk-stacked-row"">
        <div class=""atk-stacked-track"">
          <div class=""atk-stacked-fill"" style=""width:${barPct}%"">${segsHtml}</div>
        </div>
      </div>`;
    }
  } else if (block.spellDescription) {
    barHtml = `<div class=""atk-spell-desc"">${esc(block.spellDescription)}</div>`;
  }

  return `<div class=""atk-arc-card"">
    <div class=""atk-arc-box"">
      <span class=""atk-badge"">${esc(block.title)}</span>
      ${arcHtml}
    </div>
    <div class=""atk-bars"">
      ${barHtml}
      ${pillsHtml ? `<div class=""atk-meta-pills"">${pillsHtml}</div>` : ''}
      ${traitsHtml ? `<div class=""atk-special-traits"">${traitsHtml}</div>` : ''}
      ${effectsHtml ? `<div class=""atk-effects"">${effectsHtml}</div>` : ''}
    </div>
  </div>`;
}

function renderAttackStrip(block) {
  const segs = block.segments || [];
  const pills = block.pills || [];
  const dmgHtml = segs.map(s => {
    const segText = formatSegRange(s);
    const color = s.colorHex || 'var(--tone-neutral)';
    return `<span class=""atk-dmg-pill"" style=""color:${color}"">${renderIcon(s.iconId, color)}${segText}</span>`;
  }).join('');
  const pillsHtml = pills.map(p => {
    const pColor = TONE_COLORS[p.tone] || TONE_COLORS.Neutral;
    return `<span class=""atk-pill"" title=""${esc(p.labelText)}"">${renderIcon(p.iconId, pColor)}${esc(p.valueText)}</span>`;
  }).join('');
  return `<div class=""atk-strip"">
    <span class=""atk-badge"">${esc(block.title)}</span>
    <div class=""atk-dmg-list"">${dmgHtml}</div>
    <div class=""atk-pills"">${pillsHtml}</div>
  </div>`;
}

function renderAttackMatrix(blocks) {
  const firstSegIcon = (blocks[0] && blocks[0].segments && blocks[0].segments[0] && blocks[0].segments[0].iconId) || 'damage_slash';
  const rowsHtml = blocks.map(b => {
    const segs = b.segments || [];
    const pills = b.pills || [];
    const findPill = (id) => pills.find(p => p.iconId === id);
    const stamina = findPill('stamina');
    const stagger = findPill('stagger');
    const cleave = findPill('cleave');
    const dmgHtml = segs.map(s => {
      const segText = formatSegRange(s);
      const color = s.colorHex || 'var(--tone-neutral)';
      return `<span style=""color:${color};display:inline-flex;align-items:center;gap:2px;margin-right:4px;"">${renderIcon(s.iconId, color)}${segText}</span>`;
    }).join('');
    const arcTxt = b.arc ? esc(b.arc.label || '') : '-';
    return `<tr>
      <td><span class=""atk-badge"">${esc(b.title)}</span></td>
      <td>${dmgHtml}</td>
      <td>${stagger ? esc(stagger.valueText) : '1×'}</td>
      <td>${cleave ? esc(cleave.valueText) : '0%'}</td>
      <td>${stamina ? esc(stamina.valueText) : '-'}</td>
      <td style=""color:var(--muted-parchment)"">${arcTxt}</td>
    </tr>`;
  }).join('');

  return `<table class=""atk-matrix"">
    <thead>
      <tr>
        <th>Atk</th>
        <th title=""Damage"">${renderIcon(firstSegIcon, 'var(--tone-accent)')}</th>
        <th title=""Stagger"">${renderIcon('stagger', 'var(--tone-warning)')}</th>
        <th title=""Cleave"">${renderIcon('cleave', 'var(--tone-positive)')}</th>
        <th title=""Stamina"">${renderIcon('stamina', 'var(--tone-accent)')}</th>
        <th title=""Arc / Reach"">${renderIcon('arc', 'var(--muted-parchment)')}</th>
      </tr>
    </thead>
    <tbody>${rowsHtml}</tbody>
  </table>`;
}

function renderBlockRowBlock(block) {
  const blockVal = Math.max(0, block.blockValue || 0);
  const parryBonus = Math.max(0, block.parryBonusBlock || 0);
  const hasParry = block.canParry && parryBonus > 0;
  const parryTotal = hasParry ? Math.max(blockVal, block.parryTotalBlock || (blockVal + parryBonus)) : blockVal;
  const fillPct = computeBarPct(parryTotal, BAR_HALF_BLOCK);
  const isWood = state.style === 'wood-bronze';

  const blockUri = isWood ? resolvePaintedBarUri('block') : null;
  const parryUri = isWood ? resolvePaintedBarUri('parry') : null;
  const slateBg = blockUri
    ? `url('${blockUri}') left center / auto 100% no-repeat`
    : (isWood ? 'linear-gradient(180deg, #5F6871 0%, #373D43 100%)' : '#D8D8D8');
  const goldBg = parryUri
    ? `url('${parryUri}') left center / auto 100% no-repeat`
    : (isWood ? 'linear-gradient(180deg, #C79A43 0%, #8A6422 100%)' : '#EAEAEA');

  const blockSeg = `<div class=""atk-trough-seg"" style=""flex:${Math.max(1, blockVal)} 1 0%;background:${slateBg}"" title=""Block: ${esc(blockVal)}""></div>`;
  const parrySeg = hasParry
    ? `<div class=""atk-trough-seg"" style=""flex:${Math.max(1, parryBonus)} 1 0%;background:${goldBg}"" title=""Parry Total: ${esc(parryTotal)}""></div>`
    : '';

  const readoutHtml = hasParry
    ? `<span class=""blk-readout-block"">${esc(blockVal)}</span><span class=""blk-readout-sep"">|</span><span class=""blk-readout-parry"">${esc(parryTotal)}</span>`
    : `<span class=""blk-readout-block"">${esc(blockVal)}</span>`;

  return `<div class=""blk-compact-row"">
    <span class=""blk-shield-icon"" title=""${esc(block.label || 'Block')}"">${renderIcon('block', '#FAF2E1')}</span>
    <div class=""blk-compact-bar-wrap"">
      <div class=""atk-trough-outer"">
        <div class=""atk-trough-fill"" style=""width:${fillPct}%"">${blockSeg}${parrySeg}</div>
      </div>
    </div>
    <div class=""blk-compact-readout"" title=""${hasParry ? 'Block | Parry Total' : 'Block'}"">${readoutHtml}</div>
  </div>`;
}

function renderTagRowHtml(block, extraClass) {
  const tags = (block.tags || []).map(t =>
    `<span class=""tt-tag"" style=""color:${TONE_COLORS[t.tone] || TONE_COLORS.Neutral}"">${renderIcon(t.iconId)}${esc(t.label)}</span>`
  ).join('');
  return `<div class=""tt-tags${extraClass ? ' ' + extraClass : ''}"">${tags}</div>`;
}

function renderFoodSummaryHtml(metrics) {
  const barEntries = [];
  let hpRegen = null;
  const specials = [];
  let duration = null;

  for (const m of metrics) {
    const key = (m.iconId || '').toLowerCase();
    if (key === 'health' || key === 'stamina' || key === 'eitr') {
      const num = parseFloat(String(m.value || '0'));
      if (!isNaN(num) && num > 0) {
        barEntries.push({ m, num, key });
        continue;
      }
    }
    if (key === 'hp_regen') hpRegen = m;
    else if (key === 'duration') duration = m;
    else specials.push(m);
  }

  if (barEntries.length === 0) return null;

  const sum = barEntries.reduce((acc, e) => acc + e.num, 0);
  const barPct = computeBarPct(sum, BAR_HALF_FOOD);

  const FOOD_COLORS = {
    health: ['#C84B4B', '#752222'],
    stamina: ['#E0AD4C', '#8A611C'],
    eitr: ['#9B65CF', '#532D78']
  };

  const troughSegsHtml = barEntries.map(e => {
    const pal = FOOD_COLORS[e.key] || ['#A0AAB8', '#525A66'];
    const barUri = state.style === 'wood-bronze' ? resolvePaintedBarUri(e.key) : null;
    const bg = barUri
      ? `url('${barUri}') left center / auto 100% no-repeat`
      : (state.style === 'wood-bronze' ? `linear-gradient(180deg, ${pal[0]} 0%, ${pal[1]} 100%)` : pal[0]);
    return `<div class=""atk-trough-seg"" style=""flex:${e.num} 1 0%;background:${bg}"" title=""${esc(e.m.label)}: ${esc(e.m.value)}""></div>`;
  }).join('');

  const railModeCls = barEntries.length >= 3 ? ' med-3' : '';
  const medChipsHtml = barEntries.map(e => {
    const pal = FOOD_COLORS[e.key] || ['#D4A35A', '#5E421B'];
    const rimCol = pal[0];
    const glowCol = `${pal[0]}66`;
    const deepCol = `${pal[1]}CC`;
    return `<span class=""atk-medallion-item"" title=""${esc(e.m.label)}"">
      <span class=""atk-med-socket"" style=""--med-rim:${rimCol};--med-glow:${glowCol};--med-deep:${deepCol}"">${renderIcon(e.m.iconId, '#FAF2E1')}</span>
      <span class=""atk-med-val"">${esc(e.m.value)}</span>
    </span>`;
  }).join('');

  const midParts = [];
  if (hpRegen) {
    midParts.push(`<span class=""atk-pill"" title=""${esc(hpRegen.label)}"">${renderIcon(hpRegen.iconId, '#FAF2E1')}<span>${esc(hpRegen.value)}</span></span>`);
  }
  for (const sp of specials) {
    const spText = sp.label ? `${sp.value} ${sp.label}` : sp.value;
    midParts.push(`<span class=""atk-pill"" style=""color:#F6DE99 !important"" title=""${esc(sp.label)}"">${renderIcon(sp.iconId, '#F6DE99')}<span>${esc(spText)}</span></span>`);
  }
  const midRowHtml = midParts.length > 0 ? `<div class=""food-mid-row"">${midParts.join('')}</div>` : '';

  const durRowHtml = duration
    ? `<div class=""food-dur-row""><span class=""atk-pill"" title=""${esc(duration.label)}"">${renderIcon(duration.iconId, '#FAF2E1')}<span>${esc(duration.value)}</span></span></div>`
    : '';

  return `<div class=""food-summary"">
    <div class=""atk-trough-wrap"">
      <div class=""atk-trough-outer"">
        <div class=""atk-trough-fill"" style=""width:${barPct}%"">${troughSegsHtml}</div>
      </div>
      <div class=""atk-medallion-rail${railModeCls}"">${medChipsHtml}</div>
    </div>
    ${midRowHtml}
    ${durRowHtml}
  </div>`;
}

function renderBlock(block, isExt, compassMaxMeters) {
  switch (block.kind) {
    case 'TagRow':
      return renderTagRowHtml(block);
    case 'AttackRow':
      return renderAttackRow(block, compassMaxMeters);
    case 'BlockRow':
      return renderBlockRowBlock(block);
    case 'MetricGrid': {
      const metrics = [...(block.metrics || [])].sort((a, b) => (a.order || 0) - (b.order || 0));
      if (state.style === 'wood-bronze' && block.id === 'core_stats') {
        const foodHtml = renderFoodSummaryHtml(metrics);
        if (foodHtml) return foodHtml;
      }
      const cols = Math.max(1, block.columns || 2);
      const titleHtml = block.title ? `<div class=""tt-section-title"">${esc(block.title)}</div>` : '';
      const cells = metrics.map(m => {
        const meterHtml = m.meter01 != null
          ? `<div class=""tt-meter-track""><div class=""tt-meter-fill"" style=""width:${Math.round(m.meter01 * 100)}%;background-color:${TONE_COLORS[m.tone] || TONE_COLORS.Accent}""></div></div>`
          : '';
        const subHtml = m.subText ? `<div class=""tt-metric-sub"">${esc(m.subText)}</div>` : '';
        const inlineBadgeHtml = m.inlineBadge
          ? `<span class=""tt-inline-badge"">${renderIcon(m.inlineBadgeIconId, TONE_COLORS.Positive)}${esc(m.inlineBadge)}</span>`
          : '';
        return `<div class=""tt-metric"">
          <div class=""tt-metric-top"">
            <span class=""tt-metric-label"">${renderIcon(m.iconId, TONE_COLORS[m.tone])}${esc(m.label)}</span>
            <span class=""tt-metric-value"" style=""color:${TONE_COLORS[m.tone] || TONE_COLORS.Neutral}"">${esc(m.value)}</span>
          </div>
          ${inlineBadgeHtml}
          ${subHtml}
          ${meterHtml}
        </div>`;
      }).join('');
      return `<div>${titleHtml}<div class=""tt-grid"" style=""grid-template-columns:repeat(${cols}, 1fr)"">${cells}</div></div>`;
    }
    case 'GroupCard': {
      const children = (block.children || [])
        .filter(c => isBlockVisible(c, isExt))
        .sort((a, b) => (a.order || 0) - (b.order || 0))
        .map(c => renderBlock(c, isExt))
        .join('');
      const badgeHtml = block.badge ? `<span class=""tt-card-badge"">${esc(block.badge)}</span>` : '';
      return `<div class=""tt-card"">
        <div class=""tt-card-head"">
          <span class=""tt-card-title"" style=""color:${TONE_COLORS[block.tone] || TONE_COLORS.Accent};display:inline-flex;align-items:center;gap:5px;"">${renderIcon(block.iconId)}${esc(block.title)}</span>
          ${badgeHtml}
        </div>
        ${children}
      </div>`;
    }
    case 'Matrix': {
      const titleHtml = block.title ? `<div class=""tt-section-title"">${esc(block.title)}</div>` : '';
      const ths = (block.columns || []).map(c =>
        `<th title=""${esc(c.label)}"">${c.iconId ? renderIcon(c.iconId) : esc(c.label)}</th>`
      ).join('');
      const trs = (block.rows || []).map(r => {
        const tds = (r.cells || []).map(cell => `<td>${esc(cell)}</td>`).join('');
        return `<tr><td><span class=""atk-badge"">${esc(r.badge || r.rowLabel)}</span></td>${tds}</tr>`;
      }).join('');
      return `<div>${titleHtml}<table class=""atk-matrix""><thead><tr><th></th>${ths}</tr></thead><tbody>${trs}</tbody></table></div>`;
    }
    case 'Callout': {
      const isWood = state.style === 'wood-bronze';
      const toneColor = block.tone === 'Positive' ? '#90D898'
        : (block.tone === 'Danger' ? '#E89B86'
        : (block.tone === 'Magic' ? '#B8A2F5'
        : (isWood ? '#F6DE99' : (TONE_COLORS[block.tone] || TONE_COLORS.Accent))));
      const borderStyle = ` style=""border-left-color:${toneColor}""`;
      return `<div class=""tt-callout""${borderStyle}>
        <div class=""tt-callout-head"">
          <span class=""tt-callout-title"" style=""color:${toneColor};display:inline-flex;align-items:center;gap:6px;"">${renderIcon(block.iconId)}${esc(block.title)}</span>
        </div>
        <div class=""tt-callout-body"">${esc(block.body)}</div>
      </div>`;
    }
    case 'Text': {
      const style = `color:${TONE_COLORS[block.tone] || TONE_COLORS.Neutral};${block.italic ? 'font-style:italic;' : ''}line-height:1.35;`;
      return `<div class=""tt-text-block"" style=""${style}"">${esc(block.text)}</div>`;
    }
    case 'Divider':
      return `<div class=""tt-divider""></div>`;
    default:
      return '';
  }
}

function renderBlocks(blocks, isExt, compassMaxMeters) {
  const visible = (blocks || [])
    .filter(b => isBlockVisible(b, isExt))
    .sort((a, b) => (a.order || 0) - (b.order || 0));

  if (state.attackView === 'matrix') {
    const out = [];
    for (let i = 0; i < visible.length; i++) {
      const b = visible[i];
      if (b.kind === 'AttackRow') {
        const group = [b];
        while (i + 1 < visible.length && visible[i + 1].kind === 'AttackRow') {
          group.push(visible[++i]);
        }
        out.push(renderAttackMatrix(group));
      } else {
        out.push(renderBlock(b, isExt, compassMaxMeters));
      }
    }
    return out.join('');
  }

  return visible.map(b => renderBlock(b, isExt, compassMaxMeters)).join('');
}

function matchesGenealogyFilter(item) {
  if (state.treeFilter === 'legacy') {
    if (!item.isLegacy) return false;
  } else {
    if (item.isLegacy) return false;
  }
  if (state.treeFilter === 'explicit' && item.resolutionSource !== 'explicit') return false;
  if (state.treeFilter === 'heuristic' && item.resolutionSource !== 'heuristic') return false;
  if (state.treeFilter === 'anomalies' && (!item.anomalies || item.anomalies.length === 0)) return false;
  if (state.treeQuery) {
    const q = state.treeQuery.toLowerCase();
    const hay = `${item.displayName} ${item.prefabId} ${item.familyName} ${item.familyId} ${item.archetypeClass}`.toLowerCase();
    if (!hay.includes(q)) return false;
  }
  return true;
}

function renderGenealogyTree() {
  const gen = PREVIEW_DATA.genealogy;
  const container = document.getElementById('genealogyTree');
  if (!gen || !container) return;

  const forceExpand = state.treeQuery.length > 0 || state.treeFilter === 'anomalies';
  let matchedTotal = 0;

  function buildNodeHtml(node) {
    const matchingItems = (node.itemIndices || []).filter(idx => matchesGenealogyFilter(gen.items[idx]));
    const childResults = (node.children || []).map(buildNodeHtml).filter(r => r.count > 0);
    const totalCount = matchingItems.length + childResults.reduce((s, r) => s + r.count, 0);
    if (totalCount === 0) return { count: 0, html: '' };

    const isCollapsed = !forceExpand && state.collapsedNodes.has(node.id);
    const caret = isCollapsed ? '▸' : '▾';
    const kindCls = node.kind === 'abstract' ? 'g-kind-abstract' : (node.kind === 'archetype' ? 'g-kind-archetype' : 'g-kind-family');
    const kindTxt = node.kind === 'abstract' ? 'abstract' : (node.kind === 'archetype' ? 'class' : 'family');

    let innerHtml = '';
    if (!isCollapsed) {
      const childHtml = childResults.map(r => r.html).join('');
      const itemsHtml = matchingItems.map(idx => {
        const it = gen.items[idx];
        const activeCls = idx === state.genealogyIndex ? ' active' : '';
        const srcDot = it.resolutionSource === 'explicit'
          ? '<span class=""g-dot g-dot-exp"" title=""Explicitly bound in VanillaEquipmentCatalog"">E</span>'
          : '<span class=""g-dot g-dot-heu"" title=""Resolved via EquipmentRegistry heuristic"">H</span>';
        const warnDot = (it.anomalies && it.anomalies.length > 0)
          ? `<span class=""g-dot g-dot-warn"" title=""${esc(it.anomalies.join('; '))}"">!</span>`
          : '';
        return `<button type=""button"" class=""g-item-row${activeCls}"" data-gitem=""${idx}"">
          ${srcDot}${warnDot}
          <span class=""g-item-name"">${esc(it.displayName)}</span>
          <span class=""g-item-prefab"">${esc(it.prefabId)}</span>
        </button>`;
      }).join('');
      innerHtml = `<div class=""g-children"">${childHtml}${itemsHtml}</div>`;
    }

    return {
      count: totalCount,
      html: `<div class=""g-node"">
        <div class=""g-node-row"" data-gnode=""${esc(node.id)}"">
          <span class=""g-caret"">${caret}</span>
          <span class=""g-kind-badge ${kindCls}"">${kindTxt}</span>
          <span class=""g-node-label"">${esc(node.label)}</span>
          <span class=""g-count"">${totalCount}</span>
        </div>
        ${innerHtml}
      </div>`
    };
  }

  const rootRes = buildNodeHtml(gen.root);
  matchedTotal = rootRes.count;
  container.innerHTML = rootRes.html || '<div style=""padding:12px;color:#9A8B74;font-size:12px;"">No items match filter.</div>';
  document.getElementById('genealogySummary').textContent = `${matchedTotal} / ${gen.totalCount} items (${gen.anomalyCount} anomalies)`;

  container.querySelectorAll('[data-gnode]').forEach(el => {
    el.addEventListener('click', () => {
      const id = el.getAttribute('data-gnode');
      if (state.collapsedNodes.has(id)) state.collapsedNodes.delete(id);
      else state.collapsedNodes.add(id);
      renderGenealogyTree();
    });
  });

  container.querySelectorAll('[data-gitem]').forEach(el => {
    el.addEventListener('click', () => {
      state.genealogyIndex = parseInt(el.getAttribute('data-gitem'), 10);
      render();
      renderGenealogyTree();
    });
  });
}

function buildTooltipCardHtml(item, doc, isExt) {
  const allVisible = (doc.blocks || [])
    .filter(b => isBlockVisible(b, isExt))
    .sort((a, b) => (a.order || 0) - (b.order || 0));
  let headerTagsBlock = null;
  const lowerBlocks = [];
  let compassMaxMeters = 4;
  for (const b of allVisible) {
    if (!headerTagsBlock && b.kind === 'TagRow' && b.id === 'tags') {
      headerTagsBlock = b;
      continue;
    }
    if (b.kind === 'AttackRow' && b.arc && b.arc.reachMeters > compassMaxMeters) {
      compassMaxMeters = Math.ceil(b.arc.reachMeters);
    }
    lowerBlocks.push(b);
  }

  const h = doc.header;
  const iconAbbr = (h.iconId || 'ITEM').split('_').map(p => p[0] || '').join('').toUpperCase().slice(0, 3);
  const headerIconHtml = item.iconDataUri
    ? `<img src=""${item.iconDataUri}"" alt=""${esc(h.title)}"" />`
    : (SPRITE_MAP[h.iconId] && PREVIEW_DATA.sprites && PREVIEW_DATA.sprites[SPRITE_MAP[h.iconId]]
        ? `<img src=""${PREVIEW_DATA.sprites[SPRITE_MAP[h.iconId]]}"" alt=""${esc(h.title)}"" style=""width:34px;height:34px;object-fit:contain;"" />`
        : (ICONS[h.iconId] ? ICONS[h.iconId] : esc(iconAbbr)));
  const flavorHtml = h.flavorText ? `<div class=""tt-flavor"">&ldquo;${esc(h.flavorText)}&rdquo;</div>` : '';

  const stackHtml = h.stack != null
    ? `<span class=""tt-stack-badge"">${h.maxStack != null ? `${h.stack} / ${h.maxStack}` : `\u00d7${h.stack}`}</span>`
    : '';
  const qualityHtml = renderQuality(h);

  let durHtml = '';
  if (h.durability01 != null) {
    const pct = Math.max(0, Math.min(100, Math.round(h.durability01 * 100)));
    const durColor = pct <= 25 ? '#D9584C' : pct <= 50 ? '#E0A045' : '#EBD399';
    durHtml = `<span class=""tt-dur-inline"" title=""Durability"">
      ${renderIcon('durability', durColor)}
      <span class=""tt-dur-bar""><span class=""tt-dur-fill"" style=""display:block;width:${pct}%;background-color:${durColor}""></span></span>
      <span>${esc(h.durabilityText || `${pct}%`)}</span>
    </span>`;
  }

  const titleColor = state.style === 'wood-bronze' ? '#F6DE99' : (TONE_COLORS[h.accent] || TONE_COLORS.Accent);
  const subtitleRowHtml = (h.subtitle || durHtml)
    ? `<div class=""tt-subtitle-row"">
        <div class=""tt-subtitle"">${esc(h.subtitle || '')}</div>
        ${durHtml}
      </div>`
    : '';
  const headerTagsHtml = headerTagsBlock ? renderTagRowHtml(headerTagsBlock) : '';

  const headerHtml = `<div class=""tt-header"">
    <div class=""tt-icon"">${headerIconHtml}</div>
    <div class=""tt-header-main"">
      <div class=""tt-title-row"">
        <span class=""tt-title"" style=""color:${titleColor}"">${esc(h.title)}</span>
        <div class=""tt-header-right"">${stackHtml}${qualityHtml}</div>
      </div>
      ${subtitleRowHtml}
      ${state.flavor === 'header' ? flavorHtml : ''}
      ${headerTagsHtml}
    </div>
  </div>`;

  const carvedDividerHtml = lowerBlocks.length > 0 ? '<div class=""tt-carved-divider""></div>' : '';
  const visibleBlocks = renderBlocks(lowerBlocks, isExt, compassMaxMeters);

  const f = doc.footer || {};
  const footerMetrics = (f.metrics || []).map(m =>
    `<span class=""tt-footer-item"" title=""${esc(m.label)}"">${renderIcon(m.iconId, TONE_COLORS[m.tone] || 'var(--subtle-text)')}<strong style=""color:${TONE_COLORS[m.tone] || TONE_COLORS.Neutral}"">${esc(m.value)}</strong></span>`
  ).join('');
  const footerHtml = `<div class=""tt-footer"">
    <div class=""tt-footer-metrics"">${footerMetrics}</div>
    ${f.hint && !isExt ? `<span class=""tt-footer-hint"">${esc(f.hint)}</span>` : ''}
  </div>`;

  return `<div class=""tt-wood-inner"">` +
    headerHtml +
    carvedDividerHtml +
    visibleBlocks +
    (state.flavor === 'footer' ? flavorHtml : '') +
    footerHtml +
    `</div>`;
}

function isUnifiedView() { return state.viewMode === 'unified'; }

function renderComparisonStage(isExt) {
  const gen = PREVIEW_DATA.genealogy;
  const stage = document.getElementById('compareStage');
  if (!gen || !stage) return;

  const cases = [
    { prefab: 'AxeStone', title: '1. Stone Axe — Low-Tier Short Bar (2 Types)' },
    { prefab: 'Battleaxe', title: '2. Battleaxe — 2H Large Ranges + Blunt Secondary' },
    { prefab: 'SwordNiedhoggNature', title: '3. Nidhögg the Primal — Extreme 93% / 7% Sliver' },
    { prefab: 'MaceSilver', title: '4. Frostner — 3 Balanced Elements (Blunt / Frost / Spirit)' },
    { prefab: 'AxeGold_FrostFire', title: '5. Frostfire Axe — 4 Elements (3-Digit Ranges + Tiny Fire)' }
  ];

  const savedStyle = state.barStyle;
  const rowsHtml = cases.map(c => {
    const item = gen.items.find(x => x.prefabId === c.prefab);
    if (!item) return '';
    const effMask = state.contribMask & (item.relevantMask || 0);
    const doc = (item.documentsByMask && (item.documentsByMask[String(effMask)] || item.documentsByMask['0'])) || item.document;

    state.barStyle = 'gauge-rail';
    const leftHtml = buildTooltipCardHtml(item, doc, isExt);

    state.barStyle = 'trough-medallions';
    const rightHtml = buildTooltipCardHtml(item, doc, isExt);

    return `<div class=""compare-row-block"">
      <div class=""compare-row-title"">${esc(c.title)}</div>
      <div class=""compare-pair"">
        <div class=""compare-col"">
          <div class=""compare-col-label"">Before: #1 Thin Gauge + Underlined Rail</div>
          <div class=""tooltip-panel style-${state.style} preset-${state.preset}"">${leftHtml}</div>
        </div>
        <div class=""compare-col"">
          <div class=""compare-col-label highlight"">Painterly Cropped Bars + 1×4 Medallions + Compact Block</div>
          <div class=""tooltip-panel style-${state.style} preset-${state.preset}"">${rightHtml}</div>
        </div>
      </div>
    </div>`;
  }).join('');
  state.barStyle = savedStyle;
  stage.innerHTML = rowsHtml;
}

function render() {
  const isCompare = state.sourceMode === 'compare' && PREVIEW_DATA.genealogy && PREVIEW_DATA.genealogy.items.length > 0;
  const isGenealogy = state.sourceMode === 'genealogy' && PREVIEW_DATA.genealogy && PREVIEW_DATA.genealogy.items.length > 0;
  document.getElementById('genealogyGroup').style.display = isGenealogy ? '' : 'none';
  document.getElementById('sampleItemsGroup').style.display = (!isGenealogy && !isCompare) ? '' : 'none';
  document.getElementById('compareStage').style.display = isCompare ? '' : 'none';
  document.getElementById('tooltipRoot').style.display = isCompare ? 'none' : '';
  document.getElementById('inspectorDrawer').style.display = isCompare ? 'none' : '';
  document.querySelectorAll('#sourceModeControls .seg-btn').forEach(el => {
    el.classList.toggle('active', el.getAttribute('data-source') === (isCompare ? 'compare' : (isGenealogy ? 'genealogy' : 'samples')));
  });

  const isUnified = state.viewMode === 'unified';
  const isExt = isUnified || state.extended || state.altHeld;

  if (isCompare) {
    document.getElementById('genealogyBreadcrumb').style.display = 'none';
    document.getElementById('metaArchetype').textContent = '5 Benchmark Weapons · Side-by-Side';
    document.getElementById('metaStyle').textContent = state.style === 'wood-bronze' ? 'Wood & Bronze' : 'Plain HTML/CSS';
    document.getElementById('metaMode').textContent = isUnified ? 'Unified Single View' : (isExt ? 'Extended [Alt]' : 'Compact');
    renderComparisonStage(isExt);
    document.querySelectorAll('#styleControls .seg-btn').forEach(el => {
      el.classList.toggle('active', el.getAttribute('data-style') === state.style);
    });
    document.querySelectorAll('#viewModeControls .seg-btn').forEach(el => {
      el.classList.toggle('active', el.getAttribute('data-viewmode') === state.viewMode);
    });
    document.getElementById('detailModeGroup').classList.toggle('seg-group-dim', isUnified);
    return;
  }

  let item, doc, archetypeName;
  const bcEl = document.getElementById('genealogyBreadcrumb');
  if (isGenealogy) {
    item = PREVIEW_DATA.genealogy.items[state.genealogyIndex];
    const effMask = state.contribMask & (item.relevantMask || 0);
    doc = (item.documentsByMask && (item.documentsByMask[String(effMask)] || item.documentsByMask['0'])) || item.document;
    archetypeName = `${item.archetypeClass} · ${item.familyName}`;
    const crumbs = (item.inheritanceChain || []).map((c, idx, arr) =>
      `<span class=""gb-crumb${idx === arr.length - 1 ? ' leaf' : ''}"">${esc(c)}</span>`
    ).join('<span class=""gb-sep"">›</span>');
    const anomHtml = (item.anomalies && item.anomalies.length > 0)
      ? `<div class=""gb-anomalies"">⚠ ${item.anomalies.map(esc).join(' · ')}</div>`
      : '';
    bcEl.innerHTML = `<div class=""gb-chain"">${crumbs}</div>
      <div class=""gb-meta"">
        <span>Prefab: <strong>${esc(item.prefabId)}</strong></span>
        <span>Source: <strong>${item.resolutionSource === 'explicit' ? 'Explicit Catalog' : 'Heuristic'}</strong></span>
        <span>ItemType: <strong>${esc(item.rawItemType)}</strong></span>
        <span>Skill: <strong>${esc(item.rawSkillType)}</strong></span>
      </div>${anomHtml}`;
    bcEl.style.display = '';
  } else {
    item = PREVIEW_DATA.items[state.itemIndex];
    doc = item.documentsByMask[String(state.contribMask)];
    archetypeName = item.archetypeName;
    bcEl.style.display = 'none';
  }

  document.getElementById('metaArchetype').textContent = archetypeName;
  document.getElementById('metaStyle').textContent = state.style === 'wood-bronze' ? 'Wood & Bronze' : 'Plain HTML/CSS';
  document.getElementById('metaMode').textContent = isUnified ? 'Unified Single View' : (isExt ? 'Extended [Alt]' : 'Compact');

  const root = document.getElementById('tooltipRoot');
  root.className = `tooltip-panel style-${state.style} preset-${state.preset}`;
  root.innerHTML = buildTooltipCardHtml(item, doc, isExt);

  // Auto-shrink long titles to fit cleanly on one line (never truncate with ellipsis — mirrors Unity TMP enableAutoSizing)
  const titleEl = root.querySelector('.tt-title');
  if (titleEl) {
    titleEl.style.fontSize = '';
    let sz = parseFloat(getComputedStyle(titleEl).fontSize) || 25;
    while (titleEl.scrollWidth > titleEl.clientWidth + 1 && sz > 13.5) {
      sz -= 0.5;
      titleEl.style.fontSize = sz + 'px';
    }
  }

  document.getElementById('inspectorJson').textContent = JSON.stringify(doc, null, 2);

  document.querySelectorAll('#itemList .item-btn').forEach((el, idx) => {
    el.classList.toggle('active', idx === state.itemIndex);
  });
  document.querySelectorAll('#styleControls .seg-btn').forEach(el => {
    el.classList.toggle('active', el.getAttribute('data-style') === state.style);
  });
  document.querySelectorAll('#viewModeControls .seg-btn').forEach(el => {
    el.classList.toggle('active', el.getAttribute('data-viewmode') === state.viewMode);
  });
  document.getElementById('detailModeGroup').classList.toggle('seg-group-dim', isUnified);
  document.querySelectorAll('#modeControls .seg-btn').forEach(el => {
    const mode = el.getAttribute('data-mode');
    el.classList.toggle('active', (mode === 'extended') === isExt);
  });
}

function initControls() {
  document.querySelectorAll('#sourceModeControls .seg-btn').forEach(btn => {
    btn.addEventListener('click', () => {
      state.sourceMode = btn.getAttribute('data-source');
      render();
      if (state.sourceMode === 'genealogy') renderGenealogyTree();
    });
  });

  const gSearch = document.getElementById('genealogySearch');
  if (gSearch) {
    gSearch.addEventListener('input', (e) => {
      state.treeQuery = e.target.value.trim();
      renderGenealogyTree();
    });
  }

  document.querySelectorAll('#genealogyFilters .g-filter-btn').forEach(btn => {
    btn.addEventListener('click', () => {
      document.querySelectorAll('#genealogyFilters .g-filter-btn').forEach(b => b.classList.remove('active'));
      btn.classList.add('active');
      state.treeFilter = btn.getAttribute('data-gfilter');
      renderGenealogyTree();
    });
  });

  const btnExp = document.getElementById('btnExpandAll');
  if (btnExp) {
    btnExp.addEventListener('click', () => {
      state.collapsedNodes.clear();
      renderGenealogyTree();
    });
  }

  const btnCol = document.getElementById('btnCollapseAll');
  if (btnCol && PREVIEW_DATA.genealogy) {
    btnCol.addEventListener('click', () => {
      (function collapseAll(node) {
        if (node.kind === 'family' || node.kind === 'archetype') state.collapsedNodes.add(node.id);
        (node.children || []).forEach(collapseAll);
      })(PREVIEW_DATA.genealogy.root);
      renderGenealogyTree();
    });
  }

  const itemList = document.getElementById('itemList');
  PREVIEW_DATA.items.forEach((item, idx) => {
    const btn = document.createElement('button');
    btn.className = 'item-btn';
    btn.innerHTML = `<span>${esc(item.displayName)}</span><small>${esc(item.category)}</small>`;
    btn.addEventListener('click', () => { state.itemIndex = idx; render(); });
    itemList.appendChild(btn);
  });

  document.querySelectorAll('#styleControls .seg-btn').forEach(btn => {
    btn.addEventListener('click', () => {
      state.style = btn.getAttribute('data-style');
      render();
    });
  });

  document.querySelectorAll('#viewModeControls .seg-btn').forEach(btn => {
    btn.addEventListener('click', () => {
      state.viewMode = btn.getAttribute('data-viewmode');
      render();
    });
  });

  document.querySelectorAll('#presetControls .seg-btn').forEach(btn => {
    btn.addEventListener('click', () => {
      document.querySelectorAll('#presetControls .seg-btn').forEach(b => b.classList.remove('active'));
      btn.classList.add('active');
      state.preset = btn.getAttribute('data-preset');
      render();
    });
  });

  document.querySelectorAll('#modeControls .seg-btn').forEach(btn => {
    btn.addEventListener('click', () => {
      state.viewMode = 'split';
      state.extended = btn.getAttribute('data-mode') === 'extended';
      render();
    });
  });

  document.querySelectorAll('#attackViewControls .seg-btn').forEach(btn => {
    btn.addEventListener('click', () => {
      document.querySelectorAll('#attackViewControls .seg-btn').forEach(b => b.classList.remove('active'));
      btn.classList.add('active');
      state.attackView = btn.getAttribute('data-attack');
      render();
    });
  });

  document.querySelectorAll('#barStyleControls .seg-btn').forEach(btn => {
    btn.addEventListener('click', () => {
      document.querySelectorAll('#barStyleControls .seg-btn').forEach(b => b.classList.remove('active'));
      btn.classList.add('active');
      state.barStyle = btn.getAttribute('data-barstyle');
      render();
    });
  });

  document.querySelectorAll('#flavorControls .seg-btn').forEach(btn => {
    btn.addEventListener('click', () => {
      document.querySelectorAll('#flavorControls .seg-btn').forEach(b => b.classList.remove('active'));
      btn.classList.add('active');
      state.flavor = btn.getAttribute('data-flavor');
      render();
    });
  });

  const contribList = document.getElementById('contribList');
  PREVIEW_DATA.contributors.forEach(c => {
    const label = document.createElement('label');
    label.className = 'check-item';
    label.innerHTML = `<input type=""checkbox"" checked /> <span>${esc(c.name)}</span>`;
    label.querySelector('input').addEventListener('change', (e) => {
      if (e.target.checked) state.contribMask |= c.bit;
      else state.contribMask &= ~c.bit;
      render();
    });
    contribList.appendChild(label);
  });

  document.getElementById('inspectorToggle').addEventListener('click', () => {
    const drawer = document.getElementById('inspectorDrawer');
    drawer.classList.toggle('open');
    document.getElementById('inspectorArrow').textContent = drawer.classList.contains('open') ? 'Hide ▲' : 'Show ▼';
  });

  window.addEventListener('keydown', (e) => {
    if (e.key === 'Alt' && !state.altHeld) {
      e.preventDefault();
      state.altHeld = true;
      render();
    }
  });
  window.addEventListener('keyup', (e) => {
    if (e.key === 'Alt' && state.altHeld) {
      state.altHeld = false;
      render();
    }
  });
  window.addEventListener('blur', () => {
    if (state.altHeld) { state.altHeld = false; render(); }
  });
}

initControls();
if (PREVIEW_DATA.genealogy) renderGenealogyTree();
render();
</script>
</body>
</html>");
            return sb.ToString();
        }
    }

    internal sealed class TooltipBlockJsonConverter : JsonConverter<TooltipBlock>
    {
        public override TooltipBlock? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            throw new NotSupportedException("Deserialization is not used by TooltipPreviewer.");

        public override void Write(Utf8JsonWriter writer, TooltipBlock value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteString("kind", value switch
            {
                TagRowBlock => "TagRow",
                MetricGridBlock => "MetricGrid",
                AttackRowBlock => "AttackRow",
                BlockRowBlock => "BlockRow",
                GroupCardBlock => "GroupCard",
                CalloutBlock => "Callout",
                MatrixBlock => "Matrix",
                TextBlock => "Text",
                DividerBlock => "Divider",
                _ => value.GetType().Name
            });

            if (value.Id != null) writer.WriteString("id", value.Id);
            writer.WriteString("visibility", value.Visibility.ToString());
            writer.WriteNumber("order", value.Order);

            switch (value)
            {
                case TagRowBlock tagRow:
                    writer.WritePropertyName("tags");
                    JsonSerializer.Serialize(writer, tagRow.Tags, options);
                    break;
                case MetricGridBlock grid:
                    if (grid.Title != null) writer.WriteString("title", grid.Title);
                    writer.WriteNumber("columns", grid.Columns);
                    writer.WritePropertyName("metrics");
                    JsonSerializer.Serialize(writer, grid.GetOrderedMetrics(), options);
                    break;
                case AttackRowBlock atk:
                    writer.WriteString("title", atk.Title);
                    if (!string.IsNullOrEmpty(atk.LeftIconId))
                    {
                        writer.WriteString("leftIconId", atk.LeftIconId);
                    }
                    if (!string.IsNullOrEmpty(atk.SpellDescription))
                    {
                        writer.WriteString("spellDescription", atk.SpellDescription);
                    }
                    if (atk.Arc != null)
                    {
                        writer.WritePropertyName("arc");
                        writer.WriteStartObject();
                        writer.WriteNumber("angleDegrees", atk.Arc.AngleDegrees);
                        writer.WriteNumber("reachMeters", atk.Arc.ReachMeters);
                        writer.WriteString("label", atk.Arc.GetDisplayLabel());
                        writer.WriteEndObject();
                    }
                    writer.WritePropertyName("segments");
                    JsonSerializer.Serialize(writer, atk.Segments, options);
                    if (atk.ReferenceScale.HasValue)
                    {
                        writer.WriteNumber("referenceScale", atk.ReferenceScale.Value);
                    }
                    writer.WritePropertyName("pills");
                    JsonSerializer.Serialize(writer, atk.Pills, options);
                    writer.WritePropertyName("specialTraits");
                    JsonSerializer.Serialize(writer, atk.SpecialTraits, options);
                    writer.WritePropertyName("effects");
                    JsonSerializer.Serialize(writer, atk.Effects, options);
                    break;
                case BlockRowBlock blk:
                    writer.WriteString("label", blk.Label);
                    writer.WriteNumber("blockValue", blk.BlockValue);
                    if (blk.ParryText != null) writer.WriteString("parryText", blk.ParryText);
                    writer.WriteBoolean("canParry", blk.CanParry);
                    writer.WriteNumber("parryMultiplier", blk.ParryMultiplier);
                    writer.WriteNumber("parryBonusBlock", blk.ParryBonusBlock);
                    writer.WriteNumber("parryTotalBlock", blk.ParryTotalBlock);
                    break;
                case GroupCardBlock card:
                    writer.WriteString("title", card.Title);
                    if (card.Badge != null) writer.WriteString("badge", card.Badge);
                    writer.WriteString("tone", card.Tone.ToString());
                    if (card.IconId != null) writer.WriteString("iconId", card.IconId);
                    if (card.VisualType != null) writer.WriteString("visualType", card.VisualType);
                    if (card.VisualHints != null)
                    {
                        writer.WritePropertyName("visualHints");
                        JsonSerializer.Serialize(writer, card.VisualHints, options);
                    }
                    writer.WritePropertyName("children");
                    JsonSerializer.Serialize(writer, card.Children, options);
                    break;
                case CalloutBlock callout:
                    writer.WriteString("title", callout.Title);
                    writer.WriteString("body", callout.Body);
                    if (callout.Tag != null) writer.WriteString("tag", callout.Tag);
                    writer.WriteString("tone", callout.Tone.ToString());
                    if (callout.IconId != null) writer.WriteString("iconId", callout.IconId);
                    break;
                case MatrixBlock matrix:
                    if (matrix.Title != null) writer.WriteString("title", matrix.Title);
                    writer.WritePropertyName("columns");
                    JsonSerializer.Serialize(writer, matrix.Columns, options);
                    writer.WritePropertyName("rows");
                    JsonSerializer.Serialize(writer, matrix.Rows, options);
                    break;
                case TextBlock text:
                    writer.WriteString("text", text.Text);
                    writer.WriteString("tone", text.Tone.ToString());
                    writer.WriteBoolean("italic", text.Italic);
                    break;
            }

            writer.WriteEndObject();
        }
    }
}
