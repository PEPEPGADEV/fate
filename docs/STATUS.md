# Status

Snapshot of the project; history is in git. Last update: 2026-12-20.

## Where we are

Steps 1–7 done: all 10 playable Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat, Billy the Kid
`Loadouts.Billy`, **Ricardo** `Loadouts.Ricardo` (`ItemId.RicardoRelic`, `StrictRulesPanel`, `TalentCatalog.RicardoTree`),
**Hei** `Loadouts.Hei` (full `Q W E D F R T G`, `HeiDaggerNetwork`, `ItemId.HeiRelic`, `TalentCatalog.HeiTree`), and
**Bruno Bucciarati** `Loadouts.Bruno` with Sticky Fingers `Loadouts.BrunoStand`, `ItemId.BrunoRelic`,
`TalentCatalog.BrunoTree`; all 10 have 14-node custom emblem trees via `TalentCatalog`/`TalentTreePanel`/`TalentVisual`),
batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`,
`MapNavGrid.DynamicProps.cs`, `MapPropViews`, `CaptureZoneEditorWindow`, `MapNightLight`), 5 Masters & Seals (`Loadouts`,
Rin `RinBoundedField`, Illya `HeraclesCharge`, Len `LenSleepOrb`/`LenSnowstorm`, Shirou stages 1–7 + 4 mega-items),
Rounds & Economy (`RoundState` 5×3 capture zones + KOTH overtime/shrink, Grail 3 boons, Round 8/16 `DuelState` event,
Relics, `Simulation.Rematch`, 13 Base Shop items incl. `ItemId.Kaleidoscope`, `ItemId.DustOfAppearance`,
`ItemId.TeterivBeer` & `ItemId.DoomShroom`, `BlackMarketState` incl. `ItemId.Squash`, `ItemId.HitogamiRat`, `ItemId.BlinkDagger`,
`ItemId.Contract` & `ItemId.CraftBeer`), unified server-timeline 60 Hz netcode (`GameNet`, `ClientPrediction`,
`RemoteInterpolation`, `ServerInputQueue`), lobby/draft + 3D stage & podium (`MatchMenu`, `LobbyStagePreview`,
`MatchPodiumStage`), Codex & Patch Notes (`CodexPanel`, `PatchNotesPanel`, `PatchNotesPanel.Archive.cs`,
`DescriptionBlocks`), FoW (`FogOfWarView`), 3-style HUD (`HudStyleEngine`, `HeroPanel`, `DuelTopBar`, `ScoreboardPanel`,
`DeathRecapPanel`, `MapPingController`, `HudMinimap`, `UnitBars`, `UnitBars.AmmoDrum.cs`, `UnitBars.ChargeBar.cs`,
`UnitBars.RoundRule.cs`, `UnitBars.ConditionBar.cs`, `FirstPersonAimOverlay`, `PlayerInput`, `ContractTargetPanel`,
`StrictRulesPanel`), outline/decals/Sumi-E/NoirAim (`HoverOutlineRenderFeature`, `HoverOutlineRenderFeature.NoirAim.cs`,
`GameCursor`), F10 dummy (`TrainingDummyState`, `GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), FBX/VFX/MDX pipelines
(`VmdlModelImporter`, `BillyFpsImporter`, `VfxPlayer`, `MdxInstance`, `VfxCatalogGenerator`, `UnitViews.Bisection.cs`),
Windows delta launcher (`ReleasePublisherWindow`), and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-20)

- **New Item: Apostle of Hitogami (`ItemId.HitogamiRat`, «Апостол Хитогами»)** (`hitogami_rat.kv.txt`,
  `HitogamiRat.cs`, `Items.cs`, `ItemModifiers.cs`, `BlackMarketState.cs`, `Loadouts.cs`, `Modifier.cs`,
  `SimulationItems.cs`, `SimulationItems.Deployables.cs`, `GameNet.cs`, `UnitViews.Items.cs`,
  `UnitViews.Events.cs`, `ItemVisuals.cs`, `HudModifiers.cs`, `CodexCatalog.cs`, `PatchNotesPanel.cs`,
  `HitogamiRatTests.cs`):
  6000 g Black Market Purple-tier exclusive targeted rat summon using WC3 Rat, AcidBomb & PlagueCloud MDX,
  custom HUD icon, and `im_about_to_blow.mp3` (3.37 s); chases enemy, leaps onto head, inflates 3.37 s without
  interrupting combos/casts, explodes in AoE (450 u, LVL 2, 450 mag dmg), and infects all hit enemies with 10 s
  dispellable `HitogamiPoisonModifier` (65 mag DPS).
- **Tohno Shiki QTE Mindscape & Stage 1 (sandbox)** (`TohnoQteTrial.cs`, `TohnoShikiD.cs`,
  `TohnoShikiCombo.cs`, `SatsujinkiF.cs`, `TohnoQteArenaView.cs`, `TohnoQteDirectorView.cs`,
  `TohnoShikiStage1View.cs`, `QteTrialOverlay.cs`, `TohnoShikiTests.cs`):
  off-map Tsukihime Mindscape 3-route QTE arena (`TohnoQteOpponent.EnemyNanaya` / `TohnoQteOpponent.EnemyTohno` / `TohnoQteOpponent.EnemyBoth`),
  Stance-Cancel (`TohnoResonanceModifier`), Mind States (`TohnoMindState`), auto-evolution, and `SatsujinkiF`.
- **Shared Eye Lasers** (`EyeLaserRig.cs`, `UnitViews.LeiHengFx.cs`, `UnitViews.Ricardo.cs`, `UnitViews.Vespa.cs`):
  shared Crimson/Purple/Gold `EyeLaserRig` for Lei Heng max `LeiHengF`, Ricardo 10 `RicardoD`, and Vespa `ShinModifier`.
- **Billy Red 1 No-LVL Q & Lei Heng Nerfs (`0.6.15`)** (`BillyQ.cs`, `BillyTalents.cs`, `LeiHengTalents.cs`,
  `LeiHengF.cs`, `PatchNotesPanel.cs`): `BillyQ` under `BillyTalents.FirstPerson` has no combat LVL;
  `LeiHengTalents.ReloadMasteryCooldownReduction` `3` → `1` s; `LeiHengF.InnerStrengthMoveSpeedPerStack` `20` → `10`.

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`,
  `Packages/packages-lock.json`, `Assets/Art/Heroes/billy_kid/*.fbx.meta`, and `ProjectSettings/`.

## Open threads, in order

1. Playtest **Hei** (base AGI 63, −20% R, `800` u Cond 2, 5-bolt `750`/`1500` u shadow rings, Yellow 3 W+T) and **Master Len**
   (3 s sleep mark + vision debuff → Snowstorm 1v1).
2. Playtest **Round 8/16 Duel Event**, **Bruno Bucciarati**, **Ricardo `RicardoTalents.StrictRules`**, and **4v4 FPS-spike pass** (F8).
3. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectiles).
4. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) WC3 VFX.
