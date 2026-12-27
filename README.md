# PeakLayers

A [PEAK](https://store.steampowered.com/app/3527290/PEAK/) mod for wearing several accessories at once and dragging
them anywhere around your scout's head, inspired by the character creator in ROUNDS.

**Status: early prototype (0.2.0)**, built against PEAK 3.2.0.

| | |
|---|---|
| Stacking, dragging, rotating and saving accessories | Works with mouse and keyboard |
| Multiplayer sync | Implemented, not yet tested with several players |
| Controller | Not tested; dragging and rotating need a mouse |
| Eyes, mouths, hats, body placement, resizing | Not implemented |

## Install

1. Install [BepInExPack PEAK](https://thunderstore.io/c/peak/p/BepInEx/BepInExPack_PEAK/).
2. Put `PeakLayers.dll` in `BepInEx/plugins`.

**Not compatible with MultiCosmetic**, which changes the same accessory. BepInEx will not load PeakLayers while
MultiCosmetic is installed.

## Use

Open the passport and go to the accessory tab.

| Action | Result |
|---|---|
| Click an item | Add it, or remove it if you are wearing it |
| Shift+click an item | Add another copy |
| Click the empty item | Remove everything |
| Drag on the portrait | Move an item around the head |
| Scroll on the portrait | Rotate the selected item |
| Right-drag on the portrait | Turn the head to reach the sides and back |

The Accessories window selects, reorders, resets and removes items. The top of the list is drawn on top. You can wear
up to 32 items.

Your look is saved in `BepInEx/config/PeakLayers.json`.

## Multiplayer

Everyone who should see your layers needs the mod. Players without it see your top item in its normal position, and
players without it look normal to you. If you use an item from a cosmetic pack that someone else lacks, they miss only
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

With a second player:

7. Changes show up for the other player when you release the mouse.
8. Join in both orders. Nobody loses their accessories.
9. A player without the mod looks normal to you and sees only your top item.
10. Use a cosmetic pack only one of you has. Only that item is skipped.
11. Both wear 32 items. The frame rate stays acceptable.

## License

[MIT](LICENSE)
