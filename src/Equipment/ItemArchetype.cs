#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VikingLib.Combat;
using VikingLib.Combat.Attacks;

namespace VikingLib.Equipment
{
    public enum EquipSlot
    {
        None = 0,
        RightHand,
        LeftHand,
        TwoHands,
        Helmet,
        Chest,
        Legs,
        Cape,
        Utility,
        Trinket
    }

    public enum Handedness
    {
        None = 0,
        OneHanded,
        TwoHanded,
        DualWield,
        Offhand
    }

    /// <summary>
    /// Root of the open, extensible Valheim item and equipment genealogy.
    /// Non-sealed so downstream mods can subclass any level when custom behavior is needed.
    /// </summary>
    public abstract class ItemArchetype
    {
        private readonly HashSet<string> _tags;

        protected ItemArchetype(
            string id,
            string displayName,
            bool isStackable = false,
            IEnumerable<string>? tags = null)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            DisplayName = displayName ?? id;
            IsStackable = isStackable;
            _tags = tags != null
                ? new HashSet<string>(tags, StringComparer.OrdinalIgnoreCase)
                : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        public string Id { get; }
        public string DisplayName { get; }
        public bool IsStackable { get; }
        public IReadOnlyCollection<string> Tags => _tags;

        /// <summary>
        /// Optional prefab name bound directly to this archetype (for concrete item subclasses).
        /// </summary>
        public virtual string? PrefabName => null;

        public virtual GameObject? ResolvePrefab(ObjectDB? db = null)
        {
            if (string.IsNullOrEmpty(PrefabName)) return null;
            var targetDb = db ?? ObjectDB.instance;
            return targetDb != null ? targetDb.GetItemPrefab(PrefabName) : null;
        }

        public bool HasTag(string tag) => !string.IsNullOrEmpty(tag) && _tags.Contains(tag);

        public virtual void ConfigurePrefab(ItemDrop.ItemData.SharedData shared, ItemDrop.ItemData item) { }
        public virtual IEnumerable<string>? GetTooltipLines(ItemDrop.ItemData item, Player? player) => null;
    }

    public abstract class EquippableArchetype : ItemArchetype
    {
        protected EquippableArchetype(
            string id,
            string displayName,
            EquipSlot slot,
            float? defaultMovementModifier = null,
            IEnumerable<string>? tags = null)
            : base(id, displayName, isStackable: false, tags: tags)
        {
            Slot = slot;
            DefaultMovementModifier = defaultMovementModifier;
        }

        public EquipSlot Slot { get; }
        public float? DefaultMovementModifier { get; }
    }

    public abstract class HandheldArchetype : EquippableArchetype
    {
        protected HandheldArchetype(
            string id,
            string displayName,
            EquipSlot slot,
            Handedness handedness,
            float? defaultMovementModifier = null,
            IEnumerable<string>? tags = null)
            : base(id, displayName, slot, defaultMovementModifier, tags)
        {
            Handedness = handedness;
        }

        public Handedness Handedness { get; }
    }

    public abstract class WieldableArchetype : HandheldArchetype
    {
        protected WieldableArchetype(
            string id,
            string displayName,
            Skills.SkillType skillType,
            string canonicalProfileKey,
            EquipSlot slot,
            Handedness handedness,
            float? defaultMovementModifier = null,
            IEnumerable<string>? tags = null)
            : base(id, displayName, slot, handedness, defaultMovementModifier, tags)
        {
            SkillType = skillType;
            CanonicalProfileKey = canonicalProfileKey;
        }

        public Skills.SkillType SkillType { get; }
        public string CanonicalProfileKey { get; }

        public virtual WeaponAttackProfile? BuildAttackProfile() => null;
        public virtual void OnAttackerModifiers(DamageContext ctx, WeaponAttackInfo attackInfo) { }
        public virtual void OnParry(Humanoid defender, Character? attacker, HitData hit) { }
        public virtual float GetAttackSpeedMultiplier(Humanoid character, ItemDrop.ItemData weapon, Attack? attack, bool isSecondary) => 1.0f;
        public virtual float AdjustAnimEventSpeed(Humanoid character, ItemDrop.ItemData weapon, Attack? attack, bool isSecondary, float speedScale) => speedScale;
    }

