using System;
using System.Collections.Generic;

namespace PeakLayers
{
    /// <summary>The local player's layers: the single source of truth, never overwritten by network data.</summary>
    internal static class LocalLayers
    {
        private static string _path;

        /// <summary>Raised after a finished change. Sync listens to this, so nothing here depends on it.</summary>
        public static event Action Committed;

        /// <summary>Bottom to top. Null until the player first opens the accessory tab with this mod.</summary>
        public static List<Layer> Items { get; private set; }

        public static void Load(string path)
        {
            _path = path;
            Plugin.Guard("load saved layers", () => Items = LayerFile.Load(path, Plugin.Log.LogWarning));
        }

        /// <summary>First use: adopt whatever the player is already wearing.</summary>
        public static void ImportVanilla(string wornItem)
        {
            Items = new List<Layer>();
            if (wornItem != null) Items.Add(new Layer(wornItem));
            Commit();
        }

        /// <summary>Redraws, saves and tells listeners. Call once per finished change, not every frame of a drag.</summary>
        public static void Commit()
        {
            LayerRig.RebuildFor(null);
            Plugin.Guard("save layers", () => LayerFile.Save(_path, Items));
            Committed?.Invoke();
        }
    }
}
