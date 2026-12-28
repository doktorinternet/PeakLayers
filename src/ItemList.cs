using System.Collections.Generic;

namespace PeakLayers
{
    /// <summary>How worn items are listed: grouped by type, each group and the groups themselves from top to bottom as drawn.</summary>
    public static class ItemList
    {
        private static readonly LayerType[] Groups = { LayerType.Hat, LayerType.Accessory, LayerType.Eyes, LayerType.Mouth };

        /// <summary>Indices into <paramref name="items"/> in the order to list them. Types this version does not know are left out.</summary>
        public static List<int> Rows(IReadOnlyList<Layer> items)
        {
            var rows = new List<int>();
            foreach (LayerType type in Groups)
            {
                for (int i = items.Count - 1; i >= 0; i--)
                {
                    if (items[i].Type == type) rows.Add(i);
                }
            }
            return rows;
        }

        /// <summary>
        /// Index of the item directly above or below one of the same type, or -1. Only those can swap places, because
        /// the order between types is fixed.
        /// </summary>
        public static int Neighbour(IReadOnlyList<Layer> items, int index, bool above)
        {
            int step = above ? 1 : -1;
            for (int i = index + step; i >= 0 && i < items.Count; i += step)
            {
                if (items[i].Type == items[index].Type) return i;
            }
            return -1;
        }

        /// <summary>Moves an item to the place of another of its type. Those in between shift by one. Returns its new index.</summary>
        public static int MoveTo(List<Layer> items, int index, int target)
        {
            if (items[index].Type != items[target].Type) return index;
            while (index != target)
            {
                int next = Neighbour(items, index, target > index);
                (items[index], items[next]) = (items[next], items[index]);
                index = next;
            }
            return index;
        }

        /// <summary>
        /// Tells copies of one item apart: 1 for the one added first, and so on. 0 if there is only one. Follows the item
        /// when it is moved.
        /// </summary>
        public static int Number(IReadOnlyList<Layer> items, int index)
        {
            Layer item = items[index];
            int copies = 0;
            int earlier = 0;
            foreach (Layer other in items)
            {
                if (other.Type != item.Type || other.Item != item.Item) continue;
                copies++;
                if (other.Added < item.Added) earlier++;
            }
            return copies > 1 ? earlier + 1 : 0;
        }

        /// <summary>Removes an item. Returns the index of the one to select next, of the same type, or -1.</summary>
        public static int Remove(List<Layer> items, int index)
        {
            int next = Neighbour(items, index, false);
            if (next < 0) next = Neighbour(items, index, true);
            items.RemoveAt(index);
            return next > index ? next - 1 : next;
        }

        /// <summary>
        /// Splits rows into pages of a given height. Each group has a heading, repeated when it goes on on the next page.
        /// Always gives at least one page.
        /// </summary>
        public static List<List<int>> Pages(IReadOnlyList<Layer> items, List<int> rows, float height, float rowHeight, float headingHeight)
        {
            var pages = new List<List<int>> { new List<int>() };
            float used = 0f;
            for (int i = 0; i < rows.Count; i++)
            {
                List<int> page = pages[pages.Count - 1];
                bool heading = page.Count == 0 || items[rows[i]].Type != items[rows[i - 1]].Type;
                float needed = rowHeight + (heading ? headingHeight : 0f);
                if (page.Count > 0 && used + needed > height)
                {
                    pages.Add(page = new List<int>());
                    used = 0f;
                    needed = rowHeight + headingHeight;
                }
                page.Add(rows[i]);
                used += needed;
            }
            return pages;
        }
    }
}
