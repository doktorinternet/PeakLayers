# PeakLayers

A [PEAK](https://store.steampowered.com/app/3527290/PEAK/) mod for wearing several accessories, eyes and mouths at once and
dragging them, and your hat, anywhere around your scout's head, inspired by the character creator in ROUNDS.

**Status: early prototype (0.2.0)**, built against PEAK 3.2.0.

| | |
|---|---|
| Stacking, dragging, rotating and saving accessories | Works with mouse and keyboard |
| The same for eyes, in mirrored pairs | Works with mouse and keyboard |
| The same for mouths, which all move when you talk | Works with mouse and keyboard |
| Moving and turning your hat, one at a time | Works with mouse and keyboard |
| Multiplayer sync | Implemented, not yet tested with several players |
| Controller | Not tested; dragging and rotating need a mouse |
| Body placement, resizing | Not implemented |

## Install

1. Install [BepInExPack PEAK](https://thunderstore.io/c/peak/p/BepInEx/BepInExPack_PEAK/).
2. Put `PeakLayers.dll` in `BepInEx/plugins`.

**Not compatible with MultiCosmetic**, which changes the same accessory. BepInEx will not load PeakLayers while
MultiCosmetic is installed.

## Use

Open the passport and go to the accessory, eyes, mouth or hat tab.

| Action | Result |
|---|---|
| Click an item | Add it, or remove it if you are wearing it |
| Shift+click an item | Add another copy |
| Click the empty item | Remove all accessories |
| Drag on the portrait | Move an item around the head |
| Scroll on the portrait | Rotate the selected item |
| Right-drag on the portrait | Turn the head to reach the sides and back |

The list window selects, reorders, resets and removes items of the open tab. The top of the list is drawn on top. You can
wear up to 32 items in total.

Eyes come in pairs: move or rotate one eye and the other mirrors it. A pair counts as one item. Accessories are drawn over
eyes and eyes over mouths, except the few accessories that the game itself puts under them.

You wear one hat at a time. Clicking another replaces it in the same place, and clicking the one you wear takes it off. Drag to
tilt it and scroll to turn it. An outfit that comes with its own hat shows that one, in its normal position. Ghosts have no
hats, as in the normal game.

Your look is saved in `BepInEx/config/PeakLayers.json`.

## Multiplayer

Everyone who should see your layers needs the mod. Players without it see your top accessory, top pair of eyes, top mouth and hat in
their normal positions, and look normal to you. If you use an item from a cosmetic pack that someone else lacks, they miss only
that item.

Everyone needs 0.2.0 or later. Players on 0.1.0 and 0.2.0 see each other's normal look.

## Build

You need the .NET 10 SDK and PEAK with BepInEx in its game folder. All references come from the game, so no packages
are downloaded.

```powershell
dotnet build PeakLayers.csproj -c Release
```

The result is `bin/Release/netstandard2.1/PeakLayers.dll`. If PEAK is not in `E:\SteamLibrary\steamapps\common\PEAK`,
add `-p:GameDir="<path to PEAK>"`.

## Test

The offline tests cover placement maths, the save file, the network format, and whether every patch still matches the
installed game. Run them after each PEAK update.

```powershell
dotnet run --project tests/Tests.csproj -- bin/Release/netstandard2.1/PeakLayers.dll "<PEAK>/PEAK_Data/Managed" "<PEAK>/BepInEx/core"
```

### In-game checklist

Alone:

1. The accessory you already wore is in the list and looks unchanged.
2. Add three items and drag each one. The item under the cursor is picked and follows it.
3. Turn the head and place something on the back.
4. Overlap two items and reorder them. The order changes without flicker.
5. Restart the game. Everything comes back.
6. The third eye, passing out, dying and reviving, and becoming a skeleton all look right.
7. The eyes you already wore look unchanged after opening the eyes tab. All eyes look the same way, also rotated ones.
8. Add a second pair. Drag and rotate it from either side: the other eye mirrors it, also when they cross over.
9. Change skin colour. Every eye follows.
10. Pass out and die with moved eyes. All of them show it, and reviving restores your own.
11. Overlap eyes with accessories, including the ones worn under the eyes. The order looks right.
12. Add, move, rotate and stack mouths. The one you already wore looks unchanged after opening the mouth tab.
13. Talk with several mouths, alive and as a ghost (which only others can see). All of them move.
14. Take off every mouth. Eyes and accessories still show, and still hide as a skeleton and in first person.
15. Overlap mouths with eyes and accessories. Eyes are always over mouths, also while the head turns.
16. Your ghost and the ending cutscenes show your eyes and mouths. In the final one, scouts scream with the game's own
    mouth, while their eyes and accessories stay.
17. The hat you already wore looks unchanged after opening the hat tab. Drag it, turn it, and pick another: it takes the old
    one's place. Take it off and put one on again.
18. Move the propeller, wizard and jester hats, and a cap whose colour comes from the outfit. All of them move, and the cap
    still changes with the outfit.
19. Wear a bundled-up outfit. Its hood sits normally and cannot be dragged. Your own hat returns with another outfit.
20. In first person a moved hat is not in view, and its shadow on the ground is moved too. Without a hat there is no hat shadow.
21. Your moved hat shows in the ending cutscenes and when you look like a chicken.

With a second player:

22. Changes show up for the other player when you release the mouse.
23. Join in both orders. Nobody loses their accessories.
24. A player without the mod looks normal to you and sees only your top item.
25. Use a cosmetic pack only one of you has. Only that item is skipped.
26. Both wear 32 items. The frame rate stays acceptable.

## License

[MIT](LICENSE)
