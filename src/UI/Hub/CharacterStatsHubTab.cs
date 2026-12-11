#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;
using VikingLib.Combat;
using VikingLib.Combat.Defense;
using VikingLib.Patches;
using VikingLib.Stats;
using VikingLib.UI.Hub.Core;
using VikingLib.UI.Hub.Rendering;

namespace VikingLib.UI.Hub
{
    /// <summary>
    /// Structured <see cref="IStructuredHubTab"/> hosting the live Character Stats dashboard
    /// inside <see cref="VikingHubDialog"/>.
    /// </summary>
    public sealed class CharacterStatsHubTab : IStructuredHubTab
    {
        public const string TabId = "stats";

        public string Id => TabId;
        public string DisplayName => "Stats";
        public int SortOrder => 10;
        public Sprite? HubIcon => _hubIcon ??= HubSpriteAtlas.GetIcon("hub_stats");

        private static Sprite? _hubIcon;

        /// <summary>
        /// Allows external mods (e.g. VikingNutrition) to append aggregated vital sources
        /// for "Health", "Stamina", or "Eitr" breakdowns.
        /// </summary>
        public static event Action<Player, string, List<StatBreakdownEntry>>? OnCollectVitalSources;

        public HubPortalSummary GetPortalSummary()
        {
            Player? player = Player.m_localPlayer;
            if (player == null)
            {
                return new HubPortalSummary("No active character", subtitle: "Vitals & Modifiers");
            }

            float hp = player.GetHealth();
            float maxHp = player.GetMaxHealth();
            float stam = player.GetStamina();
            float maxStam = player.GetMaxStamina();
            float armor = CharacterStatManager.GetStat(player, CharacterStatType.BodyArmor);
            return new HubPortalSummary(
                statusLine: $"HP {hp:0}/{maxHp:0} • Stam {stam:0}/{maxStam:0} • Armor {armor:0}",
                subtitle: "Vitals, Resistances & Modifiers");
        }

        public HubView BuildView(HubViewContext ctx)
        {
            var view = new HubView
            {
                ViewTitle = "Character Stats",
                ShowBackToHub = true
            };

            Player? player = Player.m_localPlayer;
            if (player == null)
            {
                view.Root = new TextNode("No active character.", TextStyle.Muted, TextAlign.Center);
                return view;
            }

            string query = ctx.SearchQuery.Trim();
            bool hasSearch = query.Length > 0;

            // Left Master Pane: Core Vitals + 3x2 Resistances
            var masterStack = new ScrollColumnNode { Id = "MasterStack", ItemGap = 12f };
            masterStack.Children.Add(BuildVitalsCard(player, ctx, query, hasSearch));
            masterStack.Children.Add(BuildResistancesCard(player, ctx, query, hasSearch));

            bool showMagic = ShouldShowMagic(player);

            // Right Detail Pane: Pinned FilterBar + Bento Grid of Category Cards
            var detailStack = new ScrollColumnNode { Id = "DetailScroll", ItemGap = 12f };
            var bento = new BentoGridNode { Id = "StatsBento", Columns = 2 };

            var offenseCard = BuildOffenseCard(player, ctx, query, hasSearch);
            offenseCard.PreferredColumn = 0;
            AddCategoryIfVisible(bento, "offense", ctx, offenseCard);

            var defenseCard = BuildDefenseCard(player, ctx, query, hasSearch);
            defenseCard.PreferredColumn = 1;
            AddCategoryIfVisible(bento, "defense", ctx, defenseCard);

            var mobilityCard = BuildMobilityCard(player, ctx, query, hasSearch);
            mobilityCard.PreferredColumn = 0;
            AddCategoryIfVisible(bento, "mobility", ctx, mobilityCard);

            var gatheringCard = BuildGatheringCard(player, ctx, query, hasSearch);
            gatheringCard.PreferredColumn = 1;
            AddCategoryIfVisible(bento, "gathering", ctx, gatheringCard);

            var craftingCard = BuildCraftingCard(player, ctx, query, hasSearch);
            craftingCard.PreferredColumn = 1;
            AddCategoryIfVisible(bento, "crafting", ctx, craftingCard);

            if (showMagic)
            {
                var magicCard = BuildMagicCard(player, ctx, query, hasSearch);
                magicCard.PreferredColumn = 1;
                AddCategoryIfVisible(bento, "magic", ctx, magicCard);
            }

            CardNode? moddedCard = BuildModdedStatsCard(player, ctx, query, hasSearch);
            if (moddedCard != null && (ctx.ActiveCategory == "all" || (showMagic && ctx.ActiveCategory == "magic")))
            {
                bento.Items.Add(moddedCard);
            }

            detailStack.Children.Add(bento);

            var detailContainer = new SplitPaneNode
            {
                Id = "DetailContainer",
                Horizontal = false,
                SplitRatio = 0.001f,
                First = BuildFilterBar(ctx, showMagic),
                Second = detailStack
            };

            view.Root = new MasterDetailNode
            {
                Id = "StatsMasterDetail",
                MasterRatio = 0.27f,
                Master = masterStack,
                Detail = detailContainer
            };

            return view;
        }

