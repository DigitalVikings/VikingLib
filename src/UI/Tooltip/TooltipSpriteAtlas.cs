#nullable enable
using System;
using System.Collections.Concurrent;
using System.Reflection;
using UnityEngine;
using VikingLib.UI.Hub.Rendering;

namespace VikingLib.UI.Tooltip
{
    /// <summary>
    /// Lazy-loading sprite cache for the Wood &amp; Bronze tooltip system.
    /// Wraps all 17 tooltip-specific embedded PNGs plus existing <c>elem_*.png</c> icons
    /// via <see cref="AssetLoader"/>, and reuses <see cref="HubSpriteAtlas"/> 9-slice panels.
    /// </summary>
    public static class TooltipSpriteAtlas
    {
        private static readonly ConcurrentDictionary<string, Sprite?> _cache = new(StringComparer.OrdinalIgnoreCase);
        private static readonly Vector4 PanelWoodBorder = new(112f, 112f, 112f, 112f);
        // Asymmetric portrait hollow frame borders (Left, Bottom, Right, Top) on 516x768 sprite
        private static readonly Vector4 FrameHollowBorder = new(94f, 154f, 94f, 108f);
        private static readonly Vector4 RockButtonBorder = new(16f, 12f, 16f, 12f);
        private static readonly Vector4 BarFillWhiteBorder = new(6f, 6f, 6f, 6f);
        private static readonly Vector4 BarFrameBorder = new(16f, 16f, 16f, 16f);
        private static readonly Vector4 IconSocketBorder = new(44f, 44f, 44f, 44f);

        private static Assembly ResourceAssembly => typeof(TooltipSpriteAtlas).Assembly;

        // 15 Stat / Tag Icons (64x64)
        public static Sprite? StatDurabilityAnvil => GetIconAsset("stat_durability_anvil");
        public static Sprite? StatBackstabKnife => GetIconAsset("stat_backstab_knife");
        public static Sprite? StatCleave => GetIconAsset("stat_cleave");
        public static Sprite? StatStamina => GetIconAsset("stat_stamina");
        public static Sprite? StatStagger => GetIconAsset("stat_stagger");
        public static Sprite? StatBlockShield => GetIconAsset("stat_block_shield");
        public static Sprite? StatArmor => GetIconAsset("stat_armor");
        public static Sprite? StatHealth => GetIconAsset("stat_health");
        public static Sprite? StatHpRegen => GetIconAsset("stat_hp_regen");
        public static Sprite? StatInsulation => GetIconAsset("stat_insulation");
        public static Sprite? StatEitr => GetIconAsset("stat_eitr");
        public static Sprite? StatRanged => GetIconAsset("stat_ranged");
        public static Sprite? StatParry => GetIconAsset("stat_parry");
        public static Sprite? StatWeight => GetIconAsset("stat_weight");
        public static Sprite? StatCrafter => GetIconAsset("stat_crafter");
        public static Sprite? StatSpeed => GetIconAsset("stat_speed");
        public static Sprite? StatNutrition => GetIconAsset("stat_nutrition");
        public static Sprite? StatDuration => GetIconAsset("stat_duration");
        public static Sprite? StatNoTeleport => GetIconAsset("stat_no_teleport");
        public static Sprite? StatConsumable => GetIconAsset("stat_consumable");
        public static Sprite? StatStar => GetIconAsset("stat_star");

