using System.Collections.Generic;

namespace PeakLayers
{
    /// <summary>Values match the game's Customization.Type. They are saved and sent, so never renumber them.</summary>
    public enum LayerType : byte
    {
        Accessory = 10,
        Eyes = 20,
        Mouth = 30,
        Hat = 50,
    }

    /// <summary>One worn item. Identified by asset name, because indices differ between mod setups.</summary>
    public sealed class Layer
    {
        /// <summary>
        /// Items drawn per player, shared by all types. Applied when adding and when drawing, never when reading,
        /// so a version with a different budget still understands the list and draws as much of it as it allows.
        /// </summary>
        public const int Budget = 32;

        public const int MaxNameLength = 128;

        public LayerType Type = LayerType.Accessory;

        public string Item;

        // Degrees. (0, 0, 0) is exactly where the game would have put it. For a pair this places the eye on the
        // head's right (+X), and the other one mirrors it.
        public float Yaw;
        public float Pitch;
        public float Roll;

        /// <summary>
        /// Higher means added later. Only for telling copies of an item apart in the list, see <see cref="ItemList.Number"/>.
        /// Saved, so the numbers last, but not sent.
        /// </summary>
        public int Added;

        public Layer() { }

        public Layer(string item) { Item = item; }

        /// <summary>Eyes are one item drawn as two cards that mirror each other. A method, so it is not saved.</summary>
        public bool IsPair() { return Type == LayerType.Eyes; }

        public void ResetPlacement() { Yaw = Pitch = Roll = 0f; }

        /// <summary>
        /// Drops unusable entries and normalises angles. Used on everything read from disk or network. Types this
        /// version does not know are kept, so an older version does not erase them from the save file.
        /// </summary>
        public static List<Layer> Sanitize(IEnumerable<Layer> layers)
        {
            var result = new List<Layer>();
            foreach (Layer layer in layers)
            {
                if (layer == null || string.IsNullOrEmpty(layer.Item) || layer.Item.Length > MaxNameLength) continue;
                result.Add(new Layer(layer.Item)
                {
                    Type = layer.Type,
                    Added = layer.Added,
                    Yaw = Placement.WrapDegrees(layer.Yaw),
                    Pitch = Placement.WrapDegrees(layer.Pitch),
                    Roll = Placement.WrapDegrees(layer.Roll),
                });
            }
            return result;
        }
    }
}
