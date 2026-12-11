using System;
using System.Collections.Generic;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;
using VikingLib.Configuration;
using VikingLib.Stats;
using VikingLib.StatusEffects;

namespace VikingLib.Patches
{
    [Serializable]
    public class SavedSliceData
    {
        public float Value;
        public float DurationRemaining;
        public float TotalDuration;
    }

    [Serializable]
    public class SavedStatusEffectData
    {
        public string Name = string.Empty;
        public float RemainingTtl;
        public short Variant = -1;
        public int Stacks = 1;
        public int Charges = 0;
        public float ShieldCapacity = 0f;
        public List<SavedSliceData> Slices = new();
    }

    [Serializable]
    public class SavedStatusEffectsContainer
    {
        public List<SavedStatusEffectData> Effects = new();
    }

    /// <summary>
    /// Persists active temporary status effects (Forsaken powers, meads, potions, and VikingLib buffs)
    /// across world logout and reconnection via Player.m_customData.
    /// </summary>
    [HarmonyPatch]
    public static class StatusEffectPersistencePatch
    {
        public const string CustomDataKey = "VikingLib_StatusEffects";

        private static readonly HashSet<string> ExcludedEffects = new(StringComparer.OrdinalIgnoreCase)
        {
            "Wet",
            "Cold",
            "Freezing",
            "Shelter",
            "CampFire",
            "Resting",
            "Rested",
            "Smoked",
            "Encumbered",
            "SoftDeath",
            "Corpse",
            "Frost",
            "Tarred",
            "Tared"
        };

        [HarmonyPatch(typeof(Player), nameof(Player.Save))]
        [HarmonyPrefix]
        public static void PrefixPlayerSave(Player __instance)
        {
            if (!ModConfig.ModEnabled.Value || !ModConfig.PersistStatusEffectsAcrossLogout.Value) return;
            if (__instance == null || __instance != Player.m_localPlayer) return;
            if (__instance.m_customData == null) return;

            if (__instance.IsDead())
            {
                __instance.m_customData.Remove(CustomDataKey);
                return;
            }

            var seman = __instance.GetSEMan();
            if (seman == null) return;

            var activeEffects = seman.GetStatusEffects();
            if (activeEffects == null || activeEffects.Count == 0)
            {
                __instance.m_customData.Remove(CustomDataKey);
                return;
            }

            var container = new SavedStatusEffectsContainer();

            for (int i = 0; i < activeEffects.Count; i++)
            {
                var se = activeEffects[i];
                if (se == null) continue;

                string name = se.name;
                if (name.EndsWith("(Clone)", StringComparison.Ordinal))
                {
                    name = name.Substring(0, name.Length - 7);
                }

                if (ExcludedEffects.Contains(name)) continue;

                if (se is VikingStatusEffect vse)
                {
                    if (vse.Definition.IsMultiSlice)
                    {
                        if (vse.ActiveSliceCount == 0) continue;
                    }
                    else
                    {
                        if (vse.m_ttl <= 0f) continue;
                        if (vse.GetRemaningTime() <= 0.5f) continue;
                    }

                    var data = new SavedStatusEffectData
                    {
                        Name = name,
                        RemainingTtl = vse.GetRemaningTime(),
                        Variant = vse.m_hitVariant,
                        Stacks = vse.CurrentStacks,
                        Charges = vse.CurrentCharges,
                        ShieldCapacity = vse.CurrentShieldCapacity
                    };

                    if (vse.Definition.IsMultiSlice)
                    {
                        for (int s = 0; s < vse.Slices.Count; s++)
                        {
                            var slice = vse.Slices[s];
                            data.Slices.Add(new SavedSliceData
                            {
                                Value = slice.Value,
                                DurationRemaining = slice.DurationRemaining,
                                TotalDuration = slice.TotalDuration
                            });
                        }
                    }

                    container.Effects.Add(data);
                }
                else
                {
                    if (se.m_ttl <= 0f) continue;
                    float remaining = se.GetRemaningTime();
                    if (remaining <= 0.5f) continue;

                    container.Effects.Add(new SavedStatusEffectData
                    {
                        Name = name,
                        RemainingTtl = remaining,
                        Variant = se.m_hitVariant
                    });
                }
            }

            if (container.Effects.Count > 0)
            {
                try
                {
                    string json = JsonConvert.SerializeObject(container);
                    __instance.m_customData[CustomDataKey] = json;
                }
                catch (Exception ex)
                {
                    VikingLibPlugin.Log?.LogWarning($"[VikingLib] Failed to serialize status effects: {ex.Message}");
                }
            }
            else
            {
                __instance.m_customData.Remove(CustomDataKey);
            }
        }

