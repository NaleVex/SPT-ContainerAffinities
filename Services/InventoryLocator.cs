using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;

namespace ContainerFilterLists.Services
{
    public static class InventoryLocator
    {
        public static bool InRaid()
        {
            try
            {
                AbstractGame game = Singleton<AbstractGame>.Instance;
                return game != null && game.InRaid;
            }
            catch
            {
                return false;
            }
        }

        public static InventoryController GetInventoryController()
        {
            ItemUiContext ui = ItemUiContext.Instance;
            if (ui != null)
            {
                try
                {
                    var field = AccessTools.Field(typeof(ItemUiContext), "_inventoryController");
                    if (field?.GetValue(ui) is InventoryController fromUi)
                    {
                        return fromUi;
                    }
                }
                catch
                {
                    // ignored
                }
            }

            try
            {
                GameWorld world = Singleton<GameWorld>.Instance;
                if (world?.MainPlayer?.InventoryController is InventoryController ic)
                {
                    return ic;
                }
            }
            catch
            {
                // ignored
            }

            return null;
        }

        /// <summary>
        /// Active PMC profile id for the current client session (used to scope affinity rules).
        /// </summary>
        public static string GetActiveProfileId()
        {
            ItemUiContext ui = ItemUiContext.Instance;
            if (ui == null)
            {
                return null;
            }

            try
            {
                Profile sessionProfile = ui.ClientSession?.Profile;
                if (sessionProfile != null && !string.IsNullOrEmpty(sessionProfile.Id))
                {
                    return sessionProfile.Id;
                }
            }
            catch
            {
                // ignored
            }

            try
            {
                var field = AccessTools.Field(typeof(ItemUiContext), "_profile");
                if (field?.GetValue(ui) is Profile profile && !string.IsNullOrEmpty(profile.Id))
                {
                    return profile.Id;
                }
            }
            catch
            {
                // ignored
            }

            return null;
        }

        public static Stash GetStash(InventoryController controller)
        {
            return controller?.Inventory?.Stash;
        }

        public static InventoryEquipment GetEquipment(InventoryController controller)
        {
            return controller?.Inventory?.Equipment;
        }

        public static bool IsCaseContainer(Item item)
        {
            if (!(item is CompoundItem compound))
            {
                return false;
            }

            if (item is Stash || item is InventoryEquipment)
            {
                return false;
            }

            // SortingTable exists in some builds; detect by name to stay resilient
            string typeName = item.GetType().Name;
            if (typeName.IndexOf("SortingTable", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }

            return compound.Grids != null && compound.Grids.Length > 0;
        }

        public static bool IsDirectChildOfStash(Item item, Stash stash)
        {
            if (item == null || stash == null || item.Parent == null)
            {
                return false;
            }

            return item.Parent.Container?.ParentItem == stash;
        }

        public static bool IsUnderEquipment(Item item, InventoryEquipment equipment)
        {
            if (item == null || equipment == null)
            {
                return false;
            }

            try
            {
                return item == equipment || item.IsChildOf(equipment);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// True when the item sits inside a filter-ruled case (walks parents until stash/equipment).
        /// Backpacks, rigs, pockets, and other unruled grid containers do NOT count — those are
        /// valid Ctrl+RightClick sources.
        /// </summary>
        public static bool IsNestedInRuledCase(Item item, Stash stash, InventoryEquipment equipment)
        {
            if (item?.Parent?.Container?.ParentItem == null)
            {
                return false;
            }

            Item current = item.Parent.Container.ParentItem;
            int guard = 0;
            while (current != null && guard++ < 64)
            {
                if (current == stash || current == equipment)
                {
                    return false;
                }

                if (IsCaseContainer(current) && global::ContainerFilterLists.Plugin.Rules.HasRules(current.Id))
                {
                    return true;
                }

                current = current.Parent?.Container?.ParentItem;
            }

            return false;
        }

        public static bool IsUnderStash(Item item, Stash stash)
        {
            if (item == null || stash == null)
            {
                return false;
            }

            try
            {
                return item == stash || item.IsChildOf(stash);
            }
            catch
            {
                return false;
            }
        }

        public static bool IsEquipmentAddress(ItemAddress address, InventoryEquipment equipment)
        {
            if (address?.Container?.ParentItem == null || equipment == null)
            {
                return false;
            }

            Item parent = address.Container.ParentItem;
            return parent == equipment || parent.IsChildOf(equipment);
        }
    }
}
