using System;
using System.Collections.Concurrent;
using UnityEngine;

namespace VikingLib.Combat.Cleave
{
    /// <summary>
    /// Centralized registry of creature cleave profiles.
    /// Governs multi-target damage scaling for creatures, granting 100% cleave to bosses and large behemoths.
    /// </summary>
    public static class CreatureCleaveTable
    {
        private const float DefaultCleave = 0.375f;
        private const float FullCleave = 1.0f;

        private static readonly ConcurrentDictionary<string, float> _profiles =
            new(StringComparer.OrdinalIgnoreCase);

        static CreatureCleaveTable()
        {
            InitDefaults();
        }

        /// <summary>
        /// Registers or overrides a cleave ratio for a specific creature prefab.
        /// </summary>
        public static void Register(string prefabName, float cleave)
        {
            if (string.IsNullOrWhiteSpace(prefabName)) return;
            string clean = CleanPrefabName(prefabName);
            _profiles[clean] = Mathf.Clamp01(cleave);
        }

        /// <summary>
        /// Attempts to retrieve a registered cleave ratio by prefab name.
        /// </summary>
        public static bool TryGetCleave(string prefabName, out float cleave)
        {
            if (string.IsNullOrWhiteSpace(prefabName))
            {
                cleave = DefaultCleave;
                return false;
            }
            string clean = CleanPrefabName(prefabName);
            return _profiles.TryGetValue(clean, out cleave);
        }

        /// <summary>
        /// Retrieves the effective multi-target cleave ratio for a Character.
        /// Bosses and registered large creatures receive 100% cleave (1.0f).
        /// </summary>
        public static float GetCleave(Character? character)
        {
            if (character == null) return DefaultCleave;

            bool isPlayer = false;
            try
            {
                isPlayer = character.IsPlayer();
            }
            catch { }

            if (isPlayer) return DefaultCleave;

            // 1. Bosses always receive 100% cleave
            try
            {
                if (character.IsBoss())
                {
                    return FullCleave;
                }
            }
            catch { }

            // 2. Check registered creature profile by prefab name
            string prefab = GetCleanPrefabName(character);
            if (!string.IsNullOrEmpty(prefab) && _profiles.TryGetValue(prefab, out float cleave))
            {
                return cleave;
            }

            return DefaultCleave;
        }

        /// <summary>
        /// Extracts canonical clean prefab name from a Character instance.
        /// </summary>
        public static string GetCleanPrefabName(Character? character)
        {
            if (character is null) return string.Empty;
            string rawName = "";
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

            return CleanPrefabName(rawName ?? "");
        }

        /// <summary>
        /// Strips "(Clone)" suffixes and whitespace.
        /// </summary>
        public static string CleanPrefabName(string rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName)) return string.Empty;
            string clean = rawName;
            int cloneIndex = clean.IndexOf("(Clone)", StringComparison.OrdinalIgnoreCase);
            if (cloneIndex >= 0)
            {
                clean = clean.Substring(0, cloneIndex);
            }
            return clean.Trim();
        }

        private static void InitDefaults()
        {
            // Large vanilla behemoths & apex predators receive 100% cleave
            _profiles["Troll"] = FullCleave;
            _profiles["Lox"] = FullCleave;
            _profiles["Abomination"] = FullCleave;
            _profiles["StoneGolem"] = FullCleave;
            _profiles["SeekerBrute"] = FullCleave;
            _profiles["Gjall"] = FullCleave;
            _profiles["Morgen"] = FullCleave;
            _profiles["FallenValkyrie"] = FullCleave;
            _profiles["BoneMawSerpent"] = FullCleave;
            _profiles["Serpent"] = FullCleave;
        }
    }
}
