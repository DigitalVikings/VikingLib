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
        private static readonly ConcurrentDictionary<string, WeaponAttackProfile> _canonicalProfiles = new(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, ConcurrentDictionary<string, WeaponAttackProfile>> _overrideLayers = new(StringComparer.Ordinal);
        private static readonly ConditionalWeakTable<HitData, WeaponAttackInfo> _activeHitAttacks = new();

        static WeaponAttackRegistry()
        {
            RegisterCanonicalProfiles();
        }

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

            // 1. Check mod override layers (prefab -> item name -> family ID -> canonical profile key -> legacy category)
            if (TryGetOverride(prefabName, out profile) ||
                TryGetOverride(itemName, out profile) ||
                TryGetOverride(familyKey, out profile) ||
                TryGetOverride(canonicalKey, out profile))
            {
            }
            // 1b. Check OOP archetype BuildAttackProfile() hook
            else if (archetype is WieldableArchetype wieldableArch && wieldableArch.BuildAttackProfile() is WeaponAttackProfile archProfile)
            {
                profile = archProfile;
            }
            // 2. Check immutable canonical profiles
            else if ((!string.IsNullOrEmpty(prefabName) && _canonicalProfiles.TryGetValue(prefabName!, out profile)) ||
                     (!string.IsNullOrEmpty(itemName) && _canonicalProfiles.TryGetValue(itemName, out profile)) ||
                     (!string.IsNullOrEmpty(familyKey) && _canonicalProfiles.TryGetValue(familyKey!, out profile)) ||
                     (!string.IsNullOrEmpty(canonicalKey) && _canonicalProfiles.TryGetValue(canonicalKey!, out profile)))
            {
            }
            else
            {
                string categoryKey = GetCategoryKey(weapon);
                if (TryGetOverride(categoryKey, out profile) ||
                    (!string.IsNullOrEmpty(categoryKey) && _canonicalProfiles.TryGetValue(categoryKey, out profile)))
                {
                }
                else
                {
                    // 3. Dynamic synthesis from native Attack components
                    profile = SynthesizeFromNativeAttack(weapon);
                    string cacheKey = !string.IsNullOrEmpty(prefabName) ? prefabName! : itemName;
                    if (!string.IsNullOrEmpty(cacheKey))
                    {
                        _canonicalProfiles[cacheKey] = profile;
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
        /// Synthesizes a WeaponAttackProfile by inspecting m_attack and m_secondaryAttack.
        /// </summary>
        public static WeaponAttackProfile SynthesizeFromNativeAttack(ItemDrop.ItemData weapon)
        {
            var profile = new WeaponAttackProfile();
            var primary = weapon.m_shared.m_attack;
            var secondary = weapon.m_shared.m_secondaryAttack;

            if (primary != null)
            {
                int chainLevels = primary.m_attackChainLevels;
                float baseMult = primary.m_damageMultiplier > 0.01f ? primary.m_damageMultiplier : 1.0f;
                float finisherMult = primary.m_lastChainDamageMultiplier > 0.01f ? primary.m_lastChainDamageMultiplier : 2.0f;
                bool isProj = primary.m_attackType == Attack.AttackType.Projectile ||
                              primary.m_attackType == Attack.AttackType.TriggerProjectile ||
                              primary.m_attackProjectile != null ||
                              weapon.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Bow ||
                              weapon.m_shared.m_skillType == Skills.SkillType.Bows ||
                              weapon.m_shared.m_skillType == Skills.SkillType.Crossbows;
                float cleave = isProj ? 0f : (primary.m_lowerDamagePerHit ? 0.375f : 1.0f);

                if (chainLevels > 1)
                {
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
            }
            else
            {
                profile.AddStep("primary_1", 1.0f, 0.375f);
            }

            if (secondary != null && !string.IsNullOrEmpty(secondary.m_attackAnimation))
            {
                float secMult = secondary.m_damageMultiplier > 0.01f ? secondary.m_damageMultiplier : 1.0f;
                bool secIsProj = secondary.m_attackType == Attack.AttackType.Projectile ||
                                 secondary.m_attackType == Attack.AttackType.TriggerProjectile ||
                                 secondary.m_attackProjectile != null;
                float secCleave = secIsProj ? 0f : (secondary.m_lowerDamagePerHit ? 0.375f : 1.0f);
                profile.AddStep("secondary", secMult, secCleave);
            }

            return profile;
        }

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

        private static void RegisterCanonicalProfiles()
        {
            // Swords: 3-hit combo (1.0x, 1.0x, 2.0x finisher), secondary 3.0x thrust
            var swordProfile = CreateProfile(3, finisherMult: 2.0f, secondaryMult: 3.0f, primaryCleave: 0.375f, secondaryCleave: 0.375f);
            _canonicalProfiles["category_sword"] = swordProfile;
            _canonicalProfiles[EquipmentIds.Sword1H] = swordProfile;
            _canonicalProfiles[EquipmentIds.Greatsword2H] = swordProfile;

            // Maces: 3-hit combo (1.0x, 1.0x, 2.0x finisher), secondary 2.5x uppercut
            var maceProfile = CreateProfile(3, finisherMult: 2.0f, secondaryMult: 2.5f, primaryCleave: 0.375f, secondaryCleave: 0.375f);
            _canonicalProfiles["category_mace"] = maceProfile;
            _canonicalProfiles[EquipmentIds.Mace1H] = maceProfile;

            // Wooden Club has no secondary attack
            var clubProfile = CreateProfile(3, finisherMult: 2.0f, secondaryMult: 0f, primaryCleave: 0.375f, secondaryCleave: 0.375f);
            _canonicalProfiles["Club"] = clubProfile;
            _canonicalProfiles["$item_club"] = clubProfile;

            // Torches: 3-hit combo (1.0x, 1.0x, 2.0x finisher), no secondary attack
            var torchProfile = CreateProfile(3, finisherMult: 2.0f, secondaryMult: 0f, primaryCleave: 0.375f, secondaryCleave: 0.375f);
            _canonicalProfiles["category_torch"] = torchProfile;
            _canonicalProfiles[EquipmentIds.Torch] = torchProfile;
            _canonicalProfiles["Torch"] = torchProfile;
            _canonicalProfiles["$item_torch"] = torchProfile;
            _canonicalProfiles["$item_torchmist"] = torchProfile;

            // Knives: 3-hit combo (1.0x, 1.0x, 2.0x finisher), secondary 3.0x leap
            var knifeProfile = CreateProfile(3, finisherMult: 2.0f, secondaryMult: 3.0f, primaryCleave: 0.375f, secondaryCleave: 0.375f);
            _canonicalProfiles["category_knife"] = knifeProfile;
            _canonicalProfiles[EquipmentIds.Knife1H] = knifeProfile;
            _canonicalProfiles[EquipmentIds.DualKnives] = knifeProfile;

            // Atgeirs (Polearms): 3-hit combo (1.0x, 1.0x, 2.0x finisher), secondary 1.0x 360-spin (100% cleave)
            var atgeirProfile = CreateProfile(3, finisherMult: 2.0f, secondaryMult: 1.0f, primaryCleave: 0.375f, secondaryCleave: 1.0f);
            _canonicalProfiles["category_atgeir"] = atgeirProfile;
            _canonicalProfiles[EquipmentIds.Polearm] = atgeirProfile;

            // Battleaxes (2H Axes): 3-hit combo (1.0x, 1.0x, 2.0x finisher), secondary 0.5x jab (with 4.0x stagger, 0 chop)
            var battleaxeProfile = CreateProfile(3, finisherMult: 2.0f, secondaryMult: 0.5f, primaryCleave: 0.375f, secondaryCleave: 0.375f);
            battleaxeProfile.Steps["secondary"].SetMultiplier(DamageType.Chop, 0f);
            _canonicalProfiles["category_battleaxe"] = battleaxeProfile;
            _canonicalProfiles[EquipmentIds.Battleaxe2H] = battleaxeProfile;

            // 1H Axes & Dual Axes: 3-hit combo (1.0x, 1.0x, 2.0x finisher), secondary 1.5x heavy strike
            var axeProfile = CreateProfile(3, finisherMult: 2.0f, secondaryMult: 1.5f, primaryCleave: 0.375f, secondaryCleave: 0.375f);
            axeProfile.Steps["secondary"].OverrideDamageType = DamageType.Slash;
            _canonicalProfiles["category_axe"] = axeProfile;
            _canonicalProfiles[EquipmentIds.Axe1H] = axeProfile;
            _canonicalProfiles[EquipmentIds.DualAxes] = axeProfile;

            // Spears: 1-hit (1.0x thrust), secondary 1.5x throw (single-target projectile)
            var spearProfile = CreateProfile(1, finisherMult: 1.0f, secondaryMult: 1.5f, primaryCleave: 0.375f, secondaryCleave: 0f);
            _canonicalProfiles["category_spear"] = spearProfile;
            _canonicalProfiles[EquipmentIds.Spear1H] = spearProfile;

            // Bows: 1-hit (1.0x single-target projectile)
            var bowProfile = CreateProfile(1, finisherMult: 1.0f, secondaryMult: 0f, primaryCleave: 0f, secondaryCleave: 0f);
            _canonicalProfiles["category_bow"] = bowProfile;
            _canonicalProfiles[EquipmentIds.Bow] = bowProfile;

            // Crossbows: 1-hit (1.0x single-target projectile)
            var crossbowProfile = CreateProfile(1, finisherMult: 1.0f, secondaryMult: 0f, primaryCleave: 0f, secondaryCleave: 0f);
            _canonicalProfiles["category_crossbow"] = crossbowProfile;
            _canonicalProfiles[EquipmentIds.Crossbow] = crossbowProfile;

            // Sledges: 1-hit (1.0x slam, 100% AoE cleave)
            var sledgeProfile = CreateProfile(1, finisherMult: 1.0f, secondaryMult: 0f, primaryCleave: 1.0f, secondaryCleave: 1.0f);
            _canonicalProfiles["category_sledge"] = sledgeProfile;
            _canonicalProfiles[EquipmentIds.Sledge2H] = sledgeProfile;

            // Pickaxes: 1-hit (1.0x swing, 100% AoE cleave)
            var pickaxeProfile = CreateProfile(1, finisherMult: 1.0f, secondaryMult: 0f, primaryCleave: 1.0f, secondaryCleave: 1.0f);
            _canonicalProfiles[EquipmentIds.Pickaxe] = pickaxeProfile;

            // Unarmed & Fist Weapons: 3-hit combo for bare fists, secondary kick with Blunt damage
            var unarmedProfile = CreateProfile(3, finisherMult: 2.0f, secondaryMult: 2.0f, primaryCleave: 0.375f, secondaryCleave: 0.375f);
            var unarmedKick = unarmedProfile.GetStep("secondary");
            unarmedKick.OverrideDamageType = DamageType.Blunt;
            _canonicalProfiles["category_unarmed"] = unarmedProfile;
            _canonicalProfiles[EquipmentIds.Unarmed] = unarmedProfile;
            _canonicalProfiles[EquipmentIds.FistWeapon] = unarmedProfile;
        }

        private static WeaponAttackProfile CreateProfile(
            int chainLevels,
            float finisherMult,
            float secondaryMult,
            float primaryCleave = 0.375f,
            float secondaryCleave = 0.375f)
        {
            var p = new WeaponAttackProfile();
            if (chainLevels > 1)
            {
                for (int i = 1; i < chainLevels; i++)
                {
                    p.AddStep($"primary_{i}", 1.0f, primaryCleave);
                }
                p.AddStep($"primary_{chainLevels}", finisherMult, primaryCleave);
            }
            else
            {
                p.AddStep("primary_1", 1.0f, primaryCleave);
            }

            if (secondaryMult > 0.01f)
            {
                p.AddStep("secondary", secondaryMult, secondaryCleave);
            }

            return p;
        }
    }
}
