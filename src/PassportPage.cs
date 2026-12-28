using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.UI.ProceduralImage;
using Object = UnityEngine.Object;

namespace PeakLayers
{
    /// <summary>
    /// The list of worn items on a page of its own left of the passport, and help on another one to the right.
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
            public RectTransform Box;
            public RawImage Icon;
            public RawImage Unknown;
            public Image Border;
            public Material EyeMaterial;
            public TextMeshProUGUI Name;
        }

        /// <summary>Lets a row be dragged to another place in its group. A click still selects it.</summary>
        private sealed class RowDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
        {
            private PassportPage _page;
            private Row _row;
            private bool _active;

            public void Init(PassportPage page, Row row)
            {
                _page = page;
                _row = row;
            }

            public void OnBeginDrag(PointerEventData data)
            {
                if (data.button != PointerEventData.InputButton.Left) return;
                _active = true;
                data.eligibleForClick = false;
                Plugin.Guard("drag a list item", () => _page.BeginRowDrag(_row));
            }

            public void OnDrag(PointerEventData data)
            {
                if (_active) Plugin.Guard("drag a list item", () => _page.DragRow(data));
            }

            public void OnEndDrag(PointerEventData data)
            {
                if (!_active) return;
                _active = false;
                Plugin.Guard("drag a list item", _page._actions.FinishReorder);
            }
        }

        private sealed class TextButton
        {
            public Button Button;
            public TextMeshProUGUI Text;
        }

        // In canvas units: the passport's canvas is always 720 high.
        private const float Width = 240f;
        private const float HelpWidth = 220f;
        private const float Edge = 15f; // The blue cover showing around the paper.
        private const float Gap = 7f; // Around each page.
        private const float DotsMargin = 10f; // The dotted area within the paper, as on the passport.
        private const float Padding = 20f; // So the contents keep a margin within the dotted area.
        private const float RowHeight = 27f;
        private const float RowPitch = 29f;
        private const float HeadingHeight = 24f;
        private const float HeadingGap = 5f; // Part of the above. Rows rise into it when hovered.
        private const float TitleHeight = 26f;
        private const float ActionHeight = 26f;
        private const float ArrowsHeight = 30f;
        private const float MinScale = 0.5f;
        private const float MinHelpScale = 0.65f; // Without room for this, there is only the list.

        // The passport button's hover animation keeps setting its box to about this size.
        private const float AnimatedBox = 60f;
        private const float VanillaBoxScale = 0.85f;

        private readonly PassportManager _manager;
        private readonly IActions _actions;
        private readonly RectTransform _canvas;
        private readonly RectTransform _passport; // Everything that slides in when the passport opens.
        private readonly float _passportX;
        private readonly float _passportHalfWidth;
        private readonly List<Object> _created = new List<Object>();
        private readonly List<Row> _rows = new List<Row>();
        private readonly List<TextMeshProUGUI> _headings = new List<TextMeshProUGUI>();
        private readonly RectTransform _root;
        private readonly float _rowsHeight;
        private readonly TextMeshProUGUI _count;
        private readonly RectTransform _helpRoot;
        private readonly TextMeshProUGUI _help;
        private readonly TextButton _up;
        private readonly TextButton _down;
        private readonly TextButton _reset;
        private readonly TextButton _remove;
        private readonly GameObject _previous;
        private readonly GameObject _next;
        private readonly TextMeshProUGUI _previousNumber;
        private readonly TextMeshProUGUI _nextNumber;
        private readonly Color _textColor;
        private float _fittedWidth = -1f;
        private int _page;
        private int _selected = -1;

        public PassportPage(PassportManager manager, IActions actions)
        {
            _manager = manager;
            _actions = actions;
            try
            {
                Canvas canvas = Need(manager.buttons[0].GetComponentInParent<Canvas>(true), "canvas");
                _canvas = (RectTransform)canvas.transform;
                _passport = Child(_canvas, "Panel");
                RectTransform paper = Child(_passport, "Panel");
                RectTransform cover = Child(_passport, "BG (3)");
                RectTransform topStrip = Child(_passport, "BG (1)");
                Color paperColor = Need(Child(paper, "BG").GetComponent<Image>(), "paper").color;
                _textColor = Need(manager.nameText, "text").color;
                _passportX = _passport.anchoredPosition.x;
                _passportHalfWidth = cover.rect.width / 2f;

                float height = paper.rect.height;
                float middle = paper.anchoredPosition.y + (0.5f - paper.pivot.y) * height;
                _root = CreateSheet("PeakLayers page", new Vector2(1f, 0.5f), new Vector2(Width, height), middle);

                float inner = Width - 2f * Padding;
                Text(_root, "Worn items", 17f, Padding, Padding, inner, TitleHeight, TextAlignmentOptions.Left);
                _count = Text(_root, "", 17f, Padding, Padding, inner, TitleHeight, TextAlignmentOptions.Right);

                float actionsTop = height - Padding - ActionHeight;
                float arrowsTop = actionsTop - ArrowsHeight;
                float rowsTop = Padding + TitleHeight;
                _rowsHeight = arrowsTop - rowsTop;
                // As many as could ever fit, so scrolling through pages creates nothing.
                for (float y = HeadingHeight; y + RowPitch <= _rowsHeight; y += RowPitch) _rows.Add(CreateRow(inner));
                for (int i = 0; i < _rows.Count; i++) _headings.Add(Text(_root, "", 13f, Padding, 0f, inner, HeadingHeight - HeadingGap, TextAlignmentOptions.BottomLeft));

                const float between = 4f;
                float each = (inner - 3f * between) / 4f;
                _up = CreateAction("Up", 0, () => _actions.Move(_selected, true));
                _down = CreateAction("Down", 1, () => _actions.Move(_selected, false));
                _reset = CreateAction("Reset", 2, () => _actions.ResetPlacement(_selected));
                _remove = CreateAction("Remove", 3, () => _actions.Remove(_selected));

                TextButton CreateAction(string text, int column, Action action)
                {
                    PassportButton button = CreateButton(text, each, ActionHeight, () =>
                    {
                        if (_selected >= 0) action();
                    });
                    Put((RectTransform)button.transform, Padding + column * (each + between), actionsTop, each, ActionHeight);
                    button.icon.gameObject.SetActive(false);
                    button.lockedIcon.gameObject.SetActive(false);
                    TextMeshProUGUI label = ButtonText(button, text, 12f, ActionHeight, 0f, TextAlignmentOptions.Center);
                    var created = new TextButton { Button = button.button, Text = label };
                    Object.DestroyImmediate(button);
                    return created;
                }

                _previous = CreateArrow(manager.buttonPrev, -1, 60f, out _previousNumber);
                _next = CreateArrow(manager.buttonNext, 1, Width - 60f, out _nextNumber);

                GameObject CreateArrow(GameObject source, int step, float x, out TextMeshProUGUI number)
                {
                    GameObject arrow = Object.Instantiate(Need(source, "page button"), _root);
                    arrow.name = "PeakLayers " + source.name;
                    var rect = (RectTransform)arrow.transform;
                    rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
                    rect.anchoredPosition = new Vector2(x, -(arrowsTop + ArrowsHeight / 2f));
                    rect.localScale = Vector3.one * 0.55f;
                    PassportButton unused = arrow.GetComponent<PassportButton>();
                    if (unused != null) Object.DestroyImmediate(unused);
                    OnClick(Need(arrow.GetComponent<Button>(), "page button"), () =>
                    {
                        _page += step;
                        ShowRows();
                    });
                    number = Need(arrow.GetComponentInChildren<TextMeshProUGUI>(true), "page number");
                    return arrow;
                }

                // Its height follows from the text, down from the same top edge as the passport's.
                _helpRoot = CreateSheet("PeakLayers help", new Vector2(0f, 1f), new Vector2(HelpWidth, height), middle + height / 2f);
                float helpInner = HelpWidth - 2f * Padding;
                Text(_helpRoot, "Controls", 17f, Padding, Padding, helpInner, TitleHeight, TextAlignmentOptions.Left);
                _help = Text(_helpRoot, "", 13.5f, Padding, Padding + TitleHeight + 4f, helpInner, 0f, TextAlignmentOptions.TopLeft);
                _help.textWrappingMode = TextWrappingModes.Normal;
                _help.overflowMode = TextOverflowModes.Overflow;
                _help.richText = true;
                _help.paragraphSpacing = 35f;

                // A blank page in the style of the passport.
                RectTransform CreateSheet(string name, Vector2 pivot, Vector2 size, float y)
                {
                    var sheetRoot = new GameObject(name, typeof(RectTransform)) { layer = _passport.gameObject.layer };
                    _created.Add(sheetRoot);
                    var rect = (RectTransform)sheetRoot.transform;
                    rect.SetParent(_passport, false);
                    rect.pivot = pivot;
                    rect.sizeDelta = size;
                    rect.anchoredPosition = new Vector2(0f, y);

                    Stretch(Object.Instantiate(cover, rect), Edge);
                    RectTransform sheet = Object.Instantiate(topStrip, rect);
                    Stretch(sheet, 0f);
                    sheet.GetComponent<Image>().color = paperColor;
                    FreeModifier corners = sheet.GetComponent<FreeModifier>();
                    if (corners != null) corners.Radius = Vector4.one * 12f;
                    foreach (RectTransform child in sheet.Cast<RectTransform>().ToArray())
                    {
                        if (child.name.StartsWith("Dots")) Stretch(child, -DotsMargin);
                        else Object.DestroyImmediate(child.gameObject);
                    }
                    return rect;
                }
            }
            catch
            {
                Destroy(); // Leave no half-built page in the passport.
                throw;
            }
        }

        public void Destroy()
        {
            foreach (Object created in _created)
            {
                if (created != null) Object.Destroy(created);
            }
            _created.Clear();
            if (_passport != null) _passport.anchoredPosition = new Vector2(_passportX, _passport.anchoredPosition.y);
        }

        /// <summary>
        /// Makes room for the pages. Where there is too little beside the passport, it moves aside and the pages shrink. On
        /// screens as narrow as 4:3 there is no help page.
        /// </summary>
        public void Fit()
        {
            float width = _canvas.rect.width;
            if (width == _fittedWidth) return;
            _fittedWidth = width;
            const float around = 2f * Edge + 2f * Gap;
            const float list = Width + around;
            const float both = list + HelpWidth + around;
            float free = width - 2f * _passportHalfWidth; // Left and right together.
            bool help = free / both >= MinHelpScale;
            float scale = Mathf.Clamp(free / (help ? both : list), MinScale, 1f);
            float shift = Mathf.Max(0f, list * scale - free / 2f); // The list is the wider page.
            _passport.anchoredPosition = new Vector2(_passportX + shift, _passport.anchoredPosition.y);
            float beside = _passportHalfWidth + (Gap + Edge) * scale;
            _root.localScale = _helpRoot.localScale = new Vector3(scale, scale, 1f);
            _root.anchoredPosition = new Vector2(-beside, _root.anchoredPosition.y);
            _helpRoot.anchoredPosition = new Vector2(beside, _helpRoot.anchoredPosition.y);
            _helpRoot.gameObject.SetActive(help);
        }

        /// <param name="tab">The open tab's type, or null if it is not one for items.</param>
        /// <param name="selected">Index of the selected item, or -1. The list turns to its page.</param>
        public void Refresh(LayerType? tab, int selected, bool hatForced)
        {
            _selected = selected;
            List<Layer> items = LocalLayers.Look?.Items ?? new List<Layer>();
            if (selected >= 0)
            {
                int page = Pages(items).FindIndex(p => p.Contains(selected));
                if (page >= 0) _page = page;
            }
            _count.text = items.Count >= Layer.Budget ? $"Full: {items.Count}/{Layer.Budget}" : $"{items.Count}/{Layer.Budget}";
            Enable(_up, selected >= 0 && ItemList.Neighbour(items, selected, true) >= 0);
            Enable(_down, selected >= 0 && ItemList.Neighbour(items, selected, false) >= 0);
            Enable(_reset, selected >= 0);
            Enable(_remove, selected >= 0);
            ShowHelp(tab, hatForced);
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
            const string turnHead = "<b>Right-drag</b> the portrait to turn the head";
            const string reorder = "<b>Drag</b> in the list to change which item is on top";
            var lines = new List<string>();
            if (tab == null)
            {
                lines.Add("<b>Click</b> an item in the list or on the portrait to edit it");
                lines.Add(turnHead);
                lines.Add(reorder);
            }
            else if (tab == LayerType.Hat)
            {
                if (hatForced) lines.Add("<b>Your outfit comes with its own hat</b>");
                lines.Add("<b>Click</b> a hat to wear it or take it off");
                lines.Add("<b>Drag</b> on the portrait to move the hat");
                lines.Add("<b>Scroll</b> on the portrait to turn the hat");
                lines.Add(turnHead);
            }
            else
            {
                lines.Add("<b>Click</b> an item to add or remove it");
                lines.Add("<b>Shift+click</b> an item to add another copy");
                lines.Add("<b>Drag</b> on the portrait to move an item");
                lines.Add("<b>Scroll</b> on the portrait to rotate the selected item");
                lines.Add(turnHead);
                lines.Add(reorder);
                if (tab == LayerType.Eyes) lines.Add("Eyes come in pairs that mirror each other");
            }
            _help.text = string.Join("\n", lines);
            float width = HelpWidth - 2f * Padding;
            float height = _help.GetPreferredValues(_help.text, width, 10000f).y;
            _help.rectTransform.sizeDelta = new Vector2(width, height);
            _helpRoot.sizeDelta = new Vector2(HelpWidth, height + TitleHeight + 4f + 2f * Padding);
        }

        /// <summary>Rows are too wide for the tilting that the buttons' animation does. Call after animations have run.</summary>
        public void StopWobble()
        {
            foreach (Row row in _rows) row.Box.localRotation = new Quaternion(0f, 0f, 0f, 1f);
        }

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
            // Raises the row it is now in, instead of the one where the drag began.
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(nearest.Button.gameObject);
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
            PassportButton button = CreateButton("row", width, RowHeight, () => _actions.Select(row.Item));
            Put((RectTransform)button.transform, Padding, 0f, width, RowHeight);
            foreach (RawImage image in new[] { button.icon, button.lockedIcon })
            {
                RectTransform rect = image.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 0.5f);
                rect.sizeDelta = Vector2.one * (AnimatedBox - 10f);
                rect.anchoredPosition = new Vector2(8f, 0f);
            }
            row.Button = button.button;
            row.Box = Child(button.transform, "Box");
            button.gameObject.AddComponent<RowDrag>().Init(this, row);
            row.Icon = button.icon;
            row.Unknown = button.lockedIcon;
            row.Border = button.border;
            row.EyeMaterial = button.eyeMaterial;
            row.Name = ButtonText(button, "", 14f, RowHeight, 32f, TextAlignmentOptions.Left);
            Object.DestroyImmediate(button);
            return row;
        }

        /// <summary>
        /// Clones one of the passport's item buttons and gives it another shape. Its animations set the size of "Box" on
        /// every state change, so scale that to the wanted height, and let its anchors add the width that is missing.
        /// The caller destroys the returned component, which would otherwise act as a button for picking items.
        /// </summary>
        private PassportButton CreateButton(string name, float width, float height, Action action)
        {
            PassportButton button = Object.Instantiate(_manager.buttons[0], _root);
            button.name = "PeakLayers " + name;
            float scale = height / AnimatedBox;
            RectTransform box = Child(button.transform, "Box");
            box.anchorMin = new Vector2(0f, 0.5f);
            box.anchorMax = new Vector2(1f, 0.5f);
            box.localScale = new Vector3(scale, scale, 1f);
            box.sizeDelta = Vector2.one * AnimatedBox;
            RectTransform clickable = Child(button.transform, "Interactable");
            clickable.localScale = Vector3.one;
            clickable.sizeDelta = new Vector2(width, height);
            // Square, and its size is animated too. The passport's page buttons switch it off the same way.
            Transform flash = box.Find("Flash");
            if (flash != null && flash.TryGetComponent(out Graphic graphic)) graphic.enabled = false;
            // Keep the border as thick as on the passport's own buttons.
            if (Need(button.border, "border") is ProceduralImage border) border.BorderWidth *= VanillaBoxScale / scale;
            OnClick(Need(button.button, "button"), action);
            button.gameObject.SetActive(true);
            return button;
        }

        /// <summary>Places a button made by <see cref="CreateButton"/>, from the top left of the page.</summary>
        private static void Put(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.localScale = Vector3.one;
            // "Box" is this much plus AnimatedBox wide, and then scaled down.
            rect.sizeDelta = new Vector2(width * AnimatedBox / height - AnimatedBox, height);
            rect.anchoredPosition = new Vector2(x + width / 2f, -(y + height / 2f));
        }

        private static void OnClick(Button button, Action action)
        {
            button.onClick = new Button.ButtonClickedEvent(); // Drops the game's own, which is part of the clone.
            button.onClick.AddListener(() => Plugin.Guard("handle a click on the item list", action));
        }

        /// <summary>Text inside a button, so it moves along when the button is animated.</summary>
        private TextMeshProUGUI ButtonText(PassportButton button, string value, float size, float height, float left, TextAlignmentOptions alignment)
        {
            float scale = height / AnimatedBox;
            TextMeshProUGUI text = Text(Child(button.transform, "Box"), value, size / scale, 0f, 0f, 0f, 0f, alignment);
            RectTransform rect = text.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left / scale, 0f);
            rect.offsetMax = new Vector2(left > 0f ? -8f : 0f, 0f);
            return text;
        }

        private TextMeshProUGUI Text(RectTransform parent, string value, float size, float x, float y, float width, float height, TextAlignmentOptions alignment)
        {
            TextMeshProUGUI text = Object.Instantiate(_manager.nameText, parent);
            text.name = "PeakLayers text";
            text.text = value;
            text.enableAutoSizing = false;
            text.fontSize = size;
            text.alignment = alignment;
            text.margin = Vector4.zero;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false; // Clicks belong to the button around it.
            RectTransform rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.localScale = Vector3.one;
            rect.localRotation = new Quaternion(0f, 0f, 0f, 1f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, -y);
            text.gameObject.SetActive(true);
            return text;
        }

        private void Enable(TextButton button, bool enabled)
        {
            button.Button.interactable = enabled;
            button.Text.color = enabled ? _textColor : new Color(_textColor.r, _textColor.g, _textColor.b, 0.7f);
        }

        private static void Stretch(RectTransform rect, float beyond)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.one * (2f * beyond);
        }

        private static RectTransform Child(Transform parent, string name)
        {
            return Need(parent.Find(name) as RectTransform, parent.name + "/" + name);
        }

        private static T Need<T>(T found, string what) where T : Object
        {
            if (found == null) throw new InvalidOperationException("The passport has no " + what + "; its layout may have changed");
            return found;
        }
    }
}
