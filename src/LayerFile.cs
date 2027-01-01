using System;
using System.Collections.Generic;

namespace PeakLayers
{
    /// <summary>The local player's saved look.</summary>
    public static class LayerFile
    {
        private sealed class Document
        {
            public int Version = 1;
            public List<LayerType> Edited; // Missing in files from 0.2.0 and older.
            public List<Layer> Accessories; // Holds every type. Named before there were others.
        }

        /// <summary>Returns null if nothing has been saved yet. An unreadable file is kept aside, not overwritten.</summary>
        public static Look Load(string path, Action<string> warn)
        {
            Document document = JsonFile.Read<Document>(path, "Saved layers", d => d.Accessories != null, warn);
            return document == null ? null : new Look(document.Accessories, document.Edited ?? (IEnumerable<LayerType>)Look.AccessoriesOnly);
        }

        public static void Save(string path, Look look)
        {
            JsonFile.Write(path, new Document { Edited = new List<LayerType>(look.Edited), Accessories = look.Items });
        }
    }
}
