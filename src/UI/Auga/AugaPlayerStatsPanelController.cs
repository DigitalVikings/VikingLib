using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VikingLib.Configuration;

namespace VikingLib.UI.Auga
{
    /// <summary>
    /// Controller for the extended character statistics panel embedded inside Auga's Player panel.
    /// Handles throttled real-time updates and view state maintenance.
    /// </summary>
    public class AugaPlayerStatsPanelController : MonoBehaviour
    {
        private TMP_Text? _statsText;
        private ScrollRect? _scrollRect;
        private float _lastRefreshTime;
        private string? _cachedText;

        public void Setup(TMP_Text statsText, ScrollRect scrollRect)
        {
            _statsText = statsText;
            _scrollRect = scrollRect;
            _lastRefreshTime = 0f;
            RefreshStats(force: true);
        }

        private void OnEnable()
        {
            RefreshStats(force: true);
        }

        private void Update()
        {
            if (!gameObject.activeInHierarchy || _statsText == null) return;
            if (!InventoryGui.IsVisible()) return;

            float interval = ModConfig.GlossaryRefreshInterval.Value;
            if (interval <= 0.1f) interval = 1.0f;

            if (Time.unscaledTime - _lastRefreshTime >= interval)
            {
                RefreshStats(force: false);
            }
        }

        public void RefreshStats(bool force = false)
        {
            if (_statsText == null) return;

            var player = Player.m_localPlayer;
            if (player == null)
            {
                _statsText.text = "No active character.";
                return;
            }

            _lastRefreshTime = Time.unscaledTime;
            string updated = CharacterStatsGlossaryPanel.FormatCharacterStats(player);

            if (force || _cachedText != updated)
            {
                _cachedText = updated;
                _statsText.text = updated;
            }
        }
    }
}
