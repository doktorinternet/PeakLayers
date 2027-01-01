using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PeakLayers
{
    /// <summary>A saved favorite: a whole look, what else the passport sets, and a picture. Never changes once made.</summary>
    public sealed class Preset
    {
        /// <summary>Spots on a page. There is no limit to the number of pages.</summary>
        public const int PerPage = 6;

        private readonly Look _look;

        /// <summary>
        /// Asset names of what the game itself stores, such as the skin and outfit, by what they are. Also the worn
        /// item of each type that the look does not speak for.
        /// </summary>
        public IReadOnlyDictionary<string, string> Wardrobe { get; }

        /// <summary>A PNG, or null if none could be made.</summary>
        public byte[] Picture { get; }

        public Preset(Look look, IEnumerable<KeyValuePair<string, string>> wardrobe, byte[] picture)
        {
            _look = Copy(look);
            Wardrobe = wardrobe.Where(part => !string.IsNullOrEmpty(part.Value)).ToDictionary(part => part.Key, part => part.Value);
            Picture = picture;
        }

        /// <summary>A new copy each time, so editing it leaves the preset alone.</summary>
        public Look Look => Copy(_look);

        /// <summary>
        /// Pages to show for the spots in use. One more as soon as the last is full, so there is always a free spot.
        /// </summary>
        public static int Pages(ICollection<int> used)
        {
            if (used.Count == 0) return 1;
            int last = used.Max() / PerPage;
            return used.Count(slot => slot / PerPage == last) == PerPage ? last + 2 : last + 1;
        }

        private static Look Copy(Look look) { return new Look(look.Items, look.Edited); }

        /// <summary>Whether a player looks like this, so that nothing is lost by changing into something else.</summary>
        /// <param name="known">
        /// Whether a part of the wardrobe exists here. Others cannot be worn, which must not count as a difference.
        /// </param>
        public bool Matches(Look look, IReadOnlyDictionary<string, string> wardrobe, Func<string, string, bool> known)
        {
            return _look.SameAs(look) && Wardrobe.All(part => !known(part.Key, part.Value)
                || (wardrobe.TryGetValue(part.Key, out string worn) && worn == part.Value));
        }
    }

    /// <summary>Each preset has a file of its own, so an unreadable one does not take the others along.</summary>
    public static class PresetFile
    {
        private sealed class Document
        {
            public int Version = 1;
            public Dictionary<string, string> Wardrobe;
            public List<LayerType> Edited;
            public List<Layer> Items;
            public byte[] Picture;
        }

        private const string Prefix = "Preset ";

        public static string PathOf(string folder, int slot) { return Path.Combine(folder, Prefix + (slot + 1) + ".json"); }

        /// <summary>The spots that have a file.</summary>
        public static List<int> Slots(string folder)
        {
            if (!Directory.Exists(folder)) return new List<int>();
            return Directory.GetFiles(folder, Prefix + "*.json").Select(Path.GetFileNameWithoutExtension)
                // Only names we would give: three digits at most, so that a stray file cannot make millions of pages.
                .Where(name => name.Length <= Prefix.Length + 3 && int.TryParse(name.Substring(Prefix.Length), out int number)
                    && number > 0 && name == Prefix + number)
                .Select(name => int.Parse(name.Substring(Prefix.Length)) - 1).OrderBy(slot => slot).ToList();
        }

        /// <summary>Returns null if there is none. An unreadable file is kept aside.</summary>
        public static Preset Load(string path, Action<string> warn)
        {
            Document document = JsonFile.Read<Document>(path, "The contents of " + Path.GetFileName(path),
                d => d.Items != null && d.Edited != null, warn);
            return document == null ? null : new Preset(new Look(document.Items, document.Edited),
                document.Wardrobe ?? new Dictionary<string, string>(), document.Picture);
        }

        public static void Save(string path, Preset preset)
        {
            Look look = preset.Look;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            JsonFile.Write(path, new Document
            {
                Wardrobe = preset.Wardrobe.ToDictionary(part => part.Key, part => part.Value),
                Edited = look.Edited.ToList(),
                Items = look.Items,
                Picture = preset.Picture,
            });
        }
    }
}
