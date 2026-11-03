using System;
using UnityEngine;

namespace VikingLib.Combat
{
    /// <summary>
    /// Utility methods for inspecting and classifying environmental destructible targets (trees, logs, mining deposits).
    /// </summary>
    public static class EnvironmentalTargetHelper
    {
        /// <summary>
        /// Determines if the provided destructible entity is a felled tree or log segment.
        /// Differentiates fallen logs (TreeLog, static old logs) from standing trees (TreeBase) and stumps (Destructible).
        /// </summary>
        public static bool IsFelledTree(IDestructible? target)
        {
            if (target == null) return false;
            if (target is TreeLog) return true;
            if (target is Component comp)
            {
                if (comp.GetComponentInParent<TreeLog>() != null) return true;
                if (comp is Destructible d && d.m_destructibleType == DestructibleType.Tree)
                {
                    if (d.gameObject.name.IndexOf("log", StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Determines if the provided GameObject or child collider belongs to a felled tree or log segment.
        /// </summary>
        public static bool IsFelledTree(GameObject? go)
        {
            if (go == null) return false;
            if (go.GetComponentInParent<TreeLog>() != null) return true;
            var d = go.GetComponentInParent<Destructible>();
            if (d != null && d.m_destructibleType == DestructibleType.Tree)
            {
                if (d.gameObject.name.IndexOf("log", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Determines if the provided collider belongs to a felled tree or log segment.
        /// </summary>
        public static bool IsFelledTree(Collider? collider)
        {
            if (collider == null) return false;
            return IsFelledTree(collider.gameObject);
        }

        /// <summary>
        /// Determines if the current DamageContext targets a felled tree or log segment.
        /// </summary>
        public static bool IsFelledTree(DamageContext? ctx)
        {
            if (ctx == null) return false;
            if (ctx.DestructibleTarget != null && IsFelledTree(ctx.DestructibleTarget)) return true;
            if (ctx.Hit?.m_hitCollider != null && IsFelledTree(ctx.Hit.m_hitCollider)) return true;
            return false;
        }
    }
}
