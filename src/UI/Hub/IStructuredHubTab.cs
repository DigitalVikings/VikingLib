#nullable enable
using System;
using System.Collections.Generic;
using VikingLib.UI.Hub.Core;

namespace VikingLib.UI.Hub
{
    /// <summary>
    /// Mutable per-tab UI interaction state passed to <see cref="IStructuredHubTab.BuildView"/>.
    /// Preserves search text, active category filter, and expanded stat disclosure rows across rebuilds.
    /// </summary>
    public sealed class HubViewContext
    {
        private readonly Action _onStateChanged;
        private bool _resetScrollOnNextBuild;

        public HubViewContext(Action onStateChanged)
        {
            _onStateChanged = onStateChanged ?? throw new ArgumentNullException(nameof(onStateChanged));
        }

        public string SearchQuery { get; set; } = string.Empty;
        public string ActiveCategory { get; set; } = "all";
        public HashSet<string> ExpandedStatIds { get; } = new(StringComparer.OrdinalIgnoreCase);

        public bool IsExpanded(string? id)
            => !string.IsNullOrEmpty(id) && ExpandedStatIds.Contains(id!);

        public void ToggleExpanded(string? id)
        {
            if (string.IsNullOrEmpty(id)) return;
            if (!ExpandedStatIds.Remove(id!))
            {
                ExpandedStatIds.Add(id!);
            }
            RequestRebuild();
        }

        public void SetSearch(string? query)
        {
            string normalized = query ?? string.Empty;
            if (string.Equals(SearchQuery, normalized, StringComparison.Ordinal)) return;
            SearchQuery = normalized;
            RequestRebuild();
        }

        public void SetCategory(string? categoryId)
        {
            string normalized = string.IsNullOrWhiteSpace(categoryId) ? "all" : categoryId!;
            if (string.Equals(ActiveCategory, normalized, StringComparison.OrdinalIgnoreCase)) return;
            ActiveCategory = normalized;
            _resetScrollOnNextBuild = true;
            RequestRebuild();
        }

        public void RequestScrollReset()
        {
            _resetScrollOnNextBuild = true;
        }

        internal bool ConsumeResetScrollRequested()
        {
            bool val = _resetScrollOnNextBuild;
            _resetScrollOnNextBuild = false;
            return val;
        }

        public void RequestRebuild()
        {
            _onStateChanged.Invoke();
        }
    }

    /// <summary>
    /// Opt-in structured UI contract for <see cref="VikingHubDialog"/> tabs.
    /// Tabs implementing this interface are rendered through <c>UnityWidgetRenderer</c>
    /// with uniform theme/font support and live <see cref="HubPortalSummary"/> landing tiles.
    /// </summary>
    public interface IStructuredHubTab : IVikingHubTab
    {
        /// <summary>
        /// Returns live summary metadata for the 2x2 Command-Deck Landing portal tile.
        /// </summary>
        HubPortalSummary GetPortalSummary();

        /// <summary>
        /// Builds the declarative <see cref="HubView"/> widget tree for the current frame/state.
        /// </summary>
        HubView BuildView(HubViewContext ctx);
    }
}
