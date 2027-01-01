using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace PeakLayers
{
    /// <summary>
    /// The saved favorites as pictures, six at a time, on a page of its own right of the passport. Throws if the passport is not built as
    /// expected.
    /// </summary>
    internal sealed class PresetPage
    {
        internal interface IActions
        {
            /// <summary>Whether the worn look would be lost by wearing another.</summary>
            bool IsUnsaved();
            void SavePreset(int slot);
            void WearPreset(int slot);
            void DeletePreset(int slot);
        }

        private sealed class Spot
        {
            public Preset Shown;
            public Button Button;
            public RawImage Picture;
            public Texture2D Texture; // Ours, so it has to be destroyed.
            public Image Border;
            public TextMeshProUGUI Text;
        }

        private const float Width = 200f;
        private const float Padding = PassportKit.Padding;
        private const float TitleHeight = 26f;
        private const float ActionHeight = 26f;
        private const float MessageHeight = 52f;
        private const float Between = 6f;
        private const int Columns = 2;
        private const float Shape = 0.8f; // Width of a picture by its height. The passport's portrait is about the same.
        private const float BorderWidth = 3f;
        private const float AfterDelete = 0.5f; // A double click must not save something in the spot that just became free.

        private readonly PassportManager _manager;
        private readonly IActions _actions;
        private readonly PresetStore _store;
        private readonly Func<byte[], Texture2D> _load;
        private readonly PresetChoice _choice = new PresetChoice();
        private readonly Spot[] _spots = new Spot[Preset.PerPage];
        private readonly TextMeshProUGUI _count;
        private readonly TextMeshProUGUI _message;
        private readonly PassportKit.TextButton _left;
        private readonly PassportKit.TextButton _right;
        private readonly GameObject _previous;
        private readonly GameObject _next;
        private readonly TextMeshProUGUI _previousNumber;
        private readonly TextMeshProUGUI _nextNumber;
        private int _page;
        private int _worn = -1;
        private float _ignoreUntil;

        /// <param name="load">Makes a texture of a preset's picture, or null.</param>
        public PresetPage(PassportManager manager, PresetStore store, IActions actions, Func<byte[], Texture2D> load)
        {
            _manager = manager;
            _actions = actions;
            _store = store;
            _load = load;
            Kit = new PassportKit(manager);
            try
            {
                RectTransform root = Kit.CreatePage("PeakLayers favorites", Width, left: false);
                const float inner = Width - 2f * Padding;
                Kit.Text(root, "Favorites", 17f, Padding, Padding, inner, TitleHeight, TextAlignmentOptions.Left);
                _count = Kit.Text(root, "", 17f, Padding, Padding, inner, TitleHeight, TextAlignmentOptions.Right);

                float actionsTop = Kit.Height - Padding - ActionHeight;
                float arrowsTop = actionsTop - PassportKit.ArrowsHeight;
                float messageTop = arrowsTop - MessageHeight;
                float spotsTop = Padding + TitleHeight + 2f;
                const int rows = Preset.PerPage / Columns;
                float height = Mathf.Min((inner - (Columns - 1) * Between) / Columns / Shape, (messageTop - spotsTop) / rows - Between);
                float width = height * Shape;
                for (int i = 0; i < _spots.Length; i++)
                {
                    float x = Width / 2f + (i % Columns - (Columns - 1) / 2f) * (width + Between);
                    _spots[i] = CreateSpot(root, i, x, spotsTop + i / Columns * (height + Between) + height / 2f, width, height);
                }

                _message = Kit.Text(root, "", 12.5f, Padding, messageTop, inner, MessageHeight, TextAlignmentOptions.Left);
                _message.textWrappingMode = TextWrappingModes.Normal;
                _message.richText = true;

                _previous = Kit.CreateArrow(root, manager.buttonPrev, 50f, arrowsTop + PassportKit.ArrowsHeight / 2f, () => TurnPage(-1), out _previousNumber);
                _next = Kit.CreateArrow(root, manager.buttonNext, Width - 50f, arrowsTop + PassportKit.ArrowsHeight / 2f, () => TurnPage(1), out _nextNumber);

                const float each = (inner - Between) / 2f;
                _left = Kit.CreateTextButton(root, "Replace", 12f, Padding, actionsTop, each, ActionHeight, PressLeft);
                _right = Kit.CreateTextButton(root, "Delete", 12f, Padding + each + Between, actionsTop, each, ActionHeight, PressRight);
            }
            catch
            {
                Destroy();
                throw;
            }
        }

        public PassportKit Kit { get; }

        public void Destroy()
        {
            Kit.Destroy();
            foreach (Spot spot in _spots)
            {
                if (spot?.Texture != null) Object.Destroy(spot.Texture);
            }
        }

        /// <summary>Forgets a warning or a choice that was started.</summary>
        public void Cancel() { _choice.Cancel(); }

        /// <param name="worn">The preset that the player looks like, or -1.</param>
        public void Refresh(int worn)
        {
            _worn = worn;
            ShowPage();
        }

        private void TurnPage(int step)
        {
            _page += step;
            // The warning is about a favorite that is now out of sight. Replacing and deleting can go on here.
            if (_choice.Current == PresetChoice.Step.Confirm) _choice.Cancel();
            ShowPage();
        }

        private void ShowPage()
        {
            GameObject focused = EventSystem.current == null ? null : EventSystem.current.currentSelectedGameObject;
            int pages = _store.Pages;
            _page = Mathf.Clamp(_page, 0, pages - 1);
            for (int i = 0; i < _spots.Length; i++)
            {
                Preset preset = _store[SlotOf(i)];
                if (_spots[i].Shown != preset || preset == null) Fill(_spots[i], SlotOf(i), preset);
            }
            // Like the passport's own: each shows the number of the page it leads to.
            _previous.SetActive(_page > 0);
            _next.SetActive(_page < pages - 1);
            _previousNumber.text = _page.ToString();
            _nextNumber.text = (_page + 2).ToString();
            ShowChoice();
            // With a controller, the game would jump to the passport's first item if the arrow in focus disappears.
            if (focused == null || focused.activeInHierarchy || (focused != _previous && focused != _next)) return;
            GameObject other = focused == _next ? _previous : _next;
            UIInputHandler.SetSelectedObject(other.activeSelf ? other : _spots[0].Button.gameObject);
        }

        /// <summary>The preset spot that is shown in one of the six places.</summary>
        private int SlotOf(int place) { return _page * Preset.PerPage + place; }

        private void Fill(Spot spot, int slot, Preset preset)
        {
            spot.Shown = preset;
            if (spot.Texture != null) Object.Destroy(spot.Texture);
            spot.Texture = preset?.Picture != null ? _load(preset.Picture) : null;
            spot.Picture.texture = spot.Texture;
            spot.Picture.gameObject.SetActive(spot.Texture != null);
            spot.Text.gameObject.SetActive(spot.Texture == null);
            spot.Text.text = preset == null ? "Save here" : (slot + 1).ToString();
            spot.Text.fontSize = preset == null ? 12f : 30f;
        }

        private void ShowChoice()
        {
            PresetChoice.Step step = _choice.Current;
            int count = _store.Count;
            _count.text = count > 0 ? count.ToString() : "";
            for (int i = 0; i < _spots.Length; i++)
            {
                bool marked = SlotOf(i) == (step == PresetChoice.Step.Confirm ? _choice.Slot : _worn);
                _spots[i].Border.color = marked ? _manager.activeBorderColor : _manager.inactiveBorderColor;
            }
            _left.Text.text = step == PresetChoice.Step.Confirm ? "Wear it" : step == PresetChoice.Step.Replace ? "Cancel" : "Replace";
            _right.Text.text = step == PresetChoice.Step.Confirm || step == PresetChoice.Step.Delete ? "Cancel" : "Delete";
            // The button that started a choice also cancels it.
            Kit.Enable(_left, count > 0 && step != PresetChoice.Step.Delete);
            Kit.Enable(_right, count > 0 && step != PresetChoice.Step.Replace);
            _message.text = Message(step, count);
        }

        private string Message(PresetChoice.Step step, int count)
        {
            switch (step)
            {
                case PresetChoice.Step.Confirm: return Kit.Accent("Your look is not saved and will be lost. Wear this one?");
                case PresetChoice.Step.Replace: return Kit.Accent("Choose the favorite to replace with your look");
                case PresetChoice.Step.Delete: return Kit.Accent("Choose the favorite to delete");
            }
            if (count == 0) return "Choose a free spot to save your look";
            return Array.Exists(_spots, spot => spot.Shown == null) ? "Choose a favorite to wear it, or a free spot to save your look"
                : "Choose a favorite to wear it. There are free spots on another page";
        }

        private void PressSpot(int place)
        {
            if (Time.unscaledTime < _ignoreUntil) return;
            int slot = SlotOf(place);
            bool filled = _store[slot] != null;
            Do(_choice.PressSlot(slot, filled, filled && _actions.IsUnsaved()));
            // With a controller, the harmless answer gets the focus.
            if (_choice.Current == PresetChoice.Step.Confirm) UIInputHandler.SetSelectedObject(_right.Button.gameObject);
        }

        private void PressLeft()
        {
            bool answer = _choice.Current == PresetChoice.Step.Confirm;
            Do(_choice.PressLeft());
            if (answer) FocusSpot();
        }

        private void PressRight()
        {
            bool answer = _choice.Current == PresetChoice.Step.Confirm;
            _choice.PressRight();
            ShowChoice();
            if (answer) FocusSpot();
        }

        private void FocusSpot() { UIInputHandler.SetSelectedObject(_spots[_choice.Slot % Preset.PerPage].Button.gameObject); }

        private void Do(PresetChoice.Result result)
        {
            switch (result)
            {
                case PresetChoice.Result.Save: _actions.SavePreset(_choice.Slot); break;
                case PresetChoice.Result.Wear: _actions.WearPreset(_choice.Slot); break;
                case PresetChoice.Result.Delete:
                    _actions.DeletePreset(_choice.Slot);
                    _ignoreUntil = Time.unscaledTime + AfterDelete;
                    break;
            }
            ShowChoice();
        }

        /// <param name="x">Of its middle, from the left of the page.</param>
        /// <param name="y">Of its middle, from the top of the page.</param>
        private Spot CreateSpot(RectTransform root, int place, float x, float y, float width, float height)
        {
            PassportButton button = Kit.CreateButton(root, "favorite", width, PassportKit.AnimatedBox, () => PressSpot(place));
            PassportKit.ReplaceAnimation(button);
            // Without that animation the box can simply fill the button, at its normal scale.
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.localScale = Vector3.one;
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, -y);
            RectTransform box = PassportKit.Child(rect, "Box");
            PassportKit.Stretch(box, 0f);
            box.localScale = Vector3.one;
            PassportKit.Child(rect, "Interactable").sizeDelta = rect.sizeDelta;

            button.lockedIcon.gameObject.SetActive(false);
            // Its corners end up below the border, which is drawn on top.
            PassportKit.Stretch(button.icon.rectTransform, -BorderWidth);
            button.icon.color = Color.white;
            button.icon.material = null;
            button.icon.uvRect = new Rect((1f - Shape) / 2f, 0f, Shape, 1f); // The pictures are square.
            var spot = new Spot
            {
                Button = button.button,
                Picture = button.icon,
                Border = button.border,
                Text = Kit.ButtonText(button, "", 12f, PassportKit.AnimatedBox, 0f, TextAlignmentOptions.Center),
            };
            Object.DestroyImmediate(button);
            return spot;
        }
    }
}
