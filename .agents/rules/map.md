# Map editing rules
Scope: `Assets/Fbt/Tools/Editor/Map`, `Assets/Fbt/Core/Map`, `Assets/Fbt/View/Map`, `Assets/Art/Maps/Fuyuki`, `Assets/Scenes/Fuyuki.unity`

- Edit Fuyuki through deterministic, repeatable C# builders in `Assets/Fbt/Tools/Editor/Map`
  (`FuyukiStairsBuilder`, `FuyukiGroundBaker`, `FuyukiNavBaker`, `FuyukiNWTerracesBuilder`,
  `FuyukiChurchRedesignBuilder`, `FuyukiSouthRiverBuilder`, `FuyukiSWParkBuilder`) and layer prefabs
  in `Assets/Art/Maps/Fuyuki/Prefabs/Layers`, never one-off manual scene tweaks.
- Never overwrite original submeshes destructively when stripping legacy walls, stairs, water, or
  weeds ( except intentional raw-import fixes in `Assets/Art/Maps/Fuyuki/Meshes/River_meshes.asset`):
  read pristine sources from `Assets/Art/Maps/Fuyuki/Meshes`, write trimmed/procedural meshes into a
  dedicated district `.asset`, and rewire prefabs idempotently.
- Never delete `FuyukiStairsBuilder.OrigReliefCachePath`, `FuyukiGroundBaker.OrigMapBackupPath`, or
  `FuyukiGroundBaker.OrigStyleBackupPath` mid-session after terrain/SDF maps were modified, or
  subsequent bakes will capture carved state as baseline and compound dips/erosion.
- Snap plateau borders and wall centerlines to the 0.32 m terrain grid (`-26.80 + k * 0.32`) and
  1.28 m elevation tiers (`0.00`, `1.28`, `2.56`, `3.84`, `5.12` m) so one vertex column sits at low Y
  and the next at high Y inside the 0.48 m wall thickness — zero diagonal sawtooth seams or lumpy
  unretained grass slopes in urban/canal/graveyard zones.
- Patch missing 0.32 m grid holes in `Assets/Art/Maps/Fuyuki/Prefabs/Layers/Relief.prefab` chunks
  before flattening areas where legacy `walls_*` or `steps_*` sat, so leveling never opens voids.
- Retaining walls must use mitered runs (`MeshGen.AddMiteredWallRun` + coping) sunk 0.35–0.45 m below lower
  ground so bases never float. Recessed staircases need U-shaped retaining cheek walls holding the
  upper plaza flat right up to the steps, plus handrails/balustrades.
- Register walkable stairs in `FuyukiStairsBuilder.Flights` (`MapSurfaceKind.WalkableGround` on steps,
  `MapSurfaceKind.Obstacle` on walls/railings/buoys, `MapSurfaceKind.Ignored` on coping/nosing/kerbs).
  `FuyukiStairsBuilder.TrySampleCarveY` must depress terrain strictly under treads (`0 <= s <= topEnd`)
  and blend to `StairFlightSpec.LowY` (`s < 0`) / `StairFlightSpec.HighY` (`s > topEnd`), never digging ditches past step ends.
- Procedural world-UV geometry (`MeshGen.ProjUV`) must use tileable (`Repeat`) materials (`lit_078`, `lit_079`,
  `lit_103`, `Assets/Art/Maps/Fuyuki/Materials/fuyuki_tomb_granite.mat`), never packed UV prop atlases.
- Butt-join alpha-blended `Fbt/Map/FuyukiRiver` water meshes on exact grid boundaries (e.g. `Z = 17.92`
  on 1.28 m `m_water_*` cells and south-channel max Z of `outskirts_water`) with zero overlap, trim
  legacy weeds/petals/leaves in reshaped basins, and clear underwater `paved` masks (`h < 1.0` m).
- Give each plaza/promenade one unified `FuyukiGroundBaker` style (no clashing tile seams or buildings
  in unpaved grass pits), clear blotchy `dirt`/`pebbles` on architectural stone, and add narrow paved
  quays/alleys/terraces to `protectedAlleys` before `FuyukiGroundBaker.MorphOpen`.
- Execute district `FuyukiStairsBuilder.RebuildAll()`, `FuyukiGroundBaker.Bake()`, and `FuyukiNavBaker.BakeFromActiveScene()` in
  separate sequential editor calls so `AssetDatabase.Refresh()` never collides with PNG/nav writes
  (Windows IO error 1224).
- Before showing the user, render offscreen `RenderTexture` PNGs from a temporary `Camera` (never
  moving `Main Camera`) across overview, eye-level stair/wall closeups, and seam angles, inspect every
  PNG yourself, fix every stray prop/seam/sliver, and pass `MapNavGridTests`, `MapNavigationTests`,
  and `DocsFreshnessTests`.
