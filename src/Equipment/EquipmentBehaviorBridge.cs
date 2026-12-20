#nullable enable
using System.Linq;
using VikingLib.Combat;
using VikingLib.Combat.Attacks;
using VikingLib.UI.Tooltip;

namespace VikingLib.Equipment
{
    /// <summary>
    /// Bridges <see cref="EquipmentRegistry"/> archetype virtual methods into
    /// <see cref="DamagePipeline"/> and <see cref="TooltipEngine"/>.
    /// </summary>
    internal static class EquipmentBehaviorBridge
    {
        public static void Init()
        {
            DamagePipeline.RegisterHandler(DamagePhase.AttackerModifiers, priority: 90, ctx =>
            {
                if (!WeaponAttackRegistry.TryGetHitAttack(ctx.Hit, out var atkInfo) || atkInfo?.Weapon == null) return;
                if (EquipmentRegistry.Resolve(atkInfo.Weapon) is WieldableArchetype wieldable)
                {
                    wieldable.OnAttackerModifiers(ctx, atkInfo);
                }
            });

            DamagePipeline.OnParry += (defender, attacker, hit) =>
            {
                if (defender is not Humanoid humanoid) return;
                var weapon = humanoid.GetCurrentWeapon();
                if (EquipmentRegistry.Resolve(weapon) is WieldableArchetype wieldable)
                {
                    wieldable.OnParry(humanoid, attacker, hit);
                }
            };

            TooltipEngine.RegisterLineProvider((item, player) =>
            {
                if (item == null) return null;
                var arch = EquipmentRegistry.Resolve(item);
#pragma warning disable CS0618
                var lines = arch?.GetTooltipLines(item, player);
#pragma warning restore CS0618
                if (lines == null) return null;
                var arr = lines as string[] ?? lines.ToArray();
                return arr.Length > 0 ? arr : null;
            }, priority: 110);
        }
    }
}
