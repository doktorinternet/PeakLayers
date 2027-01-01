using System;
using System.Collections.Generic;
using System.Linq;
using Photon.Pun;
using Zorro.Core;

namespace PeakLayers
{
    /// <summary>
    /// What the local player wears according to the game itself, by asset name: skin, outfit, sash and medal, which we
    /// leave to the game, and the item of each type that our look does not speak for.
    /// </summary>
    internal static class Wardrobe
    {
        private sealed class Part
        {
            public string Name; // Saved in presets, so never rename one.
            public LayerType? Type; // Only part of the wardrobe while this type has its vanilla look.
            public Func<Customization, CustomizationOption[]> Options;
            public Func<PersistentPlayerData, int> Worn;
            public Action<int> Wear;
        }

        private static readonly Part[] Parts =
        {
            new Part { Name = "Skin", Options = c => c.skins, Worn = CharacterCustomization.GetSkinIndex, Wear = CharacterCustomization.SetCharacterSkinColor },
            new Part { Name = "Fit", Options = c => c.fits, Worn = CharacterCustomization.GetFitIndex, Wear = CharacterCustomization.SetCharacterOutfit },
            new Part { Name = "Sash", Options = c => c.sashes, Worn = CharacterCustomization.GetSashIndex, Wear = CharacterCustomization.SetCharacterSash },
            new Part { Name = "Medal", Options = c => c.medals, Worn = CharacterCustomization.GetMedalIndex, Wear = CharacterCustomization.SetCharacterMedal },
            new Part { Name = "Accessory", Type = LayerType.Accessory, Options = c => c.accessories, Worn = CharacterCustomization.GetAccessoryIndex, Wear = CharacterCustomization.SetCharacterAccessory },
            new Part { Name = "Eyes", Type = LayerType.Eyes, Options = c => c.eyes, Worn = CharacterCustomization.GetEyesIndex, Wear = CharacterCustomization.SetCharacterEyes },
            new Part { Name = "Mouth", Type = LayerType.Mouth, Options = c => c.mouths, Worn = CharacterCustomization.GetMouthIndex, Wear = CharacterCustomization.SetCharacterMouth },
            new Part { Name = "Hat", Type = LayerType.Hat, Options = c => c.hats, Worn = data => data.customizationData.currentHat, Wear = CharacterCustomization.SetCharacterHat },
        };

        private static PersistentPlayerData Data => GameHandler.GetService<PersistentPlayerDataService>().GetPlayerData(PhotonNetwork.LocalPlayer);

        /// <summary>Whether the medal is on, which is how the game itself tells.</summary>
        public static bool HasMedal => CharacterCustomization.GetMedalIndex(Data) == 1;

        public static Dictionary<string, string> Worn()
        {
            var worn = new Dictionary<string, string>();
            PersistentPlayerData data = Data;
            foreach (Part part in Parts)
            {
                if (part.Type != null && LocalLayers.Look != null && LocalLayers.Look.Edits(part.Type.Value)) continue;
                CustomizationOption[] options = part.Options(Singleton<Customization>.Instance);
                int index = part.Worn(data);
                if (index >= 0 && index < options.Length && options[index] != null) worn[part.Name] = options[index].name;
            }
            return worn;
        }

        /// <summary>Parts that are not installed here stay as they are.</summary>
        public static void Wear(IReadOnlyDictionary<string, string> wardrobe)
        {
            foreach (Part part in Parts)
            {
                if (!wardrobe.TryGetValue(part.Name, out string name)) continue;
                int index = IndexOf(part, name);
                if (index >= 0 && index != part.Worn(Data)) part.Wear(index); // Each change is sent to everyone.
            }
        }

        public static bool Exists(string part, string name)
        {
            Part found = Parts.FirstOrDefault(p => p.Name == part);
            return found != null && IndexOf(found, name) >= 0;
        }

        private static int IndexOf(Part part, string name)
        {
            return Array.FindIndex(part.Options(Singleton<Customization>.Instance), option => option != null && option.name == name);
        }
    }
}
