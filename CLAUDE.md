# PeakLayers

BepInEx 5 / Harmony mod for PEAK (Unity 6000.3, Mono, Photon PUN). Players stack accessories and drag them around the
head. See README.md for features, status and the in-game checklist.

## Commands

```powershell
dotnet build PeakLayers.csproj -c Release
dotnet run --project tests/Tests.csproj -- bin/Release/netstandard2.1/PeakLayers.dll "<PEAK>/PEAK_Data/Managed" "<PEAK>/BepInEx/core"
```

- Build first: the patch checks inspect the built DLL. Without the three paths those checks are skipped.
- Default game path is `E:\SteamLibrary\steamapps\common\PEAK`; override with `-p:GameDir=...`.
- References come from the game folder. Never commit game, Unity or BepInEx DLLs, or decompiled game code.
- Rendering, input and real networking can only be checked in the game. Say so when they have not been.

## Code map

| File | Role |
|---|---|
| `Plugin.cs` | Entry point; `Guard` wraps everything that runs inside game methods |
| `Patches.cs` | All Harmony patches |
| `LayerRig.cs` | Draws one player's layers on one head |
| `PassportEditor.cs` | Mouse editing, item picking, list window |
| `LayerSync.cs` | Sharing through a Photon player property |
| `LocalLayers.cs`, `LayerFile.cs` | The local player's layers and their save file |
| `Layer.cs`, `Placement.cs`, `LayerCodec.cs` | Data, head maths, network format |

`Layer`, `Placement`, `LayerCodec` and `LayerFile` are compiled into the tests and run without Unity. Keep them free of
Unity calls that are native, including `Quaternion.Euler`, `Quaternion.AngleAxis` and `Debug.Log`.

## Rules that keep sync correct

MultiCosmetic, the older mod in this area, breaks most of these; its players turn bald.

- Redraw when the game's cosmetic data arrives **and** when ours does. Never rely on their order.
- `null` layers mean "no data": leave that player's vanilla look alone. An empty list means "wears nothing".
- Identify items by asset name, never by index. Indices differ between players' mod setups.
- Skip items that cannot be found, but keep them in the saved list.
- `LocalLayers` is the only source of truth for the local player. Ignore our own data echoed by the server.
- Never mutate decoded remote lists or arrays stored in Photon properties.
- Send only our own property key, and only when a change is finished, not on every frame of a drag.
- Treat decoded network data as hostile: `LayerCodec.Decode` must return `null`, never throw.
- When the network format changes, bump `LayerCodec.Version`. Older versions then see the vanilla look.

## Facts about PEAK (3.2.0)

- The head is a sphere, radius about 1.16 in `Face` units. Face cards are curved patches of radius 1.2 whose pivot is
  the head's centre, so placement is only a rotation. Scaling a card down sinks its edges into the head; resizing
  would need a generated mesh.
- Game meshes are not CPU-readable. No mesh colliders or raycasts; use the sphere maths.
- Render queues: under-eye accessories 3007, eyes and mouth 3008, accessories 3009.
- Eyes are two mirrored cards. The third eye is an accessory option that uses an eye card instead of the accessory card.
- `Accessory_None` is index 0. `CustomizationOption.isBlank` exists but is not set on it; use `LayerRig.IsNone`.
- `CharacterCustomization.OnPlayerDataChange` also draws the ending cutscene doubles by temporarily swapping `refs`.
- The mouth renderer is hidden and faded together with the face, so layers mirror it instead of patching each state.
- Vanilla stores one accessory index. We keep it on the top layer so unmodded players see something sensible.

## Why 8 layers

`Layer.MaxLayers` is a chosen limit, not one from the game. Under-eye layers use queues below 3008, and 8 keeps them
at 3000 or above, where Unity's transparent range starts. It also bounds clones per player and data accepted from
others. Raising it means changing `AssignDrawOrder` and agreeing on the limit between players: `Decode` rejects lists
that are longer than its own maximum.
