using System;
using System.Collections.Generic;
using UnityEngine;
using PhotonPlayer = Photon.Realtime.Player;

namespace PeakLayers
{
    /// <summary>
    /// Shows and places one head's hat. Hats are models the game keeps on every head and switches on by index. We use
    /// those same objects instead of copies, so outfit colours, first-person hiding and the like keep working.
    /// </summary>
    internal sealed class HatRig
    {
        private struct Pose
        {
            public Vector3 Position;
            public Quaternion Rotation;
        }

        private readonly CustomizationRefs _refs;
        private readonly Dictionary<Transform, Pose> _vanilla = new Dictionary<Transform, Pose>();
        // The head as seen from the hats' parent. Measured once, because the game slides that parent up and down when
        // a player looks like a chicken, and a moved hat has to slide along.
        private readonly Vector3 _center;
        private readonly Quaternion _faceToHats;
        private bool _changed; // Whether we ever drew here, so there is something to put back.

        public HatRig(CustomizationRefs refs, Transform face, Transform card)
        {
            _refs = refs;
            _center = refs.hatTransform.InverseTransformPoint(face.TransformPoint(card.localPosition));
            _faceToHats = Placement.Inverse(refs.hatTransform.rotation) * face.rotation;
            RememberPoses();
        }

        public bool IsFor(CustomizationRefs refs) { return _refs == refs; }

        /// <summary>Whether the outfit brings its own hat, which is shown instead of the player's.</summary>
        public bool ForcedByOutfit { get; private set; }

        /// <summary>The player's own hat as drawn by us, or null if there is none to see.</summary>
        public Renderer Own { get; private set; }

        /// <summary>
        /// <paramref name="edited"/> false means the player has the game's own hat. Otherwise they wear
        /// <paramref name="option"/> placed as <paramref name="layer"/>, or no hat if those are null.
        /// </summary>
        public void Draw(PhotonPlayer owner, bool edited, CustomizationOption option, Layer layer)
        {
            int forced = Catalog.OutfitHat(owner);
            ForcedByOutfit = forced >= 0;
            Own = null;
            if (!edited && !_changed) return;
            _changed = true;
            RememberPoses(); // Cosmetic packs can add hats later.

            int shown = forced;
            if (!ForcedByOutfit)
            {
                // Not the index the game was sent: it can mean another hat here if our packs differ.
                if (!edited) shown = Catalog.VanillaHat(owner);
                else shown = option != null ? Array.IndexOf(Catalog.Options(LayerType.Hat), option) : -1;
            }
            // An outfit's hat is part of the outfit, so it stays where it belongs.
            Quaternion turn = ForcedByOutfit || !edited || layer == null
                ? new Quaternion(0, 0, 0, 1)
                : _faceToHats * Placement.Rotation(layer) * Placement.Inverse(_faceToHats);

            Renderer hat = null;
            for (int i = 0; i < _refs.playerHats.Length; i++)
            {
                Renderer candidate = _refs.playerHats[i];
                if (candidate == null) continue;
                candidate.gameObject.SetActive(i == shown);
                if (i == shown) hat = candidate;
            }
            if (edited && !ForcedByOutfit) Own = hat;
            if (hat != null) Place(Root(hat), Root(hat), turn);
            DrawShadow(hat, turn);
        }

        /// <summary>The shadow is a separate object, which the game only shows for the local player in first person.</summary>
        private void DrawShadow(Renderer hat, Quaternion turn)
        {
            MeshFilter shadow = _refs.hatShadowMeshFilter;
            if (shadow == null) return;
            // The game switches the object itself on and off, so leave that alone.
            Renderer renderer = shadow.GetComponent<Renderer>();
            if (renderer != null) renderer.forceRenderingOff = hat == null;
            if (hat == null) return;

            // Like the game, use the first hat's mesh for a hat without a plain one (the propeller hat).
            MeshFilter source = hat.GetComponent<MeshFilter>();
            if (source == null) source = _refs.playerHats[0].GetComponent<MeshFilter>();
            shadow.sharedMesh = source.sharedMesh;
            Place(shadow.transform, Root(source), turn);
            shadow.transform.localScale = source.transform.localScale;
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
