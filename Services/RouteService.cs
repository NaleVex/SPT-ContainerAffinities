using System.Collections.Generic;
using System.Linq;
using Comfort.Common;
using ContainerFilterLists.Data;
using Diz.LanguageExtensions;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using UnityEngine;

namespace ContainerFilterLists.Services
{
    public static class RouteService
    {
        public enum RouteSource
        {
            Ineligible,
            Character,
            StashLoose,
            RewardsMail
        }

        public static RouteSource ClassifySource(Item item, InventoryController controller, RouteContextKind contextKind)
        {
            if (item == null || controller == null)
            {
                return RouteSource.Ineligible;
            }

            if (contextKind == RouteContextKind.RewardsMail)
            {
                return RouteSource.RewardsMail;
            }

            Stash stash = InventoryLocator.GetStash(controller);
            InventoryEquipment equipment = InventoryLocator.GetEquipment(controller);

            // Don't route the ruled case containers themselves via this hotkey.
            if (InventoryLocator.IsCaseContainer(item) && Plugin.Rules.HasRules(item.Id))
            {
                return RouteSource.Ineligible;
            }

            // Pockets / vest / backpack / secure container on the PMC — including items in those grids.
            if (equipment != null && InventoryLocator.IsUnderEquipment(item, equipment))
            {
                return RouteSource.Character;
            }

            // Loose stash items, and items inside unruled stash containers (open backpack in stash, etc.).
            if (stash != null && InventoryLocator.IsUnderStash(item, stash))
            {
                return RouteSource.StashLoose;
            }

            return RouteSource.Ineligible;
        }

        public static bool TryRoute(ItemView itemView, ItemController itemController)
        {
            if (!Plugin.Settings.Enabled.Value || InventoryLocator.InRaid())
            {
                return false;
            }

            RouteContextKind contextKind = RouteAvailability.GetContextKind(itemView, itemController);
            if (contextKind == RouteContextKind.None)
            {
                return false;
            }

            Item item = itemView?.Item;
            ItemContext itemContext = itemView?.ItemContext;
            if (item == null || itemContext == null || itemController == null)
            {
                return false;
            }

            // Always resolve the player's inventory controller for stash case lookup.
            InventoryController inventoryController = InventoryLocator.GetInventoryController()
                ?? itemController as InventoryController;
            if (inventoryController == null)
            {
                return false;
            }

            RouteSource source = ClassifySource(item, inventoryController, contextKind);
            if (source == RouteSource.Ineligible)
            {
                // Valid inventory context but this item isn't a route source — consume click, no-op.
                return true;
            }

            try
            {
                // Move executor: for mail rewards use the view's controller (mail-capable);
                // stash case targets still come from the player inventory controller.
                ItemController moveController = itemController;
                if (TryMoveIntoMatchingCase(item, inventoryController, moveController))
                {
                    return true;
                }

                // Optional vanilla Ctrl+LMB fast-move when no filter case matched.
                if (Plugin.Settings.FallbackFastMoveToStash.Value
                    && (source == RouteSource.Character || source == RouteSource.RewardsMail))
                {
                    // Character: force stash side. Mail rewards: default path (Mail owner
                    // already gets IgnoreItemParent → transfer-panel stash / root).
                    bool forceStash = source == RouteSource.Character;
                    return TryVanillaQuickMoveToStash(itemContext, itemController, forceStash);
                }

                // No matching case (or fallback off): no-op.
            }
            catch (System.Exception ex)
            {
                Plugin.Log?.LogError($"Route move failed: {ex}");
                return true;
            }

            return true;
        }

