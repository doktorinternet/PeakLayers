using System.Collections.Generic;
using System.IO;

namespace PeakLayers
{
    /// <summary>The local player's presets, each in a fixed spot and a file of its own.</summary>
    internal sealed class PresetStore
    {
        private readonly string _folder;
        private readonly SortedDictionary<int, Preset> _presets = new SortedDictionary<int, Preset>();

        public PresetStore(string folder)
        {
            _folder = folder;
            foreach (int slot in PresetFile.Slots(folder))
            {
                Plugin.Guard("load a favorite", () =>
                {
                    Preset preset = PresetFile.Load(PresetFile.PathOf(_folder, slot), Plugin.Log.LogWarning);
                    if (preset != null) _presets[slot] = preset;
                });
            }
        }

        /// <summary>Null for a free spot.</summary>
        public Preset this[int slot] => _presets.TryGetValue(slot, out Preset preset) ? preset : null;

        public int Count => _presets.Count;

        public int Pages => Preset.Pages(_presets.Keys);

        /// <summary>Throws if it cannot be written. The spot then keeps what it had.</summary>
        public void Save(int slot, Preset preset)
        {
            PresetFile.Save(PresetFile.PathOf(_folder, slot), preset);
            _presets[slot] = preset;
        }

        public void Delete(int slot)
        {
            File.Delete(PresetFile.PathOf(_folder, slot));
            _presets.Remove(slot);
        }

        /// <summary>The first preset that the local player looks like now, or -1.</summary>
        public int FindWorn()
        {
            if (LocalLayers.Look == null || Count == 0) return -1;
            Dictionary<string, string> wardrobe = Wardrobe.Worn();
            foreach (KeyValuePair<int, Preset> preset in _presets)
            {
                if (preset.Value.Matches(LocalLayers.Look, wardrobe, Wardrobe.Exists)) return preset.Key;
            }
            return -1;
        }
    }
}
