#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VikingLib.Configuration;
using VikingLib.UI.Hub.Core;
using VikingLib.UI.Hub.Rendering;

namespace VikingLib.UI.Hub
{
    /// <summary>
    /// Full-screen unified Character Hub modal.
    /// Hosts a dedicated 1280x720 CanvasScaler, uniform Top Bar chrome,
    /// 2x2 Command-Deck Landing View, and both <see cref="IStructuredHubTab"/>
    /// and legacy <see cref="IVikingHubTab"/> tabs.
    /// </summary>
    public sealed class VikingHubDialog : MonoBehaviour
    {
        public const float HeaderHeight = 64f;
        private const int MaxVisibleTabs = 6;

        private sealed class HostLifecycleBridge : MonoBehaviour
        {
            public VikingHubDialog? Target;

            private void OnDestroy()
            {
                if (Target != null && Target.gameObject != null)
                {
                    Destroy(Target.gameObject);
                }
            }
        }

        public static VikingHubDialog? Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.gameObject.activeSelf;
        public static string? ActiveTabId { get; private set; }
        public static bool IsTransitioningInventory { get; internal set; }

        private static int _lastClosedFrame = -1;
        public static bool WasClosedThisFrame => _lastClosedFrame == Time.frameCount;

        private readonly UnityWidgetRenderer _renderer = new();
        private readonly Dictionary<string, RectTransform> _tabContainers = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, HubViewContext> _tabContexts = new(StringComparer.OrdinalIgnoreCase);

        private RawImage? _blurImage;
        private Texture2D? _blurTexture;
        private Image? _backdropImage;
        private Image? _topBarBg;
        private RectTransform? _topBarRoot;
        private RectTransform? _tabStripRoot;
        private RectTransform? _contentRoot;
        private RectTransform? _landingViewRoot;
        private Button? _homeButton;
        private TMP_Text? _homeButtonLabel;
        private Button? _prevPageButton;
        private Button? _nextPageButton;

        private IVikingHubTab? _activeTab;
        private int _tabPage;
        private float _lastRefreshTime;
        private bool _openedFromInventory;
        private Coroutine? _scrollRestoreCoroutine;

        public static void EnsureInitialized(Transform parentCanvas)
        {
            if (Instance != null) return;
            if (parentCanvas == null) return;

            var go = new GameObject(
                "VikingLib_VikingHubDialog",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));

            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 500;

            if (go.GetComponent<GraphicRaycaster>() == null)
            {
                go.AddComponent<GraphicRaycaster>();
            }

            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            Instance = go.AddComponent<VikingHubDialog>();
            Instance.BuildShell();
            go.SetActive(false);

            var bridge = parentCanvas.gameObject.GetComponent<HostLifecycleBridge>()
                         ?? parentCanvas.gameObject.AddComponent<HostLifecycleBridge>();
            bridge.Target = Instance;

            VikingHubRegistry.OnTabsChanged += Instance.HandleTabsChanged;
            ModConfig.OnHubAppearanceChanged += Instance.HandleAppearanceChanged;
        }

        public static void Show(string? tabId = null)
        {
            Show(tabId, openedFromInventory: false);
        }

        public static void Show(string? tabId, bool openedFromInventory)
        {
            if (!ModConfig.ModEnabled.Value) return;
            if (!VikingHubRegistry.HasTabs) return;
            if (Player.m_localPlayer == null) return;

            if (Instance == null && InventoryGui.instance != null)
            {
                EnsureInitialized(InventoryGui.instance.transform);
            }

            if (Instance == null) return;

            Instance.transform.SetAsLastSibling();
            bool wasAlreadyOpen = Instance.gameObject.activeSelf;
            if (!wasAlreadyOpen || openedFromInventory)
            {
                Instance._openedFromInventory = openedFromInventory;
            }

            if (!wasAlreadyOpen)
            {
                Instance.CaptureBlurredBackdrop();
            }

            if (!string.IsNullOrWhiteSpace(tabId) && VikingHubRegistry.HasTab(tabId!))
            {
                Instance.gameObject.SetActive(true);
                Instance.SelectTab(tabId!, playSound: false, forceNotifyShow: !wasAlreadyOpen);
                VikingHubTheme.PlaySfx("sfx_gui_button");
                return;
            }

            var tabs = VikingHubRegistry.GetTabs();
            if (tabs.Count > 1)
            {
                Instance.gameObject.SetActive(true);
                Instance.ShowLandingView(playSound: false);
                VikingHubTheme.PlaySfx("sfx_gui_button");
            }
            else if (tabs.Count == 1)
            {
                Instance.gameObject.SetActive(true);
                Instance.SelectTab(tabs[0].Id, playSound: false, forceNotifyShow: !wasAlreadyOpen);
                VikingHubTheme.PlaySfx("sfx_gui_button");
            }
        }

