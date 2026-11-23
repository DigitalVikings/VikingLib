#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;

namespace VikingLib.UI.Hub.Rendering
{
    /// <summary>
    /// Embedded 9-slice UI sprite kit, icon atlas, and procedural vector glyph cache
    /// for <see cref="UnityWidgetRenderer"/> and <see cref="VikingHubDialog"/>.
    /// </summary>
    public static class HubSpriteAtlas
    {
        private static readonly Regex ManifestEntryRegex = new(
            "\"([^\"]+\\.png)\"\\s*:\\s*\\{[^}]*\"border\"\\s*:\\s*\\[\\s*(\\d+)\\s*,\\s*(\\d+)\\s*,\\s*(\\d+)\\s*,\\s*(\\d+)\\s*\\]",
            RegexOptions.Compiled | RegexOptions.Singleline);

        private static readonly Dictionary<string, Sprite> _nineSliceSprites = new(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Sprite> _iconSprites = new(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Sprite> _externalSprites = new(StringComparer.OrdinalIgnoreCase);
        private static readonly List<UnityEngine.Object> _ownedAssets = new();

        private static bool _initialized;

        public static Sprite WhitePixel { get; private set; } = null!;
        public static Sprite ChevronRight { get; private set; } = null!;
        public static Sprite ChevronDown { get; private set; } = null!;
        public static Sprite ArrowLeft { get; private set; } = null!;
        public static Sprite ArrowRight { get; private set; } = null!;
        public static Sprite CloseX { get; private set; } = null!;

        // 9-slice keys
        public static Sprite? PanelOuter => GetNineSlice("panel_outer");
        public static Sprite? CardBg => GetNineSlice("card_bg");
        public static Sprite? CardSelected => GetNineSlice("card_selected");
        public static Sprite? TabActive => GetNineSlice("tab_active");
        public static Sprite? TabInactive => GetNineSlice("tab_inactive");
        public static Sprite? ButtonBg => GetNineSlice("button_bg");
        public static Sprite? BarTrack => GetNineSlice("bar_track");
        public static Sprite? BarFill => GetNineSlice("bar_fill");
        public static Sprite? BadgeBg => GetNineSlice("badge_bg");
        public static Sprite? SearchBg => GetNineSlice("search_bg");
        public static Sprite? Divider => GetNineSlice("divider");

        public static void EnsureInitialized()
        {
            if (_initialized && WhitePixel != null) return;

            _initialized = true;
            Assembly asm = typeof(HubSpriteAtlas).Assembly;

            WhitePixel = CreateWhitePixel();
            ChevronRight = CreateChevronSprite(pointingDown: false);
            ChevronDown = CreateChevronSprite(pointingDown: true);
            ArrowLeft = CreateArrowSprite(pointingRight: false);
            ArrowRight = CreateArrowSprite(pointingRight: true);
            CloseX = CreateCloseXSprite();

            LoadNineSlices(asm);
        }

        public static Sprite? GetNineSlice(string key)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(key)) return null;

            string normalized = key.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                ? key.Substring(0, key.Length - 4)
                : key;

            return _nineSliceSprites.TryGetValue(normalized, out Sprite? sprite) && sprite != null
                ? sprite
                : null;
        }

        public static void RegisterExternalSprite(string key, Sprite? sprite)
        {
            if (string.IsNullOrWhiteSpace(key) || sprite == null) return;
            _externalSprites[key.Trim()] = sprite;
        }

