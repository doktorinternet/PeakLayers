using System;
using System.Collections.Generic;

namespace PeakLayers
{
    /// <summary>The local player's look: the single source of truth, never overwritten by network data.</summary>
    internal static class LocalLayers
    {
        private static string _path;

        /// <summary>Raised after a finished change. Sync listens to this, so nothing here depends on it.</summary>
        public static event Action Committed;

        /// <summary>Null until the player first edits something with this mod.</summary>
        public static Look Look { get; private set; }

        public static void Load(string path)
        {
            _path = path;
            Plugin.Guard("load saved layers", () => Look = LayerFile.Load(path, Plugin.Log.LogWarning));
        }

        /// <summary>
        /// First use of each type: adopt whatever the player is already wearing. <paramref name="wornItem"/> gives null
        /// for none.
        /// </summary>
        public static void ImportVanilla(IEnumerable<LayerType> types, Func<LayerType, string> wornItem)
        {
            if (Look == null) Look = new Look();
            bool changed = false;
            foreach (LayerType type in types)
            {
                if (!Look.Edits(type)) changed |= Look.Import(type, wornItem(type));
            }
            if (changed) Commit();
        }

        /// <summary>Wears another look. It must not be shared with anything else, since it gets edited.</summary>
        public static void Replace(Look look)
        {
            Look = look;
            Commit();
        }

        /// <summary>Redraws, saves and tells listeners. Call once per finished change, not every frame of a drag.</summary>
        public static void Commit()
        {
            LayerRig.RebuildFor(null);
            Plugin.Guard("save layers", () => LayerFile.Save(_path, Look));
            Committed?.Invoke();
        }
    }
}
