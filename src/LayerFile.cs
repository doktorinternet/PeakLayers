using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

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
            if (!File.Exists(path)) return null;
            try
            {
                var document = JsonConvert.DeserializeObject<Document>(File.ReadAllText(path));
                if (document?.Accessories != null) return new Look(document.Accessories, document.Edited ?? (IEnumerable<LayerType>)Look.AccessoriesOnly);
                warn("Saved layers were empty or malformed.");
            }
            catch (JsonException e)
            {
                warn("Saved layers could not be read: " + e.Message);
            }

            string backup = path + ".bad";
            File.Copy(path, backup, true);
            warn("Kept a copy at " + backup);
            return null;
        }

        public static void Save(string path, Look look)
        {
            var document = new Document { Edited = new List<LayerType>(look.Edited), Accessories = look.Items };
            string json = JsonConvert.SerializeObject(document, Formatting.Indented);
            string temp = path + ".tmp";
            File.WriteAllText(temp, json);
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }
    }
}
