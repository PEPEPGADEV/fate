# Status

Snapshot of the project; history is in git. Last update: 2026-12-25.

## Where we are

Steps 1–7 done: 15 playable Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat, Billy the Kid
`Loadouts.Billy`, **Ricardo** `Loadouts.Ricardo` (`ItemId.RicardoRelic`, `StrictRulesPanel`, `TalentCatalog.RicardoTree`),
**Hei** `Loadouts.Hei` (`HeiDaggerNetwork`, `ItemId.HeiRelic`, `TalentCatalog.HeiTree`), **Bruno Bucciarati**
`Loadouts.Bruno` (`Loadouts.BrunoStand`, `ItemId.BrunoRelic`, `TalentCatalog.BrunoTree`), **Kishibe Rohan**
`Loadouts.Rohan` (`Loadouts.RohanStand`, `CommandBookPanel`, `ItemId.RohanRelic`, `TalentCatalog.RohanTree`),
**Valencina** `Loadouts.Valencina` (`ItemId.ValencinaRelic`, `TalentCatalog.ValencinaTree`, `TalentVisuals.ValencinaSwords.cs`),
**Tohno Shiki** `Loadouts.TohnoShiki` — no personal relic, 6-node evolution tree `TalentCatalog.TohnoShikiTree`,
**Yoshikage Kira** `Loadouts.Kira` — `Loadouts.KiraStand`, `Loadouts.SheerHeartAttack`, `ItemId.KiraRelic`, `TalentCatalog.KiraTree`,
**Okada Izo** `Loadouts.Okada` — `ItemId.OkadaRelic`, `TalentCatalog.OkadaTree`); 14 relic-bearing Servants have 14-node custom emblem trees via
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

## Last session (2026-12-25)

- **Len Snowstorm Death Fog Fix & Dead Ally Spectating** (`FogOfWarView.cs`, `LenSnowArenaView.cs`, `MapWorld.cs`, `FollowCamera.cs`, `PlayerInput.cs`, `DuelTopBar.cs`, `UnitViews.cs`):
  tied Snow FoW/atmosphere strictly to `MapWorld.ShownZone` (instant `LenSnowArenaView.OnZoneLeft` + `MapSky.ReapplyBackdropToCamera`, fixing lingering frost fog in Fuyuki after dying in Len's realm); dead players can LMB-click an alive ally's `DuelTopBar` card to spectate them into/out of `MapNavGrid.ZoneSnow` (`FollowCamera.SpectateUnit`).
- **Kira T Air-Juggle, SHA Burst Flip & BTD Cut (`0.6.25`)** (`KiraT.cs`, `Dash.cs`, `KiraF.cs`, `KiraTalents.cs`, `KiraCombo.cs`, `KiraBtdCinematicView.cs`):
  `KiraT` window `5.0 → 3.0` s (`window_refresh_duration` `2.5` s), `min_blast_interval` `0.0` s, continuous `KnockbackState.StartHeight` air-juggling; `KiraTalents.NoWeaknesses` SHA flips at `≥ 200` dmg / `2.0` s; `KiraCombo` cinematic cut to `13.20` s (Scene 1 straight into eye, re-synced `KiraAudioBank.VoiceBtdCut`/`KiraAudioBank.SfxBtdCutSe`).
- **Metal Bat Q, Bowling & Props Buff (`0.6.25`)** (`metal_bat_abilities.kv.txt`, `MetalBatQ.cs`, `MetalBatD.cs`, `MetalBatD.Props.cs`, `MetalBatTalents.cs`):
  Q CD `7.0 → 6.0` s (`5.5 → 4.5` s w/ `MetalBatTalents.Technicality`); `+15%` damage to Q (`1.38`/`1.73 × STR`, Heavy Ball `+0.52`), bowling (`0.86 × STR`), and launched objects (`0.69–0.86 × STR`, Tree `1.25×`, Car `1.43×`).
- **Bleed, Lei Heng, Rohan & Bruno Balance (`0.6.25`)** (`BleedModifier.cs`, `LeiHengModifiers.cs`, `RohanModifiers.cs`, `BrunoD.cs`, `BrunoW.cs`, `GameSettings.cs`):
  `VespaBleedModifier` cap `10 → 20` (`-40%` dmg/stack), Ricardo bleed restored, Vespa burst `0.75`; `LeiHengPassiveStatsModifier.CanLowerLevelToZero`; `RohanWrittenRuleModifier.SeenByCaster`; Bruno ~10% nerf, `F → W/E` `210`/`200`, `BrunoW.MaxRides` (`2`), `W → Q` kick stun removed, `BrunoT.SlamStunDuration` `0.70 → 0.20` s, `GameSettings.GroundTrackInteractByAttackClick`.
- **Round 12 Pepsiman Breach & Okada Izo (`0.6.25`)** (`PepsimanRaceState`, `SimulationMatch.Pepsiman.cs`, `PepsimanUnitView`, `Loadouts.cs`, `OkadaCombo.cs`, `OkadaTalents.cs`, `OkadaLoadoutView.cs`):
  neutral Pepsiman emerges at `30` s (`AutoTriggerEnabled = true` in 2v2+, 4 machines, `ItemId.BigPepsiCan` MVP); promoted `Loadouts.Okada` to `Loadouts.PlayableHeroes` (15th Servant) with FGO standoff G duel, 14 talents, and Manslayer resource.

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`,
  `Packages/packages-lock.json`, `Assets/Art/Heroes/billy_kid/*.fbx.meta`, and `ProjectSettings/`.

## Open threads, in order

1. Playtest **Illya F** (+35% dmg, +50% resource, +1 LVL capped at LVL 2, no item effect), **Hei** (hitbox 40, Q 14 s / alt default, W 15 s, E no wall-pass & 2.5 s invis, 3 daggers 8/6 s, R ring = max, G +1 W / 0.5× CD, 600 MS), and **Master Len**.
2. Playtest **Round 8/16 Duel Event**, **Bruno Bucciarati**, **Ricardo `RicardoTalents.StrictRules`**, and **4v4 FPS-spike pass** (F8).
3. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectiles).
4. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) WC3 VFX.
