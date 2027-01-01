using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;
using PhotonPlayer = Photon.Realtime.Player;

namespace PeakLayers
{
    /// <summary>
    /// Shows and places one head's hats. Hats are models the game keeps on every head, one of each, and switches on by
    /// index. We use those same objects where we can, so outfit colours, first-person hiding and the like keep working.
    /// Only further copies of the same hat are clones, which follow the game's object they were made from.
    /// </summary>
    internal sealed class HatRig
    {
        /// <summary>A hat that should be worn.</summary>
        internal struct Worn
        {
            public int LayerIndex;
            public CustomizationOption Option;
            public Layer Layer;
        }

        /// <summary>A worn hat as drawn by us.</summary>
        internal struct Hat
        {
            public int LayerIndex;
            public Renderer Renderer;
        }

        private struct Pose
        {
            public Vector3 Position;
            public Quaternion Rotation;
        }

        /// <summary>One hat to show, with its shadow.</summary>
        private struct Shown
        {
            public Renderer Source; // The game's own object.
            public Renderer Renderer; // That one, or a clone of it.
            public Quaternion Turn;
        }

        private sealed class Copy
        {
            public Renderer Source;
            public Renderer Renderer;
            public Transform Root;
        }

        private readonly CustomizationRefs _refs;
        private readonly Dictionary<Transform, Pose> _vanilla = new Dictionary<Transform, Pose>();
        // The head as seen from the hats' parent. Measured once, because the game slides that parent up and down when
        // a player looks like a chicken, and a moved hat has to slide along.
        private readonly Vector3 _center;
        private readonly Quaternion _faceToHats;
        private readonly List<Hat> _own = new List<Hat>();
        private readonly List<Copy> _copies = new List<Copy>();
        private readonly List<MeshFilter> _shadows = new List<MeshFilter>(); // For every hat after the first.
        private readonly List<Material> _materials = new List<Material>(); // Reused, since these are compared every frame.
        private readonly List<Material> _copyMaterials = new List<Material>();
        private bool _changed; // Whether we ever drew here, so there is something to put back.

        public HatRig(CustomizationRefs refs, Transform face, Transform card)
        {
            _refs = refs;
            _center = refs.hatTransform.InverseTransformPoint(face.TransformPoint(card.localPosition));
            _faceToHats = Placement.Inverse(refs.hatTransform.rotation) * face.rotation;
            RememberPoses();
        }

        public bool IsFor(CustomizationRefs refs) { return _refs == refs; }

        /// <summary>Whether the outfit brings its own hat, which is shown along with the player's.</summary>
        public bool ForcedByOutfit { get; private set; }

        /// <summary>The player's own hats as drawn by us. Not the outfit's, and empty while they have the game's own hat.</summary>
        public IReadOnlyList<Hat> Own => _own;

        /// <summary>
        /// <paramref name="edited"/> false means the player has the game's own hat. Otherwise they wear
        /// <paramref name="worn"/>, which can be empty.
        /// </summary>
        public void Draw(PhotonPlayer owner, bool edited, List<Worn> worn)
        {
            int outfit = Catalog.OutfitHat(owner);
            ForcedByOutfit = outfit >= 0;
            _own.Clear();
            if (!edited && !_changed) return;
            _changed = true;
            RememberPoses(); // Cosmetic packs can add hats later.

            var shown = new List<Shown>();
            var used = new HashSet<Renderer>();
            // An outfit's hat is part of the outfit, so it stays where it belongs. Otherwise this is the hat of a player
            // we have no data for. Not for others: the index the game was sent can mean another hat here if our packs differ.
            Renderer vanilla = HatAt(ForcedByOutfit ? outfit : edited ? -1 : Catalog.VanillaHat(owner));
            if (vanilla != null)
            {
                used.Add(vanilla);
                shown.Add(new Shown { Source = vanilla, Renderer = vanilla, Turn = new Quaternion(0, 0, 0, 1) });
            }

            var wanted = new List<(Worn Hat, Renderer Source, bool Copy)>();
            if (edited)
            {
                foreach (Worn hat in worn)
                {
                    Renderer source = HatAt(Array.IndexOf(Catalog.Options(LayerType.Hat), hat.Option));
                    if (source != null) wanted.Add((hat, source, !used.Add(source)));
                }
            }
            MakeCopies(wanted.Where(w => w.Copy).Select(w => w.Source).ToList());
            int copy = 0;
            foreach ((Worn hat, Renderer source, bool isCopy) in wanted)
            {
                Renderer renderer = isCopy ? _copies[copy++].Renderer : source;
                _own.Add(new Hat { LayerIndex = hat.LayerIndex, Renderer = renderer });
                shown.Add(new Shown
                {
                    Source = source,
                    Renderer = renderer,
                    Turn = _faceToHats * Placement.Rotation(hat.Layer) * Placement.Inverse(_faceToHats),
                });
            }

            foreach (Renderer hat in _refs.playerHats)
            {
                if (hat != null) hat.gameObject.SetActive(used.Contains(hat));
            }
            foreach (Shown hat in shown)
            {
                Copy clone = _copies.Find(c => c.Renderer == hat.Renderer);
                Place(clone != null ? clone.Root : Root(hat.Source), Root(hat.Source), hat.Turn);
            }
            DrawShadows(shown);
            Mirror();
        }

