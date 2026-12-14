# Status

Snapshot of the project; history is in git. Last update: 2026-12-14.

## Where we are

Steps 1–7 done: all 9 playable Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat, Billy the Kid
`Loadouts.Billy`, **Ricardo** `Loadouts.Ricardo` with `ItemId.RicardoRelic`, `StrictRulesPanel` & custom
`TalentCatalog.RicardoTree`, and **Hei** `Loadouts.Hei` with full `Q W E D F R T G` kit, `HeiDaggerNetwork`,
`ItemId.HeiRelic` & porcelain-mask `TalentCatalog.HeiTree`; all 9 Servants have 14-node custom emblem talent trees
via `TalentCatalog`/`TalentTreePanel`/`TalentVisual`), batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`,
`FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`, `MapPropViews`, `CaptureZoneEditorWindow`, `MapNightLight`),
5 Masters & Seals (`Loadouts`, incl. Emiya Shirou stages 1–7 with LVL 1 swords & +10% stats/−10% CDR), Rounds & Economy
(`RoundState` 5×3 capture zones + KOTH overtime/shrink, Grail 3 boons, Relics, `Simulation.Rematch`, 13 Base Shop items
incl. `ItemId.Kaleidoscope`, `ItemId.DustOfAppearance`, `ItemId.TeterivBeer` & `ItemId.DoomShroom`, ward stock pools,
`BlackMarketState` incl. `ItemId.Squash`, `ItemId.BlinkDagger`, `ItemId.Contract` & `ItemId.CraftBeer`), unified
server-timeline 60 Hz netcode (`GameNet`, `ClientPrediction`, `RemoteInterpolation`, `ServerInputQueue`), lobby/draft +
3D stage & podium (`MatchMenu`, `LobbyStagePreview`, `MatchPodiumStage`), Codex & Patch Notes (`CodexPanel`,
`PatchNotesPanel`, `PatchNotesPanel.Archive.cs`, `DescriptionBlocks`), fog of war (`FogOfWarView`), 3-style HUD
(`HudStyleEngine`, `HeroPanel`, `DuelTopBar`, `ScoreboardPanel`, `HudMinimap`, `UnitBars`, `UnitBars.AmmoDrum.cs`,
`UnitBars.RoundRule.cs`, `FirstPersonAimOverlay`, `PlayerInput`, `ContractTargetPanel`, `StrictRulesPanel`),
outline/decals/Sumi-E/NoirAim (`HoverOutlineRenderFeature`, `HoverOutlineRenderFeature.NoirAim.cs`,
`Assets/Fbt/View/Resources/NoirAim.shader`, `Assets/Fbt/View/Resources/HeroTranslucent.shader`, `GameCursor`), F10 dummy
(`TrainingDummyState`, `GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), FBX/VFX/MDX pipelines (`VmdlModelImporter`,
`BillyFpsImporter`, `VfxPlayer`, `MdxInstance`, `VfxCatalogGenerator`, `UnitViews.Bisection.cs`), Windows delta launcher
(`ReleasePublisherWindow`), and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-14)

- **Hei Red 1 R prop launch, F/W teleport unlock & durations, Rin F CD** (`HeiR.cs`, `HeiR.Shadow.cs`,
  `HeiTalents.cs`, `HeiQ.cs`, `HeiF.cs`, `HeiModifiers.cs`, `hei_abilities.kv.txt`, `MasterRin.cs`, `rin.kv.txt`,
  `UnitViews.HeiPropElectric.cs`, `AbilityVisuals.Hei.cs`, `TalentVisuals.Hei.cs`, `PatchNotesPanel.cs`,
  `HeiReworkTests.cs`, `HeiFTests.cs`): Red 1 Shadow R outer search ring is constant `2000` u, auto-electrifies
  only within `450` u (`5` s), pulls already-electrified props in `2000` u linearly once; removed `DisablesTeleport`
  from `HeiWebTrapModifier` (F) & `HeiAirComboModifier` (Red 2 W); daggers `7` s, other electrified props `6` s; Rin F CD `60` s; patch `0.6.5`.
