# Status

Snapshot of the project; history is in git. Last update: 2026-12-21.

## Where we are

Steps 1–7 done: 13 playable Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat, Billy the Kid
`Loadouts.Billy`, **Ricardo** `Loadouts.Ricardo` (`ItemId.RicardoRelic`, `StrictRulesPanel`, `TalentCatalog.RicardoTree`),
**Hei** `Loadouts.Hei` (`HeiDaggerNetwork`, `ItemId.HeiRelic`, `TalentCatalog.HeiTree`), **Bruno Bucciarati**
`Loadouts.Bruno` (`Loadouts.BrunoStand`, `ItemId.BrunoRelic`, `TalentCatalog.BrunoTree`), **Kishibe Rohan**
`Loadouts.Rohan` (`Loadouts.RohanStand`, `CommandBookPanel`, `ItemId.RohanRelic`, `TalentCatalog.RohanTree`),
**Valencina** `Loadouts.Valencina` (`ItemId.ValencinaRelic`, `TalentCatalog.ValencinaTree`, `TalentVisuals.ValencinaSwords.cs`), and
**Tohno Shiki** `Loadouts.TohnoShiki` — no personal relic, 6-node evolution tree `TalentCatalog.TohnoShikiTree`); 12 relic-bearing Servants have 14-node custom emblem trees via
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

- **Tohno Shiki / Nanaya release & HUD cleanup** (`Loadouts.cs`, `TohnoShikiD.cs`, `AbilityVisuals.TohnoShiki.cs`, `HudModifiers.cs`, `PatchNotesPanel.cs`, `TohnoSchizophreniaTests.cs`):
  promoted `Loadouts.TohnoShiki` to `Loadouts.PlayableHeroes` (no personal relic), disabled live Round 8 Void Trial & hid F10 schizophrenia/Void section, moved True Tohno passive into D Eyes tooltip, removed post-evolution HUD buffs, set `Hud/nanaya_d` on Pure Nanaya D.
- **Tohno Shiki R (`TohnoShikiR`) 17·Split VFX overhaul** (`TohnoShikiRView.cs`, `TohnoShikiLoadoutView.cs`, `UnitViews.Ikki.cs`, `HeroVisuals.cs`):
  extracted `TohnoShikiRView`; centered `slash_sb3`/`bbb`, pass-through ghosts + slash beam, chest-attached (`UnitViews.SpawnWc3ChestEffect`) sparks, Mystic Eyes accents, `YY-F3` glass/blood finish, frozen windup clones & `ViewClock.GlobalTimeScale` slow-mo fixes.
- **Tooltip layout & Tohno/Nanaya descriptions** (`DescriptionBlocks.cs`, `GameHud.uss`, `HeroPanel.MasterAndTooltips.cs`, `AbilityVisuals.TohnoShiki.cs`, `TalentVisuals.TohnoShiki.cs`, `CodexCatalog.cs`):
  `432 px` tooltip with dividers, fixed `\n` drops (`RohanStandController`), added `DescriptionBlocks.Builder.Section` / `DescriptionBlocks.Builder.RecastPoints`; rewrote Tohno/Nanaya ability/talent/Codex copy.
- **Tohno Shiki / Nanaya talents, Mystic Eyes, E run-up & Pure Nanaya awakening** (`TohnoShikiTalents.cs`, `TohnoShikiD.cs`, `TohnoShikiQ.cs`, `TohnoShikiE.cs`, `TohnoShikiCombo.cs`, `NanayaQ.cs`, `NanayaW.cs`, `NanayaE2.cs`, `PureNanayaAwakeningView.cs`, `NanayaKillVideoOverlay.cs`, `TohnoShikiTests.cs`):
  6-node Glasses/Knife tree (`TalentCatalog.TohnoShikiTree`), True Sight + TrueTohno unobstructed sight, +25/round vision restore, `TohnoShikiQ` LVL 2 (LVL 3 under Eyes), `Modifier.HealCeilingReduction` / `Unit.MaxHealableHealth`, Nanaya night-kill non-G refresh, `TohnoShikiE` run-up dash, `Q→E2`/`W→Q2` follow-ups, kill MP4, and `jo_fbt` QY_G awakening visual.

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`,
  `Packages/packages-lock.json`, `Assets/Art/Heroes/billy_kid/*.fbx.meta`, and `ProjectSettings/`.

## Open threads, in order

1. Playtest **Illya F** (+35% dmg, +50% resource, +1 LVL capped at LVL 2, no item effect), **Hei** (hitbox 40, Q 14 s / alt default, W 15 s, E no wall-pass & 2.5 s invis, 3 daggers 8/6 s, R ring = max, G +1 W / 0.5× CD, 600 MS), and **Master Len**.
2. Playtest **Round 8/16 Duel Event**, **Bruno Bucciarati**, **Ricardo `RicardoTalents.StrictRules`**, and **4v4 FPS-spike pass** (F8).
3. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectiles).
4. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) WC3 VFX.
