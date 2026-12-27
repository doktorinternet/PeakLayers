using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PeakLayers
{
    /// <summary>Editing on the passport's accessory tab: drag items on the portrait, manage them in a small list.</summary>
    internal sealed class PassportEditor : MonoBehaviour
    {
        private const float RollPerNotch = 5f;
        private const float RollCommitDelay = 0.4f;
        private const int PickSize = 256;
        private const int PickRadius = 3;
        private const int PickThreshold = 12;
        private const int VisibleRows = 12;
        private const float RowHeight = 26f;
        private const float LabelWidth = 160f; // Leaves room for the scrollbar.

        private const string Help = "Click an item: add or remove it\n"
            + "Shift+click an item: add another copy\n"
            + "Drag on the portrait: move an item\n"
            + "Scroll on the portrait: rotate the selected item\n"
            + "Right-drag on the portrait: turn the head";

        private static readonly AccessTools.FieldRef<PassportButton, CustomizationOption> ButtonOption =
            AccessTools.FieldRefAccess<PassportButton, CustomizationOption>("currentOption");

        private PassportManager _manager;
        private RawImage _portrait;
        private Quaternion _dummyRotation;
        private bool _editing;
        private int _selected = -1;
        private bool _dragging;
        private Vector3 _grab;
        private float _commitAt = -1f;
        private Vector2 _scroll;
        private Rect _window = new Rect(20f, 200f, 330f, 0f);

        private static List<Layer> Layers => LocalLayers.Look?.Items;

        private static bool Edits(LayerType type) { return LocalLayers.Look != null && LocalLayers.Look.Edits(type); }

        private void Awake()
        {
            _manager = GetComponent<PassportManager>();
            _dummyRotation = _manager.dummy.transform.localRotation;
            _portrait = _manager.uiObject.GetComponentsInChildren<RawImage>(true)
                .FirstOrDefault(image => image.texture != null && image.texture == _manager.dummyCamera.targetTexture);
            if (_portrait == null) Plugin.Log.LogError("Passport portrait not found; items can be stacked but not dragged");
        }

        // ---- Called from patches ----

        public static void ImportIfNeeded(LayerType type)
        {
            if (!Edits(type)) LocalLayers.ImportVanilla(type, Catalog.WornItem(type));
        }

        public void OnOptionClicked(CustomizationOption option)
        {
            ImportIfNeeded(LayerType.Accessory);
            bool addCopy = Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
            int existing = Layers.FindLastIndex(layer => IsAccessory(layer, option.name));
            if (Catalog.IsNone(option))
            {
                Layers.RemoveAll(layer => layer.Type == LayerType.Accessory);
                _selected = -1;
            }
            else if (existing >= 0 && !addCopy)
            {
                Layers.RemoveAt(existing);
                _selected = Layers.Count - 1;
            }
            else if (Layers.Count < Layer.Budget)
            {
                Layers.Add(new Layer(option.name));
                _selected = Layers.Count - 1;
            }
            else
            {
                Plugin.Log.LogInfo($"Already wearing the maximum of {Layer.Budget} items");
                return;
            }
            _dragging = false;
            LocalLayers.Commit();
        }

        /// <summary>
        /// What the game itself should store as the worn item of a type: our top one, or the "none" entry. Returns -1
        /// and null if nothing is worn and the type has no such entry.
        /// </summary>
        public static int VanillaIndex(LayerType type, out CustomizationOption option)
        {
            Layer top = LocalLayers.Look.Top(type, layer => Catalog.Find(layer) != null);
            option = top != null ? Catalog.Find(top) : Catalog.None(type);
            return option == null ? -1 : System.Array.IndexOf(Catalog.Options(type), option);
        }

        public static void Highlight(PassportManager manager)
        {
            if (manager.activeType != Customization.Type.Accessory || !Edits(LayerType.Accessory)) return;
            foreach (PassportButton button in manager.buttons)
            {
                CustomizationOption option = ButtonOption(button);
                if (option == null) continue;
                bool worn = Catalog.IsNone(option)
                    ? !Layers.Any(layer => layer.Type == LayerType.Accessory)
                    : Layers.Any(layer => IsAccessory(layer, option.name));
                button.border.color = worn ? manager.activeBorderColor : manager.inactiveBorderColor;
            }
        }

        private static bool IsAccessory(Layer layer, string item)
        {
            return layer.Type == LayerType.Accessory && layer.Item == item;
        }

        // ---- Editing ----

        private void Update()
        {
            bool editing = _manager.isOpen && _manager.activeType == Customization.Type.Accessory && Edits(LayerType.Accessory);
            if (editing != _editing)
            {
                _editing = editing;
                if (!editing) StopEditing();
            }
            if (!editing || Mouse.current == null) return;

            if (_portrait != null) HandleMouse(Mouse.current);
            if (_commitAt >= 0f && Time.unscaledTime >= _commitAt) CommitNow();
        }

        private void OnDisable() { StopEditing(); }

        private void StopEditing()
        {
            if (_dragging || _commitAt >= 0f) CommitNow();
            _dragging = false;
            if (_manager != null && _manager.dummy != null) _manager.dummy.transform.localRotation = _dummyRotation;
        }

        private void HandleMouse(Mouse mouse)
        {
            Vector2 screen = mouse.position.ReadValue();
            Vector2 uv = PortraitPoint(screen);
            bool overPortrait = uv.x >= 0f && uv.x <= 1f && uv.y >= 0f && uv.y <= 1f && !OverWindow(screen);
            LayerRig rig = PreviewRig();
            if (rig == null) return;

            if (overPortrait && mouse.rightButton.isPressed)
            {
                _manager.dummy.transform.Rotate(0f, -mouse.delta.ReadValue().x * 0.5f, 0f, Space.Self);
            }

            if (overPortrait && mouse.leftButton.wasPressedThisFrame)
            {
                int picked = PickLayer(rig, uv);
                if (picked >= 0) _selected = picked;
                if (HasSelection())
                {
                    _dragging = true;
                    _grab = Placement.Inverse(Placement.Rotation(Layers[_selected])) * HeadDirection(rig, uv);
                }
            }

            if (_dragging && HasSelection())
            {
                if (mouse.leftButton.isPressed)
                {
                    Placement.MoveTo(Layers[_selected], _grab, HeadDirection(rig, uv));
                    LayerRig.RebuildFor(null);
                }
                else
                {
                    CommitNow();
                }
            }

            float scroll = mouse.scroll.ReadValue().y;
            if (overPortrait && scroll != 0f && HasSelection())
            {
                // Spin about the point under the cursor, so the item turns in place.
                Layer layer = Layers[_selected];
                Vector3 point = HeadDirection(rig, uv);
                Vector3 grab = _dragging ? _grab : Placement.Inverse(Placement.Rotation(layer)) * point;
                layer.Roll = Placement.WrapDegrees(layer.Roll + Mathf.Sign(scroll) * RollPerNotch);
                Placement.MoveTo(layer, grab, point);
                LayerRig.RebuildFor(null);
                _commitAt = Time.unscaledTime + RollCommitDelay;
            }
        }

        private void CommitNow()
        {
            _dragging = false;
            _commitAt = -1f;
            LocalLayers.Commit();
        }

        private bool HasSelection() { return _selected >= 0 && _selected < Layers.Count; }

        private LayerRig PreviewRig()
        {
            return _manager.dummy.refs.accessoryRenderer.transform.parent.GetComponent<LayerRig>();
        }

        private Vector2 PortraitPoint(Vector2 screen)
        {
            Canvas canvas = _portrait.canvas;
            Camera camera = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            RectTransform rect = _portrait.rectTransform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, screen, camera, out Vector2 local))
            {
                return new Vector2(-1f, -1f);
            }
            return new Vector2((local.x - rect.rect.xMin) / rect.rect.width, (local.y - rect.rect.yMin) / rect.rect.height);
        }

        private Vector3 HeadDirection(LayerRig rig, Vector2 uv)
        {
            Ray ray = _manager.dummyCamera.ViewportPointToRay(uv);
            Transform face = rig.transform;
            Transform card = rig.AccessoryCard;
            return Placement.HeadDirection(face.InverseTransformPoint(ray.origin), face.InverseTransformVector(ray.direction),
                card.localPosition, Placement.CardRadius * card.localScale.x, out _);
        }

        /// <summary>
        /// Finds the topmost item drawn at a point by rendering the preview with one item at a time and looking for
        /// a changed pixel. Slower than maths, but correct for any texture and only done on a click.
        /// </summary>
        private int PickLayer(LayerRig rig, Vector2 uv)
        {
            if (rig.Cards.Count == 0) return -1;
            Camera camera = _manager.dummyCamera;
            RenderTexture shown = camera.targetTexture;
            RenderTexture previous = RenderTexture.active;
            RenderTexture target = RenderTexture.GetTemporary(PickSize, PickSize, 24, RenderTextureFormat.ARGB32);
            const int size = PickRadius * 2 + 1;
            var pixels = new Texture2D(size, size, TextureFormat.RGBA32, false);
            int x = Mathf.Clamp((int)(uv.x * PickSize) - PickRadius, 0, PickSize - size);
            int y = Mathf.Clamp((int)(uv.y * PickSize) - PickRadius, 0, PickSize - size);

            Color32[] Snapshot()
            {
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(x, y, size, size), 0, 0, false);
                return pixels.GetPixels32();
            }

            try
            {
                camera.targetTexture = target;
                foreach (LayerRig.Card card in rig.Cards) card.Renderer.forceRenderingOff = true;
                Color32[] bare = Snapshot();
                foreach (LayerRig.Card card in rig.Cards.OrderByDescending(c => c.Material.renderQueue))
                {
                    card.Renderer.forceRenderingOff = false;
                    Color32[] worn = Snapshot();
                    card.Renderer.forceRenderingOff = true;
                    for (int i = 0; i < worn.Length; i++)
                    {
                        int change = Mathf.Abs(worn[i].r - bare[i].r) + Mathf.Abs(worn[i].g - bare[i].g) + Mathf.Abs(worn[i].b - bare[i].b);
                        if (change > PickThreshold) return card.LayerIndex;
                    }
                }
                return -1;
            }
            finally
            {
                foreach (LayerRig.Card card in rig.Cards) card.Renderer.forceRenderingOff = false;
                camera.targetTexture = shown;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Destroy(pixels);
            }
        }

        // ---- List window ----

        private static float GuiScale => Mathf.Max(1f, Screen.height / 1080f);

        private bool OverWindow(Vector2 screen)
        {
            return _window.Contains(new Vector2(screen.x, Screen.height - screen.y) / GuiScale);
        }

        private void OnGUI()
        {
            if (!_editing || Layers == null) return;
            GUI.matrix = Matrix4x4.Scale(new Vector3(GuiScale, GuiScale, 1f));
            _window.height = 0f; // Let it shrink again when items are removed.
            _window = GUILayout.Window(0x5045414B, _window, DrawWindow, $"Accessories ({Layers.Count}/{Layer.Budget})");
        }

        private void DrawWindow(int id)
        {
            bool changed = false;
            // Decided up front: controls must not appear or vanish halfway through a click.
            bool showReset = HasSelection();
            bool scrolls = Layers.Count > VisibleRows;
            GUILayout.Label(Help);
            // Short lists get their natural height. A scroll view that is slightly too low shows scrollbars, and those
            // take up room themselves, so it can stay too low after the list grows. Hence no horizontal one either.
            if (scrolls)
            {
                _scroll = GUILayout.BeginScrollView(_scroll, false, true, GUIStyle.none, GUI.skin.verticalScrollbar,
                    GUILayout.Height(VisibleRows * RowHeight));
            }
            // Top of the list is drawn on top.
            for (int i = Layers.Count - 1; i >= 0; i--)
            {
                Layer layer = Layers[i];
                GUILayout.BeginHorizontal();
                string label = Catalog.Find(layer) != null ? Label(layer.Item) : Label(layer.Item) + " (missing)";
                if (GUILayout.Toggle(i == _selected, label, GUI.skin.button, GUILayout.Width(LabelWidth)) && i != _selected) _selected = i;
                if (GUILayout.Button("Up") && i < Layers.Count - 1) { Swap(i, i + 1); changed = true; }
                if (GUILayout.Button("Down") && i > 0) { Swap(i, i - 1); changed = true; }
                if (GUILayout.Button("X"))
                {
                    Layers.RemoveAt(i);
                    if (_selected >= i) _selected--;
                    changed = true;
                }
                GUILayout.EndHorizontal();
                if (changed) break; // The list moved under us; draw the rest next frame.
            }
            if (scrolls) GUILayout.EndScrollView();

            if (showReset && GUILayout.Button("Reset selected position") && HasSelection())
            {
                Layers[_selected].ResetPlacement();
                changed = true;
            }
            GUI.DragWindow();
            if (changed) ApplyListChange();
        }

        private static string Label(string item)
        {
            const string prefix = "Accessory_";
            return (item.StartsWith(prefix) ? item.Substring(prefix.Length) : item).Replace('_', ' ');
        }

        private void Swap(int from, int to)
        {
            (Layers[from], Layers[to]) = (Layers[to], Layers[from]);
            _selected = to;
        }

        private void ApplyListChange()
        {
            _dragging = false;
            LocalLayers.Commit();
            CharacterCustomization.SetCharacterAccessory(VanillaIndex(LayerType.Accessory, out _));
            _manager.dummy.UpdateDummy();
            Highlight(_manager);
        }
    }
}
