# Tall Retaining Walls

A mod for Captain of Industry that adds retaining walls holding 10, 15 and 20 units of height, in all five vanilla shapes. Vanilla walls are unchanged.

## Build

1. Set `COI_ROOT` to the game's install folder.
2. Run `dotnet build -c Release` in `src`.
3. Copy `TallRetainingWalls.dll`, `manifest.json`, `LICENSE.txt` and `thumbnail.png` to `%APPDATA%\Captain of Industry\Mods\TallRetainingWalls`.

## How it works

- `WallSpec.cs`: shapes, heights and costs.
- `TallRetainingWallsMod.cs`: registers the walls and adds them to the vanilla research node.
- `WallAssets.cs`: builds models and icons from the installed game's own walls at startup, so no game files are shipped.
- `ShaftExtender.cs`: lengthens the wall mesh without stretching its texture. Has no Unity dependency.
- `OldSaveSupport.cs`: converts wall IDs from 1.0.0 saves while they load.

## Removing the mod

Demolish all tall walls, save, then disable the mod. A save that still has tall walls does not load without it.

## License

CoI-Open 1.0, see `LICENSE.txt`. Portions © MaFi Games – used under the Captain of Industry Modding Policy.
