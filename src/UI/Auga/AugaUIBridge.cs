using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VikingLib.Configuration;
using VikingLib.UI.Dossiers;
using VikingLib.UI.Hub;

namespace VikingLib.UI.Auga
{
    /// <summary>
    /// Runtime adapter between VikingLib and Project Auga.
    /// Injects extended combat and survival statistics into Auga's Player panel
    /// and enriches Auga's Compendium and Bestiary with VikingLib combat mechanics.
    /// Operates entirely via soft runtime detection and safe reflection without compile-time dependencies.
    /// </summary>
    [HarmonyPatch]
    public static class AugaUIBridge
    {
        public const string StatsTabId = "VikingLib_CharacterStats";

        private static int _statsTabIndex = -1;
        private static bool _dynamicPatchesApplied;

        public static void Init(Harmony harmony)
        {
            if (!ModConfig.ModEnabled.Value) return;
            if (!global::Auga.API.IsLoaded()) return;

            // Exclude VikingLib's handcrafted VikingHub UI from Auga's aggressive AutoRestyle
            try
            {
                global::Auga.API.AutoRestyle_Exclude(VikingLibPlugin.ModGuid);
            }
            catch (Exception ex)
            {
                VikingLibPlugin.Log?.LogWarning($"[Auga Bridge] AutoRestyle_Exclude failed: {ex.Message}");
            }

            if (!ModConfig.AugaIntegrationEnabled.Value) return;

            ApplyDynamicAugaPatches(harmony);
            AugaTooltipAdapter.Init();
        }

        private static void ApplyDynamicAugaPatches(Harmony harmony)
        {
            if (_dynamicPatchesApplied) return;
            _dynamicPatchesApplied = true;

            try
            {
                var compendiumType = Type.GetType("AugaUnity.AugaCompendiumController, Auga");
                if (compendiumType != null)
                {
                    var targetMethod = AccessTools.Method(compendiumType, "OnBestiaryItemClicked", new[] { typeof(int) });
                    if (targetMethod != null)
                    {
                        var postfixMethod = AccessTools.Method(typeof(AugaUIBridge), nameof(OnBestiaryItemClicked_Postfix));
                        harmony.Patch(targetMethod, postfix: new HarmonyMethod(postfixMethod));
                        VikingLibPlugin.Log?.LogInfo("[Auga Bridge] Successfully hooked AugaCompendiumController.OnBestiaryItemClicked for Bestiary enrichment.");
                    }
                }
            }
            catch (Exception ex)
            {
                VikingLibPlugin.Log?.LogWarning($"[Auga Bridge] Failed to hook Auga Bestiary: {ex.Message}");
            }

            try
            {
                var tabControllerType = AccessTools.TypeByName("AugaUnity.AugaTabController");
                if (tabControllerType != null)
                {
                    var selectTabMethod = AccessTools.Method(tabControllerType, "SelectTab", new[] { typeof(int) });
                    if (selectTabMethod != null)
                    {
                        var prefixMethod = AccessTools.Method(typeof(AugaUIBridge), nameof(OnAugaSelectTab_Prefix));
                        var hm = new HarmonyMethod(prefixMethod) { priority = Priority.Low };
                        harmony.Patch(selectTabMethod, prefix: hm);
                        VikingLibPlugin.Log?.LogInfo("[Auga Bridge] Successfully hooked AugaTabController.SelectTab for VikingHub Skills tab integration.");
                    }
                }
            }
            catch (Exception ex)
            {
                VikingLibPlugin.Log?.LogWarning($"[Auga Bridge] Failed to hook AugaTabController.SelectTab: {ex.Message}");
            }
        }

