using System;
using System.Collections.Generic;
using System.Linq;
using Photon.Pun;
using Zorro.Core;

namespace PeakLayers
{
    /// <summary>Looks up the game's cosmetics by type and name.</summary>
    internal static class Catalog
    {
        private sealed class Index
        {
            public CustomizationOption[] Source;
            public readonly Dictionary<string, CustomizationOption> ByName = new Dictionary<string, CustomizationOption>();
        }

        private static readonly Dictionary<LayerType, Index> Indexes = new Dictionary<LayerType, Index>();

        /// <summary>
        /// Null for unknown types, and until the game's customization data exists. Cosmetic packs replace the array
        /// as they load.
        /// </summary>
        public static CustomizationOption[] Options(LayerType type)
        {
            Customization customization = Singleton<Customization>.Instance;
            if (customization == null) return null;
            // Not the game's own GetList: that returns skins for types it does not know.
            switch (type)
            {
                case LayerType.Accessory: return customization.accessories;
                case LayerType.Eyes: return customization.eyes;
                case LayerType.Mouth: return customization.mouths;
                case LayerType.Hat: return customization.hats;
                default: return null;
            }
        }

        /// <summary>Whether this version can draw a type. Others can be looked up, but keep their vanilla look.</summary>
        public static bool IsSupported(LayerType type) { return type == LayerType.Accessory; }

        /// <summary>Null if the item is unknown here, for example because it comes from a pack that is not installed.</summary>
        public static CustomizationOption Find(Layer layer)
        {
            CustomizationOption[] all = Options(layer.Type);
            if (all == null) return null;
            if (!Indexes.TryGetValue(layer.Type, out Index index)) Indexes[layer.Type] = index = new Index();
            if (all != index.Source)
            {
                // Reading a Unity object's name allocates, and this is called every frame of a drag.
                index.ByName.Clear();
                foreach (CustomizationOption option in all)
                {
                    if (option != null) index.ByName.TryAdd(option.name, option);
                }
                index.Source = all;
            }
            return index.ByName.TryGetValue(layer.Item, out CustomizationOption found) ? found : null;
        }

        /// <summary>
        /// The entry for wearing nothing, or null if the type has none. In the game only accessories have one, and it
        /// is not marked with isBlank, so go by position. Index 0 of the other types is an ordinary item.
        /// </summary>
        public static CustomizationOption None(LayerType type)
        {
            CustomizationOption[] all = Options(type);
            if (all == null) return null;
            return type == LayerType.Accessory ? all[0] : all.FirstOrDefault(option => option != null && option.isBlank);
        }

        public static bool IsNone(CustomizationOption option)
        {
            return option.isBlank || option == None((LayerType)option.type);
        }

        /// <summary>Name of the item the game itself has the local player wearing, or null for none.</summary>
        public static string WornItem(LayerType type)
        {
            PersistentPlayerData data = GameHandler.GetService<PersistentPlayerDataService>().GetPlayerData(PhotonNetwork.LocalPlayer);
            int index;
            switch (type)
            {
                case LayerType.Accessory: index = CharacterCustomization.GetAccessoryIndex(data); break;
                case LayerType.Eyes: index = CharacterCustomization.GetEyesIndex(data); break;
                case LayerType.Mouth: index = CharacterCustomization.GetMouthIndex(data); break;
                case LayerType.Hat: index = data.customizationData.currentHat; break;
                default: throw new ArgumentOutOfRangeException(nameof(type), type, null);
            }
            CustomizationOption[] all = Options(type);
            CustomizationOption worn = all[index < all.Length ? index : 0]; // As the game does for stale indices.
            return worn == null || IsNone(worn) ? null : worn.name;
        }
    }
}