        public void HandleBackOrClose()
        {
            if (!gameObject.activeSelf) return;

            if (_activeTab != null)
            {
                try
                {
                    if (_activeTab.HandleBack()) return;
                }
                catch (Exception ex)
                {
                    VikingLibPlugin.Log?.LogWarning($"[VikingHub] Tab '{_activeTab.Id}' HandleBack error: {ex.Message}");
                }

                if (VikingHubRegistry.GetTabs().Count > 1)
                {
                    ShowLandingView(playSound: true);
                    return;
                }
            }

            CloseInternal(playSound: true, allowReopenInventory: true);
        }

        public static void ForceClose(bool playSound = false)
        {
            ForceClose(playSound, reopenInventory: false);
        }

        public static void ForceClose(bool playSound, bool reopenInventory)
        {
            if (Instance != null && Instance.gameObject.activeSelf)
            {
                Instance.CloseInternal(playSound, allowReopenInventory: reopenInventory);
            }
        }

        public void ShowLandingView(bool playSound = true)
        {
            if (_activeTab != null)
            {
                try
                {
                    _activeTab.OnHide();
                }
                catch (Exception ex)
                {
                    VikingLibPlugin.Log?.LogWarning($"[VikingHub] Tab '{_activeTab.Id}' OnHide error: {ex.Message}");
                }

                if (_tabContainers.TryGetValue(_activeTab.Id, out RectTransform? prevRect) && prevRect != null)
                {
                    prevRect.gameObject.SetActive(false);
                }

                _activeTab = null;
            }

            ActiveTabId = null;

            if (_landingViewRoot != null)
            {
                _landingViewRoot.gameObject.SetActive(true);
                RenderLandingView();
            }

            RebuildTabStrip();
            VikingHubRegistry.NotifyActiveTabChanged(null);

            if (playSound)
            {
                VikingHubTheme.PlaySfx("sfx_gui_button");
            }
        }

        public void SelectTab(string tabId, bool playSound = true, bool forceNotifyShow = false)
        {
            IVikingHubTab? nextTab = VikingHubRegistry.GetTab(tabId);
            if (nextTab == null || _contentRoot == null) return;

            if (_landingViewRoot != null)
            {
                _landingViewRoot.gameObject.SetActive(false);
            }

            bool sameTab = _activeTab != null &&
                           string.Equals(_activeTab.Id, nextTab.Id, StringComparison.OrdinalIgnoreCase);

            if (sameTab && !forceNotifyShow)
            {
                RebuildTabStrip();
                RefreshCurrentTab();
                return;
            }

            if (_activeTab != null && !sameTab)
            {
                try
                {
                    _activeTab.OnHide();
                }
                catch (Exception ex)
                {
                    VikingLibPlugin.Log?.LogWarning($"[VikingHub] Tab '{_activeTab.Id}' OnHide error: {ex.Message}");
                }

                if (_tabContainers.TryGetValue(_activeTab.Id, out RectTransform? prevRect) && prevRect != null)
                {
                    prevRect.gameObject.SetActive(false);
                }
            }

            if (!_tabContainers.TryGetValue(nextTab.Id, out RectTransform? nextRect) || nextRect == null)
            {
                var tabGo = new GameObject($"TabContent_{nextTab.Id}", typeof(RectTransform));
                tabGo.transform.SetParent(_contentRoot, false);
                nextRect = tabGo.GetComponent<RectTransform>();
                nextRect.anchorMin = Vector2.zero;
                nextRect.anchorMax = Vector2.one;
                nextRect.offsetMin = Vector2.zero;
                nextRect.offsetMax = Vector2.zero;
                _tabContainers[nextTab.Id] = nextRect;

                if (nextTab is not IStructuredHubTab)
                {
                    try
                    {
                        nextTab.BuildContent(nextRect);
                    }
                    catch (Exception ex)
                    {
                        VikingLibPlugin.Log?.LogError($"[VikingHub] Failed to build content for tab '{nextTab.Id}': {ex}");
                    }
                }
            }

            nextRect.gameObject.SetActive(true);
            _activeTab = nextTab;
            ActiveTabId = nextTab.Id;
            _lastRefreshTime = Time.unscaledTime;

            EnsureTabVisibleInPagination(nextTab.Id);
            RebuildTabStrip();

            try
            {
                if (!sameTab && _tabContexts.TryGetValue(nextTab.Id, out HubViewContext? nextCtx))
                {
                    nextCtx.RequestScrollReset();
                }

                nextTab.OnShow();
                RenderOrRefreshActiveTab();
            }
            catch (Exception ex)
            {
                VikingLibPlugin.Log?.LogWarning($"[VikingHub] Tab '{nextTab.Id}' OnShow/OnRefresh error: {ex.Message}");
            }

            VikingHubRegistry.NotifyActiveTabChanged(ActiveTabId);

            if (playSound)
            {
                VikingHubTheme.PlaySfx("sfx_gui_button");
            }
        }

