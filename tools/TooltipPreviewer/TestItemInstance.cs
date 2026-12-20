using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace TooltipPreviewer
{
    /// <summary>
    /// Instance-only item data parsed from <c>test-items.yaml</c>.
    /// Contains only per-instance state (no hardcoded tooltip text or base prefab stats).
    /// </summary>
    public sealed class TestItemInstance
    {
        public string Prefab { get; set; } = string.Empty;
        public int Quality { get; set; } = 1;
        public float? Durability { get; set; }
        public int Stack { get; set; } = 1;
        public string? Crafter { get; set; }
        public int? SkillLevel { get; set; }
        public Dictionary<string, string> Attributes { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Minimal zero-dependency YAML list parser for <c>test-items.yaml</c>.
    /// </summary>
    public static class TestItemYamlParser
    {
        public static List<TestItemInstance> ParseFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Path is required.", nameof(path));
            var lines = File.ReadAllLines(path);
            var items = new List<TestItemInstance>();
            TestItemInstance? current = null;
            bool inAttributes = false;

            foreach (var rawLine in lines)
            {
                if (string.IsNullOrWhiteSpace(rawLine)) continue;
                var trimmed = rawLine.Trim();
                if (trimmed.StartsWith('#')) continue;

                if (trimmed.StartsWith("- ", StringComparison.Ordinal))
                {
                    current = new TestItemInstance();
                    items.Add(current);
                    inAttributes = false;
                    var remainder = trimmed.Substring(2).Trim();
                    if (!string.IsNullOrEmpty(remainder))
                    {
                        ApplyKeyValue(current, remainder, ref inAttributes);
                    }
                    continue;
                }

                if (current == null) continue;

                int indent = 0;
                while (indent < rawLine.Length && rawLine[indent] == ' ') indent++;

                if (inAttributes && indent >= 4)
                {
                    var colonIdx = trimmed.IndexOf(':');
                    if (colonIdx > 0)
                    {
                        var attrKey = trimmed.Substring(0, colonIdx).Trim();
                        var attrVal = Unquote(trimmed.Substring(colonIdx + 1).Trim());
                        current.Attributes[attrKey] = attrVal;
                    }
                    continue;
                }

                inAttributes = false;
                ApplyKeyValue(current, trimmed, ref inAttributes);
            }

            return items;
        }

        private static void ApplyKeyValue(TestItemInstance item, string line, ref bool inAttributes)
        {
            var colonIdx = line.IndexOf(':');
            if (colonIdx <= 0) return;

            var key = line.Substring(0, colonIdx).Trim();
            var rawValue = line.Substring(colonIdx + 1).Trim();
            var value = Unquote(rawValue);

            switch (key.ToLowerInvariant())
            {
                case "prefab":
                    item.Prefab = value;
                    break;
                case "quality":
                    if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var q))
                        item.Quality = q;
                    break;
                case "durability":
                    if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
                        item.Durability = d;
                    break;
                case "stack":
                    if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var s))
                        item.Stack = s;
                    break;
                case "crafter":
                    item.Crafter = string.IsNullOrWhiteSpace(value) ? null : value;
                    break;
                case "skilllevel":
                    if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var sk))
                        item.SkillLevel = sk;
                    break;
                case "attributes":
                    inAttributes = true;
                    break;
            }
        }

        private static string Unquote(string value)
        {
            if (value.Length >= 2 &&
                ((value[0] == '"' && value[^1] == '"') || (value[0] == '\'' && value[^1] == '\'')))
            {
                return value.Substring(1, value.Length - 2);
            }
            return value;
        }
    }
}
