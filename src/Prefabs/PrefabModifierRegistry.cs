#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using VikingLib.Equipment;
using VikingLib.Stats;

namespace VikingLib.Prefabs
{
    /// <summary>
    /// Central reversible ObjectDB prefab modifier registry.
    /// Snapshots untouched vanilla SharedData/Attack fields on first touch,
    /// and replays active modifiers in deterministic order on ObjectDB load or config sync.
    /// </summary>
    public static class PrefabModifierRegistry
    {
        private sealed class ModifierEntry
        {
            public string OwnerId { get; }
            public string Key { get; }
            public int Priority { get; }
            public Func<ItemDrop.ItemData, ItemArchetype?, bool> Filter { get; }
            public Action<ItemDrop.ItemData.SharedData, ItemDrop.ItemData> Apply { get; }

            public ModifierEntry(
                string ownerId,
                string key,
                int priority,
                Func<ItemDrop.ItemData, ItemArchetype?, bool> filter,
                Action<ItemDrop.ItemData.SharedData, ItemDrop.ItemData> apply)
            {
                OwnerId = ownerId;
                Key = key;
                Priority = priority;
                Filter = filter;
                Apply = apply;
            }
        }

        private static readonly Dictionary<ItemDrop.ItemData.SharedData, PrefabSnapshot> _snapshots = new();
        private static readonly Dictionary<string, PrefabSnapshot> _snapshotsByPrefabName = new(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<(string OwnerId, string Key), ModifierEntry> _modifiers = new();
        private static int _batchDepth;
        private static bool _pendingReapply;

        /// <summary>
        /// Fired once per ObjectDB.Awake / CopyOtherDB when ObjectDB.m_items is populated.
        /// </summary>
        public static event Action<ObjectDB>? OnObjectDBReady;

        internal static void NotifyObjectDBReady(ObjectDB? db)
        {
            if (db == null || db.m_items == null || db.m_items.Count == 0 || OnObjectDBReady == null) return;
            foreach (var d in OnObjectDBReady.GetInvocationList())
            {
                try
                {
                    ((Action<ObjectDB>)d)(db);
                }
                catch (Exception ex)
                {
                    VikingLibPlugin.Log.LogError($"[PrefabModifierRegistry] OnObjectDBReady subscriber threw: {ex}");
                }
            }
        }

        public static void RegisterModifier(
            string ownerId,
            string key,
            Func<ItemDrop.ItemData, ItemArchetype?, bool> filter,
            Action<ItemDrop.ItemData.SharedData, ItemDrop.ItemData> apply,
            int priority = 0)
        {
            if (string.IsNullOrEmpty(ownerId) || string.IsNullOrEmpty(key) || filter == null || apply == null) return;
            _modifiers[(ownerId, key)] = new ModifierEntry(ownerId, key, priority, filter, apply);
            RequestReapply();
        }

        public static void RegisterModifierForFamily(
            string ownerId,
            string key,
            string familyId,
            Action<ItemDrop.ItemData.SharedData, ItemDrop.ItemData> apply,
            int priority = 0)
        {
            RegisterModifier(
                ownerId,
                key,
                (_, arch) => arch != null && string.Equals(arch.Id, familyId, StringComparison.OrdinalIgnoreCase),
                apply,
                priority);
        }

        public static void RegisterModifier<TArchetype>(
            string ownerId,
            string key,
            Action<ItemDrop.ItemData.SharedData, ItemDrop.ItemData> apply,
            int priority = 0) where TArchetype : ItemArchetype
        {
            RegisterModifier(
                ownerId,
                key,
                (_, arch) => arch is TArchetype,
                apply,
                priority);
        }

        public static void UnregisterModifier(string ownerId, string key)
        {
            if (_modifiers.Remove((ownerId, key)))
            {
                RequestReapply();
            }
        }

        public static void UnregisterOwner(string ownerId)
        {
            var toRemove = _modifiers.Keys.Where(k => string.Equals(k.OwnerId, ownerId, StringComparison.Ordinal)).ToList();
            if (toRemove.Count == 0) return;
            foreach (var k in toRemove)
            {
                _modifiers.Remove(k);
            }
            RequestReapply();
        }

        public static void BeginBatch()
        {
            _batchDepth++;
        }

        public static void EndBatch(ObjectDB? db = null)
        {
            if (_batchDepth > 0) _batchDepth--;
            if (_batchDepth == 0 && _pendingReapply)
            {
                _pendingReapply = false;
                ReapplyAll(db);
            }
        }

        private static void RequestReapply()
        {
            if (_batchDepth > 0)
            {
                _pendingReapply = true;
                return;
            }
            ReapplyAll();
        }

        public static void ReapplyAll(ObjectDB? db = null)
        {
            var targetDb = db ?? ObjectDB.instance;
            if (targetDb == null || targetDb.m_items == null || targetDb.m_items.Count == 0) return;

            var ordered = _modifiers.Values
                .OrderBy(m => m.Priority)
                .ThenBy(m => m.OwnerId, StringComparer.Ordinal)
                .ThenBy(m => m.Key, StringComparer.Ordinal)
                .ToList();

            foreach (var go in targetDb.m_items)
            {
                if (go == null) continue;
                var itemDrop = go.GetComponent<ItemDrop>();
                var itemData = itemDrop?.m_itemData;
                var shared = itemData?.m_shared;
                if (itemData == null || shared == null) continue;

                if (!_snapshots.TryGetValue(shared, out var snapshot))
                {
                    snapshot = PrefabSnapshot.Capture(shared);
                    _snapshots[shared] = snapshot;
                }
                else
                {
                    snapshot.Restore(shared);
                }

                _snapshotsByPrefabName[go.name] = snapshot;

                var arch = EquipmentRegistry.Resolve(itemData, go.name);
                arch?.ConfigurePrefab(shared, itemData);

                for (int i = 0; i < ordered.Count; i++)
                {
                    var mod = ordered[i];
                    if (mod.Filter(itemData, arch))
                    {
                        mod.Apply(shared, itemData);
                    }
                }
            }

            // Pass 2: Sync already-instantiated items in live player inventories
            var players = Player.GetAllPlayers();
            if (players == null) return;

            for (int p = 0; p < players.Count; p++)
            {
                var player = players[p];
                if (player == null || player.GetInventory() == null) continue;

                var invItems = player.GetInventory().GetAllItems();
                if (invItems == null) continue;

                for (int j = 0; j < invItems.Count; j++)
                {
                    var invItem = invItems[j];
                    if (invItem?.m_shared == null) continue;

                    string? prefabName = invItem.m_dropPrefab != null ? invItem.m_dropPrefab.name : null;
                    if (string.IsNullOrEmpty(prefabName) || !_snapshotsByPrefabName.TryGetValue(prefabName!, out var snap))
                    {
                        continue;
                    }

                    snap.Restore(invItem.m_shared);
                    var invArch = EquipmentRegistry.Resolve(invItem, prefabName);
                    invArch?.ConfigurePrefab(invItem.m_shared, invItem);

                    for (int i = 0; i < ordered.Count; i++)
                    {
                        var mod = ordered[i];
                        if (mod.Filter(invItem, invArch))
                        {
                            mod.Apply(invItem.m_shared, invItem);
                        }
                    }
                }

                VanillaEquipmentAdapter.SyncEquipment(player);
            }
        }
    }

    [HarmonyPatch]
    internal static class PrefabModifierObjectDBPatch
    {
        [HarmonyPatch(typeof(ObjectDB), "Awake")]
        [HarmonyPostfix]
        public static void PostfixObjectDBAwake(ObjectDB __instance)
        {
            EquipmentRegistry.AuditObjectDB(__instance);
            PrefabModifierRegistry.NotifyObjectDBReady(__instance);
            PrefabModifierRegistry.ReapplyAll(__instance);
        }

        [HarmonyPatch(typeof(ObjectDB), nameof(ObjectDB.CopyOtherDB))]
        [HarmonyPostfix]
        public static void PostfixObjectDBCopyOtherDB(ObjectDB __instance)
        {
            PrefabModifierRegistry.NotifyObjectDBReady(__instance);
            PrefabModifierRegistry.ReapplyAll(__instance);
        }
    }
}
