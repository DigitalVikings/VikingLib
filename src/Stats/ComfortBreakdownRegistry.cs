#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;

namespace VikingLib.Stats
{
    /// <summary>
    /// Single building piece contributing to a player's comfort level.
    /// </summary>
    public readonly struct ComfortSourceEntry
    {
        public string Name { get; }
        public int Comfort { get; }
        public string Group { get; }

        public ComfortSourceEntry(string name, int comfort, string group)
        {
            Name = name ?? string.Empty;
            Comfort = comfort;
            Group = group ?? string.Empty;
        }
    }

    /// <summary>
    /// Immutable snapshot of a player's comfort calculation and contributing pieces.
    /// </summary>
    public sealed class ComfortBreakdownSnapshot
    {
        public int TotalComfort { get; }
        public bool InShelter { get; }
        public string SourceLabel { get; }
        public IReadOnlyList<ComfortSourceEntry> Pieces { get; }
        public int RedundantPieceCount { get; }

        public ComfortBreakdownSnapshot(
            int totalComfort,
            bool inShelter,
            string sourceLabel,
            IReadOnlyList<ComfortSourceEntry> pieces,
            int redundantPieceCount)
        {
            TotalComfort = totalComfort;
            InShelter = inShelter;
            SourceLabel = sourceLabel ?? string.Empty;
            Pieces = pieces ?? Array.Empty<ComfortSourceEntry>();
            RedundantPieceCount = redundantPieceCount;
        }
    }

    /// <summary>
    /// Decoupled registry allowing environment/dwelling mods (e.g. VikingClimate) to supply
    /// comfort breakdown snapshots while falling back cleanly to vanilla 10m radius rules.
    /// </summary>
    public static class ComfortBreakdownRegistry
    {
        public delegate ComfortBreakdownSnapshot? ComfortBreakdownProvider(Player player);

        private sealed class ProviderEntry
        {
            public readonly string Id;
            public ComfortBreakdownProvider Provider;

            public ProviderEntry(string id, ComfortBreakdownProvider provider)
            {
                Id = id;
                Provider = provider;
            }
        }

        private const string VanillaSourceLabel = "10m Radius (Vanilla)";
        private static readonly List<ProviderEntry> s_providers = new();
        private static readonly List<Piece> s_scratchPieces = new();
        private static readonly Comparison<Piece> s_pieceComfortSort = PieceComfortSort;

        public static void RegisterProvider(string id, ComfortBreakdownProvider provider)
        {
            if (string.IsNullOrEmpty(id) || provider == null) return;

            for (int i = 0; i < s_providers.Count; i++)
            {
                if (string.Equals(s_providers[i].Id, id, StringComparison.Ordinal))
                {
                    s_providers[i].Provider = provider;
                    return;
                }
            }

            s_providers.Add(new ProviderEntry(id, provider));
        }

        public static void UnregisterProvider(string id)
        {
            if (string.IsNullOrEmpty(id)) return;

            for (int i = s_providers.Count - 1; i >= 0; i--)
            {
                if (string.Equals(s_providers[i].Id, id, StringComparison.Ordinal))
                {
                    s_providers.RemoveAt(i);
                }
            }
        }

        public static ComfortBreakdownSnapshot Evaluate(Player? player)
        {
            if (player == null)
            {
                return new ComfortBreakdownSnapshot(
                    totalComfort: 1,
                    inShelter: false,
                    sourceLabel: VanillaSourceLabel,
                    pieces: Array.Empty<ComfortSourceEntry>(),
                    redundantPieceCount: 0);
            }

            for (int i = 0; i < s_providers.Count; i++)
            {
                ComfortBreakdownSnapshot? snapshot = s_providers[i].Provider(player);
                if (snapshot != null)
                {
                    return snapshot;
                }
            }

            return EvaluateVanilla(player);
        }

        private static ComfortBreakdownSnapshot EvaluateVanilla(Player player)
        {
            bool inShelter = player.InShelter();
            if (!inShelter)
            {
                return new ComfortBreakdownSnapshot(
                    totalComfort: 1,
                    inShelter: false,
                    sourceLabel: VanillaSourceLabel,
                    pieces: Array.Empty<ComfortSourceEntry>(),
                    redundantPieceCount: 0);
            }

            var entries = new List<ComfortSourceEntry>();
            int totalComfort = 2; // Base (1) + Sheltered (1)
            int redundantCount = 0;

            try
            {
                s_scratchPieces.Clear();
                Piece.GetAllComfortPiecesInRadius(player.transform.position, 10f, s_scratchPieces);
                s_scratchPieces.Sort(s_pieceComfortSort);

                for (int i = 0; i < s_scratchPieces.Count; i++)
                {
                    Piece curr = s_scratchPieces[i];
                    if (curr == null) continue;

                    if (i > 0)
                    {
                        Piece prev = s_scratchPieces[i - 1];
                        if (prev != null &&
                            ((curr.m_comfortGroup != Piece.ComfortGroup.None && curr.m_comfortGroup == prev.m_comfortGroup) ||
                             curr.m_name == prev.m_name))
                        {
                            redundantCount++;
                            continue;
                        }
                    }

                    int pieceComfort = curr.GetComfort();
                    totalComfort += pieceComfort;

                    string cleanName = Localization.instance != null
                        ? Localization.instance.Localize(curr.m_name)
                        : curr.m_name;
                    if (string.IsNullOrEmpty(cleanName))
                    {
                        cleanName = curr.gameObject != null
                            ? curr.gameObject.name.Replace("(Clone)", string.Empty).Trim()
                            : "Unknown";
                    }

                    entries.Add(new ComfortSourceEntry(cleanName, pieceComfort, curr.m_comfortGroup.ToString()));
                }
            }
            finally
            {
                // Never pin Unity Piece references in static scratch buffers across frames
                s_scratchPieces.Clear();
            }

            entries.Sort((a, b) =>
            {
                int cmp = b.Comfort.CompareTo(a.Comfort);
                return cmp != 0 ? cmp : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });

            return new ComfortBreakdownSnapshot(
                totalComfort: totalComfort,
                inShelter: true,
                sourceLabel: VanillaSourceLabel,
                pieces: entries,
                redundantPieceCount: redundantCount);
        }

        private static int PieceComfortSort(Piece x, Piece y)
        {
            if (x.m_comfortGroup != y.m_comfortGroup)
            {
                return x.m_comfortGroup.CompareTo(y.m_comfortGroup);
            }
            int cx = x.GetComfort();
            int cy = y.GetComfort();
            if (cx != cy)
            {
                return cy.CompareTo(cx);
            }
            return string.Compare(y.m_name, x.m_name, StringComparison.Ordinal);
        }
    }
}