        public void RefreshCurrentTab()
        {
            if (!gameObject.activeSelf || _activeTab == null) return;
            _lastRefreshTime = Time.unscaledTime;

            try
            {
                RenderOrRefreshActiveTab();
            }
            catch (Exception ex)
            {
                VikingLibPlugin.Log?.LogWarning($"[VikingHub] Tab '{_activeTab.Id}' OnRefresh error: {ex.Message}");
            }
        }

        private void RenderOrRefreshActiveTab()
        {
            if (_activeTab == null) return;

            _activeTab.OnRefresh();

            if (_activeTab is IStructuredHubTab structured &&
                _tabContainers.TryGetValue(_activeTab.Id, out RectTransform? container) &&
                container != null)
            {
                HubViewContext ctx = GetOrCreateContext(_activeTab.Id);
                HubView view = structured.BuildView(ctx);
                _renderer.Render(view, container, ctx);

                var postRenderScrolls = container.GetComponentsInChildren<ScrollRect>(true);
                if (postRenderScrolls.Length > 0)
                {
                    var snapshot = new Dictionary<string, float>(postRenderScrolls.Length, StringComparer.Ordinal);
                    for (int i = 0; i < postRenderScrolls.Length; i++)
                    {
                        ScrollRect sr = postRenderScrolls[i];
                        if (sr != null && sr.content != null)
                        {
                            snapshot[sr.gameObject.name] = sr.content.anchoredPosition.y;
                        }
                    }

                    if (_scrollRestoreCoroutine != null)
                    {
                        StopCoroutine(_scrollRestoreCoroutine);
                        _scrollRestoreCoroutine = null;
                    }

                    if (gameObject.activeInHierarchy)
                    {
                        _scrollRestoreCoroutine = StartCoroutine(RestoreScrollNextFrame(container, snapshot));
                    }
                }
            }
        }

        private IEnumerator RestoreScrollNextFrame(RectTransform container, Dictionary<string, float> snapshot)
        {
            yield return null;
            _scrollRestoreCoroutine = null;
            if (container == null || !container.gameObject.activeInHierarchy) yield break;

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(container);
            Canvas.ForceUpdateCanvases();
            UnityWidgetRenderer.ApplyScrollPositions(container, snapshot, clampToBounds: true);
            UnityWidgetRenderer.RefreshScrollFades(container);
        }

        private HubViewContext GetOrCreateContext(string tabId)
        {
            if (!_tabContexts.TryGetValue(tabId, out HubViewContext? ctx))
            {
                ctx = new HubViewContext(() =>
                {
                    if (_activeTab != null &&
                        string.Equals(_activeTab.Id, tabId, StringComparison.OrdinalIgnoreCase))
                    {
                        RenderOrRefreshActiveTab();
                    }
                });
                _tabContexts[tabId] = ctx;
            }
            return ctx;
        }

        private void CloseInternal(bool playSound, bool allowReopenInventory = true)
        {
            bool shouldReopenInventory = allowReopenInventory && _openedFromInventory;
            _openedFromInventory = false;

            if (_activeTab != null)
            {
                try
                {
                    _activeTab.OnHide();
                }
                catch (Exception ex)
                {
                    VikingLibPlugin.Log?.LogWarning($"[VikingHub] Tab '{_activeTab.Id}' OnHide error: {ex.Message}");
                }

                if (_tabContainers.TryGetValue(_activeTab.Id, out RectTransform? prevRect) && prevRect != null)
                {
                    prevRect.gameObject.SetActive(false);
                }

                _activeTab = null;
            }

            ActiveTabId = null;
            gameObject.SetActive(false);
            ReleaseBlurTexture();
            _lastClosedFrame = Time.frameCount;

            if (playSound)
            {
                VikingHubTheme.PlaySfx("sfx_gui_button");
            }

            if (shouldReopenInventory &&
                InventoryGui.instance != null &&
                Player.m_localPlayer != null &&
                !Player.m_localPlayer.IsDead() &&
                !Player.m_localPlayer.InCutscene() &&
                !Player.m_localPlayer.IsTeleporting())
            {
                InventoryGui.instance.Show(null);
            }
        }

