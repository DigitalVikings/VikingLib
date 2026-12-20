#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using VikingLib.Configuration;
using VikingLib.UI.Tooltip;
using VikingLib.UI.Tooltip.Model;

namespace VikingLib.Patches
{
    /// <summary>
    /// Native <see cref="UITooltip"/> integration for the Wood &amp; Bronze uGUI tooltip system,
    /// plus rich-text fallback routing on <see cref="ItemDrop.ItemData.GetTooltip(int)"/>.
    /// </summary>
    [HarmonyPatch]
    public static class ItemTooltipPatch
    {
        private sealed class TooltipTargetBinding
        {
            public ItemDrop.ItemData? Item;
            public int? StackOverride;
            public int? QualityOverride;
            public string? TooltipOverride;
        }

        private const string CustomPanelName = "VikingTooltipPanel";

        private static readonly ConditionalWeakTable<UITooltip, TooltipTargetBinding> _bindings = new();
        private static readonly UnityTooltipRenderer _renderer = new();
        private static readonly FieldInfo? _tooltipField = AccessTools.Field(typeof(UITooltip), "m_tooltip");
        private static readonly FieldInfo? _currentField = AccessTools.Field(typeof(UITooltip), "m_current");
        private static readonly FieldInfo? _selectedRecipeField = AccessTools.Field(typeof(InventoryGui), "m_selectedRecipe");
        private static readonly PropertyInfo? _pairRecipeProp = _selectedRecipeField?.FieldType.GetProperty("Recipe", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo? _pairRecipeField = _selectedRecipeField?.FieldType.GetField("Recipe", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly PropertyInfo? _pairItemProp = _selectedRecipeField?.FieldType.GetProperty("ItemData", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo? _pairItemField = _selectedRecipeField?.FieldType.GetField("ItemData", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        private static GameObject? GetActiveTooltipObject() => _tooltipField?.GetValue(null) as GameObject;
        private static UITooltip? GetCurrentTooltipTarget() => _currentField?.GetValue(null) as UITooltip;

        private static void BindTarget(
            UITooltip? tooltip,
            ItemDrop.ItemData? item,
            int? stackOverride = null,
            int? qualityOverride = null,
            string? tooltipOverride = null)
        {
            if (tooltip == null) return;
            if (item == null && string.IsNullOrEmpty(tooltipOverride))
            {
                _bindings.Remove(tooltip);
                return;
            }

            if (!_bindings.TryGetValue(tooltip, out var binding))
            {
                binding = new TooltipTargetBinding();
                _bindings.Add(tooltip, binding);
            }

            binding.Item = item;
            binding.StackOverride = stackOverride;
            binding.QualityOverride = qualityOverride;
            binding.TooltipOverride = tooltipOverride;
        }

        private static void ClearTarget(UITooltip? tooltip)
        {
            if (tooltip != null)
            {
                _bindings.Remove(tooltip);
            }
        }

        [HarmonyPatch(typeof(ItemDrop.ItemData), nameof(ItemDrop.ItemData.GetTooltip),
            new Type[] { typeof(ItemDrop.ItemData), typeof(int), typeof(bool), typeof(float), typeof(int), typeof(bool) })]
        [HarmonyPrefix]
        public static bool PrefixGetTooltip(
            bool __runOriginal,
            ItemDrop.ItemData item,
            int qualityLevel,
            bool crafting,
            float worldLevel,
            int stackOverride,
            bool appending,
            ref string __result)
        {
            if (!__runOriginal) return true;
            if (!ModConfig.ModEnabled.Value || !ModConfig.CustomTooltipEnabled.Value || item?.m_shared == null)
            {
                return true;
            }

            bool isExtended = TooltipEngine.IsExpanded();
            int? stack = stackOverride >= 0 ? stackOverride : null;
            int? quality = qualityLevel > 0 ? qualityLevel : null;

            TooltipDocument? doc = TooltipDocumentPipeline.BuildDocument(item, Player.m_localPlayer, isExtended, stack, quality);
            if (doc == null) return true;

            __result = RichTextFormatter.Format(doc, isExtended);
            return false;
        }

        [HarmonyPatch(typeof(InventoryGrid), "CreateItemTooltip")]
        [HarmonyPostfix]
        public static void PostfixCreateItemTooltip(ItemDrop.ItemData item, UITooltip tooltip)
        {
            BindTarget(tooltip, item);
        }

        [HarmonyPatch(typeof(InventoryGrid), "UpdateGui")]
        [HarmonyPostfix]
        public static void PostfixInventoryGridUpdateGui(List<InventoryElement> ___m_elements)
        {
            if (___m_elements == null) return;
            for (int i = 0; i < ___m_elements.Count; i++)
            {
                var elem = ___m_elements[i];
                if (elem != null && !elem.m_used)
                {
                    ClearTarget(elem.m_tooltip);
                }
            }
        }

        [HarmonyPatch(typeof(StoreGui), "FillList")]
        [HarmonyPostfix]
        public static void PostfixStoreGuiFillList(List<GameObject> ___m_itemList, Trader ___m_trader)
        {
            if (___m_itemList == null || ___m_trader == null) return;
            List<Trader.TradeItem>? availableItems = ___m_trader.GetAvailableItems();
            if (availableItems == null) return;

            int count = Math.Min(availableItems.Count, ___m_itemList.Count);
            for (int i = 0; i < count; i++)
            {
                GameObject rowGo = ___m_itemList[i];
                if (rowGo == null) continue;
                UITooltip? tooltip = rowGo.GetComponent<UITooltip>();
                if (tooltip == null) continue;

                Trader.TradeItem tradeItem = availableItems[i];
                if (tradeItem == null)
                {
                    ClearTarget(tooltip);
                    continue;
                }

                ItemDrop.ItemData? itemData = tradeItem.m_prefab != null ? tradeItem.m_prefab.m_itemData : null;
                int? stack = tradeItem.m_stack > 1 ? tradeItem.m_stack : null;
                string? tooltipOverride = !string.IsNullOrEmpty(tradeItem.m_tooltip) ? tradeItem.m_tooltip : null;
                BindTarget(tooltip, itemData, stackOverride: stack, tooltipOverride: tooltipOverride);
            }
        }

        [HarmonyPatch(typeof(UITooltip), nameof(UITooltip.Set),
            new Type[] { typeof(string), typeof(string), typeof(RectTransform), typeof(Vector2) })]
        [HarmonyPostfix]
        public static void PostfixUITooltipSet(UITooltip __instance, string topic, string text)
        {
            if (string.IsNullOrEmpty(topic) && string.IsNullOrEmpty(text))
            {
                ClearTarget(__instance);
            }
            else if (GetCurrentTooltipTarget() == __instance && GetActiveTooltipObject() != null)
            {
                ApplyCustomTooltipPanel(__instance);
            }
        }

        [HarmonyPatch(typeof(UITooltip), nameof(UITooltip.OnHoverStart))]
        [HarmonyPostfix]
        public static void PostfixUITooltipOnHoverStart(UITooltip __instance)
        {
            if (__instance == null) return;
            if (string.IsNullOrEmpty(__instance.m_text) && string.IsNullOrEmpty(__instance.m_topic)) return;
            if (GetCurrentTooltipTarget() != __instance) return;

            ApplyCustomTooltipPanel(__instance);
        }

        [HarmonyPatch(typeof(UITooltip), "LateUpdate")]
        [HarmonyPrefix]
        public static void PrefixUITooltipLateUpdate(UITooltip __instance, out bool __state)
        {
            GameObject? tooltipGo = GetActiveTooltipObject();
            __state = tooltipGo != null && !tooltipGo.activeSelf && GetCurrentTooltipTarget() == __instance;
        }

        [HarmonyPatch(typeof(UITooltip), "LateUpdate")]
        [HarmonyPostfix]
        public static void PostfixUITooltipLateUpdate(UITooltip __instance, bool __state)
        {
            if (!__state) return;

            GameObject? tooltipGo = GetActiveTooltipObject();
            if (tooltipGo == null || !tooltipGo.activeSelf || tooltipGo.transform.childCount == 0) return;

            Transform firstChild = tooltipGo.transform.GetChild(0);
            if (firstChild != null && string.Equals(firstChild.name, CustomPanelName, StringComparison.Ordinal) &&
                firstChild is RectTransform panelRect)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(panelRect);
                Utils.ClampUIToScreen(panelRect);
            }
        }

        /// <summary>
        /// Instantly refreshes the active tooltip when the player presses or releases the expand key.
        /// </summary>
        [HarmonyPatch(typeof(InventoryGui), "Update")]
        [HarmonyPostfix]
        public static void PostfixInventoryGuiUpdate(InventoryGui __instance)
        {
            if (!ModConfig.ModEnabled.Value || !ModConfig.CustomTooltipEnabled.Value) return;

            KeyCode expandKey = ModConfig.TooltipExpandKey.Value;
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

                UITooltip? current = GetCurrentTooltipTarget();
                if (current != null && GetActiveTooltipObject() != null)
                {
                    ApplyCustomTooltipPanel(current);
                }
            }
        }

        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Hide))]
        [HarmonyPostfix]
        public static void PostfixInventoryGuiHide()
        {
            ModConfig.IsTooltipToggleActive = false;
        }

