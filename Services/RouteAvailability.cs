using System;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using HarmonyLib;

namespace ContainerFilterLists.Services
{
    public enum RouteContextKind
    {
        None,
        Inventory,
        RewardsMail
    }

    public static class RouteAvailability
    {
        private static readonly EItemUiContextType[] InventoryUiContexts =
        {
            EItemUiContextType.InventoryScreen,
            EItemUiContextType.ScavengerInventoryScreen
        };

        private static readonly EItemViewType[] InventoryViewTypes =
        {
            EItemViewType.Inventory,
            EItemViewType.ScavInventory,
            EItemViewType.InventoryWithoutDiscard
        };

        private static readonly EOwnerType[] AlwaysBannedOwners =
        {
            EOwnerType.Trader,
            EOwnerType.RagFair,
            EOwnerType.RagFairRequirement,
            EOwnerType.HideoutProduction,
            EOwnerType.HideoutUpgrade,
            EOwnerType.ScavCase,
            EOwnerType.ExfilPoint
        };

        public static bool CanRoute(ItemView itemView, ItemController itemController)
        {
            return GetContextKind(itemView, itemController) != RouteContextKind.None;
        }

        public static RouteContextKind GetContextKind(ItemView itemView, ItemController itemController)
        {
            try
            {
                if (itemView == null || itemController == null || InventoryLocator.InRaid())
                {
                    return RouteContextKind.None;
                }

                ItemUiContext ui = ItemUiContext.Instance;
                if (ui == null)
                {
                    return RouteContextKind.None;
                }

                ItemContext itemContext = itemView.ItemContext;
                Item item = itemView.Item;
                if (itemContext == null || item == null || item.CurrentAddress == null)
                {
                    return RouteContextKind.None;
                }

                string contextTypeName = itemContext.GetType().Name;

                // Explicitly block trading / quest editor style contexts.
                if (contextTypeName.IndexOf("Trading", StringComparison.OrdinalIgnoreCase) >= 0
                    || (contextTypeName.IndexOf("Quest", StringComparison.OrdinalIgnoreCase) >= 0
                        && contextTypeName.IndexOf("Mail", StringComparison.OrdinalIgnoreCase) < 0))
                {
                    return RouteContextKind.None;
                }

                EOwnerType? ownerType = TryGetOwnerType(item);
                if (ownerType == null || IsAlwaysBanned(ownerType.Value))
                {
                    return RouteContextKind.None;
                }

                // Mail rewards / transfer screen (message attachments).
                if (ui.ContextType == EItemUiContextType.TransferItemsScreen
                    || contextTypeName.IndexOf("Mail", StringComparison.OrdinalIgnoreCase) >= 0
                    || ownerType == EOwnerType.Mail)
                {
                    // Only allow the mail-rewards transfer flow, not random transfer UIs.
                    if (ownerType != EOwnerType.Mail
                        && contextTypeName.IndexOf("Mail", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        return RouteContextKind.None;
                    }

                    return RouteContextKind.RewardsMail;
                }

                if (!IsInventoryUiContext(ui.ContextType))
                {
                    return RouteContextKind.None;
                }

                EItemViewType viewType = GetViewType(itemContext);
                if (!IsInventoryViewType(viewType))
                {
                    return RouteContextKind.None;
                }

                if (ownerType != EOwnerType.Profile)
                {
                    return RouteContextKind.None;
                }

                InventoryController inventoryController = itemController as InventoryController
                    ?? InventoryLocator.GetInventoryController();
                if (inventoryController == null)
                {
                    return RouteContextKind.None;
                }

                Stash stash = InventoryLocator.GetStash(inventoryController);
                InventoryEquipment equipment = InventoryLocator.GetEquipment(inventoryController);
                bool underStash = stash != null && InventoryLocator.IsUnderStash(item, stash);
                bool underEquipment = equipment != null && InventoryLocator.IsUnderEquipment(item, equipment);
                if (!underStash && !underEquipment)
                {
                    return RouteContextKind.None;
                }

                return RouteContextKind.Inventory;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"Route availability check failed: {ex.Message}");
                return RouteContextKind.None;
            }
        }

        private static bool IsInventoryUiContext(EItemUiContextType contextType)
        {
            for (int i = 0; i < InventoryUiContexts.Length; i++)
            {
                if (InventoryUiContexts[i] == contextType)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsInventoryViewType(EItemViewType viewType)
        {
            for (int i = 0; i < InventoryViewTypes.Length; i++)
            {
                if (InventoryViewTypes[i] == viewType)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsAlwaysBanned(EOwnerType ownerType)
        {
            for (int i = 0; i < AlwaysBannedOwners.Length; i++)
            {
                if (AlwaysBannedOwners[i] == ownerType)
                {
                    return true;
                }
            }

            return false;
        }

        private static EItemViewType GetViewType(ItemContext itemContext)
        {
            try
            {
                var field = AccessTools.Field(itemContext.GetType(), "ViewType")
                    ?? AccessTools.Field(typeof(ItemContext), "ViewType");
                if (field != null)
                {
                    return (EItemViewType)field.GetValue(itemContext);
                }
            }
            catch
            {
                // ignored
            }

            return EItemViewType.Empty;
        }

        private static EOwnerType? TryGetOwnerType(Item item)
        {
            try
            {
                IItemOwner owner = item.Parent?.GetOwner();
                return owner?.OwnerType;
            }
            catch
            {
                return null;
            }
        }
    }
}
