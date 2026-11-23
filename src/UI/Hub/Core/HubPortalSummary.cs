#nullable enable
using System;
using System.Collections.Generic;

namespace VikingLib.UI.Hub.Core
{
    /// <summary>
    /// Compact status indicator pip displayed inside a hub portal tile.
    /// </summary>
    public sealed class HubPortalPip
    {
        public HubPortalPip(string label, bool isFilled = true, string? toneKey = null)
        {
            Label = label ?? string.Empty;
            IsFilled = isFilled;
            ToneKey = toneKey;
        }

        public string Label { get; set; }
        public bool IsFilled { get; set; }
        public string? ToneKey { get; set; }
    }

    /// <summary>
    /// Summary metadata exposed by a hub tab for the Command-Deck Landing portal tile.
    /// </summary>
    public sealed class HubPortalSummary
    {
        public HubPortalSummary(
            string statusLine,
            string? alertBadge = null,
            string? subtitle = null,
            IReadOnlyList<HubPortalPip>? pips = null)
        {
            StatusLine = statusLine ?? string.Empty;
            AlertBadge = alertBadge;
            Subtitle = subtitle;
            Pips = pips ?? Array.Empty<HubPortalPip>();
        }

        public string StatusLine { get; set; }
        public string? AlertBadge { get; set; }
        public string? Subtitle { get; set; }
        public IReadOnlyList<HubPortalPip> Pips { get; set; }
    }
}
