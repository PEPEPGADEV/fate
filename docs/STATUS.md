# Status

Snapshot of the project; history is in git. Last update: 2026-11-30.

## Where we are

Step 4, Step 5, Step 7, and Step 6 match systems (done 2026-11-29): Ikki and Zenitsu full kits,
batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`, `FuyukiNavBaker`,
`MapNavGrid`), all 4 Masters & Seals (`Loadouts`), Rounds & Economy (`RoundState`, 5 s
`RoundState.InBuyPhase`, Grail, Relics, `Simulation.Rematch`), 9 Base Shop items, Kiritsugu's Black
Market (`BlackMarketState`, `BlackMarketPanel`), pre-match lobby & two-stage Servant/Master draft +
pause/reconnect (`GameNet`, `LobbyPhase`, `MatchMenu`), fog of war & line of sight
(`MapNavGrid.HasLineOfSight`, `MapNavGrid.CliffSightHeight`, `Simulation.IsVisibleToTeam`,
`FogOfWarView`), MOBA HUD & unit inspection (`HeroPanel`, `DuelTopBar`, `ScoreboardPanel`,
`HudMinimap`, `UnitBars`, `PlayerInput`), status/outline shaders & cursors (`HoverOutlineRenderFeature`,
`Assets/Fbt/View/HoverOutline.shader`, `GameCursor`), F10 smart dummy & hitboxes
(`TrainingDummyState`, `GameNet.ShowHitboxes`), Source 2 `.vpcf` and WC3 `.mdx` VFX runtimes
(`VfxPlayer`, `MdxInstance`, `Wc3MdxImporter`), `ViewClock` time scaling, and split EditMode test
suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-11-29)

- Overhauled Fuyuki South River, SW Miyama / Homurahara School Campus, and Ryuudou Temple
  Precinct (`FuyukiSouthRiverBuilder`, `FuyukiSWParkBuilder`, `FuyukiRyuudouBuilder`,
  `FuyukiStairsBuilder`, `FuyukiGroundBaker`, `Assets/Scenes/Fuyuki.unity`,
  `Assets/Data/Resources/Maps/fuyuki.nav.bytes`, `MapNavigationTests`): added triple-arch
  canal footbridge & riverside railings/lamps, smoothed SW road/wires & walled School
  promenade/athletic court, normalized `2.56 / 5.12 / 7.68 m` Ryuudou bastions with
  enclosed multi-tier East/North/Emiya-Grove staircases, monolithic `5.12 m` mid-landings,
  and authentic temple courtyard architecture.
- Landed visual fog of war (`FogOfWarView`, `MapNavGrid.Sight.cs`, `FuyukiNavBaker`, `HudMinimap`,
  fogged enemy projectiles via `VfxPlayer.Effect.Hidden`), Zenitsu/Len dash terrain handling, world
  LMB unit selection & fog-safe inspection (`HeroPanel`, `DuelTopBar`), and hero melee auto-attacks.
- Overhauled AI-agent harness & test architecture: split `Fbt.View.Tests` (`Assets/Fbt/Tests/View`)
  from `Fbt.Core.Tests` removing `AppDomain` reflection hacks, cached `.vpcf.txt`/FBX/`fuyuki.nav` in
  `[OneTimeSetUp]`, restored `trigger: glob` frontmatter across `.agents/rules`, expanded
  `ApiIndexGenerator` (`docs/API_INDEX.md`), and pruned stale docs (`docs/DECISIONS.md`).
- Optimized Fog of War, HUD, and snapshot hot paths (`MapNavGrid.StampSightMask` ×4.8 faster via
  cached cell heights & quadrant AABB skip, dirty-rect & signature-gated `FogOfWarView`,
  `FogOfWarView.SampleMinimapRect` + FNV-1a dirty hashes in `HudMinimap`/`GameHud`, deferred tooltip
  strings in `HudModifiers.Collect`, stream/modifier reuse in `ClientPrediction`/`RemoteInterpolation`/`SnapshotChunks.Split`,
  SRP-batched `Assets/Fbt/View/Resources/SelectionRing.shader`, and `MdxInstance.SetTransformDeferred`).

## Not committed

Nothing.

## Open threads, in order

1. Play Mode visual/feel check of Lobby/Draft, Buy-Time & `ScoreboardPanel`, Fog of War & status FX, and F10 Smart Dummy + Hitboxes.
2. Port third hero (Nanaya) or remaining Ikki book particles when requested; tune `MapMetadata.SecretShop` and 1280×720 HUD spacing if needed.
