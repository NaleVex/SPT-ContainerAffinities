using BepInEx;
using BepInEx.Logging;
using ContainerFilterLists.Config;
using ContainerFilterLists.Data;
using ContainerFilterLists.Patches;
using ContainerFilterLists.UI;

namespace ContainerFilterLists
{
    [BepInPlugin(PluginInfo.Guid, PluginInfo.Name, PluginInfo.Version)]
    [BepInDependency("com.SPT.core", BepInDependency.DependencyFlags.HardDependency)]
    public class Plugin : BaseUnityPlugin
    {
        public static Plugin Instance { get; private set; }
        public static ManualLogSource Log { get; private set; }
        public static ModConfig Settings { get; private set; }
        public static RuleStore Rules { get; private set; }

        private void Awake()
        {
            Instance = this;
            Log = Logger;
            Settings = new ModConfig(Config);
            Rules = new RuleStore(BepInEx.Paths.ConfigPath);

            new ItemViewClickPatch().Enable();
            new GridItemViewBadgePatch().Enable();
            new ContextMenuInteractionsPatch().Enable();
            new MoveToEquipmentPatch().Enable();
            new StashShowPrunePatch().Enable();

            // Keep badges in sync without waiting for stash item views to recycle.
            Rules.Changed += FilterBadge.RefreshAllVisible;
            Settings.ShowBadge.SettingChanged += (_, __) => FilterBadge.RefreshAllVisible();
            Settings.Enabled.SettingChanged += (_, __) => FilterBadge.RefreshAllVisible();

            Log.LogInfo($"{PluginInfo.Name} v{PluginInfo.Version} loaded.");
        }

        private void OnGUI()
        {
            FilterEditorWindow.Draw();
        }
    }

    public static class PluginInfo
    {
        public const string Guid = "com.funapple.containeraffinities";
        public const string Name = "FunApple-ContainerAffinities";
        public const string Version = "1.0.1";
    }
}
