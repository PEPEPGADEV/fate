# Status

Snapshot of the project; history is in git. Last update: 2026-11-28.

## Where we are

Step 6: Ikki and Zenitsu full kits, Fuyuki (`Assets/Scenes/Fuyuki.unity`, `FuyukiNavBaker`, `MapNavGrid`),
all 4 Masters & Seals (`Loadouts`), Rounds & Economy (`RoundState`, Grail, Relics), 9 Base Shop items,
and Kiritsugu's Black Market (`BlackMarketState`, `BlackMarketPanel`) work in Core, Net, VFX and View
(`Assets/Scenes/SampleScene.unity` remains flat fallback). Fuyuki districts (Stone Bridge, NW Miyama
terraces, SE Church & Graveyard, widened South Mion River canal & Fountain Plaza) are rebuilt, baked,
and documented in `.agents/rules/map.md`.

## Last session (2026-11-28)

- Stripped the 7 boulders intersecting `jp_stone_bridge` in `Assets/Art/Maps/Fuyuki/Meshes/River_meshes.asset`.
- Built `FuyukiNWTerracesBuilder` (`FuyukiNWTerraces_meshes.asset`): patched 0.32 m relief holes, stripped
  broken NW `walls_0`/`kerbs_1`/`steps_0` segments, added `FuyukiStairsBuilder.Flights` flight 11, mitered
  retaining walls + stair cheek spandrels, and unified 3.84 m / 5.12 m `FuyukiGroundBaker` paving.
- Rebuilt SE Church & Graveyard (`FuyukiChurchRedesignBuilder`): leveled 3.84 m Church hill and 2.56 m
  Cemetery behind full-depth retaining walls/balustrades, paved in smooth Gothic flagstones, framed
  burial beds in 3D stone kerbs, and replaced broken UV-atlas tombstones with tileable `fuyuki_tomb_granite.mat`.
- Built `FuyukiSouthRiverBuilder`: widened South Mion River to a 13 m two-tier stone canal with storm drains,
  8 handrail stairs, railings, lanterns, relocated riverside towers on unified `2.56` m concrete plazas,
  opened the south river outflow in `Assets/Art/Maps/Fuyuki/Prefabs/Layers/OutskirtsPort.prefab` behind a
  `Z = -16` m maritime buoy boom, rebaked `Assets/Data/Resources/Maps/fuyuki.nav.bytes`, and recorded map
  editing rules in `.agents/rules/map.md` (605/605 EditMode tests green).

## Not committed

None (clean map + rules commit; local Unity `Packages/` / `ProjectSettings/` editor bumps left unstaged).

## Open threads, in order

1. User checks Shop/Black Market, Rounds, Masters, and rebuilt Fuyuki districts in Play Mode.
2. Tune `MapMetadata.SecretShop` and 1280x720 HUD spacing if needed; port Nanaya or hook Ikki F/book particles.
