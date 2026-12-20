using System.Collections.Generic;
using UnityEngine;
using VikingLib.Combat;

namespace VikingLib.Stats
{
    /// <summary>
    /// Synchronizes native Valheim SEMan active status effects into commutative 3-tier declarative tokens.
    /// Eliminates vanilla's order-of-application pathology (e.g. Rested + Wet giving 1.70 vs 1.85).
    /// </summary>
    public static class VanillaStatusEffectAdapter
    {
        public static readonly object StatusEffectOwnerKey = new();

        /// <summary>
        /// Scans active status effects on the character's SEMan, synchronizing active 3-tier tokens.
        /// </summary>
        public static void SyncStatusEffects(Character character)
        {
            if (character == null) return;

            CharacterStatManager.RemoveModifiersByOwner(character, StatusEffectOwnerKey);

            var seman = character.GetSEMan();
            if (seman == null) return;

            var activeEffects = seman.GetStatusEffects();
            if (activeEffects == null) return;

            for (int i = 0; i < activeEffects.Count; i++)
            {
                var effect = activeEffects[i];
                if (effect is not SE_Stats se) continue;

                string seName = string.IsNullOrEmpty(se.m_name) ? se.GetType().Name : se.m_name;

                // 1. Regeneration Multipliers:
                //    Positive buffs (> 1.0) normalize into Tier 2 Additive % (mult - 1.0).
                //    Penalties (< 1.0, e.g. Tasty Mead 0.5x Health Regen) apply as Tier 3 Compounding Multipliers
                //    so they scale multiplicatively with positive regen buffs instead of cancelling additively.
                if (Mathf.Abs(se.m_staminaRegenMultiplier - 1.0f) > 0.0001f)
                {
                    if (se.m_staminaRegenMultiplier > 1.0f)
                        CharacterStatManager.AddModifier(character, StatModifier.Increased(CharacterStatType.StaminaRegen, se.m_staminaRegenMultiplier - 1.0f, seName, null, StatusEffectOwnerKey));
                    else
                        CharacterStatManager.AddModifier(character, StatModifier.Multiplier(CharacterStatType.StaminaRegen, Mathf.Max(0f, se.m_staminaRegenMultiplier), seName, null, StatusEffectOwnerKey));
                }

                if (Mathf.Abs(se.m_eitrRegenMultiplier - 1.0f) > 0.0001f)
                {
                    if (se.m_eitrRegenMultiplier > 1.0f)
                        CharacterStatManager.AddModifier(character, StatModifier.Increased(CharacterStatType.EitrRegen, se.m_eitrRegenMultiplier - 1.0f, seName, null, StatusEffectOwnerKey));
                    else
                        CharacterStatManager.AddModifier(character, StatModifier.Multiplier(CharacterStatType.EitrRegen, Mathf.Max(0f, se.m_eitrRegenMultiplier), seName, null, StatusEffectOwnerKey));
                }

                if (Mathf.Abs(se.m_healthRegenMultiplier - 1.0f) > 0.0001f)
                {
                    if (se.m_healthRegenMultiplier > 1.0f)
                        CharacterStatManager.AddModifier(character, StatModifier.Increased(CharacterStatType.HealthRegen, se.m_healthRegenMultiplier - 1.0f, seName, null, StatusEffectOwnerKey));
                    else
                        CharacterStatManager.AddModifier(character, StatModifier.Multiplier(CharacterStatType.HealthRegen, Mathf.Max(0f, se.m_healthRegenMultiplier), seName, null, StatusEffectOwnerKey));
                }

                // 2. Locomotion Speed Modifiers (Tier 3 Compounding Multipliers on JogSpeed ONLY;
                //    Sprint, Walk, and Crouch inherit JogSpeed so slows multiply cleanly after gear penalties without double-applying)
                if (Mathf.Abs(se.m_speedModifier) > 0.0001f)
                {
                    float speedMult = Mathf.Max(0.05f, 1f + se.m_speedModifier);
                    CharacterStatManager.AddModifier(character,
                        StatModifier.Multiplier(CharacterStatType.JogSpeed, speedMult, seName, null, StatusEffectOwnerKey));
                }

                if (Mathf.Abs(se.m_swimSpeedModifier) > 0.0001f)
                {
                    float swimMult = Mathf.Max(0.05f, 1f + se.m_swimSpeedModifier);
                    CharacterStatManager.AddModifier(character,
                        StatModifier.Multiplier(CharacterStatType.SwimSpeed, swimMult, seName, null, StatusEffectOwnerKey));
                }

                // 3. Carry Weight (Tier 1 Flat)
                if (Mathf.Abs(se.m_addMaxCarryWeight) > 0.0001f)
                {
                    CharacterStatManager.AddModifier(character,
                        StatModifier.Flat(CharacterStats.MaxCarryWeight, se.m_addMaxCarryWeight, seName, null, StatusEffectOwnerKey));
                }

                // 4. Activity Stamina Efficiency Modifiers
                // In vanilla, negative modifiers represent percentage discounts (-0.60 = 60% discount).
                // In VikingLib's Asymptotic Efficiency engine, a percentage discount maps to a Tier 3 Compounding Multiplier:
                // Multiplier = 1 / (1 + modifier).
                // E.g., -60% (-0.60) -> 1 / (1 - 0.60) = 2.50x efficiency multiplier.
                // Effective Cost = Cost / 2.50 = Cost * 0.40 (exact 60% reduction).
                // If modifier is positive (a penalty / cost increase), it also maps cleanly: +50% (+0.50) -> 1 / 1.50 = 0.667x.
                if (Mathf.Abs(se.m_runStaminaDrainModifier) > 0.0001f)
                {
                    float mult = 1f / Mathf.Max(0.01f, 1f + se.m_runStaminaDrainModifier);
                    CharacterStatManager.AddModifier(character,
                        StatModifier.Multiplier(CharacterStatType.SprintEfficiency, mult, seName, null, StatusEffectOwnerKey));
                }

                if (Mathf.Abs(se.m_jumpStaminaUseModifier) > 0.0001f)
                {
                    float mult = 1f / Mathf.Max(0.01f, 1f + se.m_jumpStaminaUseModifier);
                    CharacterStatManager.AddModifier(character,
                        StatModifier.Multiplier(CharacterStatType.JumpEfficiency, mult, seName, null, StatusEffectOwnerKey));
                }

                if (Mathf.Abs(se.m_dodgeStaminaUseModifier) > 0.0001f)
                {
                    float mult = 1f / Mathf.Max(0.01f, 1f + se.m_dodgeStaminaUseModifier);
                    CharacterStatManager.AddModifier(character,
                        StatModifier.Multiplier(CharacterStatType.DodgeEfficiency, mult, seName, null, StatusEffectOwnerKey));
                }

                if (Mathf.Abs(se.m_attackStaminaUseModifier) > 0.0001f)
                {
                    float mult = 1f / Mathf.Max(0.01f, 1f + se.m_attackStaminaUseModifier);
                    CharacterStatManager.AddModifier(character,
                        StatModifier.Multiplier(CharacterStatType.AttackStaminaEfficiency, mult, seName, null, StatusEffectOwnerKey));
                }

                if (Mathf.Abs(se.m_blockStaminaUseModifier) > 0.0001f)
                {
                    float mult = 1f / Mathf.Max(0.01f, 1f + se.m_blockStaminaUseModifier);
                    CharacterStatManager.AddModifier(character,
                        StatModifier.Multiplier(CharacterStatType.BlockStaminaEfficiency, mult, seName, null, StatusEffectOwnerKey));
                }

                // Flat block stamina modification: map -discount to efficiency
                if (Mathf.Abs(se.m_blockStaminaUseFlatValue) > 0.0001f)
                {
                    float eff = -se.m_blockStaminaUseFlatValue / 10f;
                    CharacterStatManager.AddModifier(character,
                        StatModifier.Increased(CharacterStats.BlockStaminaEfficiency, eff, seName, null, StatusEffectOwnerKey));
                }

                if (Mathf.Abs(se.m_sneakStaminaUseModifier) > 0.0001f)
                {
                    float mult = 1f / Mathf.Max(0.01f, 1f + se.m_sneakStaminaUseModifier);
                    CharacterStatManager.AddModifier(character,
                        StatModifier.Multiplier(CharacterStatType.SneakEfficiency, mult, seName, null, StatusEffectOwnerKey));
                }

                if (Mathf.Abs(se.m_swimStaminaUseModifier) > 0.0001f)
                {
                    float mult = 1f / Mathf.Max(0.01f, 1f + se.m_swimStaminaUseModifier);
                    CharacterStatManager.AddModifier(character,
                        StatModifier.Multiplier(CharacterStatType.SwimEfficiency, mult, seName, null, StatusEffectOwnerKey));
                }
            }
        }
    }
}
