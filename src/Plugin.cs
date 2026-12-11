using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using Jotunn.Managers;
using VikingLib.Combat.Telemetry;
using VikingLib.Configuration;
using VikingLib.Equipment;
using VikingLib.StatusEffects;
using VikingLib.UI.Auga;
using VikingLib.UI.Hub;

namespace VikingLib
{
    [BepInPlugin(ModGuid, ModName, ModVersion)]
    [BepInDependency(Jotunn.Main.ModGuid, BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency("randyknapp.mods.auga", BepInDependency.DependencyFlags.SoftDependency)]
    public class VikingLibPlugin : BaseUnityPlugin
    {
        public const string ModGuid = "com.digitalvikings.vikinglib";
        public const string ModName = "VikingLib";
        public const string ModVersion = "0.5.0";

        public static VikingLibPlugin Instance { get; private set; } = null!;
        public static ManualLogSource Log { get; internal set; } = null!;
        private Harmony _harmony = null!;

        private void Awake()
        {
            Instance = this;
            Log = Logger;
            Log.LogInfo($"{ModName} v{ModVersion} initializing...");

            // Initialize configuration
            ModConfig.Init(Config);

            // Apply Harmony patches
            _harmony = new Harmony(ModGuid);
            _harmony.PatchAll();

            // Initialize Auga UI bridge if present
            AugaUIBridge.Init(_harmony);

            // Register built-in Character Stats tab in the unified VikingHub
            VikingHubRegistry.RegisterTab(new CharacterStatsHubTab());

            // Initialize canonical status effects and equipment behavior bridge
            CanonicalStatusEffects.Init();
            EquipmentBehaviorBridge.Init();

            // Register in-game terminal debug commands
            CommandManager.Instance.AddConsoleCommand(new TraceConsoleCommand());
            CommandManager.Instance.AddConsoleCommand(new LogConsoleCommand());
            CommandManager.Instance.AddConsoleCommand(new ArmorConsoleCommand());
            CommandManager.Instance.AddConsoleCommand(new DumpAttacksConsoleCommand());
            CommandManager.Instance.AddConsoleCommand(new BuffTestConsoleCommand());
            CommandManager.Instance.AddConsoleCommand(new StatusEffectConsoleCommand());

            // Listen for server synchronization events
            HookJotunnSync();

            Log.LogInfo($"{ModName} v{ModVersion} loaded successfully. Combat pipeline and telemetry active.");
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void HookJotunnSync()
        {
            SynchronizationManager.OnConfigurationSynchronized += (sender, args) =>
            {
                Log.LogInfo("Server configuration synchronized successfully.");
            };
        }

        private void OnDestroy()
        {
            VikingHubDialog.ForceClose(playSound: false);
            VikingHubRegistry.UnregisterTab(CharacterStatsHubTab.TabId);
            _harmony?.UnpatchSelf();
        }
    }
}
