using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using VikingLib.Combat;
using VikingLib.Combat.Attacks;
using VikingLib.Configuration;
using VikingLib.Stats;
using VikingLib.UI.Tooltip;

namespace VikingLib.UI.Auga
{
    /// <summary>
    /// Integrates VikingLib weapon combat stats, practical evaluated damage ranges,
    /// physical triad mechanics, and expandable combat dossiers into Auga's ComplexTooltip system.
    /// Operates purely via soft runtime references to Auga.API.
    /// </summary>
    public static class AugaTooltipAdapter
    {
        private static bool _initialized;
        private static readonly FieldInfo? s_activeTooltipField =
            AccessTools.Field(typeof(UITooltip), "m_tooltip");

        public static void Init()
        {
            if (_initialized) return;
            if (!ModConfig.ModEnabled.Value || !ModConfig.CustomTooltipEnabled.Value) return;
            if (!global::Auga.API.IsLoaded()) return;

            _initialized = true;

            try
            {
                global::Auga.API.ComplexTooltip_AddItemTooltipCreatedListener(OnItemTooltipCreated);
                VikingLibPlugin.Log?.LogInfo("[Auga Tooltip] Registered ComplexTooltip item creation listener.");
            }
            catch (Exception ex)
            {
                VikingLibPlugin.Log?.LogWarning($"[Auga Tooltip] Failed to register ComplexTooltip listener: {ex.Message}");
            }

            try
            {
                global::Auga.API.ComplexTooltip_AddFoodTooltipCreatedListener(OnFoodTooltipCreated);
                VikingLibPlugin.Log?.LogInfo("[Auga Tooltip] Registered ComplexTooltip food creation listener.");
            }
            catch (Exception ex)
            {
                VikingLibPlugin.Log?.LogWarning($"[Auga Tooltip] Failed to register ComplexTooltip food listener: {ex.Message}");
            }

            try
            {
                global::Auga.API.ComplexTooltip_AddItemStatPreprocessor(PreprocessItemStat);
                VikingLibPlugin.Log?.LogInfo("[Auga Tooltip] Registered ComplexTooltip stat preprocessor for practical damage.");
            }
            catch (Exception ex)
            {
                VikingLibPlugin.Log?.LogWarning($"[Auga Tooltip] Failed to register stat preprocessor: {ex.Message}");
            }
        }