    public class MeleeWeaponArchetype : WieldableArchetype
    {
        public MeleeWeaponArchetype(
            string id,
            string displayName,
            Skills.SkillType skillType,
            string canonicalProfileKey,
            Handedness handedness = Handedness.OneHanded,
            float? defaultMovementModifier = null,
            IEnumerable<string>? tags = null)
            : base(
                id,
                displayName,
                skillType,
                canonicalProfileKey,
                handedness == Handedness.OneHanded ? EquipSlot.RightHand : EquipSlot.TwoHands,
                handedness,
                defaultMovementModifier,
                tags != null ? tags.Concat(new[] { EquipmentTags.Melee }) : new[] { EquipmentTags.Melee })
        {
        }
    }

    public class RangedWeaponArchetype : WieldableArchetype
    {
        public RangedWeaponArchetype(
            string id,
            string displayName,
            Skills.SkillType skillType,
            string canonicalProfileKey,
            float? defaultMovementModifier = null,
            IEnumerable<string>? tags = null)
            : base(
                id,
                displayName,
                skillType,
                canonicalProfileKey,
                EquipSlot.TwoHands,
                Handedness.TwoHanded,
                defaultMovementModifier,
                tags != null ? tags.Concat(new[] { EquipmentTags.Ranged }) : new[] { EquipmentTags.Ranged })
        {
        }
    }

    public class MagicWeaponArchetype : WieldableArchetype
    {
        public MagicWeaponArchetype(
            string id,
            string displayName,
            Skills.SkillType skillType,
            string canonicalProfileKey,
            Handedness handedness = Handedness.TwoHanded,
            float? defaultMovementModifier = null,
            IEnumerable<string>? tags = null)
            : base(
                id,
                displayName,
                skillType,
                canonicalProfileKey,
                handedness == Handedness.OneHanded ? EquipSlot.RightHand : EquipSlot.TwoHands,
                handedness,
                defaultMovementModifier,
                tags != null ? tags.Concat(new[] { EquipmentTags.Magic }) : new[] { EquipmentTags.Magic })
        {
        }
    }

    public class ToolArchetype : WieldableArchetype
    {
        public ToolArchetype(
            string id,
            string displayName,
            Skills.SkillType skillType,
            string canonicalProfileKey,
            Handedness handedness = Handedness.OneHanded,
            IEnumerable<string>? tags = null)
            : base(
                id,
                displayName,
                skillType,
                canonicalProfileKey,
                handedness == Handedness.OneHanded ? EquipSlot.RightHand : EquipSlot.TwoHands,
                handedness,
                null,
                tags)
        {
        }
    }

    public class ShieldArchetype : HandheldArchetype
    {
        public ShieldArchetype(
            string id,
            string displayName,
            bool canParry,
            float? defaultMovementModifier = null,
            IEnumerable<string>? tags = null)
            : base(
                id,
                displayName,
                EquipSlot.LeftHand,
                Handedness.Offhand,
                defaultMovementModifier,
                canParry
                    ? (tags != null ? tags.Concat(new[] { EquipmentTags.Offhand, EquipmentTags.ParryCapable }) : new[] { EquipmentTags.Offhand, EquipmentTags.ParryCapable })
                    : (tags != null ? tags.Concat(new[] { EquipmentTags.Offhand }) : new[] { EquipmentTags.Offhand }))
        {
            CanParry = canParry;
        }

        public bool CanParry { get; }

        public virtual float? GetBlockPoiseMultiplier(Humanoid blocker, bool isParry) => null;
    }

    public class WearableArchetype : EquippableArchetype
    {
        public WearableArchetype(
            string id,
            string displayName,
            EquipSlot slot,
            float? defaultMovementModifier = null,
            IEnumerable<string>? tags = null)
            : base(id, displayName, slot, defaultMovementModifier, tags)
        {
        }
    }

    public class ConsumableArchetype : ItemArchetype
    {
        public ConsumableArchetype(string id, string displayName, IEnumerable<string>? tags = null)
            : base(id, displayName, isStackable: true, tags: tags)
        {
        }
    }

    public class AmmoArchetype : ItemArchetype
    {
        public AmmoArchetype(string id, string displayName, IEnumerable<string>? tags = null)
            : base(id, displayName, isStackable: true, tags: tags)
        {
        }
    }

    public class ResourceArchetype : ItemArchetype
    {
        public ResourceArchetype(string id, string displayName, bool isStackable = true, IEnumerable<string>? tags = null)
            : base(id, displayName, isStackable, tags)
        {
        }
    }
}
