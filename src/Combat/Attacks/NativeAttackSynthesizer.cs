#nullable enable
using System;

namespace VikingLib.Combat.Attacks
{
    /// <summary>
    /// Pure-C# projection of the native Valheim <c>Attack</c> component fields required to synthesize
    /// an authentic vanilla <see cref="WeaponAttackProfile"/>. Zero Unity dependencies so both runtime
    /// (<c>WeaponAttackRegistry</c>) and offline tools (<c>TooltipPreviewer</c>) share the exact same logic.
    /// </summary>
    public struct NativeAttackData
    {
        public int AttackType { get; set; }
        public string AttackAnimation { get; set; }
        public int AttackChainLevels { get; set; }
        public float DamageMultiplier { get; set; }
        public float LastChainDamageMultiplier { get; set; }
        public bool LowerDamagePerHit { get; set; }
        public bool MultiHit { get; set; }

        /// <summary>
        /// True when this attack represents a real, executable attack (non-None type and non-empty animation).
        /// Matches Valheim's <c>ItemDrop.ItemData.HaveSecondaryAttack()</c>.
        /// </summary>
        public readonly bool IsValidAttack => AttackType != 3 && !string.IsNullOrWhiteSpace(AttackAnimation);
    }

    /// <summary>
    /// Single-source-of-truth vanilla <see cref="WeaponAttackProfile"/> synthesizer.
    /// Reads directly from native prefab <c>Attack</c> fields (<c>m_lowerDamagePerHit</c>,
    /// <c>m_lastChainDamageMultiplier</c>, <c>m_damageMultiplier</c>, <c>m_attackChainLevels</c>,
    /// <c>m_multiHit</c>) instead of hand-coded guesses.
    /// </summary>
    public static class NativeAttackSynthesizer
    {
        public const float DefaultMultitargetCleave = 0.375f;

        public static WeaponAttackProfile Synthesize(
            NativeAttackData? primary,
            NativeAttackData? secondary,
            bool primaryIsRanged,
            bool secondaryIsRanged,
            bool allowSecondary = true)
        {
            var profile = new WeaponAttackProfile();

            if (primary.HasValue && primary.Value.AttackType != 3)
            {
                var p = primary.Value;
                bool isProj = primaryIsRanged || p.AttackType is 2 or 5;
                float baseMult = p.DamageMultiplier > 0.01f ? p.DamageMultiplier : 1.0f;
                float cleave = isProj ? 0f : ComputeMeleeCleave(p);

                // Ranged/projectile attacks do not execute melee combo chains
                int chainLevels = isProj ? 1 : Math.Max(1, p.AttackChainLevels);
                if (chainLevels > 1)
                {
                    float finisherMult = p.LastChainDamageMultiplier > 0.01f ? p.LastChainDamageMultiplier : baseMult;
                    for (int i = 1; i < chainLevels; i++)
                    {
                        profile.AddStep($"primary_{i}", baseMult, cleave);
                    }
                    profile.AddStep($"primary_{chainLevels}", finisherMult, cleave);
                }
                else
                {
                    profile.AddStep("primary_1", baseMult, cleave);
                }

                if (isProj)
                {
                    profile.Steps["primary_1"].IsRanged = true;
                }
            }
            else
            {
                profile.AddStep("primary_1", 1.0f, primaryIsRanged ? 0f : DefaultMultitargetCleave);
            }

            if (allowSecondary && secondary.HasValue && secondary.Value.IsValidAttack)
            {
                var s = secondary.Value;
                bool secIsProj = secondaryIsRanged || s.AttackType is 2 or 5;
                float secMult = s.DamageMultiplier > 0.01f ? s.DamageMultiplier : 1.0f;
                float secCleave = secIsProj ? 0f : ComputeMeleeCleave(s);
                profile.AddStep("secondary", secMult, secCleave);
                if (secIsProj)
                {
                    profile.Steps["secondary"].IsRanged = true;
                }
            }

            return profile;
        }

        private static float ComputeMeleeCleave(NativeAttackData atk)
        {
            if (!atk.MultiHit) return 0f;
            return atk.LowerDamagePerHit ? DefaultMultitargetCleave : 1.0f;
        }
    }
}
