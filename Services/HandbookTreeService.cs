using System;
using System.Collections.Generic;
using System.Linq;
using Comfort.Common;
using ContainerFilterLists.Data;
using EFT.HandBook;
using EFT.InventoryLogic;

namespace ContainerFilterLists.Services
{
    public sealed class FilterTreeNode
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string SearchText { get; set; }
        public bool IsItem { get; set; }
        public FilterDisplayState Display { get; set; }
        public FilterTreeNode Parent { get; set; }
        public List<FilterTreeNode> Children { get; set; } = new List<FilterTreeNode>();
        public bool Expanded { get; set; }

        /// <summary>Cached: node or any descendant matches current search query.</summary>
        public bool SearchHit { get; set; }
    }

    public static class HandbookTreeService
    {
        private static readonly Dictionary<string, List<FilterTreeNode>> StructureCache =
            new Dictionary<string, List<FilterTreeNode>>();

        public static void ClearStructureCache()
        {
            StructureCache.Clear();
        }

        /// <summary>
        /// Build (or reuse) the case-accept handbook tree. Expensive once per case template.
        /// Display states are applied separately via <see cref="ApplyDisplayStates"/>.
        /// </summary>
        public static List<FilterTreeNode> GetOrBuildStructure(CompoundItem caseItem)
        {
            if (caseItem == null)
            {
                return new List<FilterTreeNode>();
            }

            string cacheKey = caseItem.TemplateId;
            if (StructureCache.TryGetValue(cacheKey, out List<FilterTreeNode> cached))
            {
                return CloneTree(cached);
            }

            List<FilterTreeNode> built = BuildStructure(caseItem);
            StructureCache[cacheKey] = built;
            return CloneTree(built);
        }

        public static void ApplyDisplayStates(List<FilterTreeNode> roots, IReadOnlyDictionary<string, FilterNodeState> nodes)
        {
            if (roots == null)
            {
                return;
            }

            IReadOnlyDictionary<string, FilterNodeState> safe = nodes ?? new Dictionary<string, FilterNodeState>();
            foreach (FilterTreeNode root in roots)
            {
                ApplyDisplayRecursive(root, safe, ancestorHasAll: false);
            }
        }

        public static void ToggleNode(Dictionary<string, FilterNodeState> nodes, FilterTreeNode node)
        {
            if (nodes == null || node == null)
            {
                return;
            }

            switch (node.Display)
            {
                case FilterDisplayState.ActiveByParent:
                    // Breaking out of a parent All: keep other blue (by-parent) siblings
                    // as explicit green All, then mark this node None → parent shows Specific.
                    MaterializeOtherActiveByParentAsAll(nodes, node);
                    ClearDescendantRules(nodes, node);
                    nodes[node.Id] = FilterNodeState.None;
                    break;

                case FilterDisplayState.None:
                    ClearDescendantRules(nodes, node);
                    nodes[node.Id] = FilterNodeState.All;
                    break;

                case FilterDisplayState.All:
                case FilterDisplayState.Specific:
                    ClearDescendantRules(nodes, node);
                    if (HasAncestorAll(node, nodes))
                    {
                        nodes[node.Id] = FilterNodeState.None;
                    }
                    else
                    {
                        nodes.Remove(node.Id);
                    }
                    break;
            }
        }

        /// <summary>Individual items currently matching the search (SearchHit) — not groups.</summary>
        public static List<FilterTreeNode> CollectVisibleItems(List<FilterTreeNode> roots)
        {
            var result = new List<FilterTreeNode>();
            if (roots == null)
            {
                return result;
            }

            foreach (FilterTreeNode root in roots)
            {
                CollectVisibleItemsRecursive(root, result);
            }

            return result;
        }

        private static void CollectVisibleItemsRecursive(FilterTreeNode node, List<FilterTreeNode> output)
        {
            if (node == null || !node.SearchHit)
            {
                return;
            }

            if (node.IsItem)
            {
                output.Add(node);
            }

            if (node.Children == null)
            {
                return;
            }

            foreach (FilterTreeNode child in node.Children)
            {
                CollectVisibleItemsRecursive(child, output);
            }
        }

        public static bool IsDisplayOn(FilterDisplayState state)
        {
            return state == FilterDisplayState.All
                || state == FilterDisplayState.Specific
                || state == FilterDisplayState.ActiveByParent;
        }

        public static bool AreAllOn(List<FilterTreeNode> items)
        {
            if (items == null || items.Count == 0)
            {
                return false;
            }

            foreach (FilterTreeNode item in items)
            {
                if (!IsDisplayOn(item.Display))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Bulk set the given items on/off using the same per-item rules as a single click
        /// (inherited blue items become explicit green when a sibling is turned off).
        /// </summary>
        public static void SetItemsOn(
            Dictionary<string, FilterNodeState> nodes,
            List<FilterTreeNode> roots,
            List<FilterTreeNode> items,
            bool on)
        {
            if (nodes == null || items == null || items.Count == 0)
            {
                return;
            }

            foreach (FilterTreeNode item in items)
            {
                bool isOn = IsDisplayOn(item.Display);
                if (isOn == on)
                {
                    continue;
                }

                bool wasInherited = item.Display == FilterDisplayState.ActiveByParent;
                ToggleNode(nodes, item);

                // Breaking out of an inherited All re-materializes siblings → refresh displays.
                if (!on && wasInherited)
                {
                    ApplyDisplayStates(roots, nodes);
                }
            }
        }

        /// <summary>
        /// Under the nearest All ancestor, promote every other ActiveByParent branch to
        /// explicit All so only the toggled node leaves the inherited selection.
        /// </summary>
        private static void MaterializeOtherActiveByParentAsAll(
            Dictionary<string, FilterNodeState> nodes,
            FilterTreeNode toggled)
        {
            FilterTreeNode allAncestor = FindNearestAllAncestor(toggled, nodes);
            if (allAncestor == null)
            {
                return;
            }

            MaterializeBranchesAsAllExcept(allAncestor, toggled, nodes);
        }

        private static FilterTreeNode FindNearestAllAncestor(
            FilterTreeNode node,
            IReadOnlyDictionary<string, FilterNodeState> nodes)
        {
            FilterTreeNode parent = node?.Parent;
            while (parent != null)
            {
                if (nodes.TryGetValue(parent.Id, out FilterNodeState state)
                    && state == FilterNodeState.All)
                {
                    return parent;
                }

                parent = parent.Parent;
            }

            return null;
        }

        private static void MaterializeBranchesAsAllExcept(
            FilterTreeNode current,
            FilterTreeNode except,
            Dictionary<string, FilterNodeState> nodes)
        {
            if (current?.Children == null)
            {
                return;
            }

            foreach (FilterTreeNode child in current.Children)
            {
                if (child == except)
                {
                    continue;
                }

                if (IsAncestorOf(child, except))
                {
                    // On the path down to the toggled node — materialize its siblings below.
                    MaterializeBranchesAsAllExcept(child, except, nodes);
                    continue;
                }

                // Was inherited ActiveByParent under the All ancestor → explicit All.
                nodes[child.Id] = FilterNodeState.All;
                ClearDescendantRules(nodes, child);
            }
        }

        private static bool IsAncestorOf(FilterTreeNode possibleAncestor, FilterTreeNode node)
        {
            FilterTreeNode current = node?.Parent;
            while (current != null)
            {
                if (current == possibleAncestor)
                {
                    return true;
                }

                current = current.Parent;
            }

            return false;
        }

        public static void MarkSearchHits(List<FilterTreeNode> roots, string query)
        {
            if (roots == null)
            {
                return;
            }

            string q = string.IsNullOrWhiteSpace(query) ? null : query.Trim();
            foreach (FilterTreeNode root in roots)
            {
                MarkSearchRecursive(root, q);
            }
        }

        private static bool MarkSearchRecursive(FilterTreeNode node, string query)
        {
            bool self = false;
            if (query == null)
            {
                self = true;
            }
            else
            {
                string haystack = string.IsNullOrEmpty(node.SearchText) ? node.Name : node.SearchText;
                self = !string.IsNullOrEmpty(haystack)
                    && haystack.IndexOf(query, System.StringComparison.OrdinalIgnoreCase) >= 0;
            }

            bool childHit = false;
            if (node.Children != null)
            {
                foreach (FilterTreeNode child in node.Children)
                {
                    if (MarkSearchRecursive(child, query))
                    {
                        childHit = true;
                    }
                }
            }

            node.SearchHit = query == null || self || childHit;
            return node.SearchHit;
        }

        private static List<FilterTreeNode> BuildStructure(CompoundItem caseItem)
        {
            var result = new List<FilterTreeNode>();
            Handbook handbook = Singleton<Handbook>.Instance;
            if (handbook?.StructuredItems == null || caseItem == null)
            {
                return result;
            }

            // Precompute accept set once — avoids repeated CheckItemFilter walks.
            HashSet<string> accepted = BuildAcceptedTemplateSet(caseItem, handbook);

            foreach (HandbookNode root in handbook.StructuredItems.Values.OrderBy(n => n.Data?.Name ?? n.Id))
            {
                FilterTreeNode built = BuildStructureNode(root, accepted, parent: null);
                if (built != null)
                {
                    result.Add(built);
                }
            }

            return result;
        }

        private static HashSet<string> BuildAcceptedTemplateSet(CompoundItem caseItem, Handbook handbook)
        {
            var set = new HashSet<string>();
            foreach (HandbookNode root in handbook.StructuredItems.Values)
            {
                CollectAccepted(root, caseItem, set);
            }

            return set;
        }

        private static void CollectAccepted(HandbookNode node, CompoundItem caseItem, HashSet<string> set)
        {
            if (node?.Data == null || IsExcludedFromEditor(node))
            {
                return;
            }

            if (node.Data.Type == ENodeType.Item && CaseFilterService.CaseCanAcceptHandbookNode(caseItem, node))
            {
                set.Add(node.Id);
            }

            if (node.Children == null)
            {
                return;
            }

            foreach (HandbookNode child in node.Children)
            {
                CollectAccepted(child, caseItem, set);
            }
        }

        /// <summary>
        /// Hide built-in / locked insert categories and their children (e.g. aramid soft plates).
        /// These are handbook-only "hidden" groups that are not useful for case affinities.
        /// </summary>
        private static bool IsExcludedFromEditor(HandbookNode node)
        {
            HandbookNode current = node;
            int guard = 0;
            while (current != null && guard++ < 64)
            {
                if (IsHiddenHandbookCategory(current))
                {
                    return true;
                }

                current = current.Parent;
            }

            return false;
        }

        private static bool IsHiddenHandbookCategory(HandbookNode node)
        {
            if (node?.Data == null || node.Data.Type != ENodeType.Category)
            {
                return false;
            }

            // Built-in armor inserts category ("Встроенные пластины (скрыто)").
            if (string.Equals(node.Id, "6564b96a189fe36f356d177c", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            string name = LocaleUtil.HandbookNodeName(node);
            if (string.IsNullOrWhiteSpace(name) || string.Equals(name, node.Id, StringComparison.Ordinal))
            {
                return true;
            }

            if (LooksLikeMongoId(name))
            {
                return true;
            }

            if (name.IndexOf("(скрыто)", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("(hidden)", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            return false;
        }

        private static bool LooksLikeMongoId(string text)
        {
            if (text == null || text.Length != 24)
            {
                return false;
            }

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                bool hex = (c >= '0' && c <= '9')
                    || (c >= 'a' && c <= 'f')
                    || (c >= 'A' && c <= 'F');
                if (!hex)
                {
                    return false;
                }
            }

            return true;
        }

        private static FilterTreeNode BuildStructureNode(HandbookNode node, HashSet<string> accepted, FilterTreeNode parent)
        {
            if (node?.Data == null || IsExcludedFromEditor(node))
            {
                return null;
            }

            bool selfRelevant = node.Data.Type == ENodeType.Item && accepted.Contains(node.Id);
            var childTrees = new List<FilterTreeNode>();

            if (node.Children != null)
            {
                foreach (HandbookNode child in node.Children.OrderBy(c => c.Data?.Name ?? c.Id))
                {
                    FilterTreeNode childTree = BuildStructureNode(child, accepted, parent: null);
                    if (childTree != null)
                    {
                        childTrees.Add(childTree);
                    }
                }
            }

            if (!selfRelevant && childTrees.Count == 0)
            {
                return null;
            }

            string name = LocaleUtil.HandbookNodeName(node);
            if (string.IsNullOrEmpty(name))
            {
                name = node.Id;
            }

            var result = new FilterTreeNode
            {
                Id = node.Id,
                Name = name,
                SearchText = LocaleUtil.HandbookNodeSearchText(node),
                IsItem = node.Data.Type == ENodeType.Item,
                Display = FilterDisplayState.None,
                Parent = parent,
                Children = childTrees,
                Expanded = false,
                SearchHit = true
            };

            foreach (FilterTreeNode child in childTrees)
            {
                child.Parent = result;
            }

            return result;
        }

        private static void ApplyDisplayRecursive(
            FilterTreeNode node,
            IReadOnlyDictionary<string, FilterNodeState> nodes,
            bool ancestorHasAll)
        {
            bool explicitNone = nodes.TryGetValue(node.Id, out FilterNodeState explicitState)
                && explicitState == FilterNodeState.None;
            bool explicitAll = nodes.TryGetValue(node.Id, out explicitState)
                && explicitState == FilterNodeState.All;

            // Resolve children first so a group can bubble yellow Specific from
            // any descendant that is explicitly (or partially) selected.
            bool passAll = !explicitNone && (ancestorHasAll || explicitAll);
            if (node.Children != null)
            {
                foreach (FilterTreeNode child in node.Children)
                {
                    ApplyDisplayRecursive(child, nodes, passAll);
                }
            }

            if (explicitNone)
            {
                node.Display = FilterDisplayState.None;
            }
            else if (explicitAll)
            {
                node.Display = HasDescendantOverrides(node, nodes)
                    ? FilterDisplayState.Specific
                    : FilterDisplayState.All;
            }
            else if (ancestorHasAll)
            {
                node.Display = FilterDisplayState.ActiveByParent;
            }
            else if (HasSelectedChildDisplay(node))
            {
                // At least one child/item under this group is on → yellow "some".
                node.Display = FilterDisplayState.Specific;
            }
            else
            {
                node.Display = FilterDisplayState.None;
            }
        }

        /// <summary>
        /// True when any direct child is visibly selected (All / Specific / by-parent).
        /// Used bottom-up so intermediate groups get yellow when items inside are All.
        /// </summary>
        private static bool HasSelectedChildDisplay(FilterTreeNode node)
        {
            if (node?.Children == null)
            {
                return false;
            }

            foreach (FilterTreeNode child in node.Children)
            {
                switch (child.Display)
                {
                    case FilterDisplayState.All:
                    case FilterDisplayState.Specific:
                    case FilterDisplayState.ActiveByParent:
                        return true;
                }
            }

            return false;
        }

        private static bool HasAncestorAll(FilterTreeNode node, IReadOnlyDictionary<string, FilterNodeState> nodes)
        {
            FilterTreeNode parent = node?.Parent;
            while (parent != null)
            {
                if (nodes.TryGetValue(parent.Id, out FilterNodeState state))
                {
                    return state == FilterNodeState.All;
                }

                parent = parent.Parent;
            }

            return false;
        }

        private static bool HasDescendantOverrides(FilterTreeNode node, IReadOnlyDictionary<string, FilterNodeState> nodes)
        {
            if (node.Children == null)
            {
                return false;
            }

            foreach (FilterTreeNode child in node.Children)
            {
                if (nodes.ContainsKey(child.Id))
                {
                    return true;
                }

                if (HasDescendantOverrides(child, nodes))
                {
                    return true;
                }
            }

            return false;
        }

        private static void ClearDescendantRules(Dictionary<string, FilterNodeState> nodes, FilterTreeNode node)
        {
            if (node.Children == null)
            {
                return;
            }

            foreach (FilterTreeNode child in node.Children)
            {
                nodes.Remove(child.Id);
                ClearDescendantRules(nodes, child);
            }
        }

        private static List<FilterTreeNode> CloneTree(List<FilterTreeNode> source)
        {
            var result = new List<FilterTreeNode>(source.Count);
            foreach (FilterTreeNode root in source)
            {
                result.Add(CloneNode(root, parent: null));
            }

            return result;
        }

        private static FilterTreeNode CloneNode(FilterTreeNode source, FilterTreeNode parent)
        {
            var clone = new FilterTreeNode
            {
                Id = source.Id,
                Name = source.Name,
                SearchText = source.SearchText,
                IsItem = source.IsItem,
                Display = FilterDisplayState.None,
                Parent = parent,
                Expanded = false,
                SearchHit = true,
                Children = new List<FilterTreeNode>(source.Children.Count)
            };

            foreach (FilterTreeNode child in source.Children)
            {
                clone.Children.Add(CloneNode(child, clone));
            }

            return clone;
        }
    }
}
