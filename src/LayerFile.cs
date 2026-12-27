using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace PeakLayers
{
    /// <summary>The local player's saved layers.</summary>
    public static class LayerFile
    {
        private sealed class Document
        {
            public int Version = 1;
            public List<Layer> Accessories;
        }

        /// <summary>Returns null if nothing has been saved yet. An unreadable file is kept aside, not overwritten.</summary>
        public static List<Layer> Load(string path, Action<string> warn)
        {
            if (!File.Exists(path)) return null;
            try
            {
                var document = JsonConvert.DeserializeObject<Document>(File.ReadAllText(path));
                if (document?.Accessories != null) return Layer.Sanitize(document.Accessories);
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

        public static void Save(string path, List<Layer> layers)
        {
            string json = JsonConvert.SerializeObject(new Document { Accessories = layers }, Formatting.Indented);
            string temp = path + ".tmp";
            File.WriteAllText(temp, json);
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }
    }
}
