using System;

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

        /// <summary>First use of a type: adopt whatever the player is already wearing. Null means none.</summary>
        public static void ImportVanilla(LayerType type, string wornItem)
        {
            if (Look == null) Look = new Look();
            Look.Import(type, wornItem);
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
