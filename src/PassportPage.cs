using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace PeakLayers
{
    /// <summary>
    /// The list of worn items on a page of its own left of the passport, and help on the empty upper page of the passport.
    /// Everything is cloned from the passport, so it brings the game's font, hover animation and sounds along. Throws if
    /// the passport is not built as expected.
    /// </summary>
    internal sealed class PassportPage
    {
        /// <summary>What the buttons do. Items are given by their index in the player's list.</summary>
        internal interface IActions
        {
            void Select(int item);
            void Move(int item, bool up);
            void Reorder(int item, int target);
            void FinishReorder();
            void ResetPlacement(int item);
            void Remove(int item);
        }

        private sealed class Row
        {
            public int Item;
            public Button Button;
            public RawImage Icon;
            public RawImage Unknown;
            public Image Border;
            public Material EyeMaterial;
            public TextMeshProUGUI Name;
        }

        /// <summary>Lets a row be dragged to another place in its group.</summary>
        private sealed class RowDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
        {
            private PassportPage _page;
            private Row _row;
            private bool _dragging;

            public void Init(PassportPage page, Row row)
            {
                _page = page;
                _row = row;
            }

            public void OnBeginDrag(PointerEventData data)
            {
                if (data.button != PointerEventData.InputButton.Left) return;
                _dragging = true;
                data.eligibleForClick = false;
                Plugin.Guard("drag a list item", () => _page.BeginRowDrag(_row));
            }

            public void OnDrag(PointerEventData data)
            {
                if (_dragging) Plugin.Guard("drag a list item", () => _page.DragRow(data));
            }

            public void OnEndDrag(PointerEventData data)
            {
                if (!_dragging) return;
                _dragging = false;
                Plugin.Guard("drag a list item", _page._actions.FinishReorder);
            }
        }

        // In canvas units: the passport's canvas is always 720 high.
        private const float Width = 240f;
        private const float Padding = PassportKit.Padding;
        private const float RowHeight = 27f;
        private const float RowPitch = 29f;
        private const float HeadingHeight = 24f;
        private const float HeadingGap = 5f; // Part of the above. Rows rise into it when hovered.
        private const float TitleHeight = 26f;
        private const float ActionHeight = 26f;
        private const float ArrowsHeight = 30f;

        private readonly PassportManager _manager;
        private readonly IActions _actions;
        private readonly PassportKit _kit;
        private readonly List<Row> _rows = new List<Row>();
        private readonly List<TextMeshProUGUI> _headings = new List<TextMeshProUGUI>();
        private readonly RectTransform _root;
        private readonly float _rowsHeight;
        private readonly TextMeshProUGUI _count;
        private readonly TextMeshProUGUI _helpLeft;
        private readonly TextMeshProUGUI _helpRight;
        private readonly PassportKit.TextButton _up;
        private readonly PassportKit.TextButton _down;
        private readonly PassportKit.TextButton _reset;
        private readonly PassportKit.TextButton _remove;
        private readonly GameObject _previous;
        private readonly GameObject _next;
        private readonly TextMeshProUGUI _previousNumber;
        private readonly TextMeshProUGUI _nextNumber;
        private int _page;
        private int _selected = -1;

        public PassportPage(PassportManager manager, IActions actions)
        {
            _manager = manager;
            _actions = actions;
            _kit = new PassportKit(manager);
            try
            {
                float height = _kit.Height;
                _root = _kit.CreatePage("PeakLayers page", Width, left: true);

                float inner = Width - 2f * Padding;
                _kit.Text(_root, "Worn items", 17f, Padding, Padding, inner, TitleHeight, TextAlignmentOptions.Left);
                _count = _kit.Text(_root, "", 17f, Padding, Padding, inner, TitleHeight, TextAlignmentOptions.Right);

                float actionsTop = height - Padding - ActionHeight;
                float arrowsTop = actionsTop - ArrowsHeight;
                float rowsTop = Padding + TitleHeight;
                _rowsHeight = arrowsTop - rowsTop;
                // As many as could ever fit, so scrolling through pages creates nothing.
                for (float y = HeadingHeight; y + RowPitch <= _rowsHeight; y += RowPitch) _rows.Add(CreateRow(inner));
                for (int i = 0; i < _rows.Count; i++) _headings.Add(_kit.Text(_root, "", 13f, Padding, 0f, inner, HeadingHeight - HeadingGap, TextAlignmentOptions.BottomLeft));

                const float between = 4f;
                float each = (inner - 3f * between) / 4f;
                _up = CreateAction("Up", 0, () => _actions.Move(_selected, true));
                _down = CreateAction("Down", 1, () => _actions.Move(_selected, false));
                _reset = CreateAction("Reset", 2, () => _actions.ResetPlacement(_selected));
                _remove = CreateAction("Remove", 3, () => _actions.Remove(_selected));

                PassportKit.TextButton CreateAction(string text, int column, Action action)
                {
                    return _kit.CreateTextButton(_root, text, 12f, Padding + column * (each + between), actionsTop, each, ActionHeight, () =>
                    {
                        if (_selected >= 0) action();
                    });
                }

                _previous = CreateArrow(manager.buttonPrev, -1, 60f, out _previousNumber);
                _next = CreateArrow(manager.buttonNext, 1, Width - 60f, out _nextNumber);

                GameObject CreateArrow(GameObject source, int step, float x, out TextMeshProUGUI number)
                {
                    GameObject arrow = Object.Instantiate(PassportKit.Need(source, "page button"), _root);
                    arrow.name = "PeakLayers " + source.name;
                    var rect = (RectTransform)arrow.transform;
                    rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
                    rect.anchoredPosition = new Vector2(x, -(arrowsTop + ArrowsHeight / 2f));
                    rect.localScale = Vector3.one * 0.55f;
                    PassportButton unused = arrow.GetComponent<PassportButton>();
                    if (unused != null) Object.DestroyImmediate(unused);
                    PassportKit.OnClick(PassportKit.Need(arrow.GetComponent<Button>(), "page button"), () =>
                    {
                        _page += step;
                        KeepFocus(ShowRows);
                    });
                    number = PassportKit.Need(arrow.GetComponentInChildren<TextMeshProUGUI>(true), "page number");
                    return arrow;
                }

                // Only the lowest part of the passport's upper page is on screen, at any resolution.
                const float margin = 22f, helpHeight = 62f;
                float helpTop = _kit.TopStrip.rect.height - 14f - helpHeight;
                float half = _kit.TopStrip.rect.width / 2f - margin;
                _helpLeft = CreateHelp(margin);
                _helpRight = CreateHelp(margin + half);

                TextMeshProUGUI CreateHelp(float x)
                {
                    TextMeshProUGUI help = _kit.Text(_kit.TopStrip, "", 14f, x, helpTop, half, helpHeight, TextAlignmentOptions.TopLeft);
                    help.richText = true;
                    _kit.Own(help.gameObject);
                    return help;
                }
            }
            catch
            {
                Destroy(); // Leave no half-built page in the passport.
                throw;
            }
        }

        /// <summary>For <see cref="PassportLayout"/>.</summary>
        public PassportKit Kit => _kit;

        public void Destroy() { _kit.Destroy(); }

        /// <param name="tab">The open tab's type, or null if it is not one for items.</param>
        /// <param name="selected">Index of the selected item, or -1. The list turns to its page.</param>
        /// <param name="pad">Explain the controls of a controller instead of mouse and keyboard.</param>
        public void Refresh(LayerType? tab, int selected, bool hatForced, bool pad)
        {
            KeepFocus(() => ShowItems(selected));
            if (pad) ShowPadHelp(tab, hatForced);
            else ShowHelp(tab, hatForced);
        }

        /// <summary>
        /// With a controller, one button always has the focus. If a change hides or disables it, the game would jump to the
        /// passport's first item. Go to the selected item's row instead, where another press does no harm.
        /// </summary>
        private void KeepFocus(Action change)
        {
            GameObject focused = EventSystem.current == null ? null : EventSystem.current.currentSelectedGameObject;
            change();
            if (focused == null || !focused.transform.IsChildOf(_root)) return;
            if (focused.activeInHierarchy && focused.TryGetComponent(out Selectable button) && button.IsInteractable()) return;
            List<Row> shown = _rows.FindAll(r => r.Button.gameObject.activeSelf);
            Row row = shown.Find(r => r.Item == _selected) ?? shown.FirstOrDefault();
            if (row != null) UIInputHandler.SetSelectedObject(row.Button.gameObject); // Only does something with a controller.
        }

        private void ShowItems(int selected)
        {
            _selected = selected;
            List<Layer> items = LocalLayers.Look?.Items ?? new List<Layer>();
            if (selected >= 0)
            {
                int page = Pages(items).FindIndex(p => p.Contains(selected));
                if (page >= 0) _page = page;
            }
            _count.text = items.Count >= Layer.Budget ? $"Full: {items.Count}/{Layer.Budget}" : $"{items.Count}/{Layer.Budget}";
            _kit.Enable(_up, selected >= 0 && ItemList.Neighbour(items, selected, true) >= 0);
            _kit.Enable(_down, selected >= 0 && ItemList.Neighbour(items, selected, false) >= 0);
            _kit.Enable(_reset, selected >= 0);
            _kit.Enable(_remove, selected >= 0);
            ShowRows();
        }

        private List<List<int>> Pages(List<Layer> items)
        {
            return ItemList.Pages(items, ItemList.Rows(items), _rowsHeight, RowPitch, HeadingHeight);
        }

        private void ShowRows()
        {
            List<Layer> items = LocalLayers.Look?.Items ?? new List<Layer>();
            List<List<int>> pages = Pages(items);
            _page = Mathf.Clamp(_page, 0, pages.Count - 1);
            List<int> page = pages[_page];
            float y = Padding + TitleHeight;
            int headings = 0;
            for (int i = 0; i < _rows.Count; i++)
            {
                Row row = _rows[i];
                bool used = i < page.Count;
                row.Button.gameObject.SetActive(used);
                if (!used) continue;
                Layer layer = items[page[i]];
                if (i == 0 || items[page[i - 1]].Type != layer.Type)
                {
                    TextMeshProUGUI heading = _headings[headings++];
                    heading.text = Title(layer.Type);
                    heading.rectTransform.anchoredPosition = new Vector2(heading.rectTransform.anchoredPosition.x, -y);
                    y += HeadingHeight;
                }
                Fill(row, page[i], layer);
                var rect = (RectTransform)row.Button.transform;
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -(y + RowPitch / 2f));
                y += RowPitch;
            }
            for (int i = 0; i < _headings.Count; i++) _headings[i].gameObject.SetActive(i < headings);
            // Like the passport's own: each shows the number of the page it leads to.
            _previous.SetActive(_page > 0);
            _next.SetActive(_page < pages.Count - 1);
            _previousNumber.text = _page.ToString();
            _nextNumber.text = (_page + 2).ToString();
        }

        private void Fill(Row row, int item, Layer layer)
        {
            row.Item = item;
            CustomizationOption option = Catalog.Find(layer);
            int number = ItemList.Number(LocalLayers.Look.Items, item);
            row.Name.text = Label(layer.Item) + (number > 0 ? " " + number : "") + (option != null ? "" : " (missing)");
            row.Unknown.gameObject.SetActive(option == null);
            row.Icon.gameObject.SetActive(option != null);
            if (option != null)
            {
                row.Icon.texture = option.texture;
                row.Icon.color = Color.white;
                row.Icon.material = layer.Type == LayerType.Eyes ? row.EyeMaterial : null;
            }
            row.Border.color = item == _selected ? _manager.activeBorderColor : _manager.inactiveBorderColor;
        }

        private void ShowHelp(LayerType? tab, bool hatForced)
        {
            string turnHead = Accent("Right-drag") + " the portrait to turn the head";
            if (tab == null)
            {
                _helpLeft.text = Accent("Click") + " an item in the list or on the portrait to edit it";
                _helpRight.text = turnHead;
            }
            else if (tab == LayerType.Hat)
            {
                _helpLeft.text = Accent("Click") + " a hat to wear it or take it off"
                    + (hatForced ? "\n" + Accent("Your outfit comes with its own hat") : "");
                _helpRight.text = Accent("Drag") + " on the portrait to move the hat\n"
                    + Accent("Scroll") + " on the portrait to turn the hat\n" + turnHead;
            }
            else
            {
                _helpLeft.text = Accent("Click") + " an item to add or remove it\n"
                    + Accent("Shift+click") + " an item to add another copy\n"
                    + (tab == LayerType.Eyes ? "Eyes come in pairs that mirror each other" : Accent("Drag") + " in the list to change the order");
                _helpRight.text = Accent("Drag") + " on the portrait to move an item\n"
                    + Accent("Scroll") + " on the portrait to rotate it\n" + turnHead;
            }
        }

        private void ShowPadHelp(LayerType? tab, bool hatForced)
        {
            _helpLeft.spriteAsset = _helpRight.spriteAsset = EditorPad.Sprites();
            string turnHead = Accent(EditorPad.Shoulders) + " Turn the head";
            string left, right;
            if (tab == null)
            {
                left = Accent(EditorPad.A) + " an item in the list to edit it";
                right = turnHead;
            }
            else if (tab == LayerType.Hat)
            {
                left = Accent(EditorPad.A) + " a hat to wear it or take it off"
                    + (hatForced ? "\n" + Accent("Your outfit comes with its own hat") : "");
                right = Accent(EditorPad.RightStick) + " Move the hat\n" + Accent(EditorPad.Triggers) + " Turn the hat\n" + turnHead;
            }
            else
            {
                left = Accent(EditorPad.A) + " an item to add or remove it\n"
                    + Accent(EditorPad.Y) + " an item to add another copy\n"
                    + (tab == LayerType.Eyes ? "Eyes come in pairs that mirror each other" : Accent(EditorPad.A) + " an item in the list to select it");
                right = Accent(EditorPad.RightStick) + " Move the selected item\n" + Accent(EditorPad.Triggers) + " Rotate it\n" + turnHead;
            }
            // The pictures are taller than the text, and would push the lines apart.
            _helpLeft.text = "<line-height=20>" + left;
            _helpRight.text = "<line-height=20>" + right;
        }

        private string Accent(string text) { return _kit.Accent(text); }

        private void BeginRowDrag(Row row)
        {
            _actions.Select(row.Item);
            _selected = row.Item; // Dragging goes on before the next refresh.
        }

        private void DragRow(PointerEventData data)
        {
            List<Layer> items = LocalLayers.Look.Items;
            if (_selected < 0 || _selected >= items.Count) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, data.position, data.pressEventCamera, out Vector2 point)) return;
            // The nearest place it can go, so leaving its group takes it to the end of that.
            Row nearest = null;
            float best = float.MaxValue;
            foreach (Row row in _rows)
            {
                if (!row.Button.gameObject.activeSelf || row.Item >= items.Count || items[row.Item].Type != items[_selected].Type) continue;
                float distance = Mathf.Abs(row.Button.transform.localPosition.y - point.y);
                if (distance >= best) continue;
                best = distance;
                nearest = row;
            }
            if (nearest == null || nearest.Item == _selected) return;
            _actions.Reorder(_selected, nearest.Item);
            _selected = nearest.Item;
        }

        private static string Title(LayerType type)
        {
            switch (type)
            {
                case LayerType.Eyes: return "Eyes";
                case LayerType.Mouth: return "Mouths";
                case LayerType.Hat: return "Hat";
                default: return "Accessories";
            }
        }

        private static string Label(string item)
        {
            if (item.StartsWith("Hat_")) return item.Substring(4).TrimStart("0123456789_".ToCharArray()).Replace('_', ' '); // Numbered.
            string prefix = new[] { "Accessory_", "Eye_", "Mouth_" }.FirstOrDefault(p => item.StartsWith(p)) ?? "";
            return item.Substring(prefix.Length).Replace('_', ' ');
        }

        // ---- Building blocks ----

        private Row CreateRow(float width)
        {
            var row = new Row();
            PassportButton button = _kit.CreateButton(_root, "row", width, RowHeight, () => _actions.Select(row.Item));
            PassportKit.Put((RectTransform)button.transform, Padding, 0f, width, RowHeight);
            foreach (RawImage image in new[] { button.icon, button.lockedIcon })
            {
                RectTransform rect = image.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 0.5f);
                rect.sizeDelta = Vector2.one * (PassportKit.AnimatedBox - 10f);
                rect.anchoredPosition = new Vector2(8f, 0f);
            }
            row.Button = button.button;
            PassportKit.ReplaceAnimation(button);
            button.gameObject.AddComponent<RowDrag>().Init(this, row);
            row.Icon = button.icon;
            row.Unknown = button.lockedIcon;
            row.Border = button.border;
            row.EyeMaterial = button.eyeMaterial;
            row.Name = _kit.ButtonText(button, "", 14f, RowHeight, 32f, TextAlignmentOptions.Left);
            Object.DestroyImmediate(button);
            return row;
        }

    }
}
