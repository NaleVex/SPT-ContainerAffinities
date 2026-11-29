using BepInEx.Configuration;

namespace ContainerFilterLists.Config
{
    public sealed class ModConfig
    {
        public ConfigEntry<bool> Enabled { get; }
        public ConfigEntry<bool> ShowBadge { get; }
        public ConfigEntry<RouteModifierKey> RouteModifier { get; }
        public ConfigEntry<bool> FallbackFastMoveToStash { get; }

        public ModConfig(ConfigFile config)
        {
            Enabled = config.Bind(
                "General",
                "Enabled",
                true,
                "Enable FunApple-ContainerAffinities and modifier+RightClick routing.");

            ShowBadge = config.Bind(
                "UI",
                "ShowBadge",
                true,
                "Show filter icon and allow-set count on cases that have rules.");

            RouteModifier = config.Bind(
                "Hotkey",
                "RouteModifier",
                RouteModifierKey.Ctrl,
                "Modifier held with RightClick to route into matching filter cases. Plain RightClick always opens the context menu.");

            FallbackFastMoveToStash = config.Bind(
                "Hotkey",
                "FallbackFastMoveToStash",
                true,
                "When modifier+RightClick finds no matching filter case (character gear or mail rewards), run vanilla Ctrl+LeftClick fast-move into the stash (first free slot that fits).");
        }
    }
}