        // Legacy IVikingHubTab fallback (no longer used by VikingHubDialog for IStructuredHubTab)
        public void BuildContent(RectTransform container) { }
        public void OnShow() { }
        public void OnHide() { }
        public void OnRefresh() { }
        public bool HandleBack() => false;

        private static FilterBarNode BuildFilterBar(HubViewContext ctx, bool showMagic)
        {
            var bar = new FilterBarNode
            {
                Id = "StatsFilterBar",
                ShowSearch = false,
                Placeholder = string.Empty,
                SearchText = ctx.SearchQuery
            };

            string active = ctx.ActiveCategory;
            bar.Chips.Add(new FilterChip("all", "All", string.Equals(active, "all", StringComparison.OrdinalIgnoreCase)));
            bar.Chips.Add(new FilterChip("offense", "Offense", string.Equals(active, "offense", StringComparison.OrdinalIgnoreCase)));
            bar.Chips.Add(new FilterChip("defense", "Defense", string.Equals(active, "defense", StringComparison.OrdinalIgnoreCase)));
            bar.Chips.Add(new FilterChip("mobility", "Mobility", string.Equals(active, "mobility", StringComparison.OrdinalIgnoreCase)));
            bar.Chips.Add(new FilterChip("gathering", "Gathering", string.Equals(active, "gathering", StringComparison.OrdinalIgnoreCase)));
            bar.Chips.Add(new FilterChip("crafting", "Crafting", string.Equals(active, "crafting", StringComparison.OrdinalIgnoreCase)));
            if (showMagic)
            {
                bar.Chips.Add(new FilterChip("magic", "Magic", string.Equals(active, "magic", StringComparison.OrdinalIgnoreCase)));
            }
            return bar;
        }

        private static bool ShouldShowMagic(Player player)
        {
            if (player.GetMaxEitr() > 0f) return true;

            return IsStatModifiedOrNonBaseline(player, CharacterStatType.DamageMagic, 1f) ||
                   IsStatModifiedOrNonBaseline(player, CharacterStatType.DamageElementalMagic, 1f) ||
                   IsStatModifiedOrNonBaseline(player, CharacterStatType.DamageBloodMagic, 1f) ||
                   IsStatModifiedOrNonBaseline(player, CharacterStatType.ElementalMagicEitrEfficiency, 0f) ||
                   IsStatModifiedOrNonBaseline(player, CharacterStatType.BloodMagicEitrEfficiency, 0f) ||
                   IsStatModifiedOrNonBaseline(player, CharacterStatType.BloodMagicHealthEfficiency, 0f) ||
                   IsStatModifiedOrNonBaseline(player, CharacterStatType.DamageElemental, 1f);
        }

        private static bool IsStatModifiedOrNonBaseline(Player player, CharacterStatType statType, float baseline)
        {
            StatTrace trace = CharacterStatManager.GetTrace(player, statType);
            return HasModifiers(trace) || Mathf.Abs(trace.FinalValue - baseline) > 0.001f;
        }