        /// <summary>
        /// Intercepts individual stat entries in Auga's default item display to replace
        /// vanilla theoretical damage ranges with VikingLib's modifier-evaluated practical ranges.
        /// Always returns a valid tuple for unhandled stats to ensure Auga's standard stat rows
        /// remain cleanly populated.
        /// </summary>
        public static Tuple<string, string> PreprocessItemStat(ItemDrop.ItemData item, string label, string value)
        {
            if (item?.m_shared == null)
            {
                return new Tuple<string, string>(label, value);
            }

            // Food base stat modifiers (non-destructive IFoodBaseModifier support for Auga tooltips)
            if (FoodModifierRegistry.HasModifiers &&
                (item.m_shared.m_food > 0f || item.m_shared.m_foodStamina > 0f || item.m_shared.m_foodEitr > 0f || item.m_shared.m_foodRegen > 0f))
            {
                if (label == "$item_food_health" || label == "$item_food_stamina" || label == "$item_food_eitr" || label == "$item_food_regen")
                {
                    FoodModifierRegistry.EvaluateBaseValues(item, out float modHp, out float modStam, out float modEitr, out float modRegen);
                    if (label == "$item_food_health" && item.m_shared.m_food > 0f && Mathf.Abs(modHp - item.m_shared.m_food) > 0.01f)
                    {
                        return Tuple.Create(label, Patches.ItemTooltipPatch.FormatFoodValue(modHp));
                    }
                    if (label == "$item_food_stamina" && item.m_shared.m_foodStamina > 0f && Mathf.Abs(modStam - item.m_shared.m_foodStamina) > 0.01f)
                    {
                        return Tuple.Create(label, Patches.ItemTooltipPatch.FormatFoodValue(modStam));
                    }
                    if (label == "$item_food_eitr" && item.m_shared.m_foodEitr > 0f && Mathf.Abs(modEitr - item.m_shared.m_foodEitr) > 0.01f)
                    {
                        return Tuple.Create(label, Patches.ItemTooltipPatch.FormatFoodValue(modEitr));
                    }
                    if (label == "$item_food_regen" && item.m_shared.m_foodRegen > 0f && Mathf.Abs(modRegen - item.m_shared.m_foodRegen) > 0.01f)
                    {
                        return Tuple.Create(label, $"{Patches.ItemTooltipPatch.FormatFoodValue(modRegen)} hp/tick");
                    }
                }
            }

            if (!TooltipEngine.IsWeaponOrTool(item))
            {
                return new Tuple<string, string>(label, value);
            }

            DamageType? damageType = label switch
            {
                "$inventory_blunt" => DamageType.Blunt,
                "$inventory_slash" => DamageType.Slash,
                "$inventory_pierce" => DamageType.Pierce,
                "$inventory_chop" => DamageType.Chop,
                "$inventory_pickaxe" => DamageType.Pickaxe,
                "$inventory_fire" => DamageType.Fire,
                "$inventory_frost" => DamageType.Frost,
                "$inventory_lightning" => DamageType.Lightning,
                "$inventory_poison" => DamageType.Poison,
                "$inventory_spirit" => DamageType.Spirit,
                _ => null
            };

            if (damageType != null)
            {
                var attacker = TooltipEngine.GetLocalPlayerSafe();
                var baseDamages = item.GetDamage(item.m_quality, item.m_worldLevel);

                DamagePipeline.EvaluatePreviewDamages(
                    attacker,
                    item,
                    baseDamages,
                    item.m_shared.m_skillType,
                    out var ranges,
                    out _,
                    out _,
                    stepKey: "primary_1");

                if (ranges.TryGetValue(damageType.Value, out var range) && (range.Min > 0.01f || range.Max > 0.01f))
                {
                    string evaluatedRange = TooltipEngine.FormatRange(range.Min, range.Max);

                    if (ModConfig.StaggerOverhaulEnabled.Value)
                    {
                        if (damageType == DamageType.Slash)
                        {
                            float bleedPct = ModConfig.SlashBleedPercent.Value + (attacker != null ? CharacterStatManager.GetStat(attacker, CharacterStatType.SlashBleedPercent) : 0f);
                            if (bleedPct > 0.001f)
                            {
                                string bleedStr = TooltipEngine.FormatRange(range.Min * bleedPct, range.Max * bleedPct);
                                return Tuple.Create(label, $"{evaluatedRange} <color=#B91C1C>(+{bleedStr} Bleed)</color>");
                            }
                        }
                        else if (damageType == DamageType.Blunt)
                        {
                            float stagMult = (item.m_shared.m_attack?.m_staggerMultiplier ?? 1.0f) * (attacker != null ? CharacterStatManager.GetStat(attacker, CharacterStatType.StaggerDamage) : 1f);
                            string stagStr = TooltipEngine.FormatRange(range.Min * stagMult, range.Max * stagMult);
                            return Tuple.Create(label, $"{evaluatedRange} <color=#F59E0B>({stagStr} Stagger)</color>");
                        }
                    }

                    return Tuple.Create(label, evaluatedRange);
                }
            }
            else if (label == "$item_blockarmor")
            {
                var player = TooltipEngine.GetLocalPlayerSafe();
                float skillFactor = player != null ? player.GetSkillFactor(Skills.SkillType.Blocking) : 0f;
                float baseBlock = item.GetBlockPower(item.m_quality, skillFactor);
                float blockMult = player != null ? CharacterStatManager.GetStat(player, CharacterStatType.BlockPowerMultiplier) : 1f;
                float effectiveBlock = baseBlock * blockMult;
                return Tuple.Create(label, $"{effectiveBlock:0}");
            }

            // Pass through all other stats unchanged (Block force, Parry bonus, Knockback, Backstab, Use stamina, Quality, Durability, Weight, Movement speed)
            return new Tuple<string, string>(label, value);
        }

