using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using TMPro;
using UnityEngine;

namespace VikingLib.UI.Hub
{
    /// <summary>
    /// Shared dark peat/timber and Norse amber/bronze visual theme, cached Valheim Averia TMP font,
    /// and procedural 9-sliced sprites for <see cref="VikingHubDialog"/> and hosted tabs.
    /// </summary>
    public static class VikingHubTheme
    {
        // Core DigitalVikings Dark Peat/Timber & Norse Amber Palette
        // Backdrop #0F0D0A -> (0.059, 0.051, 0.039)
        public static readonly Color PeatBackdrop = new Color(0.059f, 0.051f, 0.039f, 0.96f);
        public static readonly Color DarkWood = new Color(0.08f, 0.06f, 0.05f, 0.98f);
        public static readonly Color PanelWood = new Color(0.12f, 0.09f, 0.07f, 0.98f);
        public static readonly Color CardWood = new Color(0.14f, 0.11f, 0.08f, 0.96f);
        public static readonly Color ButtonNormal = new Color(0.16f, 0.12f, 0.09f, 0.96f);
        public static readonly Color ButtonHover = new Color(0.26f, 0.20f, 0.14f, 1.00f);
        public static readonly Color ButtonPressed = new Color(0.12f, 0.09f, 0.07f, 1.00f);
        public static readonly Color BronzeBorder = new Color(0.42f, 0.32f, 0.20f, 0.65f);
        public static readonly Color BronzeRule = new Color(0.48f, 0.36f, 0.22f, 0.85f);

        // Norse Amber #E5A93C -> (0.898, 0.663, 0.235)
        public static readonly Color NorseAmber = new Color(0.898f, 0.663f, 0.235f, 1.00f);
        public static readonly Color AmberConduit = new Color(0.96f, 0.68f, 0.20f, 1.00f);
        public static readonly Color NorseGoldText = new Color(0.96f, 0.76f, 0.32f, 1.00f);
        public static readonly Color ParchmentText = new Color(0.95f, 0.92f, 0.88f, 1.00f);
        public static readonly Color MutedParchment = new Color(0.72f, 0.66f, 0.58f, 0.92f);
        public static readonly Color SubtleText = new Color(0.60f, 0.55f, 0.49f, 0.90f);

        public const string HexAmber = "#E5A93C";
        public const string HexGold = "#F5C251";
        public const string HexParchment = "#F2EBE0";
        public const string HexMuted = "#B8A99A";
        public const string HexSubtle = "#9A8D80";

        private static TMP_FontAsset? _cachedFont;
        private static bool _spritesInitialized;
        private static readonly Dictionary<string, Sprite> _embeddedSpriteCache = new(StringComparer.OrdinalIgnoreCase);

        public static Sprite WhitePixel { get; private set; } = null!;
        public static Sprite HeaderBanner { get; private set; } = null!;
        public static Sprite GlassPanel { get; private set; } = null!;
        public static Sprite GlassCard { get; private set; } = null!;

        /// <summary>
        /// Lazily initializes procedural 9-sliced sprites for the hub UI.
        /// </summary>
        public static void EnsureSpritesInitialized()
        {
            if (_spritesInitialized && WhitePixel != null && HeaderBanner != null && GlassPanel != null && GlassCard != null)
            {
                return;
            }

            _spritesInitialized = true;
            WhitePixel = CreateWhitePixel();
            HeaderBanner = CreateHeaderBanner(
                256,
                96,
                new Color(0.11f, 0.085f, 0.065f, 0.98f),
                new Color(0.15f, 0.11f, 0.08f, 0.98f),
                new Color(0.48f, 0.36f, 0.22f, 0.92f),
                3);
            GlassPanel = CreateRoundedPanel(
                256,
                18f,
                1.5f,
                PanelWood,
                BronzeBorder);
            GlassCard = CreateRoundedPanel(
                256,
                12f,
                1.5f,
                CardWood,
                new Color(0.40f, 0.30f, 0.20f, 0.58f));
        }

