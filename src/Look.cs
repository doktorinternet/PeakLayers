using System;
using System.Collections.Generic;
using System.Linq;

namespace PeakLayers
{
    /// <summary>
    /// What one player wears: their items, and which types those items speak for. A type that was never edited keeps
    /// its vanilla look, which is not the same as an edited type with no items: that one is worn empty.
    /// </summary>
    public sealed class Look
    {
        /// <summary>What data from 0.2.0 speaks for. It only knew accessories, and did not say so.</summary>
        public static readonly LayerType[] AccessoriesOnly = { LayerType.Accessory };

        private readonly HashSet<LayerType> _edited;

        /// <summary>All types in one list, bottom to top.</summary>
        public List<Layer> Items { get; }

        /// <summary>Includes types this version does not know, so they survive being loaded and saved.</summary>
        public IEnumerable<LayerType> Edited => _edited;

        public Look() : this(new Layer[0], new LayerType[0]) { }

        /// <summary>Cleans the items, so this is safe for anything read from disk or network.</summary>
        public Look(IEnumerable<Layer> items, IEnumerable<LayerType> edited)
        {
            Items = Layer.Sanitize(items);
            // Items without a number, from older files and other players, count as added last and in list order.
            int added = 0;
            foreach (Layer layer in Items.OrderBy(l => l.Added > 0 ? l.Added : int.MaxValue).ToList()) layer.Added = ++added;
            _edited = new HashSet<LayerType>(edited);
            _edited.UnionWith(Items.Select(layer => layer.Type));
        }

        public bool Edits(LayerType type) { return _edited.Contains(type); }

        /// <summary>Wears a new item, on top of the others.</summary>
        public void Add(Layer layer)
        {
            layer.Added = Items.Count == 0 ? 1 : Items.Max(l => l.Added) + 1;
            Items.Add(layer);
        }

        /// <summary>
        /// First edit of a type: take over what the player already wears. Null means they wear none. Returns false if
        /// nothing changed. That includes a full budget: the worn item would not be drawn, so the type stays vanilla.
        /// </summary>
        public bool Import(LayerType type, string wornItem)
        {
            if (Edits(type) || (wornItem != null && Items.Count >= Layer.Budget)) return false;
            _edited.Add(type);
            if (wornItem != null) Add(new Layer(wornItem) { Type = type });
            return true;
        }

        /// <summary>The topmost usable item of a type, or null.</summary>
        public Layer Top(LayerType type, Predicate<Layer> usable)
        {
            return Items.FindLast(layer => layer.Type == type && usable(layer));
        }

        /// <summary>
        /// Whether both look the same. Between types the order in the list has no effect, so only that within each counts.
        /// </summary>
        public bool SameAs(Look other)
        {
            if (Items.Count != other.Items.Count || !_edited.SetEquals(other._edited)) return false;
            // Sorting this way keeps the order within a type.
            return Items.OrderBy(l => l.Type).Zip(other.Items.OrderBy(l => l.Type), (a, b) => a.Type == b.Type && a.Item == b.Item
                && SameAngle(a.Yaw, b.Yaw) && SameAngle(a.Pitch, b.Pitch) && SameAngle(a.Roll, b.Roll)).All(same => same);
        }

        private static bool SameAngle(float a, float b) { return Math.Abs(Placement.WrapDegrees(a - b)) < 0.01f; }
    }
}