        private static void AddCategoryIfVisible(BentoGridNode bento, string catId, HubViewContext ctx, CardNode card)
        {
            if (!string.Equals(ctx.ActiveCategory, "all", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(ctx.ActiveCategory, catId, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (card.Children.Count > 0)
            {
                bento.Items.Add(card);
            }
        }

        private static CardNode BuildVitalsCard(Player player, HubViewContext ctx, string query, bool hasSearch)
        {
            var card = new CardNode
            {
                Id = "CoreVitals",
                Title = "Core Vitals"
            };

            float hp = player.GetHealth();
            float maxHp = Mathf.Max(1f, player.GetMaxHealth());
            card.Children.Add(new ProgressBarNode
            {
                Id = "Bar_Health",
                Label = "Health",
                Value = hp,
                Max = maxHp,
                ValueText = $"{hp:F0} / {maxHp:F0}",
                ToneKey = "health",
                IsExpanded = ctx.IsExpanded("Bar_Health"),
                Breakdown = BuildFoodVitalBreakdown(player, "Health", "Base Health", player.m_baseHP, food => food.m_health, "HP")
            });

            float stam = player.GetStamina();
            float maxStam = Mathf.Max(1f, player.GetMaxStamina());
            card.Children.Add(new ProgressBarNode
            {
                Id = "Bar_Stamina",
                Label = "Stamina",
                Value = stam,
                Max = maxStam,
                ValueText = $"{stam:F0} / {maxStam:F0}",
                ToneKey = "stamina",
                IsExpanded = ctx.IsExpanded("Bar_Stamina"),
                Breakdown = BuildFoodVitalBreakdown(player, "Stamina", "Base Stamina", player.m_baseStamina, food => food.m_stamina, "pts")
            });

            float maxEitr = player.GetMaxEitr();
            if (maxEitr > 0f)
            {
                float eitr = player.GetEitr();
                card.Children.Add(new ProgressBarNode
                {
                    Id = "Bar_Eitr",
                    Label = "Eitr",
                    Value = eitr,
                    Max = maxEitr,
                    ValueText = $"{eitr:F0} / {maxEitr:F0}",
                    ToneKey = "eitr",
                    IsExpanded = ctx.IsExpanded("Bar_Eitr"),
                    Breakdown = BuildFoodVitalBreakdown(player, "Eitr", "Base Eitr", 0f, food => food.m_eitr, "pts")
                });
            }

            float weight = player.GetInventory() != null ? player.GetInventory().GetTotalWeight() : 0f;
            float maxWeight = Mathf.Max(1f, player.GetMaxCarryWeight());
            card.Children.Add(new ProgressBarNode
            {
                Id = "Bar_Weight",
                Label = "Carry Weight",
                Value = weight,
                Max = maxWeight,
                ValueText = $"{weight:F0} / {maxWeight:F0} kg",
                ToneKey = "weight",
                IsExpanded = ctx.IsExpanded("Bar_Weight"),
                Breakdown = BuildCarryWeightBreakdown(player)
            });

            AddStatRow(card, player, ctx, query, hasSearch, CharacterStatType.HealthRegen, "Health Regen", "HP/s");
            AddStatRow(card, player, ctx, query, hasSearch, CharacterStatType.StaminaRegen, "Stamina Regen", "pts/s");
            if (maxEitr > 0f)
            {
                AddStatRow(card, player, ctx, query, hasSearch, CharacterStatType.EitrRegen, "Eitr Regen", "pts/s");
            }

            return card;
        }

        private static CardNode BuildResistancesCard(Player player, HubViewContext ctx, string query, bool hasSearch)
        {
            var card = new CardNode
            {
                Id = "ResistancesCard",
                Title = "Resistances"
            };

            EntityDefenseData defense = EntityDefenseRegistry.GetDefense(player);

            var physGrid = new IconGridNode
            {
                Id = "ResistancesPhysicalGrid",
                Columns = 3,
                TileHeight = 82f
            };
            AddResistanceTile(physGrid, ctx, "elem_blunt", "Blunt", GetEffectiveResistance(player, defense, DamageType.Blunt),
                BuildResistanceBreakdown(player, defense, DamageType.Blunt, CharacterStatType.ResistanceBlunt), query, hasSearch);
            AddResistanceTile(physGrid, ctx, "elem_slash", "Slash", GetEffectiveResistance(player, defense, DamageType.Slash),
                BuildResistanceBreakdown(player, defense, DamageType.Slash, CharacterStatType.ResistanceSlashing), query, hasSearch);
            AddResistanceTile(physGrid, ctx, "elem_pierce", "Pierce", GetEffectiveResistance(player, defense, DamageType.Pierce),
                BuildResistanceBreakdown(player, defense, DamageType.Pierce, CharacterStatType.ResistancePiercing), query, hasSearch);

            var elemGrid = new IconGridNode
            {
                Id = "ResistancesElementalGrid",
                Columns = 4,
                TileHeight = 82f
            };
            AddResistanceTile(elemGrid, ctx, "elem_fire", "Fire", GetEffectiveResistance(player, defense, DamageType.Fire),
                BuildResistanceBreakdown(player, defense, DamageType.Fire, CharacterStatType.ResistanceFire), query, hasSearch);
            AddResistanceTile(elemGrid, ctx, "elem_frost", "Frost", GetEffectiveResistance(player, defense, DamageType.Frost),
                BuildResistanceBreakdown(player, defense, DamageType.Frost, CharacterStatType.ResistanceFrost), query, hasSearch);
            AddResistanceTile(elemGrid, ctx, "elem_lightning", "Lightning", GetEffectiveResistance(player, defense, DamageType.Lightning),
                BuildResistanceBreakdown(player, defense, DamageType.Lightning, CharacterStatType.ResistanceLightning), query, hasSearch);
            AddResistanceTile(elemGrid, ctx, "elem_poison", "Poison", GetEffectiveResistance(player, defense, DamageType.Poison),
                BuildResistanceBreakdown(player, defense, DamageType.Poison, CharacterStatType.ResistancePoison), query, hasSearch);

            card.Children.Add(physGrid);
            card.Children.Add(elemGrid);
            return card;
        }

        private static StatBreakdown BuildFoodVitalBreakdown(
            Player player,
            string vitalKey,
            string baseLabel,
            float baseValue,
            Func<Player.Food, float> selector,
            string unit)
        {
            var bd = new StatBreakdown();
            bd.Entries.Add(new StatBreakdownEntry(baseLabel, $"{baseValue:F0} {unit}", "flat"));

            var foods = player.GetFoods();
            if (foods != null)
            {
                for (int i = 0; i < foods.Count; i++)
                {
                    Player.Food food = foods[i];
                    if (food == null) continue;
                    float val = selector(food);
                    if (val <= 0.01f) continue;

                    string name = !string.IsNullOrEmpty(food.m_item?.m_shared?.m_name)
                        ? LocalizeSource(food.m_item!.m_shared!.m_name)
                        : (!string.IsNullOrEmpty(food.m_name) ? LocalizeSource(food.m_name) : $"Food {i + 1}");
                    bd.Entries.Add(new StatBreakdownEntry(name, $"+{val:F0} {unit}", "positive"));
                }
            }

            if (OnCollectVitalSources != null)
            {
                var extra = new List<StatBreakdownEntry>();
                OnCollectVitalSources.Invoke(player, vitalKey, extra);
                if (extra.Count > 0)
                {
                    bd.Entries.AddRange(extra);
                }
            }

            return bd;
        }

        private static StatBreakdown BuildCarryWeightBreakdown(Player player)
        {
            var bd = new StatBreakdown();
            bd.Entries.Add(new StatBreakdownEntry("Base Carry Weight", $"{player.m_maxCarryWeight:F0} kg", "flat"));

            SEMan seman = player.GetSEMan();
            if (seman != null)
            {
                var effects = seman.GetStatusEffects();
                var seEntries = new List<StatBreakdownEntry>();
                for (int i = 0; i < effects.Count; i++)
                {
                    if (effects[i] is SE_Stats statsEffect && Mathf.Abs(statsEffect.m_addMaxCarryWeight) > 0.01f)
                    {
                        string name = !string.IsNullOrEmpty(statsEffect.m_name)
                            ? LocalizeSource(statsEffect.m_name)
                            : statsEffect.name;
                        string sign = statsEffect.m_addMaxCarryWeight >= 0f ? "+" : "";
                        string tone = statsEffect.m_addMaxCarryWeight > 0.01f ? "positive" : "negative";
                        seEntries.Add(new StatBreakdownEntry(name, $"{sign}{statsEffect.m_addMaxCarryWeight:F0} kg", tone));
                    }
                }
                seEntries.Sort((a, b) => string.Compare(a.Source, b.Source, StringComparison.OrdinalIgnoreCase));
                bd.Entries.AddRange(seEntries);
            }

            if (Mathf.Abs(Game.m_carryWeightRate - 1f) > 0.001f)
            {
                string worldTone = Game.m_carryWeightRate > 1.001f ? "positive" : "negative";
                bd.Entries.Add(new StatBreakdownEntry("World Modifier", $"x{Game.m_carryWeightRate:F2}", worldTone));
            }

            return bd;
        }

        private static StatBreakdown BuildResistanceBreakdown(
            Player player,
            EntityDefenseData defense,
            DamageType? damageType,
            CharacterStatType statType)
        {
            var bd = new StatBreakdown();
            bd.Entries.Add(new StatBreakdownEntry("Base", "x1.00", "flat"));

            if (damageType.HasValue)
            {
                bool foundNativeSource = AppendNativeResistanceSources(bd, player, damageType.Value);
                float nativeMult = defense.GetResistanceForType(damageType.Value);
                if (!foundNativeSource && Mathf.Abs(nativeMult - 1f) > 0.001f)
                {
                    string tone = nativeMult > 1.001f ? "negative" : "positive";
                    bd.Entries.Add(new StatBreakdownEntry("Innate / Other", $"{nativeMult:F2}x", tone));
                }
            }

            AppendStatTraceModifiers(bd, CharacterStatManager.GetTrace(player, statType));

            if (damageType.HasValue)
            {
                if (damageType.Value.IsPhysical())
                {
                    AppendStatTraceModifiers(bd, CharacterStatManager.GetTrace(player, CharacterStatType.ResistancePhysical));
                }
                else if (damageType.Value.IsElemental())
                {
                    AppendStatTraceModifiers(bd, CharacterStatManager.GetTrace(player, CharacterStatType.ResistanceElemental));
                }
            }

            return bd;
        }

        private static bool AppendNativeResistanceSources(StatBreakdown bd, Player player, DamageType damageType)
        {
            var nativeEntries = new List<StatBreakdownEntry>();
            HitData.DamageType hitType = ToHitDataType(damageType);

            var equipped = CharacterStatsHelper.GetEquippedItems(player);
            for (int i = 0; i < equipped.Count; i++)
            {
                ItemDrop.ItemData? item = equipped[i];
                if (item?.m_shared?.m_damageModifiers == null) continue;

                foreach (HitData.DamageModPair mod in item.m_shared.m_damageModifiers)
                {
                    if ((mod.m_type & hitType) != 0 && mod.m_modifier != HitData.DamageModifier.Normal)
                    {
                        string name = LocalizeSource(!string.IsNullOrEmpty(item.m_shared.m_name) ? item.m_shared.m_name : "Gear");
                        float fMult = EntityDefenseRegistry.ToFloatMultiplier(mod.m_modifier);
                        string tone = fMult > 1.001f ? "negative" : (fMult < 0.999f ? "positive" : "flat");
                        nativeEntries.Add(new StatBreakdownEntry(name, $"{fMult:F2}x ({FormatDamageModifier(mod.m_modifier)})", tone));
                    }
                }
            }

            SEMan seMan = player.GetSEMan();
            if (seMan != null)
            {
                var effects = seMan.GetStatusEffects();
                for (int i = 0; i < effects.Count; i++)
                {
                    if (effects[i] is SE_Stats seStats && seStats.m_mods != null)
                    {
                        foreach (HitData.DamageModPair mod in seStats.m_mods)
                        {
                            if ((mod.m_type & hitType) != 0 && mod.m_modifier != HitData.DamageModifier.Normal)
                            {
                                string rawName = !string.IsNullOrEmpty(seStats.m_name) ? seStats.m_name : seStats.name;
                                string name = LocalizeSource(rawName);
                                float fMult = EntityDefenseRegistry.ToFloatMultiplier(mod.m_modifier);
                                string tone = fMult > 1.001f ? "negative" : (fMult < 0.999f ? "positive" : "flat");
                                nativeEntries.Add(new StatBreakdownEntry(name, $"{fMult:F2}x ({FormatDamageModifier(mod.m_modifier)})", tone));
                            }
                        }
                    }
                }
            }

            if (nativeEntries.Count == 0) return false;
            nativeEntries.Sort((a, b) => string.Compare(a.Source, b.Source, StringComparison.OrdinalIgnoreCase));
            bd.Entries.AddRange(nativeEntries);
            return true;
        }

        private static HitData.DamageType ToHitDataType(DamageType type) => type switch
        {
            DamageType.Blunt => HitData.DamageType.Blunt,
            DamageType.Slash => HitData.DamageType.Slash,
            DamageType.Pierce => HitData.DamageType.Pierce,
            DamageType.Chop => HitData.DamageType.Chop,
            DamageType.Pickaxe => HitData.DamageType.Pickaxe,
            DamageType.Fire => HitData.DamageType.Fire,
            DamageType.Frost => HitData.DamageType.Frost,
            DamageType.Lightning => HitData.DamageType.Lightning,
            DamageType.Poison => HitData.DamageType.Poison,
            DamageType.Spirit => HitData.DamageType.Spirit,
            _ => HitData.DamageType.Physical
        };

        private static string FormatDamageModifier(HitData.DamageModifier mod) => mod switch
        {
            HitData.DamageModifier.VeryResistant => "Very Resistant",
            HitData.DamageModifier.SlightlyResistant => "Slightly Resistant",
            HitData.DamageModifier.VeryWeak => "Very Weak",
            HitData.DamageModifier.SlightlyWeak => "Slightly Weak",
            _ => mod.ToString()
        };

        private static void AppendStatTraceModifiers(StatBreakdown bd, StatTrace trace)
        {
            bool lowerIsBetter = IsLowerBetterStat(trace.StatType);
            AddSortedTierEntries(bd, trace.FlatModifiers, v => $"{(v >= 0 ? "+" : "")}{v:F2}", v => GetDeltaTone(v, lowerIsBetter));
            AddSortedTierEntries(bd, trace.IncreasedModifiers, v => $"{(v >= 0 ? "+" : "")}{v * 100f:F0}%", v => GetDeltaTone(v, lowerIsBetter));
            AddSortedTierEntries(bd, trace.Multipliers, v => $"x{v:F2}", v => GetMultiplierTone(v, lowerIsBetter));
        }

        private static float GetEffectiveResistance(Player player, EntityDefenseData defense, DamageType dt)
        {
            float baseMult = defense.GetResistanceForType(dt);
            float statMult = 1.0f;
            CharacterStatType? resStat = CharacterStatManager.GetResistanceStat(dt);
            if (resStat.HasValue) statMult *= CharacterStatManager.GetStat(player, resStat.Value);
            if (dt.IsPhysical()) statMult *= CharacterStatManager.GetStat(player, CharacterStatType.ResistancePhysical);
            else if (dt.IsElemental()) statMult *= CharacterStatManager.GetStat(player, CharacterStatType.ResistanceElemental);
            return baseMult * statMult;
        }

        private static void AddResistanceTile(
            IconGridNode grid,
            HubViewContext ctx,
            string iconKey,
            string label,
            float mult,
            StatBreakdown breakdown,
            string query,
            bool hasSearch)
        {
            string tone = mult < 0.99f ? "positive" : (mult > 1.01f ? "negative" : string.Empty);
            bool matches = !hasSearch || label.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
            string tileId = $"res_{iconKey}";

            grid.Items.Add(new IconTileItem(iconKey, label, $"{mult:F2}x", string.IsNullOrEmpty(tone) ? null : tone)
            {
                Id = tileId,
                IsDimmed = hasSearch && !matches,
                IsSearchMatch = hasSearch && matches,
                IsExpanded = ctx.IsExpanded(tileId),
                Breakdown = breakdown
            });
        }

        private static CardNode BuildOffenseCard(Player player, HubViewContext ctx, string query, bool hasSearch)
        {
            var card = new CardNode { Id = "Card_Offense", Title = "Offense", IconKey = "cat_offense" };

            AddStatRow(card, player, ctx, query, hasSearch, CharacterStatType.AttackSpeed, "Attack Speed", "x");
            AddStatRow(card, player, ctx, query, hasSearch, CharacterStatType.CriticalStrikeChance, "Crit Chance", "%");
            AddStatRow(card, player, ctx, query, hasSearch, CharacterStatType.CriticalStrikeMultiplier, "Crit Multiplier", "x");

            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.DamageMelee, "Melee Damage", "x", 1f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.DamageOneHanded, "One-Handed Damage", "x", 1f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.DamageTwoHanded, "Two-Handed Damage", "x", 1f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.DamageRanged, "Ranged Damage", "x", 1f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.DamageSecondaryAttack, "Secondary Attack", "x", 1f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.DamageComboFinisher, "Combo Finisher", "x", 1f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.DamageSneak, "Sneak Attack", "x", 1f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.StaggerDamage, "Stagger Power", "x", 1f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.MeleeReach, "Melee Reach", "x", 1f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.BowDrawSpeed, "Bow Draw Speed", "x", 1f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.CrossbowReloadSpeed, "Crossbow Reload", "x", 1f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.DamagePhysical, "Physical Damage", "x", 1f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.DamageSlashing, "Slashing Damage", "x", 1f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.DamageBlunt, "Blunt Damage", "x", 1f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.DamagePiercing, "Piercing Damage", "x", 1f);

            return card;
        }

        private static CardNode BuildDefenseCard(Player player, HubViewContext ctx, string query, bool hasSearch)
        {
            var card = new CardNode { Id = "Card_Defense", Title = "Defense", IconKey = "cat_defense" };

            AddStatRow(card, player, ctx, query, hasSearch, CharacterStatType.BodyArmor, "Body Armor", "pts");
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.ArmorEfficiency, "Armor Efficiency", "+%", 0f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.BlockPowerMultiplier, "Block Power", "x", 1f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.ParryMultiplier, "Parry Multiplier", "x", 1f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.ParryWindow, "Parry Window", "s", 0.25f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.StaggerResistance, "Stagger Resistance", "x", 1f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.BlockStaminaEfficiency, "Block Stamina Eff.", "+%", 0f);

            return card;
        }

        private static CardNode BuildMobilityCard(Player player, HubViewContext ctx, string query, bool hasSearch)
        {
            var card = new CardNode { Id = "Card_Mobility", Title = "Mobility", IconKey = "cat_mobility" };

            StatTrace jogTrace = CharacterStatManager.GetTrace(player, CharacterStatType.JogSpeed);
            AddVelocityRow(card, player, ctx, query, hasSearch, CharacterStatType.JogSpeed, "Jog Speed", player.m_speed);
            AddInheritedVelocityRow(card, player, ctx, query, hasSearch, CharacterStatType.RunSpeed, "Sprint Speed", jogTrace, player.m_runSpeed);
            AddInheritedVelocityRow(card, player, ctx, query, hasSearch, CharacterStatType.WalkSpeed, "Walk Speed", jogTrace, baseVelocity: null);
            AddInheritedVelocityRow(card, player, ctx, query, hasSearch, CharacterStatType.CrouchSpeed, "Crouch Speed", jogTrace, baseVelocity: null);
            AddStatRow(card, player, ctx, query, hasSearch, CharacterStatType.SwimSpeed, "Swim Speed", "m/s");
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.JumpHeight, "Jump Apex Height", "m", 1.7f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.Concealment, "Stealth Concealment", "x", 1f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.SprintEfficiency, "Sprint Efficiency", "+%", 0f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.DodgeEfficiency, "Dodge Efficiency", "+%", 0f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.ShipSailSpeed, "Ship Sail Speed", "x", 1f);

            return card;
        }