        private static bool OnAugaSelectTab_Prefix(object __instance, int index, bool __runOriginal)
        {
            if (!__runOriginal || !ModConfig.ModEnabled.Value || !VikingHubRegistry.HasTabs || Player.m_localPlayer == null)
            {
                return true;
            }

            try
            {
                var traverse = Traverse.Create(__instance);
                var tabContents = traverse.Field("TabContents").GetValue<List<GameObject>>();
                if (tabContents == null || index < 0 || index >= tabContents.Count)
                {
                    return true;
                }

                GameObject content = tabContents[index];
                bool isSkillsTab = false;

                if (content != null)
                {
                    if (content.name.IndexOf("skill", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        content.GetComponent("SkillsPanelController") != null ||
                        content.GetComponent<SkillsDialog>() != null)
                    {
                        isSkillsTab = true;
                    }
                }

                if (!isSkillsTab)
                {
                    var tabButtons = traverse.Field("TabButtons").GetValue<IList>();
                    if (tabButtons != null && index >= 0 && index < tabButtons.Count &&
                        tabButtons[index] is Component btnComp &&
                        btnComp.gameObject.name.IndexOf("skill", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        isSkillsTab = true;
                    }
                }

                if (!isSkillsTab)
                {
                    var tabTitles = traverse.Field("TabTitles").GetValue<IList>();
                    if (tabTitles != null && index >= 0 && index < tabTitles.Count &&
                        tabTitles[index] is TMP_Text tmp)
                    {
                        string titleText = tmp.text ?? string.Empty;
                        if (titleText.IndexOf("skill", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            titleText.IndexOf("$inventory_skills", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            isSkillsTab = true;
                        }
                    }
                }

                if (isSkillsTab)
                {
                    VikingHubRegistry.OpenHubFromInventory();
                    return false;
                }
            }
            catch (Exception ex)
            {
                VikingLibPlugin.Log?.LogWarning($"[Auga Bridge] Error in OnAugaSelectTab_Prefix: {ex.Message}");
            }

            return true;
        }

        [HarmonyPatch(typeof(InventoryGui), "Awake")]
        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)]
        public static void PostfixInventoryGuiAwake()
        {
            if (!ModConfig.ModEnabled.Value || !ModConfig.AugaIntegrationEnabled.Value) return;
            if (!global::Auga.API.IsLoaded()) return;

            if (ModConfig.AugaPlayerStatsTabEnabled.Value)
            {
                InitializePlayerStatsTab();
            }
        }

        public static void InitializePlayerStatsTab()
        {
            if (global::Auga.API.PlayerPanel_HasTab(StatsTabId)) return;

            try
            {
                var tabData = global::Auga.API.PlayerPanel_AddTab(
                    StatsTabId,
                    null,
                    "Stats",
                    OnStatsTabSelected
                );

                if (tabData == null || tabData.ContentGO == null)
                {
                    VikingLibPlugin.Log?.LogWarning("[Auga Bridge] PlayerPanel_AddTab returned null or empty ContentGO.");
                    return;
                }

                _statsTabIndex = tabData.Index;
                if (tabData.TabButtonGO != null)
                {
                    // Auga tab buttons display their own title ("Stats") and do not require a separate hover tooltip.
                    // Strip any UITooltip to eliminate null prefab instantiation issues on hover.
                    var tooltip = tabData.TabButtonGO.GetComponent<UITooltip>();
                    if (tooltip != null)
                    {
                        UnityEngine.Object.Destroy(tooltip);
                    }
                }
                BuildStatsView(tabData.ContentGO);
                VikingLibPlugin.Log?.LogInfo($"[Auga Bridge] Registered Character Stats tab at index {_statsTabIndex} in Auga Player panel.");
            }
            catch (Exception ex)
            {
                VikingLibPlugin.Log?.LogError($"[Auga Bridge] Failed to initialize Character Stats tab: {ex}");
            }
        }

        private static void OnStatsTabSelected(int index)
        {
            _statsTabIndex = index;
        }

        public static void SelectAugaStatsTab()
        {
            if (_statsTabIndex < 0) return;

            try
            {
                var wbType = Type.GetType("AugaUnity.WorkbenchPanelController, Auga");
                if (wbType == null) return;

                var instProp = wbType.GetField("instance", BindingFlags.Public | BindingFlags.Static);
                var wbInst = instProp?.GetValue(null);
                if (wbInst == null) return;

                var dtcField = wbType.GetField("DefaultTabController", BindingFlags.Public | BindingFlags.Instance);
                var tabCtrl = dtcField?.GetValue(wbInst);
                if (tabCtrl == null) return;

                var selectMethod = tabCtrl.GetType().GetMethod("SelectTab", new[] { typeof(int) });
                selectMethod?.Invoke(tabCtrl, new object[] { _statsTabIndex });
            }
            catch (Exception ex)
            {
                VikingLibPlugin.Log?.LogWarning($"[Auga Bridge] Failed to select Stats tab via reflection: {ex.Message}");
            }
        }

        private static void BuildStatsView(GameObject container)
        {
            // Strip any unassigned or rogue UITooltip components from container or children
            foreach (var tt in container.GetComponentsInChildren<UITooltip>(true))
            {
                if (tt != null && (tt.m_tooltipPrefab == null || !tt.m_tooltipPrefab))
                {
                    UnityEngine.Object.Destroy(tt);
                }
            }

            var containerRect = container.GetComponent<RectTransform>();
            if (containerRect == null)
            {
                containerRect = container.AddComponent<RectTransform>();
            }

            // 1. ScrollRect root
            var scrollRoot = new GameObject("ScrollArea", typeof(RectTransform), typeof(ScrollRect));
            scrollRoot.transform.SetParent(container.transform, false);

            var scrollRect = scrollRoot.GetComponent<ScrollRect>();
            var scrollRootRect = scrollRoot.GetComponent<RectTransform>();
            scrollRootRect.anchorMin = Vector2.zero;
            scrollRootRect.anchorMax = Vector2.one;
            scrollRootRect.offsetMin = Vector2.zero;
            scrollRootRect.offsetMax = Vector2.zero;

            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 35f;

            // 2. Viewport
            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewport.transform.SetParent(scrollRoot.transform, false);

            var viewportRect = viewport.GetComponent<RectTransform>();
            viewportRect.anchorMin = Vector2.zero;
            viewportRect.anchorMax = Vector2.one;
            viewportRect.offsetMin = new Vector2(0f, 0f);
            viewportRect.offsetMax = new Vector2(-18f, 0f); // Reserve space for scrollbar

            scrollRect.viewport = viewportRect;

            // 3. Content container
            var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(viewport.transform, false);

            var contentRect = content.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0f, 1f);
            contentRect.anchoredPosition = Vector2.zero;
            contentRect.sizeDelta = new Vector2(0f, 1200f);

            var layout = content.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(16, 16, 16, 24);
            layout.spacing = 10f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var fitter = content.GetComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scrollRect.content = contentRect;

            // 4. Main Stats Text
            var textGO = new GameObject("StatsText", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGO.transform.SetParent(content.transform, false);

            var statsText = textGO.GetComponent<TextMeshProUGUI>();
            var regularFont = global::Auga.API.GetRegularFontAsset();
            if (regularFont != null)
            {
                statsText.font = regularFont;
            }
            statsText.fontSize = 15f;
            statsText.richText = true;
            statsText.textWrappingMode = TextWrappingModes.Normal;
            statsText.overflowMode = TextOverflowModes.Overflow;
            statsText.color = new Color(0.92f, 0.88f, 0.85f, 1.0f); // Auga parchment cream

            // 5. Scrollbar
            var scrollbarGO = CreateScrollbar(scrollRoot.transform);
            var scrollbar = scrollbarGO.GetComponent<Scrollbar>();
            scrollRect.verticalScrollbar = scrollbar;
            scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

            // Restyle scrollbar with Auga look
            global::Auga.API.Scrollbar_Restyle(scrollbar, vertical: true);

            // 6. Attach controller
            var controller = container.AddComponent<AugaPlayerStatsPanelController>();
            controller.Setup(statsText, scrollRect);
        }

        private static GameObject CreateScrollbar(Transform parent)
        {
            var scrollbarGO = new GameObject("Scrollbar", typeof(RectTransform), typeof(Scrollbar));
            scrollbarGO.transform.SetParent(parent, false);

            var sbRect = scrollbarGO.GetComponent<RectTransform>();
            sbRect.anchorMin = new Vector2(1f, 0f);
            sbRect.anchorMax = new Vector2(1f, 1f);
            sbRect.pivot = new Vector2(1f, 1f);
            sbRect.offsetMin = new Vector2(-16f, 0f);
            sbRect.offsetMax = Vector2.zero;

            var bgImage = scrollbarGO.AddComponent<Image>();
            bgImage.color = new Color(0.1f, 0.08f, 0.07f, 0.5f);

            var slidingArea = new GameObject("SlidingArea", typeof(RectTransform));
            slidingArea.transform.SetParent(scrollbarGO.transform, false);
            var saRect = slidingArea.GetComponent<RectTransform>();
            saRect.anchorMin = Vector2.zero;
            saRect.anchorMax = Vector2.one;
            saRect.offsetMin = Vector2.zero;
            saRect.offsetMax = Vector2.zero;

            var handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handle.transform.SetParent(slidingArea.transform, false);
            var handleRect = handle.GetComponent<RectTransform>();
            handleRect.anchorMin = Vector2.zero;
            handleRect.anchorMax = Vector2.one;
            handleRect.offsetMin = Vector2.zero;
            handleRect.offsetMax = Vector2.zero;

            var handleImage = handle.GetComponent<Image>();
            handleImage.color = new Color(0.7f, 0.55f, 0.2f, 0.8f);

            var scrollbar = scrollbarGO.GetComponent<Scrollbar>();
            scrollbar.targetGraphic = handleImage;
            scrollbar.handleRect = handleRect;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;

            return scrollbarGO;
        }

        public static void OnBestiaryItemClicked_Postfix(object __instance, int index)
        {
            if (!ModConfig.ModEnabled.Value || !ModConfig.EnrichAugaBestiary.Value) return;
            if (__instance == null) return;

            try
            {
                var instanceType = __instance.GetType();
                var descField = instanceType.GetField("BestiaryDescription", BindingFlags.Public | BindingFlags.Instance);
                var descText = descField?.GetValue(__instance) as TMP_Text;
                if (descText == null) return;

                var itemsField = instanceType.GetField("_bestiaryItems", BindingFlags.NonPublic | BindingFlags.Instance);
                var items = itemsField?.GetValue(__instance) as System.Collections.IList;
                if (items == null || index < 0 || index >= items.Count) return;

                var item = items[index];
                if (item == null) return;

                var keyProp = item.GetType().GetProperty("Key");
                string? trophyKey = keyProp?.GetValue(item) as string;
                if (string.IsNullOrEmpty(trophyKey)) return;

                var cacheField = instanceType.GetField("_trophyToMonsterCache", BindingFlags.NonPublic | BindingFlags.Instance);
                var cache = cacheField?.GetValue(__instance) as System.Collections.IDictionary;
                if (cache == null || !cache.Contains(trophyKey)) return;

                var monster = cache[trophyKey] as Character;
                if (monster != null)
                {
                    string combatSummary = CreatureDossierFormatter.FormatBestiaryCombatSummary(monster);
                    if (!string.IsNullOrEmpty(combatSummary))
                    {
                        descText.text += "\n\n" + combatSummary;
                    }
                }
            }
            catch (Exception ex)
            {
                VikingLibPlugin.Log?.LogWarning($"[Auga Bridge] Error enriching Bestiary item: {ex.Message}");
            }
        }
    }
}
