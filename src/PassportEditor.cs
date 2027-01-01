using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Zorro.ControllerSupport;

namespace PeakLayers
{
    /// <summary>Editing in the passport: drag items on the portrait, manage them in the list of <see cref="PassportPage"/>, and
    /// keep whole looks in <see cref="PresetPage"/>.</summary>
    internal sealed class PassportEditor : MonoBehaviour, PassportPage.IActions, PresetPage.IActions
    {
        private const float RollPerNotch = 5f;
        private const float CommitDelay = 0.4f; // After rotating, or moving with a controller, which have no clear end.
        // Per second, with a controller.
        private const float PadMove = 2.2f; // Radians.
        private const float PadRoll = 150f;
        private const float PadTurnHead = 150f;

        private static readonly AccessTools.FieldRef<PassportButton, CustomizationOption> ButtonOption =
            AccessTools.FieldRefAccess<PassportButton, CustomizationOption>("currentOption");

        private PassportManager _manager;
        private RawImage _portrait;
        private Quaternion _dummyRotation;
        private bool _paused; // The scout's animation.
        private float _idleSpeed; // What it was before.
        private PassportPage _page; // Null if the passport did not have the layout we know.
        private PresetPage _presetPage; // The same goes for this.
        private PassportLayout _layout; // Null if there is neither.
        private PresetStore _presets;
        private bool _refreshPresets; // Something changed that decides whether the look is saved.
        private PortraitScan _scan; // Null if the portrait was not found.
        private bool _outlineFailed;
        private LayerType? _reordering; // The type being reordered by dragging in the list.
        private bool _refresh; // The page shows something old.
        private bool _open;
        private Customization.Type _tab;
        private int _selected = -1;
        private bool _dragging;
        // Items are always held by their own middle, wherever the mouse is. It only says how far to move.
        private Vector2 _hold; // From the mouse to the held point, on the portrait.
        private Vector3 _grab; // The held point: in the item's own space, or for hats in Face space when grabbed.
        private bool _grabMirrored; // Holding the mirrored half of a pair.
        private Quaternion _grabStart; // For hats: how it was when grabbed.
        private bool _behind; // The held point is on the far side of the head, so it moves like on a globe.
        private Vector2 _lastMouse; // Only for that.
        private readonly Dictionary<CustomizationOption, Vector3> _centers = new Dictionary<CustomizationOption, Vector3>();
        private float _commitAt = -1f;
        private readonly EditorPad _pad = new EditorPad();
        private bool _steering; // Moving or rotating with the controller right now.
        private bool? _steerMirrored; // Which half of a pair that holds. Null while not steering.
        private bool _addCopy; // The click being handled comes from the controller's button for copies.
        private GamepadType? _helpFor; // The controller that the help explains, or null for mouse and keyboard.

        private static List<Layer> Layers => LocalLayers.Look?.Items;

        private static bool Edits(LayerType type) { return LocalLayers.Look != null && LocalLayers.Look.Edits(type); }

        private void Awake()
        {
            _manager = GetComponent<PassportManager>();
            _dummyRotation = _manager.dummy.transform.localRotation;
            _portrait = _manager.uiObject.GetComponentsInChildren<RawImage>(true)
                .FirstOrDefault(image => image.texture != null && image.texture == _manager.dummyCamera.targetTexture);
            if (_portrait == null) Plugin.Log.LogError("Passport portrait not found; items can be stacked but not dragged");
            else _scan = new PortraitScan(_manager.dummyCamera, _portrait);
            // Now, while the buttons to clone are still untouched by any animation.
            Plugin.Guard("add the item list to the passport", () => _page = new PassportPage(_manager, this));
            Plugin.Guard("add the favorites to the passport", () =>
            {
                _presets = new PresetStore(Path.Combine(Paths.ConfigPath, "PeakLayers"));
                _presetPage = new PresetPage(_manager, _presets, this, png => _scan?.LoadPhotograph(png));
            });
            PassportKit kit = _page?.Kit ?? _presetPage?.Kit;
            if (kit != null) _layout = new PassportLayout(kit);
        }

        // ---- Called from patches ----

        public static void AddTo(PassportManager manager)
        {
            if (manager.GetComponent<PassportEditor>() == null) manager.gameObject.AddComponent<PassportEditor>();
        }

