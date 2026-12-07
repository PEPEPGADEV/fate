# Status

Snapshot of the project; history is in git. Last update: 2026-12-07.

## Where we are

Steps 4–7 done: all 6 Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat) with full kits &
14-node talent trees (`TalentCatalog`), batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`,
`FuyukiNavBaker`, `MapNavGrid`, `MapPropViews`, `MapNightLight`), 5 Masters & Seals (`Loadouts`, incl. 7-stage Emiya Shirou),
Rounds & Economy (`RoundState` 5×3 dynamic capture zones, Grail 3 boons, Relics granting talent currency,
`Simulation.Rematch`, 11 Base Shop items incl. `ItemId.DustOfAppearance` & `ItemId.TeterivBeer`, per-team ward stock pools,
`50%` base selling & RMB menu, `BlackMarketState` incl. `ItemId.BlinkDagger` & `ItemId.Contract`), lobby/draft + 3D stage &
podium (`GameNet`, `MatchMenu`, `LobbyStagePreview`, `MatchPodiumStage`), Codex (`CodexPanel`), Patch Notes (`PatchNotesPanel`),
fog of war (`FogOfWarView`), 3-style HUD (`HudStyleEngine`, `HeroPanel`, `DuelTopBar`, `ScoreboardPanel`, `HudMinimap`,
`UnitBars`, `PlayerInput`, `ContractTargetPanel`), outline/ground-decals/translucency/Sumi-E (`HoverOutlineRenderFeature`,
`Assets/Fbt/View/Resources/HeroTranslucent.shader`, `GameCursor`), F10 dummy & drawer (`TrainingDummyState`,
`GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), FBX/VFX/MDX/Limbus pipelines (`VmdlModelImporter`, `VfxPlayer`,
`MdxInstance`, `UnitViews.Bisection.cs`), Windows delta launcher (`ReleasePublisherWindow`), and EditMode suites
(`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-07)

- **Interactive Capture Zone Editor tool & Fuyuki zone tuning** (`CaptureZoneEditorWindow.cs`, `CaptureZoneEditorWindow.Map2D.cs`, `CaptureZoneEditorWindow.SceneGui.cs`, `CaptureZoneEditorWindow.Metrics.cs`, `MapInspectors.cs`, `Assets/Art/Maps/Fuyuki/FuyukiMetadata.asset`): added dockable `Fbt/Map/Capture Zone Editor` window (+ inspector buttons on `MapWorld` and `MapMetadata`) with 2D tactical minimap & terrain-draped 3D Scene View drag handles, `5 × 3` matrix/column filtering, nav & grid snapping, Undo/Redo, and live `MapNavGrid.ZoneArena` walkability, spawn clearance, A* / 60 Hz slowest-hero walk-time, center-symmetry, and arena coverage validation; updated Fuyuki capture zone positions.
- **Lei Heng Yellow 1 `LeiHengTalents.CapoIIII` counter reliability & gap-close rework** (`SimulationCombat.cs`, `LeiHengD.cs`, `LeiHengQ.cs`, `LeiHengTalents.cs`, `Vespa*.cs`, `ZenitsuT.cs`, `ZenitsuD.cs`, `UnitViews.LeiHeng*.cs`, `AbilityVisuals.LeiHeng.cs`, `TalentVisuals.LeiHeng.cs`, `LeiHengTests.cs`): fixed live-position aiming against high-speed dashes under `Unit.ViewLag`, added immediate contact snap + `Simulation.EndDash` (`DashEnd.Interrupted`) & `Simulation.IsCounterBlocked` damage blocking (halting Vespa F/E2/Hwando E wave & Zenitsu Q/W/E/R/F/T/Red 1 Retaliation while leaving 0-damage `VespaHwandoD` un-countered), added a `3800` u/s tracking gap-close dash for `241..500` u pokes, and raised counter slashes to base LVL 3 (piercing LVL 1–2 shields, immune to Red 2 empty `-1` penalty).
- **Metal Bat balance pass, bug fixes & talent reworks** (`metal_bat_abilities.kv.txt`, `Ability.cs`, `Unit.cs`, `SimulationProjectile.cs`, `SimulationState.cs`, `MetalBat*.cs`, `MetalBatD.Props.cs`, `AbilityVisuals.MetalBat.cs`, `TalentVisuals.MetalBat.cs`, `HudModifiers.MetalBat.cs`, `CodexCatalog.cs`, `MetalBatTests*.cs`): trimmed Q KB/stun, raised F/R CD (`20` s) & R base pops (`2`), fixed corner multi wall-slams (per-cast KB dedup) & E multi-batting, reworked `MetalBatTalents.CurbRicochet` / `MetalBatTalents.Baseball` / `MetalBatTalents.HurricaneTornado` / `MetalBatTalents.ProAthlete` / Red capstones.
- **Merged Metal Bat with `origin/main` (`v0.6.1`) & Metal Bat G rework («Жестокий Натиск»)** (`Items.cs`, `Modifier.cs`, `SimulationCombat.cs`, `MetalBatCombo.cs`, `UnitViews.MetalBat*.cs`, `MapPropViews*.cs`, `PatchNotesPanel.cs`, `MetalBatDemonAura.shader`).

## Not committed

None (Capture Zone Editor + Fuyuki zone layout, Lei Heng Capo IIII counter rework, and Metal Bat balance/talent rework committed and pushed to `main`; pre-existing local `Fonts/*.asset` / `ProjectSettings/` left untouched).

## Open threads, in order

1. Play Mode & MPPM feel check: Metal Bat G «Жестокий Натиск» & audio mix, Red 1 T counter & demon aura, `ItemId.Contract` picker & next-round activation, `ItemId.DustOfAppearance`/ward stock UI, upgraded Tohsaka/Kawarimi/Bat, Len stealth, `PatchNotesPanel` `v0.6.1` & Codex `"НОВОЕ"` badges.
2. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested.
3. Replace/rework **Vespa F** (`VespaF`) placeholder WC3 VFX visuals; port next hero when requested.