        private void Update()
        {
            if (!gameObject.activeSelf || _activeTab == null) return;

            float interval = ModConfig.GlossaryRefreshInterval.Value;
            if (interval < 0.25f) interval = 1.0f;

            if (Time.unscaledTime - _lastRefreshTime >= interval)
            {
                RefreshCurrentTab();
            }
        }

        private void OnDestroy()
        {
            VikingHubRegistry.OnTabsChanged -= HandleTabsChanged;
            ModConfig.OnHubAppearanceChanged -= HandleAppearanceChanged;

            if (_activeTab != null && gameObject.activeSelf)
            {
                try { _activeTab.OnHide(); } catch { }
            }

            _tabContainers.Clear();
            _tabContexts.Clear();
            _activeTab = null;
            ActiveTabId = null;

            if (Instance == this)
            {
                Instance = null;
            }

            HubSpriteAtlas.DisposeAll();
            ReleaseBlurTexture();
            VikingHubTheme.ResetCachedFont();
        }

        private void BuildShell()
        {
            HubSpriteAtlas.EnsureInitialized();
            IHubTheme theme = UnityWidgetRenderer.ResolveActiveTheme();

            // 1a. Optional downsampled blurred world backdrop
            var blurObj = new GameObject("BackdropBlur", typeof(RectTransform), typeof(RawImage));
            blurObj.transform.SetParent(transform, false);
            var blurRt = blurObj.GetComponent<RectTransform>();
            blurRt.anchorMin = Vector2.zero;
            blurRt.anchorMax = Vector2.one;
            blurRt.offsetMin = Vector2.zero;
            blurRt.offsetMax = Vector2.zero;
            _blurImage = blurObj.GetComponent<RawImage>();
            _blurImage.color = Color.white;
            _blurImage.raycastTarget = false;
            blurObj.SetActive(false);

            // 1b. Dark scrim over blurred backdrop (blocks clicks from passing through)
            var scrimObj = new GameObject("BackdropScrim", typeof(RectTransform), typeof(Image));
            scrimObj.transform.SetParent(transform, false);
            var scrimRt = scrimObj.GetComponent<RectTransform>();
            scrimRt.anchorMin = Vector2.zero;
            scrimRt.anchorMax = Vector2.one;
            scrimRt.offsetMin = Vector2.zero;
            scrimRt.offsetMax = Vector2.zero;
            _backdropImage = scrimObj.GetComponent<Image>();
            _backdropImage.sprite = HubSpriteAtlas.WhitePixel;
            _backdropImage.color = UnityWidgetRenderer.ToUnityColor(theme.OuterBg.WithAlpha(204));
            _backdropImage.raycastTarget = true;

            // 2. Opaque Framed Top Bar Chrome
            var headerObj = new GameObject("HubTopBar", typeof(RectTransform), typeof(Image));
            headerObj.transform.SetParent(transform, false);
            _topBarRoot = headerObj.GetComponent<RectTransform>();
            _topBarRoot.anchorMin = new Vector2(0f, 1f);
            _topBarRoot.anchorMax = new Vector2(1f, 1f);
            _topBarRoot.pivot = new Vector2(0.5f, 1f);
            _topBarRoot.anchoredPosition = Vector2.zero;
            _topBarRoot.sizeDelta = new Vector2(0f, HeaderHeight);
            _topBarBg = headerObj.GetComponent<Image>();
            ApplyChromeSprite(_topBarBg, theme, HubSpriteAtlas.CardBg ?? HubSpriteAtlas.PanelOuter, theme.PanelBg);
            _topBarBg.raycastTarget = true;

            BuildTopBarContents();

            // 3. Content area below Top Bar
            var contentObj = new GameObject("HubContentRoot", typeof(RectTransform));
            contentObj.transform.SetParent(transform, false);
            _contentRoot = contentObj.GetComponent<RectTransform>();
            _contentRoot.anchorMin = Vector2.zero;
            _contentRoot.anchorMax = Vector2.one;
            _contentRoot.offsetMin = Vector2.zero;
            _contentRoot.offsetMax = new Vector2(0f, -HeaderHeight);

            // 4. Landing View root
            var landingObj = new GameObject("HubLandingView", typeof(RectTransform));
            landingObj.transform.SetParent(_contentRoot, false);
            _landingViewRoot = landingObj.GetComponent<RectTransform>();
            _landingViewRoot.anchorMin = Vector2.zero;
            _landingViewRoot.anchorMax = Vector2.one;
            _landingViewRoot.offsetMin = Vector2.zero;
            _landingViewRoot.offsetMax = Vector2.zero;

            RebuildTabStrip();
            RenderLandingView();
        }

