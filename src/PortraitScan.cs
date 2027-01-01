using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace PeakLayers
{
    /// <summary>
    /// Finds out where items are on the passport's portrait, by rendering it with and without them and comparing. That
    /// is slower than maths, but right for any texture.
    /// </summary>
    internal sealed class PortraitScan
    {
        /// <summary>An item found on the portrait.</summary>
        internal struct Pick
        {
            public int Item;
            public bool Mirrored; // It was the mirrored half of a pair.
        }

        private const int Size = 256;
        private const int PickRadius = 3;
        private const int Threshold = 12;
        private const float IdleInterval = 1f / 15f; // The scout sways a little even when nobody touches it.

        // Where the passport has its camera to show the head, see PassportManager.CameraIn.
        private static readonly Vector3 HeadPosition = new Vector3(0f, 1.65f, 1f);
        private const float HeadSize = 0.6f;

        // Not public. Unity's own component for this, DisallowGPUDrivenRendering, is not either.
        private static readonly PropertyInfo GpuDriven = AccessTools.Property(typeof(MeshRenderer), "allowGPUDrivenRendering");

        private readonly Camera _camera;
        private readonly RawImage _overlay;
        private readonly Texture2D _image = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        private readonly RenderTexture _bareTarget = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32);
        private readonly RenderTexture _wornTarget = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32);
        private readonly Color32[] _bare = new Color32[Size * Size];
        private readonly Color32[] _worn = new Color32[Size * Size];
        private readonly Color32[] _line = new Color32[Size * Size];
        private readonly bool[] _shape = new bool[Size * Size];
        private readonly Outline _outline = new Outline(Size);
        private AsyncGPUReadbackRequest _bareRequest;
        private AsyncGPUReadbackRequest _wornRequest;
        private bool _bareWaiting;
        private bool _wornWaiting;
        private bool _failed;
        private int _item = -1;
        private float _next;

        public PortraitScan(Camera camera, RawImage portrait)
        {
            _camera = camera;
            var overlay = new GameObject("PeakLayers outline", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage))
            {
                layer = portrait.gameObject.layer,
            };
            var rect = (RectTransform)overlay.transform;
            rect.SetParent(portrait.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            _overlay = overlay.GetComponent<RawImage>();
            _overlay.texture = _image;
            _overlay.raycastTarget = false;
            _overlay.enabled = false;
        }

        public void Destroy()
        {
            Object.Destroy(_image);
            Object.Destroy(_bareTarget);
            Object.Destroy(_wornTarget);
            if (_overlay != null) Object.Destroy(_overlay.gameObject);
        }

        /// <summary>
        /// The game uses Unity's GPU resident drawer, which only notices once per frame that a renderer was hidden, shown
        /// or moved. Comparing renders within a frame needs that to work at once, so keep our cards and the hat out of it.
        /// </summary>
        private static void DrawAtOnce(LayerRig rig)
        {
            foreach (LayerRig.Card card in rig.Cards) DrawAtOnce(card.Renderer);
            DrawAtOnce(rig.OwnHat);
        }

        private static void DrawAtOnce(Renderer renderer)
        {
            if (GpuDriven == null) return;
            if (renderer is MeshRenderer && (bool)GpuDriven.GetValue(renderer)) GpuDriven.SetValue(renderer, false);
        }

        // ---- Outline ----

        /// <summary>
        /// Call every frame. Outlines an item, or nothing for -1. While it moves, waits for the graphics card so that the
        /// line does not trail behind. Otherwise the line may be a few frames old, which costs next to nothing.
        /// </summary>
        public void ShowOutline(LayerRig rig, int item, bool moving)
        {
            if (rig != null) DrawAtOnce(rig);
            if (item < 0 || rig == null)
            {
                _overlay.enabled = false;
                _bareWaiting = _wornWaiting = false;
                _item = -1;
                return;
            }
            bool now = moving || item != _item;
            if (now)
            {
                _item = item;
                Request(rig);
                _bareRequest.WaitForCompletion();
                _wornRequest.WaitForCompletion();
            }
            else if (!_bareWaiting && !_wornWaiting)
            {
                if (Time.unscaledTime >= _next) Request(rig);
                return;
            }

            // Results are only available for one frame, so take each as it comes.
            if (_bareWaiting) _bareWaiting = !Receive(_bareRequest, _bare);
            if (_wornWaiting) _wornWaiting = !Receive(_wornRequest, _worn);
            if (_bareWaiting || _wornWaiting) return;
            if (_failed) return; // Keep the old line until the next attempt.
            for (int i = 0; i < _shape.Length; i++) _shape[i] = Differ(_bare[i], _worn[i]);
            _overlay.enabled = _outline.Draw(_shape, _line);
            _image.SetPixels32(_line);
            _image.Apply(false);
        }

        private bool Receive(AsyncGPUReadbackRequest request, Color32[] pixels)
        {
            if (!request.done) return false;
            if (request.hasError) _failed = true;
            else request.GetData<Color32>().CopyTo(pixels);
            return true;
        }

        /// <summary>Compares with the bare face, so an item is outlined as a whole even if others or the hat cover it.</summary>
        private void Request(LayerRig rig)
        {
            RenderTexture shown = _camera.targetTexture;
            Renderer hat = rig.OwnHat;
            try
            {
                if (hat != null) hat.forceRenderingOff = true;
                foreach (LayerRig.Card card in rig.Cards) card.Renderer.forceRenderingOff = true;
                _camera.targetTexture = _bareTarget;
                _camera.Render();
                foreach (LayerRig.Card card in rig.Cards) card.Renderer.forceRenderingOff = card.LayerIndex != _item;
                _camera.targetTexture = _wornTarget;
                _camera.Render();
            }
            finally
            {
                if (hat != null) hat.forceRenderingOff = false;
                foreach (LayerRig.Card card in rig.Cards) card.Renderer.forceRenderingOff = false;
                _camera.targetTexture = shown;
            }
            _bareRequest = AsyncGPUReadback.Request(_bareTarget, 0, TextureFormat.RGBA32);
            _wornRequest = AsyncGPUReadback.Request(_wornTarget, 0, TextureFormat.RGBA32);
            _bareWaiting = _wornWaiting = true;
            _failed = false;
            _next = Time.unscaledTime + IdleInterval;
        }

        // ---- Picking ----

        /// <summary>
        /// Finds the topmost item at a point, or null. The hat stays on while looking for cards, so those that it covers
        /// are not found.
        /// </summary>
        /// <param name="hatItem">Index of the worn hat, or -1.</param>
        public Pick? PickItem(LayerRig rig, Vector2 uv, int hatItem)
        {
            List<LayerRig.Card> candidates = rig.Cards.OrderByDescending(c => c.Material.renderQueue).ToList();
            Renderer hat = hatItem >= 0 ? rig.OwnHat : null;
            if (candidates.Count == 0 && hat == null) return null;
            RenderTexture shown = _camera.targetTexture;
            RenderTexture previous = RenderTexture.active;
            const int size = PickRadius * 2 + 1;
            var pixels = new Texture2D(size, size, TextureFormat.RGBA32, false);
            int x = Mathf.Clamp((int)(uv.x * Size) - PickRadius, 0, Size - size);
            int y = Mathf.Clamp((int)(uv.y * Size) - PickRadius, 0, Size - size);

            Color32[] Snapshot()
            {
                _camera.Render();
                RenderTexture.active = _wornTarget;
                pixels.ReadPixels(new Rect(x, y, size, size), 0, 0, false);
                return pixels.GetPixels32();
            }

            bool AnyDiffer(Color32[] a, Color32[] b)
            {
                for (int i = 0; i < a.Length; i++)
                {
                    if (Differ(a[i], b[i])) return true;
                }
                return false;
            }

            try
            {
                _camera.targetTexture = _wornTarget;
                foreach (LayerRig.Card card in rig.Cards) card.Renderer.forceRenderingOff = true;
                Color32[] bare = Snapshot();
                foreach (LayerRig.Card card in candidates)
                {
                    card.Renderer.forceRenderingOff = false;
                    Color32[] worn = Snapshot();
                    card.Renderer.forceRenderingOff = true;
                    if (AnyDiffer(worn, bare)) return new Pick { Item = card.LayerIndex, Mirrored = card.Mirrored };
                }
                if (hat == null) return null;
                hat.forceRenderingOff = true;
                return AnyDiffer(Snapshot(), bare) ? new Pick { Item = hatItem } : (Pick?)null;
            }
            finally
            {
                foreach (LayerRig.Card card in rig.Cards) card.Renderer.forceRenderingOff = false;
                if (hat != null) hat.forceRenderingOff = false;
                _camera.targetTexture = shown;
                RenderTexture.active = previous;
                Object.Destroy(pixels);
            }
        }

        /// <summary>
        /// Finds the middle of what a card shows, on the portrait and with the card turned to <paramref name="rotation"/>.
        /// Null if it shows nothing. Needed because many items are not drawn in the middle of their card.
        /// </summary>
        public Vector2? FindCenter(LayerRig rig, LayerRig.Card card, Quaternion rotation)
        {
            DrawAtOnce(rig);
            Transform moved = card.Renderer.transform;
            Quaternion before = moved.localRotation;
            Renderer hat = rig.OwnHat;
            RenderTexture shown = _camera.targetTexture;
            RenderTexture previous = RenderTexture.active;
            var pixels = new Texture2D(Size, Size, TextureFormat.RGBA32, false);

            Color32[] Snapshot()
            {
                _camera.Render();
                RenderTexture.active = _wornTarget;
                pixels.ReadPixels(new Rect(0, 0, Size, Size), 0, 0, false);
                return pixels.GetPixels32();
            }

            try
            {
                _camera.targetTexture = _wornTarget;
                if (hat != null) hat.forceRenderingOff = true;
                foreach (LayerRig.Card other in rig.Cards) other.Renderer.forceRenderingOff = true;
                Color32[] bare = Snapshot();
                moved.localRotation = rotation;
                card.Renderer.forceRenderingOff = false;
                Color32[] worn = Snapshot();

                long count = 0, x = 0, y = 0;
                for (int i = 0; i < worn.Length; i++)
                {
                    if (!Differ(worn[i], bare[i])) continue;
                    count++;
                    x += i % Size;
                    y += i / Size;
                }
                if (count == 0) return null;
                return new Vector2(((float)x / count + 0.5f) / Size, ((float)y / count + 0.5f) / Size);
            }
            finally
            {
                moved.localRotation = before;
                foreach (LayerRig.Card other in rig.Cards) other.Renderer.forceRenderingOff = false;
                if (hat != null) hat.forceRenderingOff = false;
                _camera.targetTexture = shown;
                RenderTexture.active = previous;
                Object.Destroy(pixels);
            }
        }

        // ---- Pictures ----

        /// <summary>
        /// A PNG of the scout's head as on the portrait, also while that shows the whole scout. Turned as it is now.
        /// </summary>
        public byte[] Photograph(LayerRig rig)
        {
            if (rig != null) DrawAtOnce(rig);
            RenderTexture shown = _camera.targetTexture;
            RenderTexture previous = RenderTexture.active;
            Transform place = _camera.transform;
            Vector3 position = place.localPosition;
            float size = _camera.orthographicSize;
            RenderTextureDescriptor format = shown.descriptor; // The same colours as the portrait.
            format.width = format.height = Size;
            RenderTexture target = RenderTexture.GetTemporary(format);
            var pixels = new Texture2D(Size, Size, TextureFormat.RGB24, false, !shown.sRGB);
            try
            {
                place.localPosition = HeadPosition;
                _camera.orthographicSize = HeadSize;
                _camera.targetTexture = target;
                _camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, Size, Size), 0, 0, false);
                return pixels.EncodeToPNG();
            }
            finally
            {
                place.localPosition = position;
                _camera.orthographicSize = size;
                _camera.targetTexture = shown;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(pixels);
            }
        }

        /// <summary>Null if it is not a picture.</summary>
        public Texture2D LoadPhotograph(byte[] png)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGB24, false, !_camera.targetTexture.sRGB) { wrapMode = TextureWrapMode.Clamp };
            if (texture.LoadImage(png, true)) return texture;
            Object.Destroy(texture);
            return null;
        }

        private static bool Differ(Color32 a, Color32 b)
        {
            return System.Math.Abs(a.r - b.r) + System.Math.Abs(a.g - b.g) + System.Math.Abs(a.b - b.b) > Threshold;
        }
    }
}
