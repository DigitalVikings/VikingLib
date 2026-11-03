using HarmonyLib;

namespace VikingLib.Patches
{
    /// <summary>
    /// Ensures hover text word-wrapping is enabled on Hud.m_hoverName.
    /// Fixes text clipping and horizontal screen overflow under UI overhauls such as Project Auga,
    /// whose custom HUD prefab sets m_TextWrappingMode = NoWrap with Overflow mode.
    /// </summary>
    [HarmonyPatch(typeof(Hud), "Awake")]
    public static class HudHoverTextWrapPatch
    {
        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)]
        public static void Postfix(Hud __instance)
        {
            if (__instance.m_hoverName != null)
            {
#pragma warning disable CS0618
                __instance.m_hoverName.enableWordWrapping = true;
#pragma warning restore CS0618
            }
        }
    }
}
