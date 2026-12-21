# Status

Snapshot of the project; history is in git. Last update: 2026-12-21.

## Where we are

Steps 1–7 done: 12 playable Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat, Billy the Kid
`Loadouts.Billy`, **Ricardo** `Loadouts.Ricardo` (`ItemId.RicardoRelic`, `StrictRulesPanel`, `TalentCatalog.RicardoTree`),
**Hei** `Loadouts.Hei` (`HeiDaggerNetwork`, `ItemId.HeiRelic`, `TalentCatalog.HeiTree`), **Bruno Bucciarati**
`Loadouts.Bruno` (`Loadouts.BrunoStand`, `ItemId.BrunoRelic`, `TalentCatalog.BrunoTree`), **Kishibe Rohan**
`Loadouts.Rohan` (`Loadouts.RohanStand`, `CommandBookPanel`, `ItemId.RohanRelic`, `TalentCatalog.RohanTree`), and
**Valencina** `Loadouts.Valencina` (`ItemId.ValencinaRelic`, `TalentCatalog.ValencinaTree`, `TalentVisuals.ValencinaSwords.cs`)) + sandbox
**Tohno Shiki** (`Loadouts.TohnoShiki`); all 12 playable Servants have 14-node custom emblem trees via
`TalentCatalog`/`TalentTreePanel`/`TalentVisual`,
batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`,
`MapNavGrid.DynamicProps.cs`, `MapPropViews`, `CaptureZoneEditorWindow`, `MapNightLight`), 5 Masters & Seals (`Loadouts`,
Rin `RinBoundedField`, Illya `HeraclesCharge`, Len `LenSleepOrb`/`LenSnowstorm`, Shirou stages 1–7 + 4 mega-items),
Rounds & Economy (`RoundState` 5×3 capture zones + KOTH overtime/shrink, Grail 3 boons, Round 8/16 `DuelState` & Round 12 `PepsimanRaceState` events,
Relics, `Simulation.Rematch`, 13 Base Shop items incl. `ItemId.Kaleidoscope`, `ItemId.DustOfAppearance`,
`ItemId.TeterivBeer` & `ItemId.DoomShroom`, `BlackMarketState` incl. `ItemId.Squash`, `ItemId.HitogamiRat`, `ItemId.BlinkDagger`,
`ItemId.Contract` & `ItemId.CraftBeer`), unified server-timeline 60 Hz sim / 30 Hz snapshot netcode (`GameNet`, `ClientPrediction`,
`RemoteInterpolation`, `ServerInputQueue`), lobby/draft + 3D stage & podium (`MatchMenu`, `LobbyStagePreview`,
`MatchPodiumStage`), Codex & Patch Notes (`CodexPanel`, `PatchNotesPanel`, `PatchNotesPanel.Archive.cs`,
`DescriptionBlocks`), FoW (`FogOfWarView`), 3-style HUD (`HudStyleEngine`, `HeroPanel`, `DuelTopBar`, `ScoreboardPanel`,
`DeathRecapPanel`, `MapPingController`, `HudMinimap`, `UnitBars`, `UnitBars.AmmoDrum.cs`, `UnitBars.ChargeBar.cs`,
`UnitBars.RoundRule.cs`, `UnitBars.ConditionBar.cs`, `FirstPersonAimOverlay`, `PlayerInput`, `ContractTargetPanel`,
`StrictRulesPanel`), outline/decals/Sumi-E/NoirAim (`HoverOutlineRenderFeature`, `HoverOutlineRenderFeature.NoirAim.cs`,
`GameCursor`), F10 dummy (`TrainingDummyState`, `GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), FBX/VFX/MDX pipelines
(`VmdlModelImporter`, `BillyFpsImporter`, `VfxPlayer`, `MdxInstance`, `VfxCatalogGenerator`, `UnitViews.Bisection.cs`),
Windows delta launcher (`ReleasePublisherWindow`), and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-21)

