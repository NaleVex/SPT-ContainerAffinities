using System.Collections.Generic;
using System.Reflection;
using ContainerFilterLists.Services;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using SPT.Reflection.Patching;

namespace ContainerFilterLists.Patches
{
    public sealed class StashShowPrunePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(SimpleStashPanel), nameof(SimpleStashPanel.Show));
        }

        [PatchPostfix]
        private static void Postfix(InventoryController inventoryController)
        {
            if (!Plugin.Settings.Enabled.Value)
            {
                return;
            }

            try
            {
                Plugin.Rules.PruneMissingHandbookNodes();

                InventoryController controller = inventoryController ?? InventoryLocator.GetInventoryController();
                Stash stash = InventoryLocator.GetStash(controller);
                if (stash?.Grids == null)
                {
                    return;
                }

                var existing = new HashSet<string>();
                foreach (Grid grid in stash.Grids)
                {
                    if (grid?.ContainedItems == null)
                    {
                        continue;
                    }

                    foreach (Item item in grid.ContainedItems.Keys)
                    {
                        if (item != null)
                        {
                            existing.Add(item.Id);
                            CollectNestedIds(item, existing);
                        }
                    }
                }

                Plugin.Rules.PruneMissingContainers(existing);
            }
            catch (System.Exception ex)
            {
                Plugin.Log?.LogWarning($"Rule prune on stash show failed: {ex.Message}");
            }
        }

        private static void CollectNestedIds(Item item, HashSet<string> ids)
        {
            if (!(item is CompoundItem compound) || compound.Grids == null)
            {
                return;
            }

            foreach (Grid grid in compound.Grids)
            {
                if (grid?.ContainedItems == null)
                {
                    continue;
                }

                foreach (Item child in grid.ContainedItems.Keys)
                {
                    if (child == null || !ids.Add(child.Id))
                    {
                        continue;
                    }

                    CollectNestedIds(child, ids);
                }
            }
        }
    }
}
