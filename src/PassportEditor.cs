using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PeakLayers
{
    /// <summary>Editing on the passport's accessory, eyes, mouth and hat tabs: drag items on the portrait, manage them in a small list.</summary>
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

        private const string PairHelp = "\nEyes are placed in pairs that mirror each other";

        private const string HatHelp = "Click a hat: wear it, or take it off\n"
            + "Drag on the portrait: move the hat\n"
            + "Scroll on the portrait: turn the hat\n"
            + "Right-drag on the portrait: turn the head";

        private static readonly AccessTools.FieldRef<PassportButton, CustomizationOption> ButtonOption =
            AccessTools.FieldRefAccess<PassportButton, CustomizationOption>("currentOption");

        private PassportManager _manager;
        private RawImage _portrait;
        private Quaternion _dummyRotation;
        private LayerType? _editing; // The type whose tab is open, if it can be edited.
        private int _selected = -1;
        private bool _dragging;
        private Vector3 _grab;
        private bool _grabMirrored; // Holding the mirrored half of a pair.
        private Quaternion _grabStart; // For hats: how it was when grabbed. _grab is then where, in Face space.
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

        /// <summary>Returns false if we do not manage this type, so the game should handle the click.</summary>
        public bool OnOptionClicked(CustomizationOption option)
        {
            var type = (LayerType)option.type;
            ImportIfNeeded(type);
            if (!Edits(type)) return false;
            bool addCopy = type != LayerType.Hat && Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
            int existing = Layers.FindLastIndex(layer => Is(layer, type, option.name));
            if (Catalog.IsNone(option))
            {
                Layers.RemoveAll(layer => layer.Type == type);
                _selected = -1;
            }
            else if (existing >= 0 && !addCopy)
            {
                Layers.RemoveAt(existing);
                _selected = Layers.FindLastIndex(layer => layer.Type == type);
            }
            else if (type == LayerType.Hat && Layers.Exists(layer => layer.Type == type))
            {
                // Only one hat at a time. The new one goes where the old one was.
                _selected = Layers.FindLastIndex(layer => layer.Type == type);
                Layers[_selected].Item = option.name;
            }
            else if (Layers.Count < Layer.Budget)
            {
                Layers.Add(new Layer(option.name) { Type = type });
                _selected = Layers.Count - 1;
            }
            else
            {
                Plugin.Log.LogInfo($"Already wearing the maximum of {Layer.Budget} items");
                return true;
            }
            _dragging = false;
            LocalLayers.Commit();
            return true;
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
            var type = (LayerType)manager.activeType;
            if (!Catalog.IsSupported(type) || !Edits(type)) return;
            foreach (PassportButton button in manager.buttons)
            {
                CustomizationOption option = ButtonOption(button);
                if (option == null) continue;
                bool worn = Catalog.IsNone(option)
                    ? !Layers.Any(layer => layer.Type == type)
                    : Layers.Any(layer => Is(layer, type, option.name));
                button.border.color = worn ? manager.activeBorderColor : manager.inactiveBorderColor;
            }
        }

        private static bool Is(Layer layer, LayerType type, string item)
        {
            return layer.Type == type && layer.Item == item;
        }

        // ---- Editing ----

        private void Update()
        {
            var tab = (LayerType)_manager.activeType;
            LayerType? editing = _manager.isOpen && Catalog.IsSupported(tab) && Edits(tab) ? tab : (LayerType?)null;
            if (editing != _editing)
            {
                StopEditing();
                _editing = editing;
                _selected = -1;
                _scroll = Vector2.zero;
            }
            if (editing == null || Mouse.current == null) return;
            // There is only one, so it needs no selecting.
            if (editing == LayerType.Hat) _selected = Layers.FindLastIndex(layer => layer.Type == LayerType.Hat);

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

            if (_editing == LayerType.Hat)
            {
                HandleHat(mouse, rig, uv, overPortrait);
                return;
            }

            if (overPortrait && mouse.leftButton.wasPressedThisFrame)
            {
                LayerRig.Card picked = PickCard(rig, uv);
                if (picked != null) _selected = picked.LayerIndex;
                if (HasSelection())
                {
                    Layer layer = Layers[_selected];
                    Vector3 point = HeadDirection(rig, uv);
                    _dragging = true;
                    _grabMirrored = picked != null ? picked.Mirrored : layer.IsPair() && Placement.IsMirroredSide(layer, point);
                    _grab = Placement.Inverse(Placement.Rotation(layer)) * Unmirrored(point, _grabMirrored);
                }
            }

            if (_dragging && HasSelection())
            {
                if (mouse.leftButton.isPressed)
                {
                    Placement.MoveTo(Layers[_selected], _grab, Unmirrored(HeadDirection(rig, uv), _grabMirrored));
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
                Vector3 cursor = HeadDirection(rig, uv);
                bool mirrored = _dragging ? _grabMirrored : layer.IsPair() && Placement.IsMirroredSide(layer, cursor);
                Vector3 point = Unmirrored(cursor, mirrored);
                Vector3 grab = _dragging ? _grab : Placement.Inverse(Placement.Rotation(layer)) * point;
                layer.Roll = Placement.WrapDegrees(layer.Roll + Mathf.Sign(scroll) * (mirrored ? -RollPerNotch : RollPerNotch));
                Placement.MoveTo(layer, grab, point);
                LayerRig.RebuildFor(null);
                _commitAt = Time.unscaledTime + RollCommitDelay;
            }
        }

        private void HandleHat(Mouse mouse, LayerRig rig, Vector2 uv, bool overPortrait)
        {
            // Do not move a hat that cannot be seen.
            if (!HasSelection() || rig.HatForcedByOutfit) return;
            Layer hat = Layers[_selected];
            Vector3 cursor = HeadDirection(rig, uv, Placement.HatRadius);

            if (overPortrait && mouse.leftButton.wasPressedThisFrame)
            {
                _dragging = true;
                _grab = cursor;
                _grabStart = Placement.Rotation(hat);
            }
            if (_dragging)
            {
                if (!mouse.leftButton.isPressed)
                {
                    CommitNow();
                }
                else
                {
                    Placement.Tilt(hat, _grabStart, _grab, cursor);
                    LayerRig.RebuildFor(null);
                }
            }

            float scroll = mouse.scroll.ReadValue().y;
            if (overPortrait && scroll != 0f)
            {
                Placement.Twist(hat, Mathf.Sign(scroll) * RollPerNotch);
                // A drag goes on from here.
                _grab = cursor;
                _grabStart = Placement.Rotation(hat);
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

        /// <summary>A pair is stored as its unmirrored half, so work done on the other half is mirrored first.</summary>
        private static Vector3 Unmirrored(Vector3 point, bool mirrored) { return mirrored ? Placement.Mirror(point) : point; }

        private bool HasSelection() { return _selected >= 0 && _selected < Layers.Count && Layers[_selected].Type == _editing; }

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

        private Vector3 HeadDirection(LayerRig rig, Vector2 uv, float radius = Placement.CardRadius)
        {
            Ray ray = _manager.dummyCamera.ViewportPointToRay(uv);
            Transform face = rig.transform;
            Transform card = rig.AccessoryCard;
            return Placement.HeadDirection(face.InverseTransformPoint(ray.origin), face.InverseTransformVector(ray.direction),
                card.localPosition, radius * card.localScale.x, out _);
        }

        /// <summary>
        /// Finds the topmost card of the open tab's type at a point, or null, by rendering the preview with one item at a time and looking for
        /// a changed pixel. Slower than maths, but correct for any texture and only done on a click.
        /// </summary>
        private LayerRig.Card PickCard(LayerRig rig, Vector2 uv)
        {
            List<LayerRig.Card> candidates = rig.Cards.Where(c => Layers[c.LayerIndex].Type == _editing)
                .OrderByDescending(c => c.Material.renderQueue).ToList();
            if (candidates.Count == 0) return null;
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
                foreach (LayerRig.Card card in candidates)
                {
                    card.Renderer.forceRenderingOff = false;
                    Color32[] worn = Snapshot();
                    card.Renderer.forceRenderingOff = true;
                    for (int i = 0; i < worn.Length; i++)
                    {
                        int change = Mathf.Abs(worn[i].r - bare[i].r) + Mathf.Abs(worn[i].g - bare[i].g) + Mathf.Abs(worn[i].b - bare[i].b);
                        if (change > PickThreshold) return card;
                    }
                }
                return null;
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
            if (_editing == null || Layers == null) return;
            GUI.matrix = Matrix4x4.Scale(new Vector3(GuiScale, GuiScale, 1f));
            _window.height = 0f; // Let it shrink again when items are removed.
            _window = GUILayout.Window(0x5045414B, _window, DrawWindow, $"{Title(_editing.Value)} (all items: {Layers.Count}/{Layer.Budget})");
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

        private void DrawWindow(int id)
        {
            bool changed = false;
            // Decided up front: controls must not appear or vanish halfway through a click.
            bool showReset = HasSelection();
            // Only the open tab's type, since the order between types is fixed.
            List<int> rows = Enumerable.Range(0, Layers.Count).Where(i => Layers[i].Type == _editing).ToList();
            bool scrolls = rows.Count > VisibleRows;
            bool hat = _editing == LayerType.Hat;
            GUILayout.Label(hat ? HatHelp : _editing == LayerType.Eyes ? Help + PairHelp : Help);
            if (hat && PreviewRig() is LayerRig rig && rig.HatForcedByOutfit) GUILayout.Label("Your outfit comes with its own hat");
            // Short lists get their natural height. A scroll view that is slightly too low shows scrollbars, and those
            // take up room themselves, so it can stay too low after the list grows. Hence no horizontal one either.
            if (scrolls)
            {
                _scroll = GUILayout.BeginScrollView(_scroll, false, true, GUIStyle.none, GUI.skin.verticalScrollbar,
                    GUILayout.Height(VisibleRows * RowHeight));
            }
            // Top of the list is drawn on top.
            for (int row = rows.Count - 1; row >= 0; row--)
            {
                int i = rows[row];
                Layer layer = Layers[i];
                GUILayout.BeginHorizontal();
                string label = Catalog.Find(layer) != null ? Label(layer.Item) : Label(layer.Item) + " (missing)";
                if (GUILayout.Toggle(i == _selected, label, GUI.skin.button, GUILayout.Width(LabelWidth)) && i != _selected) _selected = i;
                if (!hat && GUILayout.Button("Up") && row < rows.Count - 1) { Swap(i, rows[row + 1]); changed = true; }
                if (!hat && GUILayout.Button("Down") && row > 0) { Swap(i, rows[row - 1]); changed = true; }
                if (GUILayout.Button("X"))
                {
                    Layers.RemoveAt(i);
                    if (_selected == i) _selected = row > 0 ? rows[row - 1] : -1;
                    else if (_selected > i) _selected--;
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
            if (item.StartsWith("Hat_")) return item.Substring(4).TrimStart("0123456789_".ToCharArray()).Replace('_', ' '); // Numbered.
            string prefix = new[] { "Accessory_", "Eye_", "Mouth_" }.FirstOrDefault(p => item.StartsWith(p)) ?? "";
            return item.Substring(prefix.Length).Replace('_', ' ');
        }

        private void Swap(int from, int to)
        {
            (Layers[from], Layers[to]) = (Layers[to], Layers[from]);
            _selected = to;
        }

        private static void StoreVanilla(LayerType type)
        {
            int index = VanillaIndex(type, out _);
            if (index < 0) return; // Nothing to store, so the game keeps the last one.
            if (type == LayerType.Accessory) CharacterCustomization.SetCharacterAccessory(index);
            else if (type == LayerType.Eyes) CharacterCustomization.SetCharacterEyes(index);
            else if (type == LayerType.Mouth) CharacterCustomization.SetCharacterMouth(index);
            else if (type == LayerType.Hat) CharacterCustomization.SetCharacterHat(index);
        }

        private void ApplyListChange()
        {
            _dragging = false;
            LocalLayers.Commit();
            if (_editing != null) StoreVanilla(_editing.Value);
            _manager.dummy.UpdateDummy();
            Highlight(_manager);
        }
    }
}