        private static bool TryMoveIntoMatchingCase(Item item, InventoryController inventoryController, ItemController itemController)
        {
            Stash stash = InventoryLocator.GetStash(inventoryController);
            if (stash?.Grids == null || item == null || itemController == null)
            {
                return false;
            }

            bool anySuccess = false;
            string sound = item.ItemSound;

            foreach (CompoundItem caseItem in EnumerateRuledCasesInOrder(stash))
            {
                if (item == null || item.StackObjectsCount <= 0 || item.CurrentAddress == null)
                {
                    break;
                }

                try
                {
                    IReadOnlyDictionary<string, FilterNodeState> nodes = Plugin.Rules.GetNodes(caseItem.Id);
                    if (!CaseFilterService.MatchesItem(item, caseItem, nodes))
                    {
                        continue;
                    }

                    // Never move an item into the case it already belongs to, or into one of its children.
                    if (item == caseItem || item.IsChildOf(caseItem) || caseItem.IsChildOf(item))
                    {
                        continue;
                    }

                    // 1) Fill existing stacks first (partial merges allowed).
                    int stackGuard = 0;
                    while (item != null
                        && item.StackObjectsCount > 0
                        && item.CurrentAddress != null
                        && item.StackMaxSize > 1
                        && stackGuard++ < 64)
                    {
                        if (!TryStackOnceIntoCase(item, caseItem, itemController))
                        {
                            break;
                        }

                        anySuccess = true;
                    }

                    if (item == null || item.StackObjectsCount <= 0 || item.CurrentAddress == null)
                    {
                        PlayMoveSound(sound);
                        return true;
                    }

                    // 2) Remaining stack → first free slot in this case.
                    if (TryMoveToFreeSlotInCase(item, caseItem, itemController))
                    {
                        PlayMoveSound(sound);
                        return true;
                    }

                    // Leftovers stay on the source item; try the next matching case.
                }
                catch (System.Exception ex)
                {
                    Plugin.Log?.LogWarning($"Skip case route for {caseItem?.Id}: {ex.Message}");
                }
            }

            if (anySuccess)
            {
                PlayMoveSound(sound);
            }

            return anySuccess;
        }

        /// <summary>
        /// Merge/transfer into one compatible non-full stack in the case.
        /// Prefers a stack that can take the whole source; otherwise any stack with room (≥1).
        /// </summary>
        private static bool TryStackOnceIntoCase(Item item, CompoundItem caseItem, ItemController itemController)
        {
            if (item == null || caseItem?.Grids == null || item.StackMaxSize <= 1)
            {
                return false;
            }

            Item target = FindMergeTarget(caseItem, item, item.StackObjectsCount)
                ?? FindMergeTarget(caseItem, item, minimumSpace: 1);
            if (target == null)
            {
                return false;
            }

            OperationResult<ITransferOrMergeResult> merge = ItemManipulator.TransferOrMerge(
                item,
                target,
                itemController,
                simulate: true);

            if (merge.Failed || merge.Value == null || !itemController.CanExecute(merge.Value))
            {
                return false;
            }

            itemController.RunNetworkTransaction(merge.Value);
            return true;
        }

        private static bool TryMoveToFreeSlotInCase(Item item, CompoundItem caseItem, ItemController itemController)
        {
            GridItemAddress address = FindLocationInCase(caseItem, item);
            if (address == null)
            {
                return false;
            }

            OperationResult<MoveResult> move = ItemManipulator.Move(item, address, itemController, simulate: true);
            if (move.Failed || move.Value == null || !itemController.CanExecute(move.Value))
            {
                return false;
            }

            itemController.RunNetworkTransaction(move.Value);
            return true;
        }

        private static Item FindMergeTarget(CompoundItem caseItem, Item item, int minimumSpace)
        {
            if (caseItem?.Grids == null || item == null || minimumSpace <= 0)
            {
                return null;
            }

            foreach (Grid grid in caseItem.Grids)
            {
                if (grid?.ContainedItems == null)
                {
                    continue;
                }

                foreach (KeyValuePair<Item, LocationInGrid> pair in grid.ContainedItems
                    .OrderBy(p => p.Value.y)
                    .ThenBy(p => p.Value.x))
                {
                    Item candidate = pair.Key;
                    if (candidate == null || candidate == item)
                    {
                        continue;
                    }

                    if (candidate.TemplateId != item.TemplateId)
                    {
                        continue;
                    }

                    // Vanilla stack rules: FIR stacks only with FIR.
                    if (candidate.SpawnedInSession != item.SpawnedInSession)
                    {
                        continue;
                    }

                    int free = candidate.StackMaxSize - candidate.StackObjectsCount;
                    if (free >= minimumSpace)
                    {
                        return candidate;
                    }
                }
            }

            return null;
        }

