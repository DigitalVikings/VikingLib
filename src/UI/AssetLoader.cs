using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace VikingLib.UI
{
    /// <summary>
    /// Shared asset loading, caching, and sprite creation utilities for embedded assembly resources
    /// and runtime disk overrides (BepInEx plugin folders and development workspaces).
    /// </summary>
    public static class AssetLoader
    {
        private static readonly ConcurrentDictionary<string, Texture2D> _textureCache = new(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, Sprite> _spriteCache = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Loads an embedded PNG/texture resource from <paramref name="asm"/> whose manifest name ends with
        /// <paramref name="resourceSuffix"/> (case-insensitive), caching the resulting <see cref="Texture2D"/>.
        /// </summary>
        public static Texture2D? LoadEmbeddedTexture(
            Assembly asm,
            string resourceSuffix,
            FilterMode filterMode = FilterMode.Bilinear,
            bool mipChain = false,
            int anisoLevel = 1,
            bool markNonReadable = true)
        {
            if (asm == null || string.IsNullOrWhiteSpace(resourceSuffix)) return null;

            string cacheKey = $"emb|{asm.FullName}|{resourceSuffix}|{(int)filterMode}|{mipChain}|{anisoLevel}|{markNonReadable}";
            if (_textureCache.TryGetValue(cacheKey, out var cached) && cached != null)
            {
                return cached;
            }

            try
            {
                string? matchedName = asm.GetManifestResourceNames()
                    .FirstOrDefault(n => n.EndsWith(resourceSuffix, StringComparison.OrdinalIgnoreCase));
                if (matchedName == null) return null;

                using Stream? stream = asm.GetManifestResourceStream(matchedName);
                if (stream == null) return null;

                using var ms = new MemoryStream();
                stream.CopyTo(ms);
                byte[] bytes = ms.ToArray();
                if (bytes.Length == 0) return null;

                var tex = CreateTextureFromBytes(
                    bytes,
                    Path.GetFileNameWithoutExtension(resourceSuffix),
                    filterMode,
                    mipChain,
                    anisoLevel,
                    markNonReadable);

                if (tex != null)
                {
                    _textureCache[cacheKey] = tex;
                }

                return tex;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Loads an embedded PNG resource from <paramref name="asm"/> and creates a <see cref="Sprite"/>
        /// with optional 9-slice <paramref name="border"/>, caching both texture and sprite.
        /// </summary>
        public static Sprite? LoadEmbeddedSprite(
            Assembly asm,
            string resourceSuffix,
            Vector4? border = null,
            float pixelsPerUnit = 100f,
            FilterMode filterMode = FilterMode.Bilinear,
            bool mipChain = false,
            int anisoLevel = 1,
            bool markNonReadable = true)
        {
            if (asm == null || string.IsNullOrWhiteSpace(resourceSuffix)) return null;

            string borderKey = border.HasValue
                ? $"{border.Value.x},{border.Value.y},{border.Value.z},{border.Value.w}"
                : "none";
            string cacheKey = $"emb|{asm.FullName}|{resourceSuffix}|{borderKey}|{pixelsPerUnit}|{(int)filterMode}|{mipChain}|{anisoLevel}|{markNonReadable}";

            if (_spriteCache.TryGetValue(cacheKey, out var cached) && cached != null && cached.texture != null)
            {
                return cached;
            }

            var tex = LoadEmbeddedTexture(asm, resourceSuffix, filterMode, mipChain, anisoLevel, markNonReadable);
            if (tex == null) return null;

            var sprite = CreateSprite(tex, border, pixelsPerUnit);
            if (sprite != null)
            {
                sprite.name = Path.GetFileNameWithoutExtension(resourceSuffix);
                _spriteCache[cacheKey] = sprite;
            }

            return sprite;
        }

        /// <summary>
        /// Loads a texture by checking disk asset directories first (executing plugin directory,
        /// BepInEx plugin/root asset paths, and current working directory), falling back to an embedded
        /// manifest resource in <paramref name="asm"/> under <paramref name="embeddedPrefix"/>.
        /// </summary>
        public static Texture2D? LoadTextureFromDiskOrEmbedded(
            Assembly asm,
            string relativePath,
            string embeddedPrefix,
            string? pluginFolderName = null,
            FilterMode filterMode = FilterMode.Bilinear,
            bool mipChain = false,
            int anisoLevel = 1,
            bool markNonReadable = true)
        {
            if (asm == null || string.IsNullOrWhiteSpace(relativePath)) return null;

            string cacheKey = $"disk|{asm.FullName}|{relativePath}|{embeddedPrefix}|{pluginFolderName ?? ""}|{(int)filterMode}|{mipChain}|{anisoLevel}|{markNonReadable}";
            if (_textureCache.TryGetValue(cacheKey, out var cached) && cached != null)
            {
                return cached;
            }

            string trimmedRelative = relativePath.TrimStart('/', '\\');
            string normalizedPath = trimmedRelative.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
            if (!normalizedPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            {
                normalizedPath += ".png";
            }

            byte[]? data = TryReadDiskBytes(asm, normalizedPath, pluginFolderName);
            if (data != null && data.Length > 0)
            {
                var diskTex = CreateTextureFromBytes(
                    data,
                    Path.GetFileNameWithoutExtension(normalizedPath),
                    filterMode,
                    mipChain,
                    anisoLevel,
                    markNonReadable);

                if (diskTex != null)
                {
                    _textureCache[cacheKey] = diskTex;
                    return diskTex;
                }
            }

            string dotRelative = trimmedRelative.Replace('/', '.').Replace('\\', '.');
            if (!dotRelative.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            {
                dotRelative += ".png";
            }

            string prefix = (embeddedPrefix ?? string.Empty).TrimEnd('.');
            string embeddedSuffix = string.IsNullOrEmpty(prefix) ? dotRelative : $"{prefix}.{dotRelative}";

            var embeddedTex = LoadEmbeddedTexture(asm, embeddedSuffix, filterMode, mipChain, anisoLevel, markNonReadable);
            if (embeddedTex != null)
            {
                _textureCache[cacheKey] = embeddedTex;
            }

            return embeddedTex;
        }

        /// <summary>
        /// Loads a sprite from disk or embedded resource via <see cref="LoadTextureFromDiskOrEmbedded"/>
        /// and wraps it with <see cref="CreateSprite"/>.
        /// </summary>
        public static Sprite? LoadSpriteFromDiskOrEmbedded(
            Assembly asm,
            string relativePath,
            string embeddedPrefix,
            string? pluginFolderName = null,
            Vector4? border = null,
            float pixelsPerUnit = 100f,
            FilterMode filterMode = FilterMode.Bilinear,
            bool mipChain = false,
            int anisoLevel = 1,
            bool markNonReadable = true)
        {
            if (asm == null || string.IsNullOrWhiteSpace(relativePath)) return null;

            string borderKey = border.HasValue
                ? $"{border.Value.x},{border.Value.y},{border.Value.z},{border.Value.w}"
                : "none";
            string cacheKey = $"disk|{asm.FullName}|{relativePath}|{embeddedPrefix}|{pluginFolderName ?? ""}|{borderKey}|{pixelsPerUnit}|{(int)filterMode}|{mipChain}|{anisoLevel}|{markNonReadable}";

            if (_spriteCache.TryGetValue(cacheKey, out var cached) && cached != null && cached.texture != null)
            {
                return cached;
            }

            var tex = LoadTextureFromDiskOrEmbedded(
                asm,
                relativePath,
                embeddedPrefix,
                pluginFolderName,
                filterMode,
                mipChain,
                anisoLevel,
                markNonReadable);

            if (tex == null) return null;

            var sprite = CreateSprite(tex, border, pixelsPerUnit);
            if (sprite != null)
            {
                sprite.name = Path.GetFileNameWithoutExtension(relativePath);
                _spriteCache[cacheKey] = sprite;
            }

            return sprite;
        }

        /// <summary>
        /// Creates a <see cref="Sprite"/> from <paramref name="tex"/> centered at <c>(0.5, 0.5)</c>,
        /// applying optional 9-slice <paramref name="border"/> padding.
        /// </summary>
        public static Sprite? CreateSprite(Texture2D tex, Vector4? border = null, float pixelsPerUnit = 100f)
        {
            if (tex == null) return null;

            var rect = new Rect(0f, 0f, tex.width, tex.height);
            var pivot = new Vector2(0.5f, 0.5f);

            if (border.HasValue && border.Value != Vector4.zero)
            {
                return Sprite.Create(tex, rect, pivot, pixelsPerUnit, 0, SpriteMeshType.FullRect, border.Value);
            }

            return Sprite.Create(tex, rect, pivot, pixelsPerUnit);
        }

        private static Texture2D? CreateTextureFromBytes(
            byte[] bytes,
            string? name,
            FilterMode filterMode,
            bool mipChain,
            int anisoLevel,
            bool markNonReadable)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain)
            {
                filterMode = filterMode,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = anisoLevel
            };

            if (!string.IsNullOrEmpty(name))
            {
                tex.name = name;
            }

            if (!ImageConversion.LoadImage(tex, bytes, markNonReadable))
            {
                UnityEngine.Object.Destroy(tex);
                return null;
            }

            return tex;
        }

        private static byte[]? TryReadDiskBytes(Assembly asm, string normalizedPath, string? pluginFolderName)
        {
            try
            {
                string pluginDir = Path.GetDirectoryName(asm.Location) ?? string.Empty;
                if (!string.IsNullOrEmpty(pluginDir))
                {
                    string diskPath = Path.Combine(pluginDir, "assets", normalizedPath);
                    if (File.Exists(diskPath))
                    {
                        return File.ReadAllBytes(diskPath);
                    }
                }

                string bepPluginPath = BepInEx.Paths.PluginPath;
                if (!string.IsNullOrEmpty(bepPluginPath))
                {
                    if (!string.IsNullOrEmpty(pluginFolderName))
                    {
                        string bepFolderPath = Path.Combine(bepPluginPath, pluginFolderName, "assets", normalizedPath);
                        if (File.Exists(bepFolderPath))
                        {
                            return File.ReadAllBytes(bepFolderPath);
                        }
                    }

                    string bepRootPath = Path.Combine(bepPluginPath, "assets", normalizedPath);
                    if (File.Exists(bepRootPath))
                    {
                        return File.ReadAllBytes(bepRootPath);
                    }
                }

                string currentDir = Directory.GetCurrentDirectory();
                if (!string.IsNullOrEmpty(currentDir))
                {
                    string devPath = Path.Combine(currentDir, "assets", normalizedPath);
                    if (File.Exists(devPath))
                    {
                        return File.ReadAllBytes(devPath);
                    }

                    if (!string.IsNullOrEmpty(pluginFolderName))
                    {
                        string modDevPath = Path.Combine(currentDir, pluginFolderName, "assets", normalizedPath);
                        if (File.Exists(modDevPath))
                        {
                            return File.ReadAllBytes(modDevPath);
                        }
                    }
                }
            }
            catch
            {
                // Fall through to embedded resource lookup
            }

            return null;
        }
    }
}
