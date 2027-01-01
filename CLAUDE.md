# PeakLayers

BepInEx 5 / Harmony mod for PEAK (Unity 6000.3, Mono, Photon PUN). Players stack accessories and drag them around the
head. See README.md for features and usage, and DEVELOPMENT.md for the in-game checklist and how to release. The README is also
the page on Thunderstore, so it is for players.

## Commands

```powershell
dotnet build PeakLayers.csproj -c Release
dotnet run --project tests/Tests.csproj -- bin/Release/netstandard2.1/PeakLayers.dll "<PEAK>/PEAK_Data/Managed" "<PEAK>/BepInEx/core"
```

- Build first: the patch checks inspect the built DLL. Without the three paths those checks are skipped.
- Default game path is `E:\SteamLibrary\steamapps\common\PEAK`; override with `-p:GameDir=...`.
- References come from the game folder. Never commit game, Unity or BepInEx DLLs, or decompiled game code.
- Rendering, input and real networking can only be checked in the game. Say so when they have not been.

## Tickets

Tickets are GitHub issues; use `gh`. "Ticket 4" means issue #4.

- Milestone `1.0 MVP` holds what the release needs, `Later` what it does not. The label `nice-to-have` marks a ticket that
  is wanted for its milestone but does not block it. Features are labelled `enhancement`.
- A ticket has a short description, its dependencies ("Depends on #1"), open questions under "To decide", and a
  checklist of what must work. Read the tickets it mentions too, and "For later tickets" in the pull requests before it.
- Investigate and settle "To decide" before building. Ask the user when the answer changes what players see or do.
- One branch per ticket, `feature/<short-name>`, from an up-to-date `main`. One pull request, titled like the ticket, with
  "Closes #N" in its description.
- The pull request says what was tested offline, what was tried in the game, and what was not confirmed. Anything found
  that belongs to another ticket goes under "For later tickets" there.