        private static void OnItemTooltipCreated(GameObject tooltipGO, ItemDrop.ItemData item)
        {
            if (tooltipGO == null || item?.m_shared == null) return;
            if (!ModConfig.ModEnabled.Value) return;

            // Handle Food Duration scaling for inventory food items
            if (item.m_shared.m_food > 0f || item.m_shared.m_foodStamina > 0f || item.m_shared.m_foodEitr > 0f)
            {
                ScaleFoodDurationInAuga(tooltipGO, item, null);
                return;
            }

            // Handle Shield tooltips (Universal Block Poise & Parry Burst)
            if (item.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Shield && ModConfig.ShieldPoiseRetaliationEnabled.Value)
            {
                var player = TooltipEngine.GetLocalPlayerSafe();
                float skillFactor = player != null ? player.GetSkillFactor(Skills.SkillType.Blocking) : 0f;
                float blockPower = item.GetBlockPower(item.m_quality, skillFactor);
                float ratio = Combat.Stagger.StaggerManager.GetShieldPoiseMultiplier(item, isParry: false);
                float blockPoise = blockPower * ratio;

                global::Auga.API.ComplexTooltip_AddDivider(tooltipGO);
                var shieldBox = global::Auga.API.ComplexTooltip_AddTwoColumnTextBox(tooltipGO);
                if (shieldBox != null)
                {
                    bool isTower = item.m_shared.m_timedBlockBonus <= 1.01f;
                    string leftText = "<color=#EAE1D9>Block Poise</color>";
                    string rightText = $"<color=#F59E0B>{blockPoise:0}</color>";

                    if (!isTower && item.m_shared.m_timedBlockBonus > 1.0f)
                    {
                        float parryMult = item.m_shared.m_timedBlockBonus;
                        float statMult = player != null ? CharacterStatManager.GetStat(player, CharacterStatType.ParryPoiseMultiplier) : 1f;
                        float configParryMult = Combat.Stagger.StaggerManager.GetShieldPoiseMultiplier(item, isParry: true);
                        float parryPoise = blockPower * parryMult * statMult * configParryMult;

                        leftText += "\n<color=#EAE1D9>Parry Poise</color>";
                        rightText += $"\n<color=#F59E0B>{parryPoise:0}</color>";
                    }

                    var texts = shieldBox.GetComponentsInChildren<TMP_Text>(true);
                    if (texts.Length >= 2)
                    {
                        texts[0].text = leftText;
                        texts[1].text = rightText;
                    }
                }
                return;
            }

            if (!ModConfig.CustomTooltipEnabled.Value) return;
            if (!TooltipEngine.IsWeaponOrTool(item)) return;

            var complexTooltip = FindComplexTooltip(tooltipGO);
            int previewQuality = GetPreviewQuality(complexTooltip, item.m_quality);
            bool isUpgradePreview = previewQuality > item.m_quality;

            if (TooltipEngine.IsExpanded() && !isUpgradePreview)
            {
                BuildExtendedDossier(tooltipGO, item);
            }
            else
            {
                BuildCompactCombatSection(tooltipGO, item, isUpgradePreview);
            }
        }

        private static void OnFoodTooltipCreated(GameObject tooltipGO, Player.Food food)
        {
            if (tooltipGO == null || food?.m_item?.m_shared == null) return;
            if (!ModConfig.ModEnabled.Value) return;

            ScaleFoodDurationInAuga(tooltipGO, food.m_item, food);
        }

