#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace VikingLib.Equipment
{
    /// <summary>
    /// Single source of truth for resolving any Valheim item or prefab into its <see cref="ItemArchetype"/>.
    /// Supports explicit vanilla 1.0 wiring, downstream mod registration/subclassing,
    /// zero-allocation SharedData caching, and a fallback heuristic for unregistered third-party items.
    /// </summary>
    public static class EquipmentRegistry
    {
        private static readonly ConcurrentDictionary<string, ItemArchetype> _families = new(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, ConcurrentDictionary<string, ItemArchetype>> _familyOverrides = new(StringComparer.Ordinal);
        private static readonly ConcurrentDictionary<string, ItemArchetype> _prefabBindings = new(StringComparer.OrdinalIgnoreCase);
        private static ConditionalWeakTable<ItemDrop.ItemData.SharedData, ItemArchetype> _sharedDataCache = new();
        private static bool _hasAuditedObjectDb;

        static EquipmentRegistry()
        {
            VanillaFamilies.RegisterAll();
            VanillaEquipmentCatalog.RegisterAll();
        }

        public static void RegisterFamily(ItemArchetype family)
        {
            if (family == null) throw new ArgumentNullException(nameof(family));
            _families[family.Id] = family;
            if (!string.IsNullOrEmpty(family.PrefabName))
            {
                _prefabBindings[family.PrefabName!] = family;
            }
            _sharedDataCache = new ConditionalWeakTable<ItemDrop.ItemData.SharedData, ItemArchetype>();
        }

        public static void RegisterFamilyOverride(string ownerId, string familyId, ItemArchetype replacement)
        {
            if (string.IsNullOrEmpty(ownerId) || string.IsNullOrEmpty(familyId) || replacement == null) return;
            var layer = _familyOverrides.GetOrAdd(ownerId, _ => new ConcurrentDictionary<string, ItemArchetype>(StringComparer.OrdinalIgnoreCase));
            layer[familyId] = replacement;
            _sharedDataCache = new ConditionalWeakTable<ItemDrop.ItemData.SharedData, ItemArchetype>();
        }

        public static void ClearFamilyOverrides(string ownerId)
        {
            if (string.IsNullOrEmpty(ownerId)) return;
            if (_familyOverrides.TryRemove(ownerId, out _))
            {
                _sharedDataCache = new ConditionalWeakTable<ItemDrop.ItemData.SharedData, ItemArchetype>();
            }
        }

        public static void BindPrefab(string prefabOrItemName, string familyId)
        {
            if (string.IsNullOrEmpty(prefabOrItemName) || string.IsNullOrEmpty(familyId)) return;
            if (_families.TryGetValue(familyId, out var family))
            {
                _prefabBindings[prefabOrItemName] = family;
                _sharedDataCache = new ConditionalWeakTable<ItemDrop.ItemData.SharedData, ItemArchetype>();
            }
        }

        public static void BindPrefab(string prefabOrItemName, ItemArchetype archetype)
        {
            if (string.IsNullOrEmpty(prefabOrItemName) || archetype == null) return;
            _prefabBindings[prefabOrItemName] = archetype;
            _sharedDataCache = new ConditionalWeakTable<ItemDrop.ItemData.SharedData, ItemArchetype>();
        }

        public static bool TryGetFamily(string familyId, out ItemArchetype family)
        {
            if (string.IsNullOrEmpty(familyId))
            {
                family = null!;
                return false;
            }
            return _families.TryGetValue(familyId, out family!);
        }

        public static ItemArchetype? Resolve(ItemDrop.ItemData? item) => Resolve(item, null);

        public static ItemArchetype? Resolve(ItemDrop.ItemData? item, string? prefabNameOverride)
        {
            if (item?.m_shared == null) return null;

            if (_sharedDataCache.TryGetValue(item.m_shared, out var cached))
            {
                return cached;
            }

            ItemArchetype? resolved = null;
            string? prefabName = !string.IsNullOrEmpty(prefabNameOverride)
                ? prefabNameOverride
                : (item.m_dropPrefab != null ? item.m_dropPrefab.name : null);
            if (!string.IsNullOrEmpty(prefabName) && _prefabBindings.TryGetValue(prefabName!, out var byPrefab))
            {
                resolved = byPrefab;
            }
            else if (!string.IsNullOrEmpty(item.m_shared.m_name) && _prefabBindings.TryGetValue(item.m_shared.m_name, out var byName))
            {
                resolved = byName;
            }
            else
            {
                resolved = ResolveByHeuristic(item);
            }

            if (resolved != null)
            {
                foreach (var layer in _familyOverrides.Values)
                {
                    if (layer.TryGetValue(resolved.Id, out var overrideArch))
                    {
                        resolved = overrideArch;
                        break;
                    }
                }

                _sharedDataCache.Remove(item.m_shared);
                _sharedDataCache.Add(item.m_shared, resolved);
            }

            return resolved;
        }

        public static bool Is<TArchetype>(ItemDrop.ItemData? item) where TArchetype : ItemArchetype
        {
            return Resolve(item) is TArchetype;
        }

        public static bool IsFamily(ItemDrop.ItemData? item, string familyId)
        {
            var resolved = Resolve(item);
            return resolved != null && string.Equals(resolved.Id, familyId, StringComparison.OrdinalIgnoreCase);
        }

        public static bool HasTag(ItemDrop.ItemData? item, string tag)
        {
            var resolved = Resolve(item);
            return resolved != null && resolved.HasTag(tag);
        }

        public static ItemArchetype? ResolveByHeuristic(ItemDrop.ItemData item)
        {
            var shared = item.m_shared;
            if (shared == null) return null;

            string familyId = shared.m_itemType switch
            {
                ItemDrop.ItemData.ItemType.Shield => shared.m_timedBlockBonus <= 1.01f
                    ? EquipmentIds.TowerShield
                    : (shared.m_timedBlockBonus >= 2.0f ? EquipmentIds.Buckler : EquipmentIds.RoundShield),
                ItemDrop.ItemData.ItemType.Bow => EquipmentIds.Bow,
                ItemDrop.ItemData.ItemType.Torch => EquipmentIds.Torch,
                ItemDrop.ItemData.ItemType.Tool => shared.m_skillType == Skills.SkillType.Farming
                    ? EquipmentIds.FarmingTool
                    : (shared.m_skillType == Skills.SkillType.Fishing ? EquipmentIds.FishingRod : EquipmentIds.BuildTool),
                ItemDrop.ItemData.ItemType.Helmet => EquipmentIds.Helmet,
                ItemDrop.ItemData.ItemType.Chest => EquipmentIds.ChestArmor,
                ItemDrop.ItemData.ItemType.Legs => EquipmentIds.LegsArmor,
                ItemDrop.ItemData.ItemType.Shoulder => EquipmentIds.Cape,
                ItemDrop.ItemData.ItemType.Utility => EquipmentIds.Utility,
                ItemDrop.ItemData.ItemType.Trinket => EquipmentIds.Trinket,
                ItemDrop.ItemData.ItemType.Consumable => (shared.m_food > 0f || shared.m_foodStamina > 0f || shared.m_foodEitr > 0f)
                    ? EquipmentIds.Food
                    : EquipmentIds.Mead,
                ItemDrop.ItemData.ItemType.Ammo => string.Equals(shared.m_ammoType, "$item_fishingbait", StringComparison.OrdinalIgnoreCase)
                    ? EquipmentIds.FishingBait
                    : (string.Equals(shared.m_ammoType, "$ammo_bolts", StringComparison.OrdinalIgnoreCase) ? EquipmentIds.Bolt : EquipmentIds.Arrow),
                ItemDrop.ItemData.ItemType.AmmoNonEquipable => EquipmentIds.TurretAmmo,
                ItemDrop.ItemData.ItemType.Trophy => EquipmentIds.Trophy,
                ItemDrop.ItemData.ItemType.Material => EquipmentIds.Material,
                ItemDrop.ItemData.ItemType.OneHandedWeapon or
                ItemDrop.ItemData.ItemType.TwoHandedWeapon or
                ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft or
                ItemDrop.ItemData.ItemType.Attach_Atgeir => ResolveWeaponHeuristic(shared),
                _ => EquipmentIds.Misc
            };

            return _families.TryGetValue(familyId, out var family) ? family : null;
        }

        private static string ResolveWeaponHeuristic(ItemDrop.ItemData.SharedData shared)
        {
            if (shared.m_skillType == Skills.SkillType.ElementalMagic || shared.m_skillType == Skills.SkillType.BloodMagic)
            {
                return EquipmentIds.Staff;
            }

            return shared.m_skillType switch
            {
                Skills.SkillType.Swords => shared.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeapon
                    ? EquipmentIds.Greatsword2H
                    : EquipmentIds.Sword1H,
                Skills.SkillType.Axes => shared.m_animationState == ItemDrop.ItemData.AnimationState.DualAxes
                    ? EquipmentIds.DualAxes
                    : (shared.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeapon ? EquipmentIds.Battleaxe2H : EquipmentIds.Axe1H),
                Skills.SkillType.Clubs => shared.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeapon
                    ? EquipmentIds.Sledge2H
                    : EquipmentIds.Mace1H,
                Skills.SkillType.Polearms => EquipmentIds.Polearm,
                Skills.SkillType.Spears => EquipmentIds.Spear1H,
                Skills.SkillType.Knives => shared.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeapon
                    ? EquipmentIds.DualKnives
                    : EquipmentIds.Knife1H,
                Skills.SkillType.Unarmed => string.Equals(shared.m_name, "Unarmed", StringComparison.OrdinalIgnoreCase)
                    ? EquipmentIds.Unarmed
                    : EquipmentIds.FistWeapon,
                Skills.SkillType.Pickaxes => EquipmentIds.Pickaxe,
                Skills.SkillType.Bows => EquipmentIds.Bow,
                Skills.SkillType.Crossbows => EquipmentIds.Crossbow,
                _ => EquipmentIds.Misc
            };
        }

        internal static void AuditObjectDB(ObjectDB? db)
        {
            if (_hasAuditedObjectDb || db == null || db.m_items == null || db.m_items.Count == 0) return;
            _hasAuditedObjectDb = true;

            var unmapped = new List<string>();
            int checkedCount = 0;

            foreach (var go in db.m_items)
            {
                if (go == null) continue;
                var itemDrop = go.GetComponent<ItemDrop>();
                if (itemDrop?.m_itemData?.m_shared == null) continue;

                var shared = itemDrop.m_itemData.m_shared;
                if (shared.m_icons == null || shared.m_icons.Length == 0) continue;

                var type = shared.m_itemType;
                bool isCombatOrTool = type == ItemDrop.ItemData.ItemType.OneHandedWeapon ||
                                      type == ItemDrop.ItemData.ItemType.TwoHandedWeapon ||
                                      type == ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft ||
                                      type == ItemDrop.ItemData.ItemType.Attach_Atgeir ||
                                      type == ItemDrop.ItemData.ItemType.Bow ||
                                      type == ItemDrop.ItemData.ItemType.Shield ||
                                      type == ItemDrop.ItemData.ItemType.Torch ||
                                      type == ItemDrop.ItemData.ItemType.Tool;

                if (!isCombatOrTool) continue;
                checkedCount++;

                if (!_prefabBindings.ContainsKey(go.name) && !_prefabBindings.ContainsKey(itemDrop.m_itemData.m_shared.m_name))
                {
                    var fallback = Resolve(itemDrop.m_itemData);
                    unmapped.Add($"{go.name} (-> {fallback?.Id ?? "null"})");
                }
            }

            if (unmapped.Count > 0)
            {
                VikingLibPlugin.Log.LogWarning($"[EquipmentRegistry] {unmapped.Count}/{checkedCount} weapon/shield/tool prefabs fell back to heuristic: {string.Join(", ", unmapped)}");
            }
            else
            {
                VikingLibPlugin.Log.LogInfo($"[EquipmentRegistry] Coverage audit passed: 0 unmapped out of {checkedCount} weapons/shields/tools.");
            }

            LogSpotCheck(db, "AxeBerzerkr");
            LogSpotCheck(db, "THSwordKrom");
            LogSpotCheck(db, "THSwordSlayer");
            LogSpotCheck(db, "FistFenrirClaw");
        }

        private static void LogSpotCheck(ObjectDB db, string prefabName)
        {
            var prefab = db.GetItemPrefab(prefabName);
            var itemDrop = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
            if (itemDrop?.m_itemData != null)
            {
                var arch = Resolve(itemDrop.m_itemData);
                VikingLibPlugin.Log.LogInfo($"[EquipmentRegistry] Spot-check {prefabName} -> {arch?.Id ?? "null"} ({arch?.GetType().Name ?? "null"})");
            }
        }
    }
}
