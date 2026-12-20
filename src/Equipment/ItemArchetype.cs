#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using VikingLib.Combat;
using VikingLib.Combat.Attacks;
using VikingLib.Configuration;
using VikingLib.Stats;
using VikingLib.UI.Tooltip.Model;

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

        [Obsolete("Override BuildTooltip(...) instead. Retained temporarily for downstream mod compatibility.")]
        public virtual IEnumerable<string>? GetTooltipLines(ItemDrop.ItemData item, Player? player) => null;

        /// <summary>
        /// Builds a structured <see cref="TooltipDocument"/> for this item archetype.
        /// Subclasses can override this or customize <see cref="CreateBaseTooltipInput"/>.
        /// </summary>
        public virtual TooltipDocument? BuildTooltip(
            ItemDrop.ItemData item,
            Player? player,
            bool isExtended,
            int? stackOverride = null,
            int? qualityOverride = null)
        {
            return BuildDefaultTooltip(item, player, isExtended, stackOverride, qualityOverride, this);
        }

        /// <summary>
        /// Builds a default <see cref="TooltipDocument"/> for any <see cref="ItemDrop.ItemData"/>,
        /// optionally incorporating legacy <see cref="GetTooltipLines"/> from <paramref name="archetype"/>.
        /// </summary>
        public static TooltipDocument? BuildDefaultTooltip(
            ItemDrop.ItemData item,
            Player? player,
            bool isExtended,
            int? stackOverride = null,
            int? qualityOverride = null,
            ItemArchetype? archetype = null)
        {
            if (item?.m_shared == null) return null;

            var input = CreateBaseTooltipInput(item, player, stackOverride, qualityOverride, archetype);
            var doc = TooltipDocumentBuilder.Build(input);
            AppendLegacyTooltipLines(doc, item, player, archetype);
            AppendStatusEffectCallouts(doc, item);
            return doc;
        }

        protected static ItemTooltipInput CreateBaseTooltipInput(
            ItemDrop.ItemData item,
            Player? player,
            int? stackOverride,
            int? qualityOverride,
            ItemArchetype? archetype = null)
        {
            var shared = item.m_shared;
            int quality = qualityOverride ?? item.m_quality;
            int stack = stackOverride ?? item.m_stack;
            float maxDurability = shared.m_useDurability ? item.GetMaxDurability(quality) : 0f;
            float? durability01 = maxDurability > 0f ? Mathf.Clamp01(item.m_durability / maxDurability) : null;
            string? durabilityText = maxDurability > 0f
                ? string.Format(CultureInfo.InvariantCulture, "{0:0}/{1:0}", Mathf.Max(0f, item.m_durability), maxDurability)
                : null;

            string title = LocalizeSafe(shared.m_name);
            string? subtitle = archetype != null && !string.IsNullOrWhiteSpace(archetype.DisplayName)
                ? archetype.DisplayName
                : FormatItemTypeSubtitle(shared.m_itemType);
            string? flavor = !string.IsNullOrWhiteSpace(shared.m_description)
                ? LocalizeSafe(shared.m_description)
                : null;

            bool teleportable = shared.m_teleportable || (ZoneSystem.instance != null && ZoneSystem.instance.GetGlobalKey(GlobalKeys.TeleportAll));

            return new ItemTooltipInput
            {
                Title = title,
                Subtitle = subtitle,
                Quality = shared.m_maxQuality > 1 ? quality : null,
                MaxQuality = shared.m_maxQuality > 1 ? shared.m_maxQuality : null,
                QualityStyle = shared.m_maxQuality > 1 ? QualityDisplayStyle.Stars : QualityDisplayStyle.None,
                FlavorText = flavor,
                Stack = shared.m_maxStackSize > 1 ? stack : null,
                MaxStack = shared.m_maxStackSize > 1 ? shared.m_maxStackSize : null,
                Durability01 = durability01,
                DurabilityText = durabilityText,
                Teleportable = teleportable,
                IsConsumable = shared.m_itemType == ItemDrop.ItemData.ItemType.Consumable,
                MovementModifier = shared.m_movementModifier,
                Weight = item.GetWeight(stackOverride ?? -1),
                UnitWeight = item.GetWeight(1),
                Crafter = !string.IsNullOrWhiteSpace(item.m_crafterName) ? item.m_crafterName : null
            };
        }

        protected static void AppendLegacyTooltipLines(
            TooltipDocument doc,
            ItemDrop.ItemData item,
            Player? player,
            ItemArchetype? archetype)
        {
            if (archetype == null) return;
#pragma warning disable CS0618
            var lines = archetype.GetTooltipLines(item, player);
#pragma warning restore CS0618
            if (lines == null) return;

            int order = 80;
            foreach (var line in lines)
            {
                if (!string.IsNullOrWhiteSpace(line))
                {
                    doc.AddText(LocalizeSafe(line), TooltipTone.Muted, italic: false, TooltipVisibility.Always, order++);
                }
            }
        }

        protected static void AppendStatusEffectCallouts(TooltipDocument doc, ItemDrop.ItemData item)
        {
            var shared = item.m_shared;
            if (shared.m_equipStatusEffect != null)
            {
                string seText = LocalizeSafe(shared.m_equipStatusEffect.GetTooltipString());
                if (!string.IsNullOrWhiteSpace(seText))
                {
                    doc.AddCallout(
                        title: LocalizeSafe(shared.m_equipStatusEffect.m_name),
                        body: seText.Trim(),
                        tag: null,
                        tone: TooltipTone.Magic,
                        visibility: TooltipVisibility.Always,
                        order: 60,
                        iconId: "keystone");
                }
            }

            if (shared.m_setStatusEffect != null && shared.m_setSize > 0)
            {
                string setText = LocalizeSafe(shared.m_setStatusEffect.GetTooltipString());
                if (!string.IsNullOrWhiteSpace(setText))
                {
                    int equippedCount = 0;
                    var inv = Player.m_localPlayer?.GetInventory();
                    if (inv != null && !string.IsNullOrEmpty(shared.m_setName))
                    {
                        var equipped = inv.GetEquippedItems();
                        for (int i = 0; i < equipped.Count; i++)
                        {
                            if (equipped[i]?.m_shared != null &&
                                string.Equals(equipped[i].m_shared.m_setName, shared.m_setName, StringComparison.Ordinal))
                            {
                                equippedCount++;
                            }
                        }
                    }
                    string setDisplayName = LocalizeSafe(shared.m_setStatusEffect.m_name);
                    if (string.IsNullOrWhiteSpace(setDisplayName))
                    {
                        setDisplayName = shared.m_setName;
                    }

                    TooltipTone setTone = equippedCount >= shared.m_setSize
                        ? TooltipTone.Positive
                        : TooltipTone.Accent;

                    doc.AddCallout(
                        title: $"Set: {setDisplayName} ({equippedCount}/{shared.m_setSize})",
                        body: setText.Trim(),
                        tag: null,
                        tone: setTone,
                        visibility: TooltipVisibility.Always,
                        order: 65,
                        iconId: "armor");
                }
            }

            if (shared.m_fullAdrenalineSE != null)
            {
                string seName = LocalizeSafe(shared.m_fullAdrenalineSE.m_name);
                string seText = LocalizeSafe(shared.m_fullAdrenalineSE.GetTooltipString());
                if (!string.IsNullOrWhiteSpace(seText))
                {
                    string title = shared.m_maxAdrenaline > 0.01f
                        ? (string.IsNullOrWhiteSpace(seName)
                            ? $"Adrenaline ({shared.m_maxAdrenaline:0.#})"
                            : $"Adrenaline ({shared.m_maxAdrenaline:0.#}): {seName}")
                        : (!string.IsNullOrWhiteSpace(seName) ? seName : "Adrenaline");

                    doc.AddCallout(
                        title: title,
                        body: seText.Trim(),
                        tag: null,
                        tone: TooltipTone.Accent,
                        visibility: TooltipVisibility.Always,
                        order: 62,
                        iconId: "keystone");
                }
            }
        }

        protected static string LocalizeSafe(string? text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            return Localization.instance != null ? Localization.instance.Localize(text) : text!;
        }

        private static string? FormatItemTypeSubtitle(ItemDrop.ItemData.ItemType itemType)
        {
            return itemType switch
            {
                ItemDrop.ItemData.ItemType.OneHandedWeapon => "One-Handed Weapon",
                ItemDrop.ItemData.ItemType.TwoHandedWeapon => "Two-Handed Weapon",
                ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft => "Two-Handed Weapon",
                ItemDrop.ItemData.ItemType.Bow => "Bow",
                ItemDrop.ItemData.ItemType.Shield => "Shield",
                ItemDrop.ItemData.ItemType.Helmet => "Helmet",
                ItemDrop.ItemData.ItemType.Chest => "Chest Armor",
                ItemDrop.ItemData.ItemType.Legs => "Leg Armor",
                ItemDrop.ItemData.ItemType.Shoulder => "Cape",
                ItemDrop.ItemData.ItemType.Utility => "Utility",
                ItemDrop.ItemData.ItemType.Trinket => "Trinket",
                ItemDrop.ItemData.ItemType.Consumable => "Consumable",
                ItemDrop.ItemData.ItemType.Ammo or ItemDrop.ItemData.ItemType.AmmoNonEquipable => "Ammunition",
                ItemDrop.ItemData.ItemType.Tool => "Tool",
                ItemDrop.ItemData.ItemType.Torch => "Torch",
                ItemDrop.ItemData.ItemType.Trophy => "Trophy",
                ItemDrop.ItemData.ItemType.Material => "Material",
                _ => null
            };
        }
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
        public virtual bool? HasSecondaryAttack => null;
        public virtual bool IsAttackRanged(bool isSecondary) => false;
        public virtual void OnAttackerModifiers(DamageContext ctx, WeaponAttackInfo attackInfo) { }
        public virtual void OnParry(Humanoid defender, Character? attacker, HitData hit) { }
        public virtual float GetAttackSpeedMultiplier(Humanoid character, ItemDrop.ItemData weapon, Attack? attack, bool isSecondary) => 1.0f;
        public virtual float AdjustAnimEventSpeed(Humanoid character, ItemDrop.ItemData weapon, Attack? attack, bool isSecondary, float speedScale) => speedScale;

        public override TooltipDocument? BuildTooltip(
            ItemDrop.ItemData item,
            Player? player,
            bool isExtended,
            int? stackOverride = null,
            int? qualityOverride = null)
        {
            if (item?.m_shared == null) return null;

            var input = CreateBaseTooltipInput(item, player, stackOverride, qualityOverride, this);
            int quality = qualityOverride ?? item.m_quality;
            float worldLevel = Game.m_worldLevel;
            var baseDamages = item.GetDamage(quality, worldLevel);
            var profile = WeaponAttackRegistry.GetProfile(item);

            var primaryAttack = item.m_shared.m_attack;
            if (primaryAttack != null && primaryAttack.m_attackType != Attack.AttackType.None)
            {
                int chainLevels = Math.Max(1, profile.PrimaryChainLength);
                for (int i = 1; i <= chainLevels; i++)
                {
                    string stepKey = $"primary_{i}";
                    var step = BuildAttackStep(item, player, baseDamages, primaryAttack, profile, stepKey, isSecondary: false);
                    if (step != null)
                    {
                        input.Attacks.Add(step);
                    }
                }
            }

            var secondaryAttack = item.m_shared.m_secondaryAttack;
            bool hasSecondary = profile.HasSecondary || (HasSecondaryAttack ?? item.HaveSecondaryAttack());
            if (hasSecondary && secondaryAttack != null && (profile.HasSecondary || secondaryAttack.m_attackType != Attack.AttackType.None))
            {
                var secKeys = profile.GetSecondaryStepKeys().ToList();
                if (secKeys.Count == 0)
                {
                    secKeys.Add("secondary");
                }

                foreach (string secKey in secKeys)
                {
                    var step = BuildAttackStep(item, player, baseDamages, secondaryAttack, profile, secKey, isSecondary: true);
                    if (step != null)
                    {
                        input.Attacks.Add(step);
                    }
                }
            }

            if (item.m_shared.m_blockPower > 0f)
            {
                float skillFactor = player != null ? player.GetSkillFactor(Skills.SkillType.Blocking) : 0f;
                input.Block = new BlockInput
                {
                    Label = "Block",
                    BlockValue = Mathf.RoundToInt(item.GetBlockPower(quality, skillFactor)),
                    CanParry = item.m_shared.m_timedBlockBonus > 1.01f,
                    ParryBonus = item.m_shared.m_timedBlockBonus
                };
            }

            var doc = TooltipDocumentBuilder.Build(input);
            AppendLegacyTooltipLines(doc, item, player, this);
            AppendStatusEffectCallouts(doc, item);
            return doc;
        }

        private AttackStepInput? BuildAttackStep(
            ItemDrop.ItemData item,
            Player? player,
            HitData.DamageTypes baseDamages,
            Attack nativeAttack,
            WeaponAttackProfile profile,
            string stepKey,
            bool isSecondary)
        {
            DamagePipeline.EvaluatePreviewDamages(
                player,
                item,
                baseDamages,
                SkillType,
                out var ranges,
                out _,
                out _,
                stepKey);

            var stepMods = profile.GetStep(stepKey);
            // Archetype & profile own melee-vs-ranged topology (never infer from stray m_attackProjectile fields).
            bool isProjectile = stepMods.IsRanged ??
                                (IsAttackRanged(isSecondary) ||
                                 nativeAttack.m_attackType == Attack.AttackType.Projectile ||
                                 nativeAttack.m_attackType == Attack.AttackType.TriggerProjectile);

            var components = new List<DamageComponentInput>();
            foreach (var kvp in ranges)
            {
                if (kvp.Value.Max <= 0.01f && kvp.Value.Min <= 0.01f) continue;
                components.Add(new DamageComponentInput(
                    damageType: kvp.Key.ToString(),
                    minValue: kvp.Value.Min,
                    maxValue: kvp.Value.Max));
            }

            float staminaCost = stepMods.StaminaCost ?? nativeAttack.m_attackStamina;
            bool staminaPerSec = false;
            if (nativeAttack.m_drawStaminaDrain > 0f && (nativeAttack.m_bowDraw || SkillType == Skills.SkillType.Bows))
            {
                staminaCost = player != null
                    ? CharacterStatManager.GetEffectiveActionCost(nativeAttack.m_drawStaminaDrain, player, CharacterStatType.BowDrawStaminaEfficiency)
                    : nativeAttack.m_drawStaminaDrain;
                staminaPerSec = true;
            }
            else if (nativeAttack.m_requiresReload && nativeAttack.m_reloadStaminaDrain > 0f)
            {
                staminaCost = player != null
                    ? CharacterStatManager.GetEffectiveActionCost(nativeAttack.m_reloadStaminaDrain, player, CharacterStatType.CrossbowReloadStaminaEfficiency)
                    : nativeAttack.m_reloadStaminaDrain;
                staminaPerSec = true;
            }

            bool canCleave = !isProjectile && stepMods.Cleave > 0.001f;
            float staggerMult = stepMods.StaggerMultiplier ?? (nativeAttack.m_staggerMultiplier > 0.01f ? nativeAttack.m_staggerMultiplier : 1f);

            var traitPills = new List<TooltipPill>();
            float eitrCost = stepMods.EitrCost ?? nativeAttack.m_attackEitr;
            if (eitrCost > 0f)
            {
                traitPills.Add(new TooltipPill("eitr", eitrCost.ToString("0.#", CultureInfo.InvariantCulture), "Eitr", TooltipTone.Magic));
            }

            float healthCost = nativeAttack.m_attackHealth;
            float healthPctCost = nativeAttack.m_attackHealthPercentage;
            if (healthPctCost > 0f)
            {
                traitPills.Add(new TooltipPill("blood_magic", $"{healthPctCost:0.#}%", "Health", TooltipTone.Danger));
            }
            else if (healthCost > 0f)
            {
                traitPills.Add(new TooltipPill("blood_magic", healthCost.ToString("0.#", CultureInfo.InvariantCulture), "Health", TooltipTone.Danger));
            }

            // Skip empty attack steps for non-combat wieldables (e.g., Lanterns, Butcher Knife, Sparkler)
            if (components.Count == 0 && eitrCost <= 0f && healthCost <= 0f && healthPctCost <= 0f)
            {
                return null;
            }

            if (!string.IsNullOrWhiteSpace(stepMods.TraitLabel) && !string.IsNullOrWhiteSpace(stepMods.TraitValue))
            {
                bool duplicatesStagger = staggerMult > 1.01f &&
                                         stepMods.TraitLabel!.IndexOf("Stagger", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!duplicatesStagger)
                {
                    traitPills.Add(new TooltipPill("stagger", stepMods.TraitValue!, stepMods.TraitLabel!, TooltipTone.Accent));
                }
            }

            return new AttackStepInput
            {
                IsSecondary = isSecondary,
                AngleDegrees = isProjectile ? 0f : (stepMods.AngleDegrees ?? nativeAttack.m_attackAngle),
                ReachMeters = isProjectile ? 0f : (stepMods.ReachMeters ?? nativeAttack.m_attackRange),
                LeftIconId = ResolveAttackLeftIconId(item, isProjectile),
                SpellDescription = components.Count == 0 ? ResolveSpellDescription(item) : null,
                DamageComponents = components,
                StaminaCost = staminaCost,
                StaminaPerSecond = staminaPerSec,
                CleavePercent = canCleave ? stepMods.Cleave * 100f : null,
                BackstabBonus = item.m_shared.m_backstabBonus,
                StaggerMultiplier = staggerMult,
                TraitPills = traitPills
            };
        }

        protected virtual string? ResolveAttackLeftIconId(ItemDrop.ItemData item, bool isProjectile) =>
            isProjectile ? "ranged" : null;

        protected virtual string? ResolveSpellDescription(ItemDrop.ItemData item) => null;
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

        public override bool IsAttackRanged(bool isSecondary) =>
            isSecondary && string.Equals(Id, EquipmentIds.Spear1H, StringComparison.OrdinalIgnoreCase);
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

        public override bool? HasSecondaryAttack => false;
        public override bool IsAttackRanged(bool isSecondary) => true;

        public override TooltipDocument? BuildTooltip(
            ItemDrop.ItemData item,
            Player? player,
            bool isExtended,
            int? stackOverride = null,
            int? qualityOverride = null)
        {
            if (item?.m_shared == null) return null;

            Attack? primaryAttack = item.m_shared.m_attack;
            Projectile? proj = primaryAttack?.m_attackProjectile != null
                ? primaryAttack.m_attackProjectile.GetComponent<Projectile>()
                : null;
            GameObject? spawnOnHit = proj?.m_spawnOnHit ?? primaryAttack?.m_spawnOnHit ?? item.m_shared.m_spawnOnHit;
            if (spawnOnHit == null)
            {
                return base.BuildTooltip(item, player, isExtended, stackOverride, qualityOverride);
            }

            var input = CreateBaseTooltipInput(item, player, stackOverride, qualityOverride, this);
            float staminaCost = primaryAttack?.m_attackStamina ?? 0f;

            var aoe = spawnOnHit.GetComponent<Aoe>();
            if (aoe != null && aoe.m_damage.GetTotalDamage() > 0.01f)
            {
                var components = ExtractAoeDamageComponents(aoe.m_damage);
                var pills = BuildAoeTraitPills(aoe);

                input.Attacks.Add(new AttackStepInput
                {
                    IsSecondary = false,
                    LeftIconId = "ranged",
                    DamageComponents = components,
                    StaminaCost = staminaCost,
                    BackstabBonus = 1f,
                    StaggerMultiplier = 1f,
                    TraitPills = pills
                });
            }
            else if (spawnOnHit.GetComponent<Character>() is Character spawnedChar)
            {
                string charName = !string.IsNullOrWhiteSpace(spawnedChar.m_name)
                    ? LocalizeSafe(spawnedChar.m_name)
                    : spawnOnHit.name;

                input.Attacks.Add(new AttackStepInput
                {
                    IsSecondary = false,
                    LeftIconId = "ranged",
                    SpellDescription = $"Spawns {charName} on impact.",
                    StaminaCost = staminaCost,
                    BackstabBonus = 1f,
                    StaggerMultiplier = 1f
                });
            }
            else if (aoe != null)
            {
                var pills = BuildAoeTraitPills(aoe);
                string desc;
                if (aoe.m_spawnOnHitTerrain != null)
                {
                    desc = "Forms solid basalt platforms on lava.";
                }
                else if (!string.IsNullOrWhiteSpace(aoe.m_statusEffect))
                {
                    string seName = ResolveStatusEffectName(aoe.m_statusEffect);
                    desc = $"Applies {seName} in an area.";
                }
                else
                {
                    desc = "Detonates on impact.";
                }

                input.Attacks.Add(new AttackStepInput
                {
                    IsSecondary = false,
                    LeftIconId = "ranged",
                    SpellDescription = desc,
                    StaminaCost = staminaCost,
                    BackstabBonus = 1f,
                    StaggerMultiplier = 1f,
                    TraitPills = pills
                });
            }
            else
            {
                return base.BuildTooltip(item, player, isExtended, stackOverride, qualityOverride);
            }

            var doc = TooltipDocumentBuilder.Build(input);
            AppendLegacyTooltipLines(doc, item, player, this);
            AppendStatusEffectCallouts(doc, item);
            return doc;
        }

        private static List<DamageComponentInput> ExtractAoeDamageComponents(HitData.DamageTypes dmg)
        {
            var list = new List<DamageComponentInput>();
            AddIfPositive(list, "Blunt", dmg.m_blunt);
            AddIfPositive(list, "Slash", dmg.m_slash);
            AddIfPositive(list, "Pierce", dmg.m_pierce);
            AddIfPositive(list, "Fire", dmg.m_fire);
            AddIfPositive(list, "Frost", dmg.m_frost);
            AddIfPositive(list, "Lightning", dmg.m_lightning);
            AddIfPositive(list, "Poison", dmg.m_poison);
            AddIfPositive(list, "Spirit", dmg.m_spirit);
            AddIfPositive(list, "Chop", dmg.m_chop);
            AddIfPositive(list, "Pickaxe", dmg.m_pickaxe);
            return list;
        }

        private static void AddIfPositive(List<DamageComponentInput> list, string damageType, float amount)
        {
            if (amount > 0.01f)
            {
                list.Add(new DamageComponentInput(damageType, amount, amount));
            }
        }

        private static List<TooltipPill> BuildAoeTraitPills(Aoe aoe)
        {
            var pills = new List<TooltipPill>();
            if (aoe.m_radius > 0.01f)
            {
                pills.Add(new TooltipPill(
                    "ranged",
                    string.Format(CultureInfo.InvariantCulture, "{0:0.#}m", aoe.m_radius),
                    "Radius",
                    TooltipTone.Accent));
            }

            if (aoe.m_hitInterval > 0.01f && aoe.m_ttl > 0.01f)
            {
                pills.Add(new TooltipPill(
                    string.Empty,
                    string.Format(CultureInfo.InvariantCulture, "{0:0.#}s", aoe.m_ttl),
                    "Cloud",
                    TooltipTone.Positive));
            }
            else if (aoe.m_hitAfterTtl && aoe.m_ttl > 0.01f)
            {
                pills.Add(new TooltipPill(
                    string.Empty,
                    string.Format(CultureInfo.InvariantCulture, "{0:0.#}s", aoe.m_ttl),
                    "Fuse",
                    TooltipTone.Accent));
            }

            if (!string.IsNullOrWhiteSpace(aoe.m_statusEffect))
            {
                pills.Add(new TooltipPill(
                    "keystone",
                    ResolveStatusEffectName(aoe.m_statusEffect),
                    "Effect",
                    TooltipTone.Magic));
            }

            return pills;
        }

        private static string ResolveStatusEffectName(string effectName)
        {
            if (ObjectDB.instance != null)
            {
                StatusEffect? se = ObjectDB.instance.GetStatusEffect(effectName.GetStableHashCode());
                if (se != null && !string.IsNullOrWhiteSpace(se.m_name))
                {
                    return LocalizeSafe(se.m_name);
                }
            }
            return effectName;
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

        public override bool? HasSecondaryAttack => false;
        public override bool IsAttackRanged(bool isSecondary) => true;

        protected override string? ResolveAttackLeftIconId(ItemDrop.ItemData item, bool isProjectile)
        {
            if (item?.m_shared?.m_skillType == Skills.SkillType.BloodMagic)
            {
                return "blood_magic";
            }
            return "eitr";
        }

        protected override string? ResolveSpellDescription(ItemDrop.ItemData item)
        {
            string prefab = item?.m_dropPrefab != null ? item.m_dropPrefab.name : (item?.m_shared?.m_name ?? string.Empty);
            return prefab switch
            {
                "StaffShield" => "Casts a protective magic barrier around nearby allies.",
                "StaffSkeleton" => "Raises a friendly skeleton warrior to fight for you.",
                "StaffRedTroll" => "Summons a hostile charred troll at the target location.",
                "StaffFrostOrbs" => "Conjures orbiting frost orbs that chill nearby foes.",
                "StaffOrbofAhri" => "Releases an arcane orb that channels magic at the target.",
                "StaffSpiritCaller" => "Summons an ethereal spirit to aid you in battle.",
                _ => "Channels a magical spell."
            };
        }
    }

    public class ToolArchetype : HandheldArchetype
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
                handedness == Handedness.OneHanded ? EquipSlot.RightHand : EquipSlot.TwoHands,
                handedness,
                null,
                tags)
        {
            SkillType = skillType;
            CanonicalProfileKey = canonicalProfileKey;
        }

        public Skills.SkillType SkillType { get; }
        public string CanonicalProfileKey { get; }

        public override TooltipDocument? BuildTooltip(
            ItemDrop.ItemData item,
            Player? player,
            bool isExtended,
            int? stackOverride = null,
            int? qualityOverride = null)
        {
            if (item?.m_shared == null) return null;
            // Tools (Hammer, Hoe, Cultivator, Feaster, Scythe, FishingRod, GrapplingHook) are non-combat utility items.
            return BuildDefaultTooltip(item, player, isExtended, stackOverride, qualityOverride, this);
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

        public override TooltipDocument? BuildTooltip(
            ItemDrop.ItemData item,
            Player? player,
            bool isExtended,
            int? stackOverride = null,
            int? qualityOverride = null)
        {
            if (item?.m_shared == null) return null;

            var input = CreateBaseTooltipInput(item, player, stackOverride, qualityOverride, this);
            int quality = qualityOverride ?? item.m_quality;
            float skillFactor = player != null ? player.GetSkillFactor(Skills.SkillType.Blocking) : 0f;
            float blockPower = item.GetBlockPower(quality, skillFactor);

            input.Block = new BlockInput
            {
                Label = "Block",
                BlockValue = Mathf.RoundToInt(blockPower),
                CanParry = CanParry && item.m_shared.m_timedBlockBonus > 1.01f,
                ParryBonus = item.m_shared.m_timedBlockBonus
            };

            if (ModConfig.ModEnabled.Value && ModConfig.ShieldPoiseRetaliationEnabled.Value)
            {
                float blockPoise = blockPower * Combat.Stagger.StaggerManager.GetShieldPoiseMultiplier(item, isParry: false);
                string poiseBody = $"Block Poise: {blockPoise:0}";
                if (input.Block.CanParry)
                {
                    float statMult = player != null ? CharacterStatManager.GetStat(player, CharacterStatType.ParryPoiseMultiplier) : 1f;
                    float parryPoise = blockPower * item.m_shared.m_timedBlockBonus * statMult * Combat.Stagger.StaggerManager.GetShieldPoiseMultiplier(item, isParry: true);
                    poiseBody += $" · Parry Poise: {parryPoise:0}";
                }
                input.Callouts.Add(new CalloutInput("Poise Retaliation", poiseBody, "Defense", TooltipTone.Accent, "stagger", TooltipVisibility.Always));
            }

            var doc = TooltipDocumentBuilder.Build(input);
            AppendLegacyTooltipLines(doc, item, player, this);
            AppendStatusEffectCallouts(doc, item);
            return doc;
        }
    }

    public class WearableArchetype : EquippableArchetype
    {
        public virtual bool GrantsBodyArmor => Slot is EquipSlot.Helmet or EquipSlot.Chest or EquipSlot.Legs or EquipSlot.Cape;

        public WearableArchetype(
            string id,
            string displayName,
            EquipSlot slot,
            float? defaultMovementModifier = null,
            IEnumerable<string>? tags = null)
            : base(id, displayName, slot, defaultMovementModifier, tags)
        {
        }

        public override TooltipDocument? BuildTooltip(
            ItemDrop.ItemData item,
            Player? player,
            bool isExtended,
            int? stackOverride = null,
            int? qualityOverride = null)
        {
            if (item?.m_shared == null) return null;

            var input = CreateBaseTooltipInput(item, player, stackOverride, qualityOverride, this);
            int quality = qualityOverride ?? item.m_quality;
            float armor = GrantsBodyArmor ? item.GetArmor(quality, Game.m_worldLevel) : 0f;

            var resistances = new List<TooltipMetric>();
            if (item.m_shared.m_damageModifiers != null)
            {
                foreach (var mod in item.m_shared.m_damageModifiers)
                {
                    if (mod.m_modifier == HitData.DamageModifier.Normal) continue;
                    float mult = Combat.Defense.EntityDefenseRegistry.ToFloatMultiplier(mod.m_modifier);
                    TooltipTone tone = mult > 1.001f ? TooltipTone.Danger : TooltipTone.Positive;
                    string multText = string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.##}x", mult);
                    resistances.Add(new TooltipMetric(
                        label: string.Empty,
                        value: multText,
                        tone: tone,
                        iconId: $"damage_{mod.m_type.ToString().ToLowerInvariant()}"));
                }
            }

            if (armor > 0f || resistances.Count > 0)
            {
                input.Armor = new ArmorInput
                {
                    Armor = armor,
                    Resistances = resistances
                };
            }

            var doc = TooltipDocumentBuilder.Build(input);
            AppendLegacyTooltipLines(doc, item, player, this);
            AppendStatusEffectCallouts(doc, item);
            return doc;
        }
    }

    public class UtilityArchetype : WearableArchetype
    {
        public override bool GrantsBodyArmor => false;

        public UtilityArchetype(string id, string displayName, IEnumerable<string>? tags = null)
            : base(id, displayName, EquipSlot.Utility, defaultMovementModifier: null, tags: tags)
        {
        }
    }

    public class TrinketArchetype : WearableArchetype
    {
        public override bool GrantsBodyArmor => false;

        public TrinketArchetype(string id, string displayName, IEnumerable<string>? tags = null)
            : base(id, displayName, EquipSlot.Trinket, defaultMovementModifier: null, tags: tags)
        {
        }
    }

    public class ThrownWeaponArchetype : WieldableArchetype
    {
        public ThrownWeaponArchetype(
            string id,
            string displayName,
            Skills.SkillType skillType,
            string weaponFamilyKey,
            IEnumerable<string>? tags = null)
            : base(
                id,
                displayName,
                skillType,
                weaponFamilyKey,
                EquipSlot.RightHand,
                Handedness.OneHanded,
                defaultMovementModifier: null,
                tags: tags != null ? tags.Concat(new[] { EquipmentTags.Ranged }) : new[] { EquipmentTags.Ranged })
        {
        }

        public override bool? HasSecondaryAttack => false;
        public override bool IsAttackRanged(bool isSecondary) => true;

        public override TooltipDocument? BuildTooltip(
            ItemDrop.ItemData item,
            Player? player,
            bool isExtended,
            int? stackOverride = null,
            int? qualityOverride = null)
        {
            if (item?.m_shared == null) return null;

            Attack? primaryAttack = item.m_shared.m_attack;
            Projectile? proj = primaryAttack?.m_attackProjectile != null
                ? primaryAttack.m_attackProjectile.GetComponent<Projectile>()
                : null;
            GameObject? spawnOnHit = proj?.m_spawnOnHit ?? primaryAttack?.m_spawnOnHit ?? item.m_shared.m_spawnOnHit;
            if (spawnOnHit == null)
            {
                return base.BuildTooltip(item, player, isExtended, stackOverride, qualityOverride);
            }

            var input = CreateBaseTooltipInput(item, player, stackOverride, qualityOverride, this);
            float staminaCost = primaryAttack?.m_attackStamina ?? 0f;

            var aoe = spawnOnHit.GetComponent<Aoe>();
            if (aoe != null && aoe.m_damage.GetTotalDamage() > 0.01f)
            {
                var components = ExtractAoeDamageComponents(aoe.m_damage);
                var pills = BuildAoeTraitPills(aoe);

                input.Attacks.Add(new AttackStepInput
                {
                    IsSecondary = false,
                    LeftIconId = "ranged",
                    DamageComponents = components,
                    StaminaCost = staminaCost,
                    BackstabBonus = 1f,
                    StaggerMultiplier = 1f,
                    TraitPills = pills
                });
            }
            else if (spawnOnHit.GetComponent<Character>() is Character spawnedChar)
            {
                string charName = !string.IsNullOrWhiteSpace(spawnedChar.m_name)
                    ? LocalizeSafe(spawnedChar.m_name)
                    : spawnOnHit.name;

                input.Attacks.Add(new AttackStepInput
                {
                    IsSecondary = false,
                    LeftIconId = "ranged",
                    SpellDescription = $"Spawns {charName} on impact.",
                    StaminaCost = staminaCost,
                    BackstabBonus = 1f,
                    StaggerMultiplier = 1f
                });
            }
            else if (aoe != null)
            {
                var pills = BuildAoeTraitPills(aoe);
                string desc;
                if (aoe.m_spawnOnHitTerrain != null)
                {
                    desc = "Forms solid basalt platforms on lava.";
                }
                else if (!string.IsNullOrWhiteSpace(aoe.m_statusEffect))
                {
                    string seName = ResolveStatusEffectName(aoe.m_statusEffect);
                    desc = $"Applies {seName} in an area.";
                }
                else
                {
                    desc = "Detonates on impact.";
                }

                input.Attacks.Add(new AttackStepInput
                {
                    IsSecondary = false,
                    LeftIconId = "ranged",
                    SpellDescription = desc,
                    StaminaCost = staminaCost,
                    BackstabBonus = 1f,
                    StaggerMultiplier = 1f,
                    TraitPills = pills
                });
            }
            else
            {
                return base.BuildTooltip(item, player, isExtended, stackOverride, qualityOverride);
            }

            var doc = TooltipDocumentBuilder.Build(input);
            AppendLegacyTooltipLines(doc, item, player, this);
            AppendStatusEffectCallouts(doc, item);
            return doc;
        }

        private static List<DamageComponentInput> ExtractAoeDamageComponents(HitData.DamageTypes dmg)
        {
            var list = new List<DamageComponentInput>();
            AddIfPositive(list, "Blunt", dmg.m_blunt);
            AddIfPositive(list, "Slash", dmg.m_slash);
            AddIfPositive(list, "Pierce", dmg.m_pierce);
            AddIfPositive(list, "Fire", dmg.m_fire);
            AddIfPositive(list, "Frost", dmg.m_frost);
            AddIfPositive(list, "Lightning", dmg.m_lightning);
            AddIfPositive(list, "Poison", dmg.m_poison);
            AddIfPositive(list, "Spirit", dmg.m_spirit);
            AddIfPositive(list, "Chop", dmg.m_chop);
            AddIfPositive(list, "Pickaxe", dmg.m_pickaxe);
            return list;
        }

        private static void AddIfPositive(List<DamageComponentInput> list, string damageType, float amount)
        {
            if (amount > 0.01f)
            {
                list.Add(new DamageComponentInput(damageType, amount, amount));
            }
        }

        private static List<TooltipPill> BuildAoeTraitPills(Aoe aoe)
        {
            var pills = new List<TooltipPill>();
            if (aoe.m_radius > 0.01f)
            {
                pills.Add(new TooltipPill(
                    "ranged",
                    string.Format(CultureInfo.InvariantCulture, "{0:0.#}m", aoe.m_radius),
                    "Radius",
                    TooltipTone.Accent));
            }

            if (aoe.m_hitInterval > 0.01f && aoe.m_ttl > 0.01f)
            {
                pills.Add(new TooltipPill(
                    string.Empty,
                    string.Format(CultureInfo.InvariantCulture, "{0:0.#}s", aoe.m_ttl),
                    "Cloud",
                    TooltipTone.Positive));
            }
            else if (aoe.m_hitAfterTtl && aoe.m_ttl > 0.01f)
            {
                pills.Add(new TooltipPill(
                    string.Empty,
                    string.Format(CultureInfo.InvariantCulture, "{0:0.#}s", aoe.m_ttl),
                    "Fuse",
                    TooltipTone.Accent));
            }

            if (!string.IsNullOrWhiteSpace(aoe.m_statusEffect))
            {
                pills.Add(new TooltipPill(
                    "keystone",
                    ResolveStatusEffectName(aoe.m_statusEffect),
                    "Effect",
                    TooltipTone.Magic));
            }

            return pills;
        }

        private static string ResolveStatusEffectName(string effectName)
        {
            if (ObjectDB.instance != null)
            {
                StatusEffect? se = ObjectDB.instance.GetStatusEffect(effectName.GetStableHashCode());
                if (se != null && !string.IsNullOrWhiteSpace(se.m_name))
                {
                    return LocalizeSafe(se.m_name);
                }
            }
            return effectName;
        }
    }

    public class ConsumableArchetype : ItemArchetype
    {
        public ConsumableArchetype(string id, string displayName, IEnumerable<string>? tags = null)
            : base(id, displayName, isStackable: true, tags: tags)
        {
        }

        public override TooltipDocument? BuildTooltip(
            ItemDrop.ItemData item,
            Player? player,
            bool isExtended,
            int? stackOverride = null,
            int? qualityOverride = null)
        {
            if (item?.m_shared == null) return null;

            var input = CreateBaseTooltipInput(item, player, stackOverride, qualityOverride, this);
            input.IsConsumable = true;

            var shared = item.m_shared;
            float eitr = shared.m_foodEitr;
            if (shared.m_food > 0f || shared.m_foodStamina > 0f || shared.m_foodEitr > 0f)
            {
                FoodModifierRegistry.EvaluateBaseValues(item, out float hp, out float stam, out float modEitr, out float regen);
                eitr = modEitr;

                float burnTime = shared.m_foodBurnTime;
                if (player != null && ModConfig.ModEnabled.Value && ModConfig.EnableCharacterStats.Value)
                {
                    burnTime *= CharacterStatManager.GetStat(player, CharacterStatType.FoodDurationMultiplier);
                }

                input.Consumable = new ConsumableInput
                {
                    Health = hp,
                    HealthRegen = regen,
                    Stamina = stam,
                    DurationSeconds = burnTime
                };
            }

            if (shared.m_consumeStatusEffect != null)
            {
                string seText = LocalizeSafe(shared.m_consumeStatusEffect.GetTooltipString());
                if (!string.IsNullOrWhiteSpace(seText))
                {
                    string seTitle = LocalizeSafe(shared.m_consumeStatusEffect.m_name);
                    float ttl = shared.m_consumeStatusEffect.m_ttl;
                    if (ttl > 0.5f)
                    {
                        string durStr = ttl >= 60f
                            ? $"{Mathf.RoundToInt(ttl / 60f)}m"
                            : $"{Mathf.RoundToInt(ttl)}s";
                        seTitle = $"{seTitle} ({durStr})";
                    }

                    input.Callouts.Add(new CalloutInput(
                        title: seTitle,
                        body: seText.Trim(),
                        tag: null,
                        tone: TooltipTone.Positive,
                        iconId: "consumable"));
                }
            }

            var doc = TooltipDocumentBuilder.Build(input);
            if (eitr > 0f)
            {
                var coreGrid = doc.Blocks.OfType<MetricGridBlock>().FirstOrDefault(b => b.Id == TooltipDocumentBuilder.CoreStatsBlockId);
                if (coreGrid == null)
                {
                    coreGrid = new MetricGridBlock(null, 2) { Id = TooltipDocumentBuilder.CoreStatsBlockId, Order = 40 };
                    doc.AddBlock(coreGrid);
                }
                coreGrid.Metrics.Add(new TooltipMetric("Eitr", eitr.ToString("0.#", CultureInfo.InvariantCulture), tone: TooltipTone.Magic, iconId: "eitr", order: 35));
            }

            AppendLegacyTooltipLines(doc, item, player, this);
            AppendStatusEffectCallouts(doc, item);
            return doc;
        }
    }

    public class FoodArchetype : ConsumableArchetype
    {
        public FoodArchetype(string id, string displayName, IEnumerable<string>? tags = null)
            : base(id, displayName, tags)
        {
        }
    }

    public class MeadArchetype : ConsumableArchetype
    {
        public MeadArchetype(string id, string displayName, IEnumerable<string>? tags = null)
            : base(id, displayName, tags)
        {
        }
    }

    public class AmmoArchetype : ItemArchetype
    {
        public AmmoArchetype(string id, string displayName, IEnumerable<string>? tags = null)
            : base(id, displayName, isStackable: true, tags: tags)
        {
        }

        public override TooltipDocument? BuildTooltip(
            ItemDrop.ItemData item,
            Player? player,
            bool isExtended,
            int? stackOverride = null,
            int? qualityOverride = null)
        {
            if (item?.m_shared == null) return null;

            var input = CreateBaseTooltipInput(item, player, stackOverride, qualityOverride, this);
            int quality = qualityOverride ?? item.m_quality;
            var dmg = item.GetDamage(quality, Game.m_worldLevel);

            var components = new List<DamageComponentInput>();
            void AddIfPos(string type, float val)
            {
                if (val > 0.01f)
                {
                    components.Add(new DamageComponentInput(type, val, val));
                }
            }

            AddIfPos("Pierce", dmg.m_pierce);
            AddIfPos("Slash", dmg.m_slash);
            AddIfPos("Blunt", dmg.m_blunt);
            AddIfPos("Fire", dmg.m_fire);
            AddIfPos("Frost", dmg.m_frost);
            AddIfPos("Lightning", dmg.m_lightning);
            AddIfPos("Poison", dmg.m_poison);
            AddIfPos("Spirit", dmg.m_spirit);

            if (components.Count > 0)
            {
                input.Attacks.Add(new AttackStepInput
                {
                    IsSecondary = false,
                    Label = "Ammo",
                    AngleDegrees = 0f,
                    ReachMeters = 0f,
                    DamageComponents = components
                });
            }

            var doc = TooltipDocumentBuilder.Build(input);
            AppendLegacyTooltipLines(doc, item, player, this);
            AppendStatusEffectCallouts(doc, item);
            return doc;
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
