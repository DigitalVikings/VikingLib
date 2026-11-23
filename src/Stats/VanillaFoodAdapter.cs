using System.Collections.Generic;
using UnityEngine;

namespace VikingLib.Stats
{
    /// <summary>
    /// Synchronizes active player foods into declarative Tier 1 Flat tokens on MaxHealth,
    /// MaxStamina, MaxEitr, and HealthRegen, applying Food Effectiveness multipliers.
    /// </summary>
    public static class VanillaFoodAdapter
    {
        public static readonly object FoodOwnerKey = new();

        /// <summary>
        /// Scans active foods on the player and synchronizes 3-Tier flat tokens.
        /// </summary>
        public static void SyncFood(Player? player)
        {
            if (player == null) return;

            CharacterStatManager.RemoveModifiersByOwner(player, FoodOwnerKey);

            var foods = player.GetFoods();
            if (foods == null || foods.Count == 0) return;

            // Fetch the 4 food effectiveness multipliers (Tier 2 additive %, default 1.0x)
            float hpEff = CharacterStatManager.GetStat(player, CharacterStatType.FoodHealthEffectiveness);
            float regenEff = CharacterStatManager.GetStat(player, CharacterStatType.FoodHealthRegenEffectiveness);
            float stamEff = CharacterStatManager.GetStat(player, CharacterStatType.FoodStaminaEffectiveness);
            float eitrEff = CharacterStatManager.GetStat(player, CharacterStatType.FoodEitrEffectiveness);

            bool hasBaseModifiers = FoodModifierRegistry.HasModifiers;

            for (int i = 0; i < foods.Count; i++)
            {
                var food = foods[i];
                if (food == null) continue;

                var shared = food.m_item?.m_shared;
                string foodName = shared?.m_name ?? "Food";
                if (foodName.StartsWith("$"))
                {
                    foodName = Localization.instance != null ? Localization.instance.Localize(foodName) : foodName;
                }

                // Preserve Valheim's exact live decay ratio (including fallback when Player.Load hasn't run UpdateFood yet)
                float fallbackDecay = (shared != null && shared.m_foodBurnTime > 0.001f)
                    ? Mathf.Pow(Mathf.Clamp01(food.m_time / shared.m_foodBurnTime), 0.3f)
                    : 1f;

                float liveHealth = (food.m_time > 0.0001f && food.m_health <= 0.0001f && shared != null && shared.m_food > 0.0001f)
                    ? shared.m_food * fallbackDecay
                    : food.m_health;
                float liveStamina = (food.m_time > 0.0001f && food.m_stamina <= 0.0001f && shared != null && shared.m_foodStamina > 0.0001f)
                    ? shared.m_foodStamina * fallbackDecay
                    : food.m_stamina;
                float liveEitr = (food.m_time > 0.0001f && food.m_eitr <= 0.0001f && shared != null && shared.m_foodEitr > 0.0001f)
                    ? shared.m_foodEitr * fallbackDecay
                    : food.m_eitr;
                float liveRegen = shared != null ? shared.m_foodRegen : 0f;

                if (hasBaseModifiers && shared != null)
                {
                    FoodModifierRegistry.EvaluateBaseValues(
                        food.m_item,
                        out float modBaseHp,
                        out float modBaseStam,
                        out float modBaseEitr,
                        out float modBaseRegen);

                    float hpDecay = shared.m_food > 0.0001f
                        ? (food.m_time > 0.0001f && food.m_health <= 0.0001f ? fallbackDecay : Mathf.Max(0f, food.m_health / shared.m_food))
                        : fallbackDecay;
                    float stamDecay = shared.m_foodStamina > 0.0001f
                        ? (food.m_time > 0.0001f && food.m_stamina <= 0.0001f ? fallbackDecay : Mathf.Max(0f, food.m_stamina / shared.m_foodStamina))
                        : fallbackDecay;
                    float eitrDecay = shared.m_foodEitr > 0.0001f
                        ? (food.m_time > 0.0001f && food.m_eitr <= 0.0001f ? fallbackDecay : Mathf.Max(0f, food.m_eitr / shared.m_foodEitr))
                        : fallbackDecay;

                    liveHealth = modBaseHp * hpDecay;
                    liveStamina = modBaseStam * stamDecay;
                    liveEitr = modBaseEitr * eitrDecay;
                    liveRegen = modBaseRegen;
                }

                // 1. Health flat bonus
                float flatHp = liveHealth * hpEff;
                if (flatHp > 0.01f)
                {
                    CharacterStatManager.AddModifier(player,
                        StatModifier.Flat(CharacterStats.MaxHealth, flatHp, foodName, null, FoodOwnerKey));
                }

                // 2. Stamina flat bonus
                float flatStam = liveStamina * stamEff;
                if (flatStam > 0.01f)
                {
                    CharacterStatManager.AddModifier(player,
                        StatModifier.Flat(CharacterStats.MaxStamina, flatStam, foodName, null, FoodOwnerKey));
                }

                // 3. Eitr flat bonus
                float flatEitr = liveEitr * eitrEff;
                if (flatEitr > 0.01f)
                {
                    CharacterStatManager.AddModifier(player,
                        StatModifier.Flat(CharacterStats.MaxEitr, flatEitr, foodName, null, FoodOwnerKey));
                }

                // 4. Continuous health regeneration flat bonus (converted from vanilla 10s pulse rate to HP/sec)
                if (liveRegen > 0.001f)
                {
                    float flatRegen = (liveRegen / 10.0f) * regenEff;
                    CharacterStatManager.AddModifier(player,
                        StatModifier.Flat(CharacterStats.HealthRegen, flatRegen, foodName, null, FoodOwnerKey));
                }
            }
        }
    }
}
