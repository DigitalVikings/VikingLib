using System;
using System.Collections.Generic;

namespace VikingLib.UI.Hub
{
    /// <summary>
    /// Central registry and controller facade for the unified <see cref="VikingHubDialog"/> character sheet.
    /// Downstream mods register <see cref="IVikingHubTab"/> tabs here; <see cref="VikingLib"/> hosts
    /// the shared dark-timber modal shell, tab switcher, and keyboard/gamepad navigation.
    /// </summary>
    public static class VikingHubRegistry
    {
        private static readonly List<IVikingHubTab> _tabs = new();
        private static readonly Dictionary<string, IVikingHubTab> _tabsById = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Fired whenever tabs are registered or unregistered.
        /// </summary>
        public static event Action? OnTabsChanged;

        /// <summary>
        /// Fired whenever the active tab changes inside <see cref="VikingHubDialog"/>.
        /// </summary>
        public static event Action<string?>? OnActiveTabChanged;

        /// <summary>
        /// True when at least one tab is registered in the hub.
        /// </summary>
        public static bool HasTabs => _tabs.Count > 0;

        /// <summary>
        /// True while the <see cref="VikingHubDialog"/> modal is currently open and visible.
        /// </summary>
        public static bool IsOpen => VikingHubDialog.IsOpen;

        /// <summary>
        /// The identifier of the currently active tab, or <c>null</c> if none is selected.
        /// </summary>
        public static string? ActiveTabId => VikingHubDialog.ActiveTabId;

        /// <summary>
        /// Registers (or replaces by <see cref="IVikingHubTab.Id"/>) a tab in the unified hub.
        /// Tabs are sorted ascending by <see cref="IVikingHubTab.SortOrder"/> then <see cref="IVikingHubTab.Id"/>.
        /// </summary>
        public static void RegisterTab(IVikingHubTab tab)
        {
            if (tab == null || string.IsNullOrWhiteSpace(tab.Id)) return;

            if (_tabsById.TryGetValue(tab.Id, out var existing))
            {
                _tabs.Remove(existing);
            }

            _tabsById[tab.Id] = tab;
            _tabs.Add(tab);
            _tabs.Sort((a, b) =>
            {
                int cmp = a.SortOrder.CompareTo(b.SortOrder);
                return cmp != 0 ? cmp : string.Compare(a.Id, b.Id, StringComparison.OrdinalIgnoreCase);
            });

            OnTabsChanged?.Invoke();
        }

        /// <summary>
        /// Unregisters the tab with the specified <paramref name="id"/>.
        /// </summary>
        public static bool UnregisterTab(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;

            if (_tabsById.TryGetValue(id, out var existing))
            {
                _tabsById.Remove(id);
                _tabs.Remove(existing);
                OnTabsChanged?.Invoke();
                return true;
            }

            return false;
        }

        /// <summary>
        /// Returns true if a tab with <paramref name="id"/> is currently registered.
        /// </summary>
        public static bool HasTab(string id)
        {
            return !string.IsNullOrWhiteSpace(id) && _tabsById.ContainsKey(id);
        }

        /// <summary>
        /// Looks up a registered tab by <paramref name="id"/>.
        /// </summary>
        public static IVikingHubTab? GetTab(string? id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            return _tabsById.TryGetValue(id!, out var tab) ? tab : null;
        }

        /// <summary>
        /// Returns a read-only view of all registered tabs sorted by <see cref="IVikingHubTab.SortOrder"/>.
        /// </summary>
        public static IReadOnlyList<IVikingHubTab> GetTabs()
        {
            return _tabs;
        }

        /// <summary>
        /// Opens the unified character hub. If <paramref name="tabId"/> is provided and registered,
        /// opens directly to that tab; otherwise opens the columnar Hub Landing View when more than
        /// one tab is registered (or directly to the sole tab if only one is registered).
        /// </summary>
        public static void OpenHub(string? tabId = null)
        {
            VikingHubDialog.Show(tabId);
        }

        /// <summary>
        /// Opens the unified character hub via a modal swap from <see cref="InventoryGui"/>.
        /// Hides <see cref="InventoryGui"/> cleanly without closing the hub, and reopens
        /// <see cref="InventoryGui"/> when the user backs out via Esc or the Close button.
        /// </summary>
        public static void OpenHubFromInventory(string? tabId = null)
        {
            if (!Configuration.ModConfig.ModEnabled.Value || !HasTabs || Player.m_localPlayer == null) return;

            VikingHubDialog.IsTransitioningInventory = true;
            try
            {
                InventoryGui.instance?.Hide();
            }
            finally
            {
                VikingHubDialog.IsTransitioningInventory = false;
            }

            VikingHubDialog.Show(tabId, openedFromInventory: true);
        }

        /// <summary>
        /// Closes the unified character hub immediately.
        /// </summary>
        public static void CloseHub()
        {
            VikingHubDialog.ForceClose();
        }

        /// <summary>
        /// Switches the currently visible hub tab to <paramref name="tabId"/> if the hub is open.
        /// </summary>
        public static void SwitchTab(string tabId)
        {
            if (VikingHubDialog.Instance != null && VikingHubDialog.IsOpen)
            {
                VikingHubDialog.Instance.SelectTab(tabId, playSound: true);
            }
            else
            {
                OpenHub(tabId);
            }
        }

        /// <summary>
        /// Triggers <see cref="IVikingHubTab.OnRefresh"/> on the currently active tab if the hub is open.
        /// </summary>
        public static void RefreshActiveTab()
        {
            VikingHubDialog.Instance?.RefreshCurrentTab();
        }

        internal static void NotifyActiveTabChanged(string? activeTabId)
        {
            OnActiveTabChanged?.Invoke(activeTabId);
        }
    }
}
