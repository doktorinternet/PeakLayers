using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using PhotonPlayer = Photon.Realtime.Player;

namespace PeakLayers
{
    /// <summary>
    /// Draws one player's layers on one head: their character, ghost, passport preview, petrified body or
    /// cutscene double. The vanilla item is hidden, not changed, so removing our data restores it.
    /// </summary>
    internal sealed class LayerRig : MonoBehaviour
    {
        internal sealed class Card
        {
            public int LayerIndex;
            public CustomizationOption Option;
            public Renderer Renderer;
            public Material Material;
            public Transform Base; // The vanilla card this one was cloned from.
        }

        private const int EyeQueue = 3008;

        private static readonly int MainTex = Shader.PropertyToID("_MainTex");

        // State the game animates on the vanilla face: first-person hiding, chicken fade, end screen greying.
        private static readonly int[] FaceState =
        {
            Shader.PropertyToID("_VertexGhost"), Shader.PropertyToID("_Opacity"), Shader.PropertyToID("_Desaturate"),
        };

        private static readonly int SkinColor = Shader.PropertyToID("_SkinColor");
        private static readonly int Spin = Shader.PropertyToID("_Spin");

        private static readonly List<LayerRig> All = new List<LayerRig>();

        private readonly List<Card> _cards = new List<Card>();
        private readonly float?[] _faceState = new float?[FaceState.Length];
        private PhotonPlayer _owner;
        private Renderer _accessory;
        private Renderer _mouth;
        private Renderer _thirdEye;
        // Types with items we could not find, and the options that were searched.
        private readonly Dictionary<LayerType, CustomizationOption[]> _missing = new Dictionary<LayerType, CustomizationOption[]>();
        private float _nextRetry;

        public Transform AccessoryCard => _accessory.transform;

        public IReadOnlyList<Card> Cards => _cards;

        public static void Attach(PhotonPlayer owner, Renderer accessory, Renderer mouth, GameObject thirdEye)
        {
            if (owner == null || accessory == null || mouth == null) return;
            GameObject face = accessory.transform.parent.gameObject;
            LayerRig rig = face.GetComponent<LayerRig>();
            if (rig == null)
            {
                rig = face.AddComponent<LayerRig>();
                All.Add(rig);
            }
            rig._owner = owner;
            rig._accessory = accessory;
            rig._mouth = mouth;
            rig._thirdEye = thirdEye != null ? thirdEye.GetComponent<Renderer>() : null;
            rig.Rebuild();
        }

        /// <summary>Redraws every head belonging to a player. Null means the local player.</summary>
        public static void RebuildFor(PhotonPlayer player)
        {
            // OnDestroy is not reliable for objects that were never active, so prune here.
            All.RemoveAll(rig => rig == null);
            foreach (LayerRig rig in All)
            {
                bool match = player == null || player.IsLocal
                    ? rig._owner.IsLocal
                    : !rig._owner.IsLocal && rig._owner.ActorNumber == player.ActorNumber;
                if (match) Plugin.Guard("draw layers", rig.Rebuild);
            }
        }

        private void Rebuild()
        {
            // Null means "no data", which must leave the player's normal look alone.
            Look look = _owner.IsLocal ? LocalLayers.Look : LayerSync.RemoteLook(_owner);
            List<Layer> layers = look?.Items;
            // The same goes for each type the player has not edited.
            bool replaceAccessory = look != null && look.Edits(LayerType.Accessory);
            _accessory.forceRenderingOff = replaceAccessory;
            if (_thirdEye != null) _thirdEye.forceRenderingOff = replaceAccessory;

            var wanted = new List<KeyValuePair<int, CustomizationOption>>();
            _missing.Clear();
            for (int i = 0; layers != null && i < layers.Count && wanted.Count < Layer.Budget; i++)
            {
                if (!Catalog.IsSupported(layers[i].Type)) continue;
                CustomizationOption option = Catalog.Find(layers[i]);
                if (option != null) wanted.Add(new KeyValuePair<int, CustomizationOption>(i, option));
                else _missing[layers[i].Type] = Catalog.Options(layers[i].Type);
            }

            // While dragging only the placement changes, so existing cards are reused.
            bool same = wanted.Count == _cards.Count;
            for (int i = 0; same && i < wanted.Count; i++)
            {
                same = _cards[i].Option == wanted[i].Value && _cards[i].Renderer != null;
            }
            if (!same)
            {
                Clear();
                foreach (var pair in wanted) _cards.Add(CreateCard(pair.Value));
                AssignDrawOrder();
            }

            for (int i = 0; i < _cards.Count; i++)
            {
                Card card = _cards[i];
                card.LayerIndex = wanted[i].Key;
                Transform t = card.Renderer.transform;
                t.localPosition = card.Base.localPosition;
                t.localScale = card.Base.localScale;
                t.localRotation = Placement.Rotation(layers[card.LayerIndex]) * card.Base.localRotation;
            }
            MirrorFaceState();
        }

