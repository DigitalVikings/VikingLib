using System;
using UnityEngine;

namespace VikingLib.UI.Dossiers
{
    /// <summary>
    /// Represents a detailed tactical combat dossier for a specific creature prefab.
    /// </summary>
    public class CreatureDossier
    {
        public string PrefabName { get; }
        public string DisplayName { get; }
        public string Biome { get; }
        public string Description { get; }
        public Func<string>? CustomContentProvider { get; }

        public CreatureDossier(
            string prefabName,
            string displayName,
            string biome = "Unknown",
            string description = "",
            Func<string>? customContentProvider = null)
        {
            PrefabName = prefabName ?? throw new ArgumentNullException(nameof(prefabName));
            DisplayName = displayName ?? prefabName;
            Biome = biome;
            Description = description;
            CustomContentProvider = customContentProvider;
        }

        /// <summary>
        /// Generates the complete rich-text dossier content.
        /// </summary>
        public string GetContent(Character? characterInstance = null)
        {
            if (CustomContentProvider != null)
            {
                return CustomContentProvider();
            }

            return CreatureDossierFormatter.Format(characterInstance, PrefabName, DisplayName, Biome, Description);
        }
    }
}
