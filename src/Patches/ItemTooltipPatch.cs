using System;
using HarmonyLib;
using UnityEngine;
using VikingLib.Configuration;
using VikingLib.Stats;
using VikingLib.UI.Tooltip;

namespace VikingLib.Patches
{
    /// <summary>
    /// Harmony patches intercepting weapon tooltip generation to display practical,
    /// modifier-pipeline-evaluated damage ranges instead of vanilla's theoretical numbers.
    /// </summary>
    [HarmonyPatch]
    public static class ItemTooltipPatch
    {
        [HarmonyPatch(typeof(ItemDrop.ItemData), nameof(ItemDrop.ItemData.GetTooltip),
            new Type[] { typeof(ItemDrop.ItemData), typeof(int), typeof(bool), typeof(float), typeof(int), typeof(bool) })]
        [HarmonyPrefix]
        public static bool PrefixGetTooltip(
            ItemDrop.ItemData item,
            int qualityLevel,
            bool crafting,
            float worldLevel,
            int stackOverride,
            bool appending,
            ref string __result)
        {
            if (ModConfig.ModEnabled.Value && ModConfig.CustomTooltipEnabled.Value && item != null)
            {
                ItemTooltipContext.Current = new ItemTooltipContext(item, qualityLevel, crafting, worldLevel, Player.m_localPlayer);

                // When Project Auga is loaded, Auga handles its own UI tooltips via ComplexTooltip.
                // Auga calls item.GetTooltip(-1) internally to parse extra mod descriptions;
                // deferring to vanilla avoids polluting Auga's parser with formatted VikingLib matrix strings.
                if (global::Auga.API.IsLoaded())
                {
                    return true;
                }

                if (TooltipEngine.IsWeaponOrTool(item))
                {
                    __result = TooltipEngine.FormatFullTooltip(item, qualityLevel, crafting, worldLevel);
                    return false; // Skip vanilla format completely for weapons!
                }
            }

            return true;
        }

        [HarmonyPatch(typeof(ItemDrop.ItemData), nameof(ItemDrop.ItemData.GetTooltip),
            new Type[] { typeof(ItemDrop.ItemData), typeof(int), typeof(bool), typeof(float), typeof(int), typeof(bool) })]
        [HarmonyPostfix]
        public static void PostfixGetTooltip(ItemDrop.ItemData item, ref string __result)
        {
            ItemTooltipContext.Current = null;

            if (item?.m_shared != null && (item.m_shared.m_food > 0f || item.m_shared.m_foodStamina > 0f || item.m_shared.m_foodEitr > 0f))
            {
                if (ModConfig.ModEnabled.Value && FoodModifierRegistry.HasModifiers && !string.IsNullOrEmpty(__result))
                {
                    FoodModifierRegistry.EvaluateBaseValues(item, out float modHp, out float modStam, out float modEitr, out float modRegen);
                    ReplaceFoodStatLine(ref __result, "$item_food_health", "#ff8080ff", item.m_shared.m_food, modHp);
                    ReplaceFoodStatLine(ref __result, "$item_food_stamina", "#ffff80ff", item.m_shared.m_foodStamina, modStam);
                    ReplaceFoodStatLine(ref __result, "$item_food_eitr", "#9090ffff", item.m_shared.m_foodEitr, modEitr);
                    ReplaceFoodStatLine(ref __result, "$item_food_regen", "orange", item.m_shared.m_foodRegen, modRegen, " hp/tick");
                }

                var player = Player.m_localPlayer;
                if (player != null && ModConfig.ModEnabled.Value && ModConfig.EnableCharacterStats.Value && !string.IsNullOrEmpty(__result))
                {
                    float mult = CharacterStatManager.GetStat(player, CharacterStatType.FoodDurationMultiplier);
                    if (Mathf.Abs(mult - 1f) > 0.001f)
                    {
                        float baseTime = item.m_shared.m_foodBurnTime;
                        float effectiveTime = baseTime * mult;
                        string baseStr = ItemDrop.ItemData.GetDurationString(baseTime);
                        string effectiveStr = ItemDrop.ItemData.GetDurationString(effectiveTime);

                        string oldLine1 = $"$item_food_duration: <color=orange>{baseStr}</color>";
                        string newLine1 = $"$item_food_duration: <color=yellow>{effectiveStr}</color>";
                        if (mult > 1.0f)
                        {
                            string bonusStr = ItemDrop.ItemData.GetDurationString(effectiveTime - baseTime);
                            newLine1 += $" (<color=#1B9B37>+{bonusStr}</color>)";
                        }

                        if (__result.Contains(oldLine1))
                        {
                            __result = __result.Replace(oldLine1, newLine1);
                        }
                        else
                        {
                            string localizedToken = Localization.instance != null ? Localization.instance.Localize("$item_food_duration") : "Duration";
                            string oldLine2 = $"{localizedToken}: <color=orange>{baseStr}</color>";
                            string newLine2 = $"{localizedToken}: <color=yellow>{effectiveStr}</color>";
                            if (mult > 1.0f)
                            {
                                string bonusStr = ItemDrop.ItemData.GetDurationString(effectiveTime - baseTime);
                                newLine2 += $" (<color=#1B9B37>+{bonusStr}</color>)";
                            }
                            __result = __result.Replace(oldLine2, newLine2);
                        }
                    }
                }
            }

            if (item?.m_shared != null && item.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Shield &&
                ModConfig.ModEnabled.Value && ModConfig.ShieldPoiseRetaliationEnabled.Value && !string.IsNullOrEmpty(__result))
            {
                var player = Player.m_localPlayer;
                float skillFactor = player != null ? player.GetSkillFactor(Skills.SkillType.Blocking) : 0f;
                float blockPower = item.GetBlockPower(item.m_quality, skillFactor);
                float ratio = Combat.Stagger.StaggerManager.GetShieldPoiseMultiplier(item, isParry: false);
                float blockPoise = blockPower * ratio;

                bool isTower = item.m_shared.m_timedBlockBonus <= 1.01f;
                string poiseLines = $"\n$item_blockarmor (poise): <color=#F59E0B>{blockPoise:0}</color>";

                if (!isTower && item.m_shared.m_timedBlockBonus > 1.0f)
                {
                    float parryMult = item.m_shared.m_timedBlockBonus;
                    float statMult = player != null ? CharacterStatManager.GetStat(player, CharacterStatType.ParryPoiseMultiplier) : 1f;
                    float configParryMult = Combat.Stagger.StaggerManager.GetShieldPoiseMultiplier(item, isParry: true);
                    float parryPoise = blockPower * parryMult * statMult * configParryMult;
                    poiseLines += $"\n$item_parrybonus (poise): <color=#F59E0B>{parryPoise:0}</color>";
                }

                __result += poiseLines;
            }
        }

