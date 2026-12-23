# Status

Snapshot of the project; history is in git. Last update: 2026-12-23.

## Where we are

Steps 1–7 done: 14 playable Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat, Billy the Kid
`Loadouts.Billy`, **Ricardo** `Loadouts.Ricardo` (`ItemId.RicardoRelic`, `StrictRulesPanel`, `TalentCatalog.RicardoTree`),
**Hei** `Loadouts.Hei` (`HeiDaggerNetwork`, `ItemId.HeiRelic`, `TalentCatalog.HeiTree`), **Bruno Bucciarati**
`Loadouts.Bruno` (`Loadouts.BrunoStand`, `ItemId.BrunoRelic`, `TalentCatalog.BrunoTree`), **Kishibe Rohan**
`Loadouts.Rohan` (`Loadouts.RohanStand`, `CommandBookPanel`, `ItemId.RohanRelic`, `TalentCatalog.RohanTree`),
**Valencina** `Loadouts.Valencina` (`ItemId.ValencinaRelic`, `TalentCatalog.ValencinaTree`, `TalentVisuals.ValencinaSwords.cs`),
**Tohno Shiki** `Loadouts.TohnoShiki` — no personal relic, 6-node evolution tree `TalentCatalog.TohnoShikiTree`, and
**Yoshikage Kira** `Loadouts.Kira` — `Loadouts.KiraStand`, `Loadouts.SheerHeartAttack`, `ItemId.KiraRelic`, `TalentCatalog.KiraTree`); 13 relic-bearing playable Servants have 14-node custom emblem trees via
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

## Last session (2026-12-23)

- **Satsujinki release prep & `origin/main` merge (`0.6.21`)** (`ViewRuntimeUtils.cs`, `TohnoQteActor.cs`, `TohnoQteArenaView.cs`, `UnitViews.Precache.cs`, `PatchNotesPanel.cs`, `PatchNotesPanel.Archive.cs`, `Modifier.cs`, `FollowCamera.cs`, `UnitViews.cs`):
  added `Resources.Load<Shader>` fallback in `ViewRuntimeUtils.ResolveShader` + Tohno shader precache for standalone builds, merged `origin/main` (playable `Loadouts.Kira` `0.6.19`, `0.6.20` Kira/Vespa/LeiHeng/Ricardo balance, 60 FPS `StartupIntroVideo`), archived `0.6.20`, and opened `0.6.21` for Satsujinki.
- **Tohno Schizophrenia tuning & Mansion Event disable** (`TohnoShikiD.cs`, `TohnoSchizophrenia.cs`, `TohnoSchizophreniaPlacement.cs`, `SimulationOrders.cs`, `TohnoSchizophreniaView.cs`, `LocalIllusionOverlay.cs`, `HudModifiers.cs`, `tohno_shiki_abilities.kv.txt`, `DuelEventTests.cs`, `TohnoSchizophreniaTests.cs`):
  Round 10 sets `TohnoShikiD.MansionEventReached`, disabling personal Schizophrenia visions/HUD/ticks; Fuyuki Big Bob spawns farther (`2800–4200 u`) and moves 35% slower (`0.65×` hop range), vision CD base is `40 s`, `TohnoSchizoKind.MirrorControls` inverts casts/aims/items, `+5 s` CD bonus is 1/round, Chairs cap `+5`, FakeGank bait `+3`.
- **Tohno Mansion Event fluid inferno & ally fog heartbeat echo** (`MansionCinemaFireBatch.cs`, `MansionCinemaFire.shader`, `TohnoMansionFireView.cs`, `TohnoMansionMovieFireRig.cs`, `TohnoMansionEventState.cs`, `SimulationMatch.TohnoMansion.cs`, `TohnoMansionHeartbeatView.cs`, `MansionHeartbeatEcho.shader`, `HoverOutlineRenderFeature.MysticEyes.cs`, `TohnoMansionEventView.cs`, `EventEncyclopediaCatalog.cs`):
  unified Event fire onto the Movie 1/2 Valve FumeFX fluid pipeline (6 batched layers, `_UseFow` True FoW gating) and added periodic enemy-only frozen FoW heartbeat echoes (`MansionHeartbeatPingSlot`, `2.60 s`).
- **Fuyuki building rift & sight-blocker fix** (`FuyukiNavBaker.cs`, `FuyukiNavBaker.Grid.cs`, `MapNavGrid.Buildings.cs`, `fuyuki.nav.bytes`, `TohnoShikiTests.cs`):
  merged eye-level wall strips (`120..180 u`) per mesh for `MapNavGrid.NavSightBlocked` and filled enclosed building interiors.

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`,
  `Packages/packages-lock.json`, `Assets/Art/Heroes/billy_kid/*.fbx.meta`, and `ProjectSettings/`.

## Open threads, in order

1. Playtest **Illya F** (+35% dmg, +50% resource, +1 LVL capped at LVL 2, no item effect), **Hei** (hitbox 40, Q 14 s / alt default, W 15 s, E no wall-pass & 2.5 s invis, 3 daggers 8/6 s, R ring = max, G +1 W / 0.5× CD, 600 MS), and **Master Len**.
2. Playtest **Round 8/16 Duel Event**, **Bruno Bucciarati**, **Ricardo `RicardoTalents.StrictRules`**, and **4v4 FPS-spike pass** (F8).
3. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectiles).
4. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) WC3 VFX.
