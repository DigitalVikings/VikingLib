using System;
using System.Collections.Concurrent;
using UnityEngine;
using VikingLib.Configuration;

namespace VikingLib.Combat.Stagger
{
    /// <summary>
    /// Configuration entry defining a creature's multiplicative poise offset, duration scaling, and native animation availability.
    /// </summary>
    public sealed class CreaturePoiseOffset
    {
        /// <summary>
        /// Multiplicative offset applied to the base formula: Poise = k * sqrt(MaxHealth) * Multiplier.
        /// Defaults to 1.0x.
        /// </summary>
        public float Multiplier { get; }

        /// <summary>
        /// Multiplier on the duration or playback speed of the stagger state (default 1.0x).
        /// If null, duration multiplier is automatically derived from creature max health and boss status.
        /// </summary>
        public float? DurationMultiplier { get; }

        /// <summary>
        /// True if the creature's Unity Animator Controller contains a native "stagger" animation clip and trigger.
        /// If false, poise break triggers an artificial stun (AI pause and animator speed freeze).
        /// </summary>
        public bool HasNativeAnimation { get; }

        public CreaturePoiseOffset(float multiplier = 1.0f, float? durationMultiplier = null, bool hasNativeAnimation = true)
        {
            Multiplier = multiplier > 0.001f ? multiplier : 1.0f;
            DurationMultiplier = durationMultiplier;
            HasNativeAnimation = hasNativeAnimation;
        }
    }

    /// <summary>
    /// Centralized registry of decoupled creature poise and stagger configurations.
    /// Evaluates base poise thresholds dynamically via the unified formula:
    ///   PoiseThreshold = ModConfig.CreatureStaggerCoefficient * sqrt(MaxHealth) * MultiplierOffset
    /// and maintains sparse multiplicative offsets and animation availability metadata.
    /// </summary>
    public static class CreatureStaggerTable
    {
        private static readonly ConcurrentDictionary<string, CreaturePoiseOffset> _offsets =
            new(StringComparer.OrdinalIgnoreCase);

        static CreatureStaggerTable()
        {
            InitDefaults();
        }

        /// <summary>
        /// Registers or overrides a sparse multiplicative offset and animation availability for a specific creature prefab.
        /// </summary>
        public static void RegisterOffset(string prefabName, float multiplier = 1.0f, float? durationMultiplier = null, bool hasNativeAnimation = true)
        {
            if (string.IsNullOrEmpty(prefabName)) return;
            string clean = CleanPrefabName(prefabName);
            _offsets[clean] = new CreaturePoiseOffset(multiplier, durationMultiplier, hasNativeAnimation);
        }

        /// <summary>
        /// Legacy compatibility wrapper for registering profiles.
        /// If poiseThreshold is passed, converts it to an approximate offset relative to formula, or stores offset.
        /// </summary>
        public static void Register(string prefabName, float poiseThreshold, float durationMultiplier = 1.0f, bool hasNativeAnimation = true)
        {
            // For backward compatibility: interpret direct call as registering offset with duration and animation info
            RegisterOffset(prefabName, 1.0f, durationMultiplier, hasNativeAnimation);
        }

        /// <summary>
        /// Attempts to retrieve a registered CreaturePoiseOffset by prefab name.
        /// </summary>
        public static bool TryGetOffset(string prefabName, out CreaturePoiseOffset offset)
        {
            if (string.IsNullOrEmpty(prefabName))
            {
                offset = null!;
                return false;
            }
            string clean = CleanPrefabName(prefabName);
            return _offsets.TryGetValue(clean, out offset);
        }

        /// <summary>
        /// Retrieves the registered CreaturePoiseOffset for a prefab name, or a default 1.0x offset if unregistered.
        /// </summary>
        public static CreaturePoiseOffset GetOffset(string prefabName)
        {
            return TryGetOffset(prefabName, out var offset) ? offset : new CreaturePoiseOffset(1.0f);
        }

