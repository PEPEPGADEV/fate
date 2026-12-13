# Status

Snapshot of the project; history is in git. Last update: 2026-12-13.

## Where we are

Steps 1–7 done: all 7 Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat, and **Billy the Kid**
`Loadouts.Billy` with full `Q W E D F R T G` kits, `ItemId.BillyRelic` unlocking first-person `BillyCombo`, and
14-node talent trees via `TalentCatalog`/`TalentTreePanel` incl. `TalentCatalog.BillyTree`/`TalentVisuals.Billy.cs`)
plus Polygon-only prototype `Loadouts.Hei` (`HeiQ`, `HeiW`, `HeiD`), batch-optimized Fuyuki
(`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`, `MapPropViews`,
`CaptureZoneEditorWindow`, `MapNightLight`), 5 Masters & Seals (`Loadouts`, incl. Emiya Shirou stages 1–6),
Rounds & Economy (`RoundState` 5×3 capture zones + KOTH overtime/shrink, Grail 3 boons, Relics,
`Simulation.Rematch`, 12 Base Shop items incl. `ItemId.DustOfAppearance`, `ItemId.TeterivBeer` & `ItemId.DoomShroom`,
ward stock pools, `BlackMarketState` incl. `ItemId.BlinkDagger`, `ItemId.Contract` & `ItemId.CraftBeer`), unified
server-timeline 60 Hz netcode (`GameNet`, `ClientPrediction`, `RemoteInterpolation`, `ServerInputQueue`), lobby/draft +
3D stage & podium (`MatchMenu`, `LobbyStagePreview`, `MatchPodiumStage`), Codex & Patch Notes (`CodexPanel`,
`PatchNotesPanel`, `DescriptionBlocks`), fog of war (`FogOfWarView`), 3-style HUD (`HudStyleEngine`, `HeroPanel`,
`DuelTopBar`, `ScoreboardPanel`, `HudMinimap`, `UnitBars`, `UnitBars.AmmoDrum.cs`, `FirstPersonAimOverlay`,
`PlayerInput`, `ContractTargetPanel`), outline/decals/Sumi-E/NoirAim (`HoverOutlineRenderFeature`,
`HoverOutlineRenderFeature.NoirAim.cs`, `Assets/Fbt/View/Resources/NoirAim.shader`,
`Assets/Fbt/View/Resources/HeroTranslucent.shader`, `GameCursor`), F10 dummy (`TrainingDummyState`,
`GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), FBX/VFX/MDX pipelines (`VmdlModelImporter`, `BillyFpsImporter`,
`VfxPlayer`, `MdxInstance`, `UnitViews.Bisection.cs`), Windows delta launcher (`ReleasePublisherWindow`), and
EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-13)

- **FPS Master/Len-cat controls, Alt HUD fix & bottom-left minimap** (`Ability.cs`, `Unit.cs`, `SimulationOrders.cs`,
  `Simulation.cs`, `SimulationState.Units.cs`, `GameSettings.cs`, `SettingsMenu.FirstPerson.cs`, `HudChrome.cs`,
  `GameHud.cs`, `GameHud.uss`, `PlayerInput.FirstPersonMaster.cs`, `UnitViews.BillyCombo.cs`, `FirstPersonAimOverlay.ReticleHud.cs`,
  `MasterFirstPersonTests.cs`): added `GameSettings.FirstPersonMaster` (crosshair-aimed Q/W/Kiritsugu/Heracles/Rin/Shiro,
  Alt + key self-cast & close `RinBarrage.StonesMode`, 1P Len cat WASD + LMB pounce via `Unit.MasterDirectFacingMove`),
  `GameSettings.FirstPersonMinimapBottom` (bottom-left minimap lifting left rail up), and `HudChrome.AllowModifierClicks`
  fixing Alt-held clicks on Talents/Grail/Shop/HUD buttons.
- **Billy Red 2 — Quickdraw («Быстрая рука»)** (`BillyTalents.cs`, `BillyQ.cs`, `BillyW.cs`, `BillyE.cs`, `BillyR.cs`,
  `PlayerInput.Overlays.cs`, `UnitViews.Billy.cs`, `TalentVisuals.Billy.cs`, `PatchNotesPanel.cs`, `BillyTests.Red2.cs`):
  enabled node 13 (`BillyTalents.Quickdraw`) with `0` s Q/W casts (W `+75%` bullet speed, `0.80×` dmg & `0.20` s/pellet
  stun), unit-targeted E (`750` u ambient ring + gold/crosshair target lock) 6-shot/4 s rapid-Q stance (`0` s CD, `0.70×`
  dmg, normal Q CD on exit), and unstunnable R against regular stuns.
- **`BillyCombo` close-range nerf & sniper scaling** (`BillyCombo.cs`, `billy_abilities.kv.txt`, `FirstPersonAimOverlay.ReticleHud.cs`,
  `BillyTests.Combo.cs`): scaled G damage `50% → 100%` over `600 → 1800` u (`3.80 → 3.40 × AGI`, live rangefinder),
  `0.42 → 0.55` s shot delay, `0` s body stun, `0.35` s headshot stun only at `>= 1000` u with `1.5` s per-target lockout.
- **Billy Red 1 3D jump rework & balance pass** (`FuyukiNavBaker.Jump.cs`, `MapNavGrid.Jump.cs`, `BillyD.FirstPerson.cs`,
  `MapNavigationTests.Jump.cs`, `FirstPersonAimOverlay.ReticleHud.cs`): prop-standing/mantle/anti-stuck 3D jumps,
  bhop caps `−100` (`500`/`750`), R/W nerf, faster/lighter FPS W, FPS Q `0.60×`, under-reticle ammo+speed HUD.

## Not committed

- Local HUD font assets, `Assets/Settings/PC_RPAsset.asset`, Unity project settings, Metal Bat audio source files,
  and the exception log.

## Open threads, in order

1. Play-mode feel check of **Billy the Kid** (Red 2 Quickdraw instant Q/W, targeted E rapid-Q stance & unstunnable R; Red 1 FPS 3D jumps onto cars/benches, highground railing drops, reticle HUD, 3P knife/jump anims) & **Hei**.
2. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectile smoothness).
3. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) placeholder WC3 VFX; expand Hei's kit when requested.