        /// <summary>
        /// Call every frame. Clones use the very materials of the game's object, so colours, fading and first-person hiding
        /// carry over by themselves. Only a change of material or of visibility has to be passed on.
        /// </summary>
        public void Mirror()
        {
            foreach (Copy copy in _copies)
            {
                if (copy.Renderer == null || copy.Source == null) continue;
                copy.Renderer.enabled = copy.Source.enabled;
                copy.Source.GetSharedMaterials(_materials);
                copy.Renderer.GetSharedMaterials(_copyMaterials);
                if (!_materials.SequenceEqual(_copyMaterials)) copy.Renderer.SetSharedMaterials(_materials);
            }
            foreach (MeshFilter shadow in _shadows)
            {
                // The game shows the shadow only for the local player in first person.
                if (shadow != null) shadow.gameObject.SetActive(_refs.hatShadowMeshFilter.gameObject.activeSelf);
            }
        }

        /// <summary>Removes everything we added to the head.</summary>
        public void Clear()
        {
            _own.Clear();
            MakeCopies(new List<Renderer>());
            KeepShadows(0);
        }

        private Renderer HatAt(int index) { return index >= 0 && index < _refs.playerHats.Length ? _refs.playerHats[index] : null; }

        /// <summary>While dragging only the placement changes, so existing clones are reused.</summary>
        private void MakeCopies(List<Renderer> sources)
        {
            if (_copies.All(c => c.Renderer != null) && _copies.Select(c => c.Source).SequenceEqual(sources)) return;
            foreach (Copy copy in _copies) Remove(copy.Root);
            _copies.Clear();
            foreach (Renderer source in sources)
            {
                Transform original = Root(source);
                Transform root = Object.Instantiate(original.gameObject, original.parent).transform;
                // The hat can be anywhere below the object we clone, and has the same place in the clone.
                int place = Array.IndexOf(original.GetComponentsInChildren<Renderer>(true), source);
                Renderer renderer = root.GetComponentsInChildren<Renderer>(true)[place];
                root.name = "PeakLayers " + source.name;
                renderer.gameObject.SetActive(true);
                _copies.Add(new Copy { Source = source, Renderer = renderer, Root = root });
            }
        }

        /// <summary>The game has one shadow, a separate object. The first hat uses that one, and the others clones of it.</summary>
        private void DrawShadows(List<Shown> hats)
        {
            MeshFilter shadow = _refs.hatShadowMeshFilter;
            if (shadow == null) return;
            // The game switches the object itself on and off, so leave that alone.
            Renderer renderer = shadow.GetComponent<Renderer>();
            if (renderer != null) renderer.forceRenderingOff = hats.Count == 0;
            KeepShadows(Math.Max(0, hats.Count - 1));
            for (int i = 0; i < hats.Count; i++) DrawShadow(i == 0 ? shadow : _shadows[i - 1], hats[i]);
        }

        private void KeepShadows(int count)
        {
            for (int i = _shadows.Count - 1; i >= 0; i--)
            {
                if (i < count && _shadows[i] != null) continue;
                if (_shadows[i] != null) Remove(_shadows[i].transform);
                _shadows.RemoveAt(i);
            }
            while (_shadows.Count < count)
            {
                MeshFilter original = _refs.hatShadowMeshFilter;
                MeshFilter shadow = Object.Instantiate(original.gameObject, original.transform.parent).GetComponent<MeshFilter>();
                shadow.name = "PeakLayers hat shadow";
                _shadows.Add(shadow);
            }
        }

        private void DrawShadow(MeshFilter shadow, Shown hat)
        {
            // Like the game, use the first hat's mesh for a hat without a plain one (the propeller hat).
            MeshFilter source = hat.Source.GetComponent<MeshFilter>();
            if (source == null) source = _refs.playerHats[0].GetComponent<MeshFilter>();
            shadow.sharedMesh = source.sharedMesh;
            Place(shadow.transform, Root(source), hat.Turn);
            shadow.transform.localScale = source.transform.localScale;
        }

        private static void Remove(Transform clone)
        {
            if (clone == null) return;
            // Destroy waits for the end of the frame; hide now so old and new never overlap.
            clone.gameObject.SetActive(false);
            Object.Destroy(clone.gameObject);
        }

        /// <summary>Turns something about the head's centre, starting from where the game has <paramref name="hat"/>.</summary>
        private void Place(Transform moved, Transform hat, Quaternion turn)
        {
            Pose vanilla = _vanilla[hat];
            moved.localPosition = _center + turn * (vanilla.Position - _center);
            moved.localRotation = turn * vanilla.Rotation;
        }

        private void RememberPoses()
        {
            foreach (Renderer hat in _refs.playerHats)
            {
                if (hat == null) continue;
                Transform root = Root(hat);
                if (!_vanilla.ContainsKey(root)) _vanilla[root] = new Pose { Position = root.localPosition, Rotation = root.localRotation };
            }
        }

        /// <summary>
        /// The object to move. The propeller hat is a skinned mesh, which follows its bones and not its own transform, so
        /// take the object that holds both.
        /// </summary>
        private Transform Root(Component hat)
        {
            Transform root = hat.transform;
            while (root.parent != null && root.parent != _refs.hatTransform) root = root.parent;
            return root.parent != null ? root : hat.transform;
        }
    }
}
