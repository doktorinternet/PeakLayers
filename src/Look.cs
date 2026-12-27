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
            _edited = new HashSet<LayerType>(edited);
            _edited.UnionWith(Items.Select(layer => layer.Type));
        }

        public bool Edits(LayerType type) { return _edited.Contains(type); }

        /// <summary>
        /// First edit of a type: take over what the player already wears. Null means they wear none. Returns false if
        /// nothing changed. That includes a full budget: the worn item would not be drawn, so the type stays vanilla.
        /// </summary>
        public bool Import(LayerType type, string wornItem)
        {
            if (Edits(type) || (wornItem != null && Items.Count >= Layer.Budget)) return false;
            _edited.Add(type);
            if (wornItem != null) Items.Add(new Layer(wornItem) { Type = type });
            return true;
        }

        /// <summary>The topmost usable item of a type, or null.</summary>
        public Layer Top(LayerType type, Predicate<Layer> usable)
        {
            return Items.FindLast(layer => layer.Type == type && usable(layer));
        }
    }
}