        // Tooltip UI Sprites
        public static Sprite? PanelWood => GetUiAsset("tooltip_panel_wood", PanelWoodBorder, pixelsPerUnit: 100f);
        public static Sprite? FrameHollow => GetUiAsset("tooltip_frame_hollow", FrameHollowBorder, pixelsPerUnit: 100f);
        public static Sprite? CraftingFrameHollow => GetUiAsset("crafting_frame_hollow", null, pixelsPerUnit: 100f);
        public static Sprite? WoodSlab => GetUiAsset("tooltip_wood_slab", null, pixelsPerUnit: 100f);
        public static Sprite? IconSocket => GetUiAsset("tooltip_icon_socket", IconSocketBorder, pixelsPerUnit: 100f);
        public static Sprite? BarFrame => GetUiAsset("tooltip_bar_frame", BarFrameBorder, pixelsPerUnit: 100f);
        public static Sprite? DividerCarved => GetUiAsset("tooltip_divider_carved", null);
        public static Sprite? DividerKnotwork => GetUiAsset("tooltip_divider_knotwork", null);
        public static Sprite? TooltipRockButton => GetUiAsset("tooltip_rock_button", RockButtonBorder);
        public static Sprite? RockButton => TooltipRockButton;
        public static Sprite? ArcCircle => GetUiAsset("tooltip_arc_circle", null);
        public static Sprite? ArcGlow => GetUiAsset("tooltip_arc_glow", null);
        public static Sprite? ArcRing => GetUiAsset("tooltip_arc_ring", null);
        public static Sprite? BarFillWhite => GetUiAsset("tooltip_bar_fill_white", BarFillWhiteBorder);

        // Shared HubSpriteAtlas 9-slices
        public static Sprite? PanelOuter => HubSpriteAtlas.PanelOuter;
        public static Sprite? CardBg => HubSpriteAtlas.CardBg;
        public static Sprite? BadgeBg => HubSpriteAtlas.BadgeBg;
        public static Sprite? BarTrack => HubSpriteAtlas.BarTrack;
        public static Sprite? BarFill => HubSpriteAtlas.BarFill;
        public static Sprite? Divider => HubSpriteAtlas.Divider;
        public static Sprite WhitePixel
        {
            get
            {
                HubSpriteAtlas.EnsureInitialized();
                return HubSpriteAtlas.WhitePixel;
            }
        }

        /// <summary>
        /// Resolves a semantic <c>IconId</c> (e.g. <c>"stamina"</c>, <c>"damage_fire"</c>, <c>"stat_star"</c>)
        /// into a cached <see cref="Sprite"/>.
        /// </summary>
        public static Sprite? ResolveIcon(string? iconId)
        {
            if (string.IsNullOrWhiteSpace(iconId)) return null;

            string key = iconId!.Trim();
            string mapped = MapSemanticIconId(key);

            if (mapped.StartsWith("tooltip_", StringComparison.OrdinalIgnoreCase))
            {
                return mapped.ToLowerInvariant() switch
                {
                    "tooltip_panel_wood" => PanelWood,
                    "tooltip_icon_socket" => IconSocket,
                    "tooltip_bar_frame" => BarFrame,
                    "tooltip_divider_carved" => DividerCarved,
                    "tooltip_divider_knotwork" => DividerKnotwork,
                    "tooltip_rock_button" => TooltipRockButton,
                    "tooltip_bar_fill_white" => BarFillWhite,
                    "tooltip_arc_ring" => ArcRing,
                    "tooltip_arc_glow" => ArcGlow,
                    "tooltip_arc_circle" => ArcCircle,
                    _ => GetUiAsset(mapped, null)
                };
            }

            if (mapped.StartsWith("stat_", StringComparison.OrdinalIgnoreCase) ||
                mapped.StartsWith("elem_", StringComparison.OrdinalIgnoreCase))
            {
                Sprite? direct = GetIconAsset(mapped);
                if (direct != null) return direct;
            }

            return HubSpriteAtlas.GetIcon(mapped);
        }

        /// <summary>
        /// Resolves a painterly horizontal bar-fill texture (<c>assets/ui/bars/bar_*.png</c>)
        /// for a damage type or block/parry key (e.g. <c>"damage_frost"</c>, <c>"slash"</c>, <c>"block"</c>, <c>"parry"</c>).
        /// </summary>
        public static Texture2D? ResolveBarTexture(string? key)
        {
            if (string.IsNullOrWhiteSpace(key)) return null;
            string norm = key!.Trim().ToLowerInvariant();
            if (norm.StartsWith("damage_", StringComparison.Ordinal)) norm = norm.Substring(7);
            else if (norm.StartsWith("elem_", StringComparison.Ordinal)) norm = norm.Substring(5);
            else if (norm.StartsWith("bar_", StringComparison.Ordinal)) norm = norm.Substring(4);

            string fileName = $"bar_{norm}.png";
            Sprite? sp = _cache.GetOrAdd($"bar:{norm}", _ =>
                AssetLoader.LoadEmbeddedSprite(ResourceAssembly, $".assets.ui.bars.{fileName}"));
            return sp != null ? sp.texture : null;
        }

