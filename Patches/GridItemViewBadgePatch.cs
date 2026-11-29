using System.Reflection;
using ContainerFilterLists.UI;
using EFT.InventoryLogic;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using SPT.Reflection.Patching;

namespace ContainerFilterLists.Patches
{
    public sealed class GridItemViewBadgePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(GridItemView), nameof(GridItemView.NewGridItemView));
        }

        [PatchPostfix]
        private static void Postfix(GridItemView __instance, Item item)
        {
            if (!Plugin.Settings.Enabled.Value || !Plugin.Settings.ShowBadge.Value)
            {
                return;
            }

            try
            {
                FilterBadge.AttachOrUpdate(__instance, item);
            }
            catch (System.Exception ex)
            {
                Plugin.Log?.LogWarning($"Filter badge attach failed: {ex.Message}");
            }
        }
    }
}