        /// <summary>
        /// Scales the food duration displayed in Auga's food tooltip by the player's FoodDurationMultiplier.
        /// </summary>
        private static void ScaleFoodDurationInAuga(GameObject tooltipGO, ItemDrop.ItemData item, Player.Food? activeFood)
        {
            if (tooltipGO == null || item?.m_shared == null) return;
            if (item.m_shared.m_food <= 0f && item.m_shared.m_foodStamina <= 0f && item.m_shared.m_foodEitr <= 0f) return;

            var player = Player.m_localPlayer;
            if (player == null || !ModConfig.ModEnabled.Value || !ModConfig.EnableCharacterStats.Value) return;

            float mult = CharacterStatManager.GetStat(player, CharacterStatType.FoodDurationMultiplier);
            if (Mathf.Abs(mult - 1f) <= 0.001f) return;

            float baseBurnTime = item.m_shared.m_foodBurnTime;
            float effectiveBurnTime = baseBurnTime * mult;
            string effectiveStr = TimeSpan.FromSeconds(Mathf.CeilToInt(effectiveBurnTime)).ToString(@"m\:ss");
            int bonusSec = Mathf.RoundToInt(effectiveBurnTime - baseBurnTime);
            string bonusTag = bonusSec > 0 ? $" <color=#1B9B37>(+{TimeSpan.FromSeconds(bonusSec):m\\:ss})</color>" : "";

            string durationToken = "$item_food_duration";
            string localizedDuration = Localization.instance != null ? Localization.instance.Localize(durationToken) : "Duration";

            Player.Food? currentEaten = activeFood ?? player.GetFoods()?.Find(x => x.m_item.m_shared.m_name == item.m_shared.m_name);

            var allTexts = tooltipGO.GetComponentsInChildren<TMP_Text>(true);
            foreach (var textComp in allTexts)
            {
                if (string.IsNullOrEmpty(textComp.text)) continue;
                if (!textComp.text.Contains(durationToken) && !textComp.text.Contains(localizedDuration)) continue;

                var labelLines = textComp.text.Split('\n');
                int durationLineIndex = -1;
                for (int i = 0; i < labelLines.Length; i++)
                {
                    if (labelLines[i].Contains(durationToken) || labelLines[i].Contains(localizedDuration))
                    {
                        durationLineIndex = i;
                        break;
                    }
                }

                if (durationLineIndex < 0) continue;

                var parent = textComp.transform.parent;
                if (parent == null) continue;

                var siblingTexts = parent.GetComponentsInChildren<TMP_Text>(true);
                foreach (var rightComp in siblingTexts)
                {
                    if (rightComp == textComp) continue;
                    if (string.IsNullOrEmpty(rightComp.text)) continue;

                    var valLines = rightComp.text.Split('\n');
                    if (valLines.Length > durationLineIndex)
                    {
                        if (currentEaten != null)
                        {
                            string currentStr = TimeSpan.FromSeconds(Mathf.CeilToInt(currentEaten.m_time)).ToString(@"m\:ss");
                            valLines[durationLineIndex] = $"{currentStr} / <color=yellow>{effectiveStr}</color>";
                        }
                        else
                        {
                            valLines[durationLineIndex] = $"<color=yellow>{effectiveStr}</color>{bonusTag}";
                        }
                        rightComp.text = string.Join("\n", valLines);
                        return;
                    }
                }
            }
        }

        /// <summary>
        /// Renders the compact base view adhering strictly to the vanilla VikingLib specification:
        /// Auga's standard populated stat rows (Durability, Weight, Evaluated Damage, Block, Parry, Knockback, Backstab, Stamina)
        /// followed directly by the expand hint.
        /// Relegates all complex combat matrix rows (Cleave, Combos, Finishers, Secondary Attacks) to the Extended Combat Dossier.
        /// </summary>
        private static void BuildCompactCombatSection(GameObject tooltipGO, ItemDrop.ItemData item, bool isUpgradePreview = false)
        {
            // Subtle divider and centered expand hint (suppressed in upgrade preview mode)
            if (!isUpgradePreview)
            {
                global::Auga.API.ComplexTooltip_AddDivider(tooltipGO);
                var hintBox = global::Auga.API.ComplexTooltip_AddCenteredTextBox(tooltipGO);
                if (hintBox != null)
                {
                    string keyLabel = TooltipEngine.GetKeyLabel(ModConfig.TooltipExpandKey.Value);
                    string actionWord = ModConfig.TooltipExpandBehavior.Value == TooltipExpandBehavior.Toggle ? "Press" : "Hold";
                    global::Auga.API.TooltipTextBox_AddLine(hintBox, $"<color=#888888>[{keyLabel}] {actionWord}: Extended Combat Dossier</color>", localize: false);
                }
            }
        }

