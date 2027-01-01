using System.IO;
using System.Linq;

namespace PeakLayers
{
    /// <summary>The local player's presets, each in a fixed spot and a file of its own.</summary>
    internal sealed class PresetStore
    {
        private readonly string _folder;
        private readonly Preset[] _presets = new Preset[Preset.Max];

        public PresetStore(string folder)
        {
            _folder = folder;
            for (int i = 0; i < _presets.Length; i++)
            {
                int slot = i;
                Plugin.Guard("load a favorite", () => _presets[slot] = PresetFile.Load(PresetFile.PathOf(_folder, slot), Plugin.Log.LogWarning));
            }
        }

        /// <summary>Null for a free spot.</summary>
        public Preset this[int slot] => _presets[slot];

        public int Count => _presets.Count(preset => preset != null);

        /// <summary>Throws if it cannot be written. The spot then keeps what it had.</summary>
        public void Save(int slot, Preset preset)
        {
            PresetFile.Save(PresetFile.PathOf(_folder, slot), preset);
            _presets[slot] = preset;
        }

        public void Delete(int slot)
        {
            File.Delete(PresetFile.PathOf(_folder, slot));
            _presets[slot] = null;
        }

        /// <summary>The preset that the local player looks like now, or -1.</summary>
        public int FindWorn()
        {
            if (LocalLayers.Look == null || Count == 0) return -1;
            var wardrobe = Wardrobe.Worn();
            return System.Array.FindIndex(_presets, preset => preset != null && preset.Matches(LocalLayers.Look, wardrobe, Wardrobe.Exists));
        }
    }
}
