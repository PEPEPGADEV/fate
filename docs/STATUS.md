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

- **Valencina playtest fixes & rework (`kazakh-drift`)** (`valencina_abilities.kv.txt`, `ValencinaD.cs`, `ValencinaW.cs`,
  `ValencinaF.cs`, `ValencinaG.cs`, `ValencinaTalents.cs`, `ValencinaLoadoutView.cs`, `AbilityRoles.cs`):
  removed drum, Foresight, T, and the unused dash target filter; folded hunt bonus into G (eye + AF scaling), W2 aims toward cursor & both W pass walls, free W after E auto-aims attacker, F continues on miss, mistakes cost eye only near visible enemies (`ValencinaD.InFight`), basic attack 4× weaker without statuses, Contrappunto reads whole strike, new whites `ValencinaTalents.Incendiary` & `ValencinaTalents.BorrowedBeat`.
- **Rohan D top-bar, 150 u snap & `RohanTalents.DamageER` (`0.6.18`)** (`RohanStand.cs`, `RohanTalents.cs`, `RohanE.cs`, `RohanPaperStack.cs`, `RohanR.cs`, `PatchNotesPanel.cs`, `RohanTalentsTests.cs`):
  base top-bar D (15 s global through fog on enemies, then visible in range; allies/self with `RohanTalents.BeneficialArt`), `150` u snap (`RohanStandController.ForgivingTargetRadius`), `RohanTalents.DamageER` switched from +20% to INT scaling (`+0.6` E, `+0.2`/`+0.6`/`+0.44` Paper Stack, `+0.4` R); Lei Heng base HP `2200 → 2000` (`lei_heng.kv.txt`).
- **Tohno vs Nanaya Last Arc movie** (`TohnoQteTrial.cs`, `TohnoShikiD.cs`, `QteTrialOverlay.cs`, `TohnoNanayaOpenerRig.cs`, `PureNanayaGComboView.cs`, `TohnoQteArenaView.cs`, `TohnoQteDirectorView.cs`, `TohnoLastArcMovieChoreography.cs`, `TohnoLastArcCanvas.shader`, `TohnoShikiTests.cs`):
  added `TohnoQteOpponent.TohnoLastArcMovie` (`12.20` s + `0.45` s fade, zero QTE prompts/rings, F10 preset `Мувик: Тоно vs Наная`).
- **Token-budget & rule hygiene** (`AGENTS.md`, `.agents/rules/*.md`, `.agents/skills/handoff/SKILL.md`):
  compact `rg` search & filtered `git status`, `unityMCP` arg cheat sheet (no schema re-reads / `editor/state` polling),
  `Model="flash"` for `research` subagents, contact-sheet PNG cap, layer rules switched to `trigger: manual` and `local-visual` to `model_decision`.
- **Ilyasviel F rework & Hei balance (`0.6.18`)** (`ilyasviel.kv.txt`, `hei.kv.txt`, `hei_abilities.kv.txt`, `Modifier.cs`,
  `SimulationCombat.cs`, `HeiTalents.cs`, `HeiQ.cs`, `HeiW.cs`, `HeiE.cs`, `HeiD.cs`, `HeiR.cs`, `HeiCombo.cs`, `PatchNotesPanel.cs`):
  Illya F `+15%/+35%` dmg, `+50%` resource, `+1` LVL capped at `IlyasvielBlessingModifier.UpgradedLevelCap` (`2`), no item scaling;
  Hei `Unit.HullRadius` `40`, Q `14` s / `HeiQ.TargetsProps` `false`, W `15` s, E wall-pass Y1 & `2.5` s invis (`+2` s max), `4` daggers (`9`/`6` s), G `+1` W / `0.5×` CD, surge `600` MS, `HeiTAirDrop` `3.50×`/`0.20×`.

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`,
  `Packages/packages-lock.json`, `Assets/Art/Heroes/billy_kid/*.fbx.meta`, and `ProjectSettings/`.

## Open threads, in order

1. Playtest **Illya F** (+35% dmg, +50% resource, +1 LVL capped at LVL 2, no item effect), **Hei** (hitbox 40, Q 14 s / alt default, W 15 s, E wall-pass Y1 & 2.5 s invis, 4 daggers 9/6 s, R ring = max, G +1 W / 0.5× CD, 600 MS), and **Master Len**.
2. Playtest **Round 8/16 Duel Event**, **Bruno Bucciarati**, **Ricardo `RicardoTalents.StrictRules`**, and **4v4 FPS-spike pass** (F8).
3. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectiles).
4. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) WC3 VFX.