        private static void PlayMoveSound(string sound)
        {
            if (string.IsNullOrEmpty(sound))
            {
                return;
            }

            try
            {
                Singleton<GUISounds>.Instance.PlayItemSound(sound, EInventorySoundType.pickup);
            }
            catch
            {
                // ignore sound failures
            }
        }

        private static bool TryVanillaQuickMoveToStash(
            ItemContext itemContext,
            ItemController itemController,
            bool forcePutInStash)
        {
            ItemUiContext ui = ItemUiContext.Instance;
            if (ui == null || itemContext == null || itemController == null)
            {
                return true;
            }

            try
            {
                OperationResult result = ui.QuickFindAppropriatePlace(
                    itemContext,
                    itemController,
                    forcePutInStash,
                    displayWarnings: false,
                    simulate: true);

                if (result.Failed || result.Value == null || !itemController.CanExecute(result.Value))
                {
                    return true;
                }

                Item item = itemContext.Item;
                string sound = item?.ItemSound;
                itemController.RunNetworkTransaction(result.Value);
                if (!string.IsNullOrEmpty(sound))
                {
                    try
                    {
                        Singleton<GUISounds>.Instance.PlayItemSound(sound, EInventorySoundType.pickup);
                    }
                    catch
                    {
                        // ignore
                    }
                }
            }
            catch (System.Exception ex)
            {
                Plugin.Log?.LogWarning($"Vanilla fast-move fallback failed: {ex.Message}");
            }

            return true;
        }

        public static IEnumerable<CompoundItem> EnumerateRuledCasesInOrder(Stash stash)
        {
            var orderedCases = new List<CompoundItem>();
            var visited = new HashSet<string>();

            foreach (Item directChild in EnumerateCompoundChildrenInGridOrder(stash))
            {
                if (!(directChild is CompoundItem compound))
                {
                    continue;
                }

                CollectRuledCasesDepthFirst(compound, orderedCases, visited);
            }

            return orderedCases;
        }

        private static void CollectRuledCasesDepthFirst(
            CompoundItem root,
            List<CompoundItem> output,
            HashSet<string> visited)
        {
            if (root == null || string.IsNullOrEmpty(root.Id) || !visited.Add(root.Id))
            {
                return;
            }

            if (InventoryLocator.IsCaseContainer(root) && Plugin.Rules.HasRules(root.Id))
            {
                output.Add(root);
            }

            foreach (Item child in EnumerateCompoundChildrenInGridOrder(root))
            {
                if (child is CompoundItem nested)
                {
                    CollectRuledCasesDepthFirst(nested, output, visited);
                }
            }
        }

        private static IEnumerable<Item> EnumerateCompoundChildrenInGridOrder(CompoundItem compound)
        {
            if (compound?.Grids == null)
            {
                yield break;
            }

            foreach (Grid grid in compound.Grids)
            {
                if (grid?.ContainedItems == null)
                {
                    continue;
                }

                var orderedItems = grid.ContainedItems
                    .OrderBy(pair => pair.Value.y)
                    .ThenBy(pair => pair.Value.x)
                    .Select(pair => pair.Key);

                foreach (Item item in orderedItems)
                {
                    if (item != null)
                    {
                        yield return item;
                    }
                }
            }
        }

        private static GridItemAddress FindLocationInCase(CompoundItem caseItem, Item item)
        {
            if (caseItem?.Grids == null)
            {
                return null;
            }

            foreach (Grid grid in caseItem.Grids)
            {
                try
                {
                    GridItemAddress address = grid.FindLocationForItem(item);
                    if (address != null)
                    {
                        return address;
                    }
                }
                catch
                {
                    // ignore
                }
            }

            return null;
        }
    }
}
