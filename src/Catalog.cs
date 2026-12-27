using System.Collections.Generic;
using Zorro.Core;

namespace PeakLayers
{
    /// <summary>Looks up the game's cosmetics by name.</summary>
    internal static class Catalog
    {
        private static readonly Dictionary<string, CustomizationOption> AccessoriesByName = new Dictionary<string, CustomizationOption>();
        private static CustomizationOption[] _indexed;

        /// <summary>Null until the game's customization data exists. Cosmetic packs replace the array as they load.</summary>
        public static CustomizationOption[] Accessories
        {
            get
            {
                Customization customization = Singleton<Customization>.Instance;
                return customization == null ? null : customization.accessories;
            }
        }

        /// <summary>Whether this version can draw a type at all.</summary>
        public static bool IsSupported(LayerType type) { return type == LayerType.Accessory; }

        /// <summary>Null if the item is unknown here, for example because it comes from a pack that is not installed.</summary>
        public static CustomizationOption Find(Layer layer)
        {
            if (!IsSupported(layer.Type)) return null;
            CustomizationOption[] all = Accessories;
            if (all == null) return null;
            if (all != _indexed)
            {
                // Reading a Unity object's name allocates, and this is called every frame of a drag.
                AccessoriesByName.Clear();
                foreach (CustomizationOption option in all)
                {
                    if (option != null) AccessoriesByName.TryAdd(option.name, option);
                }
                _indexed = all;
            }
            return AccessoriesByName.TryGetValue(layer.Item, out CustomizationOption found) ? found : null;
        }

        /// <summary>The "no accessory" entry. The game has an isBlank flag for this but does not set it, so go by position.</summary>
        public static bool IsNone(CustomizationOption option) { return option.isBlank || option == Accessories[0]; }
    }
}
