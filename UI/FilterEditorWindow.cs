using System;
using System.Collections.Generic;
using ContainerFilterLists.Data;
using ContainerFilterLists.Services;
using EFT.InventoryLogic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ContainerFilterLists.UI
{
    public static class FilterEditorWindow
    {
        private static FilterEditorPanel _panel;

        public static bool IsOpen => _panel != null && _panel.IsOpen;

        public static void Open(CompoundItem caseItem)
        {
            if (caseItem == null)
            {
                return;
            }

            EnsurePanel();
            _panel.Open(caseItem);
        }

        public static void Close()
        {
            if (_panel != null)
            {
                _panel.Close();
            }
        }

        public static void Draw()
        {
            // Unity UI handles rendering; kept for Plugin.OnGUI compatibility.
        }

        private static void EnsurePanel()
        {
            if (_panel != null)
            {
                return;
            }

            GameObject root = new GameObject("CFL_FilterEditor", typeof(RectTransform));
            UnityEngine.Object.DontDestroyOnLoad(root);
            _panel = root.AddComponent<FilterEditorPanel>();
            _panel.Build();
        }
    }

    public sealed class FilterEditorPanel : MonoBehaviour
    {
        private static readonly Color DimmerColor = new Color(0f, 0f, 0f, 0.72f);
        private static readonly Color PanelColor = new Color(0.105f, 0.11f, 0.10f, 1f);
        private static readonly Color PanelBorder = new Color(0.35f, 0.34f, 0.28f, 1f);
        private static readonly Color HeaderColor = new Color(0.14f, 0.145f, 0.13f, 1f);
        private static readonly Color RowEven = new Color(0.13f, 0.135f, 0.12f, 1f);
        private static readonly Color RowOdd = new Color(0.11f, 0.115f, 0.105f, 1f);
        private static readonly Color TextColor = new Color(0.776f, 0.769f, 0.698f, 1f);
        private static readonly Color MutedText = new Color(0.55f, 0.54f, 0.48f, 1f);
        private static readonly Color ButtonColor = new Color(0.22f, 0.23f, 0.20f, 1f);
        private static readonly Color ButtonHover = new Color(0.30f, 0.31f, 0.26f, 1f);
        private static readonly Color Accent = new Color(0.55f, 0.78f, 0.82f, 1f);

        private Canvas _canvas;
        private CanvasScaler _scaler;
        private GameObject _root;
        private RectTransform _panelRt;
        private TextMeshProUGUI _title;
        private TextMeshProUGUI _hint;
        private TMP_InputField _searchField;
        private RectTransform _content;
        private ScrollRect _scroll;
        private Vector2Int _lastScreenSize;

        private CompoundItem _case;
        private Dictionary<string, FilterNodeState> _draft;
        private List<FilterTreeNode> _tree;
        private readonly Dictionary<string, bool> _expanded = new Dictionary<string, bool>();
        private string _search = string.Empty;
        private Button _toggleShownButton;
        private TextMeshProUGUI _toggleShownLabel;
        private string _pendingSearch;
        private bool _searchDirty;
        private bool _visibilityDirty;
        private float _searchApplyAt;
        private bool _rebuildingRows;
        private int _rowIndex;
        private readonly Dictionary<string, RowView> _rowViews = new Dictionary<string, RowView>();

        private sealed class RowView
        {
            public FilterTreeNode Node;
            public GameObject Go;
            public Image StatusIcon;
            public TextMeshProUGUI ExpandLabel;
            public int Depth;
            public bool HasChildren;
        }

        public bool IsOpen => _root != null && _root.activeSelf;

        public void Build()
        {
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 12000;

            _scaler = gameObject.AddComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _scaler.referenceResolution = new Vector2(1920f, 1080f);
            _scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            _scaler.matchWidthOrHeight = 0.5f;
            _scaler.referencePixelsPerUnit = 100f;

            gameObject.AddComponent<GraphicRaycaster>();

            EnsureEventSystem();

            _root = Create("Root", transform);
            Stretch(_root.GetComponent<RectTransform>());

            // Fullscreen click blocker / dimmer
            Image dimmer = _root.AddComponent<Image>();
            dimmer.color = DimmerColor;
            dimmer.raycastTarget = true;

            // Center panel — size is applied in ApplyResponsivePanelSize()
            GameObject panel = Create("Panel", _root.transform);
            _panelRt = panel.GetComponent<RectTransform>();
            _panelRt.anchorMin = new Vector2(0.5f, 0.5f);
            _panelRt.anchorMax = new Vector2(0.5f, 0.5f);
            _panelRt.pivot = new Vector2(0.5f, 0.5f);
            _panelRt.anchoredPosition = Vector2.zero;

            Image panelBg = panel.AddComponent<Image>();
            panelBg.color = PanelColor;
            panelBg.raycastTarget = true;

            Outline border = panel.AddComponent<Outline>();
            border.effectColor = PanelBorder;
            border.effectDistance = new Vector2(2f, -2f);

            ApplyResponsivePanelSize(force: true);

            // Header
            GameObject header = Create("Header", panel.transform);
            RectTransform headerRt = header.GetComponent<RectTransform>();
            headerRt.anchorMin = new Vector2(0f, 1f);
            headerRt.anchorMax = new Vector2(1f, 1f);
            headerRt.pivot = new Vector2(0.5f, 1f);
            headerRt.sizeDelta = new Vector2(0f, 56f);
            headerRt.anchoredPosition = Vector2.zero;
            header.AddComponent<Image>().color = HeaderColor;

            _title = CreateText(header.transform, "Title", "Container Affinities", 20f, FontStyles.Bold);
            RectTransform titleRt = _title.rectTransform;
            titleRt.anchorMin = new Vector2(0f, 0.45f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.offsetMin = new Vector2(16f, 0f);
            titleRt.offsetMax = new Vector2(-16f, -6f);

            _hint = CreateText(header.transform, "Hint", "Click icons to toggle. Search narrows the list.", 13f, FontStyles.Normal);
            _hint.color = MutedText;
            RectTransform hintRt = _hint.rectTransform;
            hintRt.anchorMin = new Vector2(0f, 0f);
            hintRt.anchorMax = new Vector2(1f, 0.5f);
            hintRt.offsetMin = new Vector2(16f, 4f);
            hintRt.offsetMax = new Vector2(-16f, 0f);

            // Search bar
            GameObject searchBar = Create("SearchBar", panel.transform);
            RectTransform searchRt = searchBar.GetComponent<RectTransform>();
            searchRt.anchorMin = new Vector2(0f, 1f);
            searchRt.anchorMax = new Vector2(1f, 1f);
            searchRt.pivot = new Vector2(0.5f, 1f);
            searchRt.sizeDelta = new Vector2(0f, 40f);
            searchRt.anchoredPosition = new Vector2(0f, -56f);
            searchBar.AddComponent<Image>().color = new Color(0.09f, 0.095f, 0.085f, 1f);

            GameObject inputGo = Create("SearchInput", searchBar.transform);
            RectTransform inputRt = inputGo.GetComponent<RectTransform>();
            inputRt.anchorMin = new Vector2(0f, 0f);
            inputRt.anchorMax = new Vector2(1f, 1f);
            inputRt.offsetMin = new Vector2(10f, 6f);
            inputRt.offsetMax = new Vector2(-96f, -6f);

            Image inputBg = inputGo.AddComponent<Image>();
            inputBg.color = new Color(0.16f, 0.165f, 0.15f, 1f);

            GameObject textArea = Create("Text Area", inputGo.transform);
            RectTransform textAreaRt = textArea.GetComponent<RectTransform>();
            Stretch(textAreaRt);
            textAreaRt.offsetMin = new Vector2(8f, 2f);
            textAreaRt.offsetMax = new Vector2(-8f, -2f);
            textArea.AddComponent<RectMask2D>();

            _searchField = inputGo.AddComponent<TMP_InputField>();
            TextMeshProUGUI placeholder = CreateText(textArea.transform, "Placeholder", "Search items…", 14f, FontStyles.Italic);
            placeholder.color = MutedText;
            Stretch(placeholder.rectTransform);

            TextMeshProUGUI searchText = CreateText(textArea.transform, "Text", string.Empty, 14f, FontStyles.Normal);
            Stretch(searchText.rectTransform);

            _searchField.textViewport = textAreaRt;
            _searchField.textComponent = searchText;
            _searchField.placeholder = placeholder;
            _searchField.targetGraphic = inputBg;
            _searchField.lineType = TMP_InputField.LineType.SingleLine;
            _searchField.characterLimit = 96;
            _searchField.richText = false;
            _searchField.caretColor = Accent;
            _searchField.selectionColor = new Color(0.35f, 0.45f, 0.48f, 0.45f);
            _searchField.onValueChanged.AddListener(OnSearchChanged);

            CreateButton(searchBar.transform, "Clear", new Vector2(-10f, 4f), new Vector2(78f, 32f), ClearSearch, left: false);
            // Footer
            GameObject footer = Create("Footer", panel.transform);
            RectTransform footerRt = footer.GetComponent<RectTransform>();
            footerRt.anchorMin = new Vector2(0f, 0f);
            footerRt.anchorMax = new Vector2(1f, 0f);
            footerRt.pivot = new Vector2(0.5f, 0f);
            footerRt.sizeDelta = new Vector2(0f, 52f);
            footerRt.anchoredPosition = Vector2.zero;
            footer.AddComponent<Image>().color = HeaderColor;

            CreateButton(footer.transform, "Clear all", new Vector2(16f, 10f), new Vector2(110f, 32f), () =>
            {
                _draft?.Clear();
                RebuildAndRefresh();
            }, left: true);

            // Dual-purpose: "Collapse all" normally, bulk toggle of shown items while searching.
            _toggleShownButton = CreateButton(footer.transform, "Collapse all", new Vector2(134f, 10f), new Vector2(120f, 32f), OnCollapseOrToggleShown, left: true);
            _toggleShownLabel = _toggleShownButton.GetComponentInChildren<TextMeshProUGUI>();
            _toggleShownLabel.enableAutoSizing = true;
            _toggleShownLabel.fontSizeMin = 10f;
            _toggleShownLabel.fontSizeMax = 15f;
            _toggleShownLabel.enableWordWrapping = false;
            UpdateToggleShownButton();

            CreateButton(footer.transform, "Cancel", new Vector2(-122f, 10f), new Vector2(100f, 32f), Close, left: false);
            CreateButton(footer.transform, "Save", new Vector2(-16f, 10f), new Vector2(100f, 32f), Save, left: false, accent: true);

            // Scroll area
            GameObject scrollGo = Create("Scroll", panel.transform);
            RectTransform scrollRt = scrollGo.GetComponent<RectTransform>();
            scrollRt.anchorMin = Vector2.zero;
            scrollRt.anchorMax = Vector2.one;
            scrollRt.offsetMin = new Vector2(10f, 58f);
            scrollRt.offsetMax = new Vector2(-10f, -102f);

            Image scrollBg = scrollGo.AddComponent<Image>();
            scrollBg.color = new Color(0.08f, 0.085f, 0.075f, 1f);
            scrollBg.raycastTarget = true;

            _scroll = scrollGo.AddComponent<ScrollRect>();
            _scroll.horizontal = false;
            _scroll.vertical = true;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 30f;

            GameObject viewport = Create("Viewport", scrollGo.transform);
            RectTransform viewportRt = viewport.GetComponent<RectTransform>();
            Stretch(viewportRt);
            viewport.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.01f);
            viewport.AddComponent<Mask>().showMaskGraphic = false;
            _scroll.viewport = viewportRt;

            GameObject content = Create("Content", viewport.transform);
            _content = content.GetComponent<RectTransform>();
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _content.anchoredPosition = Vector2.zero;
            _content.sizeDelta = new Vector2(0f, 0f);

            VerticalLayoutGroup layout = content.AddComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;
            layout.spacing = 1f;
            layout.padding = new RectOffset(4, 4, 4, 4);

            ContentSizeFitter fitter = content.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

            _scroll.content = _content;

            // Scrollbar
            GameObject barGo = Create("Scrollbar", scrollGo.transform);
            RectTransform barRt = barGo.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(1f, 0f);
            barRt.anchorMax = new Vector2(1f, 1f);
            barRt.pivot = new Vector2(1f, 0.5f);
            barRt.sizeDelta = new Vector2(10f, 0f);
            barRt.anchoredPosition = Vector2.zero;
            barGo.AddComponent<Image>().color = new Color(0.18f, 0.18f, 0.16f, 1f);

            Scrollbar scrollbar = barGo.AddComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;

            GameObject sliding = Create("Sliding Area", barGo.transform);
            Stretch(sliding.GetComponent<RectTransform>());
            GameObject handle = Create("Handle", sliding.transform);
            Stretch(handle.GetComponent<RectTransform>());
            Image handleImg = handle.AddComponent<Image>();
            handleImg.color = new Color(0.40f, 0.39f, 0.32f, 1f);
            scrollbar.targetGraphic = handleImg;
            scrollbar.handleRect = handle.GetComponent<RectTransform>();
            _scroll.verticalScrollbar = scrollbar;
            _scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

            _root.SetActive(false);
        }

        private void LateUpdate()
        {
            if (!IsOpen)
            {
                return;
            }

            ApplyResponsivePanelSize(force: false);
            FlushPendingSearch();
            if (_visibilityDirty && !_rebuildingRows)
            {
                _visibilityDirty = false;
                try
                {
                    RefreshVisibility();
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogError($"Visibility refresh failed: {ex}");
                }
            }
        }

        private void FlushPendingSearch()
        {
            if (!_searchDirty || _rebuildingRows)
            {
                return;
            }

            if (Time.unscaledTime < _searchApplyAt)
            {
                return;
            }

            _searchDirty = false;
            string next = _pendingSearch ?? string.Empty;
            if (string.Equals(_search, next, StringComparison.Ordinal))
            {
                return;
            }

            _search = next;
            HandbookTreeService.MarkSearchHits(_tree, _search);
            _visibilityDirty = true;
            if (_scroll != null)
            {
                _scroll.verticalNormalizedPosition = 1f;
            }
        }

        private void ApplyResponsivePanelSize(bool force)
        {
            if (_panelRt == null)
            {
                return;
            }

            Vector2Int screen = new Vector2Int(Screen.width, Screen.height);
            if (!force && screen == _lastScreenSize)
            {
                return;
            }

            _lastScreenSize = screen;

            // Work in CanvasScaler reference units so 1080p/1440p/ultrawide stay consistent.
            float refW = _scaler != null ? _scaler.referenceResolution.x : 1920f;
            float refH = _scaler != null ? _scaler.referenceResolution.y : 1080f;

            float scaleX = screen.x / refW;
            float scaleY = screen.y / refH;
            float match = _scaler != null ? _scaler.matchWidthOrHeight : 0.5f;
            float scale = Mathf.Lerp(scaleX, scaleY, match);
            if (scale <= 0.01f)
            {
                scale = 1f;
            }

            // Available area in 1920x1080 reference units.
            float availW = screen.x / scale;
            float availH = screen.y / scale;

            // Target ~28% width / ~58% height of a 1080p frame, with hard clamps.
            float width = Mathf.Clamp(availW * 0.28f, 380f, 540f);
            float height = Mathf.Clamp(availH * 0.72f, 440f, 620f);

            // Always leave margin so the panel never clips off-screen.
            width = Mathf.Min(width, availW - 48f);
            height = Mathf.Min(height, availH - 48f);

            _panelRt.sizeDelta = new Vector2(Mathf.Max(320f, width), Mathf.Max(360f, height));
        }

        public void Open(CompoundItem caseItem)
        {
            Plugin.Rules.PruneMissingHandbookNodes();
            HandbookTreeService.ClearStructureCache();
            _case = caseItem;
            _draft = new Dictionary<string, FilterNodeState>(Plugin.Rules.GetNodes(caseItem.Id));
            _title.text = "Affinities: " + LocaleUtil.ItemShortName(caseItem);
            _search = string.Empty;
            if (_searchField != null)
            {
                _searchField.SetTextWithoutNotify(string.Empty);
            }

            // Fresh / unconfigured cases start fully collapsed.
            if (_draft.Count == 0)
            {
                _expanded.Clear();
            }

            ApplyResponsivePanelSize(force: true);
            RebuildAndRefresh();
            _root.SetActive(true);
            if (_scroll != null)
            {
                _scroll.verticalNormalizedPosition = 1f;
            }
        }

        public void Close()
        {
            if (_root != null)
            {
                _root.SetActive(false);
            }

            ClearRowViews();
            _case = null;
            _draft = null;
            _tree = null;
            _search = string.Empty;
            _pendingSearch = null;
            _searchDirty = false;
            _visibilityDirty = false;
        }

        private void OnSearchChanged(string value)
        {
            _pendingSearch = value ?? string.Empty;
            _searchDirty = true;
            _searchApplyAt = Time.unscaledTime + 0.12f;
        }

        private void ClearSearch()
        {
            _pendingSearch = string.Empty;
            _searchApplyAt = 0f;
            _searchDirty = true;
            if (_searchField != null)
            {
                try
                {
                    _searchField.SetTextWithoutNotify(string.Empty);
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogWarning($"Clear search text failed: {ex.Message}");
                }
            }
        }

        private void CollapseAll()
        {
            var keys = new List<string>(_expanded.Keys);
            foreach (string id in keys)
            {
                _expanded[id] = false;
            }

            if (_tree != null)
            {
                SetExpandedRecursive(_tree, false);
            }

            _visibilityDirty = true;
        }

        private static void SetExpandedRecursive(List<FilterTreeNode> nodes, bool expanded)
        {
            if (nodes == null)
            {
                return;
            }

            foreach (FilterTreeNode node in nodes)
            {
                node.Expanded = expanded;
                SetExpandedRecursive(node.Children, expanded);
            }
        }

        private void Save()
        {
            if (_case != null && _draft != null)
            {
                Plugin.Rules.SetNodes(_case.Id, _draft);
            }

            Close();
        }

        private void RebuildAndRefresh()
        {
            ClearRowViews();
            _tree = HandbookTreeService.GetOrBuildStructure(_case);
            HandbookTreeService.ApplyDisplayStates(_tree, _draft);
            HandbookTreeService.MarkSearchHits(_tree, _search);
            bool expandTopLevelByDefault = _draft != null && _draft.Count > 0;
            ApplyExpandedDefaults(_tree, 0, expandTopLevelByDefault);
            RefreshVisibility();
        }

        private void ClearRowViews()
        {
            foreach (RowView view in _rowViews.Values)
            {
                if (view?.Go != null)
                {
                    Destroy(view.Go);
                }
            }

            _rowViews.Clear();
            _rowIndex = 0;
        }

        private void RefreshVisibility()
        {
            if (_content == null || _tree == null || _rebuildingRows)
            {
                return;
            }

            _rebuildingRows = true;
            try
            {
                foreach (RowView view in _rowViews.Values)
                {
                    if (view?.Go != null)
                    {
                        view.Go.SetActive(false);
                    }
                }

                bool searching = !string.IsNullOrWhiteSpace(_search);
                int sibling = 0;
                _rowIndex = 0;
                foreach (FilterTreeNode root in _tree)
                {
                    WalkVisibility(root, 0, parentExpanded: true, searching, ref sibling);
                }

                LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
            }
            finally
            {
                _rebuildingRows = false;
            }

            UpdateToggleShownButton();
        }

        private void WalkVisibility(FilterTreeNode node, int depth, bool parentExpanded, bool searching, ref int sibling)
        {
            if (node == null || !node.SearchHit)
            {
                return;
            }

            if (!parentExpanded)
            {
                return;
            }

            bool hasChildren = node.Children != null && node.Children.Count > 0
                && node.Children.Exists(c => c.SearchHit);

            if (!_expanded.TryGetValue(node.Id, out bool expanded))
            {
                // Missing keys stay collapsed unless search needs them visible.
                expanded = searching;
                _expanded[node.Id] = expanded;
            }
            else if (searching)
            {
                expanded = true;
                _expanded[node.Id] = true;
            }

            RowView row = EnsureRow(node, depth, hasChildren);
            row.Go.SetActive(true);
            row.Go.transform.SetSiblingIndex(sibling++);
            UpdateRowVisuals(row, expanded);

            Image bg = row.Go.GetComponent<Image>();
            if (bg != null)
            {
                bg.color = (_rowIndex++ % 2 == 0) ? RowEven : RowOdd;
            }

            if (hasChildren && expanded)
            {
                foreach (FilterTreeNode child in node.Children)
                {
                    WalkVisibility(child, depth + 1, parentExpanded: true, searching, ref sibling);
                }
            }
        }

        private RowView EnsureRow(FilterTreeNode node, int depth, bool hasChildren)
        {
            if (_rowViews.TryGetValue(node.Id, out RowView existing))
            {
                existing.Node = node;
                existing.HasChildren = hasChildren;
                return existing;
            }

            GameObject row = Create("Row_" + node.Id, _content);
            LayoutElement le = row.AddComponent<LayoutElement>();
            le.minHeight = 28f;
            le.preferredHeight = 28f;
            le.flexibleHeight = 0f;

            Image bg = row.AddComponent<Image>();
            bg.color = RowEven;
            bg.raycastTarget = true;

            HorizontalLayoutGroup h = row.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = true;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.spacing = 6f;
            h.padding = new RectOffset(6 + depth * 16, 6, 2, 2);

            TextMeshProUGUI expandLabel = null;
            if (hasChildren)
            {
                string capturedId = node.Id;
                Button expandBtn = CreateTinyButton(row.transform, "▶", 22f, () =>
                {
                    bool next = !(_expanded.TryGetValue(capturedId, out bool cur) && cur);
                    _expanded[capturedId] = next;
                    _visibilityDirty = true;
                });
                expandLabel = expandBtn.GetComponentInChildren<TextMeshProUGUI>();
            }
            else
            {
                GameObject spacer = Create("Spacer", row.transform);
                LayoutElement spacerLe = spacer.AddComponent<LayoutElement>();
                spacerLe.minWidth = 22f;
                spacerLe.preferredWidth = 22f;
            }

            GameObject iconGo = Create("StatusIcon", row.transform);
            LayoutElement iconLe = iconGo.AddComponent<LayoutElement>();
            iconLe.minWidth = 22f;
            iconLe.preferredWidth = 22f;
            iconLe.minHeight = 22f;
            iconLe.preferredHeight = 22f;

            Image iconImg = iconGo.AddComponent<Image>();
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = true;

            string id = node.Id;
            Button iconBtn = iconGo.AddComponent<Button>();
            iconBtn.targetGraphic = iconImg;
            iconBtn.onClick.AddListener(() => Toggle(id));

            GameObject nameHit = Create("NameHit", row.transform);
            LayoutElement nameLe = nameHit.AddComponent<LayoutElement>();
            nameLe.flexibleWidth = 1f;
            Image nameBg = nameHit.AddComponent<Image>();
            nameBg.color = new Color(1f, 1f, 1f, 0.001f);
            nameBg.raycastTarget = true;

            TextMeshProUGUI nameText = CreateText(nameHit.transform, "Name", node.Name, 14f, FontStyles.Normal);
            nameText.enableWordWrapping = false;
            nameText.overflowMode = TextOverflowModes.Ellipsis;
            Stretch(nameText.rectTransform);

            Button nameBtn = nameHit.AddComponent<Button>();
            nameBtn.targetGraphic = nameBg;
            ColorBlock colors = nameBtn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.2f, 1.2f, 1.2f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            nameBtn.colors = colors;
            nameBtn.onClick.AddListener(() => Toggle(id));

            var view = new RowView
            {
                Node = node,
                Go = row,
                StatusIcon = iconImg,
                ExpandLabel = expandLabel,
                Depth = depth,
                HasChildren = hasChildren
            };
            _rowViews[node.Id] = view;
            UpdateRowVisuals(view, expanded: false);
            return view;
        }

        private void UpdateRowVisuals(RowView row, bool expanded)
        {
            if (row?.Node == null)
            {
                return;
            }

            if (row.StatusIcon != null)
            {
                row.StatusIcon.sprite = StatusIcons.For(row.Node.Display);
                row.StatusIcon.color = StatusIcons.TintFor(row.Node.Display);
            }

            if (row.ExpandLabel != null)
            {
                row.ExpandLabel.text = expanded ? "▼" : "▶";
            }
        }

        private void Toggle(string nodeId)
        {
            if (_draft == null || _tree == null)
            {
                return;
            }

            FilterTreeNode node = FindNode(_tree, nodeId);
            if (node == null)
            {
                return;
            }

            HandbookTreeService.ToggleNode(_draft, node);
            HandbookTreeService.ApplyDisplayStates(_tree, _draft);
            RefreshAllRowVisuals();
        }

        // Update icons in place — no tree rebuild / no row destroy.
        private void RefreshAllRowVisuals()
        {
            foreach (RowView view in _rowViews.Values)
            {
                if (view?.Node != null)
                {
                    UpdateRowVisuals(view, _expanded.TryGetValue(view.Node.Id, out bool exp) && exp);
                }
            }

            UpdateToggleShownButton();
        }

        private void ToggleShownItems()
        {
            if (_draft == null || _tree == null || string.IsNullOrWhiteSpace(_search))
            {
                return;
            }

            // Make sure the list reflects the typed query before acting on it.
            if (_searchDirty)
            {
                _searchApplyAt = 0f;
                FlushPendingSearch();
            }

            List<FilterTreeNode> items = HandbookTreeService.CollectVisibleItems(_tree);
            if (items.Count == 0)
            {
                return;
            }

            bool turnOn = !HandbookTreeService.AreAllOn(items);
            HandbookTreeService.SetItemsOn(_draft, _tree, items, turnOn);
            HandbookTreeService.ApplyDisplayStates(_tree, _draft);
            RefreshAllRowVisuals();
        }

        private void UpdateToggleShownButton()
        {
            if (_toggleShownButton == null || _toggleShownLabel == null)
            {
                return;
            }

            if (_tree == null || string.IsNullOrWhiteSpace(_search))
            {
                _toggleShownButton.interactable = true;
                _toggleShownLabel.text = "Collapse all";
                _toggleShownLabel.alpha = 1f;
                return;
            }

            List<FilterTreeNode> items = HandbookTreeService.CollectVisibleItems(_tree);
            _toggleShownButton.interactable = items.Count > 0;
            _toggleShownLabel.alpha = items.Count > 0 ? 1f : 0.5f;
            if (items.Count == 0)
            {
                _toggleShownLabel.text = "No matches";
                return;
            }

            _toggleShownLabel.text = HandbookTreeService.AreAllOn(items)
                ? $"All off ({items.Count})"
                : $"All on ({items.Count})";
        }

        private void OnCollapseOrToggleShown()
        {
            if (string.IsNullOrWhiteSpace(_search))
            {
                CollapseAll();
            }
            else
            {
                ToggleShownItems();
            }
        }

        private static FilterTreeNode FindNode(List<FilterTreeNode> roots, string id)
        {
            if (roots == null)
            {
                return null;
            }

            foreach (FilterTreeNode root in roots)
            {
                FilterTreeNode found = FindNode(root, id);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private static FilterTreeNode FindNode(FilterTreeNode node, string id)
        {
            if (node == null)
            {
                return null;
            }

            if (node.Id == id)
            {
                return node;
            }

            if (node.Children == null)
            {
                return null;
            }

            foreach (FilterTreeNode child in node.Children)
            {
                FilterTreeNode found = FindNode(child, id);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private void ApplyExpandedDefaults(List<FilterTreeNode> nodes, int depth, bool expandTopLevelByDefault)
        {
            if (nodes == null)
            {
                return;
            }

            foreach (FilterTreeNode node in nodes)
            {
                if (!_expanded.ContainsKey(node.Id))
                {
                    _expanded[node.Id] = expandTopLevelByDefault && depth < 1;
                }

                ApplyExpandedDefaults(node.Children, depth + 1, expandTopLevelByDefault);
            }
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null)
            {
                return;
            }

            GameObject es = new GameObject("CFL_EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            UnityEngine.Object.DontDestroyOnLoad(es);
        }

        private Button CreateButton(Transform parent, string label, Vector2 anchoredPos, Vector2 size, UnityEngine.Events.UnityAction onClick, bool left, bool accent = false)
        {
            GameObject go = Create("Btn_" + label, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = left ? new Vector2(0f, 0f) : new Vector2(1f, 0f);
            rt.anchorMax = rt.anchorMin;
            rt.pivot = left ? new Vector2(0f, 0f) : new Vector2(1f, 0f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Image img = go.AddComponent<Image>();
            img.color = accent ? new Color(0.18f, 0.28f, 0.30f, 1f) : ButtonColor;
            img.raycastTarget = true;

            Outline outline = go.AddComponent<Outline>();
            outline.effectColor = accent ? Accent : PanelBorder;
            outline.effectDistance = new Vector2(1f, -1f);

            TextMeshProUGUI text = CreateText(go.transform, "Label", label, 15f, FontStyles.Bold);
            Stretch(text.rectTransform);
            text.alignment = TextAlignmentOptions.Center;
            if (accent)
            {
                text.color = Accent;
            }

            Button button = go.AddComponent<Button>();
            button.targetGraphic = img;
            ColorBlock cb = button.colors;
            cb.highlightedColor = ButtonHover;
            cb.pressedColor = HeaderColor;
            button.colors = cb;
            button.onClick.AddListener(onClick);
            return button;
        }

        private Button CreateTinyButton(Transform parent, string label, float width, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = Create("Tiny_" + label, parent);
            LayoutElement le = go.AddComponent<LayoutElement>();
            le.minWidth = width;
            le.preferredWidth = width;

            Image img = go.AddComponent<Image>();
            img.color = ButtonColor;
            img.raycastTarget = true;

            TextMeshProUGUI text = CreateText(go.transform, "Label", label, 12f, FontStyles.Bold);
            Stretch(text.rectTransform);
            text.alignment = TextAlignmentOptions.Center;

            Button button = go.AddComponent<Button>();
            button.targetGraphic = img;
            button.onClick.AddListener(onClick);
            return button;
        }

        private static TextMeshProUGUI CreateText(Transform parent, string name, string value, float size, FontStyles style)
        {
            GameObject go = Create(name, parent);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = value;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = TextColor;
            tmp.raycastTarget = false;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.enableWordWrapping = false;

            if (TMP_Settings.defaultFontAsset != null)
            {
                tmp.font = TMP_Settings.defaultFontAsset;
            }

            return tmp;
        }

        private static GameObject Create(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
