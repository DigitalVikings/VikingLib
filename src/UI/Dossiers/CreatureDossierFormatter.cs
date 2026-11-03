using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using VikingLib.Combat;
using VikingLib.Combat.Cleave;
using VikingLib.Combat.Defense;
using VikingLib.Combat.Stagger;
using VikingLib.Configuration;

namespace VikingLib.UI.Dossiers
{
    /// <summary>
    /// Formats tactical combat dossiers and bestiary cards for creatures using VikingLib mechanics.
    /// </summary>
    public static class CreatureDossierFormatter
    {
        public static string Format(Character? character, string prefabName, string displayName, string biome, string description)
        {
            if (character == null && ZNetScene.instance != null)
            {
                var prefab = ZNetScene.instance.GetPrefab(prefabName);
                if (prefab != null)
                {
                    character = prefab.GetComponent<Character>();
                }
            }

            var sb = new StringBuilder();
            string localizedName = !string.IsNullOrEmpty(displayName) ? Localization.instance.Localize(displayName) : prefabName;
            sb.AppendLine($"<size=125%><color=#FFCC00><b>CREATURE DOSSIER: {localizedName.ToUpperInvariant()}</b></color></size>");

            string factionStr = character != null ? character.GetFaction().ToString() : "Unknown";
            sb.AppendLine($"<color=#A0A0A0>[ Biome: {biome} | Faction: {factionStr} ]</color>\n");

            if (!string.IsNullOrEmpty(description))
            {
                sb.AppendLine($"<i>\"{Localization.instance.Localize(description)}\"</i>\n");
            }

            if (character == null)
            {
                sb.AppendLine("<color=red>Combat telemetry unavailable: creature prefab not loaded in memory.</color>");
                return sb.ToString();
            }

            // --- VITALS & HEALTH SCALING ---
            sb.AppendLine("<color=orange><b>[ VITALS & LEVEL SCALING ]</b></color>");
            float baseHp = GetSafeMaxHealth(character);
            sb.AppendLine($"• <b>Base Health (0-Star)</b>: <color=yellow>{baseHp:F0} HP</color>");
            sb.AppendLine($"• <b>Veteran Health (1-Star)</b>: <color=yellow>{baseHp * 2f:F0} HP</color>");
            sb.AppendLine($"• <b>Elite Health (2-Star)</b>: <color=yellow>{baseHp * 3f:F0} HP</color>");
            sb.AppendLine();

            // --- POISE, STAGGER & CLEAVE DYNAMICS ---
            sb.AppendLine("<color=orange><b>[ POISE & STAGGER DYNAMICS ]</b></color>");
            float threshold = CreatureStaggerTable.GetThreshold(character);
            var staggerProfile = CreatureStaggerTable.GetProfile(character);
            float baseDuration = ModConfig.StaggerDurationSeconds?.Value ?? 5.0f;
            float totalDuration = baseDuration * (staggerProfile?.DurationMultiplier ?? 1.0f);

            if (threshold <= 0f)
            {
                sb.AppendLine("• <b>Stagger Poise</b>: <color=red>IMMUNE (Cannot be poise-broken)</color>");
            }
            else
            {
                sb.AppendLine($"• <b>Poise Stagger Threshold</b>: <color=yellow>{threshold:F0} pts</color> ({(threshold / Mathf.Max(1f, baseHp)) * 100f:F0}% HP)");
                sb.AppendLine($"• <b>Poise Stun Duration</b>: <color=yellow>{totalDuration:F1}s</color> immobilize window");
                sb.AppendLine("• <b>Stagger Vulnerability</b>: <color=#FFE082>2.0x Damage Taken while staggered</color>");
            }

            float cleaveRatio = CreatureCleaveTable.GetCleave(character);
            sb.AppendLine($"• <b>Cleave Power</b>: <color=yellow>{cleaveRatio * 100f:F0}%</color> multi-target blade efficiency");
            sb.AppendLine();

            // --- DEFENSE & MITIGATION ---
            sb.AppendLine("<color=orange><b>[ DEFENSE & MITIGATION ]</b></color>");
            var defense = EntityDefenseRegistry.GetDefense(character);
            bool canBleed = !EntityDefenseRegistry.IsBloodless(prefabName);

            sb.AppendLine($"• <b>Physical Armor</b>: <color=yellow>{defense.PhysicalArmor:F0} pts</color> (Blunt, Slash, Pierce)");
            if (defense.MagicArmor > 0f)
            {
                sb.AppendLine($"• <b>Elemental / Magic Armor</b>: <color=yellow>{defense.MagicArmor:F0} pts</color>");
            }
            sb.AppendLine($"• <b>Vulnerable to Bleed</b>: {(canBleed ? "<color=green>YES</color>" : "<color=red>NO (Bloodless / Inorganic)</color>")}");
            sb.AppendLine();

            // --- DAMAGE RESISTANCE MATRIX ---
            sb.AppendLine("<color=orange><b>[ DAMAGE RESISTANCE MATRIX ]</b></color>");
            AppendResistanceMatrix(sb, character, defense);
            sb.AppendLine();

            // --- ATTACK PROFILES ---
            if (character is Humanoid humanoid)
            {
                var attacks = humanoid.m_defaultItems;
                if (attacks != null && attacks.Length > 0)
                {
                    sb.AppendLine("<color=orange><b>[ COMBAT ARSENAL & ABILITIES ]</b></color>");
                    foreach (var attackItem in attacks)
                    {
                        if (attackItem != null)
                        {
                            var itemDrop = attackItem.GetComponent<ItemDrop>();
                            if (itemDrop != null && itemDrop.m_itemData != null && itemDrop.m_itemData.m_shared != null)
                            {
                                string rawAttackName = !string.IsNullOrEmpty(itemDrop.m_itemData.m_shared.m_name)
                                    ? itemDrop.m_itemData.m_shared.m_name
                                    : attackItem.name;
                                string attackName = Localization.instance != null ? Localization.instance.Localize(rawAttackName) : rawAttackName;
                                var totalDamage = itemDrop.m_itemData.m_shared.m_damages.GetTotalDamage();
                                sb.AppendLine($"• <b>{attackName}</b>: ~{totalDamage:F0} Base Power");
                            }
                        }
                    }
                    sb.AppendLine();
                }
            }

            // --- RESOURCE DROPS ---
            var characterDrop = character.GetComponent<CharacterDrop>();
            if (characterDrop != null && characterDrop.m_drops != null && characterDrop.m_drops.Count > 0)
            {
                sb.AppendLine("<color=orange><b>[ HARVEST & DROPS ]</b></color>");
                foreach (var drop in characterDrop.m_drops)
                {
                    if (drop != null && drop.m_prefab != null)
                    {
                        var itemDrop = drop.m_prefab.GetComponent<ItemDrop>();
                        string itemName = (itemDrop != null && itemDrop.m_itemData != null && itemDrop.m_itemData.m_shared != null && !string.IsNullOrEmpty(itemDrop.m_itemData.m_shared.m_name))
                            ? (Localization.instance != null ? Localization.instance.Localize(itemDrop.m_itemData.m_shared.m_name) : itemDrop.m_itemData.m_shared.m_name)
                            : drop.m_prefab.name;
                        int min = drop.m_amountMin;
                        int max = drop.m_amountMax;
                        string qty = (min == max) ? $"{min}" : $"{min}-{max}";
                        int pct = Mathf.CeilToInt(drop.m_chance * 100f);
                        sb.AppendLine($"• <b>{itemName}</b>: {qty} ({pct}% chance)");
                    }
                }
            }

            return sb.ToString();
        }