        [HarmonyPatch(typeof(Player), nameof(Player.OnSpawned))]
        [HarmonyPostfix]
        public static void PostfixPlayerOnSpawned(Player __instance)
        {
            if (!ModConfig.ModEnabled.Value || !ModConfig.PersistStatusEffectsAcrossLogout.Value) return;
            if (__instance == null || __instance != Player.m_localPlayer) return;
            if (__instance.m_customData == null) return;

            if (!__instance.m_customData.TryGetValue(CustomDataKey, out string rawJson) || string.IsNullOrEmpty(rawJson))
            {
                return;
            }

            // Immediately clear customData to avoid reapplication loops or stale state
            __instance.m_customData.Remove(CustomDataKey);

            SavedStatusEffectsContainer? container;
            try
            {
                container = JsonConvert.DeserializeObject<SavedStatusEffectsContainer>(rawJson);
            }
            catch (Exception ex)
            {
                VikingLibPlugin.Log?.LogWarning($"[VikingLib] Failed to deserialize saved status effects: {ex.Message}");
                return;
            }

            if (container == null || container.Effects == null || container.Effects.Count == 0) return;

            var seman = __instance.GetSEMan();
            if (seman == null) return;

            bool anyRestored = false;

            for (int i = 0; i < container.Effects.Count; i++)
            {
                var saved = container.Effects[i];
                if (string.IsNullOrEmpty(saved.Name)) continue;
                if (saved.RemainingTtl <= 0.5f && (saved.Slices == null || saved.Slices.Count == 0)) continue;

                int hash = saved.Name.GetStableHashCode();
                if (seman.HaveStatusEffect(hash)) continue;

                StatusEffect? prefab = ObjectDB.instance != null ? ObjectDB.instance.GetStatusEffect(hash) : null;
                if (prefab == null)
                {
                    prefab = StatusEffectRegistry.GetStatusEffect(saved.Name);
                }

                if (prefab == null)
                {
                    VikingLibPlugin.Log?.LogWarning($"[VikingLib] Could not find prefab for persisted status effect '{saved.Name}'. Skipping.");
                    continue;
                }

                var activeSE = seman.AddStatusEffect(prefab, resetTime: false, itemLevel: 0, skillLevel: 0f, variant: saved.Variant);
                if (activeSE != null)
                {
                    anyRestored = true;
                    float elapsed = 0f;
                    if (activeSE.m_ttl > 0f)
                    {
                        elapsed = Mathf.Clamp(activeSE.m_ttl - saved.RemainingTtl, 0f, activeSE.m_ttl);
                        activeSE.SetDuration(elapsed);
                    }

                    if (activeSE is VikingStatusEffect vse)
                    {
                        vse.RestoreState(saved.Stacks, saved.Charges, saved.ShieldCapacity, elapsed);
                        if (saved.Slices != null && saved.Slices.Count > 0)
                        {
                            vse.ClearSlices();
                            for (int s = 0; s < saved.Slices.Count; s++)
                            {
                                var sliceData = saved.Slices[s];
                                var slice = vse.AddSlice(sliceData.Value, sliceData.DurationRemaining);
                                slice.TotalDuration = sliceData.TotalDuration;
                            }
                        }
                    }
                }
            }

            if (anyRestored)
            {
                VanillaStatusEffectAdapter.SyncStatusEffects(__instance);
                VanillaFoodAdapter.SyncFood(__instance);
            }
        }

        [HarmonyPatch(typeof(Character), nameof(Character.OnDeath))]
        [HarmonyPostfix]
        public static void PostfixCharacterOnDeath(Character __instance)
        {
            if (__instance != Player.m_localPlayer) return;
            if (__instance is Player player && player.m_customData != null)
            {
                player.m_customData.Remove(CustomDataKey);
            }
        }
    }
}
