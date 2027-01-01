using System;
using System.IO;
using Newtonsoft.Json;

namespace PeakLayers
{
    /// <summary>Reads and writes our save files.</summary>
    public static class JsonFile
    {
        /// <summary>Returns null if there is no file. An unreadable one is kept aside, not overwritten.</summary>
        /// <param name="what">What the file holds, for the log.</param>
        public static T Read<T>(string path, string what, Predicate<T> valid, Action<string> warn) where T : class
        {
            if (!File.Exists(path)) return null;
            try
            {
                var document = JsonConvert.DeserializeObject<T>(File.ReadAllText(path));
                if (document != null && valid(document)) return document;
                warn(what + " were empty or malformed.");
            }
            catch (Exception e) when (e is JsonException || e is FormatException)
            {
                warn(what + " could not be read: " + e.Message);
            }

            string backup = path + ".bad";
            File.Copy(path, backup, true);
            warn("Kept a copy at " + backup);
            return null;
        }

        /// <summary>Never leaves a half-written file behind.</summary>
        public static void Write(string path, object document)
        {
            string temp = path + ".tmp";
            File.WriteAllText(temp, JsonConvert.SerializeObject(document, Formatting.Indented));
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }
    }
}
