# Status

Snapshot of the project; history is in git. Last update: 2026-12-21.

## Where we are

Steps 1–7 done: 11 playable Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat, Billy the Kid
`Loadouts.Billy`, **Ricardo** `Loadouts.Ricardo` (`ItemId.RicardoRelic`, `StrictRulesPanel`, `TalentCatalog.RicardoTree`),
**Hei** `Loadouts.Hei` (`HeiDaggerNetwork`, `ItemId.HeiRelic`, `TalentCatalog.HeiTree`), **Bruno Bucciarati**
`Loadouts.Bruno` (`Loadouts.BrunoStand`, `ItemId.BrunoRelic`, `TalentCatalog.BrunoTree`), and **Kishibe Rohan**
`Loadouts.Rohan` (`Loadouts.RohanStand`, `CommandBookPanel`, `ItemId.RohanRelic`, `TalentCatalog.RohanTree`)) + sandbox
**Tohno Shiki** (`Loadouts.TohnoShiki`); all 11 playable Servants have 14-node custom emblem trees via
`TalentCatalog`/`TalentTreePanel`/`TalentVisual`,
batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`,
`MapNavGrid.DynamicProps.cs`, `MapPropViews`, `CaptureZoneEditorWindow`, `MapNightLight`), 5 Masters & Seals (`Loadouts`,
Rin `RinBoundedField`, Illya `HeraclesCharge`, Len `LenSleepOrb`/`LenSnowstorm`, Shirou stages 1–7 + 4 mega-items),
Rounds & Economy (`RoundState` 5×3 capture zones + KOTH overtime/shrink, Grail 3 boons, Round 8/16 `DuelState` event,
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

- **Pure Nanaya counter G combo (`PureNanayaCombo`, WC3 A0AW / QY_G2)** (`PureNanayaCombo.cs`, `TohnoShikiD.cs`,
  `NanayaCombo.cs`, `PureNanayaGComboView.cs`, `PureNanayaGComboCam.cs`, `TohnoComboCloneRig.cs`,
  `PureNanayaComboTests.cs`): wired onto `TohnoEvolution.PureNanaya` G slot (base Nanaya keeps `NanayaCombo` G4);
  instant `1.00` s free-movement counter stance (`by_wood_bashenan_juqi_2_2.mdx` + Nanaya_Guse/Kof-P SFX, threshold `75`,
  LVL 4 defense & combo-protection safe) launching the exact `2.72` s WC3 4-cut execution live on Fuyuki (no black screen),
  with live `MdxInstance` `nanaya shiki.mdx` opener (`0.74` scale), `by_wood_dange_zhanji_daoguang_2_1.mdx` magenta slash,
  upside-down Z=230 shoulder press / neck snap, `<= 40%` HP execute / `11×AGI` magic + `2` s stun, and `pure_nanaya_combo` icon.

- **True Tohno form (`TohnoEvolution.TrueTohno`)** (`TohnoShikiD.cs`, `TohnoShikiModifiers.cs`, `TrueTohnoCombo.cs`,
  `TohnoShikiCombo.cs`, `Ability.cs`, `TrueTohnoGComboView.cs`, `TrueTohnoGComboCam.cs`, `TrueTohnoTests.cs`):
  disabled D stance-swap into passive deferred Death-Line damage (`TohnoDeferredDamageModifier`, +30% stored on skill
  hits, gradual detonation on `TohnoShikiR` or Mystic Eyes hits), moved Mystic Eyes onto F via `Ability.IsComboFor`
  (usable in Duel, no anemia, LVL 2 / 180° slice), and ported WC3 YY_GYC (`TrueTohnoCombo`, 4.20 s, LVL 4 `< 35%`
  effective-HP execute, sandbox preset, authentic `slash_ref2_e`/`slash_ref4_e`/`deathanimve`/`orgia mode6`/
  `starcyclenoneshockwave` MDX, `true_tohno_combo` icon, WC3 4:3 Hor+ 5-cut cam).
- **Nanaya R 1-to-1 WC3 VFX & Nanaya F pinball** (`TohnoShikiLoadoutView.cs`, `NanayaF.cs`, `NanayaFView.cs`,
  `MapWorld.Buildings.cs`, `GameHud.Overlays.cs`, `war3mapimported/k4.mdx`): exact WC3 30-stack Nanaya R MDX staging,
  two-beat Wall→Enemy→Wall `NanayaF` bounces with 55°-camera exterior wall-face sampling and bowed route badges.
- **Nanaya vs Tohno QTE overhaul (`TohnoQteOpponent.EnemyTohno`)** (`TohnoQteTrial.cs`, `TohnoQteTohnoChoreography.cs`,
  `TohnoQteNanayaG4Finisher.cs`, `TohnoQteDirectorView.cs`, `QteTrialOverlay.cs`): 12-act beat rhythm, 3D `shiki knive.mdx`,
  HitStop pre-warm/cleanup, and interactive G4 climax.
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
