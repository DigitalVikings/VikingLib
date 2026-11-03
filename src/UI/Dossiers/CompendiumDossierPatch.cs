using System;
using HarmonyLib;
using VikingLib.Configuration;
using VikingLib.Stats;

namespace VikingLib.UI.Dossiers
{
    /// <summary>
    /// Hooks into TextsDialog (Hugin's Compendium) to inject registered Creature Combat Dossiers
    /// into the topics list.
    /// Works seamlessly in vanilla Valheim and under Project Auga's Compendium dialog.
    /// </summary>
    [HarmonyPatch]
    public static class CompendiumDossierPatch
    {
        [HarmonyPatch(typeof(TextsDialog), "UpdateTextsList")]
        [HarmonyPostfix]
        public static void PostfixUpdateTextsList(TextsDialog __instance)
        {
            if (!ModConfig.ModEnabled.Value || !ModConfig.DossiersInCompendiumEnabled.Value) return;

            var texts = CharacterStatsHelper.GetTexts(__instance);
            if (texts == null) return;

            var player = Player.m_localPlayer;
            if (player == null) return;

            // Inject Creature Combat Dossiers
            foreach (var creature in DossierRegistry.GetUnlockedCreatureDossiers(player))
            {
                try
                {
                    string topic = $"[Dossier] {Localization.instance.Localize(creature.DisplayName)}";
                    string content = creature.GetContent();
                    texts.Add(new TextsDialog.TextInfo(topic, content));
                }
                catch (Exception ex)
                {
                    VikingLibPlugin.Log?.LogWarning($"Failed to build creature dossier '{creature.PrefabName}': {ex.Message}");
                }
            }
        }
    }
}
