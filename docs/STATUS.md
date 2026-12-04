# Status

Snapshot of the project; history is in git. Last update: 2026-12-04.

## Where we are

Steps 4–7 done: Ikki, Zenitsu, Vespa Crabro, Li Shuwen (`Q W E D F R T G`) & Lei Heng (`Loadouts.LeiHeng`) playable
kits, batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`,
`MapNightLight`), 4 Masters & Seals (`Loadouts`), Rounds & Economy (`RoundState`, Grail, Relics, `Simulation.Rematch`,
9 Base Shop items, `BlackMarketState`), lobby & draft + pause/reconnect (`GameNet`, `LobbyPhase`, `MatchMenu`), 3D
end-of-match awards podium (`MatchAwards`, `MatchPodiumStage`, `MatchPodiumMeshes`, `MatchPodiumOverlay`), Codex
(`CodexPanel`, `KitInspectorView`), fog of war (`MapNavGrid.HasLineOfSight`, `FogOfWarView`), architectural 3-style HUD
& 3D stage Main Menu (`LobbyStagePreview`, `HudStyleEngine`, `HeroPanel`, `DuelTopBar`, `ScoreboardPanel`, `HudMinimap`,
`UnitBars`, `PlayerInput`), outline/cursors & translucency (`HoverOutlineRenderFeature`, `GameCursor`), F10 dummy &
hitboxes (`TrainingDummyState`, `GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), `.fbtmodel.json`/`.vmdl` FBX import
(`VmdlModelImporter`), Source 2 `.vpcf` & WC3 `.mdx` VFX (`VfxPlayer`, `MdxInstance`, `Wc3MdxImporter`), bespoke Lei Heng
Limbus VFX/audio & lethal 3D bisection (`LeiHengSlash.shader`, `LeiHengVfx.shader`, `UnitViews.LeiHengThrusters.cs`,
`UnitViews.LeiHengSwordTrail.cs`, `UnitViews.LeiHengFx.cs`, `UnitViews.LeiHengAudio.cs`, `UnitViews.Bisection.cs`), Windows delta launcher
(`ReleasePublisherWindow`, `Tools/Launcher/publish-release.ps1`), and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-04)

- **Top HUD speed-badge & capture-bar fix** (`GameHud.cs`, `GameHud.uxml`, `GameHud.uss`): gated `#speed-badge` visibility on `GameNet.PreviewSpeed` (preventing empty brown pill after minimal HUD / podium exit), moved it into `#duel-header` below `#round-zone-bar`, switched `.duel-header` to flexbox centering, and reset default Label padding on `.zone-side`/`.zone-divider`.
- **Lei Heng Core & cross-hero combat audit/refactor** (`LeiHengD.cs`, `LeiHengQ.cs`, `LeiHengW.cs`, `LeiHengE.cs`, `LeiHengR.cs`,
  `LeiHengF.cs`, `LeiHengT.cs`, `LeiHengCombo.cs`, `SimulationCombat.cs`, `SimulationDash.cs`, `SimulationOrders.cs`,
  `SimulationProjectile.cs`, `MasterCore.cs`, `MasterLen.cs`, `VespaD.cs`, `LiShuwenF.cs`, `LeiHengTests.cs`): fixed Len LastStand Prey
  snapshot crash & parked Master vision leak, Prey defense against all 15 enemy melee skills, `[1, 5]` double-clamp via `DashParams.LevelClampDelta`,
  Len stationary trap non-reflection, Capo IIII vs Vespa Bleed / countered debuffs / Reload Mastery, Red 2 attack-only LVL & Q/W/E/R/F CDR &
  deferred G Overheat, Beastly Instinct non-lethal clamp, Shin CloseFlurry cast-start & steering, 2v2 Scorch credit, and migrated all 6 `Last*Tick` cues to `SimEventKind.AbilityCue`.
- **Lei Heng descriptions, HUD & Codex alignment** (`AbilityVisuals.LeiHeng.cs`, `HudModifiers.LeiHeng.cs`, `HudModifiers.Vespa.cs`,
  `TalentVisuals.LeiHeng.cs`, `CodexCatalog.cs`, `HeroVisuals.cs`, `hero_relics.kv.txt`, `lei_heng_abilities.kv.txt`): synced all tooltips/Codex
  with live Savage/knockback/Red 1/Red 2/Capo/G rules, moved Vespa Shin/Mang HUD out of Lei Heng's partial, fixed Mang/Scorch/Break HUD tooltips, removed dead modifiers/KV keys.
- **Lei Heng View, VFX, Audio, Bisection & Shader refactor** (`UnitViews.FxHelpers.cs`, `UnitViews.LeiHeng*.cs`, `UnitViews.Bisection.cs`,
  `MeshBisector.cs`, `LeiHengVfx.shader`, `LeiHengSlash.shader`, `BisectionCut.shader`): moved `LateUpdate`/clip resolvers/pause to `UnitViews.IUnitLoadoutView`,
  renamed `UnitViews.ActiveSideCamera`, fixed fog/pool 1-frame flash, stale `LeiHengCombo.LastFinisherVictimId`, basic-attack cancel & pause audio, bisection respawn/podium/translucent/winding/baked-mesh bugs, `atan2` seam & SRP Batcher CBUFFERs, and pruned 21 unused audio/VFX assets.
- **Fuyuki fountain cleanup fix** (`FuyukiFountainCleanupBuilder.cs`, `FuyukiOrigBindings.asset`, `FuyukiFountainsClean_meshes.asset`, `CityDress.prefab`, `fuyuki.nav.bytes`): removed the optimized-mesh bypass that left dirty fountains in `FuyukiOrigBindings.asset`, added an active-optimizer guard, and ran `FuyukiMapOptimizer.RevertAll` → `FuyukiFountainCleanupBuilder.Rebuild` → `FuyukiMapOptimizer.OptimizeAll` → `FuyukiNavBaker.BakeFromActiveScene`.
- **Prior 2026-12-04 uncommitted work**: Prey jaws VFX, Q/W/E melee knockbacks, G combo OST, sword talent stage, cigar smoke, relic art, supersonic dash trails, 14-talent tree, `LeiHengT`, Tremor entanglement, reworked kit, FBX rebuild, and 3D bisection.

## Not committed

None.

## Open threads, in order

1. Play Mode & MPPM visual/feel check: Lei Heng Capo IIII vs melee/Bleed, Red 2 attack-only LVL & deferred G Overheat, Prey jaws & defense boost, multi-target Tremor Burst cues, Q/W/E melee push, G combo OST & 3D bisection (respawn/podium/translucent), sword trail taper, shader seams, and lobby preview cigar.
2. Rework `VespaF` VFX; port next hero when requested.
