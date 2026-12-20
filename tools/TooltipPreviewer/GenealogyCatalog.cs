using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using VikingLib.Combat.Attacks;
using VikingLib.Equipment.Definitions;
using VikingLib.UI.Tooltip.Model;
using VikingWeapons.Families;

namespace TooltipPreviewer
{
    public sealed class GenealogyTreeNode
    {
        public string Id { get; init; } = string.Empty;
        public string Label { get; init; } = string.Empty;
        public string Kind { get; init; } = "abstract"; // "abstract" | "archetype" | "family"
        public string? FamilyId { get; init; }
        public List<GenealogyTreeNode> Children { get; init; } = new();
        public List<int> ItemIndices { get; init; } = new();
    }

    public sealed class GenealogyItemPayload
    {
        public string PrefabId { get; init; } = string.Empty;
        public string DisplayName { get; init; } = string.Empty;
        public string FamilyId { get; init; } = string.Empty;
        public string FamilyName { get; init; } = string.Empty;
        public string ArchetypeClass { get; init; } = string.Empty;
        public List<string> InheritanceChain { get; init; } = new();
        public string ResolutionSource { get; init; } = "explicit";
        public bool IsLegacy { get; init; }
        public string RawItemType { get; init; } = string.Empty;
        public string RawSkillType { get; init; } = string.Empty;
        public List<string> Anomalies { get; init; } = new();
        public string? IconDataUri { get; init; }
        public int RelevantMask { get; init; }
        public Dictionary<string, TooltipDocument> DocumentsByMask { get; init; } = new();
    }

    public sealed class GenealogyPayload
    {
        public GenealogyTreeNode Root { get; init; } = new();
        public List<GenealogyItemPayload> Items { get; init; } = new();
        public int TotalCount => Items.Count;
        public int ExplicitCount => Items.Count(i => i.ResolutionSource == "explicit");
        public int HeuristicCount => Items.Count(i => i.ResolutionSource == "heuristic");
        public int AnomalyCount => Items.Count(i => !i.IsLegacy && i.Anomalies.Count > 0);
    }

    /// <summary>
    /// Builds the Genealogy Explorer payload directly from VikingLib's pure-C# <see cref="ItemDatabase"/>.
    /// Zero vanilla JSON parsing and zero shadow tooltip logic — every tooltip is built by the exact
    /// same <see cref="ItemDefinition.BuildTooltip"/> method used in-game.
    /// </summary>
    public static class GenealogyCatalog
    {
        private const int BitVikingWeapons = 1;
        private const int BitVikingNutrition = 2;
        private const int BitVikingClimate = 4;
        private const int BitVikingSkills = 8;

        private static readonly WeaponFamilyTuning DefaultTuning = WeaponFamilyTuning.CreateDefaults();

