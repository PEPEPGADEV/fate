# Map editing rules
Scope: `Assets/Fbt/Tools/Editor/Map`, `Assets/Fbt/Core/Map`, `Assets/Fbt/View/Map`, `Assets/Art/Maps/Fuyuki`, `Assets/Scenes/Fuyuki.unity`

- Edit Fuyuki through deterministic, repeatable C# builders in `Assets/Fbt/Tools/Editor/Map` (`FuyukiStairsBuilder`,
  `FuyukiGroundBaker`, `FuyukiNavBaker`, `FuyukiNWTerracesBuilder`, `FuyukiChurchRedesignBuilder`, `FuyukiSouthRiverBuilder`,
  `FuyukiSWParkBuilder`) and layer prefabs in `Assets/Art/Maps/Fuyuki/Prefabs/Layers`, never one-off manual scene tweaks.
- Never overwrite original submeshes destructively (except raw-import fixes in `Assets/Art/Maps/Fuyuki/Meshes/River_meshes.asset`):
  read pristine sources from `Assets/Art/Maps/Fuyuki/Meshes`, write procedural meshes into a district `.asset`, and rewire prefabs.
- Never delete `FuyukiStairsBuilder.OrigReliefCachePath`, `FuyukiGroundBaker.OrigMapBackupPath`, `FuyukiGroundBaker.OrigStyleBackupPath`,
  or `Assets/Art/Maps/Fuyuki/Meshes/FuyukiOrigBindings.asset` mid-session, or subsequent bakes will corrupt baselines.
- Snap plateau borders and wall centerlines to the 0.32 m terrain grid (`-26.80 + k * 0.32`) and 1.28 m elevation tiers
  (`0.00`, `1.28`, `3.84`, `2.56`, `5.12` m) inside the 0.48 m wall thickness — zero diagonal sawtooth seams or unretained slopes.
- Patch missing 0.32 m grid holes in `Assets/Art/Maps/Fuyuki/Prefabs/Layers/Relief.prefab` chunks before flattening areas
  where legacy `walls_*` or `steps_*` sat, so leveling never opens voids.
- Retaining walls use mitered runs (`MeshGen.AddMiteredWallRun` + coping) sunk 0.35–0.45 m below lower ground. Recessed
  staircases need U-shaped retaining cheek walls holding the upper plaza flat up to the steps, plus handrails/balustrades.
- Register walkable stairs in `FuyukiStairsBuilder.Flights` (`MapSurfaceKind.WalkableGround` on steps, `MapSurfaceKind.Obstacle`
  on walls/railings/buoys, `MapSurfaceKind.Ignored` on coping/nosing/kerbs). `FuyukiStairsBuilder.TrySampleCarveY` depresses
  terrain strictly under treads (`0 <= s <= topEnd`) and blends to `StairFlightSpec.LowY` / `StairFlightSpec.HighY`.
- Procedural world-UV geometry (`MeshGen.ProjUV`) must use tileable (`Repeat`) materials (`lit_078`, `lit_079`, `lit_103`,
  `Assets/Art/Maps/Fuyuki/Materials/fuyuki_tomb_granite.mat`), never packed UV prop atlases.
- Butt-join alpha-blended `Fbt/Map/FuyukiRiver` water meshes on exact grid boundaries (e.g. `Z = 17.92` and south-channel max Z
  of `outskirts_water`) with zero overlap, trim legacy weeds/petals/leaves in reshaped basins, and clear underwater `paved` (`h < 1.0` m).
- Give each plaza/promenade one unified `FuyukiGroundBaker` style, clear blotchy `dirt`/`pebbles` on architectural stone, and add
  narrow paved quays/alleys/terraces to `protectedAlleys` before `FuyukiGroundBaker.MorphOpen`.
- Run `FuyukiStairsBuilder.RebuildAll()`, `FuyukiGroundBaker.Bake()`, `FuyukiNavBaker.BakeFromActiveScene()`, and
  `FuyukiMapOptimizer.OptimizeAll()` in separate sequential editor calls so `AssetDatabase.Refresh()` never collides (IO error 1224).
- While optimized, `FuyukiMapOptimizer` disables original `MeshRenderer`s on `FuyukiTreeInstance`s and chunked mega-meshes in favor
  of `*_OptChunks`, and rewires building palettes to `Assets/Art/Maps/Fuyuki/Meshes/FuyukiOptimized_meshes.asset`. Call
  `FuyukiMapOptimizer.RevertAll()` before running/writing a builder that inspects/edits live prefab `MeshFilter`/`MeshRenderer`s
  in `Assets/Art/Maps/Fuyuki/Prefabs/Layers`, then re-run `FuyukiMapOptimizer.OptimizeAll()` + `FuyukiNavBaker.BakeFromActiveScene()`.
  On git rebase/merge conflicts in layer prefabs or `Assets/Scenes/Fuyuki.unity`, take `main`'s prefabs/scene (never hand-merge YAML),
  run `FuyukiMapOptimizer.RevertAll()`, re-run the branch's C# builders, then `FuyukiMapOptimizer.OptimizeAll()` + `FuyukiNavBaker.BakeFromActiveScene()`.
- Custom map shaders (`Assets/Fbt/View/Map/Shaders`): pass pixel SV_POSITION (`i.positionCS`) into HLSL FbtLitPBR in
  `Assets/Fbt/View/Map/Shaders/FbtMapCommon.hlsl`; keep identical CBUFFER UnityPerMaterial across all passes (including `*_TexelSize`)
  for SRP Batcher; support `_FBT_DITHER_FADE` on tall `o_*` occluders (`MapWorld`); night glow uses `_MapNightShare`, and `MapSky`
  only enables `Point Light`s reaching walkable `MapNavGrid.ZoneArena`.
- Render offscreen `RenderTexture` PNGs from a temporary `Camera` (never moving `Main Camera`), inspect every PNG yourself across
  overview, stair/wall closeups, and seam angles, and pass `MapNavGridTests`, `MapNavigationTests`, and `DocsFreshnessTests`.