        [HarmonyPatch(typeof(HitData.DamageTypes), nameof(HitData.DamageTypes.GetTooltipString), new Type[] { typeof(Skills.SkillType) })]
        [HarmonyPrefix]
        public static bool PrefixDamageGetTooltipString(HitData.DamageTypes __instance, Skills.SkillType skillType, ref string __result)
        {
            if (!ModConfig.ModEnabled.Value || !ModConfig.CustomTooltipEnabled.Value)
            {
                return true; // Defer to vanilla format
            }

            __result = TooltipEngine.FormatDamageTooltip(ItemTooltipContext.Current, __instance, skillType);
            return false; // Skip vanilla format
        }

        /// <summary>
        /// Instantly refreshes the inventory tooltip when the player presses or releases the expand key.
        /// </summary>
        [HarmonyPatch(typeof(InventoryGui), "Update")]
        [HarmonyPostfix]
        public static void PostfixInventoryGuiUpdate(InventoryGui __instance)
        {
            if (!ModConfig.ModEnabled.Value || !ModConfig.CustomTooltipEnabled.Value) return;

            var expandKey = ModConfig.TooltipExpandKey.Value;
            bool isShift = expandKey == KeyCode.LeftShift || expandKey == KeyCode.RightShift;

            bool triggered = false;

            if (Input.GetKeyDown(expandKey) || (isShift && (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift))))
            {
                if (ModConfig.TooltipExpandBehavior.Value == TooltipExpandBehavior.Toggle)
                {
                    ModConfig.IsTooltipToggleActive = !ModConfig.IsTooltipToggleActive;
                }
                triggered = true;
            }
            else if (Input.GetKeyUp(expandKey) || (isShift && (Input.GetKeyUp(KeyCode.LeftShift) || Input.GetKeyUp(KeyCode.RightShift))))
            {
                if (ModConfig.TooltipExpandBehavior.Value == TooltipExpandBehavior.Hold)
                {
                    triggered = true;
                }
            }

            if (triggered && Player.m_localPlayer != null)
            {
                if (__instance.m_playerGrid != null)
                {
                    __instance.m_playerGrid.UpdateInventory(Player.m_localPlayer.GetInventory(), Player.m_localPlayer, null);
                }
                if (__instance.ContainerGrid != null && __instance.IsContainerOpen())
                {
                    __instance.ContainerGrid.UpdateInventory(__instance.ContainerGrid.GetInventory(), Player.m_localPlayer, null);
                }

                if (global::Auga.API.IsLoaded())
                {
                    VikingLib.UI.Auga.AugaTooltipAdapter.RefreshActiveTooltip();
                }
                else
                {
                    var current = AccessTools.Field(typeof(UITooltip), "m_current")?.GetValue(null) as UITooltip;
                    if (current != null)
                    {
                        AccessTools.Method(typeof(UITooltip), "UpdateTextElements")?.Invoke(current, null);
                    }
                }
            }
        }

        /// <summary>
        /// Resets the toggle state whenever the inventory is closed.
        /// </summary>
        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Hide))]
        [HarmonyPostfix]
        public static void PostfixInventoryGuiHide()
        {
            ModConfig.IsTooltipToggleActive = false;
        }

        private static void ReplaceFoodStatLine(
            ref string tooltip,
            string token,
            string colorTag,
            float vanillaValue,
            float modifiedValue,
            string suffix = "")
        {
            if (vanillaValue <= 0f || Mathf.Abs(modifiedValue - vanillaValue) <= 0.01f) return;

            string modifiedStr = FormatFoodValue(modifiedValue);
            string oldTokenLine = $"{token}: <color={colorTag}>{vanillaValue}{suffix}</color>";
            string newTokenLine = $"{token}: <color={colorTag}>{modifiedStr}{suffix}</color>";

            if (tooltip.Contains(oldTokenLine))
            {
                tooltip = tooltip.Replace(oldTokenLine, newTokenLine);
                return;
            }

            if (Localization.instance != null)
            {
                string localizedToken = Localization.instance.Localize(token);
                string oldLocLine = $"{localizedToken}: <color={colorTag}>{vanillaValue}{suffix}</color>";
                string newLocLine = $"{localizedToken}: <color={colorTag}>{modifiedStr}{suffix}</color>";
                if (tooltip.Contains(oldLocLine))
                {
                    tooltip = tooltip.Replace(oldLocLine, newLocLine);
                }
            }
        }

        internal static string FormatFoodValue(float value)
        {
            float rounded = Mathf.Round(value);
            return Mathf.Abs(value - rounded) < 0.05f ? rounded.ToString("0") : value.ToString("0.0");
        }
    }
}