        /// <summary>
        /// Resolves the clean prefab name of a character.
        /// </summary>
        public static string ResolvePrefabName(Character? character)
        {
            if (character == null) return string.Empty;

            string rawName = string.Empty;
            try
            {
                if (character.gameObject != null)
                {
                    rawName = global::Utils.GetPrefabName(character.gameObject);
                }
            }
            catch { }

            if (string.IsNullOrEmpty(rawName))
            {
                rawName = character.m_name;
            }

            if (string.IsNullOrEmpty(rawName))
            {
                try
                {
                    rawName = character.name;
                }
                catch { }
            }

            return CleanPrefabName(rawName ?? string.Empty);
        }

        /// <summary>
        /// Calculates the dynamic base formula poise threshold for a given max health:
        ///   Formula = k * sqrt(MaxHealth)
        /// where k is ModConfig.CreatureStaggerCoefficient (default 7.0).
        /// </summary>
        public static float CalculateBaseFormula(float maxHealth)
        {
            float k = ModConfig.CreatureStaggerCoefficient?.Value ?? 7.0f;
            if (k <= 0.001f) k = 7.0f;
            return k * Mathf.Sqrt(Mathf.Max(1f, maxHealth));
        }

        /// <summary>
        /// Retrieves the evaluated dynamic StaggerProfile for a character.
        /// </summary>
        public static StaggerProfile GetProfile(Character? character)
        {
            if (character is null) return new StaggerProfile(50f, 0.5f, true);

            bool isPlayer = false;
            try
            {
                isPlayer = character.IsPlayer();
            }
            catch { }

            if (isPlayer)
            {
                // Player uses 50% max HP symmetrical baseline, calibrated ~2.0s stagger window
                float hp = 50f;
                try
                {
                    hp = character.m_health > 0.001f ? character.m_health : 50f;
                    if (character.IsOwner())
                    {
                        hp = character.GetMaxHealth();
                    }
                }
                catch
                {
                    hp = character.m_health > 0.001f ? character.m_health : 50f;
                }
                float playerThreshold = Mathf.Max(25f, hp * 0.5f);
                return new StaggerProfile(playerThreshold, 0.40f, true);
            }

            float baseHealth = 100f;
            bool isBoss = false;
            try
            {
                baseHealth = character.m_health > 0.001f ? character.m_health : 100f;
                if (character.IsOwner())
                {
                    baseHealth = character.GetMaxHealth();
                }
                if (baseHealth <= 0.001f) baseHealth = character.m_health > 0.001f ? character.m_health : 100f;
                isBoss = character.IsBoss();
            }
            catch
            {
                baseHealth = character.m_health > 0.001f ? character.m_health : 100f;
            }

            string cleanName = ResolvePrefabName(character);
            CreaturePoiseOffset offset = GetOffset(cleanName);

            // Dynamic Unified Formula: Poise = k * sqrt(MaxHealth) * MultiplierOffset
            float rawThreshold = CalculateBaseFormula(baseHealth) * offset.Multiplier;

            // Clamp bounds to prevent degenerative micro or mega thresholds
            float minBound = isBoss ? 120f : 10f;
            float maxBound = isBoss ? 2000f : 1000f;
            float threshold = Mathf.Clamp(rawThreshold, minBound, maxBound);

            // Duration multiplier: use explicitly configured duration if specified, else derive from mob tier
            float durationMult;
            if (offset.DurationMultiplier.HasValue)
            {
                durationMult = offset.DurationMultiplier.Value;
            }
            else if (isBoss)
            {
                durationMult = 1.0f; // Boss: full 5.0s window
            }
            else if (baseHealth <= 60f)
            {
                durationMult = 0.40f; // Minor mob tier: ~2.0s
            }
            else if (baseHealth <= 300f)
            {
                durationMult = 0.55f; // Standard mob tier: ~2.75s
            }
            else
            {
                durationMult = 0.80f; // Elite / Heavy mob tier: ~4.0s
            }

            bool hasNativeAnim = offset.HasNativeAnimation && !isBoss;
            return new StaggerProfile(threshold, durationMult, hasNativeAnim);
        }

        /// <summary>
        /// Returns the base decoupled poise threshold for a character evaluated via formula and sparse offset.
        /// </summary>
        public static float GetThreshold(Character? character)
        {
            return GetProfile(character).PoiseThreshold;
        }

