using System.Collections.Generic;

namespace VikingLib.UI.Tooltip.Model
{
    /// <summary>
    /// Unity-free context passed to <see cref="ITooltipContributor"/> implementations
    /// when building or enriching a <see cref="TooltipDocument"/>.
    /// </summary>
    public interface ITooltipContext
    {
        /// <summary>
        /// Whether extended tooltip details are currently requested.
        /// </summary>
        bool IsExtended { get; }

        /// <summary>
        /// Optional semantic kind of the tooltip subject (e.g., "item", "weapon", "creature").
        /// </summary>
        string? SubjectKind { get; }

        /// <summary>
        /// Optional identifier of the tooltip subject (e.g., prefab or template ID).
        /// </summary>
        string? SubjectId { get; }

        /// <summary>
        /// Optional untyped subject instance (e.g., in-game data or preview DTO).
        /// </summary>
        object? Subject { get; }

        /// <summary>
        /// Arbitrary key-value metadata shared across contributors.
        /// </summary>
        IReadOnlyDictionary<string, object?> Metadata { get; }

        /// <summary>
        /// Attempts to cast <see cref="Subject"/> to <typeparamref name="T"/>.
        /// </summary>
        bool TryGetSubject<T>(out T? subject) where T : class;

        /// <summary>
        /// Attempts to retrieve a typed metadata entry by key.
        /// </summary>
        bool TryGetMetadata<T>(string key, out T? value);
    }

    /// <summary>
    /// Default lightweight implementation of <see cref="ITooltipContext"/>.
    /// </summary>
    public sealed class TooltipContext : ITooltipContext
    {
        private readonly Dictionary<string, object?> _metadata = new Dictionary<string, object?>();

        public bool IsExtended { get; set; }
        public string? SubjectKind { get; set; }
        public string? SubjectId { get; set; }
        public object? Subject { get; set; }

        public IReadOnlyDictionary<string, object?> Metadata => _metadata;

        public TooltipContext()
        {
        }

        public TooltipContext(
            object? subject = null,
            string? subjectKind = null,
            string? subjectId = null,
            bool isExtended = false)
        {
            Subject = subject;
            SubjectKind = subjectKind;
            SubjectId = subjectId;
            IsExtended = isExtended;
        }

        public TooltipContext WithMetadata(string key, object? value)
        {
            _metadata[key] = value;
            return this;
        }

        public bool TryGetSubject<T>(out T? subject) where T : class
        {
            if (Subject is T typed)
            {
                subject = typed;
                return true;
            }

            subject = null;
            return false;
        }

        public bool TryGetMetadata<T>(string key, out T? value)
        {
            if (_metadata.TryGetValue(key, out var raw) && raw is T typed)
            {
                value = typed;
                return true;
            }

            value = default;
            return false;
        }
    }

    /// <summary>
    /// Enrichment contract for populating or modifying a <see cref="TooltipDocument"/>.
    /// </summary>
    public interface ITooltipContributor
    {
        /// <summary>
        /// Execution order; lower values execute earlier.
        /// </summary>
        int Priority { get; }

        /// <summary>
        /// Returns true if this contributor applies to the given context.
        /// </summary>
        bool CanContribute(ITooltipContext context);

        /// <summary>
        /// Enriches <paramref name="document"/> using data from <paramref name="context"/>.
        /// </summary>
        void Contribute(TooltipDocument document, ITooltipContext context);
    }

    /// <summary>
    /// Convenience base class for contributors that operate on a specific subject type.
    /// </summary>
    public abstract class TooltipContributorBase<TSubject> : ITooltipContributor where TSubject : class
    {
        public virtual int Priority => 0;

        public virtual bool CanContribute(ITooltipContext context)
        {
            return context != null && context.TryGetSubject<TSubject>(out _);
        }

        public void Contribute(TooltipDocument document, ITooltipContext context)
        {
            if (context.TryGetSubject<TSubject>(out var subject) && subject != null)
            {
                Contribute(document, subject, context);
            }
        }

        protected abstract void Contribute(TooltipDocument document, TSubject subject, ITooltipContext context);
    }
}
