using System;

namespace VikingLib.UI.Dossiers
{
    /// <summary>
    /// Represents an educational lore treatise, combat manual, or runic text in Hugin's Compendium.
    /// </summary>
    public class LoreDossier
    {
        public string Id { get; }
        public string Title { get; }
        public string Category { get; }
        public string Content { get; }
        public int Priority { get; }

        public LoreDossier(string id, string title, string category, string content, int priority = 100)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Title = title ?? throw new ArgumentNullException(nameof(title));
            Category = category ?? "Tactics & Treatises";
            Content = content ?? string.Empty;
            Priority = priority;
        }
    }
}
