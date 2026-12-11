#nullable enable
namespace VikingLib.Prefabs
{
    /// <summary>
    /// Immutable baseline snapshot of mutable <see cref="Attack"/> fields.
    /// </summary>
    internal sealed class AttackSnapshot
    {
        public string AttackAnimation { get; }
        public Attack.AttackType AttackType { get; }
        public bool HitTerrain { get; }
        public float AttackStamina { get; }
        public float SpeedFactor { get; }
        public float SpeedFactorRotation { get; }
        public float DamageMultiplier { get; }
        public float ForceMultiplier { get; }
        public float StaggerMultiplier { get; }
        public float AttackRange { get; }
        public float AttackHeight { get; }
        public float AttackAngle { get; }
        public float AttackRayWidth { get; }
        public bool LowerDamagePerHit { get; }
        public bool MultiHit { get; }

        private AttackSnapshot(Attack a)
        {
            AttackAnimation = a.m_attackAnimation;
            AttackType = a.m_attackType;
            HitTerrain = a.m_hitTerrain;
            AttackStamina = a.m_attackStamina;
            SpeedFactor = a.m_speedFactor;
            SpeedFactorRotation = a.m_speedFactorRotation;
            DamageMultiplier = a.m_damageMultiplier;
            ForceMultiplier = a.m_forceMultiplier;
            StaggerMultiplier = a.m_staggerMultiplier;
            AttackRange = a.m_attackRange;
            AttackHeight = a.m_attackHeight;
            AttackAngle = a.m_attackAngle;
            AttackRayWidth = a.m_attackRayWidth;
            LowerDamagePerHit = a.m_lowerDamagePerHit;
            MultiHit = a.m_multiHit;
        }

        public static AttackSnapshot? Capture(Attack? a) => a != null ? new AttackSnapshot(a) : null;

        public void Restore(Attack a)
        {
            a.m_attackAnimation = AttackAnimation;
            a.m_attackType = AttackType;
            a.m_hitTerrain = HitTerrain;
            a.m_attackStamina = AttackStamina;
            a.m_speedFactor = SpeedFactor;
            a.m_speedFactorRotation = SpeedFactorRotation;
            a.m_damageMultiplier = DamageMultiplier;
            a.m_forceMultiplier = ForceMultiplier;
            a.m_staggerMultiplier = StaggerMultiplier;
            a.m_attackRange = AttackRange;
            a.m_attackHeight = AttackHeight;
            a.m_attackAngle = AttackAngle;
            a.m_attackRayWidth = AttackRayWidth;
            a.m_lowerDamagePerHit = LowerDamagePerHit;
            a.m_multiHit = MultiHit;
        }
    }

    /// <summary>
    /// Immutable baseline snapshot of mutable <see cref="ItemDrop.ItemData.SharedData"/> fields.
    /// </summary>
    internal sealed class PrefabSnapshot
    {
        public float MovementModifier { get; }
        public AttackSnapshot? PrimaryAttack { get; }
        public AttackSnapshot? SecondaryAttack { get; }
        public bool HadSecondaryAttack { get; }

        private PrefabSnapshot(ItemDrop.ItemData.SharedData shared)
        {
            MovementModifier = shared.m_movementModifier;
            PrimaryAttack = AttackSnapshot.Capture(shared.m_attack);
            SecondaryAttack = AttackSnapshot.Capture(shared.m_secondaryAttack);
            HadSecondaryAttack = shared.m_secondaryAttack != null;
        }

        public static PrefabSnapshot Capture(ItemDrop.ItemData.SharedData shared) => new(shared);

        public void Restore(ItemDrop.ItemData.SharedData shared)
        {
            shared.m_movementModifier = MovementModifier;
            if (PrimaryAttack != null && shared.m_attack != null)
            {
                PrimaryAttack.Restore(shared.m_attack);
            }
            if (HadSecondaryAttack)
            {
                if (shared.m_secondaryAttack == null)
                {
                    shared.m_secondaryAttack = new Attack();
                }
                SecondaryAttack?.Restore(shared.m_secondaryAttack);
            }
            else
            {
                shared.m_secondaryAttack = null;
            }
        }
    }
}
