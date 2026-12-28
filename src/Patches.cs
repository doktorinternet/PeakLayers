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
                LayerRig.Attach(__instance.overridePhotonPlayer ?? character.photonView.Owner,
                    refs.accessoryRenderer, refs.mouthRenderer, refs.thirdEye, refs.EyeRenderers);
            });
        }
    }

    [HarmonyPatch(typeof(PlayerCustomizationDummy), nameof(PlayerCustomizationDummy.UpdateDummy))]
    internal static class DrawOnDummy
    {
        private static void Postfix(PlayerCustomizationDummy __instance, Photon.Realtime.Player player)
        {
            Plugin.Guard("draw layers on a dummy", () => LayerRig.Attach(player ?? Photon.Pun.PhotonNetwork.LocalPlayer,
                __instance.refs.accessoryRenderer, __instance.refs.mouthRenderer, __instance.refs.thirdEye,
                __instance.refs.EyeRenderers));
        }
    }

    [HarmonyPatch(typeof(PlayerGhost), "CustomizeGhost")]
    internal static class DrawOnGhost
    {
        private static void Postfix(PlayerGhost __instance)
        {
            Plugin.Guard("draw layers on a ghost", () => LayerRig.Attach(__instance.m_owner.photonView.Owner,
                __instance.accessoryRenderer, __instance.mouthRenderer, __instance.thirdEye, __instance.EyeRenderers));
        }
    }

    [HarmonyPatch(typeof(PassportManager), nameof(PassportManager.Awake))]
    internal static class AddEditor
    {
        private static void Postfix(PassportManager __instance)
        {
            __instance.gameObject.AddComponent<PassportEditor>();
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
            int topIndex = -1;
            Plugin.Guard("change layers", () =>
            {
                if (!__instance.GetComponent<PassportEditor>().OnOptionClicked(clicked)) return;
                topIndex = PassportEditor.VanillaIndex(type, out top);
            });
            // Nothing to store instead: the game stores the clicked item, as without the mod. After taking off the
            // last eyes or mouth, that is what players without the mod still see.
            if (top == null) return;
            option = top;
            index = topIndex;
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
        private static void Prefix(Customization.Type type)
        {
            var opened = (LayerType)type;
            if (Catalog.IsSupported(opened)) Plugin.Guard("import worn item", () => PassportEditor.ImportIfNeeded(opened));
        }
    }
}