- Do not test with several players per ticket. The release (#9) comes last.
- Keep the README's features and usage, the checklist in `DEVELOPMENT.md`, and the facts in this file, up to date in the same pull request.
- When a ticket is dropped or merged into another, close it as not planned with a comment that says why.

## Releases

**Publishing a GitHub release puts its zip on Thunderstore within about a minute, for all players. A version there can never be
replaced.** `.github/workflows/thunderstore.yml` does this. The steps are under "Release" in `DEVELOPMENT.md`.

- Publish only when the user has asked for the release and said that this very zip works in the game. Do not rebuild it after that.
- Attach `PeakLayers-<version>.zip` in the same `gh release create` command, with the tag `v<version>`. The workflow starts at once
  and fails without the zip. Pre-releases are not uploaded.
- Do not upload by hand as well. If the workflow fails, find out why and run it again.
- Afterwards, check that the run passed and that Thunderstore shows the new version.
- Describe changes that players notice under "Unreleased" in `CHANGELOG.md`, in the pull request that makes them.
- Thunderstore shows the README from the zip, but its screenshot from `main`. Renaming or removing that file breaks the page of
  the released version.

## Code map

| File | Role |
|---|---|
| `Plugin.cs` | Entry point; `Guard` for things that may fail without stopping the rest |
| `Startup.cs`, `Loading.cs` | Checks the game while loading, and stops the whole mod if something does not fit; `Run` wraps every patch |
| `GameReferences.cs` | Compares what our DLL uses with the game's files |
| `Notice.cs` | The message in the top right |
| `Patches.cs` | All Harmony patches |
| `LayerRig.cs` | Draws one player's layers on one head |
| `HatRig.cs` | Shows and places the hats of one head, for `LayerRig` |
| `Catalog.cs` | Finds the game's cosmetics by type and name; the "none" entries; which types are supported |
| `PassportEditor.cs` | Mouse editing, selecting, what the list's buttons do |
| `EditorPad.cs` | Reads the controller for the editor, and keeps the right stick from moving between buttons meanwhile |
| `PortraitScan.cs`, `Outline.cs` | Picking items on the portrait, outlining the selected one and finding its middle, by comparing renders |
| `PassportPage.cs` | The list page and help text |
| `PassportKit.cs` | Builds pages, buttons and text by cloning the passport's own UI; `PassportLayout` makes room for the pages |
| `PresetPage.cs`, `PresetChoice.cs` | The page with favorites, and what a press there does |
| `Preset.cs`, `PresetStore.cs` | One favorite and its file, and how many pages they take; all of them |
| `Wardrobe.cs` | Skin, outfit, sash and medal, which the game stores itself, by name |
| `ItemList.cs` | Order, grouping, paging and copy numbers of the list |
| `Sync/LayerSync.cs` | Sharing through a Photon player property |
| `LocalLayers.cs`, `LayerFile.cs`, `JsonFile.cs` | The local player's layers and their save file |
| `VanillaLook.cs` | The one item of each type that the game itself stores and sends, for players without the mod |
| `Look.cs` | One player's items, and which types they have edited |
| `Layer.cs`, `Placement.cs`, `Sync/LayerCodec.cs` | One item, head maths, network format |

`Layer`, `Look`, `ItemList`, `Outline`, `Placement`, `LayerCodec`, `LayerFile`, `JsonFile`, `Preset`, `PresetChoice`, `Loading` and `GameReferences` are compiled into the tests and run without Unity. Keep them free of
Unity calls that are native, including `Quaternion.Euler`, `Quaternion.AngleAxis` and `Debug.Log`.

## Keep sync separate

Sync has been tried with two players (#8). What is still unchecked is under "Known untested" in the README; take points off that list
once they are confirmed. Problems found there must be fixable in `src/Sync/` alone.

- The rest of the mod uses only `LayerSync.Start` (in `Startup`) and `LayerSync.RemoteLook` (in `LayerRig`).
- Sync uses only `LocalLayers.Look`, `LocalLayers.Committed`, `LayerRig.RebuildFor`, `Look`, `Layer` and `Plugin`.
- The local player's look, editing and saving must work without sync. Never route them through it.
- New item types and fields go through `Layer`; only `LayerCodec` knows how they are sent.

## Rules that keep sync correct

MultiCosmetic, the older mod in this area, breaks most of these; its players turn bald.

- Redraw when the game's cosmetic data arrives **and** when ours does. Never rely on their order.
- A `null` look means "no data": leave that player's vanilla look alone. The same goes for each type where
  `Look.Edits` is false. An edited type with no items means "wears none of this type".
- Data from 0.2.0 does not list edited types. It speaks for accessories only (`Look.AccessoriesOnly`).
- Identify items by asset name, never by index. Indices differ between players' mod setups.
- Skip items that cannot be found, but keep them in the saved list.
- `LocalLayers` is the only source of truth for the local player. Ignore our own data echoed by the server.
- Never mutate decoded remote lists or arrays stored in Photon properties.
- Send only our own property key, and only when a change is finished, not on every frame of a drag.
- Treat decoded network data as hostile: `LayerCodec.Decode` must return `null`, never throw.
- Bump `LayerCodec.Version` only for incompatible changes (see below). Older versions then see the vanilla look.

## Loading

- The first error while loading stops the whole mod, so the game is never worse off than without it. After loading, errors are only
  caught and logged.
- Loading ends at the first head that is drawn, in the airport: the cosmetics (`Customization`) and the passport exist only from
  there on. Nothing may be drawn, changed or sent before that, so that stopping only has to take off the patches.
- Every patch does its work inside `Startup.Run`, with nothing outside it that could throw.
- `GameReferences` finds what we use by itself, including patch targets and `AccessTools.FieldRefAccess` with a literal name.
  Anything else reached by name needs its own check. New shader properties go in the lists in `LayerRig`.
- The face shader (`GD/Face Cards`) does not list `_VertexGhost` and `_Desaturate`, so never require those.
- `-p:FailAt=PATCHING` and `-p:FailAt=COSMETICS` build a mod that fails to load, for trying it in the game. Never release one.
- When a new PEAK version has been tested, update `Startup.TestedVersion`. `Application.version` is `3.2.0--logFile` in 3.2.0,
  so only the part before the dash counts.

## Facts about PEAK (3.2.0)

- The head is a sphere, radius about 1.16 in `Face` units. Face cards are curved patches of radius 1.2 whose pivot is
  the head's centre, so placement is only a rotation. Scaling a card down sinks its edges into the head; resizing
  would need a generated mesh.
- The head's mesh is coarse. Its corners in front reach 1.191 from the cards' pivot, while the flat facets of eye and mouth cards
  dip to 1.180. Moved ones would show diamond-shaped holes, so they are drawn 1% larger (`Placement.CardLift`). Accessory cards
  sit further out and do not need it.
- Face cards do not write depth among each other; their render queue alone decides which is on top.
- Game meshes are not CPU-readable. No mesh colliders or raycasts; use the sphere maths.
- URP's GPU resident drawer is on. It notices changes to a `MeshRenderer` (hidden, moved, new material) once per frame, after
  everything has rendered. To change one between two renders in a frame, first set its `allowGPUDrivenRendering` to false.
- Render queues: under-eye accessories 3007, eyes and mouth 3008, accessories 3009. Our mouths go below 3008 and our eyes
  start at 3008, so the two never tie.
- Eyes are two cards with mirrored meshes, turned 20 degrees left and right. The third eye is an accessory option that
  uses an eye card instead of the accessory card. `EyeRenderers` also contains it on characters, but not on ghosts.
- Passed out, dead and zombie eyes are textures that no selectable item uses. Our eyes copy the vanilla eye's texture
  while it is not an item's (`Catalog.IsItemTexture`), so those states need no patches.
- `Accessory_None` is index 0. `CustomizationOption.isBlank` exists but is not set on it; use `Catalog.IsNone`.
- Eyes, mouths and hats have no "none" entry. Their index 0 is an ordinary item (`Eye_Basic`, `Mouth_Smile`, `Hat_0_Cap`).
- `CharacterCustomization.OnPlayerDataChange` also draws the ending cutscene doubles by temporarily swapping `refs`.
- The mouth renderer is hidden and faded together with the face, so layers mirror it instead of patching each state. Hide
  it only with `forceRenderingOff`, which the game never uses. Its `enabled` speaks for the whole face, but its object's
  active state does not: the final cutscene switches the object off and shows a screaming mouth (`Face/animated`).
- Talking is `_UseTalkSprites` and `_TalkSprite` on the mouth's material, set by `AnimatedMouth` in `Update` on characters,
  ghosts and cutscene doubles alike. It replaces the worn mouth's texture, whichever that is.
- Vanilla stores one index per type. `VanillaLook` keeps it on our top item of that type, which is what unmodded players see.
- The game clamps those indices from above only. A hat of -1 draws no hat, also in unmodded games, and is what we send when the hat
  is off. For any other type -1 throws in everyone's game. Without eyes or mouths the last worn one stays stored.
- The indices are also saved as Steam stats, where -1 means "never chosen" and gives a random item. Never save -1 there. The game loads
  them on every join (`TryGetCosmeticsFromSteam`), so `VanillaLook.StoreAll` runs right after that.
- The game's list of players in the room (`CachedPlayerList`, a struct that registers a boxed copy of itself for callbacks) refreshes
  only when their number changes. After joining another room with as many players it can be stale, and `PlayerHandler` then
  drops characters: dead players have nobody to spectate. Read from the code and seen once after swapping hosts, not reproduced
  without the mod. Restart the game between such tests, and do not rely on `PlayerHandler.GetAllPlayerCharacters`.

## Dragging and rotating

- Items are held by their own middle, never by the point under the mouse, so the mouse's place makes no difference. `_hold` is
  the way from the mouse to that middle on the portrait.
- The middle is what the item shows, not the middle of its card. Textures are not CPU-readable, so `CenterOf` measures it
  once per item from a render with the card turned to the camera.
- The portrait's scout is moved by one `Animator` (`dummy.anim`). Its speed is 0 during a drag and only then, not while scrolling.
- Hats are held halfway between their top and the camera (`Placement.HatHold`).
- An item on the far side moves with `Placement.TurnGlobe` until it is well in view. The viewer's right is the head's -X.

## Controller

- While the passport is open the game uses A and X (confirm), B (close), Start (close), the left stick and the d-pad. The right
  stick also moves between buttons in all menus, so `EditorPad` switches `EventSystem.sendNavigationEvents` off while it moves an
  item. That has to happen in `InputSystem.onAfterUpdate`, before the event system runs, and must always be undone.
- Both shoulders together are push-to-talk. The right trigger opens the passport, so nothing is read until all are released.
- All passport buttons use automatic navigation, and so do our clones. Give new buttons a `Button` within reach and they work.
- Disabling or hiding the button that has the focus makes the game jump to the passport's first item. Wrap such changes in
  `PassportPage.KeepFocus`.
- `InputHandler.GetCurrentUsedInputScheme` tells whether a controller is in use. Its button pictures are sprite tags
  (`InputSpriteData`), with the same numbers for every kind of controller.
- The stick always moves items like on a globe (`Placement.Steer`), not towards a point like the mouse does.

## Eyes

- A pair is one `Layer` and one item of the budget, drawn as two cards. It stores the right eye (+X); the left one is
  `Placement.MirroredRotation`. The editor mirrors the cursor when the left one is held. A drag that starts on neither holds
  the one that looks nearest to the mouse.
- The eye card also draws the blush of the cheek below it (`_BlushTex`, an oval in a darker skin colour; the third eye has none). Our
  eyes have it taken off, and `LayerRig.DrawCheeks` shows it in its vanilla place instead, under all items.
- The game moves pupils with `_EyePosition` in the card's own space (+x right, +y down). `Placement.Gaze` turns it back on
  rotated cards, so every eye looks the same way.
- With a full budget the eyes are not imported and stay vanilla, since hiding them would leave the player without any.

## Hats

- Hats are models on every head, switched on by index (`CustomizationRefs.playerHats`). We move those objects where we can, so
  the game keeps colouring them, hiding them in first person and so on. Ghosts have none.
- They fit around the head's centre, so placement is a rotation about it, as for cards. Move the direct child of
  `hatTransform`: the propeller hat is a skinned mesh whose own transform does nothing. Never move `hatTransform` itself; the
  game animates its height for the chicken look.
- Drag them with `Placement.Tilt`, not `MoveTo`, which keeps items upright and would spin a hat held near the top of the head.
- An outfit can force a hat (`overrideHat`, only the two bundled-up ones). Those hoods are in `playerHats` but not in
  `Customization.hats`. They keep their vanilla place, and the player's own hats show along with them.
- The game has one of each hat, so only further copies of the same one are clones. Clones sit next to the original and share its
  material instances, so outfit colours, fading and `_VertexGhost` reach them by themselves. `HatRig.Mirror` passes on the rest.
- While an outfit forces a hat, the vanilla hat is not imported: it would suddenly show under the hood. It is imported when a tab is
  opened in another outfit.
- `hatShadowMeshFilter` is a separate object that the game places only when cosmetic data arrives, so `HatRig` moves it too. Hats
  after the first get clones of it.
- Hats write depth, so their order in the list only decides which one unmodded players and older versions see (the top one).
  Picking therefore looks for the hat whose absence changes the portrait, not for the top one.

## Favorites

- They are called presets in the code. A `Preset` never changes; `Preset.Look` gives a new copy each time, so edits cannot reach it.
- The look counts as unsaved when it matches no preset (`Preset.Matches`). New fields of `Layer` that change how an item looks must be
  compared in `Look.SameAs`, and added to `Layer.Sanitize`. Parts of the wardrobe that are not installed here do not count.
- There are six to a page (`Preset.PerPage`) and any number of pages. Each keeps its spot, which is the number in its file name, so
  deleting one moves no other. A new page comes as soon as the last one is full (`Preset.Pages`).
- All files are read with the passport, but only the pictures of the open page are made into textures.
- Nothing in them assumes a single hat or any number of items.
- `Wardrobe` also holds the worn item of a type that the look does not edit, which happens with a full
  budget, and for the hat while an outfit forces one.
- Anything that loses something takes two presses on different buttons. Keep it that way (`PresetChoice`).
- The picture is a PNG of the portrait's camera, moved to where `PassportManager.CameraIn` has it. The head is not turned back first: its
  other renderers would only follow in the next frame (GPU resident drawer). The raw pixels are kept, as the game's
  portrait texture is not marked sRGB.

## Passport UI

- The canvas is always 720 units high and as wide as the screen's shape allows. `Canvas/Panel` holds the whole passport; its open
  and close animation moves only `m_AnchoredPosition.y`, so children slide along and x is ours to change.
- The passport page is full. Free are the space beside it (285 units each side at 16:9, for our list and the favorites) and the lowest 95 units of
  the upper page (`BG (1)`, for the help). In vanilla too, the rest of that page is always beyond the top of the screen.
- Never use bold with the game's default font: it becomes almost unreadable. This goes for any mod for this game. Let words
  stand out by another colour instead, such as the blue of the passport's labels.
- Paper has a dotted area 10 units inside its edge, and contents keep another 10 or more from that.
- Item buttons are animated by an `Animator` that keeps setting the size, position and colour of `Box` (about 60 by 60), but not its
  scale or anchors. Shape clones with those. It also bounces on every click, which looks bad on wide
  rows, so those have it switched off and use `RowInput`. The hover and click sounds are child objects that the animations switch on.
- Clone in `Awake`, before any animation has run, and remove `PassportButton` and the old `onClick` from clones.
- The list shows all types on every tab, so opening the passport imports every type, and selecting an item opens its tab.
- `Layer.Added` only numbers copies in the list. It is saved but never sent, and never identifies an item. Add items with
  `Look.Add`, which sets it.
- If the layout changes, `PassportPage` and `PresetPage` throw and are logged and removed; the passport and dragging keep working.

## Budget and format

- `Layer.Budget` (32) is shared by all item types. It is a performance choice, not a limit from the game: every item is
  an extra renderer on every copy of the player's head, for everyone in the room.
- Apply it when adding and when drawing, never when reading. A version with a smaller budget must draw what it can of a
  longer list instead of rejecting it.
- Types that a version cannot draw (`Catalog.IsSupported`) are ignored when drawing and kept in the save file.
- Each item in the network format has a size prefix. Add new fields at the end of an item, with a default for older
  senders; that needs no version bump. Decode them only if bytes remain.
- Mouths and under-eye items take queues just below 3008. Past 8 of them that dips under 3000, still within Unity's transparent
  range (above 2500); cards sit against the opaque head, so this should not be visible.