        [HarmonyPatch(typeof(InventoryGui), "UpdateRecipe")]
        [HarmonyPostfix]
        public static void PostfixInventoryGuiUpdateRecipe(
            InventoryGui __instance,
            Player player,
            int ___m_selectedVariant,
            bool ___m_touchMultiCrafting)
        {
            if (__instance == null || !ModConfig.ModEnabled.Value || !ModConfig.CustomTooltipEnabled.Value)
            {
                return;
            }

            object? selectedPair = _selectedRecipeField?.GetValue(__instance);
            Recipe? recipe = selectedPair != null
                ? (_pairRecipeProp?.GetValue(selectedPair) as Recipe ?? _pairRecipeField?.GetValue(selectedPair) as Recipe)
                : null;
            ItemDrop.ItemData? upgradeItem = selectedPair != null
                ? (_pairItemProp?.GetValue(selectedPair) as ItemDrop.ItemData ?? _pairItemField?.GetValue(selectedPair) as ItemDrop.ItemData)
                : null;

            int targetQuality = upgradeItem == null ? 1 : upgradeItem.m_quality + 1;
            bool multiCraft = upgradeItem == null && (ZInput.GetButton("AltPlace") || ZInput.GetButton("JoyLStick") || ___m_touchMultiCrafting);
            int craftMult = multiCraft ? Math.Max(1, __instance.m_multiCraftAmount) : 1;
            int craftAmount = recipe != null ? Math.Max(1, recipe.m_amount * craftMult) : 1;
            int variant = upgradeItem?.m_variant ?? ___m_selectedVariant;
            bool isExtended = TooltipEngine.IsExpanded();

            CraftingPanelController.UpdateCraftingPanel(
                __instance,
                _renderer,
                player,
                recipe,
                upgradeItem,
                targetQuality,
                craftAmount,
                variant,
                isExtended);
        }

