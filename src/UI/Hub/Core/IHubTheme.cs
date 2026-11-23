#nullable enable
using System;
using System.Globalization;

namespace VikingLib.UI.Hub.Core
{
    /// <summary>
    /// Engine-agnostic RGBA color token used by <see cref="IHubTheme"/>.
    /// </summary>
    public readonly struct HubColor
    {
        public HubColor(byte r, byte g, byte b, byte a = 255)
        {
            R = r;
            G = g;
            B = b;
            A = a;
        }

        public byte R { get; }
        public byte G { get; }
        public byte B { get; }
        public byte A { get; }

        public HubColor WithAlpha(byte alpha) => new(R, G, B, alpha);

        public static HubColor FromHex(string hex)
        {
            if (string.IsNullOrWhiteSpace(hex))
                return new HubColor(0, 0, 0, 255);

            string clean = hex.Trim().TrimStart('#');
            if (clean.Length == 6 &&
                byte.TryParse(clean.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte r) &&
                byte.TryParse(clean.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte g) &&
                byte.TryParse(clean.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte b))
            {
                return new HubColor(r, g, b, 255);
            }

            if (clean.Length == 8 &&
                byte.TryParse(clean.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out r) &&
                byte.TryParse(clean.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out g) &&
                byte.TryParse(clean.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out b) &&
                byte.TryParse(clean.Substring(6, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte a))
            {
                return new HubColor(r, g, b, a);
            }

            return new HubColor(255, 0, 255, 255);
        }
    }

    /// <summary>
    /// Design token contract for VikingHub layout and rendering.
    /// </summary>
    public interface IHubTheme
    {
        string Name { get; }
        bool UseNineSliceSprites { get; }

        // Surface & semantic colors
        HubColor OuterBg { get; }
        HubColor PanelBg { get; }
        HubColor SurfaceBg { get; }
        HubColor CardBg { get; }
        HubColor SelectedCardBg { get; }
        HubColor Accent { get; }
        HubColor AccentMuted { get; }
        HubColor TextPrimary { get; }
        HubColor TextMuted { get; }
        HubColor Border { get; }
        HubColor BorderAccent { get; }
        HubColor ProgressTrack { get; }
        HubColor ProgressFill { get; }
        HubColor BadgeBg { get; }
        HubColor BadgeText { get; }
        HubColor AlertBg { get; }
        HubColor AlertText { get; }
        HubColor InputBg { get; }
        HubColor ButtonBg { get; }
        HubColor PositiveText { get; }
        HubColor NegativeText { get; }
        HubColor InfoText { get; }

        // Vital progress bar fills
        HubColor HealthBarFill { get; }
        HubColor StaminaBarFill { get; }
        HubColor EitrBarFill { get; }
        HubColor WeightBarFill { get; }

        // Typography scale
        float FontTitle { get; }
        float FontHeading { get; }
        float FontSubheading { get; }
        float FontBody { get; }
        float FontCaption { get; }

        // Spacing & layout metrics
        float OuterMargin { get; }
        float TopBarHeight { get; }
        float PanelPadding { get; }
        float CardPadding { get; }
        float Gap { get; }
        float SmallGap { get; }
        float BorderWidth { get; }
        float CornerRadius { get; }
        float RowHeight { get; }
        float ProgressBarHeight { get; }
        float BadgeHeight { get; }
        float ButtonHeight { get; }
        float FilterBarHeight { get; }
        float HeroHeaderHeight { get; }
    }

    /// <summary>
    /// Clean minimal flat/wireframe-like theme for rapid structural prototyping and headless layout verification.
    /// </summary>
    public sealed class BasicPrototypeTheme : IHubTheme
    {
        public string Name => "BasicPrototype";
        public bool UseNineSliceSprites => false;

        public HubColor OuterBg { get; } = HubColor.FromHex("#0D1117");
        public HubColor PanelBg { get; } = HubColor.FromHex("#161B22");
        public HubColor SurfaceBg { get; } = HubColor.FromHex("#1C222B");
        public HubColor CardBg { get; } = HubColor.FromHex("#212833");
        public HubColor SelectedCardBg { get; } = HubColor.FromHex("#243244");
        public HubColor Accent { get; } = HubColor.FromHex("#4DA3FF");
        public HubColor AccentMuted { get; } = HubColor.FromHex("#284B73");
        public HubColor TextPrimary { get; } = HubColor.FromHex("#F0F6FC");
        public HubColor TextMuted { get; } = HubColor.FromHex("#8B949E");
        public HubColor Border { get; } = HubColor.FromHex("#30363D");
        public HubColor BorderAccent { get; } = HubColor.FromHex("#4DA3FF");
        public HubColor ProgressTrack { get; } = HubColor.FromHex("#12171E");
        public HubColor ProgressFill { get; } = HubColor.FromHex("#4DA3FF");
        public HubColor BadgeBg { get; } = HubColor.FromHex("#2A3441");
        public HubColor BadgeText { get; } = HubColor.FromHex("#D2DCE6");
        public HubColor AlertBg { get; } = HubColor.FromHex("#D29922");
        public HubColor AlertText { get; } = HubColor.FromHex("#0D1117");
        public HubColor InputBg { get; } = HubColor.FromHex("#0F141A");
        public HubColor ButtonBg { get; } = HubColor.FromHex("#2A323D");
        public HubColor PositiveText { get; } = HubColor.FromHex("#3FB950");
        public HubColor NegativeText { get; } = HubColor.FromHex("#F85149");
        public HubColor InfoText { get; } = HubColor.FromHex("#58A6FF");

        public HubColor HealthBarFill { get; } = HubColor.FromHex("#C93B3B");
        public HubColor StaminaBarFill { get; } = HubColor.FromHex("#D9A434");
        public HubColor EitrBarFill { get; } = HubColor.FromHex("#3B82C4");
        public HubColor WeightBarFill { get; } = HubColor.FromHex("#C77D34");

        public float FontTitle => 24f;
        public float FontHeading => 19f;
        public float FontSubheading => 15f;
        public float FontBody => 13f;
        public float FontCaption => 11.5f;

        public float OuterMargin => 32f;
        public float TopBarHeight => 68f;
        public float PanelPadding => 18f;
        public float CardPadding => 12f;
        public float Gap => 12f;
        public float SmallGap => 6f;
        public float BorderWidth => 1f;
        public float CornerRadius => 6f;
        public float RowHeight => 24f;
        public float ProgressBarHeight => 10f;
        public float BadgeHeight => 22f;
        public float ButtonHeight => 32f;
        public float FilterBarHeight => 38f;
        public float HeroHeaderHeight => 104f;
    }

    /// <summary>
    /// Carved Oak &amp; Hammered Bronze theme backed by the 9-slice sprite kit under <c>assets/ui/</c>.
    /// </summary>
    public sealed class OakBronzeTheme : IHubTheme
    {
        public string Name => "OakBronze";
        public bool UseNineSliceSprites => true;

        public HubColor OuterBg { get; } = HubColor.FromHex("#0B0907");
        public HubColor PanelBg { get; } = HubColor.FromHex("#1D1510");
        public HubColor SurfaceBg { get; } = HubColor.FromHex("#261B14");
        public HubColor CardBg { get; } = HubColor.FromHex("#2B1F16");
        public HubColor SelectedCardBg { get; } = HubColor.FromHex("#3A291C");
        public HubColor Accent { get; } = HubColor.FromHex("#E5A93C");
        public HubColor AccentMuted { get; } = HubColor.FromHex("#6B4C20");
        public HubColor TextPrimary { get; } = HubColor.FromHex("#F2E6D0");
        public HubColor TextMuted { get; } = HubColor.FromHex("#B8A487");
        public HubColor Border { get; } = HubColor.FromHex("#6B4C2A");
        public HubColor BorderAccent { get; } = HubColor.FromHex("#E5A93C");
        public HubColor ProgressTrack { get; } = HubColor.FromHex("#140E0A");
        public HubColor ProgressFill { get; } = HubColor.FromHex("#E5A93C");
        public HubColor BadgeBg { get; } = HubColor.FromHex("#3B2B1F");
        public HubColor BadgeText { get; } = HubColor.FromHex("#F2E6D0");
        public HubColor AlertBg { get; } = HubColor.FromHex("#E5A93C");
        public HubColor AlertText { get; } = HubColor.FromHex("#1A120B");
        public HubColor InputBg { get; } = HubColor.FromHex("#140E0A");
        public HubColor ButtonBg { get; } = HubColor.FromHex("#332419");
        public HubColor PositiveText { get; } = HubColor.FromHex("#6BA86E");
        public HubColor NegativeText { get; } = HubColor.FromHex("#C9605A");
        public HubColor InfoText { get; } = HubColor.FromHex("#5B9BD5");

        public HubColor HealthBarFill { get; } = HubColor.FromHex("#C93B3B");
        public HubColor StaminaBarFill { get; } = HubColor.FromHex("#D9A434");
        public HubColor EitrBarFill { get; } = HubColor.FromHex("#3B82C4");
        public HubColor WeightBarFill { get; } = HubColor.FromHex("#C77D34");

        public float FontTitle => 24f;
        public float FontHeading => 19f;
        public float FontSubheading => 15f;
        public float FontBody => 13f;
        public float FontCaption => 11.5f;

        public float OuterMargin => 32f;
        public float TopBarHeight => 68f;
        public float PanelPadding => 22f;
        public float CardPadding => 15f;
        public float Gap => 12f;
        public float SmallGap => 6f;
        public float BorderWidth => 1f;
        public float CornerRadius => 6f;
        public float RowHeight => 24f;
        public float ProgressBarHeight => 12f;
        public float BadgeHeight => 22f;
        public float ButtonHeight => 32f;
        public float FilterBarHeight => 40f;
        public float HeroHeaderHeight => 108f;
    }
}
