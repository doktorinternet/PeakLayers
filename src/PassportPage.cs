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

        /// <summary>
        /// Moves a row up a little when hovered, and lets it be dragged to another place in its group. Replaces the
        /// button's own animation, which also tilts and bounces on every click; too much for something this wide.
        /// </summary>
        private sealed class RowInput : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler,
            IBeginDragHandler, IDragHandler, IEndDragHandler
        {
            private const float Lift = 2.5f;
            private const float Speed = 30f;

            private PassportPage _page;
            private Row _row;
            private RectTransform _box;
            private Shadow _shadow;
            private SFX_PlayOneShot _hoverSound;
            private bool _hovered;
            private bool _focused; // By keyboard or controller. A click also selects, but should not raise.
            private bool _dragging;

            public void Init(PassportPage page, Row row, RectTransform box)
            {
                _page = page;
                _row = row;
                _box = box;
                _shadow = box.GetComponent<Shadow>();
                _hoverSound = Sound(transform, "SFX Hover (1)");
            }

            public void OnPointerEnter(PointerEventData data)
            {
                _hovered = true;
                PlayHover();
            }

            public void OnPointerExit(PointerEventData data) { _hovered = false; }

            public void OnSelect(BaseEventData data)
            {
                _focused = !(data is PointerEventData);
                if (_focused) PlayHover();
            }

            public void OnDeselect(BaseEventData data) { _focused = false; }

            private void PlayHover()
            {
                if (_hoverSound != null) _hoverSound.Play();
            }

            private void OnDisable() { _hovered = _focused = false; }

            private void Update()
            {
                float target = _hovered || _focused ? Lift : 0f;
                float y = Mathf.MoveTowards(_box.anchoredPosition.y, target, Speed * Time.unscaledDeltaTime);
                if (y == _box.anchoredPosition.y) return;
                _box.anchoredPosition = new Vector2(_box.anchoredPosition.x, y);
                if (_shadow == null) return;
                _shadow.enabled = y > 0f;
                _shadow.effectDistance = new Vector2(0f, -y / _box.localScale.y);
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

        private sealed class TextButton
        {
            public Button Button;
            public TextMeshProUGUI Text;
        }

        // In canvas units: the passport's canvas is always 720 high.
        private const float Width = 240f;
        private const float Edge = 15f; // The blue cover showing around the paper.
        private const float Gap = 7f; // Around the page.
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
        private readonly TextMeshProUGUI _helpLeft;
        private readonly TextMeshProUGUI _helpRight;
        private readonly string _accent;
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
                // The blue of the labels next to it, such as "Name".
                Transform title = manager.nameText.transform.parent.Find("Title");
                _accent = ColorUtility.ToHtmlStringRGB(title != null && title.TryGetComponent(out TextMeshProUGUI blue)
                    ? blue.color : new Color(0.33f, 0.59f, 0.87f));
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
                        KeepFocus(ShowRows);
                    });
                    number = Need(arrow.GetComponentInChildren<TextMeshProUGUI>(true), "page number");
                    return arrow;
                }

                // Only the lowest part of the passport's upper page is on screen, at any resolution.
                const float margin = 22f, helpHeight = 62f;
                float helpTop = topStrip.rect.height - 14f - helpHeight;
                float half = topStrip.rect.width / 2f - margin;
                _helpLeft = CreateHelp(margin);
                _helpRight = CreateHelp(margin + half);

                TextMeshProUGUI CreateHelp(float x)
                {
                    TextMeshProUGUI help = Text(topStrip, "", 14f, x, helpTop, half, helpHeight, TextAlignmentOptions.TopLeft);
                    help.richText = true;
                    _created.Add(help.gameObject);
                    return help;
                }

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
                    foreach (RectTransform child in sheet.Cast<RectTransform>().ToArray())
                    {
                        if (!child.name.StartsWith("Dots")) Object.DestroyImmediate(child.gameObject);
                    }
                    // The dots are tiled, so their own corners cannot be rounded. Clip them, as the passport does.
                    RectTransform clip = Object.Instantiate(sheet, sheet);
                    foreach (RectTransform child in sheet.Cast<RectTransform>().ToArray())
                    {
                        if (child != clip) Object.DestroyImmediate(child.gameObject);
                    }
                    Stretch(clip, -DotsMargin);
                    foreach (RectTransform dots in clip) Stretch(dots, 0f);
                    clip.gameObject.AddComponent<Mask>();
                    Style(sheet, 14f);
                    Style(clip, 10f);

                    void Style(RectTransform part, float radius)
                    {
                        part.GetComponent<Image>().color = paperColor;
                        FreeModifier corners = part.GetComponent<FreeModifier>();
                        if (corners != null) corners.Radius = Vector4.one * radius;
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
        /// Makes room for the page. On screens narrower than 16:9 the passport moves aside, and on very narrow ones the
        /// page shrinks as well.
        /// </summary>
        public void Fit()
        {
            float width = _canvas.rect.width;
            if (width == _fittedWidth) return;
            _fittedWidth = width;
            const float needed = Width + 2f * Edge + 2f * Gap;
            float free = width - 2f * _passportHalfWidth; // Left and right together.
            float scale = Mathf.Clamp(free / needed, MinScale, 1f);
            float shift = Mathf.Max(0f, needed * scale - free / 2f);
            _passport.anchoredPosition = new Vector2(_passportX + shift, _passport.anchoredPosition.y);
            _root.localScale = new Vector3(scale, scale, 1f);
            _root.anchoredPosition = new Vector2(-_passportHalfWidth - (Gap + Edge) * scale, _root.anchoredPosition.y);
        }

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
            Enable(_up, selected >= 0 && ItemList.Neighbour(items, selected, true) >= 0);
            Enable(_down, selected >= 0 && ItemList.Neighbour(items, selected, false) >= 0);
            Enable(_reset, selected >= 0);
            Enable(_remove, selected >= 0);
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

        /// <summary>Makes words stand out by colour. Never use bold: the game's font is almost unreadable then.</summary>
        private string Accent(string text) { return $"<color=#{_accent}>{text}</color>"; }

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
            // Instead of the button's own animation.
            row.Button.transition = Selectable.Transition.None;
            Animator animator = button.GetComponent<Animator>();
            if (animator != null) animator.enabled = false;
            button.gameObject.AddComponent<RowInput>().Init(this, row, Child(button.transform, "Box"));
            SFX_PlayOneShot clickSound = Sound(button.transform, "SFX Click");
            if (clickSound != null) row.Button.onClick.AddListener(clickSound.Play);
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

        /// <summary>One of a button's sounds, or null. Its animations play them by switching these objects on.</summary>
        private static SFX_PlayOneShot Sound(Transform button, string name)
        {
            Transform found = button.Find(name);
            return found != null ? found.GetComponent<SFX_PlayOneShot>() : null;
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
