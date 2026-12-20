# Status

Snapshot of the project; history is in git. Last update: 2026-12-20.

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

## Last session (2026-12-20)

- **Kishibe Rohan release (`0.6.16`), Relic, `RohanTalents.BeneficialArt`, `RohanTalents.ManuscriptDetonation` & damage pass**
  (`Loadouts.cs`, `Items.cs`, `RohanAllyModifiers.cs`, `RohanBookCommand.cs`, `RohanCombo.cs`, `RohanPaperStack.cs`,
  `RohanStory.cs`, `RohanStand.cs`, `CommandBookPanel.cs`, `RohanLoadoutView.cs`, `AbilityVisuals.Rohan.cs`,
  `TalentVisuals.Rohan.cs`, `MangaDraw.shader`, `PatchNotesPanel.cs`, `RohanPaperStackTests.cs`, `RohanTalentsTests.cs`):
  all 14 talents complete incl. Yellow 3 `RohanTalents.ManuscriptDetonation` (+1 stack, −4 s CD, +10 s duration,
  piercing Q / knockback 320 u AoE detonation + 0.14 s chain), bumped Q/MeleeQ/W/R INT multipliers, and reworked `MangaDraw.shader`.
- **Billy Red 2 Nerf & Duel Big Bob Lock (`0.6.16`)** (`BillyTalents.cs`, `BillyQ.cs`, `SimulationMasters.cs`,
  `SimulationItems.cs`, `PatchNotesPanel.cs`, `BillyTests.Red2.cs`, `DuelEventTests.cs`):
  nerfed `BillyTalents.Quickdraw` (Q `−15%`, W `+35%` spd / `−30%` dmg / `0.15` s stun, E `650`, stance `0.22` s CD / `50%` dmg / `3.2` s);
  locked `ItemId.BigBob` during `DuelState` via `Simulation.IsItemLockedInDuel` (`DuelState.BigBobCost` `12500`, `ItemCatalog.BigBobCooldown` `30` s,
  `DuelState.SquashRainCost` `8500`); removed placed Sentry Ward ground radius overlay (`GameHud.Overlays.cs`).
- **Reworked Item: Apostle of Hitogami (`ItemId.HitogamiRat`, `0.6.16`)** (`HitogamiRat.cs`, `MapNavGrid.Buildings.cs`,
  `SimulationItems.Deployables.cs`, `PlayerInput.cs`, `UnitViews.Items.cs`, `HitogamiRatTests.cs`):
  targets map buildings (`ItemTargetKind.Building`, `600` u), hides (`HitogamiRatStage.Infested`) until an enemy enters `300` u,
  chases `3.0` s (`460` spd), inflates `3.37` s, explodes (450 u, LVL 2, 450 mag dmg) + `10` s `HitogamiPoisonModifier` (35 mag DPS).
- **Tohno Shiki QTE Mindscape & Pure Nanaya F / Post-W Q2 & E2** (`TohnoQteTrial.cs`, `TohnoShikiD.cs`, `NanayaW.cs`,
  `NanayaF.cs`, `NanayaQ2.cs`, `NanayaE2.cs`, `NanayaFView.cs`, `NanayaPostWView.cs`, `TohnoQteDirectorView.cs`,
  `TohnoShikiTests.cs`, `TohnoShikiPostWTests.cs`):
  12-act QTE duels (`TohnoQteOpponent.EnemyNanaya` & `TohnoQteOpponent.EnemyTohno`);
  `NanayaF` (`nanaya_f`, Сэнса: 1050 u climb, 4 s perch, F vaults, Q ≤4 rebounds, W launch at 2200 spd (+15%/bounce) with
  280 u corridor homing, 260 u post-hit landing, dive-aligned `test_part_small1.vpcf`, `nanaya_jump` audio);
  Pure Nanaya `NanayaW` finish opens a 3.5 s window unlocking `NanayaQ2` (Q: LVL 2 dash + 3-hit aerial launch/slam)
  and `NanayaE2` (E: 3 melee strikes, 2 afterimages, magenta `e_basicstrike_blue.mdx`).

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`,
  `Packages/packages-lock.json`, `Assets/Art/Heroes/billy_kid/*.fbx.meta`, and `ProjectSettings/`.

## Open threads, in order

1. Playtest **Hei** (base AGI 63, −20% R, `800` u Cond 2, 5-bolt `750`/`1500` u shadow rings, Yellow 3 W+T) and **Master Len**
   (3 s sleep mark + vision debuff → Snowstorm 1v1).
2. Playtest **Round 8/16 Duel Event**, **Bruno Bucciarati**, **Ricardo `RicardoTalents.StrictRules`**, and **4v4 FPS-spike pass** (F8).
3. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectiles).
4. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) WC3 VFX.
