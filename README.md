# PeakLayers

Finally we can make biblically accurate scouts!

This [PEAK](https://store.steampowered.com/app/3527290/PEAK/) mod enables wearing several accessories, eyes, mouths and hats at once and
dragging them anywhere around your scout's head. Inspired by the character creator in ROUNDS.

![The passport with the list of worn items on the left, a yellow scout with wolf ears over a fluffy hood in the middle, and favorites on the right](https://raw.githubusercontent.com/doktorinternet/PeakLayers/main/docs/passport.png)

## Features

- **Stack items:** wear up to 32 accessories, pairs of eyes, mouths and hats at once, including several copies of the same one
- **Place them anywhere:** drag and rotate each item all the way around the head
- **Item list:** a page beside the passport, in the game's own style, shows everything you wear and lets you sort it
- **Controller support:** build a whole look with a controller, or with mouse and keyboard
- **Multiplayer:** players with the mod see each other's full look, and everyone else sees a normal scout
- **Living faces:** all your eyes follow your gaze, and all your mouths move when you talk
- **Saved looks:** your look is still there the next time you play
- **Favorites:** save as many complete looks as you like, outfit and all, and change between them with one click
- **Safe after game updates:** if a PEAK update breaks the mod, it switches itself off and the game runs as normal

### Planned

- Resizing items
- Placing items on the body

## Install

With a mod manager such as Gale or r2modman, install PeakLayers from Thunderstore. By hand:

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

The selected item is outlined on the portrait. Copies of an item are numbered in the order you added them.
The controls are explained at the top of the passport.

Eyes come in pairs: move or rotate one eye and the other mirrors it. Dragging beside them
moves the one nearest to the mouse. A pair counts as one item. Accessories are drawn over
eyes and eyes over mouths, except the few accessories that the game itself puts under them.

Drag a hat to tilt it and scroll to turn it. Hats are solid, so their order in the list does not change how they overlap. It only
decides which one players without the mod see: the top one. An outfit that comes with its own hat shows that one in its normal
position, along with the hats you picked. Ghosts have no hats, as in the normal game.

### Favorites

The page to the right of the passport holds your favorites, shown as portraits. There are six to a page, and when the last page is
full, an arrow leads to a new one. A favorite is everything you set in the
passport: all items where you placed them, and the skin, outfit, sash and medal.

| Action | Result |
|---|---|
| Click a free spot | Save your look there |
| Click a favorite | Wear it |
| **Replace**, then click a favorite | Save your look over it |
| **Delete**, then click a favorite | Delete it |
| Click an arrow | Turn the page, also while choosing what to replace or delete |

The one you look like has a white border. Changing your look never changes a favorite, until you save over it. If your look is
not among your favorites, you are warned before another one takes its place. The picture shows the head as it is turned on the
portrait, so you can choose its side.

### With a controller

Move between the passport's buttons and the list with the left stick or the d-pad, as in the normal game. The help at the top of
the passport shows these controls when you use a controller.

| Button | Result |
|---|---|
| A on an item | Add it, or remove it if you are wearing it |
| Y on an item | Add another copy |
| A on an item in the list | Select it |
| A on the buttons below the list | Move the selected item up or down, reset it, or remove it |
| A on a favorite or a free spot | Wear it, or save your look there. "Replace" and "Delete" work as with the mouse |
| Right stick | Move the selected item, also all the way round the head |
| Left and right trigger | Rotate the selected item |
| Left and right shoulder | Turn the head |

Your look is saved in `BepInEx/config/PeakLayers.json`, and each favorite in a file of its own in `BepInEx/config/PeakLayers`.

### After a PEAK update

A short message in the top right of the screen says whether the mod loaded. If an update removed or changed something the mod
needs, it does not load, and the game runs as if it were not installed: you have your normal look, to others as well. Your
layers stay saved for a version of the mod that works again. The details are in `BepInEx/LogOutput.log`.

## Multiplayer

Everyone who should see your layers needs the mod. Players without it see your top accessory, top pair of eyes, top mouth and top hat in
their normal positions, and look normal to you. If you take off all hats they see none, but after taking off all eyes or all
mouths they still see the last one you wore, since the game cannot show a face without them. If you use an item from a cosmetic pack that someone else lacks, they miss only
that item.

### Known untested

Sharing looks has been tried with two players. These parts are built, but nobody has checked them with others in the room yet:

- Whether everyone's full look shows straight away when someone joins
- Whether only the missing item is skipped when someone wears an item you do not have, such as one from a cosmetic pack
- The frame rate when several players wear all 32 items
- How moved eyes look to others when you pass out
- Whether your look comes back for others when you are revived
- Whether your items hide for others when you become a skeleton
- How several hats look to others

### Known problem in the game

After leaving one room and joining another without restarting PEAK, you may be unable to spectate when you die: the camera stays
at your skeleton. This seems to be a bug in the game, not in this mod. Restarting PEAK helps.

## Feedback and source

Report bugs on [GitHub](https://github.com/doktorinternet/PeakLayers/issues), preferably with your `BepInEx/LogOutput.log`. How to
build and test the mod is in [DEVELOPMENT.md](https://github.com/doktorinternet/PeakLayers/blob/main/DEVELOPMENT.md).

## Made with Claude Code

This mod was written using [Claude Code](https://claude.com/claude-code), Anthropic's AI coding tool, and tested in the game by a
human.

## License

[MIT](https://github.com/doktorinternet/PeakLayers/blob/main/LICENSE)