        private static string MapSemanticIconId(string key)
        {
            return key.ToLowerInvariant() switch
            {
                "durability" or "anvil" => "stat_durability_anvil",
                "backstab" or "backstab_knife" => "stat_backstab_knife",
                "cleave" => "stat_cleave",
                "stamina" => "stat_stamina",
                "stagger" => "stat_stagger",
                "block" or "shield" => "stat_block_shield",
                "armor" => "stat_armor",
                "parry" => "stat_parry",
                "weight" => "stat_weight",
                "crafter" => "stat_crafter",
                "speed" or "movement" => "stat_speed",
                "health" => "stat_health",
                "hp_regen" => "stat_hp_regen",
                "insulation" or "climate" => "stat_insulation",
                "eitr" => "stat_eitr",
                "ranged" or "projectile" => "stat_ranged",
                "bleed" => "stat_bleed",
                "knockback" => "stat_knockback",
                "attack_speed" => "stat_attack_speed",
                "bow_draw" or "archery" => "stat_bow_draw",
                "stealth" or "noise" => "stat_stealth",
                "keystone" or "passive" => "stat_keystone",
                "warmth" or "hearth" => "stat_warmth",
                "wet" or "rain" => "stat_wet",
                "wind" or "sailing" => "stat_wind",
                "portal" or "teleport" => "stat_portal",
                "blood_magic" => "stat_blood_magic",
                "carry_weight" or "pack" => "stat_carry_weight",
                "rested" or "comfort" => "stat_rested",
                "tame" or "beast" => "stat_tame",
                "nutrition" or "food" => "stat_nutrition",
                "duration" => "stat_duration",
                "no_teleport" => "stat_no_teleport",
                "consumable" => "stat_consumable",
                "star" => "stat_star",
                "panel_wood" => "tooltip_panel_wood",
                "divider_knotwork" => "tooltip_divider_knotwork",
                "rock_button" => "tooltip_rock_button",
                "arc_circle" => "tooltip_arc_circle",
                "arc_ring" => "tooltip_arc_ring",
                "bar_fill_white" => "tooltip_bar_fill_white",
                "damage_slash" or "slash" => "elem_slash",
                "damage_pierce" or "pierce" => "elem_pierce",
                "damage_blunt" or "blunt" => "elem_blunt",
                "damage_fire" or "fire" => "elem_fire",
                "damage_frost" or "frost" => "elem_frost",
                "damage_lightning" or "lightning" => "elem_lightning",
                "damage_poison" or "poison" => "elem_poison",
                "damage_spirit" or "spirit" => "elem_spirit",
                "damage_pickaxe" or "pickaxe" => "elem_pickaxe",
                "damage_physical" or "damage_chop" or "physical" or "chop" => "elem_physical",
                _ => key
            };
        }

        private static Sprite? GetIconAsset(string assetName)
        {
            return _cache.GetOrAdd($"icon:{assetName}", _ =>
            {
                string fileName = assetName.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                    ? assetName
                    : $"{assetName}.png";
                return AssetLoader.LoadEmbeddedSprite(ResourceAssembly, $".assets.icons.{fileName}");
            });
        }

        private static Sprite? GetUiAsset(string assetName, Vector4? border, float pixelsPerUnit = 100f)
        {
            return _cache.GetOrAdd($"ui:{assetName}", _ =>
            {
                string fileName = assetName.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                    ? assetName
                    : $"{assetName}.png";
                return AssetLoader.LoadEmbeddedSprite(ResourceAssembly, $".assets.ui.{fileName}", border: border, pixelsPerUnit: pixelsPerUnit);
            });
        }
    }
}