        public static GenealogyPayload BuildFromCatalog(string projectDir, string? iconsDir)
        {
            _ = projectDir;

            var nodeById = new Dictionary<string, GenealogyTreeNode>(StringComparer.OrdinalIgnoreCase);
            GenealogyTreeNode MakeNode(string id, string label, string kind, string? familyId = null)
            {
                var n = new GenealogyTreeNode { Id = id, Label = label, Kind = kind, FamilyId = familyId };
                nodeById[id] = n;
                return n;
            }

            var root = MakeNode("ItemArchetype", "ItemArchetype", "abstract");
            var equippable = MakeNode("EquippableArchetype", "EquippableArchetype", "abstract");
            var handheld = MakeNode("HandheldArchetype", "HandheldArchetype", "abstract");
            var wieldable = MakeNode("WieldableArchetype", "WieldableArchetype", "abstract");

            var meleeNode = MakeNode("MeleeWeaponArchetype", "MeleeWeaponArchetype", "archetype");
            var rangedNode = MakeNode("RangedWeaponArchetype", "RangedWeaponArchetype", "archetype");
            var thrownNode = MakeNode("ThrownWeaponArchetype", "ThrownWeaponArchetype", "archetype");
            var magicNode = MakeNode("MagicWeaponArchetype", "MagicWeaponArchetype", "archetype");
            var toolNode = MakeNode("ToolArchetype", "ToolArchetype", "archetype");
            var shieldNode = MakeNode("ShieldArchetype", "ShieldArchetype", "archetype");
            var wearableNode = MakeNode("WearableArchetype", "WearableArchetype", "archetype");
            var utilityNode = MakeNode("UtilityArchetype", "UtilityArchetype", "archetype");
            var trinketNode = MakeNode("TrinketArchetype", "TrinketArchetype", "archetype");
            var consumableNode = MakeNode("ConsumableArchetype", "ConsumableArchetype", "archetype");
            var foodNode = MakeNode("FoodArchetype", "FoodArchetype", "archetype");
            var meadNode = MakeNode("MeadArchetype", "MeadArchetype", "archetype");
            var ammoNode = MakeNode("AmmoArchetype", "AmmoArchetype", "archetype");
            var resourceNode = MakeNode("ResourceArchetype", "ResourceArchetype", "archetype");

            root.Children.Add(equippable);
            root.Children.Add(consumableNode);
            root.Children.Add(ammoNode);
            root.Children.Add(resourceNode);

            equippable.Children.Add(handheld);
            equippable.Children.Add(wearableNode);

            handheld.Children.Add(wieldable);
            handheld.Children.Add(toolNode);
            handheld.Children.Add(shieldNode);

            wieldable.Children.Add(meleeNode);
            wieldable.Children.Add(rangedNode);
            wieldable.Children.Add(magicNode);
            rangedNode.Children.Add(thrownNode);

            wearableNode.Children.Add(utilityNode);
            wearableNode.Children.Add(trinketNode);

            consumableNode.Children.Add(foodNode);
            consumableNode.Children.Add(meadNode);

            var familyNodes = new Dictionary<string, GenealogyTreeNode>(StringComparer.OrdinalIgnoreCase);
            var payloads = new List<GenealogyItemPayload>();

            foreach (var def in ItemDatabase.All)
            {
                if (!familyNodes.TryGetValue(def.FamilyId, out var fNode))
                {
                    fNode = MakeNode($"fam:{def.FamilyId}", def.FamilyDisplayName, "family", def.FamilyId);
                    familyNodes[def.FamilyId] = fNode;
                    if (nodeById.TryGetValue(def.ArchetypeName, out var parentNode))
                    {
                        parentNode.Children.Add(fNode);
                    }
                }

                int relevantMask = ComputeRelevantContributorMask(def);
                var docsByMask = new Dictionary<string, TooltipDocument>();
                for (int sub = relevantMask; ; sub = (sub - 1) & relevantMask)
                {
                    docsByMask[sub.ToString(CultureInfo.InvariantCulture)] = BuildDocument(def, sub);
                    if (sub == 0) break;
                }

                var baseDoc = docsByMask["0"];
                var anomalies = DetectAnomalies(def, baseDoc);
                string? iconUri = TryLoadIconDataUri(iconsDir, def.PrefabId);

                int idx = payloads.Count;
                payloads.Add(new GenealogyItemPayload
                {
                    PrefabId = def.PrefabId,
                    DisplayName = string.IsNullOrWhiteSpace(def.DisplayName) ? def.PrefabId : def.DisplayName,
                    FamilyId = def.FamilyId,
                    FamilyName = def.FamilyDisplayName,
                    ArchetypeClass = def.ArchetypeName,
                    InheritanceChain = def.InheritanceChain.Append(def.FamilyDisplayName).ToList(),
                    ResolutionSource = "explicit",
                    IsLegacy = def.IsLegacy,
                    RawItemType = FormatRawItemType(def.RawItemType),
                    RawSkillType = FormatRawSkillType(def.RawSkillType),
                    Anomalies = anomalies,
                    IconDataUri = iconUri,
                    RelevantMask = relevantMask,
                    DocumentsByMask = docsByMask
                });

                fNode.ItemIndices.Add(idx);
            }

            return new GenealogyPayload
            {
                Root = root,
                Items = payloads
            };
        }