        /// <summary>
        /// Retrieves the evaluated dynamic StaggerProfile by creature prefab name.
        /// Resolves the prefab via ZNetScene or falls back to registered offsets with default formula.
        /// </summary>
        public static StaggerProfile GetProfile(string prefabName)
        {
            if (string.IsNullOrWhiteSpace(prefabName)) return new StaggerProfile(50f, 0.5f, true);

            if (ZNetScene.instance != null)
            {
                var prefab = ZNetScene.instance.GetPrefab(prefabName);
                if (prefab != null)
                {
                    var ch = prefab.GetComponent<Character>();
                    if (ch != null) return GetProfile(ch);
                }
            }

            string clean = CleanPrefabName(prefabName);
            var offset = GetOffset(clean);
            float baseHealth = 100f;
            float rawThreshold = CalculateBaseFormula(baseHealth) * offset.Multiplier;
            float threshold = Mathf.Clamp(rawThreshold, 10f, 1000f);
            float durationMult = offset.DurationMultiplier ?? 0.55f;
            return new StaggerProfile(threshold, durationMult, offset.HasNativeAnimation);
        }

        /// <summary>
        /// Returns the base decoupled poise threshold by creature prefab name.
        /// </summary>
        public static float GetThreshold(string prefabName)
        {
            return GetProfile(prefabName).PoiseThreshold;
        }

        private static string CleanPrefabName(string rawName)
        {
            string clean = rawName;
            int cloneIndex = clean.IndexOf("(Clone)", StringComparison.OrdinalIgnoreCase);
            if (cloneIndex >= 0) clean = clean.Substring(0, cloneIndex);
            return clean.Trim();
        }

        /// <summary>
        /// Initializes the sparse multiplicative offsets for genuine outliers and animation availability metadata.
        /// Unregistered creatures automatically default to Multiplier: 1.0x and HasNativeAnimation: true.
        /// </summary>
        private static void InitDefaults()
        {
            // =========================================================================
            // 1. BOSSES (hasNativeAnimation: false -> Artificial Stun with AI freeze)
            // =========================================================================
            RegisterOffset("Eikthyr", multiplier: 0.75f, durationMultiplier: 1.0f, hasNativeAnimation: false); // Tutorial boss poise ease
            RegisterOffset("gd_king", multiplier: 1.0f, durationMultiplier: 1.0f, hasNativeAnimation: false); // The Elder
            RegisterOffset("Bonemass", multiplier: 1.0f, durationMultiplier: 1.0f, hasNativeAnimation: false);
            RegisterOffset("Dragon", multiplier: 1.0f, durationMultiplier: 1.0f, hasNativeAnimation: false);   // Moder
            RegisterOffset("GoblinKing", multiplier: 1.0f, durationMultiplier: 1.0f, hasNativeAnimation: false); // Yagluth
            RegisterOffset("SeekerQueen", multiplier: 1.0f, durationMultiplier: 1.0f, hasNativeAnimation: false);
            RegisterOffset("Fader", multiplier: 1.0f, durationMultiplier: 1.0f, hasNativeAnimation: false);

            // =========================================================================
            // 2. SPARSE REGULAR OUTLIERS & HEAVY MOB ANNOTATIONS
            // =========================================================================
            // Greyling: early Meadows tutorial ease (0.65x)
            RegisterOffset("Greyling", multiplier: 0.65f, durationMultiplier: 0.40f);

            // Stone Golem: heavy stone shell (1.25x), artificial stun (no native stagger clip)
            RegisterOffset("StoneGolem", multiplier: 1.25f, durationMultiplier: 0.85f, hasNativeAnimation: false);

            // Seeker Brute: heavily armored carapace tank (1.15x)
            RegisterOffset("SeekerBrute", multiplier: 1.15f, durationMultiplier: 0.85f, hasNativeAnimation: true);

            // Fallen Valkyrie: large aerial elite slightly tuned for flight pacing (0.85x)
            RegisterOffset("FallenValkyrie", multiplier: 0.85f, durationMultiplier: 0.85f, hasNativeAnimation: true);
        }
    }
}
