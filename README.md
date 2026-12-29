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
| Multiplayer sync | Works with two players, see [Known untested](#known-untested) |
| Item list in the passport's own style | Works with mouse and keyboard |
| Editing with a controller | Works |
| Stepping aside when a PEAK update breaks the mod | Works, tried with forced failures |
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
| Drag on the portrait | Move the item under the cursor, or else the selected one, around the head |
| Scroll on the portrait | Rotate the selected item in place |
| Right-drag on the portrait | Turn the head to reach the sides and back |

The page left of the passport lists everything you wear, grouped by type, and shows how many of the 32 items you have used.
Click an item there or on the portrait to select it; that also opens its tab. The buttons below the list move the selected item
up or down among items of its type, reset its position, or remove it. You can also drag items in the list to reorder them. The
top of each group is drawn on top.

The selected item moves and rotates the same way wherever the mouse is on the portrait. If it is on the far side of the head,
dragging moves it as if you turned a globe: drag right and it comes into view from the left. The scout holds still while you drag.

The selected item is outlined on the portrait, except the hat. Copies of an item are numbered in the order you added them.
The controls are explained at the top of the passport.

Eyes come in pairs: move or rotate one eye and the other mirrors it. Dragging beside them
moves the one nearest to the mouse. A pair counts as one item. Accessories are drawn over
eyes and eyes over mouths, except the few accessories that the game itself puts under them.

You wear one hat at a time. Clicking another replaces it in the same place, and clicking the one you wear takes it off. Drag to
tilt it and scroll to turn it. An outfit that comes with its own hat shows that one, in its normal position. Ghosts have no
hats, as in the normal game.

### With a controller

Move between the passport's buttons and the list with the left stick or the d-pad, as in the normal game. The help at the top of
the passport shows these controls when you use a controller.

| Button | Result |
|---|---|
| A on an item | Add it, or remove it if you are wearing it |
| Y on an item | Add another copy |
| A on an item in the list | Select it |
| A on the buttons below the list | Move the selected item up or down, reset it, or remove it |
| Right stick | Move the selected item, also all the way round the head |
| Left and right trigger | Rotate the selected item |
| Left and right shoulder | Turn the head |

Your look is saved in `BepInEx/config/PeakLayers.json`.

### After a PEAK update

A short message in the top right of the screen says whether the mod loaded. If an update removed or changed something the mod
needs, it does not load, and the game runs as if it were not installed: you have your normal look, to others as well. Your
layers stay saved for a version of the mod that works again. The details are in `BepInEx/LogOutput.log`.

## Multiplayer

Everyone who should see your layers needs the mod. Players without it see your top accessory, top pair of eyes, top mouth and hat in
their normal positions, and look normal to you. If you take off your hat they see none, but after taking off all eyes or all
mouths they still see the last one you wore, since the game cannot show a face without them. If you use an item from a cosmetic pack that someone else lacks, they miss only
that item.

Everyone needs 0.2.0 or later. Players on 0.1.0 and 0.2.0 see each other's normal look.

### Known untested

Sharing looks has been tried with two players. These parts are built, but nobody has checked them with others in the room yet:

- Whether everyone's full look shows straight away when someone joins
- Whether only the missing item is skipped when someone wears an item you do not have, such as one from a cosmetic pack
- The frame rate when several players wear all 32 items
- How moved eyes look to others when you pass out
- Whether your look comes back for others when you are revived
- Whether your items hide for others when you become a skeleton

### Known problem in the game

After leaving one room and joining another without restarting PEAK, you may be unable to spectate when you die: the camera stays
at your skeleton. This seems to be a bug in the game, not in this mod. Restarting PEAK helps.

## Build

You need the .NET 10 SDK and PEAK with BepInEx in its game folder. All references come from the game, so no packages
are downloaded.

```powershell
dotnet build PeakLayers.csproj -c Release
```

The result is `bin/Release/netstandard2.1/PeakLayers.dll`. If PEAK is not in `E:\SteamLibrary\steamapps\common\PEAK`,
add `-p:GameDir="<path to PEAK>"`.

## Test

The offline tests cover placement maths, the save file, the network format, loading, and whether everything the mod uses
still matches the installed game. Run them after each PEAK update.

```powershell
dotnet run --project tests/Tests.csproj -- bin/Release/netstandard2.1/PeakLayers.dll "<PEAK>/PEAK_Data/Managed" "<PEAK>/BepInEx/core"
```

### In-game checklist

Alone:

1. The accessory, eyes, mouth and hat you already wore are in the list and look unchanged.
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
    Moved eyes and mouths have no diamond-shaped holes, least of all in the middle of the face, and no oval patches beside
    them. The blush stays on the cheeks, also without any eyes, and follows the skin colour.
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
21. Your moved hat shows in the ending cutscenes and when you look like a chicken. Take off the hat and restart: you still have
    none, and the log has no errors.

22. The list page slides in and out with the passport and matches its margins, font, colours and sounds. The help on the
    passport's upper page changes with the tab. List items rise when hovered, and do not move when clicked.
23. Click items of every type in the list and on the portrait, also where they overlap and from the skin and outfit tabs. The
    right one is selected and its tab opens. Clicking an eye under a hat's brim picks the hat.
24. Move items up and down, reset and remove them from the list. Buttons that do nothing are greyed out.
25. Wear 32 items. The list has pages, its arrows work, and it says it is full.
26. Try 16:9, 16:10, 4:3 and ultrawide. The page covers nothing of the passport, and dragging still follows the cursor.
27. Drag list items up and down, also out of their group and out of the list. The order on the head follows, and is kept after
    a restart. A plain click still only selects.
28. Wear three copies of an item. Reorder them: the numbers follow the items, also after a restart. Remove one: the rest close up.
29. Select items that overlap, sit behind the hat or are on the back of the head. The outline stays for as long as the item is
    selected, fits the right item and does not trail behind while dragging. The frame rate stays acceptable.

30. Select an item, then drag from on it, from elsewhere on the head and from beside the head. It moves the same way each time and
    never jumps at the start. Try an accessory drawn off centre such as a moustache, eyes, a mouth and a hat.
31. Scroll with the mouse in the same places, also during a drag. The item turns in place.
32. Select a pair and drag from beside it. The eye nearest to the mouse follows.
33. Turn the head so that the selected item is behind it, and drag. It comes round from the other side and then follows the mouse,
    without a jump. Turn the head during a drag too.
34. Hold an item without moving the mouse. The scout holds still, and goes on from the same pose on release, without a jump.
    It also moves again after closing the passport or changing tab during a drag. Other scouts, and your own, never pause.

With a controller:

35. Go from the passport's items to the list, its page arrows and its buttons, and back to the items and tabs. Everything can
    be reached, and it shows where you are.
36. Build a full look without touching the mouse: add items of every type, select them in the list, move, rotate, reorder, reset
    and remove them, turn the head and add copies with Y. It comes back after a restart.
37. The right stick moves items at a steady speed without moving between buttons. It goes on moving between buttons on the skin,
    outfit and sash tabs. The left stick still works after letting go, and in other menus after closing the passport.
38. Move a pair, a hat and an item on the back of the head. The eye in view follows the stick. The scout holds still meanwhile.
39. Open the passport with the right trigger on the hat tab and keep holding it. The hat does not turn until you let go and press again.
40. Move an item to the top with the Up button, remove the last item, and go through the list's pages. The focus goes to
    the list when a button disappears, not to the passport's first item.
41. Switch between controller and mouse while the passport is open. The help changes, with the right button pictures for your
    controller, and its lines are evenly spaced.

Loading:

42. "PeakLayers loaded" shows in the top right when you arrive in the airport, and goes away by itself. It is readable, takes no
    clicks and covers none of the game's menus. The log says how long patching took.
43. Build with `-p:FailAt=PATCHING`: the title screen says that the mod did not load, and why. Your look is the normal one, the
    passport works as without the mod, and `PeakLayers.json` has not changed.
44. Build with `-p:FailAt=COSMETICS`: the same, but the message shows in the airport. Go back to a normal build, and your layers
    are back.

With a second player:

45. Changes show up for the other player when you release the mouse, or shortly after letting go of the stick.
46. Join in both orders. Nobody loses their accessories.
47. A player without the mod looks normal to you and sees only your top item of each type, in its normal position. Take off
    your hat: they see none, also when they join later, and nothing breaks for them. Take off all eyes and mouths: they see
    the last ones you wore.
48. Use a cosmetic pack only one of you has. Only that item is skipped.
49. Both wear 32 items. The frame rate stays acceptable.
50. Pass out, die, get revived and become a skeleton while the other player watches. They see it on your items as you do alone.

Restart the game on both sides before swapping hosts, or spectating may break (see above).

## License

[MIT](LICENSE)
