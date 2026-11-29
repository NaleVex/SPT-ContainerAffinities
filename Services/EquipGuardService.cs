using ContainerFilterLists.Data;
using Diz.LanguageExtensions;
using EFT.InventoryLogic;
using EFT.UI;

namespace ContainerFilterLists.Services
{
    public static class EquipGuardService
    {
        private static bool _dialogOpen;
        private static string _pendingItemId;
        private static ItemAddress _pendingAddress;
        private static ItemController _pendingController;

        public static bool ShouldBlockMove(Item item, ItemAddress to, ItemController controller, bool simulate)
        {
            if (!Plugin.Settings.Enabled.Value || item == null || to == null)
            {
                return false;
            }

            if (!Plugin.Rules.HasRules(item.Id))
            {
                return false;
            }

            InventoryController inventoryController = controller as InventoryController
                ?? InventoryLocator.GetInventoryController();
            InventoryEquipment equipment = InventoryLocator.GetEquipment(inventoryController);
            if (!InventoryLocator.IsEquipmentAddress(to, equipment))
            {
                return false;
            }

            // Allow simulation to fail soft; only prompt on real moves
            if (simulate)
            {
                return true;
            }

            if (_dialogOpen)
            {
                return true;
            }

            PromptClearAndMove(item, to, controller);
            return true;
        }

        public static bool IsPendingAllowed(Item item, ItemAddress to)
        {
            return item != null
                && _pendingItemId == item.Id
                && ReferenceEquals(_pendingAddress, to);
        }

        public static void AllowNextMoveWithoutPrompt(Item item, ItemAddress to, ItemController controller)
        {
            _pendingItemId = item?.Id;
            _pendingAddress = to;
            _pendingController = controller;
        }

        public static void ClearPending()
        {
            _pendingItemId = null;
            _pendingAddress = null;
            _pendingController = null;
        }

        private static void PromptClearAndMove(Item item, ItemAddress to, ItemController controller)
        {
            ItemUiContext ui = ItemUiContext.Instance;
            if (ui == null)
            {
                Plugin.Rules.Clear(item.Id);
                return;
            }

            _dialogOpen = true;
            string name = LocaleUtil.ItemShortName(item);

            ui.ShowMessageWindow(
                $"Taking \"{name}\" onto your character will clear its container affinities. Continue?",
                () =>
                {
                    _dialogOpen = false;
                    Plugin.Rules.Clear(item.Id);
                    AllowNextMoveWithoutPrompt(item, to, controller);
                    try
                    {
                        OperationResult<MoveResult> move = ItemManipulator.Move(item, to, controller, simulate: true);
                        if (move.Succeeded && move.Value != null && controller.CanExecute(move.Value))
                        {
                            controller.RunNetworkTransaction(move.Value);
                        }
                    }
                    catch (System.Exception ex)
                    {
                        Plugin.Log?.LogError($"Failed to move container after clearing filters: {ex}");
                    }
                    finally
                    {
                        ClearPending();
                    }
                },
                () =>
                {
                    _dialogOpen = false;
                    ClearPending();
                },
                "CONTAINER FILTER");
        }
    }
}
