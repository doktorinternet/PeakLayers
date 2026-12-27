using System;
using System.Collections.Generic;

namespace PeakLayers
{
    /// <summary>One worn accessory. Identified by asset name, because indices differ between mod setups.</summary>
    public sealed class Layer
    {
        public const int MaxLayers = 8;
        public const int MaxNameLength = 128;

        public string Item;

        // Degrees. (0, 0, 0) is exactly where the game would have put it.
        public float Yaw;
        public float Pitch;
        public float Roll;

        public Layer() { }

        public Layer(string item) { Item = item; }

        public void ResetPlacement() { Yaw = Pitch = Roll = 0f; }

        /// <summary>Drops unusable entries and normalises angles. Used on everything read from disk or network.</summary>
        public static List<Layer> Sanitize(IEnumerable<Layer> layers)
        {
            var result = new List<Layer>();
            foreach (Layer layer in layers)
            {
                if (result.Count == MaxLayers) break;
                if (layer == null || string.IsNullOrEmpty(layer.Item) || layer.Item.Length > MaxNameLength) continue;
                result.Add(new Layer(layer.Item)
                {
                    Yaw = Placement.WrapDegrees(layer.Yaw),
                    Pitch = Placement.WrapDegrees(layer.Pitch),
                    Roll = Placement.WrapDegrees(layer.Roll),
                });
            }
            return result;
        }
    }
}
