using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using VikingLib.Equipment;

namespace VikingLib.Combat.Attacks
{
    /// <summary>
    /// Central registry mapping weapon prefabs and items to their WeaponAttackProfile.
    /// Pre-populates canonical vanilla weapon categories, supports custom mod registrations,
    /// and dynamically generates fallback profiles from native Attack components.
    /// </summary>
    public static class WeaponAttackRegistry
    {
        private const string DefaultOverrideOwner = "__default__";
        private static readonly ConcurrentDictionary<string, WeaponAttackProfile> _synthesizedProfiles = new(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, ConcurrentDictionary<string, WeaponAttackProfile>> _overrideLayers = new(StringComparer.Ordinal);
        private static readonly ConditionalWeakTable<HitData, WeaponAttackInfo> _activeHitAttacks = new();

        /// <summary>
        /// Registers or overrides a profile for a specific weapon prefab name, item name, or family ID.
        /// </summary>
        public static void Register(string key, WeaponAttackProfile profile)
        {
            RegisterOverride(DefaultOverrideOwner, key, profile);
        }

        /// <summary>
        /// Registers a keyed override profile owned by <paramref name="ownerId"/> without mutating canonical baselines.
        /// </summary>
        public static void RegisterOverride(string ownerId, string key, WeaponAttackProfile profile)
        {
            if (string.IsNullOrEmpty(ownerId) || string.IsNullOrEmpty(key) || profile == null) return;
            var layer = _overrideLayers.GetOrAdd(ownerId, _ => new ConcurrentDictionary<string, WeaponAttackProfile>(StringComparer.OrdinalIgnoreCase));
            layer[key] = profile;
        }

        /// <summary>
        /// Clears all override profiles registered by <paramref name="ownerId"/>, restoring canonical baselines.
        /// </summary>
        public static void ClearOverrides(string ownerId)
        {
            if (string.IsNullOrEmpty(ownerId)) return;
            _overrideLayers.TryRemove(ownerId, out _);
        }

        private static bool TryGetOverride(string? key, out WeaponAttackProfile profile)
        {
            profile = null!;
            if (string.IsNullOrEmpty(key)) return false;

            foreach (var layer in _overrideLayers.Values)
            {
                if (layer.TryGetValue(key!, out var found))
                {
                    profile = found;
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Associates a HitData instance with runtime attack information.
        /// </summary>
        public static void RegisterHitAttack(HitData hit, WeaponAttackInfo info)
        {
            if (hit == null || info == null) return;
            _activeHitAttacks.Remove(hit);
            _activeHitAttacks.Add(hit, info);
        }

        /// <summary>
        /// Attempts to retrieve runtime attack information associated with a HitData instance.
        /// </summary>
        public static bool TryGetHitAttack(HitData? hit, out WeaponAttackInfo info)
        {
            info = null!;
            if (hit == null) return false;
            return _activeHitAttacks.TryGetValue(hit, out info);
        }

        /// <summary>
        /// Retrieves the attack profile for a weapon. If not explicitly registered,
        /// automatically synthesizes and caches a profile from the weapon's native Attack data.
        /// </summary>
        public static WeaponAttackProfile GetProfile(ItemDrop.ItemData? weapon)
        {
            if (weapon?.m_shared == null)
            {
                var neutral = new WeaponAttackProfile();
                neutral.AddStep("primary_1", 1.0f);
                return neutral;
            }

            WeaponAttackProfile? profile = null;

            string? prefabName = weapon.m_dropPrefab != null ? weapon.m_dropPrefab.name : null;
            string itemName = weapon.m_shared.m_name;
            var archetype = EquipmentRegistry.Resolve(weapon);
            string? familyKey = archetype?.Id;
            string? canonicalKey = archetype is WieldableArchetype wieldable ? wieldable.CanonicalProfileKey : null;

            // 1. Check explicit mod override layers (prefab -> item name -> family ID -> canonical profile key -> legacy category)
            string categoryKey = GetCategoryKey(weapon);
            if (TryGetOverride(prefabName, out profile) ||
                TryGetOverride(itemName, out profile) ||
                TryGetOverride(familyKey, out profile) ||
                TryGetOverride(canonicalKey, out profile) ||
                TryGetOverride(categoryKey, out profile))
            {
            }
            // 2. Check OOP archetype BuildAttackProfile() hook (e.g. VikingWeapons family overhauls)
            else if (archetype is WieldableArchetype wieldableArch && wieldableArch.BuildAttackProfile() is WeaponAttackProfile archProfile)
            {
                profile = archProfile;
            }
            else
            {
                // 3. Vanilla baseline: synthesize directly from the prefab's real native Attack fields
                string cacheKey = !string.IsNullOrEmpty(prefabName) ? prefabName! : itemName;
                if (!string.IsNullOrEmpty(cacheKey) && _synthesizedProfiles.TryGetValue(cacheKey, out var cached))
                {
                    profile = cached;
                }
                else
                {
                    profile = SynthesizeFromNativeAttack(weapon);
                    if (!string.IsNullOrEmpty(cacheKey))
                    {
                        _synthesizedProfiles[cacheKey] = profile;
                    }
                }
            }

            // Invariant: If the physical weapon has no secondary attack animation in Valheim,
            // ensure the profile does not falsely provide a secondary step
            if (!weapon.HaveSecondaryAttack() && profile.HasSecondary)
            {
                var noSecProfile = new WeaponAttackProfile();
                foreach (var kvp in profile.Steps)
                {
                    if (kvp.Key.Equals("secondary", StringComparison.OrdinalIgnoreCase) ||
                        kvp.Key.StartsWith("secondary_", StringComparison.OrdinalIgnoreCase)) continue;
                    noSecProfile.AddStep(kvp.Key, kvp.Value.DefaultMultiplier, kvp.Value.Cleave);
                    var step = noSecProfile.GetStep(kvp.Key);
                    step.OverrideDamageType = kvp.Value.OverrideDamageType;
                    step.OnHitStatusEffect = kvp.Value.OnHitStatusEffect;
                    step.StatusEffectDuration = kvp.Value.StatusEffectDuration;
                    step.StatusEffectValue = kvp.Value.StatusEffectValue;
                    step.ForceMultiplier = kvp.Value.ForceMultiplier;
                    step.StaggerMultiplier = kvp.Value.StaggerMultiplier;
                    step.StaminaCost = kvp.Value.StaminaCost;
                    step.EitrCost = kvp.Value.EitrCost;
                    step.TraitLabel = kvp.Value.TraitLabel;
                    step.TraitValue = kvp.Value.TraitValue;
                    foreach (var overrideKvp in kvp.Value.TypeMultipliers)
                    {
                        step.SetMultiplier(overrideKvp.Key, overrideKvp.Value);
                    }
                }
                return noSecProfile;
            }

            return profile;
        }

        /// <summary>
        /// Resolves a vanilla WeaponAttackProfile from VikingLib's pure-C# <see cref="Equipment.Definitions.ItemDatabase"/>,
        /// falling back to native Attack fields only for unregistered third-party mod weapons.
        /// </summary>
        public static WeaponAttackProfile SynthesizeFromNativeAttack(ItemDrop.ItemData weapon)
        {
            string? prefabName = weapon.m_dropPrefab != null ? weapon.m_dropPrefab.name : null;
            string itemName = weapon.m_shared.m_name;
            if (Equipment.Definitions.ItemDatabase.TryGet(prefabName, itemName, out var def) &&
                def is Equipment.Definitions.WieldableDefinition wieldable)
            {
                return wieldable.BuildBaseAttackProfile();
            }

            var archetype = EquipmentRegistry.Resolve(weapon) as WieldableArchetype;
            bool primaryIsRanged = archetype?.IsAttackRanged(isSecondary: false) ??
                                   (weapon.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Bow ||
                                    weapon.m_shared.m_skillType == Skills.SkillType.Bows ||
                                    weapon.m_shared.m_skillType == Skills.SkillType.Crossbows);
            bool secondaryIsRanged = archetype?.IsAttackRanged(isSecondary: true) ?? false;
            bool allowSecondary = archetype?.HasSecondaryAttack ?? true;

            NativeAttackData? primary = weapon.m_shared.m_attack != null ? ToNativeAttackData(weapon.m_shared.m_attack) : null;
            NativeAttackData? secondary = weapon.m_shared.m_secondaryAttack != null ? ToNativeAttackData(weapon.m_shared.m_secondaryAttack) : null;

            return NativeAttackSynthesizer.Synthesize(primary, secondary, primaryIsRanged, secondaryIsRanged, allowSecondary);
        }

        private static NativeAttackData ToNativeAttackData(Attack atk) => new()
        {
            AttackType = (int)atk.m_attackType,
            AttackAnimation = atk.m_attackAnimation ?? string.Empty,
            AttackChainLevels = atk.m_attackChainLevels,
            DamageMultiplier = atk.m_damageMultiplier,
            LastChainDamageMultiplier = atk.m_lastChainDamageMultiplier,
            LowerDamagePerHit = atk.m_lowerDamagePerHit,
            MultiHit = atk.m_multiHit
        };

        private static string GetCategoryKey(ItemDrop.ItemData weapon)
        {
            if (weapon.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Torch)
            {
                return "category_torch";
            }

            return weapon.m_shared.m_skillType switch
            {
                Skills.SkillType.Swords => "category_sword",
                Skills.SkillType.Clubs => weapon.m_shared.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeapon ? "category_sledge" : "category_mace",
                Skills.SkillType.Knives => "category_knife",
                Skills.SkillType.Polearms => "category_atgeir",
                Skills.SkillType.Axes => weapon.m_shared.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeapon ? "category_battleaxe" : "category_axe",
                Skills.SkillType.Spears => "category_spear",
                Skills.SkillType.Bows => "category_bow",
                Skills.SkillType.Crossbows => "category_crossbow",
                Skills.SkillType.Unarmed => "category_unarmed",
                _ => ""
            };
        }
    }
}
