#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;
using VikingLib.Combat;
using VikingLib.Combat.Attacks;
using VikingLib.Combat.Stagger;
using VikingLib.Configuration;
using VikingLib.Equipment;
using VikingLib.Equipment.Definitions;
using VikingLib.Stats;
using VikingLib.UI.Tooltip.Model;

namespace VikingLib.UI.Tooltip
{
    /// <summary>
    /// Central ordered pipeline that builds a <see cref="TooltipDocument"/> for any
    /// <see cref="ItemDrop.ItemData"/> via <see cref="EquipmentRegistry"/> and enriches it
    /// through all registered <see cref="ITooltipContributor"/>s.
    /// </summary>
    public static class TooltipDocumentPipeline
    {
        private static readonly object _lock = new();
        private static readonly List<ITooltipContributor> _contributors = new();
        private static ITooltipContributor[] _snapshot = Array.Empty<ITooltipContributor>();

        /// <summary>
        /// Registers an <see cref="ITooltipContributor"/> in priority order (lower <see cref="ITooltipContributor.Priority"/> runs first).
        /// </summary>
        public static void RegisterContributor(ITooltipContributor contributor)
        {
            if (contributor == null) return;

            lock (_lock)
            {
                for (int i = 0; i < _contributors.Count; i++)
                {
                    if (ReferenceEquals(_contributors[i], contributor))
                    {
                        _contributors.Sort((a, b) => a.Priority.CompareTo(b.Priority));
                        _snapshot = _contributors.ToArray();
                        return;
                    }
                }

                _contributors.Add(contributor);
                _contributors.Sort((a, b) => a.Priority.CompareTo(b.Priority));
                _snapshot = _contributors.ToArray();
            }
        }

        /// <summary>
        /// Unregisters a previously registered <see cref="ITooltipContributor"/>.
        /// </summary>
        public static bool UnregisterContributor(ITooltipContributor contributor)
        {
            if (contributor == null) return false;

            lock (_lock)
            {
                bool removed = _contributors.Remove(contributor);
                if (removed)
                {
                    _snapshot = _contributors.ToArray();
                }
                return removed;
            }
        }

        /// <summary>
        /// Builds and enriches a <see cref="TooltipDocument"/> for <paramref name="item"/> exclusively through
        /// VikingLib's class-based <see cref="ItemDatabase"/> (no raw vanilla prefab leakage).
        /// Returns <c>null</c> if the item is not implemented in <see cref="ItemDatabase"/>.
        /// </summary>
        public static TooltipDocument? BuildDocument(
            ItemDrop.ItemData? item,
            Player? player,
            bool isExtended,
            int? stackOverride = null,
            int? qualityOverride = null)
        {
            if (item?.m_shared == null) return null;

            string? prefabName = item.m_dropPrefab != null ? item.m_dropPrefab.name : null;
            if (!ItemDatabase.TryGet(prefabName, item.m_shared.m_name, out ItemDefinition def))
            {
                return null;
            }

            ItemArchetype? archetype = EquipmentRegistry.Resolve(item);
            ItemRuntimeState state = BuildLiveRuntimeState(def, item, player, stackOverride, qualityOverride);
            TooltipDocument doc = def.BuildTooltip(state);

            ITooltipContributor[] contributors = _snapshot;
            if (contributors.Length > 0)
            {
                string subjectId = !string.IsNullOrEmpty(prefabName) ? prefabName! : def.PrefabId;

                var ctx = new TooltipContext(
                    subject: item,
                    subjectKind: ResolveSubjectKind(def),
                    subjectId: subjectId,
                    isExtended: isExtended)
                    .WithMetadata("player", player)
                    .WithMetadata("archetype", archetype)
                    .WithMetadata("definition", def)
                    .WithMetadata("stackOverride", stackOverride)
                    .WithMetadata("qualityOverride", qualityOverride);

                for (int i = 0; i < contributors.Length; i++)
                {
                    var contributor = contributors[i];
                    try
                    {
                        if (contributor.CanContribute(ctx))
                        {
                            contributor.Contribute(doc, ctx);
                        }
                    }
                    catch (Exception ex)
                    {
                        VikingLibPlugin.Log?.LogWarning(
                            $"[TooltipDocumentPipeline] Contributor '{contributor.GetType().Name}' failed: {ex.Message}");
                    }
                }
            }

            if (doc.HasExtendedContent())
            {
                if (string.IsNullOrEmpty(doc.Footer.Hint))
                {
                    doc.Footer.Hint = "[Alt] Details";
                }
            }
            else
            {
                doc.Footer.Hint = null;
            }

            return doc;
        }