- **Hei G persistence, W Q-tether tick, E slash SFX & run-throw/W+Q anims** (`HeiCombo.cs`, `HeiW.Tow.cs`,
  `HeiW.SpinThrow.cs`, `UnitViews.Hei.cs`, `UnitViews.HeiAirCombo.cs`, `UnitViews.HeiDaggerNet.cs`,
  `UnitViews.HeiPose.cs`, `UnitViews.HeiQ.cs`, `UnitViews.HeiDaggerHover.cs`, `HeiComboTests.cs`,
  `HeiReworkTests.cs`): `HeiCombo` Blackout no longer ends on enemy combos (`Simulation.ForceEndHeroCombos`)
  or Master teleports; Q tether ticks down naturally in normal `HeiW` flight (keeping spin-throw guard only
  during `HeiW.TowSpinActive`); E strikes use R's slash audio; upper-body IK run-throw & mid-air W+Q throw/brace.
- **Master Rin F rework — Tohsaka's Bounded Field** (`MasterRin.cs`, `rin.kv.txt`, `AbilityRoles.cs`,
  `Modifier.cs`, `Simulation.cs`, `Loadouts.cs`, `BaseZoneView.cs`, `RinBoundedFieldView.cs`,
  `UnitViews.Masters.cs`, `AbilityVisuals.Masters.cs`, `HudModifiers.Masters.cs`, `PatchNotesPanel.cs`,
  `MasterAbilitiesTests.cs`, `MasterSyncTests.cs`): replaced Gandr barrage with `RinBoundedField`
  (`ISpatialBarrierAbility`, `0.45` s cast, `60` s CD, `900` range, `425` radius, `3.5 / 4.5` s crystal cage):
  locks teleports & slows (`-15% / -20%`) via `RinFieldLockModifier`, contains walking inside, detonates
  `<= LVL 2 / LVL 3` enemy dashes crossing the rim (`2.5 / 3.5 × INT`, `0.7` s stun, `150` knockback);
  upgraded adds True Sight inside + destroys exterior enemy projectiles `<= LVL 2`.
- **Master Shirou mega-item synthesis, Squash team display & Blink Dagger** (`Items.cs`, `SimulationMatch.cs`,
  `SimulationItems.cs`, `Strashilka.cs`, `Squash.cs`, `ShiroProjectionPanel.cs`, `ItemVisuals.cs`,
  `PatchNotesPanel.cs`, `ShiroSynthesisTests.cs`, `blink_dagger.kv.txt`): 4 mega-items (`ItemId.MegaPigShroom`,
  `ItemId.MegaStrashilkaSquash`, `ItemId.MegaBlinkShroom`, `ItemId.MegaShadowGuard`) via drag/RMB/R workshop
  (`MatchActionKind.CombineItems`, `SimEventKind.ItemCombined`, composite icons); `Loadouts.Squash` ally/enemy
  visuals; `ItemId.BlinkDagger` range `800 → 700` & survives damage; ally item transfer enforces `600` u
  range via `Simulation.IsPhysicallyInOwnBase` (no `RoundState.UniversalShop` bypass) + drag range ring.

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`,
  `Packages/packages-lock.json`, `Assets/Art/Heroes/billy_kid/*.fbx.meta`, and `ProjectSettings/`.

## Open threads, in order

1. Playtest & feel check of **team pings, ally gold & item transfer** (world/minimap/FPS ping wheel + audio, TopBar/Scoreboard gold send, drag-to-hero/portrait & RMB item transfer + 2-player team visibility).
2. Playtest & feel check of **Hei** (Red 1 shadow electric charge up to 2000 u + flying conductive props, W → Shadow R
   5 s cap, Q through walls & surviving W landing, W elevation targeting, combined audio), **CraftBeer** Blue tier, and
   **Master Shirou** (BM Master Upgrade lock, single-use shattering projected BM items like `ItemId.DanteClock`, F 25 s
   CD & 5 s orbit regen).
3. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping,
   projectile smoothness).
4. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) placeholder WC3 VFX.