        private Card CreateCard(CustomizationOption option)
        {
            // The third eye is a real eye with its own card and shader settings, not an accessory texture.
            bool thirdEye = option.isThirdEye && _thirdEye != null;
            Renderer source = thirdEye ? _thirdEye : _accessory;
            Renderer clone = Instantiate(source.gameObject, source.transform.parent).GetComponent<Renderer>();
            clone.name = "PeakLayers " + option.name;
            clone.forceRenderingOff = false;
            var material = new Material(source.sharedMaterial);
            if (!thirdEye) material.SetTexture(MainTex, option.texture);
            clone.sharedMaterial = material;
            clone.gameObject.SetActive(true);
            return new Card { Option = option, Renderer = clone, Material = material, Base = source.transform };
        }

        /// <summary>Later layers draw on top, except that "under eye" items stay below the eyes as in vanilla.</summary>
        private void AssignDrawOrder()
        {
            int under = _cards.Count(c => c.Option.drawUnderEye);
            int over = 0;
            foreach (Card card in _cards)
            {
                card.Material.renderQueue = card.Option.drawUnderEye ? EyeQueue - under-- : EyeQueue + 1 + over++;
            }
        }

        private void LateUpdate()
        {
            if (_missing.Count > 0 && Time.unscaledTime >= _nextRetry)
            {
                // Cosmetic packs can register after we first draw.
                _nextRetry = Time.unscaledTime + 1f;
                if (_missing.Any(m => Catalog.Options(m.Key) != m.Value)) Plugin.Guard("draw layers", Rebuild);
            }
            MirrorFaceState();
        }

        /// <summary>
        /// Follows the mouth, which the game always shows, hides and fades together with the face. That covers
        /// skeletons, mushrooms, ghosts and first person without patching each of them.
        /// </summary>
        private void MirrorFaceState()
        {
            if (_cards.Count == 0 || _mouth == null) return;
            bool visible = _mouth.enabled && _mouth.gameObject.activeInHierarchy;
            Material face = _mouth.sharedMaterial;
            for (int i = 0; i < FaceState.Length; i++)
            {
                _faceState[i] = visible && face.HasProperty(FaceState[i]) ? face.GetFloat(FaceState[i]) : (float?)null;
            }
            foreach (Card card in _cards)
            {
                if (card.Renderer == null) continue;
                card.Renderer.enabled = visible;
                if (!visible) continue;

                // The game may have swapped in its own instance, so always write to the current one.
                Material material = card.Renderer.sharedMaterial;
                for (int i = 0; i < FaceState.Length; i++)
                {
                    if (_faceState[i].HasValue && material.HasProperty(FaceState[i])) material.SetFloat(FaceState[i], _faceState[i].Value);
                }
                if (card.Option.isThirdEye && _thirdEye != null)
                {
                    Material eye = _thirdEye.sharedMaterial;
                    material.SetTexture(MainTex, eye.GetTexture(MainTex));
                    material.SetColor(SkinColor, eye.GetColor(SkinColor));
                    CopyFloat(eye, material, Spin);
                }
            }
        }

        private static void CopyFloat(Material from, Material to, int id)
        {
            if (from.HasProperty(id) && to.HasProperty(id)) to.SetFloat(id, from.GetFloat(id));
        }

        private void Clear()
        {
            foreach (Card card in _cards)
            {
                if (card.Renderer != null)
                {
                    Material current = card.Renderer.sharedMaterial;
                    if (current != card.Material) Destroy(current);
                    // Destroy waits for the end of the frame; hide now so old and new never overlap.
                    card.Renderer.gameObject.SetActive(false);
                    Destroy(card.Renderer.gameObject);
                }
                Destroy(card.Material);
            }
            _cards.Clear();
        }

        private void OnDestroy()
        {
            All.Remove(this);
            Clear();
        }
    }
}
