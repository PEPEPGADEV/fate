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
  all 14 talents complete incl. Yellow 3 «Взрыв рукописи» (`RohanTalents.ManuscriptDetonation`: +1 stack, −4 s CD,
  +10 s duration, piercing Q / knockback 320 u AoE detonation + 0.14 s chain reaction), bumped Q/MeleeQ/W/R INT multipliers,
  and reworked `MangaDraw.shader` to a readable linear-HDR drafting-vellum filter.
- **New Item: Apostle of Hitogami (`ItemId.HitogamiRat`, «Апостол Хитогами»)** (`HitogamiRat.cs`, `BlackMarketState.cs`,
  `UnitViews.Items.cs`, `PatchNotesPanel.Archive.cs`, `HitogamiRatTests.cs`): 6000 g Black Market Purple-tier rat summon;
  chases enemy, inflates 3.37 s on head without interrupting casts/combos, explodes in AoE (450 u, LVL 2, 450 mag dmg) +
  10 s dispellable `HitogamiPoisonModifier` (65 mag DPS).
- **Tohno Shiki QTE Mindscape & Stage 1 (sandbox)** (`TohnoQteTrial.cs`, `TohnoShikiD.cs`, `TohnoShikiCombo.cs`,
  `SatsujinkiF.cs`, `TohnoQteArenaView.cs`, `TohnoShikiStage1View.cs`, `QteTrialOverlay.cs`, `TohnoShikiTests.cs`):
  off-map 3-route QTE arena (`TohnoQteOpponent.EnemyNanaya` / `TohnoQteOpponent.EnemyTohno` / `TohnoQteOpponent.EnemyBoth`),
  `TohnoResonanceModifier`, `TohnoMindState`, auto-evolution, and `SatsujinkiF`.
- **Shared Eye Lasers, 30 Hz snapshots & `0.6.15` balance** (`EyeLaserRig.cs`, `BillyQ.cs`, `LeiHengF.cs`,
  `LeiHengTalents.cs`, `PatchNotesPanel.cs`, `PatchNotesPanel.Archive.cs`): shared Crimson/Purple/Gold `EyeLaserRig`
  (Lei Heng `LeiHengF`, Ricardo `RicardoD`, Vespa `ShinModifier`); `BillyQ` under `BillyTalents.FirstPerson` has no LVL;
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