        /// <summary>
        /// Renders the full Extended Combat Dossier matrix across all combo steps and secondary attacks,
        /// clearing compact clutter to present a clean, structured combat matrix.
        /// </summary>
        private static void BuildExtendedDossier(GameObject tooltipGO, ItemDrop.ItemData item)
        {
            // Clear default boxes to present the focused Extended Combat Dossier
            global::Auga.API.ComplexTooltip_ClearTextBoxes(tooltipGO);

            // 1. Header
            global::Auga.API.ComplexTooltip_AddDivider(tooltipGO);
            var titleBox = global::Auga.API.ComplexTooltip_AddCenteredTextBox(tooltipGO);
            if (titleBox != null)
            {
                global::Auga.API.TooltipTextBox_AddLine(titleBox, "<color=#FFAA00><b>EXTENDED COMBAT DOSSIER</b></color>", localize: false);
            }

            // 2. Common Properties
            var commonBox = global::Auga.API.ComplexTooltip_AddTwoColumnTextBox(tooltipGO);
            if (commonBox != null)
            {
                bool isTwoHanded = item.m_shared.m_itemType is ItemDrop.ItemData.ItemType.TwoHandedWeapon
                    or ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft
                    or ItemDrop.ItemData.ItemType.Bow;
                global::Auga.API.TooltipTextBox_AddLine(commonBox, "Type", isTwoHanded ? "$item_twohanded" : "$item_onehanded", localize: true);

                var player = TooltipEngine.GetLocalPlayerSafe();
                float skillFactor = player != null ? player.GetSkillFactor(Skills.SkillType.Blocking) : 0f;
                float baseBlock = item.GetBlockPower(item.m_quality, skillFactor);
                float blockMult = player != null ? CharacterStatManager.GetStat(player, CharacterStatType.BlockPowerMultiplier) : 1f;
                float blockArmor = baseBlock * blockMult;

                float parryBonus = item.m_shared.m_timedBlockBonus;
                float parryMult = player != null ? CharacterStatManager.GetStat(player, CharacterStatType.ParryMultiplier) : 1f;
                float effectiveParry = blockArmor * parryBonus * parryMult;

                if (blockArmor > 0f)
                {
                    if (parryBonus > 1.0f)
                    {
                        // Simplified non-verbose formatting: e.g. "24 (Parry: 48)"
                        global::Auga.API.TooltipTextBox_AddLine(commonBox, "$item_blockarmor", $"{blockArmor:0}", $"Parry: {effectiveParry:0}", localize: true);
                    }
                    else
                    {
                        global::Auga.API.TooltipTextBox_AddLine(commonBox, "$item_blockarmor", $"{blockArmor:0}", localize: true);
                    }
                }

                if (item.m_shared.m_backstabBonus > 1.0f)
                {
                    global::Auga.API.TooltipTextBox_AddLine(commonBox, "$item_backstab", $"{item.m_shared.m_backstabBonus / 2.0f:F1}x", localize: true);
                }

                if (Mathf.Abs(item.m_shared.m_movementModifier) > 0.001f)
                {
                    string moveStr = (item.m_shared.m_movementModifier * 100f).ToString("+0;-0");
                    global::Auga.API.TooltipTextBox_AddLine(commonBox, "$item_movement_modifier", $"{moveStr}%", localize: true);
                }

                if (item.m_shared.m_equipStatusEffect != null)
                {
                    global::Auga.API.TooltipTextBox_AddLine(commonBox, "Buff", item.m_shared.m_equipStatusEffect.m_name, localize: true);
                }
            }

            // 3. Attack Profile Cards
            var attacker = TooltipEngine.GetLocalPlayerSafe();
            var cards = TooltipEngine.BuildAttackCards(item, item.m_quality, item.m_worldLevel, attacker);

            foreach (var card in cards)
            {
                global::Auga.API.ComplexTooltip_AddDivider(tooltipGO);

                var cardTitleBox = global::Auga.API.ComplexTooltip_AddCenteredTextBox(tooltipGO);
                if (cardTitleBox != null)
                {
                    global::Auga.API.TooltipTextBox_AddLine(cardTitleBox, $"<color=#FFD700><b>{card.Title}</b></color>", localize: false);
                }

                var cardBox = global::Auga.API.ComplexTooltip_AddTwoColumnTextBox(tooltipGO);
                if (cardBox != null)
                {
                    // Damage ranges
                    foreach (var kvp in card.StepRanges.Where(k => k.Value.Min > 0.01f || k.Value.Max > 0.01f))
                    {
                        string rangeStr = TooltipEngine.FormatRange(kvp.Value.Min, kvp.Value.Max);
                        string typeLabel = TooltipEngine.GetLocalizedDamageType(kvp.Key);
                        string typeColor = TooltipEngine.GetDamageTypeColor(kvp.Key);
                        global::Auga.API.TooltipTextBox_AddLine(cardBox, typeLabel, $"<color={typeColor}>{rangeStr}</color>", localize: false);

                        if (ModConfig.StaggerOverhaulEnabled.Value)
                        {
                            if (kvp.Key == DamageType.Slash)
                            {
                                float bleedPct = ModConfig.SlashBleedPercent.Value + (attacker != null ? CharacterStatManager.GetStat(attacker, CharacterStatType.SlashBleedPercent) : 0f);
                                if (bleedPct > 0.001f)
                                {
                                    string bleedStr = TooltipEngine.FormatRange(kvp.Value.Min * bleedPct, kvp.Value.Max * bleedPct);
                                    global::Auga.API.TooltipTextBox_AddLine(cardBox, "  <color=#B91C1C>Bleed</color>", $"<color=#B91C1C>+{bleedStr}</color>", localize: false);
                                }
                            }
                            else if (kvp.Key == DamageType.Blunt)
                            {
                                float baseStag = card.StaggerMultiplier > 0.01f ? card.StaggerMultiplier : (card.NativeAttack?.m_staggerMultiplier ?? 1.0f);
                                float stagMult = baseStag * (attacker != null ? CharacterStatManager.GetStat(attacker, CharacterStatType.StaggerDamage) : 1f);
                                string stagStr = TooltipEngine.FormatRange(kvp.Value.Min * stagMult, kvp.Value.Max * stagMult);
                                global::Auga.API.TooltipTextBox_AddLine(cardBox, "  <color=#F59E0B>Stagger</color>", $"<color=#F59E0B>{stagStr}</color>", localize: false);
                            }
                        }
                    }

                    // Bow properties
                    if (item.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Bow && card.NativeAttack != null)
                    {
                        if (card.NativeAttack.m_drawDurationMin > 0f)
                        {
                            float speed = attacker != null ? CharacterStatManager.GetStat(attacker, CharacterStatType.BowDrawSpeed) : 1f;
                            float drawDuration = card.NativeAttack.m_drawDurationMin / Mathf.Max(0.01f, speed);
                            global::Auga.API.TooltipTextBox_AddLine(cardBox, "Draw Time", $"{drawDuration:0.0}s", localize: false);
                        }

                        if (card.NativeAttack.m_drawStaminaDrain > 0f)
                        {
                            float holdDrain = attacker != null
                                ? CharacterStatManager.GetEffectiveActionCost(card.NativeAttack.m_drawStaminaDrain, attacker, CharacterStatType.BowDrawStaminaEfficiency)
                                : card.NativeAttack.m_drawStaminaDrain;
                            global::Auga.API.TooltipTextBox_AddLine(cardBox, "Hold Stamina", $"{holdDrain:0}/s", localize: false);
                        }

                        if (card.NativeAttack.m_projectileVel > 0f)
                        {
                            global::Auga.API.TooltipTextBox_AddLine(cardBox, "Velocity", $"{card.NativeAttack.m_projectileVel:0}", localize: false);
                        }
                    }

                    // Cleave
                    bool canCleave = card.Cleave > 0.001f &&
                                     (card.NativeAttack == null ||
                                      (card.NativeAttack.m_attackType != Attack.AttackType.Projectile &&
                                       card.NativeAttack.m_attackType != Attack.AttackType.TriggerProjectile &&
                                       card.NativeAttack.m_attackProjectile == null)) &&
                                     item.m_shared.m_itemType != ItemDrop.ItemData.ItemType.Bow &&
                                     item.m_shared.m_skillType != Skills.SkillType.Bows &&
                                     item.m_shared.m_skillType != Skills.SkillType.Crossbows;

                    if (canCleave)
                    {
                        global::Auga.API.TooltipTextBox_AddLine(cardBox, "Cleave", $"{card.Cleave * 100f:F0}%", localize: false);
                    }

                    // Stamina
                    if (card.Stamina > 0.01f)
                    {
                        global::Auga.API.TooltipTextBox_AddLine(cardBox, "$item_staminause", $"{Mathf.RoundToInt(card.Stamina)}", localize: true);
                    }

                    // Eitr
                    if (card.Eitr > 0.01f)
                    {
                        global::Auga.API.TooltipTextBox_AddLine(cardBox, "$item_eitruse", $"{Mathf.RoundToInt(card.Eitr)}", localize: true);
                    }

                    // Knockback
                    if (card.Knockback > 0)
                    {
                        global::Auga.API.TooltipTextBox_AddLine(cardBox, "$item_knockback", $"{card.Knockback}", localize: true);
                    }

                    // On-Hit Status Effect
                    if (!string.IsNullOrEmpty(card.OnHitStatusEffect))
                    {
                        var def = StatusEffects.StatusEffectRegistry.GetDefinition(card.OnHitStatusEffect);
                        string seName = !string.IsNullOrEmpty(def?.DisplayName) ? def.DisplayName : card.OnHitStatusEffect;
                        global::Auga.API.TooltipTextBox_AddLine(cardBox, "Inflicts", seName, $"{card.StatusEffectDuration:0.#}s", localize: false);
                    }

                    // Attack-specific trait / modifier line (Tier 3 compounding multiplier in orange #EAA858)
                    if (!string.IsNullOrEmpty(card.TraitValue))
                    {
                        string label = !string.IsNullOrEmpty(card.TraitLabel) ? card.TraitLabel : "Trait";
                        global::Auga.API.TooltipTextBox_AddLine(cardBox, label, $"<color=#EAA858>{card.TraitValue}</color>", localize: false);
                    }
                    else if (!string.IsNullOrEmpty(card.TraitDescription))
                    {
                        global::Auga.API.TooltipTextBox_AddLine(cardBox, "Trait", $"<color=#EAA858>{card.TraitDescription}</color>", localize: false);
                    }
                }
            }

            // 4. Footer Hint
            global::Auga.API.ComplexTooltip_AddDivider(tooltipGO);
            var footBox = global::Auga.API.ComplexTooltip_AddCenteredTextBox(tooltipGO);
            if (footBox != null)
            {
                string keyLabel = TooltipEngine.GetKeyLabel(ModConfig.TooltipExpandKey.Value);
                string actionWord = ModConfig.TooltipExpandBehavior.Value == TooltipExpandBehavior.Toggle ? "Press" : "Hold";
                global::Auga.API.TooltipTextBox_AddLine(footBox, $"<color=#888888>[{keyLabel}] {actionWord}: Compact View</color>", localize: false);
            }
        }