        private static void ApplyCustomTooltipPanel(UITooltip target)
        {
            GameObject? tooltipGo = GetActiveTooltipObject();
            if (tooltipGo == null) return;

            // Remove any prior custom panel and restore vanilla child visibility
            for (int i = tooltipGo.transform.childCount - 1; i >= 0; i--)
            {
                Transform child = tooltipGo.transform.GetChild(i);
                if (string.Equals(child.name, CustomPanelName, StringComparison.Ordinal))
                {
                    UnityEngine.Object.Destroy(child.gameObject);
                }
                else
                {
                    child.gameObject.SetActive(true);
                }
            }

            if (!ModConfig.ModEnabled.Value || !ModConfig.CustomTooltipEnabled.Value) return;
            if (!_bindings.TryGetValue(target, out TooltipTargetBinding? binding) ||
                binding?.Item == null ||
                !string.IsNullOrEmpty(binding.TooltipOverride))
            {
                return;
            }

            bool isExtended = TooltipEngine.IsExpanded();
            TooltipDocument? doc = TooltipDocumentPipeline.BuildDocument(
                binding.Item,
                Player.m_localPlayer,
                isExtended,
                binding.StackOverride,
                binding.QualityOverride);
            if (doc == null) return;

            for (int i = 0; i < tooltipGo.transform.childCount; i++)
            {
                tooltipGo.transform.GetChild(i).gameObject.SetActive(false);
            }

            RectTransform panelRect = _renderer.Render(doc, binding.Item.GetIcon(), tooltipGo.transform, isExtended);
            panelRect.SetAsFirstSibling();
            LayoutRebuilder.ForceRebuildLayoutImmediate(panelRect);
            Utils.ClampUIToScreen(panelRect);
        }
    }
}
