using System;
using System.Collections.Generic;
using UnityEngine;

namespace VikingLib.Stats
{
    /// <summary>
    /// Central registry for non-destructive <see cref="IFoodBaseModifier"/> hooks.
    /// Evaluates effective base food health, stamina, eitr, and regen values on demand
    /// without mutating shared <see cref="ItemDrop.ItemData.SharedData"/> prefabs.
    /// </summary>
    public static class FoodModifierRegistry
    {
        private readonly struct ModifierEntry
        {
            public readonly IFoodBaseModifier Modifier;
            public readonly int Priority;

            public ModifierEntry(IFoodBaseModifier modifier, int priority)
            {
                Modifier = modifier;
                Priority = priority;
            }
        }

        private static readonly List<ModifierEntry> _entries = new();

        /// <summary>
        /// True when at least one <see cref="IFoodBaseModifier"/> is registered.
        /// When false, all food calculations bypass modification with zero overhead.
        /// </summary>
        public static bool HasModifiers => _entries.Count > 0;

        /// <summary>
        /// Registers a food base stat modifier. Lower priority values execute first.
        /// Re-registering the same instance updates its priority.
        /// </summary>
        public static void Register(IFoodBaseModifier modifier, int priority = 0)
        {
            if (modifier == null) return;

            for (int i = 0; i < _entries.Count; i++)
            {
                if (ReferenceEquals(_entries[i].Modifier, modifier))
                {
                    _entries[i] = new ModifierEntry(modifier, priority);
                    SortEntries();
                    return;
                }
            }

            _entries.Add(new ModifierEntry(modifier, priority));
            SortEntries();
        }

        /// <summary>
        /// Unregisters a previously registered modifier instance.
        /// </summary>
        public static bool Unregister(IFoodBaseModifier modifier)
        {
            if (modifier == null) return false;

            for (int i = 0; i < _entries.Count; i++)
            {
                if (ReferenceEquals(_entries[i].Modifier, modifier))
                {
                    _entries.RemoveAt(i);
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Removes all registered food modifiers.
        /// </summary>
        public static void Clear()
        {
            _entries.Clear();
        }

        /// <summary>
        /// Evaluates the effective base food stats for <paramref name="item"/> without mutating <c>m_shared</c>.
        /// When no modifiers are registered, outputs are 100% identical to vanilla <c>m_shared</c> values.
        /// </summary>
        public static void EvaluateBaseValues(
            ItemDrop.ItemData? item,
            out float health,
            out float stamina,
            out float eitr,
            out float regen)
        {
            var shared = item?.m_shared;
            if (shared == null)
            {
                health = 0f;
                stamina = 0f;
                eitr = 0f;
                regen = 0f;
                return;
            }

            health = shared.m_food;
            stamina = shared.m_foodStamina;
            eitr = shared.m_foodEitr;
            regen = shared.m_foodRegen;

            int count = _entries.Count;
            if (count == 0) return;

            for (int i = 0; i < count; i++)
            {
                try
                {
                    _entries[i].Modifier.ModifyFoodBase(item!, ref health, ref stamina, ref eitr, ref regen);
                }
                catch (Exception ex)
                {
                    VikingLibPlugin.Log?.LogWarning($"[FoodModifierRegistry] Modifier '{_entries[i].Modifier.GetType().Name}' threw an exception: {ex.Message}");
                }
            }

            if (health < 0f) health = 0f;
            if (stamina < 0f) stamina = 0f;
            if (eitr < 0f) eitr = 0f;
            if (regen < 0f) regen = 0f;
        }

        private static void SortEntries()
        {
            _entries.Sort((a, b) => a.Priority.CompareTo(b.Priority));
        }
    }
}