- **Round 12 Pepsiman Race & Big Pepsi Can (`0.6.17`, `v0.1.29`)** (`PepsimanRaceState.cs`, `PepsimanModifiers.cs`,
  `SimulationMatch.Pepsiman.cs`, `PepsimanUnitView.cs`, `PepsimanVendingView.cs`, `BigPepsiCanView.cs`,
  `PepsimanRaceOverlayView.cs`, `VmdlModelImporter.cs`, `EventEncyclopediaCatalog.cs`, `MatchMenu.Drawer.cs`,
  `PepsimanEventTests.cs`):
  Round 12 `2v2+` race (`10` s delay, equal-length Fuyuki routes), 8 vending machines (`15` s CD in vision),
  `700` u `ItemId.PepsiCan` / `ItemId.ColaCan`, exact-draw symmetry, `> 10` s wipe `×3` fast-forward, MVP reward
  `ItemId.BigPepsiCan` (`1200` HP, `0%` MR, stun-immune, `Q/W/E` vehicle skills, `220 → 750` drift, `1000` pure blast),
  PBR importer, F10 buttons, and briefing/codex entries.
- **Valencina PR #1 integrated & audited** (`Loadouts.Valencina`, `CombatHooks.cs`, `SimulationHits.cs`, `SimulationClashes.cs`,
  `StatusEffects.cs`, `SkillFxLayer.cs`, `ValencinaLoadoutView.cs`, `ValencinaAudio.cs`): merged PR #1 onto `main` with
  `TohnoEvolution.TrueTohno` + `TohnoEvolution.PureNanaya`, fixing P0/P1 combo/Master/ReactionCharm/Vespa/Stand/Duel/VFX/HUD/audio issues;
  added `ValencinaCue.TremorBurst` audio (`eomcapo_1_1-0` / `eomcapo_3_3-2`) and `CombatCalloutKind.TremorBurst` on every burst part (E Read Slash, W2, D3, F3, R4, G5).
  Playtest fixes: W2 runs toward the cursor; her own mistakes cost eye only near a visible enemy (`ValencinaD.InFight`);
  her theme starts when G opens, only with the relic; every press aims at the cursor. Rework after the admin's review: no drum, no Foresight, no T (its bonus folded into G, G power from eye and AF), the free W after E aims itself at the attacker even unseen, both W pass through walls, F goes on after a miss, plain basic attack 4× weaker without statuses; Contrappunto reads the whole strike; new whites Incendiary and Borrowed Beat (AF).
- **Pure Nanaya & True Tohno forms** (`PureNanayaCombo.cs`, `TrueTohnoCombo.cs`, `TohnoShikiD.cs`, `SatsujinkiF.cs`,
  `TohnoShikiModifiers.cs`, `HudBars.cs`, `TrueTohnoGComboView.cs`, `TohnoQteDirectorView.cs`): WC3 QY_G2 / YY_GYC (live over Fuyuki),
  grey deferred-damage HP overlay, True Tohno D Eyes + smooth F-F, 18 `jo_fbt` HUD icons, Nanaya R/F pinball & 12-act QTE overhaul.
- **Codebase audit & guardrails** (`StandControllerAbility.cs`, `ChargePool.cs`, `SharedStatusModifiers.cs`,
  `ViewRuntimeUtils.cs`, `HudAssets.cs`, `AuditRefactorRegressionTests.cs`, `DocsFreshnessTests.cs`):
  Core/Net P0 combat & reset fixes, View/HUD/Map GPU-leak cleanup, and zero-impl/`UnitViews` partial ratchets.

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`,
  `Packages/packages-lock.json`, `Assets/Art/Heroes/billy_kid/*.fbx.meta`, and `ProjectSettings/`.

## Open threads, in order

1. Playtest **Hei** (base AGI 63, −20% R, `800` u Cond 2, 5-bolt `750`/`1500` u shadow rings, Yellow 3 W+T) and **Master Len**
   (3 s sleep mark + vision debuff → Snowstorm 1v1).
2. Playtest **Round 8/16 Duel Event**, **Bruno Bucciarati**, **Ricardo `RicardoTalents.StrictRules`**, and **4v4 FPS-spike pass** (F8).
3. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectiles).
4. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) WC3 VFX.
