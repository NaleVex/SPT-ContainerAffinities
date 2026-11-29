using System.Reflection;
using ContainerFilterLists.Services;
using Diz.LanguageExtensions;
using EFT.InventoryLogic;
using HarmonyLib;
using SPT.Reflection.Patching;

namespace ContainerFilterLists.Patches
{
    public sealed class MoveToEquipmentPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(
                typeof(ItemManipulator),
                nameof(ItemManipulator.Move),
                new[] { typeof(Item), typeof(ItemAddress), typeof(ItemController), typeof(bool) });
        }

        [PatchPrefix]
        private static bool Prefix(
            Item item,
            ItemAddress to,
            ItemController itemController,
            bool simulate,
            ref OperationResult<MoveResult> __result)
        {
            if (!Plugin.Settings.Enabled.Value)
            {
                return true;
            }

            if (EquipGuardService.IsPendingAllowed(item, to))
            {
                return true;
            }

            if (!EquipGuardService.ShouldBlockMove(item, to, itemController, simulate))
            {
                return true;
            }

            __result = new StringError("Container filter clear required");
            return false;
        }
    }
}
