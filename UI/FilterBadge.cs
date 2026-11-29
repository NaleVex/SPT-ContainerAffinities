using ContainerFilterLists.Services;
using EFT.InventoryLogic;
using EFT.UI.DragAndDrop;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ContainerFilterLists.UI
{
    public static class FilterBadge
    {
        private const string BadgeName = "CFL_FilterBadge";
        private static readonly Vector2 BadgeSizeFixed = new Vector2(42f, 14f);
        private static readonly Vector2 TopLeftOffset = new Vector2(4f, -16f);

        public static void RefreshAllVisible()
        {
            try
            {
                GridItemView[] views = Object.FindObjectsOfType<GridItemView>();
                if (views == null || views.Length == 0)
                {
                    return;
                }

                for (int i = 0; i < views.Length; i++)
                {
                    GridItemView view = views[i];
                    if (view == null)
                    {
                        continue;
                    }

                    try
                    {
                        AttachOrUpdate(view, view.Item);
                    }
                    catch (System.Exception ex)
                    {
                        Plugin.Log?.LogWarning($"Filter badge refresh failed: {ex.Message}");
                    }
                }
            }
            catch (System.Exception ex)
            {
                Plugin.Log?.LogWarning($"Filter badge refresh sweep failed: {ex.Message}");
            }
        }

        public static void AttachOrUpdate(GridItemView view, Item item)
        {
            if (view == null)
            {
                return;
            }

            bool shouldShow = Plugin.Settings.Enabled.Value
                && Plugin.Settings.ShowBadge.Value
                && item != null
                && InventoryLocator.IsCaseContainer(item)
                && Plugin.Rules.HasRules(item.Id);

            if (!shouldShow)
            {
                Remove(view);
                return;
            }

            int count = 0;
            try
            {
                count = CaseFilterService.GetAllowSetCount(
                    (CompoundItem)item,
                    Plugin.Rules.GetNodes(item.Id));
            }
            catch
            {
                count = 0;
            }

            RectTransform existing = FindBadge(view);
            if (existing != null)
            {
                TextMeshProUGUI tmp = existing.GetComponentInChildren<TextMeshProUGUI>();
                if (tmp != null)
                {
                    ApplyCountStyle(tmp, count);
                }

                existing.sizeDelta = BadgeSizeFixed;
                existing.gameObject.SetActive(true);
                PositionTopLeft(view, existing);
                return;
            }

            GameObject root = new GameObject(BadgeName, typeof(RectTransform));
            RectTransform rt = root.GetComponent<RectTransform>();
            rt.sizeDelta = BadgeSizeFixed;

            Image bg = root.AddComponent<Image>();
            bg.color = new Color(0.08f, 0.12f, 0.16f, 0.55f);
            Sprite icon = IconLoader.FilterIcon;
            if (icon != null)
            {
                bg.sprite = icon;
                bg.type = Image.Type.Simple;
                bg.preserveAspect = true;
                bg.color = new Color(0.55f, 0.85f, 0.95f, 0.95f);
            }

            GameObject labelGo = new GameObject("Count", typeof(RectTransform));
            RectTransform labelRt = labelGo.GetComponent<RectTransform>();
            labelRt.SetParent(rt, worldPositionStays: false);
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = new Vector2(12f, -1f);
            labelRt.offsetMax = Vector2.zero;

            TextMeshProUGUI text = labelGo.AddComponent<TextMeshProUGUI>();
            ApplyCountStyle(text, count);

            try
            {
                // Registers cleanup with GridItemView's disposable when the view is killed.
                view.AddCustomObjectToInfoPanel(rt, Vector2.zero);
            }
            catch
            {
                // ignored — PositionTopLeft parents under the view
            }

            PositionTopLeft(view, rt);
        }

        public static void Remove(GridItemView view)
        {
            if (view == null)
            {
                return;
            }

            RectTransform badge = FindBadge(view);
            if (badge != null)
            {
                Object.Destroy(badge.gameObject);
            }
        }

        private static RectTransform FindBadge(GridItemView view)
        {
            if (view == null)
            {
                return null;
            }

            return view.transform.Find(BadgeName) as RectTransform
                ?? FindDeep(view.transform, BadgeName);
        }

        private static void ApplyCountStyle(TextMeshProUGUI text, int count)
        {
            // Cap display so oversized counts never expand/overflow the fixed badge.
            text.text = count > 999 ? "999+" : count.ToString();
            text.fontSize = 11f;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.color = Color.white;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Truncate;
            text.outlineWidth = 0.08f;
            text.outlineColor = new Color32(0, 0, 0, 220);
        }

        /// <summary>
        /// Fixed top-left of the item view — no caption measuring / text-bounds work.
        /// </summary>
        private static void PositionTopLeft(GridItemView view, RectTransform badge)
        {
            if (badge == null || view == null)
            {
                return;
            }

            if (badge.parent != view.transform)
            {
                badge.SetParent(view.transform, worldPositionStays: false);
            }

            badge.anchorMin = new Vector2(0f, 1f);
            badge.anchorMax = new Vector2(0f, 1f);
            badge.pivot = new Vector2(0f, 1f);
            badge.anchoredPosition = TopLeftOffset;
            badge.localScale = Vector3.one;
            badge.localRotation = Quaternion.identity;
        }

        private static RectTransform FindDeep(Transform root, string name)
        {
            if (root == null)
            {
                return null;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child.name == name)
                {
                    return child as RectTransform;
                }

                RectTransform nested = FindDeep(child, name);
                if (nested != null)
                {
                    return nested;
                }
            }

            return null;
        }
    }
}
