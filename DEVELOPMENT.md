# Developing PeakLayers

## Build

You need the .NET 10 SDK and PEAK with BepInEx in its game folder. All references come from the game, so no packages
are downloaded.

```powershell
dotnet build PeakLayers.csproj -c Release
```

The result is `bin/Release/netstandard2.1/PeakLayers.dll`, and the Thunderstore package next to it in `bin/Release`. If PEAK is not in `E:\SteamLibrary\steamapps\common\PEAK`,
add `-p:GameDir="<path to PEAK>"`.

## Release

1. Set the version in `PeakLayers.csproj`, `Plugin.cs` and `manifest.json`, which the offline tests compare, and describe it in
   `CHANGELOG.md`.
2. Build in Release without `FailAt`, and run the tests.
3. Install the package's zip as a local mod in a mod manager and start the game.
4. Merge, then publish a release on GitHub with the tag `v<version>` and the same zip. `.github/workflows/thunderstore.yml` uploads
   that zip to Thunderstore right away, where a version can never be replaced. Pre-releases are not uploaded.

The upload needs the token of a service account of the Thunderstore team, as the repository secret `TCLI_AUTH_TOKEN`. The
community and categories are set in the workflow. If it fails, run it again from GitHub's Actions page, or upload the zip
[by hand](https://thunderstore.io/c/peak/create/).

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
17. The hat you already wore looks unchanged after opening the hat tab. Drag it, turn it, and pick another: both are
    worn. Add a copy with Shift+click. Select, move, turn, reset and remove each on its own, on the portrait and in the list.
18. Wear two each of the propeller, wizard and jester hats, and of a cap whose colour comes from the outfit. All of them move, both
    propellers look right, and both caps change with the outfit.
19. Wear a bundled-up outfit. Its hood sits normally and cannot be dragged, and the hats you picked show with it. Without a saved
    look, opening the passport in that outfit adds no hat. After changing outfit, your hat is in the list.
20. In first person none of several hats is in view, and each has its shadow on the ground. Without a hat there is no hat shadow.
21. Several moved hats show in the ending cutscenes and when you look like a chicken, copies too. They hide as a zombie like one
    does. Take off all hats and restart: you still have none, and the log has no errors.

22. The list page slides in and out with the passport and matches its margins, font, colours and sounds. The help on the
    passport's upper page changes with the tab. List items rise when hovered, and do not move when clicked.
23. Click items of every type in the list and on the portrait, also where they overlap and from the skin and outfit tabs. The
    right one is selected and its tab opens. Clicking an eye under a hat's brim picks the hat.
    Where hats overlap, the one in front is picked.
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

Favorites:

42. Click a free spot: your look appears there as a portrait with a white border. It has the same colours as the large portrait,
    and shows the head also when saved from the outfit tab.
43. Change something, such as an item's place, the order, the skin, the outfit, the sash or the medal. The border goes away.
    Change it back: it returns.
44. Click another favorite without unsaved changes: you wear it at once, without a warning. Portrait, list, buttons of the open
    tab, and your character all show it, including the order of the list. Nothing stays selected, except a single hat on the hat tab.
45. With unsaved changes you are warned first. "Cancel" changes nothing, "Wear it" goes on. Changing tab takes the warning away.
46. Fill a page with six. An arrow to a new page with six free spots appears, and the same happens there. Delete one on the first
    page: the others keep their places. Empty the last page: it goes away once the one before it has a free spot.
    Start replacing or deleting, turn the page and finish it there. Turning the page takes the warning away. Replace one and delete one; neither happens with one click, and a double click on
    the one to delete leaves its spot free.
47. Save and wear looks with several hats, also copies of one, without a hat, without anything on, and with a bundled-up outfit, which brings its own hat.
48. Restart the game. All favorites are there, and so is the look you wore.
49. Break one of the files in `BepInEx/config/PeakLayers`. That spot is free, a `.bad` copy is kept, and the others still work.
50. Do all of this with a controller. After a warning "Cancel" has the focus, and it never jumps to the passport's first item,
    also when an arrow disappears.
51. Try 16:9, 16:10, 4:3 and ultrawide. Neither page covers the passport or leaves the screen.

Loading:

52. "PeakLayers loaded" shows in the top right when you arrive in the airport, and goes away by itself. It is readable, takes no
    clicks and covers none of the game's menus. The log says how long patching took.
53. Build with `-p:FailAt=PATCHING`: the title screen says that the mod did not load, and why. Your look is the normal one, the
    passport works as without the mod, and `PeakLayers.json` has not changed.
54. Build with `-p:FailAt=COSMETICS`: the same, but the message shows in the airport. Go back to a normal build, and your layers
    are back.

With a second player:

55. Changes show up for the other player when you release the mouse, or shortly after letting go of the stick.
56. Join in both orders. Nobody loses their accessories or hats.
57. A player without the mod looks normal to you and sees only your top item of each type, in its normal position. Take off
    your hat: they see none, also when they join later, and nothing breaks for them. Take off all eyes and mouths: they see
    the last ones you wore.
58. Use a cosmetic pack only one of you has. Only that item is skipped.
59. Both wear 32 items. The frame rate stays acceptable.
60. Pass out, die, get revived and become a skeleton while the other player watches. They see it on your items as you do alone.
61. Change to another favorite. The other player sees the whole new look, including skin and outfit. A player without the mod
    sees its top items.

Restart the game on both sides before swapping hosts, or spectating may break (see "Known problem in the game" in the README).