        private static CardNode BuildGatheringCard(Player player, HubViewContext ctx, string query, bool hasSearch)
        {
            var card = new CardNode { Id = "Card_Gathering", Title = "Gathering", IconKey = "cat_gathering" };

            AddStatRow(card, player, ctx, query, hasSearch, CharacterStatType.MiningYield, "Mining Yield", "%");
            AddStatRow(card, player, ctx, query, hasSearch, CharacterStatType.WoodcuttingYield, "Woodcutting Yield", "%");
            AddStatRow(card, player, ctx, query, hasSearch, CharacterStatType.ForagingYield, "Foraging Yield", "%");
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.MonsterDropYield, "Monster Drop Yield", "%", 1f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.HarvestRadius, "Harvest Radius", "x", 1f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.ToolStaminaEfficiency, "Tool Stamina Eff.", "+%", 0f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.DurabilityEfficiency, "Durability Eff.", "+%", 0f);

            return card;
        }

        private static CardNode BuildCraftingCard(Player player, HubViewContext ctx, string query, bool hasSearch)
        {
            var card = new CardNode { Id = "Card_Crafting", Title = "Crafting & Food", IconKey = "cat_crafting" };

            AddStatRow(card, player, ctx, query, hasSearch, CharacterStatType.CraftingYield, "Crafting Yield", "%");
            AddStatRow(card, player, ctx, query, hasSearch, CharacterStatType.CookingYield, "Cooking Yield", "%");
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.FoodHealthEffectiveness, "Food Health Eff.", "+%", 1f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.FoodStaminaEffectiveness, "Food Stamina Eff.", "+%", 1f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.FoodEitrEffectiveness, "Food Eitr Eff.", "+%", 1f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.FoodDurationMultiplier, "Food Duration", "x", 1f);

