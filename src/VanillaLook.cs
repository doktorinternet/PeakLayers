using System;
using Photon.Pun;

namespace PeakLayers
{
    /// <summary>
    /// What the game itself stores and sends as the local player's worn items: one of each type, in its normal place.
    /// This is all that players without the mod see.
    /// </summary>
    internal static class VanillaLook
    {
        /// <summary>
        /// Not a value the game ever sends, but its drawing code shows no hat for it. The same for any other type would
        /// throw in the games of everyone in the room.
        /// </summary>
        private const int NoHat = -1;

        /// <summary>
        /// Our top item of a type, or the "none" entry. Null if there is neither: eyes and mouths have no such entry,
        /// so after taking off the last one the game keeps that one.
        /// </summary>
        public static CustomizationOption Choice(LayerType type)
        {
            Layer top = LocalLayers.Look.Top(type, layer => Catalog.Find(layer) != null);
            return top != null ? Catalog.Find(top) : Catalog.None(type);
        }

        /// <summary>Stores the choice for one type if the game has something else.</summary>
        public static void Store(LayerType type)
        {
            if (LocalLayers.Look == null || !LocalLayers.Look.Edits(type)) return;
            CustomizationOption choice = Choice(type);
            int index = choice != null ? Array.IndexOf(Catalog.Options(type), choice) : -1;
            var service = GameHandler.GetService<PersistentPlayerDataService>();
            PersistentPlayerData player = service.GetPlayerData(PhotonNetwork.LocalPlayer);
            CharacterCustomizationData data = player.customizationData;
            switch (type)
            {
                case LayerType.Accessory:
                    if (index >= 0 && index != data.currentAccessory) CharacterCustomization.SetCharacterAccessory(index);
                    break;
                case LayerType.Eyes:
                    if (index >= 0 && index != data.currentEyes) CharacterCustomization.SetCharacterEyes(index);
                    break;
                case LayerType.Mouth:
                    if (index >= 0 && index != data.currentMouth) CharacterCustomization.SetCharacterMouth(index);
                    break;
                case LayerType.Hat:
                    if (index >= 0)
                    {
                        if (index != data.currentHat) CharacterCustomization.SetCharacterHat(index);
                    }
                    else if (data.currentHat != NoHat)
                    {
                        // Not SetCharacterHat: that also saves it to Steam, where -1 means "never chosen" and gives a
                        // random hat. This way the last hat is still there if the mod is removed.
                        data.currentHat = NoHat;
                        service.SetPlayerData(PhotonNetwork.LocalPlayer, player);
                    }
                    break;
            }
        }

        public static void StoreAll()
        {
            foreach (LayerType type in Catalog.Supported) Store(type);
        }
    }
}