        /// <summary>
        /// Loads an embedded PNG resource from <paramref name="assembly"/> whose manifest name ends with
        /// <paramref name="resourceSuffix"/> (case-insensitive), caching the resulting <see cref="Sprite"/>
        /// for the lifetime of the session.
        /// </summary>
        public static Sprite? LoadEmbeddedSprite(Assembly assembly, string resourceSuffix)
        {
            if (assembly == null || string.IsNullOrWhiteSpace(resourceSuffix)) return null;

            string cacheKey = $"{assembly.FullName}|{resourceSuffix}";
            if (_embeddedSpriteCache.TryGetValue(cacheKey, out var cached) && cached != null)
            {
                return cached;
            }

            try
            {
                string[] resourceNames = assembly.GetManifestResourceNames();
                string? matchedName = null;
                for (int i = 0; i < resourceNames.Length; i++)
                {
                    if (resourceNames[i].EndsWith(resourceSuffix, StringComparison.OrdinalIgnoreCase))
                    {
                        matchedName = resourceNames[i];
                        break;
                    }
                }

                if (matchedName == null) return null;

                using Stream? stream = assembly.GetManifestResourceStream(matchedName);
                if (stream == null) return null;

                using var ms = new MemoryStream();
                stream.CopyTo(ms);
                byte[] bytes = ms.ToArray();
                if (bytes.Length == 0) return null;

                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };

                if (!ImageConversion.LoadImage(tex, bytes, markNonReadable: true))
                {
                    UnityEngine.Object.Destroy(tex);
                    return null;
                }

                var sprite = Sprite.Create(
                    tex,
                    new Rect(0f, 0f, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f),
                    100f);

                _embeddedSpriteCache[cacheKey] = sprite;
                return sprite;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Resolves and caches Valheim's native Averia TMP font (<c>AveriaSansLibre</c> or
        /// <c>AveriaSerifLibre</c>, explicitly avoiding the pixelated <c>Norse</c> display font),
        /// falling back to <see cref="TMP_Settings.defaultFontAsset"/> (<c>LiberationSans</c>) only if not found.
        /// Cached once per session so it is never re-queried per frame.
        /// </summary>
        public static TMP_FontAsset? GetValheimFont()
        {
            if (_cachedFont != null) return _cachedFont;

            try
            {
                var fonts = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
                TMP_FontAsset? serifFallback = null;
                TMP_FontAsset? genericAveriaFallback = null;

                for (int i = 0; i < fonts.Length; i++)
                {
                    TMP_FontAsset font = fonts[i];
                    if (font == null || string.IsNullOrEmpty(font.name)) continue;

                    // Explicitly avoid Valheim's pixelated Norse display font
                    if (font.name.IndexOf("Norse", StringComparison.OrdinalIgnoreCase) >= 0) continue;

                    if (font.name.IndexOf("AveriaSansLibre", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        _cachedFont = font;
                        break;
                    }

                    if (serifFallback == null &&
                        font.name.IndexOf("AveriaSerifLibre", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        serifFallback = font;
                    }
                    else if (genericAveriaFallback == null &&
                             font.name.IndexOf("Averia", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        genericAveriaFallback = font;
                    }
                }

                _cachedFont ??= serifFallback ?? genericAveriaFallback;

                if (_cachedFont == null && TMP_Settings.defaultFontAsset != null)
                {
                    _cachedFont = TMP_Settings.defaultFontAsset;
                }
            }
            catch
            {
                // Ignore gracefully; TMP falls back to default
            }

            return _cachedFont;
        }

        /// <summary>
        /// Clears cached scene-bound font references when unloading to main menu.
        /// </summary>
        internal static void ResetCachedFont()
        {
            _cachedFont = null;
        }

        /// <summary>
        /// Plays a vanilla UI sound effect safely at the local player's position with automatic lifetime cleanup.
        /// </summary>
        public static void PlaySfx(string sfxName)
        {
            try
            {
                if (ZNetScene.instance == null || Player.m_localPlayer == null) return;
                Vector3 pos = Player.m_localPlayer.transform.position;
                if (pos == Vector3.zero) return;

                var prefab = ZNetScene.instance.GetPrefab(sfxName);
                if (prefab == null) return;

                var spawned = UnityEngine.Object.Instantiate(prefab, pos, Quaternion.identity);
                if (spawned != null && spawned.GetComponent<TimedDestruction>() == null)
                {
                    UnityEngine.Object.Destroy(spawned, 5f);
                }
            }
            catch
            {
                // Ignore audio playback failures gracefully
            }
        }

        private static Sprite CreateWhitePixel()
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateHeaderBanner(
            int width,
            int height,
            Color topColor,
            Color bottomColor,
            Color bottomBorderColor,
            int borderWidth)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;

            for (int y = 0; y < height; y++)
            {
                Color c;
                if (y < borderWidth)
                {
                    float edge = (float)y / Mathf.Max(1, borderWidth);
                    c = Color.Lerp(bottomBorderColor * 0.85f, bottomBorderColor, edge);
                }
                else
                {
                    float t = (float)(y - borderWidth) / Mathf.Max(1, height - borderWidth - 1);
                    c = Color.Lerp(bottomColor, topColor, t);
                }

                for (int x = 0; x < width; x++)
                {
                    tex.SetPixel(x, y, c);
                }
            }

            tex.Apply();
            return Sprite.Create(
                tex,
                new Rect(0, 0, width, height),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(16f, borderWidth + 4f, 16f, 4f));
        }

        private static Sprite CreateRoundedPanel(int size, float cornerRadius, float borderWidth, Color fillColor, Color borderColor)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;

            for (int y = 0; y < size; y++)
            {
                float ny = (float)y / size;
                float sheen = Mathf.Lerp(0.90f, 1.12f, ny);

                for (int x = 0; x < size; x++)
                {
                    float dist = DistanceToRoundedRect(x + 0.5f, y + 0.5f, size, size, cornerRadius);
                    if (dist > 0.5f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                    }
                    else
                    {
                        float alphaFactor = Mathf.Clamp01(0.5f - dist);
                        Color c;
                        if (dist > -borderWidth)
                        {
                            c = borderColor;
                        }
                        else
                        {
                            c = fillColor * sheen;
                            c.a = fillColor.a;
                        }

                        c.a *= alphaFactor;
                        tex.SetPixel(x, y, c);
                    }
                }
            }

            tex.Apply();
            int borderPx = Mathf.CeilToInt(cornerRadius + 4f);
            return Sprite.Create(
                tex,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(borderPx, borderPx, borderPx, borderPx));
        }

        private static float DistanceToRoundedRect(float x, float y, float width, float height, float radius)
        {
            float halfW = width * 0.5f;
            float halfH = height * 0.5f;
            float dx = Mathf.Abs(x - halfW) - (halfW - radius);
            float dy = Mathf.Abs(y - halfH) - (halfH - radius);

            if (dx <= 0f && dy <= 0f)
            {
                return Mathf.Max(dx, dy) - radius;
            }
            if (dx > 0f && dy <= 0f) return dx - radius;
            if (dx <= 0f && dy > 0f) return dy - radius;

            return Mathf.Sqrt(dx * dx + dy * dy) - radius;
        }
    }
}