        private static int ComputeRelevantContributorMask(ItemDefinition def)
        {
            int mask = 0;
            if (WeaponFamilyProfiles.TryBuildForFamily(def.FamilyId, DefaultTuning) != null || def.FamilyId == "shield_tower")
            {
                mask |= BitVikingWeapons;
            }
            if (def is FoodDefinition food && (food.FoodHealth > 0f || food.FoodStamina > 0f || food.FoodEitr > 0f))
            {
                mask |= BitVikingNutrition;
            }
            if (def is WearableDefinition w && w.GrantsBodyArmor && w.Armor > 0f)
            {
                mask |= BitVikingClimate;
            }
            if (def is WieldableDefinition)
            {
                mask |= BitVikingSkills;
            }
            return mask;
        }

        private static TooltipDocument BuildDocument(ItemDefinition def, int contribMask)
        {
            bool withVikingWeapons = (contribMask & BitVikingWeapons) != 0;
            bool withVikingNutrition = (contribMask & BitVikingNutrition) != 0;
            bool withVikingClimate = (contribMask & BitVikingClimate) != 0;
            bool withVikingSkills = (contribMask & BitVikingSkills) != 0;

            WeaponAttackProfile? profileOverride = withVikingWeapons
                ? WeaponFamilyProfiles.TryBuildForFamily(def.FamilyId, DefaultTuning)
                : null;
            float? moveModOverride = (withVikingWeapons && def.FamilyId == "shield_tower")
                ? DefaultTuning.TowerShieldMovementModifier
                : null;

            // Level-0 skill baseline: vanilla Skill 0 [0.25..0.55], VikingSkills fixed roll [0.25..0.40].
            var state = ItemRuntimeState.CreateDefault(
                profileOverride: profileOverride,
                rollMin: 0.25f,
                rollMax: withVikingSkills ? 0.40f : 0.55f,
                movementModifierOverride: moveModOverride);

            TooltipDocument doc = def.BuildTooltip(state);

            if (withVikingNutrition && def is FoodDefinition)
            {
                var foodProfile = VikingNutrition.Data.FoodCatalogData.TryGetCuratedProfile(def.PrefabId);
                if (foodProfile != null && foodProfile.SignatureStat.HasValue && MathF.Abs(foodProfile.SignatureValue) > 0.0001f)
                {
                    var coreGrid = doc.Blocks.OfType<MetricGridBlock>().FirstOrDefault(b => b.Id == TooltipDocumentBuilder.CoreStatsBlockId);
                    coreGrid?.Metrics.Add(new TooltipMetric(
                        label: VikingNutrition.Data.FoodCatalogData.GetStatDisplayName(foodProfile.SignatureStat.Value),
                        value: VikingNutrition.Data.FoodCatalogData.FormatStatValueOnly(foodProfile.SignatureStat.Value, foodProfile.SignatureValue),
                        tone: TooltipTone.Accent,
                        iconId: "nutrition",
                        order: 40,
                        inlineBadge: "Nourishing",
                        inlineBadgeIconId: "nutrition"));
                }
            }

            if (withVikingClimate && def is WearableDefinition wearable && wearable.GrantsBodyArmor)
            {
                var slot = def.RawItemType switch
                {
                    6 => VikingClimate.Features.Temperature.InsulationSlot.Helmet,
                    7 => VikingClimate.Features.Temperature.InsulationSlot.Chest,
                    11 => VikingClimate.Features.Temperature.InsulationSlot.Legs,
                    17 => VikingClimate.Features.Temperature.InsulationSlot.Shoulder,
                    _ => VikingClimate.Features.Temperature.InsulationSlot.Other
                };
                if (slot != VikingClimate.Features.Temperature.InsulationSlot.Other)
                {
                    bool hasFrostResist = wearable.Resistances.Any(r =>
                        string.Equals(r.DamageType, "Frost", StringComparison.OrdinalIgnoreCase) && r.Multiplier < 0.99f);
                    float insul = VikingClimate.Features.Temperature.GearInsulationDatabase.GetInsulation(
                        def.PrefabId, def.RawName, def.DisplayName, slot, hasFrostResist);
                    int insulPct = (int)MathF.Round(insul * 100f);
                    if (insulPct > 0)
                    {
                        var tagRow = doc.Blocks.OfType<TagRowBlock>().FirstOrDefault(b => b.Id == TooltipDocumentBuilder.TagsBlockId);
                        var pill = new TooltipTag($"+{insulPct}%", TooltipTone.Neutral, "insulation");
                        if (tagRow != null) tagRow.Tags.Add(pill);
                        else doc.AddTagRow(new[] { pill }, TooltipVisibility.Always, order: 10, id: TooltipDocumentBuilder.TagsBlockId);
                    }
                }
            }

            if (withVikingWeapons)
            {
                var passive = WeaponFamilyProfiles.TryGetPassiveCallout(def.FamilyId, DefaultTuning);
                if (passive.HasValue)
                {
                    if (!string.IsNullOrWhiteSpace(passive.Value.TargetAttack))
                    {
                        bool hasTarget = doc.Blocks.OfType<AttackRowBlock>()
                            .Any(r => string.Equals(r.Title, passive.Value.TargetAttack, StringComparison.OrdinalIgnoreCase));
                        if (hasTarget)
                        {
                            doc.AddAttackEffect(passive.Value.TargetAttack!, passive.Value.Title, passive.Value.Body, iconId: "keystone");
                        }
                    }
                    else
                    {
                        doc.AddCallout(passive.Value.Title, passive.Value.Body, null, TooltipTone.Accent, TooltipVisibility.Always, order: 310, id: "contrib-viking-weapons", iconId: "keystone");
                    }
                }
            }

            return doc;
        }

