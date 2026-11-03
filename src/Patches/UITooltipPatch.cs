using System;
using HarmonyLib;
using UnityEngine;

namespace VikingLib.Patches
{
    /// <summary>
    /// Defensive patch for UITooltip.OnHoverStart to prevent
    /// "ArgumentException: The Object you want to instantiate is null"
    /// when hovering UI elements that lack an explicitly assigned m_tooltipPrefab.
    /// </summary>
    [HarmonyPatch(typeof(UITooltip), nameof(UITooltip.OnHoverStart))]
    public static class UITooltipPatch
    {
        private static GameObject? s_fallbackPrefab;

        [HarmonyPrefix]
        public static bool Prefix(UITooltip __instance, GameObject go)
        {
            if (__instance == null) return false;

            // If no text or topic, OnHoverStart simply hides tooltip and returns
            bool hasText = !string.IsNullOrEmpty(__instance.m_text) || !string.IsNullOrEmpty(__instance.m_topic);
            if (!hasText) return true;

            // Check if static m_tooltip is currently alive
            var tooltipGO = AccessTools.Field(typeof(UITooltip), "m_tooltip")?.GetValue(null) as GameObject;
            bool hasActiveTooltip = tooltipGO != null && tooltipGO;

            // If m_tooltip is not alive, OnHoverStart MUST instantiate m_tooltipPrefab.
            // Therefore, m_tooltipPrefab MUST be non-null and alive!
            if (!hasActiveTooltip)
            {
                if (__instance.m_tooltipPrefab == null || !__instance.m_tooltipPrefab)
                {
                    // Try fallback
                    if (s_fallbackPrefab == null || !s_fallbackPrefab)
                    {
                        s_fallbackPrefab = ResolveLiveTooltipPrefab();
                    }

                    if (s_fallbackPrefab != null && s_fallbackPrefab)
                    {
                        __instance.m_tooltipPrefab = s_fallbackPrefab;
                    }
                    else
                    {
                        // No valid prefab exists to instantiate.
                        // ABORT OnHoverStart to prevent ArgumentException: The Object you want to instantiate is null.
                        return false;
                    }
                }
            }

            // Cache valid prefab for future fallbacks
            if (__instance.m_tooltipPrefab != null && __instance.m_tooltipPrefab && (s_fallbackPrefab == null || !s_fallbackPrefab))
            {
                s_fallbackPrefab = __instance.m_tooltipPrefab;
            }

            return true;
        }

        private static GameObject? ResolveLiveTooltipPrefab()
        {
            try
            {
                if (InventoryGui.instance?.m_craftButton != null)
                {
                    var craftTooltip = InventoryGui.instance.m_craftButton.GetComponent<UITooltip>();
                    if (craftTooltip != null && craftTooltip.m_tooltipPrefab != null && craftTooltip.m_tooltipPrefab)
                    {
                        return craftTooltip.m_tooltipPrefab;
                    }
                }

                var candidates = UnityEngine.Object.FindObjectsByType<UITooltip>(FindObjectsSortMode.None);
                foreach (var c in candidates)
                {
                    if (c != null && c.m_tooltipPrefab != null && c.m_tooltipPrefab)
                    {
                        return c.m_tooltipPrefab;
                    }
                }
            }
            catch
            {
                // Ignore any lookup errors during scene transitions
            }

            return null;
        }
    }
}
