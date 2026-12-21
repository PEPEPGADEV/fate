# Status

Snapshot of the project; history is in git. Last update: 2026-12-21.

## Where we are

Steps 1–7 done: 13 playable Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat, Billy the Kid
`Loadouts.Billy`, **Ricardo** `Loadouts.Ricardo` (`ItemId.RicardoRelic`, `StrictRulesPanel`, `TalentCatalog.RicardoTree`),
**Hei** `Loadouts.Hei` (`HeiDaggerNetwork`, `ItemId.HeiRelic`, `TalentCatalog.HeiTree`), **Bruno Bucciarati**
`Loadouts.Bruno` (`Loadouts.BrunoStand`, `ItemId.BrunoRelic`, `TalentCatalog.BrunoTree`), **Kishibe Rohan**
`Loadouts.Rohan` (`Loadouts.RohanStand`, `CommandBookPanel`, `ItemId.RohanRelic`, `TalentCatalog.RohanTree`),
**Valencina** `Loadouts.Valencina` (`ItemId.ValencinaRelic`, `TalentCatalog.ValencinaTree`, `TalentVisuals.ValencinaSwords.cs`), and
**Tohno Shiki** `Loadouts.TohnoShiki` — no personal relic, 6-node evolution tree `TalentCatalog.TohnoShikiTree`) + sandbox
**Yoshikage Kira** `Loadouts.Kira` (`Loadouts.KiraStand`, `Loadouts.SheerHeartAttack`, `ItemId.KiraRelic`, `TalentCatalog.KiraTree`); 12 relic-bearing playable Servants + sandbox Kira have 14-node custom emblem trees via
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

- **Yoshikage Kira (sandbox-only) & Pepsiman Race (`0.6.18`)** (`Loadouts.cs`, `KiraR.cs`, `KiraT.cs`, `KiraD.cs`, `KiraF.cs`, `KiraCombo.cs`, `KiraBtdCinematicView.cs`, `KiraFView.cs`, `TalentVisuals.Kira.cs`, `PepsimanRaceState.cs`, `PatchNotesPanel.cs`, `KiraTests.cs`, `KiraFTests.cs`):
  gated `Loadouts.Kira` via `Loadouts.IsSandboxOnly`; full Q/W/E/D/F/R/T/G kit (`Loadouts.KiraStand`, `Loadouts.SheerHeartAttack`, 3-blast manual `KiraT`, 10-hit `KiraR`, 4.60 s `KiraCombo` cosmic rewind cinematic, 14-part `RasterEmblemCompositor` emblem, ASBR audio); Pepsiman `+200` MS, drop on `200` dmg / `3` s, throw `500` / `2` s CD, R13–15 zone fix.
- **Tohno Shiki / Nanaya release & HUD cleanup** (`Loadouts.cs`, `TohnoShikiD.cs`, `AbilityVisuals.TohnoShiki.cs`, `HudModifiers.cs`, `PatchNotesPanel.cs`, `TohnoSchizophreniaTests.cs`):
  promoted `Loadouts.TohnoShiki` to `Loadouts.PlayableHeroes` (no personal relic), disabled live Round 8 Void Trial & hid F10 schizophrenia/Void section, moved True Tohno passive into D Eyes tooltip, removed post-evolution HUD buffs, set `Hud/nanaya_d` on Pure Nanaya D.
- **Tohno Shiki / Nanaya VFX, tooltips, talents & awakening** (`TohnoShikiRView.cs`, `DescriptionBlocks.cs`, `TohnoShikiTalents.cs`, `PureNanayaAwakeningView.cs`, `NanayaKillVideoOverlay.cs`, `TohnoShikiTests.cs`):
  extracted `TohnoShikiRView` (`UnitViews.SpawnWc3ChestEffect`), `432 px` tooltip with `DescriptionBlocks.Builder.Section` / `DescriptionBlocks.Builder.RecastPoints`, 6-node Glasses/Knife tree (`TalentCatalog.TohnoShikiTree`), True Sight + `+25`/round vision restore, `Modifier.HealCeilingReduction`, `TohnoShikiE` run-up dash, `Q→E2`/`W→Q2` follow-ups, kill MP4, and `jo_fbt` QY_G awakening visual.
- **Valencina rework, Rohan D & Lei Heng HP (`0.6.18`)** (`ValencinaD.cs`, `ValencinaG.cs`, `RohanStand.cs`, `RohanTalents.cs`, `lei_heng.kv.txt`, `PatchNotesPanel.cs`):
  Valencina `kazakh-drift` rework; Rohan base top-bar D, `150` u snap (`RohanStandController.ForgivingTargetRadius`), `RohanTalents.DamageER` INT scaling; Lei Heng HP `2200 → 2000`.

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`,
  `Packages/packages-lock.json`, `Assets/Art/Heroes/billy_kid/*.fbx.meta`, and `ProjectSettings/`.

## Open threads, in order

1. Playtest **Illya F** (+35% dmg, +50% resource, +1 LVL capped at LVL 2, no item effect), **Hei** (hitbox 40, Q 14 s / alt default, W 15 s, E no wall-pass & 2.5 s invis, 3 daggers 8/6 s, R ring = max, G +1 W / 0.5× CD, 600 MS), and **Master Len**.
2. Playtest **Round 8/16 Duel Event**, **Bruno Bucciarati**, **Ricardo `RicardoTalents.StrictRules`**, and **4v4 FPS-spike pass** (F8).
3. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectiles).
4. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) WC3 VFX.
