#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace VikingLib.Equipment.Definitions
{
    /// <summary>
    /// Pure-C# canonical registry of every item implemented in VikingLib's class-based genealogy.
    /// Single source of truth for both in-game displays/combat and the offline TooltipPreviewer.
    /// Items not registered here do not leak through from vanilla.
    /// </summary>
    public static partial class ItemDatabase
    {
        private static readonly Dictionary<string, ItemDefinition> _byPrefab = new(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, ItemDefinition> _byRawName = new(StringComparer.OrdinalIgnoreCase);
        private static readonly List<ItemDefinition> _all = new();

        static ItemDatabase()
        {
            RegisterVanillaItems();
            EnrichThrownBombDefinitions();
        }

        private static void EnrichThrownBombDefinitions()
        {
            void SetBomb(
                string prefab,
                DamageValues? aoeDamages = null,
                float radius = 0f,
                float duration = 0f,
                bool isCloud = false,
                bool isFuse = false,
                string? statusEffect = null,
                string? impactDesc = null)
            {
                if (_byPrefab.TryGetValue(prefab, out var def) && def is ThrownWeaponDefinition bomb)
                {
                    bomb.AoeDamages = aoeDamages;
                    bomb.AoeRadius = radius;
                    bomb.AoeDurationSeconds = duration;
                    bomb.AoeIsCloud = isCloud;
                    bomb.AoeIsFuse = isFuse;
                    bomb.AoeStatusEffect = statusEffect;
                    bomb.ImpactDescription = impactDesc;
                }
            }

            SetBomb("BombOoze",
                aoeDamages: new DamageValues { Poison = 40f },
                radius: 4f, duration: 10f, isCloud: true);

            SetBomb("BombBile",
                aoeDamages: new DamageValues { Fire = 15f, Poison = 30f },
                radius: 4f, duration: 10f, isCloud: true);

            SetBomb("BombDynamite",
                aoeDamages: new DamageValues { Blunt = 140f, Chop = 100f, Pickaxe = 50f },
                radius: 3f, duration: 3f, isFuse: true);

            SetBomb("BombLava",
                radius: 4f,
                impactDesc: "Forms solid basalt platforms on lava.");

            SetBomb("BombSmoke",
                impactDesc: "Releases a dense cloud of blinding smoke.");

            SetBomb("BombBlob_Poison", impactDesc: "Spawns a Blob on impact.");
            SetBomb("BombBlob_PoisonElite", impactDesc: "Spawns an Oozer on impact.");
            SetBomb("BombBlob_Frost", impactDesc: "Spawns a Frost Blob on impact.");
            SetBomb("BombBlob_Lava", impactDesc: "Spawns a Lava Blob on impact.");
            SetBomb("BombBlob_Tar", impactDesc: "Spawns a Growth on impact.");
            SetBomb("BombBlob_Morkhalla", impactDesc: "Spawns a Morkhalla Blob on impact.");
        }

        /// <summary>
        /// All registered item definitions in deterministic order.
        /// </summary>
        public static IReadOnlyList<ItemDefinition> All => _all;

        /// <summary>
        /// Registers or replaces an <see cref="ItemDefinition"/> in the database.
        /// </summary>
        public static void Register(ItemDefinition definition)
        {
            if (definition == null || string.IsNullOrWhiteSpace(definition.PrefabId)) return;

            if (_byPrefab.TryGetValue(definition.PrefabId, out var existing))
            {
                int idx = _all.IndexOf(existing);
                if (idx >= 0) _all[idx] = definition;
                else _all.Add(definition);
            }
            else
            {
                _all.Add(definition);
            }

            _byPrefab[definition.PrefabId] = definition;
            if (!string.IsNullOrWhiteSpace(definition.RawName))
            {
                _byRawName[definition.RawName] = definition;
            }
        }

        /// <summary>
        /// Looks up an item definition strictly by prefab name or raw item name (<c>$item_*</c>).
        /// Returns <c>false</c> for unregistered items (no vanilla fallback leakage).
        /// </summary>
        public static bool TryGet(string? prefabName, string? rawName, out ItemDefinition definition)
        {
            if (!string.IsNullOrEmpty(prefabName) && _byPrefab.TryGetValue(prefabName!, out definition!))
            {
                return true;
            }
            if (!string.IsNullOrEmpty(rawName) && _byRawName.TryGetValue(rawName!, out definition!))
            {
                return true;
            }
            definition = null!;
            return false;
        }

        /// <summary>
        /// Looks up an item definition by prefab name.
        /// </summary>
        public static bool TryGet(string? prefabName, out ItemDefinition definition) =>
            TryGet(prefabName, null, out definition);

        /// <summary>
        /// Returns all registered items belonging to <paramref name="familyId"/>.
        /// </summary>
        public static IEnumerable<ItemDefinition> GetByFamily(string familyId) =>
            _all.Where(d => string.Equals(d.FamilyId, familyId, StringComparison.OrdinalIgnoreCase));

        static partial void RegisterVanillaItems();
    }
}
