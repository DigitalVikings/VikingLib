using System;
using System.Collections.Generic;
using UnityEngine;
using VikingLib.Configuration;

namespace VikingLib.UI.Dossiers
{
    /// <summary>
    /// Centralized registry for martial lore treatises and creature combat dossiers in Hugin's Compendium.
    /// </summary>
    public static class DossierRegistry
    {
        private static readonly Dictionary<string, CreatureDossier> _creatureDossiers = new(StringComparer.OrdinalIgnoreCase);
        private static readonly List<LoreDossier> _loreDossiers = new();
        private static bool _defaultsInitialized;

        static DossierRegistry()
        {
            EnsureDefaultDossiers();
        }

        public static void RegisterCreatureDossier(CreatureDossier dossier)
        {
            if (dossier == null) throw new ArgumentNullException(nameof(dossier));
            _creatureDossiers[dossier.PrefabName] = dossier;
        }

        public static void RegisterLoreDossier(LoreDossier dossier)
        {
            if (dossier == null) throw new ArgumentNullException(nameof(dossier));
            _loreDossiers.RemoveAll(x => x.Id == dossier.Id);
            _loreDossiers.Add(dossier);
            _loreDossiers.Sort((a, b) => a.Priority.CompareTo(b.Priority));
        }

        public static IReadOnlyList<LoreDossier> GetLoreDossiers()
        {
            EnsureDefaultDossiers();
            return _loreDossiers;
        }

        public static IEnumerable<CreatureDossier> GetUnlockedCreatureDossiers(Player? player)
        {
            EnsureDefaultDossiers();

            if (player == null)
            {
                yield break;
            }

            bool requireTrophy = ModConfig.DossiersRequireTrophy.Value;
            var trophies = requireTrophy ? new HashSet<string>(player.GetTrophies(), StringComparer.OrdinalIgnoreCase) : null;

            // 1. Explicitly registered creature dossiers
            foreach (var kvp in _creatureDossiers)
            {
                if (!requireTrophy || trophies == null || trophies.Contains(kvp.Key) || trophies.Contains("Trophy" + kvp.Key))
                {
                    yield return kvp.Value;
                }
            }

            // 2. Auto-discovered creatures from player's trophies if not explicitly registered
            if (trophies != null && ObjectDB.instance != null && ZNetScene.instance != null)
            {
                foreach (string trophyPrefabName in trophies)
                {
                    string candidateCreature = trophyPrefabName.StartsWith("Trophy", StringComparison.OrdinalIgnoreCase)
                        ? trophyPrefabName.Substring(6)
                        : trophyPrefabName;

                    if (_creatureDossiers.ContainsKey(candidateCreature) || _creatureDossiers.ContainsKey(trophyPrefabName))
                    {
                        continue;
                    }

                    var creaturePrefab = ZNetScene.instance.GetPrefab(candidateCreature);
                    if (creaturePrefab != null)
                    {
                        var character = creaturePrefab.GetComponent<Character>();
                        if (character != null)
                        {
                            var trophyItemPrefab = ObjectDB.instance.GetItemPrefab(trophyPrefabName);
                            string loreKey = trophyItemPrefab != null
                                ? trophyItemPrefab.GetComponent<ItemDrop>()?.m_itemData?.m_shared?.m_name + "_lore"
                                : string.Empty;

                            yield return new CreatureDossier(
                                candidateCreature,
                                character.m_name,
                                "Discovered Wilds",
                                loreKey ?? string.Empty
                            );
                        }
                    }
                }
            }
        }

        public static void EnsureDefaultDossiers()
        {
            if (_defaultsInitialized) return;
            _defaultsInitialized = true;
        }
    }
}
