# Status

Snapshot of the project; history is in git. Last update: 2026-12-05.

## Where we are

Steps 4–7 done: Ikki, Zenitsu, Vespa Crabro, Li Shuwen (`Q W E D F R T G`) & Lei Heng (`Loadouts.LeiHeng`) playable
kits, batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`,
`MapNightLight`), 4 Masters & Seals (`Loadouts`), Rounds & Economy (`RoundState`, Grail, Relics, `Simulation.Rematch`,
10 Base Shop items, `BlackMarketState`), lobby & draft + pause/reconnect (`GameNet`, `LobbyPhase`, `MatchMenu`), 3D
end-of-match awards podium (`MatchAwards`, `MatchPodiumStage`, `MatchPodiumMeshes`, `MatchPodiumOverlay`), Codex
(`CodexPanel`, `KitInspectorView`), fog of war (`MapNavGrid.HasLineOfSight`, `FogOfWarView`), architectural 3-style HUD
& 3D stage Main Menu (`LobbyStagePreview`, `HudStyleEngine`, `HeroPanel`, `DuelTopBar`, `ScoreboardPanel`, `HudMinimap`,
`UnitBars`, `PlayerInput`), outline/cursors & translucency (`HoverOutlineRenderFeature`, `GameCursor`), F10 dummy &
hitboxes (`TrainingDummyState`, `GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), `.fbtmodel.json`/`.vmdl` FBX import
(`VmdlModelImporter`), Source 2 `.vpcf` & WC3 `.mdx` VFX (`VfxPlayer`, `MdxInstance`, `Wc3MdxImporter`), bespoke Lei Heng
Limbus VFX/audio & lethal 3D bisection (`LeiHengSlash.shader`, `LeiHengVfx.shader`, `UnitViews.LeiHengThrusters.cs`,
`UnitViews.LeiHengSwordTrail.cs`, `UnitViews.LeiHengFx.cs`, `UnitViews.LeiHengAudio.cs`, `UnitViews.Bisection.cs`), Windows delta launcher
(`ReleasePublisherWindow`, `Tools/Launcher/publish-release.ps1`), and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-05)

- **Fuyuki manual layout preservation & rebake** (`FuyukiMapOptimizer.cs`, `FuyukiMapOptimizer.Meshes.cs`, `FuyukiOrigBindings.cs`, `FuyukiSouthRiverBuilder.cs`, `FuyukiNavBaker.cs`, `CityDress.prefab`, `ArenaBase.prefab`, `fuyuki.nav.bytes`): removed destructive `PrefabUtility.RevertPrefabInstance` from `FuyukiMapOptimizer`'s active-scene refresh that had wiped manual scene house placements/deletions during `FuyukiMapOptimizer.RevertAll` / `FuyukiMapOptimizer.OptimizeAll`; added `FuyukiOrigBindings.ChunkOverrides` so `*_OptChunks` edits (including `jp_cars_c-1_0__opt` at `y = -0.68`) survive optimizer cycles; synced `o_jp_zakkyo_31`/`o_jp_zakkyo_32` in `FuyukiSouthRiverBuilder.cs`; applied current user map layout edits into `CityDress.prefab`/`ArenaBase.prefab` and rebaked `fuyuki.nav.bytes`.
- **Previous (2026-12-04)**: Lei Heng & Vespa balance/LVL 0/passive Break, cross-hero combat fixes, and `ItemId.TeterivBeer` Base Shop consumable (`92f613f`).

## Not committed

None.

## Open threads, in order

1. Play Mode & MPPM feel check: Vespa LVL 0 pacing without Mang & `LVL 0` HUD badges, Vespa G solo damage (~1000) & Kiritsugu Break suppression, Lei Heng Red 1 tankiness, Red 2 1-bullet R + post-slam Overheat, Q/W speed-to-damage feel, and Capo IIII vs Zenitsu dash.
2. Rework `VespaF` VFX; port next hero when requested.