        /// <summary>
        /// Finds the Auga ComplexTooltip MonoBehaviour on a target GameObject or its hierarchy.
        /// </summary>
        internal static MonoBehaviour? FindComplexTooltip(GameObject? go)
        {
            if (go == null) return null;

            foreach (var c in go.GetComponents<MonoBehaviour>())
            {
                if (c != null && c.GetType().Name == "ComplexTooltip")
                {
                    return c;
                }
            }

            foreach (var c in go.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (c != null && c.GetType().Name == "ComplexTooltip")
                {
                    return c;
                }
            }

            return null;
        }

        private static int GetPreviewQuality(MonoBehaviour? complexTooltip, int fallback)
        {
            if (complexTooltip == null) return fallback;
            var field = complexTooltip.GetType().GetField("_quality", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (field != null)
            {
                var val = field.GetValue(complexTooltip);
                if (val is int q && q > 0) return q;
            }
            return fallback;
        }

        /// <summary>
        /// Forces Auga's active screen tooltip to regenerate its layout immediately
        /// when the player toggles or holds the expand key.
        /// </summary>
        public static void RefreshActiveTooltip()
        {
            var activeTooltip = s_activeTooltipField?.GetValue(null) as GameObject;
            if (activeTooltip == null || !activeTooltip.activeSelf) return;

            var complexTooltip = FindComplexTooltip(activeTooltip);
            if (complexTooltip == null) return;

            var ctType = complexTooltip.GetType();
            var itemField = ctType.GetField("_item", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            var qualityField = ctType.GetField("_quality", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            var variantField = ctType.GetField("_variant", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            var origField = ctType.GetField("_originalTooltip", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

            var currentItem = itemField?.GetValue(complexTooltip) as ItemDrop.ItemData;
            int quality = qualityField != null ? (int)qualityField.GetValue(complexTooltip) : -1;
            int variant = variantField != null ? (int)variantField.GetValue(complexTooltip) : -1;

            if (currentItem != null)
            {
                itemField?.SetValue(complexTooltip, null);
                origField?.SetValue(complexTooltip, null);

                var setItemMethod = ctType.GetMethod("SetItem", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(ItemDrop.ItemData), typeof(int), typeof(int) }, null);
                if (setItemMethod != null)
                {
                    setItemMethod.Invoke(complexTooltip, new object[] { currentItem, quality, variant });
                    return;
                }
            }

            var regenMethod = ctType.GetMethod("Regenerate", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            regenMethod?.Invoke(complexTooltip, null);
        }
    }
}