            return card;
        }

        private static CardNode BuildMagicCard(Player player, HubViewContext ctx, string query, bool hasSearch)
        {
            var card = new CardNode { Id = "Card_Magic", Title = "Magic", IconKey = "cat_magic" };

            AddStatRow(card, player, ctx, query, hasSearch, CharacterStatType.DamageMagic, "Magic Damage", "x");
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.DamageElementalMagic, "Elemental Magic", "x", 1f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.DamageBloodMagic, "Blood Magic", "x", 1f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.ElementalMagicEitrEfficiency, "Elemental Eitr Eff.", "+%", 0f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.BloodMagicEitrEfficiency, "Blood Eitr Eff.", "+%", 0f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.BloodMagicHealthEfficiency, "Blood Health Eff.", "+%", 0f);
            AddStatRowIfModified(card, player, ctx, query, hasSearch, CharacterStatType.DamageElemental, "Elemental Damage", "x", 1f);

            return card;
        }

        private static CardNode? BuildModdedStatsCard(Player player, HubViewContext ctx, string query, bool hasSearch)
        {
            var customStats = StatRegistry.GetAll();
            if (customStats.Count == 0) return null;

            var card = new CardNode { Id = "Card_Modded", Title = "Custom Stats" };
            foreach (var custom in customStats)
            {
                StatTrace trace = CharacterStatManager.GetTrace(player, custom.Key, custom.DefaultValue);
                bool hasModifiers = HasModifiers(trace);
                if (!hasModifiers && Mathf.Abs(trace.FinalValue - custom.DefaultValue) <= 0.001f) continue;

                AddRowFromTrace(card, ctx, query, hasSearch, $"custom_{custom.Key}", trace, custom.Name, custom.Unit, trace.FinalValue);
            }

            return card.Children.Count > 0 ? card : null;
        }

        private static void AddStatRow(
            CardNode card,
            Player player,
            HubViewContext ctx,
            string query,
            bool hasSearch,
            CharacterStatType statType,
            string label,
            string unit)
        {
            StatTrace trace = CharacterStatManager.GetTrace(player, statType);
            AddRowFromTrace(card, ctx, query, hasSearch, $"stat_{statType}", trace, label, unit, trace.FinalValue);
        }

        private static void AddStatRowIfModified(
            CardNode card,
            Player player,
            HubViewContext ctx,
            string query,
            bool hasSearch,
            CharacterStatType statType,
            string label,
            string unit,
            float baseline)
        {
            StatTrace trace = CharacterStatManager.GetTrace(player, statType);
            if (!HasModifiers(trace) && Mathf.Abs(trace.FinalValue - baseline) <= 0.001f) return;

            AddRowFromTrace(card, ctx, query, hasSearch, $"stat_{statType}", trace, label, unit, trace.FinalValue);
        }

        /// <summary>
        /// Displays a multiplier-space speed stat (e.g. <see cref="CharacterStatType.JogSpeed"/>,
        /// whose <see cref="StatTrace.BaseValue"/> is <c>1.0</c>) scaled into physical <c>m/s</c>
        /// by <paramref name="baseVelocity"/>.
        /// </summary>
        private static void AddVelocityRow(
            CardNode card,
            Player player,
            HubViewContext ctx,
            string query,
            bool hasSearch,
            CharacterStatType statType,
            string label,
            float baseVelocity)
        {
            StatTrace trace = CharacterStatManager.GetTrace(player, statType);
            float finalVelocity = baseVelocity * trace.FinalValue;
            float baseDisplay = baseVelocity * trace.BaseValue;
            AddRowFromTrace(card, ctx, query, hasSearch, $"stat_{statType}", trace, label, "m/s", finalVelocity, baseDisplay);
        }

        /// <summary>
        /// Displays a locomotion speed row that inherits the master <see cref="CharacterStatType.JogSpeed"/>
        /// factor (<c>Sprint</c>, <c>Walk</c>, <c>Crouch</c>).
        /// When <paramref name="baseVelocity"/> is non-null (multiplier-space stats such as <c>RunSpeed</c>),
        /// the stat is scaled by <paramref name="baseVelocity"/>; otherwise the stat's own physical <c>m/s</c>
        /// baseline is used directly.
        /// </summary>
        private static void AddInheritedVelocityRow(
            CardNode card,
            Player player,
            HubViewContext ctx,
            string query,
            bool hasSearch,
            CharacterStatType statType,
            string label,
            StatTrace jogTrace,
            float? baseVelocity)
        {
            StatTrace trace = CharacterStatManager.GetTrace(player, statType);
            float jogFactor = jogTrace.FinalValue;
            float baseDisplay = baseVelocity.HasValue ? baseVelocity.Value * trace.BaseValue : trace.BaseValue;
            float finalVelocity = (baseVelocity.HasValue ? baseVelocity.Value * trace.FinalValue : trace.FinalValue) * jogFactor;

            bool jogModified = HasModifiers(jogTrace) || Mathf.Abs(jogFactor - 1f) > 0.001f;
            bool modified = HasModifiers(trace) || jogModified;
            bool matches = !hasSearch || label.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
            string rowId = $"stat_{statType}";

            StatBreakdown? breakdown = null;
            if (modified)
            {
                breakdown = BuildBreakdown(trace, isEfficiency: false, unit: "m/s", baseDisplayVal: baseDisplay);
                if (jogModified)
                {
                    breakdown.Entries.Insert(1, new StatBreakdownEntry(
                        "Jog Speed",
                        $"x{jogFactor:F2}",
                        GetMultiplierTone(jogFactor, lowerIsBetter: false)));
                }
            }

            card.Children.Add(new StatRowNode
            {
                Id = rowId,
                Label = label,
                Value = FormatValue(finalVelocity, "m/s", isEfficiency: false),
                Highlight = modified,
                IsDimmed = hasSearch && !matches,
                IsSearchMatch = hasSearch && matches,
                IsExpanded = modified && ctx.IsExpanded(rowId),
                Breakdown = breakdown
            });
        }

        private static void AddRowFromTrace(
            CardNode card,
            HubViewContext ctx,
            string query,
            bool hasSearch,
            string rowId,
            StatTrace trace,
            string label,
            string unit,
            float displayVal,
            float? baseDisplayVal = null)
        {
            bool isEfficiency = CharacterStatManager.IsEfficiencyStat(trace.StatType);
            string valueStr = FormatValue(displayVal, unit, isEfficiency);
            bool modified = HasModifiers(trace);
            bool matches = !hasSearch || label.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;

            var row = new StatRowNode
            {
                Id = rowId,
                Label = label,
                Value = valueStr,
                Highlight = modified,
                IsDimmed = hasSearch && !matches,
                IsSearchMatch = hasSearch && matches,
                IsExpanded = modified && ctx.IsExpanded(rowId),
                Breakdown = modified ? BuildBreakdown(trace, isEfficiency, unit, baseDisplayVal) : null
            };

            card.Children.Add(row);
        }

        private static bool HasModifiers(StatTrace trace)
            => trace.FlatModifiers.Count > 0 || trace.IncreasedModifiers.Count > 0 || trace.Multipliers.Count > 0;

        private static StatBreakdown BuildBreakdown(StatTrace trace, bool isEfficiency, string unit, float? baseDisplayVal = null)
        {
            var bd = new StatBreakdown();
            string baseStr = FormatValue(baseDisplayVal ?? trace.BaseValue, unit, isEfficiency);
            bd.Entries.Add(new StatBreakdownEntry("Base", baseStr, "flat"));

            bool lowerIsBetter = IsLowerBetterStat(trace.StatType);
            AddSortedTierEntries(bd, trace.FlatModifiers, v => $"{(v >= 0 ? "+" : "")}{v:F1}", v => GetDeltaTone(v, lowerIsBetter));
            AddSortedTierEntries(bd, trace.IncreasedModifiers, v => $"{(v >= 0 ? "+" : "")}{v * 100f:F1}%", v => GetDeltaTone(v, lowerIsBetter));
            AddSortedTierEntries(bd, trace.Multipliers, v => $"x{v:F2}", v => GetMultiplierTone(v, lowerIsBetter));

            return bd;
        }

        private static bool IsLowerBetterStat(CharacterStatType statType) => statType switch
        {
            CharacterStatType.ResistancePhysical or
            CharacterStatType.ResistanceElemental or
            CharacterStatType.ResistanceSlashing or
            CharacterStatType.ResistanceBlunt or
            CharacterStatType.ResistancePiercing or
            CharacterStatType.ResistanceFire or
            CharacterStatType.ResistanceFrost or
            CharacterStatType.ResistanceLightning or
            CharacterStatType.ResistancePoison or
            CharacterStatType.ResistanceSpirit or
            CharacterStatType.ResistanceChop or
            CharacterStatType.ResistancePickaxe or
            CharacterStatType.ResistanceFall or
            CharacterStatType.ResistanceBleed => true,
            _ => false
        };

        private static string GetDeltaTone(float delta, bool lowerIsBetter)
        {
            if (Mathf.Abs(delta) <= 0.0001f) return "flat";
            bool beneficial = lowerIsBetter ? delta < 0f : delta > 0f;
            return beneficial ? "positive" : "negative";
        }

        private static string GetMultiplierTone(float factor, bool lowerIsBetter)
        {
            if (Mathf.Abs(factor - 1f) <= 0.001f) return "flat";
            bool beneficial = lowerIsBetter ? factor < 1f : factor > 1f;
            return beneficial ? "positive" : "negative";
        }

        private static void AddSortedTierEntries(
            StatBreakdown bd,
            IReadOnlyList<(string Source, float Value)> modifiers,
            Func<float, string> formatValue,
            Func<float, string> resolveTone)
        {
            if (modifiers == null || modifiers.Count == 0) return;

            var entries = new List<StatBreakdownEntry>(modifiers.Count);
            for (int i = 0; i < modifiers.Count; i++)
            {
                var (src, val) = modifiers[i];
                entries.Add(new StatBreakdownEntry(LocalizeSource(src), formatValue(val), resolveTone(val)));
            }
            entries.Sort((a, b) => string.Compare(a.Source, b.Source, StringComparison.OrdinalIgnoreCase));
            bd.Entries.AddRange(entries);
        }

        private static string LocalizeSource(string src)
        {
            if (string.IsNullOrEmpty(src) || Localization.instance == null) return src;
            return Localization.instance.Localize(src);
        }

        private static string FormatValue(float val, string unit, bool isEfficiency)
        {
            return unit switch
            {
                "x" => $"{val:F2}x",
                "%" => $"{val * 100f:F0}%",
                "+%" => $"{((isEfficiency ? val : (val - 1f)) * 100f):+0.0;-0.0;0}%",
                "m" => $"{val:F2} m",
                "s" => $"{val:F2} s",
                _ => string.IsNullOrEmpty(unit) ? $"{val:F1}" : $"{val:F1} {unit}"
            };
        }
    }
}
