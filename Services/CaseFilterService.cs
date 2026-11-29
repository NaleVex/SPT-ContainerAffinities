using System.Collections.Generic;
using Comfort.Common;
using ContainerFilterLists.Data;
using EFT.HandBook;
using EFT.InventoryLogic;

namespace ContainerFilterLists.Services
{
    public static class CaseFilterService
    {
        public static bool CaseCanAcceptItem(CompoundItem caseItem, Item item)
        {
            if (caseItem?.Grids == null || item == null)
            {
                return false;
            }

            foreach (Grid grid in caseItem.Grids)
            {
                if (grid?.Filters == null)
                {
                    continue;
                }

                try
                {
                    if (grid.Filters.CheckItemFilter(item))
                    {
                        return true;
                    }
                }
                catch
                {
                    // Content-mod / missing template edge cases
                }
            }

            return false;
        }

        public static bool CaseCanAcceptHandbookNode(CompoundItem caseItem, HandbookNode node)
        {
            if (node?.Data == null || node.Data.Type != ENodeType.Item)
            {
                return false;
            }

            Item probe = null;
            try
            {
                probe = node.Data.Item;
            }
            catch
            {
                return false;
            }

            return probe != null && CaseCanAcceptItem(caseItem, probe);
        }

        public static bool Matches(string templateId, IReadOnlyDictionary<string, FilterNodeState> nodes)
        {
            if (string.IsNullOrEmpty(templateId) || nodes == null || nodes.Count == 0)
            {
                return false;
            }

            Handbook handbook = Singleton<Handbook>.Instance;
            if (handbook == null)
            {
                return false;
            }

            HandbookNode node;
            try
            {
                node = handbook[templateId];
            }
            catch
            {
                return false;
            }

            while (node != null)
            {
                if (nodes.TryGetValue(node.Id, out FilterNodeState state))
                {
                    return state == FilterNodeState.All;
                }

                node = node.Parent;
            }

            return false;
        }

        public static bool MatchesItem(Item item, CompoundItem caseItem, IReadOnlyDictionary<string, FilterNodeState> nodes)
        {
            if (item == null || caseItem == null)
            {
                return false;
            }

            if (!CaseCanAcceptItem(caseItem, item))
            {
                return false;
            }

            return Matches(item.TemplateId, nodes);
        }

        public static HashSet<string> GetEffectiveAllowSet(CompoundItem caseItem, IReadOnlyDictionary<string, FilterNodeState> nodes)
        {
            var result = new HashSet<string>();
            if (caseItem == null || nodes == null || nodes.Count == 0)
            {
                return result;
            }

            Handbook handbook = Singleton<Handbook>.Instance;
            if (handbook?.StructuredItems == null)
            {
                return result;
            }

            foreach (HandbookNode root in handbook.StructuredItems.Values)
            {
                CollectAllowSet(root, caseItem, nodes, result);
            }

            return result;
        }

        public static int GetAllowSetCount(CompoundItem caseItem, IReadOnlyDictionary<string, FilterNodeState> nodes)
        {
            return GetEffectiveAllowSet(caseItem, nodes).Count;
        }

        private static void CollectAllowSet(
            HandbookNode node,
            CompoundItem caseItem,
            IReadOnlyDictionary<string, FilterNodeState> nodes,
            HashSet<string> result)
        {
            if (node?.Data == null)
            {
                return;
            }

            try
            {
                if (node.Data.Type == ENodeType.Item
                    && Matches(node.Id, nodes)
                    && CaseCanAcceptHandbookNode(caseItem, node))
                {
                    result.Add(node.Id);
                }

                if (node.Children == null)
                {
                    return;
                }

                foreach (HandbookNode child in node.Children)
                {
                    CollectAllowSet(child, caseItem, nodes, result);
                }
            }
            catch
            {
                // Skip broken handbook nodes from removed content packs
            }
        }
    }
}
