using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;

namespace VikingLib.Configuration
{
    /// <summary>
    /// Shared configuration binding and lossless section-migration helpers backed by Jotunn's
    /// <see cref="global::ConfigurationManagerAttributes"/>.
    /// </summary>
    public static class ConfigHelper
    {
        /// <summary>
        /// Retrieves the internal orphaned entries dictionary from a BepInEx <see cref="ConfigFile"/>
        /// so settings renamed or moved from legacy sections can be migrated losslessly.
        /// </summary>
        public static Dictionary<ConfigDefinition, string>? GetOrphanedEntries(ConfigFile config)
        {
            if (config == null) return null;

            try
            {
                var getter = AccessTools.PropertyGetter(typeof(ConfigFile), "OrphanedEntries");
                return getter?.Invoke(config, null) as Dictionary<ConfigDefinition, string>;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Binds a configuration entry with Jotunn <see cref="global::ConfigurationManagerAttributes"/> metadata.
        /// </summary>
        public static ConfigEntry<T> Bind<T>(
            ConfigFile config,
            string section,
            string key,
            T defaultValue,
            string description,
            int order = 0,
            AcceptableValueBase? acceptableValues = null,
            bool isAdminOnly = false)
        {
            var tags = new global::ConfigurationManagerAttributes
            {
                Order = order,
                Category = section,
                IsAdminOnly = isAdminOnly
            };
            var configDesc = new ConfigDescription(description, acceptableValues, tags);
            return config.Bind(section, key, defaultValue, configDesc);
        }

        /// <summary>
        /// Binds a configuration entry with Jotunn <see cref="global::ConfigurationManagerAttributes"/> metadata
        /// and migrates any matching orphaned value from <paramref name="legacySections"/>.
        /// </summary>
        public static ConfigEntry<T> Bind<T>(
            ConfigFile config,
            string section,
            string key,
            T defaultValue,
            string description,
            Dictionary<ConfigDefinition, string>? orphanedEntries,
            ref bool migratedAny,
            int order = 0,
            AcceptableValueBase? acceptableValues = null,
            bool isAdminOnly = false,
            params string[] legacySections)
        {
            var entry = Bind(
                config,
                section,
                key,
                defaultValue,
                description,
                order: order,
                acceptableValues: acceptableValues,
                isAdminOnly: isAdminOnly);

            if (orphanedEntries != null && legacySections != null && legacySections.Length > 0)
            {
                foreach (var legacySection in legacySections)
                {
                    if (string.IsNullOrEmpty(legacySection)) continue;

                    var legacyDef = new ConfigDefinition(legacySection, key);
                    if (orphanedEntries.TryGetValue(legacyDef, out string rawValue))
                    {
                        try
                        {
                            T migratedValue = TomlTypeConverter.ConvertToValue<T>(rawValue);
                            entry.Value = migratedValue;
                            orphanedEntries.Remove(legacyDef);
                            migratedAny = true;
                        }
                        catch (Exception ex)
                        {
                            VikingLibPlugin.Log?.LogWarning(
                                $"[ConfigHelper] Failed to migrate config '{legacySection}.{key}' -> '{section}.{key}': {ex.Message}");
                        }
                        break;
                    }
                }
            }

            return entry;
        }

        /// <summary>
        /// Saves the configuration file if one or more legacy entries were migrated.
        /// </summary>
        public static void SaveIfMigrated(ConfigFile config, bool migratedAny)
        {
            if (migratedAny && config != null)
            {
                config.Save();
            }
        }
    }
}