        /// <summary>Every type at once, because the list and the portrait offer all worn items on any tab.</summary>
        public static void ImportIfNeeded()
        {
            // Under an outfit's own hat the player's is not worn, and importing it would make it show up there.
            LocalLayers.ImportVanilla(Catalog.Supported.Where(type => type != LayerType.Hat || !OutfitHasHat()), Catalog.WornItem);
        }

        private static bool OutfitHasHat() { return Catalog.OutfitHat(PhotonNetwork.LocalPlayer) >= 0; }

        /// <summary>Returns false if we do not manage this type, so the game should handle the click.</summary>
        public bool OnOptionClicked(CustomizationOption option)
        {
            var type = (LayerType)option.type;
            ImportIfNeeded();
            // Left out above. They were not wearing a hat of their own, so only what they click now counts.
            if (type == LayerType.Hat && Layers.Count < Layer.Budget && OutfitHasHat()) LocalLayers.ImportVanilla(new[] { type }, _ => null);
            if (!Edits(type)) return false;
            bool addCopy = _addCopy || (Keyboard.current != null && Keyboard.current.shiftKey.isPressed);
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
            else if (Layers.Count < Layer.Budget)
            {
                LocalLayers.Look.Add(new Layer(option.name) { Type = type });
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

        public static void Highlight(PassportManager manager)
        {
            // The game calls this after every click, also on a skin or outfit.
            if (manager.TryGetComponent(out PassportEditor editor)) editor._refreshPresets = true;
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
            try { Edit(); }
            finally { PauseScout(_dragging || _steering); } // Before this frame's animation, so the head stays where it was grabbed.
        }

        private void Edit()
        {
            _steering = false;
            if (_manager.isOpen != _open || _manager.activeType != _tab) OnTabChanged();
            if (!_open || Layers == null) return;

            if (Mouse.current != null && _portrait != null) HandleMouse(Mouse.current);
            HandlePad();
            if (_commitAt >= 0f && !_dragging && Time.unscaledTime >= _commitAt) CommitNow(); // A drag saves when it ends.
            _layout?.Fit(_page?.Kit, _presetPage?.Kit);
            if (_page != null) UpdatePage();
            if (_presetPage != null && _refreshPresets) UpdatePresets();
        }

        // After the game's animations.
        private void LateUpdate()
        {
            if (!_open)
            {
                _scan?.ShowOutline(null, -1, false);
                return;
            }
            if (_scan == null || _outlineFailed) return;
            try
            {
                bool turning = _pad.Shoulder != 0f || (Mouse.current != null && Mouse.current.rightButton.isPressed);
                _scan.ShowOutline(PreviewRig(), HasSelection() ? _selected : -1, _dragging || turning || _commitAt >= 0f);
            }
            catch (System.Exception e)
            {
                // Would fail again every frame, and everything else works without it.
                Plugin.Log.LogError("Stopped outlining the selected item: " + e);
                _outlineFailed = true;
                _scan.ShowOutline(null, -1, false);
            }
        }

        private void OnDestroy()
        {
            _scan?.Destroy();
            _presetPage?.Destroy();
        }

        private void OnTabChanged()
        {
            FinishChange();
            if (_manager.isOpen != _open)
            {
                ResetHead();
                if (_manager.isOpen) _pad.Start();
                else _pad.Stop();
            }
            _open = _manager.isOpen;
            _tab = _manager.activeType;
            _refresh = _refreshPresets = true;
            _presetPage?.Cancel();
            // The selection stays if that is what opened the tab.
            if (!HasSelection() || Layers[_selected].Type != Tab) _selected = -1;
            SelectHat();
        }

        /// <summary>A single hat needs no selecting. Most players wear just one.</summary>
        private void SelectHat()
        {
            if (Tab == LayerType.Hat && Layers != null && Layers.Count(layer => layer.Type == LayerType.Hat) == 1)
            {
                _selected = Layers.FindIndex(layer => layer.Type == LayerType.Hat);
            }
        }

        /// <summary>The type of the open tab, or null if it is one we do not handle, such as skin colours.</summary>
        private LayerType? Tab => Catalog.IsSupported((LayerType)_tab) ? (LayerType)_tab : (LayerType?)null;

        private void UpdatePage()
        {
            try
            {
                GamepadType? pad = EditorPad.InUse ? InputHandler.GetGamepadType() : (GamepadType?)null;
                if (pad != _helpFor) _refresh = true;
                _helpFor = pad;
                if (!_refresh) return;
                _refresh = false;
                LayerRig rig = PreviewRig();
                _page.Refresh(Tab, _selected, rig != null && rig.HatForcedByOutfit, pad != null);
            }
            catch (System.Exception e)
            {
                // Would fail again every frame. The passport and dragging work without it.
                Plugin.Log.LogError("Removed the item list from the passport: " + e);
                _page.Destroy();
                _page = null;
                _layout.Refit();
            }
        }

        private void UpdatePresets()
        {
            _refreshPresets = false;
            try { _presetPage.Refresh(_presets.FindWorn()); }
            catch (System.Exception e)
            {
                Plugin.Log.LogError("Removed the favorites from the passport: " + e);
                _presetPage.Destroy();
                _presetPage = null;
                _layout.Refit();
            }
        }

        private void OnDisable()
        {
            _pad.Stop();
            FinishChange();
            PauseScout(false);
            ResetHead();
        }

        private void FinishChange()
        {
            FinishReorder();
            if (_dragging || _commitAt >= 0f) CommitNow();
        }

        /// <summary>Holds the portrait's scout still. Its one animator moves all of it, and later goes on from the same pose.</summary>
        private void PauseScout(bool pause)
        {
            if (pause == _paused || _manager == null || _manager.dummy == null || _manager.dummy.anim == null) return;
            _paused = pause;
            Animator animator = _manager.dummy.anim;
            if (pause) _idleSpeed = animator.speed;
            animator.speed = pause ? 0f : _idleSpeed;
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

            bool turningHead = overPortrait && mouse.rightButton.isPressed;
            if (turningHead)
            {
                _manager.dummy.transform.Rotate(0f, -mouse.delta.ReadValue().x * 0.5f, 0f, Space.Self);
            }

            if (overPortrait && mouse.leftButton.wasPressedThisFrame)
            {
                // Coming from the outfit or sash tab, the camera now starts moving in. Dragging has to wait for that.
                bool canDrag = Tab != null;
                PortraitScan.Pick? picked = _scan.PickItem(rig, uv);
                if (picked != null) Select(picked.Value.Item);
                if (canDrag && HasSelection()) Grab(rig, uv, picked);
            }
            if (_dragging)
            {
                if (!HasSelection() || !mouse.leftButton.isPressed) CommitNow();
                else Drag(rig, uv, turningHead);
            }

            float scroll = mouse.scroll.ReadValue().y;
            if (overPortrait && scroll != 0f && HasSelection()) Turn(rig, uv, Mathf.Sign(scroll) * RollPerNotch);
        }

        private void HandlePad()
        {
            _pad.Read(Tab != null && _portrait != null);
            if (_pad.YPressed) AddFocusedCopy();
            float time = Mathf.Min(Time.unscaledDeltaTime, 0.05f); // No jumps after a hitch.
            if (_pad.Shoulder != 0f) _manager.dummy.transform.Rotate(0f, -_pad.Shoulder * PadTurnHead * time, 0f, Space.Self);

            LayerRig rig = PreviewRig();
            bool steering = _pad.Stick != Vector2.zero || _pad.Triggered != 0f;
            if (!steering || rig == null || _portrait == null || Tab == null || _dragging || !HasSelection())
            {
                _steerMirrored = null;
                return;
            }
            Layer layer = Layers[_selected];
            LayerRig.Card card = null;
            if (layer.Type == LayerType.Hat ? !IsHatShown(rig) : (card = SelectedCard(rig)) == null) return; // Not shown.
            _steering = true;
            if (card != null && (_steerMirrored == null || !layer.IsPair())) // Another item can be selected meanwhile.
            {
                // The half that is in view, and otherwise always the same one.
                Vector3 center = CenterOf(rig, card);
                _steerMirrored = IsMirroredNearest(rig, layer, center, OnPortrait(rig, PointOnHead(layer, center, false)));
            }
            if (_pad.Stick != Vector2.zero) Steer(rig, layer, card, _pad.Stick * (PadMove * time));
            if (_pad.Triggered != 0f) Turn(rig, Vector2.zero, _pad.Triggered * PadRoll * time);
        }

        /// <summary>Moves the item over the head by an angle. Unlike with the mouse it can go all the way round.</summary>
        /// <param name="card">Null for a hat.</param>
        private void Steer(LayerRig rig, Layer layer, LayerRig.Card card, Vector2 angle)
        {
            if (card == null)
            {
                Vector3 hold = Placement.HatHold(Placement.Rotation(layer) * Vector3.up, TowardsCamera(rig, Vector3.zero));
                Placement.Tilt(layer, Placement.Rotation(layer), hold, Placement.Steer(hold, angle.x, angle.y));
            }
            else
            {
                Vector3 center = CenterOf(rig, card);
                bool mirrored = _steerMirrored == true;
                Vector3 target = Placement.Steer(PointOnHead(layer, center, mirrored), angle.x, angle.y);
                Placement.MoveTo(layer, center, Unmirrored(target, mirrored));
            }
            LayerRig.RebuildFor(null);
            _commitAt = Time.unscaledTime + CommitDelay;
        }

        /// <summary>The controller's version of Shift+click, on the passport's button that has the focus.</summary>
        private void AddFocusedCopy()
        {
            EventSystem events = EventSystem.current;
            GameObject focused = events == null ? null : events.currentSelectedGameObject;
            if (focused == null) return;
            PassportButton button = _manager.buttons.FirstOrDefault(b => b.button.gameObject == focused);
            CustomizationOption option = button == null ? null : ButtonOption(button);
            // For the others there are no copies, and a click could take something off.
            if (option == null || !Catalog.IsSupported((LayerType)option.type) || Catalog.IsNone(option)) return;
            _addCopy = true;
            try { ExecuteEvents.Execute(focused, new BaseEventData(events), ExecuteEvents.submitHandler); } // With the usual animation and sound.
            finally { _addCopy = false; }
        }

        private void Grab(LayerRig rig, Vector2 uv, PortraitScan.Pick? picked)
        {
            Layer layer = Layers[_selected];
            if (layer.Type == LayerType.Hat)
            {
                if (!IsHatShown(rig)) return; // Do not move a hat that could not be found.
                Vector3 point = Placement.HatHold(Placement.Rotation(layer) * Vector3.up, TowardsCamera(rig, Vector3.zero));
                _hold = OnPortrait(rig, point, Placement.HatRadius) - uv;
                HoldHat(rig, uv, layer);
            }
            else
            {
                LayerRig.Card card = SelectedCard(rig);
                if (card == null) return; // The same goes for other items.
                _grab = CenterOf(rig, card);
                _grabMirrored = picked != null ? picked.Value.Mirrored : IsMirroredNearest(rig, layer, _grab, uv);
                HoldCard(rig, uv, layer);
            }
            _dragging = true;
        }

        /// <summary>Goes on from how the hat is now.</summary>
        private void HoldHat(LayerRig rig, Vector2 uv, Layer layer)
        {
            _grab = HeadDirection(rig, uv + _hold, Placement.HatRadius);
            _grabStart = Placement.Rotation(layer);
        }

        /// <summary>Goes on from where the item is now.</summary>
        private void HoldCard(LayerRig rig, Vector2 uv, Layer layer)
        {
            Vector3 point = PointOnHead(layer, _grab, _grabMirrored);
            _hold = OnPortrait(rig, point) - uv;
            _behind = Facing(rig, point) <= 0f;
            _lastMouse = uv;
        }

        private void Drag(LayerRig rig, Vector2 uv, bool turningHead)
        {
            Layer layer = Layers[_selected];
            if (layer.Type == LayerType.Hat) Placement.Tilt(layer, _grabStart, _grab, HeadDirection(rig, uv + _hold, Placement.HatRadius));
            else if (_behind) DragBehind(rig, uv, turningHead, layer);
            else Placement.MoveTo(layer, _grab, Unmirrored(HeadDirection(rig, uv + _hold), _grabMirrored));
            LayerRig.RebuildFor(null);
        }

        private void DragBehind(LayerRig rig, Vector2 uv, bool turningHead, Layer layer)
        {
            if (!turningHead) // That movement is for the head only.
            {
                Vector2 size = HeadSize(rig);
                Vector2 moved = uv - _lastMouse;
                Vector3 target = Placement.TurnGlobe(PointOnHead(layer, _grab, _grabMirrored), moved.x / size.x, moved.y / size.y);
                Placement.MoveTo(layer, _grab, Unmirrored(target, _grabMirrored));
            }
            _lastMouse = uv;
            // Once well in view, it follows the mouse like any other. Right at the edge that would be too sensitive.
            if (Facing(rig, PointOnHead(layer, _grab, _grabMirrored)) > 0.3f) HoldCard(rig, uv, layer);
        }

        private void Turn(LayerRig rig, Vector2 uv, float degrees)
        {
            Layer layer = Layers[_selected];
            if (layer.Type == LayerType.Hat)
            {
                if (!IsHatShown(rig)) return;
                Placement.Twist(layer, degrees);
                if (_dragging) HoldHat(rig, uv, layer);
            }
            else
            {
                LayerRig.Card card = SelectedCard(rig);
                if (card == null) return;
                // The middle stays where it is, so a drag just goes on.
                Vector3 center = CenterOf(rig, card);
                bool mirrored = _dragging ? _grabMirrored : _steerMirrored ?? IsMirroredNearest(rig, layer, center, uv);
                Placement.Spin(layer, center, mirrored ? -degrees : degrees);
            }
            LayerRig.RebuildFor(null);
            _commitAt = Time.unscaledTime + CommitDelay;
        }

        /// <summary>Whether the selected hat is drawn.</summary>
        private bool IsHatShown(LayerRig rig) { return rig.Hats.Any(hat => hat.LayerIndex == _selected); }

        /// <summary>The selected item's card (for a pair, the unmirrored one), or null if it is not drawn.</summary>
        private LayerRig.Card SelectedCard(LayerRig rig)
        {
            return rig.Cards.FirstOrDefault(card => card.LayerIndex == _selected && !card.Mirrored);
        }

        /// <summary>The middle of what an item shows, as a direction in its own space. Measured once per item.</summary>
        private Vector3 CenterOf(LayerRig rig, LayerRig.Card card)
        {
            if (_centers.TryGetValue(card.Option, out Vector3 center)) return center;
            // Turned to the camera, so that all of it can be seen.
            Quaternion vanilla = card.Base.transform.localRotation;
            center = Placement.CardCenter(vanilla);
            Quaternion turn = Placement.Between(center, TowardsCamera(rig, Vector3.zero));
            Vector2? found = _scan.FindCenter(rig, card, turn * vanilla);
            if (found == null) return center;
            return _centers[card.Option] = Placement.Inverse(turn) * HeadDirection(rig, found.Value);
        }

        /// <summary>Whether the mirrored half of a pair looks nearest to the mouse. A half in view goes before one that is not.</summary>
        private bool IsMirroredNearest(LayerRig rig, Layer layer, Vector3 center, Vector2 uv)
        {
            if (!layer.IsPair()) return false;
            Vector3 own = PointOnHead(layer, center, false), mirrored = PointOnHead(layer, center, true);
            bool ownShows = Facing(rig, own) > 0f, mirroredShows = Facing(rig, mirrored) > 0f;
            if (ownShows != mirroredShows) return mirroredShows;
            Vector2 ownAway = OnPortrait(rig, own) - uv, mirroredAway = OnPortrait(rig, mirrored) - uv;
            ownAway.x *= _manager.dummyCamera.aspect;
            mirroredAway.x *= _manager.dummyCamera.aspect;
            return mirroredAway.sqrMagnitude < ownAway.sqrMagnitude;
        }

        private void CommitNow()
        {
            _dragging = false;
            _commitAt = -1f;
            _refreshPresets = true;
            LocalLayers.Commit();
        }

        /// <summary>A pair is stored as its unmirrored half, so work done on the other half is mirrored first.</summary>
        private static Vector3 Unmirrored(Vector3 point, bool mirrored) { return mirrored ? Placement.Mirror(point) : point; }

        /// <summary>Where a point of an item is on the head, as a direction in Face space.</summary>
        private static Vector3 PointOnHead(Layer layer, Vector3 point, bool mirrored)
        {
            return Unmirrored(Placement.Rotation(layer) * point, mirrored); // Mirroring works both ways.
        }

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

        /// <summary>The opposite of <see cref="HeadDirection"/>, also for points on the far side.</summary>
        private Vector2 OnPortrait(LayerRig rig, Vector3 direction, float radius = Placement.CardRadius)
        {
            Transform card = rig.AccessoryCard;
            Vector3 point = card.localPosition + direction * (radius * card.localScale.x);
            return _manager.dummyCamera.WorldToViewportPoint(rig.transform.TransformPoint(point));
        }

        /// <summary>Direction in Face space from a point on the head, or from its centre for zero, to the camera.</summary>
        private Vector3 TowardsCamera(LayerRig rig, Vector3 direction)
        {
            Ray ray = _manager.dummyCamera.ViewportPointToRay(OnPortrait(rig, direction));
            return -rig.transform.InverseTransformVector(ray.direction).normalized;
        }

        /// <summary>1 for a point of the head that faces the camera, 0 at the visible edge, less on the far side.</summary>
        private float Facing(LayerRig rig, Vector3 direction) { return Vector3.Dot(direction, TowardsCamera(rig, direction)); }

        /// <summary>The head's radius on the portrait, across and up.</summary>
        private Vector2 HeadSize(LayerRig rig)
        {
            Camera camera = _manager.dummyCamera;
            Transform card = rig.AccessoryCard;
            Vector3 center = rig.transform.TransformPoint(card.localPosition);
            float radius = rig.transform.TransformVector(Vector3.up * (Placement.CardRadius * card.localScale.x)).magnitude;
            Vector2 middle = camera.WorldToViewportPoint(center);
            Vector2 side = camera.WorldToViewportPoint(center + camera.transform.right * radius);
            Vector2 top = camera.WorldToViewportPoint(center + camera.transform.up * radius);
            return new Vector2(side.x - middle.x, top.y - middle.y);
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
            _selected = ItemList.MoveTo(Layers, item, other);
            ApplyListChange(Layers[other].Type);
        }

        /// <summary>One step of dragging an item through the list. Shows it, but saves and sends nothing yet.</summary>
        public void Reorder(int item, int target)
        {
            _selected = ItemList.MoveTo(Layers, item, target);
            _reordering = Layers[_selected].Type;
            _refresh = true;
            LayerRig.RebuildFor(null);
        }

        public void FinishReorder()
        {
            if (_reordering == null) return;
            LayerType type = _reordering.Value;
            _reordering = null; // First, since this ends up here again.
            ApplyListChange(type);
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

        private void ApplyListChange(LayerType type)
        {
            _refresh = true;
            CommitNow();
            VanillaLook.Store(type);
            _manager.dummy.UpdateDummy();
            Highlight(_manager);
        }

        // ---- Favorites ----

        public bool IsUnsaved()
        {
            FinishChange();
            return _presets.FindWorn() < 0;
        }

        public void SavePreset(int slot)
        {
            _refresh = _refreshPresets = true; // First, so that the page is right even if saving fails.
            FinishChange();
            // After changing from an outfit with its own hat, the player's is only imported when a tab opens. Done later, that
            // would make the look differ from what is saved now.
            ImportIfNeeded();
            byte[] picture = null;
            if (_scan != null) Plugin.Guard("take a picture of the look", () => picture = _scan.Photograph(PreviewRig()));
            _presets.Save(slot, new Preset(LocalLayers.Look, Wardrobe.Worn(), picture));
        }

        public void DeletePreset(int slot)
        {
            _refreshPresets = true;
            _presets.Delete(slot);
        }

        public void WearPreset(int slot)
        {
            Preset preset = _presets[slot];
            FinishChange();
            _selected = -1;
            LocalLayers.Replace(preset.Look);
            Wardrobe.Wear(preset.Wardrobe);
            VanillaLook.StoreAll();
            SelectHat();
            _manager.SetButtons(); // Marks what is worn now.
            _manager.medalButton.border.color = Wardrobe.HasMedal ? _manager.activeBorderColor : _manager.inactiveBorderColor;
            _manager.dummy.UpdateDummy();
            _refresh = _refreshPresets = true;
        }
    }
}
