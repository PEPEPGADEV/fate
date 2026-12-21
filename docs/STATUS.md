# Status

Snapshot of the project; history is in git. Last update: 2026-12-21.

## Where we are

Steps 1–7 done: 13 playable Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat, Billy the Kid
`Loadouts.Billy`, **Ricardo** `Loadouts.Ricardo` (`ItemId.RicardoRelic`, `StrictRulesPanel`, `TalentCatalog.RicardoTree`),
**Hei** `Loadouts.Hei` (`HeiDaggerNetwork`, `ItemId.HeiRelic`, `TalentCatalog.HeiTree`), **Bruno Bucciarati**
`Loadouts.Bruno` (`Loadouts.BrunoStand`, `ItemId.BrunoRelic`, `TalentCatalog.BrunoTree`), **Kishibe Rohan**
`Loadouts.Rohan` (`Loadouts.RohanStand`, `CommandBookPanel`, `ItemId.RohanRelic`, `TalentCatalog.RohanTree`),
**Valencina** `Loadouts.Valencina` (`ItemId.ValencinaRelic`, `TalentCatalog.ValencinaTree`, `TalentVisuals.ValencinaSwords.cs`), and
**Yoshikage Kira** `Loadouts.Kira` (`Loadouts.KiraStand`, `Loadouts.SheerHeartAttack`, `ItemId.KiraRelic`, `TalentCatalog.KiraTree`)) + sandbox
**Tohno Shiki** (`Loadouts.TohnoShiki`); all 13 playable Servants have 14-node custom emblem trees via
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

- **Kira combat, animation, VFX & audio overhaul** (`KiraR.cs`, `KiraT.cs`, `KiraD.cs`, `KiraExplosionVfx.cs`, `KiraRibbonTrail.cs`, `KiraWorldVfx.cs`, `KiraLoadoutView.cs`, `KiraRView.cs`, `KiraTView.cs`, `KiraAudioBank.cs`, `AbilityVisuals.Kira.cs`, `KiraTests.cs`):
  fixed sideways ASBR clips, `thumb_click` → `spa_05_hit_ed`, `btd_*` stubs + `hha_tie_adjust`; reworked `KiraT` into 3 strictly manual D/T directional-knockback blasts (zero auto-detonation, D/T HUD highlights) and `KiraR` («Шквал Killer Queen», purged Shibobobo) into a 10-hit forward-pushing Stand Rush (`spa_04_lp`, `0.22 s` synced `barrage_end` windup, preserved cast vector + packed cue dir, Heavy grounded 3D finisher blast); added 3D gold `KiraW` coin, `KiraRibbonSystem`, `Bubble.shader`, volumetric `KiraExplosionVfx`, and authentic ASBR audio.
- **Kira G (`KiraCombo`) 5-act 3D Cosmic Universe cinematic** (`KiraCombo.cs`, `KiraBtdCinematicView.cs`, `BtdCosmos.shader`, `BtdEyePortal.shader`):
  4.60 s global time-stop (`KiraBtdTimeStopModifier`), pre-cinematic T−4s rewind with temporal trails, and volumetric echoes/cataclysm.
- **Kira F (`Loadouts.SheerHeartAttack`) rework & VFX** (`KiraF.cs`, `KiraFView.cs`, `ShaBlast.shader`, `ShaReticle.shader`, `KiraFTests.cs`):
  targetable `UnitKind.Decoy` (`520` HP), rearm standoff, `Windup → Pouncing → Fuse → RecoilHop` jump cycle (`340` blast), punt/intercept/parry flip counterplay (`28%` left-hand slow), volumetric blast & ground reticles.
- **Pepsiman Race (`0.6.18`) & Kira talent emblem** (`PepsimanRaceState.cs`, `PatchNotesPanel.cs`, `kira_stand_emblem.png`, `TalentVisuals.Kira.cs`):
  Pepsiman `+200` MS, drop on `200` dmg / `3` s, throw `500` / `2` s CD, R13–15 zone fix; replaced Kira placeholder crest with `960×800` Killer Queen raster emblem (`RasterEmblemCompositor`, 14 parts).

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`,
  `Packages/packages-lock.json`, `Assets/Art/Heroes/billy_kid/*.fbx.meta`, and `ProjectSettings/`.

## Open threads, in order

1. Playtest **Illya F** (+35% dmg, +50% resource, +1 LVL capped at LVL 2, no item effect), **Hei** (hitbox 40, Q 14 s / alt default, W 15 s, E wall-pass Y1 & 2.5 s invis, 4 daggers 9/6 s, R ring = max, G +1 W / 0.5× CD, 600 MS), and **Master Len**.
2. Playtest **Round 8/16 Duel Event**, **Bruno Bucciarati**, **Ricardo `RicardoTalents.StrictRules`**, and **4v4 FPS-spike pass** (F8).
3. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectiles).
4. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) WC3 VFX.