        private void BuildTopBarContents()
        {
            if (_topBarRoot == null) return;
            UnityWidgetRenderer.ClearChildrenImmediate(_topBarRoot);

            IHubTheme theme = UnityWidgetRenderer.ResolveActiveTheme();
            TMP_FontAsset? font = UnityWidgetRenderer.ResolveActiveFont();

            var barHlg = _topBarRoot.gameObject.GetComponent<HorizontalLayoutGroup>()
                         ?? _topBarRoot.gameObject.AddComponent<HorizontalLayoutGroup>();
            barHlg.padding = new RectOffset(24, 24, 10, 8);
            barHlg.spacing = 12f;
            barHlg.childAlignment = TextAnchor.MiddleCenter;
            barHlg.childControlWidth = true;
            barHlg.childControlHeight = true;
            barHlg.childForceExpandWidth = false;
            barHlg.childForceExpandHeight = true;

            // Far-left: Clickable VikingHub Home button
            var homeGo = new GameObject("HomeButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            homeGo.transform.SetParent(_topBarRoot, false);
            var homeLe = homeGo.GetComponent<LayoutElement>();
            homeLe.minWidth = 156f;
            homeLe.preferredWidth = 156f;

            var homeImg = homeGo.GetComponent<Image>();
            ApplyChromeSprite(homeImg, theme, HubSpriteAtlas.ButtonBg, theme.ButtonBg);
            _homeButton = homeGo.GetComponent<Button>();
            _homeButton.targetGraphic = homeImg;
            _homeButton.onClick.AddListener(() => ShowLandingView(playSound: true));

            var homeTxtGo = new GameObject("Label", typeof(RectTransform));
            homeTxtGo.SetActive(false);
            homeTxtGo.transform.SetParent(homeGo.transform, false);
            var homeTxtRt = homeTxtGo.GetComponent<RectTransform>();
            homeTxtRt.anchorMin = Vector2.zero;
            homeTxtRt.anchorMax = Vector2.one;
            homeTxtRt.offsetMin = Vector2.zero;
            homeTxtRt.offsetMax = Vector2.zero;

            _homeButtonLabel = homeTxtGo.AddComponent<TextMeshProUGUI>();
            if (font != null) _homeButtonLabel.font = font;
            _homeButtonLabel.text = "<b>VIKING HUB</b>";
            _homeButtonLabel.fontSize = 15f;
            _homeButtonLabel.color = UnityWidgetRenderer.ToUnityColor(theme.Accent);
            _homeButtonLabel.alignment = TextAlignmentOptions.Center;
            _homeButtonLabel.raycastTarget = false;
            homeTxtGo.SetActive(true);

            // Center: < [Tab Strip] >
            var centerWrap = new GameObject("CenterNav", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            centerWrap.transform.SetParent(_topBarRoot, false);
            var centerLe = centerWrap.GetComponent<LayoutElement>();
            centerLe.flexibleWidth = 1f;

            var centerHlg = centerWrap.GetComponent<HorizontalLayoutGroup>();
            centerHlg.spacing = 8f;
            centerHlg.childAlignment = TextAnchor.MiddleCenter;
            centerHlg.childControlWidth = true;
            centerHlg.childControlHeight = true;
            centerHlg.childForceExpandWidth = false;
            centerHlg.childForceExpandHeight = true;

            _prevPageButton = CreateIconNavButton(centerWrap.transform, "PrevPage", HubSpriteAtlas.ArrowLeft, theme, () =>
            {
                if (_tabPage > 0)
                {
                    _tabPage--;
                    RebuildTabStrip();
                    VikingHubTheme.PlaySfx("sfx_gui_button");
                }
            });

            var stripGo = new GameObject("TabStrip", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            stripGo.transform.SetParent(centerWrap.transform, false);
            _tabStripRoot = stripGo.GetComponent<RectTransform>();
            var stripHlg = stripGo.GetComponent<HorizontalLayoutGroup>();
            stripHlg.spacing = 8f;
            stripHlg.childAlignment = TextAnchor.MiddleCenter;
            stripHlg.childControlWidth = true;
            stripHlg.childControlHeight = true;
            stripHlg.childForceExpandWidth = false;
            stripHlg.childForceExpandHeight = true;

            _nextPageButton = CreateIconNavButton(centerWrap.transform, "NextPage", HubSpriteAtlas.ArrowRight, theme, () =>
            {
                int maxPage = Mathf.Max(0, (VikingHubRegistry.GetTabs().Count - 1) / MaxVisibleTabs);
                if (_tabPage < maxPage)
                {
                    _tabPage++;
                    RebuildTabStrip();
                    VikingHubTheme.PlaySfx("sfx_gui_button");
                }
            });

            // Far-right: Close (X) button
            CreateIconNavButton(_topBarRoot, "CloseButton", HubSpriteAtlas.CloseX, theme, () => CloseInternal(playSound: true, allowReopenInventory: true), width: 44f);
        }

        private static Button CreateIconNavButton(
            Transform parent,
            string name,
            Sprite iconSprite,
            IHubTheme theme,
            Action onClick,
            float width = 36f)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var le = go.GetComponent<LayoutElement>();
            le.minWidth = width;
            le.preferredWidth = width;

            var bg = go.GetComponent<Image>();
            ApplyChromeSprite(bg, theme, HubSpriteAtlas.ButtonBg, theme.ButtonBg);

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() => onClick());

            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(go.transform, false);
            var iconRt = iconGo.GetComponent<RectTransform>();
            iconRt.anchorMin = new Vector2(0.5f, 0.5f);
            iconRt.anchorMax = new Vector2(0.5f, 0.5f);
            iconRt.sizeDelta = new Vector2(18f, 18f);

            var iconImg = iconGo.GetComponent<Image>();
            iconImg.sprite = iconSprite;
            iconImg.color = UnityWidgetRenderer.ToUnityColor(theme.TextPrimary);
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            return btn;
        }

        private void RebuildTabStrip()
        {
            if (_tabStripRoot == null) return;
            UnityWidgetRenderer.ClearChildrenImmediate(_tabStripRoot);

            IHubTheme theme = UnityWidgetRenderer.ResolveActiveTheme();
            TMP_FontAsset? font = UnityWidgetRenderer.ResolveActiveFont();
            var tabs = VikingHubRegistry.GetTabs();

            int totalPages = Mathf.Max(1, (tabs.Count + MaxVisibleTabs - 1) / MaxVisibleTabs);
            _tabPage = Mathf.Clamp(_tabPage, 0, totalPages - 1);

            bool showPaging = tabs.Count > MaxVisibleTabs;
            if (_prevPageButton != null)
            {
                _prevPageButton.gameObject.SetActive(showPaging);
                _prevPageButton.interactable = _tabPage > 0;
            }
            if (_nextPageButton != null)
            {
                _nextPageButton.gameObject.SetActive(showPaging);
                _nextPageButton.interactable = _tabPage < totalPages - 1;
            }

            int start = _tabPage * MaxVisibleTabs;
            int end = Mathf.Min(tabs.Count, start + MaxVisibleTabs);

            for (int i = start; i < end; i++)
            {
                IVikingHubTab tab = tabs[i];
                bool isActive = _activeTab != null && string.Equals(tab.Id, _activeTab.Id, StringComparison.OrdinalIgnoreCase);

                string label = string.IsNullOrWhiteSpace(tab.DisplayName)
                    ? tab.Id.ToUpperInvariant()
                    : tab.DisplayName.ToUpperInvariant();

                var btnGo = new GameObject($"TabBtn_{tab.Id}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
                btnGo.transform.SetParent(_tabStripRoot, false);

                var bg = btnGo.GetComponent<Image>();
                ApplyChromeSprite(bg, theme, isActive ? HubSpriteAtlas.TabActive : HubSpriteAtlas.TabInactive,
                    isActive ? theme.SelectedCardBg : theme.ButtonBg);

                var btn = btnGo.GetComponent<Button>();
                btn.targetGraphic = bg;
                string capturedId = tab.Id;
                btn.onClick.AddListener(() => SelectTab(capturedId, playSound: true));

                var hlg = btnGo.GetComponent<HorizontalLayoutGroup>();
                hlg.padding = new RectOffset(16, 16, 4, 4);
                hlg.spacing = 6f;
                hlg.childAlignment = TextAnchor.MiddleCenter;
                hlg.childControlWidth = true;
                hlg.childControlHeight = true;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;

                var lblGo = new GameObject("Label", typeof(RectTransform));
                lblGo.SetActive(false);
                lblGo.transform.SetParent(btnGo.transform, false);
                var tmp = lblGo.AddComponent<TextMeshProUGUI>();
                if (font != null) tmp.font = font;
                tmp.text = isActive ? $"<b>{label}</b>" : label;
                tmp.fontSize = 14f;
                tmp.color = UnityWidgetRenderer.ToUnityColor(isActive ? theme.Accent : theme.TextMuted);
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                tmp.raycastTarget = false;
                lblGo.SetActive(true);

                float tabWidth = Mathf.Max(118f, label.Length * 9.5f + 38f);

                var le = btnGo.GetComponent<LayoutElement>();
                le.minWidth = tabWidth;
                le.preferredWidth = tabWidth;
            }
        }

        private void EnsureTabVisibleInPagination(string tabId)
        {
            var tabs = VikingHubRegistry.GetTabs();
            for (int i = 0; i < tabs.Count; i++)
            {
                if (string.Equals(tabs[i].Id, tabId, StringComparison.OrdinalIgnoreCase))
                {
                    _tabPage = i / MaxVisibleTabs;
                    return;
                }
            }
        }

        private void RenderLandingView()
        {
            if (_landingViewRoot == null) return;

            var tabs = VikingHubRegistry.GetTabs();
            var scroll = new ScrollColumnNode
            {
                Id = "LandingScroll",
                ItemGap = 12f
            };
            var grid = new BentoGridNode
            {
                Id = "LandingPortalGrid",
                Columns = 3,
                MaxWidth = 1120f,
                CellMinHeight = 168f,
                CellMaxHeight = 168f,
                CenterHorizontally = true,
                CenterVertically = false
            };

            for (int i = 0; i < tabs.Count; i++)
            {
                IVikingHubTab tab = tabs[i];
                string iconKey = $"tab_{tab.Id}";
                if (tab.HubIcon != null)
                {
                    HubSpriteAtlas.RegisterExternalSprite(iconKey, tab.HubIcon);
                }
                else
                {
                    iconKey = $"hub_{tab.Id}";
                }

                HubPortalSummary? summary = null;
                if (tab is IStructuredHubTab structured)
                {
                    try { summary = structured.GetPortalSummary(); } catch { }
                }

                string title = string.IsNullOrWhiteSpace(tab.DisplayName) ? tab.Id : tab.DisplayName;
                string desc = summary != null && !string.IsNullOrWhiteSpace(summary.StatusLine)
                    ? summary.StatusLine
                    : $"Open {title}";

                grid.Items.Add(new PortalTileNode
                {
                    Id = tab.Id,
                    IconKey = iconKey,
                    Title = title,
                    Description = desc,
                    AlertBadge = summary?.AlertBadge
                });
            }

            scroll.Children.Add(grid);

            var view = new HubView
            {
                ViewTitle = "VikingHub Landing",
                Root = scroll
            };

            _renderer.Render(view, _landingViewRoot, ctx: null, onPortalClicked: tabId => SelectTab(tabId, playSound: true));
        }

        private void HandleTabsChanged()
        {
            var staleIds = new List<string>();
            foreach (var kvp in _tabContainers)
            {
                if (!VikingHubRegistry.HasTab(kvp.Key))
                {
                    staleIds.Add(kvp.Key);
                }
            }

            for (int i = 0; i < staleIds.Count; i++)
            {
                string id = staleIds[i];
                if (_tabContainers.TryGetValue(id, out RectTransform? rt) && rt != null)
                {
                    Destroy(rt.gameObject);
                }
                _tabContainers.Remove(id);
                _tabContexts.Remove(id);
            }

            RebuildTabStrip();
            if (_activeTab == null)
            {
                RenderLandingView();
            }
            else if (!VikingHubRegistry.HasTab(_activeTab.Id))
            {
                _activeTab = null;
                ActiveTabId = null;
                var remaining = VikingHubRegistry.GetTabs();
                if (remaining.Count > 1) ShowLandingView(playSound: false);
                else if (remaining.Count == 1) SelectTab(remaining[0].Id, playSound: false);
                else CloseInternal(playSound: false, allowReopenInventory: false);
            }
        }

        private void HandleAppearanceChanged()
        {
            IHubTheme theme = UnityWidgetRenderer.ResolveActiveTheme();
            if (_backdropImage != null)
            {
                _backdropImage.color = UnityWidgetRenderer.ToUnityColor(theme.OuterBg.WithAlpha(204));
            }
            if (_topBarBg != null)
            {
                ApplyChromeSprite(_topBarBg, theme, HubSpriteAtlas.CardBg ?? HubSpriteAtlas.PanelOuter, theme.PanelBg);
            }

            BuildTopBarContents();
            RebuildTabStrip();

            if (!gameObject.activeSelf) return;

            if (_activeTab == null)
            {
                RenderLandingView();
            }
            else if (_activeTab is IStructuredHubTab)
            {
                RenderOrRefreshActiveTab();
            }
        }

        private static void ApplyChromeSprite(Image img, IHubTheme theme, Sprite? nineSlice, HubColor flatColor)
        {
            if (theme.UseNineSliceSprites && nineSlice != null)
            {
                img.sprite = nineSlice;
                img.type = Image.Type.Sliced;
                img.color = Color.white;
            }
            else
            {
                img.sprite = HubSpriteAtlas.WhitePixel;
                img.type = Image.Type.Simple;
                img.color = UnityWidgetRenderer.ToUnityColor(flatColor);
            }
        }

        private void CaptureBlurredBackdrop()
        {
            ReleaseBlurTexture();

            if (_blurImage == null || ModConfig.EnableBackdropBlur == null || !ModConfig.EnableBackdropBlur.Value)
            {
                return;
            }

            Camera? cam = Camera.main;
            if (cam == null) return;

            int w = Mathf.Max(64, Screen.width / 8);
            int h = Mathf.Max(36, Screen.height / 8);

            RenderTexture? rt = null;
            RenderTexture? prevActive = RenderTexture.active;
            RenderTexture? prevTarget = cam.targetTexture;
            Rect prevRect = cam.rect;
            try
            {
                rt = RenderTexture.GetTemporary(w, h, 16, RenderTextureFormat.ARGB32);
                cam.rect = new Rect(0f, 0f, 1f, 1f);
                cam.targetTexture = rt;
                cam.Render();
                cam.targetTexture = prevTarget;
                cam.rect = prevRect;

                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                tex.ReadPixels(new Rect(0f, 0f, w, h), 0, 0, recalculateMipMaps: false);

                Color32[] pixels = tex.GetPixels32();
                Color32[] scratch = new Color32[pixels.Length];
                ApplySeparableBoxBlur(pixels, scratch, w, h, radius: 2);
                ApplySeparableBoxBlur(pixels, scratch, w, h, radius: 2);
                tex.SetPixels32(pixels);
                tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);

                _blurTexture = tex;
                _blurImage.texture = tex;
                _blurImage.uvRect = new Rect(0f, 0f, 1f, 1f);
                _blurImage.color = Color.white;
                _blurImage.gameObject.SetActive(true);
            }
            catch (Exception ex)
            {
                VikingLibPlugin.Log?.LogWarning($"[VikingHub] Backdrop blur capture failed: {ex.Message}");
                ReleaseBlurTexture();
            }
            finally
            {
                cam.targetTexture = prevTarget;
                cam.rect = prevRect;
                RenderTexture.active = prevActive;
                if (rt != null)
                {
                    RenderTexture.ReleaseTemporary(rt);
                }
            }
        }

        private void ReleaseBlurTexture()
        {
            if (_blurImage != null)
            {
                _blurImage.texture = null;
                _blurImage.gameObject.SetActive(false);
            }

            if (_blurTexture != null)
            {
                Destroy(_blurTexture);
                _blurTexture = null;
            }
        }

        private static void ApplySeparableBoxBlur(Color32[] pixels, Color32[] scratch, int width, int height, int radius)
        {
            int window = radius * 2 + 1;

            // Horizontal pass -> scratch
            for (int y = 0; y < height; y++)
            {
                int rowOffset = y * width;
                for (int x = 0; x < width; x++)
                {
                    int r = 0, g = 0, b = 0;
                    for (int dx = -radius; dx <= radius; dx++)
                    {
                        int sx = Mathf.Clamp(x + dx, 0, width - 1);
                        Color32 c = pixels[rowOffset + sx];
                        r += c.r;
                        g += c.g;
                        b += c.b;
                    }
                    scratch[rowOffset + x] = new Color32((byte)(r / window), (byte)(g / window), (byte)(b / window), 255);
                }
            }

            // Vertical pass -> pixels
            for (int y = 0; y < height; y++)
            {
                int rowOffset = y * width;
                for (int x = 0; x < width; x++)
                {
                    int r = 0, g = 0, b = 0;
                    for (int dy = -radius; dy <= radius; dy++)
                    {
                        int sy = Mathf.Clamp(y + dy, 0, height - 1);
                        Color32 c = scratch[sy * width + x];
                        r += c.r;
                        g += c.g;
                        b += c.b;
                    }
                    pixels[rowOffset + x] = new Color32((byte)(r / window), (byte)(g / window), (byte)(b / window), 255);
                }
            }
        }
    }
}
