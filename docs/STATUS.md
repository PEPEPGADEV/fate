# Status

Snapshot of the project; history is in git. Last update: 2026-12-31.

## Where we are

Steps 1–7 done (full subsystem map in `docs/ARCHITECTURE.md`; roster/items in `Loadouts`, `TalentCatalog`, `ItemCatalog`):
- **Roster**: 16 playable Servants (`Loadouts.PlayableHeroes`, incl. Tohno Shiki 6-node evolution tree and 15 relic-bearing Servants with 14-node custom emblem trees incl. **Hassan** `Loadouts.Hassan`) + sandbox-only **Ryougi Shiki** (`Loadouts.RyougiShiki`); 6 Masters & Command Seals (`Loadouts.PlayableMasters`, incl. Shirou stages 1–7 and Dark Sakura).
- **Map & Match**: batch-optimized Fuyuki + Winter theme (`Assets/Scenes/Fuyuki.unity`, `MapNavGrid`, `MapNavGrid.DynamicProps.cs`, `MapNightLight`), `RoundState` (5×3 capture zones, KOTH overtime/shrink, Grail boons, Round 8/16 `DuelState` incl. `DuelMode.Triad`, Round 10 Mansion, Round 12 `PepsimanRaceState`, Stage 5 `RoundEventId.AngraMainyu`), 13 Base Shop items & `BlackMarketState`.
- **Netcode, View & Tooling**: unified server-timeline 60 Hz sim / 30 Hz LZ4 snapshot netcode (`GameNet`, `ClientPrediction`, `RemoteInterpolation`, `ServerInputQueue`), lobby/draft + 3D stage/podium, Codex & rolling Patch Notes (`PatchNotesPanel`), FoW, 3-style UI Toolkit HUD, `HoverOutlineRenderFeature` (stencils/decals/Sumi-E/NoirAim), F10 dummy & hitboxes, FBX/VFX/MDX pipelines (`VmdlModelImporter`, `VfxPlayer`, `MdxInstance`), Windows delta launcher (`ReleasePublisherWindow`), and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-31)

- **Patch `0.6.29` Balance, Overtime, Pepsiman & HUD Polish** (`RoundState.cs`, `SimulationMatch.cs`, `SimulationMatch.Pepsiman.cs`, `PepsimanRaceOverlayView.cs`, `ValencinaD.cs`, `ValencinaE.cs`, `RhythmScale.cs`, `RhythmBar.cs`, `KiraF.cs`, `KiraCombo.cs`, `HassanQ.cs`, `HassanW.cs`, `HassanE.cs`, `HassanR.cs`, `HassanCombo.cs`, `DuelMerchantPanel.cs`, `UnitBars.Badges.cs`, `PatchNotesPanel.cs`):
  - **Overtime & Pepsiman**: capture-zone return fuse widened `1.5 → 3.5 s` (tapering to `1.75 s` over `20–40 s`) with a `3 s` pre-0:00 entry buffer, HUD fuse bar & pulsing ring; fixed team-wipe round finish during Pepsiman Race and shifted Pepsiman banner below round banners.
  - **Valencina**: RTT compensation for remote-client rhythm chain windups and G1–G3 hit-stun bridge, instant local needle/flash feedback on `RhythmBar`, and no late-input `-3` Eye penalty on `ValencinaE`.
  - **Kira**: `KiraTalents.NoWeaknesses` heat radius bonus `130 → 100` (max `440`); `KiraF` Safety Lock handling allows deploy/recall and checks manual command area from SHA (and blocks harm when Safety Lock hits SHA); `KiraCombo` window `8 → 10 s` and accomplice blast `30% → 50%` max HP.
  - **Hassan**: HP `1650 → 1500`, W range `1000 → 800` (+100 talent), Q multi-hit fan falloff (`40%` dmg / `25%` poison) & LVL split (Q/D LVL 0, W-Q/F LVL 1, E-Q LVL 2), E/E2 & R damage nerfs, Q no longer cuts AA animation, and `HassanCombo` grants `0.5 s` post-combo invulnerability + `3 s` ground-trap trigger immunity (`Unit.IgnoresGroundObjectTriggers`).
- **Hassan G Delusional Illusion (`0.6.28`)** (`DelusionIllusionWorld.cs`, `HassanCombo.cs`, `HassanModifiers.cs`, `HassanDelusionFx.cs`, `HassanLoadoutView.cs`, `DelusionDecay.shader`, `HoverOutlineRenderFeature.DelusionDecay.cs`, `HassanTests.cs`):
  3-phase Relic G Combo (`350 s` CD): Phase 1 silent `5 s` True Invisibility touch trigger; Phase 2 `5 s` possession (`Unit.PossessedByHeroId` / `Unit.PossessedAttackTeam`, forked client-local `DelusionIllusionWorld` with 3D world/sky collapse + `DelusionDecay.shader`, `ICaptureZoneIsolationAbility`); Phase 3 `SideComboCamera` heart-pierce (`6.80 × AGI` / `9.80 × AGI` 1v1 Pure + `100%` poison detonation).
- **Hassan Kit & Pepsiman Fix (`0.6.28`)** (`Loadouts.cs`, `HassanD.cs`, `HassanQ.cs`, `HassanW.cs`, `HassanE.cs`, `HassanF.cs`, `HassanT.cs`, `HassanR.cs`, `PepsimanModifiers.cs`):
  16th playable Servant (`hassan_s01.fbx`..`hassan_s03.fbx`), undispellable `Unit.PoisonedHealth` (`HassanPoisonModifier`), `HassanE` melee Shaytan stance (`HassanERecast`), `HassanF` wall/prop traps, `HassanR` Zabaniya, `ItemId.HassanRelic`, `TalentCatalog.HassanTree`; Pepsiman's own hits no longer knock cans out.
- **Ryougi Shiki VFX & G Prototype** (`RyougiShikiFx.cs`, `RyougiShikiKitFx.cs`, `RyougiShikiG.cs`, `RyougiBoundaryArenaView.cs`, `RyougiKnife.shader`):
  upgraded Q/W/E/D/F/T/R combat feel & planted tantos; removed AA slash VFX; sandbox G Reality Marble in `MapNavGrid.ZoneVoid`.
- **Dark Sakura & Stage 5 Angra Mainyu (`0.6.26`–`0.6.27`)** (`AngraMainyuEventState.cs`, `SimulationMatch.AngraMainyu.cs`, `MasterDarkSakura.cs`, `AngraMainyuEventView.cs`):
  shared 5 stages, Black Shadow -> Dark Sakura, R Corpse Devour -> Grail Corruption, Stage 5 PvPvE Black Grail (`RoundEventId.AngraMainyu`).

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Packages/packages-lock.json`, `Assets/Art/Heroes/billy_kid/*.fbx.meta`, and `ProjectSettings/`.

## Open threads, in order

1. Playtest **Valencina `0.6.25`** (G music, bass and finale, Candela in overheat), **Illya F** (+35% dmg, +50% resource, +1 LVL capped at LVL 2, no item effect), **Hei** (hitbox 40, Q 14 s / alt default, W 15 s, E no wall-pass & 2.5 s invis, 3 daggers 8/6 s, R ring = max, G +1 W / 0.5× CD, 600 MS), and **Master Len**.
2. Playtest **Round 8/16 Duel Event**, **Bruno Bucciarati**, **Ricardo `RicardoTalents.StrictRules`**, and **4v4 FPS-spike pass** (F8).
3. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectiles).
4. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) WC3 VFX; playtest **Ryougi Shiki** kit & G visual prototype (`RyougiShikiG`, `RyougiBoundaryArenaView`) before final G combat mechanics.