        public static Sprite? GetIcon(string? iconKey)
        {
            if (string.IsNullOrWhiteSpace(iconKey)) return null;
            EnsureInitialized();

            string key = iconKey!.Trim();
            if (_externalSprites.TryGetValue(key, out Sprite? ext) && ext != null)
                return ext;

            if (_iconSprites.TryGetValue(key, out Sprite? cached) && cached != null)
                return cached;

            string fileName = key.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? key : $"{key}.png";
            Sprite? loaded = LoadEmbeddedPng(typeof(HubSpriteAtlas).Assembly, $".assets.icons.{fileName}", Vector4.zero);
            if (loaded == null)
            {
                loaded = LoadEmbeddedPng(typeof(HubSpriteAtlas).Assembly, fileName, Vector4.zero);
            }

            if (loaded == null &&
                (string.Equals(key, "elem_blunt", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(key, "elem_slash", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(key, "elem_pierce", StringComparison.OrdinalIgnoreCase)))
            {
                loaded = GetIcon("elem_physical");
            }

            if (loaded != null)
            {
                _iconSprites[key] = loaded;
            }

            return loaded;
        }

        public static void DisposeAll()
        {
            for (int i = 0; i < _ownedAssets.Count; i++)
            {
                if (_ownedAssets[i] != null)
                {
                    UnityEngine.Object.Destroy(_ownedAssets[i]);
                }
            }

            _ownedAssets.Clear();
            _nineSliceSprites.Clear();
            _iconSprites.Clear();
            _externalSprites.Clear();
            _initialized = false;

            WhitePixel = null!;
            ChevronRight = null!;
            ChevronDown = null!;
            ArrowLeft = null!;
            ArrowRight = null!;
            CloseX = null!;
        }

        private static void LoadNineSlices(Assembly asm)
        {
            string? manifestJson = ReadEmbeddedText(asm, "nine_slice_manifest.json");
            if (string.IsNullOrWhiteSpace(manifestJson))
            {
                VikingLibPlugin.Log?.LogWarning("[VikingHub] nine_slice_manifest.json not found in embedded resources.");
                return;
            }

            MatchCollection matches = ManifestEntryRegex.Matches(manifestJson);
            for (int i = 0; i < matches.Count; i++)
            {
                Match m = matches[i];
                string fileName = m.Groups[1].Value;
                if (!float.TryParse(m.Groups[2].Value, out float left)) left = 0f;
                if (!float.TryParse(m.Groups[3].Value, out float bottom)) bottom = 0f;
                if (!float.TryParse(m.Groups[4].Value, out float right)) right = 0f;
                if (!float.TryParse(m.Groups[5].Value, out float top)) top = 0f;

                var border = new Vector4(left, bottom, right, top);
                Sprite? sprite = LoadEmbeddedPng(asm, $".assets.ui.{fileName}", border)
                                 ?? LoadEmbeddedPng(asm, fileName, border);

                if (sprite != null)
                {
                    string key = fileName.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                        ? fileName.Substring(0, fileName.Length - 4)
                        : fileName;
                    _nineSliceSprites[key] = sprite;
                }
            }
        }

        private static string? ReadEmbeddedText(Assembly asm, string suffix)
        {
            string? matchedName = FindResourceName(asm, suffix);
            if (matchedName == null) return null;

            using Stream? stream = asm.GetManifestResourceStream(matchedName);
            if (stream == null) return null;

            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }

        private static Sprite? LoadEmbeddedPng(Assembly asm, string suffix, Vector4 border)
        {
            string? matchedName = FindResourceName(asm, suffix);
            if (matchedName == null) return null;

            try
            {
                using Stream? stream = asm.GetManifestResourceStream(matchedName);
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

                Sprite sprite = Sprite.Create(
                    tex,
                    new Rect(0f, 0f, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f),
                    100f,
                    0,
                    SpriteMeshType.FullRect,
                    border);

                _ownedAssets.Add(tex);
                _ownedAssets.Add(sprite);
                return sprite;
            }
            catch
            {
                return null;
            }
        }

        private static string? FindResourceName(Assembly asm, string suffix)
        {
            string[] resourceNames = asm.GetManifestResourceNames();
            for (int i = 0; i < resourceNames.Length; i++)
            {
                if (resourceNames[i].EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                {
                    return resourceNames[i];
                }
            }
            return null;
        }

        private static Sprite CreateWhitePixel()
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
            tex.Apply(false, true);

            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 100f);
            _ownedAssets.Add(tex);
            _ownedAssets.Add(sprite);
            return sprite;
        }

        private static Sprite CreateChevronSprite(bool pointingDown)
        {
            const int size = 24;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float ny = (y + 0.5f) / size * 2f - 1f;

                    bool inside = pointingDown
                        ? ny <= 0.35f && ny >= -0.45f && Mathf.Abs(nx) <= (ny + 0.45f) * 0.95f
                        : nx >= -0.35f && nx <= 0.45f && Mathf.Abs(ny) <= (0.45f - nx) * 0.95f;

                    pixels[y * size + x] = inside ? Color.white : Color.clear;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);

            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            _ownedAssets.Add(tex);
            _ownedAssets.Add(sprite);
            return sprite;
        }

        private static Sprite CreateArrowSprite(bool pointingRight)
        {
            const int size = 24;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float ny = (y + 0.5f) / size * 2f - 1f;
                    float sx = pointingRight ? -nx : nx;

                    // Crisp chevron arrow stroke
                    float dist = Mathf.Abs(Mathf.Abs(ny) - (sx + 0.35f));
                    bool inRange = sx >= -0.35f && sx <= 0.35f && Mathf.Abs(ny) <= 0.65f;
                    float alpha = inRange ? Mathf.Clamp01(1f - Mathf.Max(0f, dist - 0.10f) * 6f) : 0f;

                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);

            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            _ownedAssets.Add(tex);
            _ownedAssets.Add(sprite);
            return sprite;
        }

        private static Sprite CreateCloseXSprite()
        {
            const int size = 24;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float ny = (y + 0.5f) / size * 2f - 1f;
                    bool inBounds = Mathf.Abs(nx) <= 0.55f && Mathf.Abs(ny) <= 0.55f;
                    float d1 = Mathf.Abs(nx - ny);
                    float d2 = Mathf.Abs(nx + ny);
                    float dist = Mathf.Min(d1, d2);
                    float alpha = inBounds ? Mathf.Clamp01(1f - Mathf.Max(0f, dist - 0.11f) * 7f) : 0f;

                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);

            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            _ownedAssets.Add(tex);
            _ownedAssets.Add(sprite);
            return sprite;
        }
    }
}
