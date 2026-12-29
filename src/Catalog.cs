using System;
using System.Collections.Generic;
using System.Linq;
using Photon.Pun;
using UnityEngine;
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
            public readonly HashSet<Texture> Textures = new HashSet<Texture>();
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

        /// <summary>The types this version can draw. Others can be looked up, but keep their vanilla look.</summary>
        public static readonly LayerType[] Supported = { LayerType.Accessory, LayerType.Eyes, LayerType.Mouth, LayerType.Hat };

        public static bool IsSupported(LayerType type) { return Array.IndexOf(Supported, type) >= 0; }

        /// <summary>Null if the item is unknown here, for example because it comes from a pack that is not installed.</summary>
        public static CustomizationOption Find(Layer layer)
        {
            Index index = IndexOf(layer.Type);
            return index != null && index.ByName.TryGetValue(layer.Item, out CustomizationOption found) ? found : null;
        }

        /// <summary>Whether a texture is an item players can pick, as opposed to one the game shows for a while.</summary>
        public static bool IsItemTexture(LayerType type, Texture texture)
        {
            Index index = IndexOf(type);
            return index != null && texture != null && index.Textures.Contains(texture);
        }

        private static Index IndexOf(LayerType type)
        {
            CustomizationOption[] all = Options(type);
            if (all == null) return null;
            if (!Indexes.TryGetValue(type, out Index index)) Indexes[type] = index = new Index();
            if (all != index.Source)
            {
                // Reading a Unity object's name allocates, and this is called every frame of a drag.
                index.ByName.Clear();
                index.Textures.Clear();
                foreach (CustomizationOption option in all)
                {
                    if (option == null) continue;
                    index.ByName.TryAdd(option.name, option);
                    if (option.texture != null) index.Textures.Add(option.texture);
                }
                index.Source = all;
            }
            return index;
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

        /// <summary>Index of the hat that a player's outfit forces on them, or -1. It need not be one players can pick.</summary>
        public static int OutfitHat(Photon.Realtime.Player player)
        {
            PersistentPlayerData data = GameHandler.GetService<PersistentPlayerDataService>().GetPlayerData(player);
            CustomizationOption outfit = Singleton<Customization>.Instance.fits[CharacterCustomization.GetFitIndex(data)];
            return outfit.overrideHat ? outfit.overrideHatIndex : -1;
        }

        /// <summary>Index of the hat the game itself has a player wearing, if their outfit allows it.</summary>
        public static int VanillaHat(Photon.Realtime.Player player)
        {
            return GameHandler.GetService<PersistentPlayerDataService>().GetPlayerData(player).customizationData.currentHat;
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
            if (index < 0) return null; // No hat, see VanillaLook.
            CustomizationOption[] all = Options(type);
            CustomizationOption worn = all[index < all.Length ? index : 0]; // As the game does for stale indices.
            return worn == null || IsNone(worn) ? null : worn.name;
        }
    }
}
