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
    /// Builds a page beside the passport and what is on it, by cloning parts of the passport. That brings the game's font,
    /// colours, animations and sounds along. Throws if the passport is not built as expected.
    /// </summary>
    internal sealed class PassportKit
    {
        internal sealed class TextButton
        {
            public Button Button;
            public TextMeshProUGUI Text;
        }

        /// <summary>
        /// Moves a button up a little when hovered. Replaces the button's own animation, which also tilts and bounces on
        /// every click; too much for anything larger than the passport's own buttons.
        /// </summary>
        private sealed class HoverLift : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
        {
            private const float Lift = 2.5f;
            private const float Speed = 30f;

            private RectTransform _box;
            private Shadow _shadow;
            private SFX_PlayOneShot _hoverSound;
            private bool _hovered;
            private bool _focused; // By keyboard or controller. A click also selects, but should not raise.

            public void Init(RectTransform box)
            {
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
        }

        // In canvas units: the passport's canvas is always 720 high.
        public const float Edge = 15f; // The blue cover showing around the paper.
        public const float Gap = 7f; // Around the page.
        public const float Padding = 20f; // So the contents keep a margin within the dotted area.
        public const float ArrowsHeight = 30f; // Room for a row of page arrows.
        private const float DotsMargin = 10f; // The dotted area within the paper, as on the passport.

        // The passport button's hover animation keeps setting its box to about this size.
        public const float AnimatedBox = 60f;
        private const float VanillaBoxScale = 0.85f;

        private readonly PassportManager _manager;
        private readonly RectTransform _cover;
        private readonly List<Object> _created = new List<Object>();
        private readonly Color _paperColor;
        private readonly Color _textColor;
        private readonly string _accent;
        private readonly float _middle;

        public RectTransform Canvas { get; }
        /// <summary>Everything that slides in when the passport opens.</summary>
        public RectTransform Passport { get; }
        public float PassportHalfWidth => _cover.rect.width / 2f;
        /// <summary>The passport's upper page.</summary>
        public RectTransform TopStrip { get; }
        /// <summary>Of a page.</summary>
        public float Height { get; }
        public RectTransform Page { get; private set; }

        public PassportKit(PassportManager manager)
        {
            _manager = manager;
            Canvas canvas = Need(manager.buttons[0].GetComponentInParent<Canvas>(true), "canvas");
            Canvas = (RectTransform)canvas.transform;
            Passport = Child(Canvas, "Panel");
            RectTransform paper = Child(Passport, "Panel");
            _cover = Child(Passport, "BG (3)");
            TopStrip = Child(Passport, "BG (1)");
            _paperColor = Need(Child(paper, "BG").GetComponent<Image>(), "paper").color;
            _textColor = Need(manager.nameText, "text").color;
            // The blue of the labels next to it, such as "Name".
            Transform title = manager.nameText.transform.parent.Find("Title");
            _accent = ColorUtility.ToHtmlStringRGB(title != null && title.TryGetComponent(out TextMeshProUGUI blue)
                ? blue.color : new Color(0.33f, 0.59f, 0.87f));
            Height = paper.rect.height;
            _middle = paper.anchoredPosition.y + (0.5f - paper.pivot.y) * Height;
        }

        /// <summary>Removes the object together with the page.</summary>
        public void Own(Object created) { _created.Add(created); }

        public void Destroy()
        {
            foreach (Object created in _created)
            {
                if (created != null) Object.Destroy(created);
            }
            _created.Clear();
        }

        /// <summary>A blank page in the style of the passport. <see cref="PassportLayout"/> puts it in its place.</summary>
        public RectTransform CreatePage(string name, float width, bool left)
        {
            return Page = CreateSheet(name, new Vector2(left ? 1f : 0f, 0.5f), new Vector2(width, Height), _middle);
        }

        private RectTransform CreateSheet(string name, Vector2 pivot, Vector2 size, float y)
        {
            var sheetRoot = new GameObject(name, typeof(RectTransform)) { layer = Passport.gameObject.layer };
            _created.Add(sheetRoot);
            var rect = (RectTransform)sheetRoot.transform;
            rect.SetParent(Passport, false);
            rect.pivot = pivot;
            rect.sizeDelta = size;
            rect.anchoredPosition = new Vector2(0f, y);

            Stretch(Object.Instantiate(_cover, rect), Edge);
            RectTransform sheet = Object.Instantiate(TopStrip, rect);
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
                part.GetComponent<Image>().color = _paperColor;
                FreeModifier corners = part.GetComponent<FreeModifier>();
                if (corners != null) corners.Radius = Vector4.one * radius;
            }
            return rect;
        }

        /// <summary>Makes words stand out by colour. Never use bold: the game's font is almost unreadable then.</summary>
        public string Accent(string text) { return $"<color=#{_accent}>{text}</color>"; }

        /// <summary>A copy of one of the passport's page arrows.</summary>
        /// <param name="x">Of its middle, from the left of the page.</param>
        /// <param name="y">Of its middle, from the top of the page.</param>
        public GameObject CreateArrow(RectTransform parent, GameObject source, float x, float y, Action action, out TextMeshProUGUI number)
        {
            GameObject arrow = Object.Instantiate(Need(source, "page button"), parent);
            arrow.name = "PeakLayers " + source.name;
            var rect = (RectTransform)arrow.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.localScale = Vector3.one * 0.55f;
            PassportButton unused = arrow.GetComponent<PassportButton>();
            if (unused != null) Object.DestroyImmediate(unused);
            OnClick(Need(arrow.GetComponent<Button>(), "page button"), action);
            number = Need(arrow.GetComponentInChildren<TextMeshProUGUI>(true), "page number");
            return arrow;
        }

        /// <summary>A small button with a word on it, placed from the top left of the page.</summary>
        public TextButton CreateTextButton(RectTransform parent, string text, float size, float x, float y, float width, float height, Action action)
        {
            PassportButton button = CreateButton(parent, text, width, height, action);
            Put((RectTransform)button.transform, x, y, width, height);
            button.icon.gameObject.SetActive(false);
            button.lockedIcon.gameObject.SetActive(false);
            TextMeshProUGUI label = ButtonText(button, text, size, height, 0f, TextAlignmentOptions.Center);
            var created = new TextButton { Button = button.button, Text = label };
            Object.DestroyImmediate(button);
            return created;
        }

        /// <summary>
        /// Clones one of the passport's item buttons and gives it another shape. Its animations set the size of "Box" on
        /// every state change, so scale that to the wanted height, and let its anchors add the width that is missing.
        /// The caller destroys the returned component, which would otherwise act as a button for picking items.
        /// </summary>
        public PassportButton CreateButton(RectTransform parent, string name, float width, float height, Action action)
        {
            PassportButton button = Object.Instantiate(_manager.buttons[0], parent);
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
        public static void Put(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.localScale = Vector3.one;
            // "Box" is this much plus AnimatedBox wide, and then scaled down.
            rect.sizeDelta = new Vector2(width * AnimatedBox / height - AnimatedBox, height);
            rect.anchoredPosition = new Vector2(x + width / 2f, -(y + height / 2f));
        }

        public static void OnClick(Button button, Action action)
        {
            button.onClick = new Button.ButtonClickedEvent(); // Drops the game's own, which is part of the clone.
            button.onClick.AddListener(() => Plugin.Guard("handle a click on the passport's pages", action));
        }

        /// <summary>Text inside a button, so it moves along when the button is animated.</summary>
        public TextMeshProUGUI ButtonText(PassportButton button, string value, float size, float height, float left, TextAlignmentOptions alignment)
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

        public TextMeshProUGUI Text(RectTransform parent, string value, float size, float x, float y, float width, float height, TextAlignmentOptions alignment)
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

        /// <summary>Swaps the button's own animation for a small lift on hover. Keeps its sounds.</summary>
        public static void ReplaceAnimation(PassportButton button)
        {
            button.button.transition = Selectable.Transition.None;
            Animator animator = button.GetComponent<Animator>();
            if (animator != null) animator.enabled = false;
            button.gameObject.AddComponent<HoverLift>().Init(Child(button.transform, "Box"));
            SFX_PlayOneShot clickSound = Sound(button.transform, "SFX Click");
            if (clickSound != null) button.button.onClick.AddListener(clickSound.Play);
        }

        public void Enable(TextButton button, bool enabled)
        {
            button.Button.interactable = enabled;
            button.Text.color = enabled ? _textColor : new Color(_textColor.r, _textColor.g, _textColor.b, 0.7f);
        }

        public static void Stretch(RectTransform rect, float beyond)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.one * (2f * beyond);
        }

        /// <summary>One of a button's sounds, or null. Its animations play them by switching these objects on.</summary>
        public static SFX_PlayOneShot Sound(Transform button, string name)
        {
            Transform found = button.Find(name);
            return found != null ? found.GetComponent<SFX_PlayOneShot>() : null;
        }

        public static RectTransform Child(Transform parent, string name)
        {
            return Need(parent.Find(name) as RectTransform, parent.name + "/" + name);
        }

        public static T Need<T>(T found, string what) where T : Object
        {
            if (found == null) throw new InvalidOperationException("The passport has no " + what + "; its layout may have changed");
            return found;
        }
    }

    /// <summary>Puts the pages beside the passport and makes room for them.</summary>
    internal sealed class PassportLayout
    {
        private const float MinScale = 0.45f; // Both pages fit down to 4:3.

        private readonly RectTransform _canvas;
        private readonly RectTransform _passport;
        private readonly float _halfWidth;
        private readonly float _x;
        private float _fittedWidth = -1f;

        public PassportLayout(PassportKit kit)
        {
            _canvas = kit.Canvas;
            _passport = kit.Passport;
            _halfWidth = kit.PassportHalfWidth;
            _x = _passport.anchoredPosition.x;
        }

        /// <summary>Call when a page has been removed.</summary>
        public void Refit() { _fittedWidth = -1f; }

        /// <summary>
        /// On screens narrower than 16:9 the passport moves aside if only one page needs the room, and otherwise the
        /// pages shrink. Either can be null.
        /// </summary>
        public void Fit(PassportKit left, PassportKit right)
        {
            float width = _canvas.rect.width;
            if (width == _fittedWidth) return;
            _fittedWidth = width;
            float leftNeeds = Needs(left), rightNeeds = Needs(right);
            float free = width - 2f * _halfWidth; // Left and right together.
            float scale = Mathf.Clamp(free / Mathf.Max(1f, leftNeeds + rightNeeds), MinScale, 1f);
            // As close to the middle of the screen as the pages allow.
            float atLeast = leftNeeds * scale - free / 2f, atMost = free / 2f - rightNeeds * scale;
            float shift = atLeast > atMost ? (atLeast + atMost) / 2f : Mathf.Clamp(0f, atLeast, atMost);
            _passport.anchoredPosition = new Vector2(_x + shift, _passport.anchoredPosition.y);
            Place(left, -1f, scale);
            Place(right, 1f, scale);
        }

        private static float Needs(PassportKit page) { return page == null ? 0f : page.Page.rect.width + 2f * (PassportKit.Edge + PassportKit.Gap); }

        private void Place(PassportKit page, float side, float scale)
        {
            if (page == null) return;
            page.Page.localScale = new Vector3(scale, scale, 1f);
            page.Page.anchoredPosition = new Vector2(side * (_halfWidth + (PassportKit.Gap + PassportKit.Edge) * scale), page.Page.anchoredPosition.y);
        }
    }
}
