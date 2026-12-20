using System;

namespace VikingLib.UI.Tooltip.Model
{
    /// <summary>
    /// Single source of truth for tooltip layout dimensions and font sizes shared between
    /// <c>UnityTooltipRenderer</c> and <c>HtmlPreviewGenerator</c>.
    /// </summary>
    public static class TooltipLayoutMetrics
    {
        public const int PanelWidth = 516;
        // Measured scale of 516x768 portrait hollow frame (borders L=94, R=94, T=108, B=154)
        public const int FrameBorderTop = 74;
        public const int FrameBorderSide = 66;
        public const int FrameBorderBottom = 88;
        public const int PanelCornerBorder = 74;

        public const int PanelPaddingH = 38;
        public const int PanelPaddingTop = 34;
        public const int PanelPaddingBottom = 10;
        public const int FooterRailHeight = 76;
        public const int FooterBodyGap = 0;

        public const int SectionGap = 12;
        public const int AttackRowGap = 14;

        public const int LeftColWidth = 98;
        public const int ArcDiscSize = 64;
        public const float DefaultCompassMaxMeters = 4f;

        public const int HeroIconSize = 96;
        public const int StarIconSize = 26;
        public const int DurabilityIconSize = 30;
        public const int DurabilityBarWidth = 76;
        public const int DurabilityBarHeight = 12;

        public const int CarvedDividerHeight = 40;
        public const int TagIconSize = 24;
        public const int StatIconSize = 34;
        public const int BarHeight = 44;
        public const int BarFramePad = 4;
        public const int BarIconSize = 28;
        public const float BarMinFillFraction = 0f;
        public const float BarHalfScaleDamage = 90f;
        public const float BarHalfScaleBlock = 70f;
        public const float BarHalfScaleFood = 60f;
        public const int BlockShieldIconSize = 56;
        public const int FooterIconSize = 28;

        /// <summary>
        /// Computes hyperbolic saturation bar fill fraction <c>x / (x + c)</c>,
        /// strictly increasing in <paramref name="x"/> and bounded in [0, 1] with no artificial minimum width.
        /// </summary>
        public static float ComputeBarFillFraction(float x, float halfScaleC)
        {
            if (x <= 0f) return 0f;
            float raw = x / (x + Math.Max(1f, halfScaleC));
            if (raw < 0f) return 0f;
            if (raw > 1f) return 1f;
            return raw;
        }

        public const int TitleFontSize = 25;
        public const int SubtitleFontSize = 14;
        public const int FlavorFontSize = 13;
        public const int SectionTitleFontSize = 16;
        public const int BarFontSize = 19;
        public const int StatFontSize = 19;
        public const int SpecialTraitFontSize = 14;
        public const int BodyFontSize = 14;
        public const int FooterFontSize = 20;
        public const float ArcLabelFontSize = 12f;
    }
}
