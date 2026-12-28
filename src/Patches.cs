using HarmonyLib;

namespace PeakLayers
{
    [HarmonyPatch(typeof(CharacterCustomization), "OnPlayerDataChange")]
    internal static class DrawOnCharacter
    {
        // Also covers the ending cutscenes: the game points "refs" at each double and calls this same method.
        private static void Postfix(CharacterCustomization __instance)
        {
            Plugin.Guard("draw layers on a character", () =>
            {
                CustomizationRefs refs = __instance.refs;
                Character character = __instance.GetComponent<Character>();
                // Same exclusions as the game, plus bots, which share their host's player.
                if (refs.PlayerRenderers[0] == null || __instance.ignorePlayerCosmetics
                    || character.isBot || character.data.isScoutmaster) return;
                LayerRig.Attach(__instance.overridePhotonPlayer ?? character.photonView.Owner, refs);
            });
        }
    }

    [HarmonyPatch(typeof(PlayerCustomizationDummy), nameof(PlayerCustomizationDummy.UpdateDummy))]
    internal static class DrawOnDummy
    {
        private static void Postfix(PlayerCustomizationDummy __instance, Photon.Realtime.Player player)
        {
            Plugin.Guard("draw layers on a dummy", () => LayerRig.Attach(player ?? Photon.Pun.PhotonNetwork.LocalPlayer, __instance.refs));
        }
    }

    [HarmonyPatch(typeof(PlayerGhost), "CustomizeGhost")]
    internal static class DrawOnGhost
    {
        private static void Postfix(PlayerGhost __instance)
        {
            Plugin.Guard("draw layers on a ghost", () => LayerRig.Attach(__instance.m_owner.photonView.Owner,
                __instance.accessoryRenderer, __instance.mouthRenderer, __instance.thirdEye, __instance.EyeRenderers, null));
        }
    }

    [HarmonyPatch(typeof(PassportManager), nameof(PassportManager.Awake))]
    internal static class AddEditor
    {
        private static void Postfix(PassportManager __instance)
        {
            Plugin.Guard("add the editor to the passport", () => __instance.gameObject.AddComponent<PassportEditor>());
        }
    }

    [HarmonyPatch(typeof(PassportManager), nameof(PassportManager.SetOption))]
    internal static class ToggleInsteadOfReplace
    {
        // The game then continues with our top item, so players without the mod still see that one.
        private static void Prefix(PassportManager __instance, ref CustomizationOption option, ref int index)
        {
            var type = (LayerType)option.type;
            if (!Catalog.IsSupported(type)) return;
            CustomizationOption clicked = option;
            CustomizationOption top = null;
            Plugin.Guard("change layers", () =>
            {
                if (!__instance.GetComponent<PassportEditor>().OnOptionClicked(clicked)) return;
                top = VanillaLook.Choice(type);
            });
            // Nothing to store instead: the game stores the clicked item, as without the mod. After taking off the
            // last eyes or mouth, that is what players without the mod still see.
            if (top == null) return;
            option = top;
            index = System.Array.IndexOf(Catalog.Options(type), top);
        }

        // Taking off the hat is something the game's own method cannot store.
        private static void Postfix(CustomizationOption option)
        {
            if (option.type == Customization.Type.Hat) Plugin.Guard("store the worn hat", () => VanillaLook.Store(LayerType.Hat));
        }
    }

    /// <summary>
    /// On joining a room the game wears what it saved in Steam, by index. That can differ from our look: the player took
    /// off their hat, cosmetic packs changed, or the game picked something at random because nothing was saved.
    /// </summary>
    [HarmonyPatch(typeof(CharacterCustomization), "TryGetCosmeticsFromSteam")]
    internal static class StoreAfterLoading
    {
        private static void Postfix(CharacterCustomization __instance)
        {
            if (!__instance.ignorePlayerCosmetics) Plugin.Guard("store worn items", VanillaLook.StoreAll);
        }
    }

    [HarmonyPatch(typeof(PassportManager), nameof(PassportManager.SetButtons))]
    internal static class HighlightAfterPaging
    {
        private static void Postfix(PassportManager __instance)
        {
            Plugin.Guard("highlight layers", () => PassportEditor.Highlight(__instance));
        }
    }

    [HarmonyPatch(typeof(PassportManager), "SetActiveButton")]
    internal static class HighlightAfterClick
    {
        private static void Postfix(PassportManager __instance)
        {
            Plugin.Guard("highlight layers", () => PassportEditor.Highlight(__instance));
        }
    }

    [HarmonyPatch(typeof(PassportManager), nameof(PassportManager.OpenTab))]
    internal static class ImportOnFirstUse
    {
        private static void Prefix() { Plugin.Guard("import worn items", PassportEditor.ImportIfNeeded); }
    }
}
