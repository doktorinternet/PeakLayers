using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PeakLayers
{
    /// <summary>Editing in the passport: drag items on the portrait, and manage them in the list of <see cref="PassportPage"/>.</summary>
    internal sealed class PassportEditor : MonoBehaviour, PassportPage.IActions
    {
        private const float RollPerNotch = 5f;
        private const float RollCommitDelay = 0.4f;
        private const int PickSize = 256;
        private const int PickRadius = 3;
        private const int PickThreshold = 12;

        private static readonly AccessTools.FieldRef<PassportButton, CustomizationOption> ButtonOption =
            AccessTools.FieldRefAccess<PassportButton, CustomizationOption>("currentOption");

        private PassportManager _manager;
        private RawImage _portrait;
        private Quaternion _dummyRotation;
        private PassportPage _page; // Null if the passport did not have the layout we know.
        private bool _refresh; // The page shows something old.
        private bool _open;
        private Customization.Type _tab;
        private int _selected = -1;
        private bool _dragging;
        private Vector3 _grab;
        private bool _grabMirrored; // Holding the mirrored half of a pair.
        private Quaternion _grabStart; // For hats: how it was when grabbed. _grab is then where, in Face space.
        private float _commitAt = -1f;

        private static List<Layer> Layers => LocalLayers.Look?.Items;

        private static bool Edits(LayerType type) { return LocalLayers.Look != null && LocalLayers.Look.Edits(type); }

        private void Awake()
        {
            _manager = GetComponent<PassportManager>();
            _dummyRotation = _manager.dummy.transform.localRotation;
            _portrait = _manager.uiObject.GetComponentsInChildren<RawImage>(true)
                .FirstOrDefault(image => image.texture != null && image.texture == _manager.dummyCamera.targetTexture);
            if (_portrait == null) Plugin.Log.LogError("Passport portrait not found; items can be stacked but not dragged");
            // Now, while the buttons to clone are still untouched by any animation.
            Plugin.Guard("add the item list to the passport", () => _page = new PassportPage(_manager, this));
        }

        // ---- Called from patches ----

        /// <summary>Every type at once, because the list and the portrait offer all worn items on any tab.</summary>
        public static void ImportIfNeeded() { LocalLayers.ImportVanilla(Catalog.Supported, Catalog.WornItem); }

        /// <summary>Returns false if we do not manage this type, so the game should handle the click.</summary>
        public bool OnOptionClicked(CustomizationOption option)
        {
            var type = (LayerType)option.type;
            ImportIfNeeded();
            if (!Edits(type)) return false;
            bool addCopy = type != LayerType.Hat && Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
            _refresh = true;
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
            if (_manager.isOpen != _open || _manager.activeType != _tab) OnTabChanged();
            if (!_open || Layers == null) return;

            if (Mouse.current != null && _portrait != null) HandleMouse(Mouse.current);
            if (_commitAt >= 0f && Time.unscaledTime >= _commitAt) CommitNow();
            if (_page != null) UpdatePage();
        }

        private void OnTabChanged()
        {
            FinishChange();
            if (_manager.isOpen != _open) ResetHead();
            _open = _manager.isOpen;
            _tab = _manager.activeType;
            _refresh = true;
            // The selection stays if that is what opened the tab.
            if (!HasSelection() || Layers[_selected].Type != Tab) _selected = -1;
            // There is only one hat, so it needs no selecting.
            if (Tab == LayerType.Hat && Layers != null) _selected = Layers.FindLastIndex(layer => layer.Type == LayerType.Hat);
        }

        /// <summary>The type of the open tab, or null if it is one we do not handle, such as skin colours.</summary>
        private LayerType? Tab => Catalog.IsSupported((LayerType)_tab) ? (LayerType)_tab : (LayerType?)null;

        private void UpdatePage()
        {
            try
            {
                _page.Fit();
                if (!_refresh) return;
                _refresh = false;
                LayerRig rig = PreviewRig();
                _page.Refresh(Tab, _selected, rig != null && rig.HatForcedByOutfit);
            }
            catch (System.Exception e)
            {
                // Would fail again every frame. The passport and dragging work without it.
                Plugin.Log.LogError("Removed the item list from the passport: " + e);
                _page.Destroy();
                _page = null;
            }
        }

        private void OnDisable()
        {
            FinishChange();
            ResetHead();
        }

        private void FinishChange()
        {
            if (_dragging || _commitAt >= 0f) CommitNow();
        }

        private void ResetHead()
        {
            if (_manager != null && _manager.dummy != null) _manager.dummy.transform.localRotation = _dummyRotation;
        }

        private void HandleMouse(Mouse mouse)
        {
            Vector2 uv = PortraitPoint(mouse.position.ReadValue());
            bool overPortrait = uv.x >= 0f && uv.x <= 1f && uv.y >= 0f && uv.y <= 1f;
            LayerRig rig = PreviewRig();
            if (rig == null) return;

            if (overPortrait && mouse.rightButton.isPressed)
            {
                _manager.dummy.transform.Rotate(0f, -mouse.delta.ReadValue().x * 0.5f, 0f, Space.Self);
            }

            if (overPortrait && mouse.leftButton.wasPressedThisFrame)
            {
                // Coming from the outfit or sash tab, the camera now starts moving in. Dragging has to wait for that.
                bool canDrag = Tab != null;
                Pick? picked = PickItem(rig, uv);
                if (picked != null) Select(picked.Value.Item);
                if (canDrag && HasSelection()) Grab(rig, uv, picked);
            }
            if (_dragging)
            {
                if (!HasSelection() || !mouse.leftButton.isPressed) CommitNow();
                else Drag(rig, uv);
            }

            float scroll = mouse.scroll.ReadValue().y;
            if (overPortrait && scroll != 0f && HasSelection()) Turn(rig, uv, Mathf.Sign(scroll) * RollPerNotch);
        }

        private void Grab(LayerRig rig, Vector2 uv, Pick? picked)
        {
            Layer layer = Layers[_selected];
            if (layer.Type == LayerType.Hat)
            {
                if (rig.HatForcedByOutfit) return; // Do not move a hat that cannot be seen.
                _grab = HeadDirection(rig, uv, Placement.HatRadius);
                _grabStart = Placement.Rotation(layer);
            }
            else
            {
                Vector3 point = HeadDirection(rig, uv);
                _grabMirrored = picked != null ? picked.Value.Mirrored : layer.IsPair() && Placement.IsMirroredSide(layer, point);
                _grab = Placement.Inverse(Placement.Rotation(layer)) * Unmirrored(point, _grabMirrored);
            }
            _dragging = true;
        }

        private void Drag(LayerRig rig, Vector2 uv)
        {
            Layer layer = Layers[_selected];
            if (layer.Type == LayerType.Hat) Placement.Tilt(layer, _grabStart, _grab, HeadDirection(rig, uv, Placement.HatRadius));
            else Placement.MoveTo(layer, _grab, Unmirrored(HeadDirection(rig, uv), _grabMirrored));
            LayerRig.RebuildFor(null);
        }

        private void Turn(LayerRig rig, Vector2 uv, float degrees)
        {
            Layer layer = Layers[_selected];
            if (layer.Type == LayerType.Hat)
            {
                if (rig.HatForcedByOutfit) return;
                Placement.Twist(layer, degrees);
                // A drag goes on from here.
                _grab = HeadDirection(rig, uv, Placement.HatRadius);
                _grabStart = Placement.Rotation(layer);
            }
            else
            {
                // Spin about the point under the cursor, so the item turns in place.
                Vector3 cursor = HeadDirection(rig, uv);
                bool mirrored = _dragging ? _grabMirrored : layer.IsPair() && Placement.IsMirroredSide(layer, cursor);
                Vector3 point = Unmirrored(cursor, mirrored);
                Vector3 grab = _dragging ? _grab : Placement.Inverse(Placement.Rotation(layer)) * point;
                layer.Roll = Placement.WrapDegrees(layer.Roll + (mirrored ? -degrees : degrees));
                Placement.MoveTo(layer, grab, point);
            }
            LayerRig.RebuildFor(null);
            _commitAt = Time.unscaledTime + RollCommitDelay;
        }

        private void CommitNow()
        {
            _dragging = false;
            _commitAt = -1f;
            LocalLayers.Commit();
        }

        /// <summary>A pair is stored as its unmirrored half, so work done on the other half is mirrored first.</summary>
        private static Vector3 Unmirrored(Vector3 point, bool mirrored) { return mirrored ? Placement.Mirror(point) : point; }

        private bool HasSelection() { return Layers != null && _selected >= 0 && _selected < Layers.Count; }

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

        /// <summary>An item found on the portrait.</summary>
        private struct Pick
        {
            public int Item;
            public bool Mirrored; // It was the mirrored half of a pair.
        }

        /// <summary>
        /// Finds the topmost item at a point, or null, by rendering the preview with one item at a time and looking for a
        /// changed pixel. Slower than maths, but correct for any texture and only done on a click. The hat stays on while
        /// looking for cards, so those that it covers are not found.
        /// </summary>
        private Pick? PickItem(LayerRig rig, Vector2 uv)
        {
            List<LayerRig.Card> candidates = rig.Cards.OrderByDescending(c => c.Material.renderQueue).ToList();
            Renderer hat = rig.OwnHat;
            int hatItem = Layers.FindLastIndex(layer => layer.Type == LayerType.Hat);
            if (hatItem < 0) hat = null;
            if (candidates.Count == 0 && hat == null) return null;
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

            bool Differ(Color32[] a, Color32[] b)
            {
                for (int i = 0; i < a.Length; i++)
                {
                    int change = Mathf.Abs(a[i].r - b[i].r) + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b);
                    if (change > PickThreshold) return true;
                }
                return false;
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
                    if (Differ(worn, bare)) return new Pick { Item = card.LayerIndex, Mirrored = card.Mirrored };
                }
                if (hat == null) return null;
                hat.forceRenderingOff = true;
                return Differ(Snapshot(), bare) ? new Pick { Item = hatItem } : (Pick?)null;
            }
            finally
            {
                foreach (LayerRig.Card card in rig.Cards) card.Renderer.forceRenderingOff = false;
                if (hat != null) hat.forceRenderingOff = false;
                camera.targetTexture = shown;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Destroy(pixels);
            }
        }

        // ---- The list, and selecting from the portrait ----

        /// <summary>Also opens the item's tab.</summary>
        public void Select(int item)
        {
            if (Layers == null || item < 0 || item >= Layers.Count) return;
            FinishChange();
            _selected = item;
            _refresh = true;
            var tab = (Customization.Type)Layers[item].Type;
            if (tab == _manager.activeType) return;
            _manager.OpenTab(tab);
            _tab = tab; // Update must not take this for the player switching tabs, which ends a drag.
        }

        public void Move(int item, bool up)
        {
            int other = ItemList.Neighbour(Layers, item, up);
            if (other < 0) return;
            (Layers[item], Layers[other]) = (Layers[other], Layers[item]);
            _selected = other;
            ApplyListChange(Layers[other].Type);
        }

        public void ResetPlacement(int item)
        {
            Layers[item].ResetPlacement();
            ApplyListChange(Layers[item].Type);
        }

        public void Remove(int item)
        {
            LayerType type = Layers[item].Type;
            _selected = ItemList.Remove(Layers, item);
            ApplyListChange(type);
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

        private void ApplyListChange(LayerType type)
        {
            _refresh = true;
            CommitNow();
            StoreVanilla(type);
            _manager.dummy.UpdateDummy();
            Highlight(_manager);
        }
    }
}
