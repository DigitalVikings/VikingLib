using UnityEngine;

namespace VikingLib.UI.Hub
{
    /// <summary>
    /// Contract for a top-level tab hosted inside <see cref="VikingHubDialog"/>.
    /// Downstream mods (e.g. VikingSkills, VikingNutrition) implement this interface
    /// and register instances via <see cref="VikingHubRegistry.RegisterTab"/>.
    /// </summary>
    public interface IVikingHubTab
    {
        /// <summary>
        /// Stable unique identifier for this tab (e.g. "skills", "nutrition", "stats").
        /// </summary>
        string Id { get; }

        /// <summary>
        /// Human-readable label shown in the top navigation bar (e.g. "Skills", "Nutrition", "Stats").
        /// </summary>
        string DisplayName { get; }

        /// <summary>
        /// Ordering in the top tab strip (lower appears further left; e.g. Skills=10, Nutrition=20, Stats=30).
        /// </summary>
        int SortOrder { get; }

        /// <summary>
        /// Optional icon displayed in the columnar Hub Landing View beneath the tab title.
        /// Returning <c>null</c> is supported and falls back to a stylized letter badge.
        /// </summary>
        Sprite? HubIcon { get; }

        /// <summary>
        /// Lazily constructs the tab's UI hierarchy inside the provided full-stretch <paramref name="container"/>.
        /// Invoked once per <see cref="VikingHubDialog"/> lifecycle (the first time this tab is viewed).
        /// </summary>
        void BuildContent(RectTransform container);

        /// <summary>
        /// Invoked whenever this tab becomes the active visible tab inside the hub.
        /// </summary>
        void OnShow();

        /// <summary>
        /// Invoked whenever the user switches away from this tab or closes the hub.
        /// </summary>
        void OnHide();

        /// <summary>
        /// Invoked when the tab should refresh its displayed live data (on show and on throttled live refresh ticks).
        /// </summary>
        void OnRefresh();

        /// <summary>
        /// Invoked when the user presses Back / Escape / Tab / JoyButtonB while this tab is active.
        /// Return <c>true</c> if the tab consumed the action (for example, closing an inner drawer or modal);
        /// return <c>false</c> to let <see cref="VikingHubDialog"/> close the hub.
        /// </summary>
        bool HandleBack();
    }
}
