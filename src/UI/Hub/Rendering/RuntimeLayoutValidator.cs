#nullable enable
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VikingLib.Configuration;

namespace VikingLib.UI.Hub.Rendering
{
    /// <summary>
    /// Runtime UI diagnostic inspector for <see cref="UnityWidgetRenderer"/>.
    /// When <see cref="ModConfig.EnableLayoutValidator"/> is enabled, inspects built
    /// <see cref="RectTransform"/> hierarchies after layout rebuild and logs warnings for
    /// 0x0 collapses, sibling overlaps, or truncated <see cref="TMP_Text"/>.
    /// </summary>
    public static class RuntimeLayoutValidator
    {
        private static readonly Vector3[] CornersA = new Vector3[4];
        private static readonly Vector3[] CornersB = new Vector3[4];

        public static void ValidateIfEnabled(RectTransform? root, string scopeLabel)
        {
            if (root == null || ModConfig.EnableLayoutValidator == null || !ModConfig.EnableLayoutValidator.Value)
                return;

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(root);

            var warnings = new List<string>();
            InspectNode(root, warnings);

            if (warnings.Count > 0)
            {
                var sb = new StringBuilder();
                sb.AppendLine($"[RuntimeLayoutValidator] {warnings.Count} layout issue(s) detected in '{scopeLabel}':");
                int cap = Mathf.Min(warnings.Count, 25);
                for (int i = 0; i < cap; i++)
                {
                    sb.AppendLine($"  - {warnings[i]}");
                }
                if (warnings.Count > cap)
                {
                    sb.AppendLine($"  ... and {warnings.Count - cap} more.");
                }
                VikingLibPlugin.Log?.LogWarning(sb.ToString().TrimEnd());
            }
        }

        private static void InspectNode(RectTransform rt, List<string> warnings)
        {
            if (rt == null || !rt.gameObject.activeInHierarchy) return;

            Rect rect = rt.rect;
            if (rect.width <= 0.5f || rect.height <= 0.5f)
            {
                if (!IsIgnoredZeroSizeNode(rt.name))
                {
                    warnings.Add($"ZeroSize ({rect.width:F1}x{rect.height:F1}) at {GetPath(rt)}");
                }
            }

            var tmp = rt.GetComponent<TMP_Text>();
            if (tmp != null && tmp.enabled && !string.IsNullOrEmpty(tmp.text))
            {
                tmp.ForceMeshUpdate(ignoreActiveState: false);
                if (tmp.isTextTruncated)
                {
                    string preview = tmp.text.Length > 36 ? tmp.text.Substring(0, 36) + "..." : tmp.text;
                    warnings.Add($"TextTruncated at {GetPath(rt)}: \"{preview}\"");
                }
            }

            // Check sibling overlaps inside LayoutGroup containers
            if (rt.GetComponent<LayoutGroup>() != null && rt.childCount > 1)
            {
                CheckSiblingOverlaps(rt, warnings);
            }

            for (int i = 0; i < rt.childCount; i++)
            {
                if (rt.GetChild(i) is RectTransform childRt)
                {
                    InspectNode(childRt, warnings);
                }
            }
        }

        private static void CheckSiblingOverlaps(RectTransform parent, List<string> warnings)
        {
            int count = parent.childCount;
            for (int i = 0; i < count; i++)
            {
                if (parent.GetChild(i) is not RectTransform a || !a.gameObject.activeSelf) continue;
                var leA = a.GetComponent<LayoutElement>();
                if (leA != null && leA.ignoreLayout) continue;
                if (a.rect.width <= 0.5f || a.rect.height <= 0.5f) continue;

                a.GetWorldCorners(CornersA);
                Rect rectA = WorldCornersToRect(CornersA);

                for (int j = i + 1; j < count; j++)
                {
                    if (parent.GetChild(j) is not RectTransform b || !b.gameObject.activeSelf) continue;
                    var leB = b.GetComponent<LayoutElement>();
                    if (leB != null && leB.ignoreLayout) continue;
                    if (b.rect.width <= 0.5f || b.rect.height <= 0.5f) continue;

                    b.GetWorldCorners(CornersB);
                    Rect rectB = WorldCornersToRect(CornersB);

                    float overlapX = Mathf.Min(rectA.xMax, rectB.xMax) - Mathf.Max(rectA.xMin, rectB.xMin);
                    float overlapY = Mathf.Min(rectA.yMax, rectB.yMax) - Mathf.Max(rectA.yMin, rectB.yMin);
                    if (overlapX > 1.0f && overlapY > 1.0f)
                    {
                        warnings.Add($"SiblingOverlap ({overlapX:F1}x{overlapY:F1}) between '{a.name}' and '{b.name}' under {GetPath(parent)}");
                    }
                }
            }
        }

        private static Rect WorldCornersToRect(Vector3[] corners)
        {
            float minX = corners[0].x;
            float minY = corners[0].y;
            float maxX = corners[2].x;
            float maxY = corners[2].y;
            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        private static bool IsIgnoredZeroSizeNode(string name)
        {
            return name == "Caret" || name == "Placeholder" || name == "Text Area";
        }

        private static string GetPath(Transform tf)
        {
            var sb = new StringBuilder(tf.name);
            Transform? cur = tf.parent;
            int depth = 0;
            while (cur != null && depth < 5)
            {
                sb.Insert(0, cur.name + "/");
                cur = cur.parent;
                depth++;
            }
            return sb.ToString();
        }
    }
}
