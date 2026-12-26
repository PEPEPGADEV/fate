---
trigger: model_decision
description: Fuyuki map editing rules — deterministic C# district/stairs/ground builders, 0.32 m grid and 1.28 m tier snapping, nav/ground baking, FuyukiMapOptimizer revert/re-optimize order, and map shaders. Apply when editing Fuyuki map geometry, prefabs, shaders, or map builders.
---
# Map editing rules

- Edit Fuyuki through deterministic, repeatable C# builders in `Assets/Fbt/Tools/Editor/Map` (`FuyukiStairsBuilder`,
  `FuyukiGroundBaker`, `FuyukiNavBaker`, `FuyukiNWTerracesBuilder`, `FuyukiChurchRedesignBuilder`,
  `FuyukiSouthRiverBuilder`, `FuyukiSWParkBuilder`, `FuyukiRyuudouBuilder`, `FuyukiCastleRoadBuilder`,
  `FuyukiEmiyaBuilder`, `FuyukiNortheastBuilder`, `FuyukiNorthParkBuilder`, `FuyukiWorldPolishBuilder`) and
  layer prefabs in `Assets/Art/Maps/Fuyuki/Prefabs/Layers`, never one-off manual scene tweaks.
- Never overwrite original submeshes destructively (except raw-import fixes in `Assets/Art/Maps/Fuyuki/Meshes/River_meshes.asset`):
  read pristine sources from `Assets/Art/Maps/Fuyuki/Meshes`, write procedural meshes into a district `.asset`, and rewire prefabs.
- Never delete `FuyukiDistrictUtils.OrigReliefCachePath`, `FuyukiGroundBaker.OrigMapBackupPath`, `FuyukiGroundBaker.OrigStyleBackupPath`,
  or `Assets/Art/Maps/Fuyuki/Meshes/FuyukiOrigBindings.asset` mid-session, or subsequent bakes will corrupt baselines.
- Snap plateau borders and wall centerlines to the 0.32 m terrain grid (`-26.80 + k * 0.32`) and 1.28 m elevation tiers
  (`0.00`, `1.28`, `2.56`, `3.84`, `5.12` m) inside the 0.48 m wall thickness — zero diagonal sawtooth seams or unretained slopes.
- Patch missing 0.32 m grid holes in `Assets/Art/Maps/Fuyuki/Prefabs/Layers/Relief.prefab` chunks before flattening areas
  where legacy `walls_*` or `steps_*` sat, so leveling never opens voids.
- Retaining walls use mitered runs (`FuyukiMeshGen.AddMiteredWallRun` + coping) sunk 0.35–0.45 m below lower ground. Recessed
  staircases need U-shaped retaining cheek walls holding the upper plaza flat up to the steps, plus handrails/balustrades.
- Register walkable stairs in `FuyukiStairsBuilder.Flights` (`MapSurfaceKind.WalkableGround` on steps, `MapSurfaceKind.Obstacle`
  on walls/railings/buoys, `MapSurfaceKind.Ignored` on coping/nosing/kerbs). `FuyukiStairsBuilder.TrySampleCarveY` depresses
  terrain strictly under treads (`0 <= s <= topEnd`) and blends to `StairFlightSpec.LowY` / `StairFlightSpec.HighY`.
- Procedural world-UV geometry (`FuyukiMeshGen.ProjUV`) must use tileable (`Repeat`) materials (`lit_078`, `lit_079`, `lit_103`,
  `Assets/Art/Maps/Fuyuki/Materials/fuyuki_tomb_granite.mat`), never packed UV prop atlases.
- Butt-join alpha-blended `Fbt/Map/FuyukiRiver` water meshes on exact grid boundaries with zero overlap, trim legacy
  weeds/petals/leaves in reshaped basins, and clear underwater `paved` (`h < 1.0` m).
- Give each plaza/promenade one unified `FuyukiGroundBaker` style, clear blotchy `dirt`/`pebbles` on architectural stone, and add
  narrow paved quays/alleys/terraces to `protectedAlleys` before `FuyukiGroundBaker.MorphOpen`.
- Run `FuyukiStairsBuilder.RebuildAll()`, `FuyukiGroundBaker.Bake()`, `FuyukiNavBaker.BakeFromActiveScene()`, and
  `FuyukiMapOptimizer.OptimizeAll()` in separate sequential editor calls so `AssetDatabase.Refresh()` never collides (IO error 1224).
- Call `FuyukiMapOptimizer.RevertAll()` before running/writing a builder that inspects/edits live prefab `MeshFilter`/`MeshRenderer`s
  in `Assets/Art/Maps/Fuyuki/Prefabs/Layers` (and on git rebase conflicts, take `main`'s prefabs/`Assets/Scenes/Fuyuki.unity`, revert,
  re-run builders), then re-run `FuyukiMapOptimizer.OptimizeAll()` + `FuyukiNavBaker.BakeFromActiveScene()`.
- Never call `PrefabUtility.RevertPrefabInstance` on `MapWorld` in `Assets/Scenes/Fuyuki.unity` (`FuyukiMapOptimizer` preserves scene overrides and captures/reapplies `*_OptChunks` edits via `FuyukiOrigBindings.ChunkOverrides`).
- Custom map shaders (`Assets/Fbt/View/Map/Shaders`): pass pixel SV_POSITION into FbtLitPBR in `Assets/Fbt/View/Map/Shaders/FbtMapCommon.hlsl`,
  keep identical CBUFFER UnityPerMaterial across passes for SRP Batcher, support `_FBT_DITHER_FADE` on tall `o_*` occluders (`MapWorld`),
  and let `MapSky` / `FuyukiDistrictUtils.UpdateNightLights` toggle `MapNightLight` point lights reaching
  walkable `MapNavGrid.ZoneArena` (respecting the URP Forward+ `<= 248` live-light budget).
- Render offscreen `RenderTexture` PNGs from a temporary `Camera` (never moving `Main Camera`), inspect closeups/seams,
  and pass `MapNavGridTests`, `MapNavigationTests`, and `DocsFreshnessTests`.
