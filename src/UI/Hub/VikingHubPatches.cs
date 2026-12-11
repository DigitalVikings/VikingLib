using System;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VikingLib.Configuration;

namespace VikingLib.UI.Hub
{
    /// <summary>
    /// Surgical Harmony hooks wiring <see cref="VikingHubDialog"/> into <see cref="InventoryGui"/>.
    /// Runs at <see cref="Priority.Low"/> on <see cref="InventoryGui.OnOpenSkills"/> so downstream mods
    /// that haven't migrated to <see cref="VikingHubRegistry"/> yet remain undisturbed while migrated
    /// and standalone setups open the unified hub via a clean modal swap.
    /// </summary>
    [HarmonyPatch(typeof(InventoryGui))]
    public static class VikingHubPatches
    {
        [HarmonyPatch(nameof(InventoryGui.OnOpenSkills))]
        [HarmonyPrefix]
        [HarmonyPriority(Priority.Low)]
        public static bool PrefixOnOpenSkills(InventoryGui __instance, bool __runOriginal)
        {
            if (!__runOriginal || !ModConfig.ModEnabled.Value) return true;
            if (!VikingHubRegistry.HasTabs) return true;
            if (Player.m_localPlayer == null) return true;

            VikingHubRegistry.OpenHubFromInventory();
            return false;
        }

        [HarmonyPatch("Update")]
        [HarmonyPrefix]
        public static bool PrefixUpdate(InventoryGui __instance, bool __runOriginal)
        {
            if (!__runOriginal) return true;

            if (VikingHubDialog.IsOpen)
            {
                Player localPlayer = Player.m_localPlayer;
                if (localPlayer == null || localPlayer.IsDead() || localPlayer.InCutscene() || localPlayer.IsTeleporting() || GameCamera.InFreeFly())
                {
                    VikingHubDialog.ForceClose(playSound: false, reopenInventory: false);
                    return true;
                }

                bool closeAllPressed = ZInput.GetButtonDown("Inventory") || Input.GetKeyDown(KeyCode.Tab);
                bool toggleHotkeyPressed = !IsTypingInInputField() &&
                                           ModConfig.HubToggleHotkey != null &&
                                           ModConfig.HubToggleHotkey.Value.IsDown();

                if (closeAllPressed || toggleHotkeyPressed)
                {
                    VikingHubDialog.ForceClose(playSound: true, reopenInventory: false);
                    ZInput.ResetButtonStatus("Inventory");
                    ZInput.ResetButtonStatus("JoyButtonB");
                    return false;
                }

                bool backPressed =
                    ZInput.GetButtonDown("JoyButtonB") ||
                    ZInput.GetKeyDown(KeyCode.Escape) ||
                    Input.GetKeyDown(KeyCode.Escape);

                if (backPressed)
                {
                    VikingHubDialog.Instance?.HandleBackOrClose();
                    ZInput.ResetButtonStatus("JoyButtonB");
                    return false;
                }

                return false;
            }

            if (VikingHubDialog.WasClosedThisFrame)
            {
                return false;
            }

            if (ModConfig.ModEnabled.Value &&
                VikingHubRegistry.HasTabs &&
                ModConfig.HubToggleHotkey != null &&
                ModConfig.HubToggleHotkey.Value.IsDown() &&
                CanOpenHubWithHotkey())
            {
                VikingHubDialog.IsTransitioningInventory = true;
                try
                {
                    __instance.Hide();
                    __instance.GetComponent<Animator>()?.Update(10f);
                }
                finally
                {
                    VikingHubDialog.IsTransitioningInventory = false;
                }

                VikingHubRegistry.OpenHub();
                return false;
            }

            return true;
        }

        [HarmonyPatch(nameof(InventoryGui.Hide))]
        [HarmonyPostfix]
        public static void PostfixHide()
        {
            if (VikingHubDialog.IsTransitioningInventory) return;
            VikingHubDialog.ForceClose(playSound: false, reopenInventory: false);
        }

        [HarmonyPatch(nameof(InventoryGui.IsVisible))]
        [HarmonyPostfix]
        public static void PostfixIsVisible(ref bool __result)
        {
            if (VikingHubDialog.IsOpen || VikingHubDialog.WasClosedThisFrame)
            {
                __result = true;
            }
        }

        [HarmonyPatch(nameof(InventoryGui.IsSkillsPanelOpen), MethodType.Getter)]
        [HarmonyPostfix]
        public static void PostfixIsSkillsPanelOpen(ref bool __result)
        {
            if (VikingHubDialog.IsOpen)
            {
                __result = true;
            }
        }

        private static bool CanOpenHubWithHotkey()
        {
            Player localPlayer = Player.m_localPlayer;
            if (localPlayer == null || localPlayer.IsDead() || localPlayer.InCutscene() || localPlayer.IsTeleporting() || GameCamera.InFreeFly())
            {
                return false;
            }

            if (Chat.instance != null && Chat.instance.HasFocus()) return false;
            if (Console.IsVisible()) return false;
            if (Menu.IsVisible()) return false;
            if (TextInput.IsVisible()) return false;
            if (Minimap.InTextInput()) return false;
            if (Hud.instance != null && Hud.instance.m_buildUi != null && Hud.instance.m_buildUi.SearchFieldFocused) return false;
            if (TextViewer.instance != null && TextViewer.instance.IsVisible()) return false;
            if (StoreGui.IsVisible()) return false;
            if (IsTypingInInputField()) return false;

            return true;
        }

        private static bool IsTypingInInputField()
        {
            if (EventSystem.current == null) return false;
            GameObject selected = EventSystem.current.currentSelectedGameObject;
            if (selected == null) return false;

            var tmpInput = selected.GetComponent<TMP_InputField>();
            if (tmpInput != null && tmpInput.isFocused) return true;

            var legacyInput = selected.GetComponent<InputField>();
            if (legacyInput != null && legacyInput.isFocused) return true;

            return false;
        }
    }

    [HarmonyPatch(typeof(Game), nameof(Game.IsPaused))]
    public static class VikingHubPausePatch
    {
        private static readonly Func<bool>? s_canPause =
            AccessTools.MethodDelegate<Func<bool>>(AccessTools.DeclaredMethod(typeof(Game), "CanPause"));

        [HarmonyPostfix]
        public static void PostfixIsPaused(ref bool __result)
        {
            if (__result) return;
            if (ModConfig.PauseInSingleplayer == null || !ModConfig.PauseInSingleplayer.Value) return;
            if (!VikingHubDialog.IsOpen || Game.instance == null) return;

            if (s_canPause != null && s_canPause())
            {
                __result = true;
            }
        }
    }
}