        /// <summary>
        /// Generates a compact, high-signal combat summary designed to enrich Auga's Bestiary stat cards.
        /// </summary>
        public static string FormatBestiaryCombatSummary(Character character)
        {
            if (character == null) return string.Empty;

            var sb = new StringBuilder();
            sb.AppendLine("<color=#FFCC00><b>[ VIKINGLIB COMBAT DOSSIER ]</b></color>");

            string cleanName = character.gameObject.name.Replace("(Clone)", "").Trim();
            float threshold = CreatureStaggerTable.GetThreshold(character);
            var staggerProfile = CreatureStaggerTable.GetProfile(character);
            float baseDuration = ModConfig.StaggerDurationSeconds?.Value ?? 5.0f;
            float totalDuration = baseDuration * (staggerProfile?.DurationMultiplier ?? 1.0f);

            if (threshold <= 0f)
            {
                sb.AppendLine("<b>Poise / Stagger</b>: <color=red>Immune to Stagger</color>");
            }
            else
            {
                float maxHp = Mathf.Max(1f, GetSafeMaxHealth(character));
                sb.AppendLine($"<b>Poise Stagger</b>: <color=yellow>{threshold:F0} pts</color> ({(threshold / maxHp) * 100f:F0}% HP, {totalDuration:F1}s stun)");
            }

            float cleave = CreatureCleaveTable.GetCleave(character);
            sb.AppendLine($"<b>Cleave Power</b>: <color=yellow>{cleave * 100f:F0}%</color>");

            var defense = EntityDefenseRegistry.GetDefense(character);
            bool canBleed = !EntityDefenseRegistry.IsBloodless(cleanName);
            sb.AppendLine($"<b>Physical Armor</b>: <color=yellow>{defense.PhysicalArmor:F0}</color> | <b>Bleedable</b>: {(canBleed ? "<color=green>Yes</color>" : "<color=red>No</color>")}");

            return sb.ToString();
        }

        private static void AppendResistanceMatrix(StringBuilder sb, Character character, EntityDefenseData defense)
        {
            DamageType[] types = new[]
            {
                DamageType.Blunt, DamageType.Slash, DamageType.Pierce,
                DamageType.Fire, DamageType.Frost, DamageType.Lightning,
                DamageType.Poison, DamageType.Spirit
            };

            var weak = new List<string>();
            var resistant = new List<string>();
            var immune = new List<string>();
            var neutral = new List<string>();

            foreach (var dt in types)
            {
                float mult = defense.GetResistanceForType(dt);
                string dtName = dt.ToString();

                if (mult <= 0.001f)
                {
                    immune.Add(dtName);
                }
                else if (mult < 0.999f)
                {
                    resistant.Add($"{dtName} ({mult:F2}x)");
                }
                else if (mult > 1.001f)
                {
                    weak.Add($"{dtName} ({mult:F2}x)");
                }
                else
                {
                    neutral.Add(dtName);
                }
            }

            sb.AppendLine($"• <color=#FF6666><b>Vulnerabilities</b></color>: {(weak.Count > 0 ? string.Join(", ", weak) : "None")}");
            sb.AppendLine($"• <color=#66CCFF><b>Resistances</b></color>: {(resistant.Count > 0 ? string.Join(", ", resistant) : "None")}");
            sb.AppendLine($"• <color=#CCCCCC><b>Immunities</b></color>: {(immune.Count > 0 ? string.Join(", ", immune) : "None")}");
            sb.AppendLine($"• <color=#A0A0A0><b>Neutral Damage</b></color>: {(neutral.Count > 0 ? string.Join(", ", neutral) : "None")}");
        }

        private static float GetSafeMaxHealth(Character? character)
        {
            if (character == null) return 100f;
            try
            {
                if (character.IsOwner()) return character.GetMaxHealth();
            }
            catch { }
            return character.m_health > 0.001f ? character.m_health : 100f;
        }
    }
}
