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
            public Renderer Base; // The vanilla card this one was cloned from.
            public bool Mirrored; // The other half of a pair.
        }

        /// <summary>A card that should exist.</summary>
        private struct Wanted
        {
            public int LayerIndex;
            public CustomizationOption Option;
            public Renderer Base;
            public bool Mirrored;
        }

        private const int EyeQueue = 3008;

        private static readonly int MainTex = Shader.PropertyToID("_MainTex");
        private static readonly int Opacity = Shader.PropertyToID("_Opacity");

        // State the game animates on the vanilla face: first-person hiding, chicken fade, end screen greying.
        private static readonly int[] FaceState =
        {
            Shader.PropertyToID("_VertexGhost"), Opacity, Shader.PropertyToID("_Desaturate"),
        };

        private static readonly int SkinColor = Shader.PropertyToID("_SkinColor");
        private static readonly int BlushTex = Shader.PropertyToID("_BlushTex");
        private static readonly int Spin = Shader.PropertyToID("_Spin");
        private static readonly int EyePosition = Shader.PropertyToID("_EyePosition");
        private static readonly int UseTalkSprites = Shader.PropertyToID("_UseTalkSprites");
        private static readonly int TalkSprite = Shader.PropertyToID("_TalkSprite");

        // What the materials of the game's cards must have. The other face state is left out: these shaders never list it.
        public static readonly int[] AccessoryProperties = { MainTex };
        public static readonly int[] MouthProperties = { MainTex, Opacity, UseTalkSprites, TalkSprite };
        public static readonly int[] EyeProperties = { MainTex, Opacity, SkinColor, BlushTex, Spin, EyePosition };

        private static readonly List<LayerRig> All = new List<LayerRig>();
        private static readonly HatRig.Hat[] NoHats = new HatRig.Hat[0];

        private readonly List<Card> _cards = new List<Card>();
        // The blush on the cheeks, which the game draws with the eyes. Empty while the vanilla eyes are showing.
        private readonly List<Card> _cheeks = new List<Card>();
        private readonly float?[] _faceState = new float?[FaceState.Length];
        private PhotonPlayer _owner;
        private Renderer _accessory;
        private Renderer _mouth;
        private Renderer _thirdEye;
        private Renderer _eye; // Null if this head has no ordinary pair of eyes.
        private Renderer _mirroredEye;
        private HatRig _hat; // Null if this head has no hats, such as a ghost's.
        // Types with items we could not find, and the options that were searched.
        private readonly Dictionary<LayerType, CustomizationOption[]> _missing = new Dictionary<LayerType, CustomizationOption[]>();
        private float _nextRetry;

        public Transform AccessoryCard => _accessory.transform;

        public IReadOnlyList<Card> Cards => _cards;

        /// <summary>Whether the player's outfit brings a hat of its own.</summary>
        public bool HatForcedByOutfit => _hat != null && _hat.ForcedByOutfit;

        /// <summary>The player's own hats that are showing.</summary>
        public IReadOnlyList<HatRig.Hat> Hats => _hat != null ? _hat.Own : NoHats;

        public static void Attach(PhotonPlayer owner, CustomizationRefs refs)
        {
            Attach(owner, refs.accessoryRenderer, refs.mouthRenderer, refs.thirdEye, refs.EyeRenderers, refs);
        }

        /// <param name="hats">Null for ghosts: the game gives them no hats.</param>
        public static void Attach(PhotonPlayer owner, Renderer accessory, Renderer mouth, GameObject thirdEye, Renderer[] eyes, CustomizationRefs hats)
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
            rig.FindEyes(eyes);
            bool hasHats = hats != null && hats.hatTransform != null && hats.playerHats != null;
            if (rig._hat != null && !(hasHats && rig._hat.IsFor(hats)))
            {
                rig._hat.Clear();
                rig._hat = null;
            }
            if (hasHats && rig._hat == null) rig._hat = new HatRig(hats, face.transform, accessory.transform);
            rig.Rebuild();
        }

        /// <summary>Adds to <paramref name="problems"/> what one of the game's cards lacks for us to draw it.</summary>
        public static void CheckMaterial(List<string> problems, string what, Renderer card, int[] properties)
        {
            Material material = card != null ? card.sharedMaterial : null;
            if (material == null) problems.Add(what + " on the head");
            else if (!properties.All(material.HasProperty)) problems.Add($"the look of the {what} ({material.shader.name})");
        }

        private void FindEyes(Renderer[] eyes)
        {
            _eye = _mirroredEye = null;
            // The game lists the third eye here too, but it comes and goes with the accessory.
            Renderer[] pair = eyes == null ? new Renderer[0] : eyes.Where(eye => eye != null && eye != _thirdEye).ToArray();
            if (pair.Length != 2) return;
            // Each side has its own mirrored mesh, so tell them apart instead of trusting their order.
            bool firstIsLeft = Placement.IsLeftOf(pair[0].transform.localRotation, pair[1].transform.localRotation);
            _eye = pair[firstIsLeft ? 1 : 0];
            _mirroredEye = pair[firstIsLeft ? 0 : 1];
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
            if (_eye != null) _eye.forceRenderingOff = _mirroredEye.forceRenderingOff = look != null && look.Edits(LayerType.Eyes);
            // Only stops it from being drawn: the game keeps animating it, and MirrorFaceState keeps reading it.
            _mouth.forceRenderingOff = look != null && look.Edits(LayerType.Mouth);

            var wanted = new List<Wanted>();
            int items = 0;
            var hats = new List<HatRig.Worn>();
            _missing.Clear();
            for (int i = 0; layers != null && i < layers.Count && items < Layer.Budget; i++)
            {
                if (!Catalog.IsSupported(layers[i].Type)) continue;
                CustomizationOption option = Catalog.Find(layers[i]);
                if (option == null)
                {
                    _missing[layers[i].Type] = Catalog.Options(layers[i].Type);
                    continue;
                }
                items++;
                if (layers[i].Type == LayerType.Hat)
                {
                    hats.Add(new HatRig.Worn { LayerIndex = i, Option = option, Layer = layers[i] });
                }
                else if (layers[i].Type == LayerType.Eyes)
                {
                    if (_eye == null) continue;
                    wanted.Add(new Wanted { LayerIndex = i, Option = option, Base = _eye });
                    wanted.Add(new Wanted { LayerIndex = i, Option = option, Base = _mirroredEye, Mirrored = true });
                }
                else if (layers[i].Type == LayerType.Mouth)
                {
                    wanted.Add(new Wanted { LayerIndex = i, Option = option, Base = _mouth });
                }
                else
                {
                    // The third eye is a real eye with its own card and shader settings, not an accessory texture.
                    wanted.Add(new Wanted { LayerIndex = i, Option = option, Base = option.isThirdEye && _thirdEye != null ? _thirdEye : _accessory });
                }
            }

            // While dragging only the placement changes, so existing cards are reused.
            bool same = wanted.Count == _cards.Count;
            for (int i = 0; same && i < wanted.Count; i++)
            {
                same = _cards[i].Option == wanted[i].Option && _cards[i].Base == wanted[i].Base && _cards[i].Renderer != null;
            }
            if (!same)
            {
                Clear(_cards);
                foreach (Wanted card in wanted) _cards.Add(CreateCard(card));
                AssignDrawOrder();
            }

            DrawCheeks(look != null && look.Edits(LayerType.Eyes));

            for (int i = 0; i < _cards.Count; i++)
            {
                Card card = _cards[i];
                card.LayerIndex = wanted[i].LayerIndex;
                Layer layer = layers[card.LayerIndex];
                Transform t = card.Renderer.transform;
                Transform vanilla = card.Base.transform;
                t.localPosition = vanilla.localPosition;
                // Accessories already sit further out.
                t.localScale = vanilla.localScale * (card.Base == _accessory ? 1f : Placement.CardLift);
                t.localRotation = (card.Mirrored ? Placement.MirroredRotation(layer) : Placement.Rotation(layer)) * vanilla.localRotation;
            }
            MirrorFaceState();
            _hat?.Draw(_owner, look != null && look.Edits(LayerType.Hat), hats);
        }

        private Card CreateCard(Wanted wanted)
        {
            Card card = CloneCard(wanted.Base, wanted.Option.name);
            card.Option = wanted.Option;
            card.Mirrored = wanted.Mirrored;
            if (card.Base != _thirdEye) card.Material.SetTexture(MainTex, wanted.Option.texture);
            // The eye card also shows the blush of the cheek below it, which must not move with the eye. See DrawCheeks.
            if (IsPairCard(card)) card.Material.SetTexture(BlushTex, null);
            return card;
        }

        private static Card CloneCard(Renderer source, string name)
        {
            Renderer clone = Instantiate(source.gameObject, source.transform.parent).GetComponent<Renderer>();
            clone.name = "PeakLayers " + name;
            clone.forceRenderingOff = false;
            var material = new Material(source.sharedMaterial);
            clone.sharedMaterial = material;
            clone.gameObject.SetActive(true);
            return new Card { Renderer = clone, Material = material, Base = source };
        }

        /// <summary>
        /// Hiding the vanilla eyes hides the blush on the cheeks too. This shows it again in its vanilla place, using
        /// eye cards without an eye. They are not in <see cref="Cards"/>, so they cannot be picked or outlined.
        /// </summary>
        private void DrawCheeks(bool eyesHidden)
        {
            bool wanted = eyesHidden && _eye != null;
            if (_cheeks.Count > 0 && !(wanted && _cheeks[0].Base == _eye && _cheeks.All(c => c.Renderer != null))) Clear(_cheeks);
            if (!wanted) return;
            if (_cheeks.Count == 0)
            {
                foreach (Renderer eye in new[] { _eye, _mirroredEye })
                {
                    Card cheek = CloneCard(eye, "Cheek");
                    cheek.Material.SetTexture(MainTex, Texture2D.blackTexture); // Shows nothing: also transparent.
                    cheek.Renderer.transform.localScale = eye.transform.localScale * Placement.CardLift;
                    _cheeks.Add(cheek);
                }
            }
            // Part of the skin, so under every item, including vanilla "under eye" accessories.
            int lowest = _cards.Select(c => c.Material.renderQueue).DefaultIfEmpty(EyeQueue).Min();
            foreach (Card cheek in _cheeks) cheek.Material.renderQueue = System.Math.Min(lowest, EyeQueue - 1) - 1;
        }

        /// <summary>
        /// Later layers draw on top of earlier ones of the same type. Between types it is as in vanilla: "under eye"
        /// accessories, then mouths and eyes, then other accessories. The game leaves the order of mouths and eyes open.
        /// We always put mouths below, growing downwards, so they also stay under eyes and accessories that are vanilla.
        /// </summary>
        private void AssignDrawOrder()
        {
            int mouths = _cards.Count(IsMouthCard);
            int under = mouths + _cards.Count(c => !IsPairCard(c) && !IsMouthCard(c) && c.Option.drawUnderEye);
            int eye = EyeQueue;
            // Leave the eyes' own queue free even if we draw none, since the vanilla ones may be showing.
            int over = EyeQueue + System.Math.Max(1, _cards.Count(IsPairCard));
            foreach (Card card in _cards)
            {
                if (IsPairCard(card)) card.Material.renderQueue = eye++;
                else if (IsMouthCard(card)) card.Material.renderQueue = EyeQueue - mouths--;
                else card.Material.renderQueue = card.Option.drawUnderEye ? EyeQueue - under-- : over++;
            }
        }

        private bool IsPairCard(Card card) { return card.Base == _eye || card.Base == _mirroredEye; }

        private bool IsMouthCard(Card card) { return card.Base == _mouth; }

        private void LateUpdate()
        {
            if (_missing.Count > 0 && Time.unscaledTime >= _nextRetry)
            {
                // Cosmetic packs can register after we first draw.
                _nextRetry = Time.unscaledTime + 1f;
                if (_missing.Any(m => Catalog.Options(m.Key) != m.Value)) Plugin.Guard("draw layers", Rebuild);
            }
            MirrorFaceState();
            _hat?.Mirror();
        }

        /// <summary>
        /// Follows the vanilla mouth, which the game always shows, hides and fades together with the face. That covers
        /// skeletons, mushrooms, ghosts and first person without patching each of them. It works while we hide that
        /// mouth, because the game never touches forceRenderingOff.
        /// </summary>
        private void MirrorFaceState()
        {
            if (_cards.Count + _cheeks.Count == 0 || _mouth == null) return;
            bool visible = _mouth.enabled;
            // The final cutscene switches the mouth's object off to show a screaming one instead. That is not the face
            // being hidden, so only our mouths make way for it.
            bool mouthReplaced = !_mouth.gameObject.activeSelf;
            Material face = _mouth.sharedMaterial;
            for (int i = 0; i < FaceState.Length; i++)
            {
                _faceState[i] = visible && face.HasProperty(FaceState[i]) ? face.GetFloat(FaceState[i]) : (float?)null;
            }
            foreach (Card card in _cards)
            {
                if (!MirrorVisibility(card, visible && !(mouthReplaced && IsMouthCard(card)))) continue;
                Material material = card.Renderer.sharedMaterial;
                if (IsMouthCard(card)) MirrorTalking(face, material);
                else if (card.Base != _accessory) MirrorEye(card, material);
            }
            foreach (Card cheek in _cheeks)
            {
                if (MirrorVisibility(cheek, visible)) cheek.Renderer.sharedMaterial.SetColor(SkinColor, cheek.Base.sharedMaterial.GetColor(SkinColor));
            }
        }

        /// <summary>Shows or hides a card, and fades it like the face. False if there is nothing more to update.</summary>
        private bool MirrorVisibility(Card card, bool shown)
        {
            if (card.Renderer == null) return false;
            card.Renderer.enabled = shown;
            if (!shown) return false;

            // The game may have swapped in its own instance, so always write to the current one.
            Material material = card.Renderer.sharedMaterial;
            for (int i = 0; i < FaceState.Length; i++)
            {
                if (_faceState[i].HasValue && material.HasProperty(FaceState[i])) material.SetFloat(FaceState[i], _faceState[i].Value);
            }
            return true;
        }

        /// <summary>The game animates talking on the vanilla mouth: it switches to a sprite that depends on the volume.</summary>
        private static void MirrorTalking(Material mouth, Material material)
        {
            CopyFloat(mouth, material, UseTalkSprites);
            if (mouth.HasProperty(TalkSprite)) material.SetTexture(TalkSprite, mouth.GetTexture(TalkSprite));
        }

        /// <summary>
        /// Skin colour, gaze and spinning come from the vanilla eye. So does its texture while the game shows a special
        /// one, such as passed out, dead or zombie. Those are not items, so reviving brings our own back by itself.
        /// </summary>
        private void MirrorEye(Card card, Material material)
        {
            Material eye = card.Base.sharedMaterial;
            Texture shown = eye.GetTexture(MainTex);
            bool own = card.Base != _thirdEye && (shown == null || Catalog.IsItemTexture(LayerType.Eyes, shown));
            material.SetTexture(MainTex, own ? card.Option.texture : shown);
            material.SetColor(SkinColor, eye.GetColor(SkinColor));
            CopyFloat(eye, material, Spin);
            if (eye.HasProperty(EyePosition))
            {
                material.SetVector(EyePosition, Placement.Gaze(card.Renderer.transform.localRotation, eye.GetVector(EyePosition)));
            }
        }

        private static void CopyFloat(Material from, Material to, int id)
        {
            if (from.HasProperty(id) && to.HasProperty(id)) to.SetFloat(id, from.GetFloat(id));
        }

        private static void Clear(List<Card> cards)
        {
            foreach (Card card in cards)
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
            cards.Clear();
        }

        private void OnDestroy()
        {
            All.Remove(this);
            Clear(_cards);
            Clear(_cheeks);
            _hat?.Clear();
        }
    }
}