        private static List<string> DetectAnomalies(ItemDefinition def, TooltipDocument doc)
        {
            var list = new List<string>();
            if (def.DisplayName.StartsWith("$", StringComparison.Ordinal))
            {
                list.Add($"Unlocalized name ({def.DisplayName})");
            }
            if (def is WieldableDefinition && def is not ThrownWeaponDefinition)
            {
                if (!doc.Blocks.Any(b => b is AttackRowBlock))
                {
                    list.Add("Weapon archetype has 0 rendered attack rows (non-combat or zero-damage)");
                }
            }
            return list;
        }

        private static string? TryLoadIconDataUri(string? iconsDir, string prefab)
        {
            if (string.IsNullOrEmpty(iconsDir) || !Directory.Exists(iconsDir)) return null;
            string path = Path.Combine(iconsDir, prefab + ".png");
            if (!File.Exists(path)) return null;
            return "data:image/png;base64," + Convert.ToBase64String(File.ReadAllBytes(path));
        }

        private static string FormatRawItemType(int t) => t switch
        {
            0 => "None (0)", 1 => "Material (1)", 2 => "Consumable (2)", 3 => "OneHandedWeapon (3)",
            4 => "Bow (4)", 5 => "Shield (5)", 6 => "Helmet (6)", 7 => "Chest (7)",
            9 => "Ammo (9)", 10 => "Attach_Atgeir (10)", 11 => "Legs (11)", 12 => "Hands (12)",
            13 => "Trophy (13)", 14 => "TwoHandedWeapon (14)", 15 => "Torch (15)", 16 => "Misc (16)",
            17 => "Shoulder (17)", 18 => "Utility (18)", 19 => "Tool (19)", 20 => "Attach_Atgeir (20)",
            22 => "TwoHandedWeaponLeft (22)", 23 => "AmmoNonEquipable (23)", 24 => "Trinket (24)",
            _ => $"Unknown ({t})"
        };

        private static string FormatRawSkillType(int s) => s switch
        {
            0 => "None", 1 => "Swords", 2 => "Knives", 3 => "Clubs", 4 => "Polearms", 5 => "Spears",
            6 => "Blocking", 7 => "Axes", 8 => "Bows", 9 => "ElementalMagic", 10 => "BloodMagic",
            11 => "Unarmed", 12 => "Pickaxes", 13 => "WoodCutting", 14 => "Crossbows",
            110 => "Fishing", 112 => "Farming",
            _ => $"Skill({s})"
        };
    }
}