        private static ItemRuntimeState BuildLiveRuntimeState(
            ItemDefinition def,
            ItemDrop.ItemData item,
            Player? player,
            int? stackOverride,
            int? qualityOverride)
        {
            int quality = qualityOverride ?? item.m_quality;
            int stack = stackOverride ?? item.m_stack;
            bool teleportable = def.Teleportable || (ZoneSystem.instance != null && ZoneSystem.instance.GetGlobalKey(GlobalKeys.TeleportAll));

            int equippedSetCount = 0;
            if (def.SetSize > 0 && !string.IsNullOrEmpty(def.SetName))
            {
                var inv = (player ?? Player.m_localPlayer)?.GetInventory();
                if (inv != null)
                {
                    var equipped = inv.GetEquippedItems();
                    for (int i = 0; i < equipped.Count; i++)
                    {
                        if (equipped[i]?.m_shared != null &&
                            string.Equals(equipped[i].m_shared.m_setName, def.SetName, StringComparison.Ordinal))
                        {
                            equippedSetCount++;
                        }
                    }
                }
            }

            var state = new ItemRuntimeState
            {
                Quality = quality,
                Stack = stack,
                CurrentDurability = def.UseDurability ? item.m_durability : null,
                Crafter = !string.IsNullOrWhiteSpace(item.m_crafterName) ? item.m_crafterName : null,
                TeleportableOverride = teleportable,
                MovementModifierOverride = item.m_shared.m_movementModifier,
                EquippedSetCount = equippedSetCount,
                WeightOverride = item.GetWeight(stackOverride ?? -1),
                UnitWeightOverride = item.GetWeight(1)
            };

            if (def is WieldableDefinition wieldable)
            {
                float worldLevel = Game.m_worldLevel;
                var scaledBase = wieldable.BaseDamages.ScaledByQuality(wieldable.DamagesPerLevel, quality);
                var baseDmgStruct = ToHitDataDamages(scaledBase, worldLevel);
                var skillType = (Skills.SkillType)wieldable.RawSkillType;

                state.AttackProfileOverride = WeaponAttackRegistry.GetProfile(item);
                state.DamageRangeEvaluator = (stepKey, stepMods) =>
                {
                    DamagePipeline.EvaluatePreviewDamages(
                        player,
                        item,
                        baseDmgStruct,
                        skillType,
                        out var ranges,
                        out _,
                        out _,
                        stepKey);

                    var list = new List<DamageComponentInput>();
                    foreach (var kvp in ranges)
                    {
                        if (kvp.Value.Max <= 0.01f && kvp.Value.Min <= 0.01f) continue;
                        list.Add(new DamageComponentInput(kvp.Key.ToString(), kvp.Value.Min, kvp.Value.Max));
                    }
                    return list;
                };

                if (wieldable.BlockPower > 0f)
                {
                    float skillFactor = player != null ? player.GetSkillFactor(Skills.SkillType.Blocking) : 0f;
                    state.BlockPowerOverride = item.GetBlockPower(quality, skillFactor);
                }

                if (player != null && wieldable.PrimaryAttack != null)
                {
                    if (wieldable.PrimaryAttack.DrawStaminaDrain > 0f)
                    {
                        state.DrawStaminaOverride = CharacterStatManager.GetEffectiveActionCost(
                            wieldable.PrimaryAttack.DrawStaminaDrain, player, CharacterStatType.BowDrawStaminaEfficiency);
                    }
                    if (wieldable.PrimaryAttack.ReloadStaminaDrain > 0f)
                    {
                        state.ReloadStaminaOverride = CharacterStatManager.GetEffectiveActionCost(
                            wieldable.PrimaryAttack.ReloadStaminaDrain, player, CharacterStatType.CrossbowReloadStaminaEfficiency);
                    }
                }
            }
            else if (def is ShieldDefinition shield)
            {
                float skillFactor = player != null ? player.GetSkillFactor(Skills.SkillType.Blocking) : 0f;
                float blockPower = item.GetBlockPower(quality, skillFactor);
                state.BlockPowerOverride = blockPower;

                if (ModConfig.ModEnabled.Value && ModConfig.ShieldPoiseRetaliationEnabled.Value)
                {
                    float blockPoise = blockPower * StaggerManager.GetShieldPoiseMultiplier(item, isParry: false);
                    string poiseBody = $"Block Poise: {blockPoise:0}";
                    if (shield.CanParry && shield.TimedBlockBonus > 1.01f)
                    {
                        float statMult = player != null ? CharacterStatManager.GetStat(player, CharacterStatType.ParryPoiseMultiplier) : 1f;
                        float parryPoise = blockPower * shield.TimedBlockBonus * statMult * StaggerManager.GetShieldPoiseMultiplier(item, isParry: true);
                        poiseBody += $" · Parry Poise: {parryPoise:0}";
                    }
                    state.ShieldPoiseRetaliationBody = poiseBody;
                }
            }

            return state;
        }

        private static HitData.DamageTypes ToHitDataDamages(DamageValues d, float worldLevel)
        {
            float wlBonus = worldLevel > 0f ? worldLevel * Game.instance.m_worldLevelGearBaseDamage : 0f;
            var res = new HitData.DamageTypes
            {
                m_blunt = d.Blunt,
                m_slash = d.Slash,
                m_pierce = d.Pierce,
                m_chop = d.Chop,
                m_pickaxe = d.Pickaxe,
                m_fire = d.Fire,
                m_frost = d.Frost,
                m_lightning = d.Lightning,
                m_poison = d.Poison,
                m_spirit = d.Spirit
            };
            if (wlBonus > 0f)
            {
                res.IncreaseEqually(wlBonus, true);
            }
            return res;
        }

        private static string ResolveSubjectKind(ItemDefinition def) => def switch
        {
            WieldableDefinition => "weapon",
            ShieldDefinition => "shield",
            WearableDefinition => "armor",
            ConsumableDefinition => "consumable",
            AmmoDefinition => "ammo",
            ResourceDefinition => "resource",
            ToolDefinition => "weapon",
            _ => "item"
        };
    }
}
