#nullable enable
using System;
using VikingLib.Equipment;

namespace VikingLib.Stats
{
    /// <summary>
    /// Shared, reusable runtime predicates for conditional <see cref="StatModifier"/>s.
    /// </summary>
    public static class StatConditions
    {
        /// <summary>
        /// True when the character is standing still (velocity squared magnitude &lt; 0.05).
        /// </summary>
        public static bool IsStandingStill(Character? character) =>
            character != null && character.GetVelocity().sqrMagnitude < 0.05f;

        /// <summary>
        /// Returns a predicate that is true when a player's carried weight is strictly below
        /// <paramref name="fraction"/> (e.g. 0.50f for 50%) of their max carry weight.
        /// </summary>
        public static Func<Character, bool> IsBelowCarryWeightPercent(float fraction) =>
            character => character is Player player
                && player.GetInventory() != null
                && player.GetInventory().GetTotalWeight() < player.GetMaxCarryWeight() * fraction;

        /// <summary>
        /// Returns a predicate that is true when the character's health percentage is strictly below
        /// <paramref name="fraction"/> (e.g. 0.40f for 40%).
        /// </summary>
        public static Func<Character, bool> IsBelowHealthPercent(float fraction) =>
            character => character != null && character.GetHealthPercentage() < fraction;

        /// <summary>
        /// Returns a predicate that is true when a player's stamina percentage is strictly below
        /// <paramref name="fraction"/> (e.g. 0.50f for 50%).
        /// </summary>
        public static Func<Character, bool> IsBelowStaminaPercent(float fraction) =>
            character => character is Player player && player.GetStaminaPercentage() < fraction;

        public static Func<Character, bool> IsWielding<TArchetype>() where TArchetype : ItemArchetype =>
            character => character is Humanoid humanoid && EquipmentRegistry.Is<TArchetype>(humanoid.GetCurrentWeapon());

        public static Func<Character, bool> IsWieldingFamily(string familyId) =>
            character => character is Humanoid humanoid && EquipmentRegistry.IsFamily(humanoid.GetCurrentWeapon(), familyId);

        public static Func<Character, bool> HasEquipped<TArchetype>() where TArchetype : ItemArchetype =>
            character =>
            {
                if (character is not Humanoid humanoid) return false;
                var items = CharacterStatsHelper.GetEquippedItems(humanoid);
                for (int i = 0; i < items.Count; i++)
                {
                    if (EquipmentRegistry.Is<TArchetype>(items[i])) return true;
                }
                return false;
            };

        public static Func<Character, bool> HasEquippedTag(string tag) =>
            character =>
            {
                if (character is not Humanoid humanoid) return false;
                var items = CharacterStatsHelper.GetEquippedItems(humanoid);
                for (int i = 0; i < items.Count; i++)
                {
                    if (EquipmentRegistry.HasTag(items[i], tag)) return true;
                }
                return false;
            };
    }
}
