using System.Reflection;
using ContainerFilterLists.Config;
using ContainerFilterLists.Services;
using EFT.InventoryLogic;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using SPT.Reflection.Patching;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ContainerFilterLists.Patches
{
    public sealed class ItemViewClickPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemView), nameof(ItemView.OnClick));
        }

        [PatchPrefix]
        private static bool Prefix(ItemView __instance, PointerEventData.InputButton button)
        {
            if (!Plugin.Settings.Enabled.Value)
            {
                return true;
            }

            if (button != PointerEventData.InputButton.Right)
            {
                return true;
            }

            // Always require a modifier so plain RightClick keeps the context menu.
            if (!IsRouteModifierHeld())
            {
                return true;
            }

            ItemController itemController = null;
            try
            {
                itemController = AccessTools.Field(typeof(ItemView), "ItemController")?.GetValue(__instance) as ItemController;
            }
            catch
            {
                return true;
            }

            // Trader / raid / other non-route UIs — do not intercept.
            // Inventory + mail rewards transfer are allowed by RouteAvailability.
            if (!RouteAvailability.CanRoute(__instance, itemController))
            {
                return true;
            }

            try
            {
                RouteService.TryRoute(__instance, itemController);
            }
            catch (System.Exception ex)
            {
                Plugin.Log?.LogError($"Modifier+RightClick route failed: {ex}");
            }

            // Handled by our router — skip ShowContextMenu
            return false;
        }

        private static bool IsRouteModifierHeld()
        {
            switch (Plugin.Settings.RouteModifier.Value)
            {
                case RouteModifierKey.Alt:
                    return Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
                case RouteModifierKey.Shift:
                    return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                case RouteModifierKey.Ctrl:
                default:
                    return Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            }
        }
    }
}
