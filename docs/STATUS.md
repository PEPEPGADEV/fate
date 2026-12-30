# Status

Snapshot of the project; history is in git. Last update: 2026-12-30.

## Where we are

Steps 1–7 done (full subsystem map in `docs/ARCHITECTURE.md`; roster/items in `Loadouts`, `TalentCatalog`, `ItemCatalog`):
- **Roster**: 16 playable Servants (`Loadouts.PlayableHeroes`, incl. Tohno Shiki 6-node evolution tree and 15 relic-bearing Servants with 14-node custom emblem trees incl. **Hassan** `Loadouts.Hassan`) + sandbox-only **Ryougi Shiki** (`Loadouts.RyougiShiki`); 6 Masters & Command Seals (`Loadouts.PlayableMasters`, incl. Shirou stages 1–7 and Dark Sakura).
- **Map & Match**: batch-optimized Fuyuki + Winter theme (`Assets/Scenes/Fuyuki.unity`, `MapNavGrid`, `MapNavGrid.DynamicProps.cs`, `MapNightLight`), `RoundState` (5×3 capture zones, KOTH overtime/shrink, Grail boons, Round 8/16 `DuelState` incl. `DuelMode.Triad`, Round 10 Mansion, Round 12 `PepsimanRaceState`, Stage 5 `RoundEventId.AngraMainyu`), 13 Base Shop items & `BlackMarketState`.
- **Netcode, View & Tooling**: unified server-timeline 60 Hz sim / 30 Hz LZ4 snapshot netcode (`GameNet`, `ClientPrediction`, `RemoteInterpolation`, `ServerInputQueue`), lobby/draft + 3D stage/podium, Codex & rolling Patch Notes (`PatchNotesPanel`), FoW, 3-style UI Toolkit HUD, `HoverOutlineRenderFeature` (stencils/decals/Sumi-E/NoirAim), F10 dummy & hitboxes, FBX/VFX/MDX pipelines (`VmdlModelImporter`, `VfxPlayer`, `MdxInstance`), Windows delta launcher (`ReleasePublisherWindow`), and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-30)

- **Hassan G Delusional Illusion (`0.6.28`)** (`DelusionIllusionWorld.cs`, `HassanCombo.cs`, `HassanModifiers.cs`, `HassanDelusionFx.cs`, `HassanLoadoutView.cs`, `HassanAudio.cs`, `FbtMapCommon.hlsl`, `FbtHeroLighting.hlsl`, `MapSky.cs`, `DelusionDecay.shader`, `HoverOutlineRenderFeature.DelusionDecay.cs`, `Prediction.cs`, `GameNet.cs`, `HeroPanel.cs`, `RoundState.cs`, `HassanTests.cs`):
  3-phase Relic G Combo (`350 s` CD): Phase 1 silent `5 s` True Invisibility + `+300` MS (`650` uncapped) touch trigger; Phase 2 `5 s` possession (`Unit.PossessedByHeroId` / `Unit.PossessedAttackTeam`, all skills except G, shop `ItemId.PigBrick`/`ItemId.PigBrickPoint` only, hits only victim's allies, victim plays inside forked client-local `DelusionIllusionWorld` with a final `2.5 s` 3D map/building/hero-mesh/sky collapse + optical `DelusionDecay.shader` finish, `ICaptureZoneIsolationAbility` suspends capture zone & extends overtime in 1v1); Phase 3 behind-the-back Shaytan `SideComboCamera` heart-pierce (`6.80 × AGI` / `9.80 × AGI` 1v1 Pure + `100%` poison detonation + `0.35 s` stun).
- **Hassan Kit & Pepsiman Fix (`0.6.28`)** (`Loadouts.cs`, `HassanD.cs`, `HassanQ.cs`, `HassanW.cs`, `HassanE.cs`, `HassanF.cs`, `HassanT.cs`, `HassanR.cs`, `HassanTransplantFx.cs`, `PepsimanModifiers.cs`):
  16th playable Servant across 3 models (`hassan_s01.fbx`..`hassan_s03.fbx`), undispellable violet `Unit.PoisonedHealth` bar (`HassanPoisonModifier`), `HassanE` Cursed Transplant melee Shaytan stance (`HassanERecast`, poison-carving claws & LVL 2 `HassanQ` shotgun), `HassanF` wall/tree/building knife traps, `HassanR` Zabaniya Pure crush, `ItemId.HassanRelic`, `TalentCatalog.HassanTree`; Pepsiman's own hits no longer knock cans out.
- **Ryougi Shiki Skill VFX, AA VFX Removal & Ground Knives** (`RyougiShikiFx.cs`, `RyougiShikiKitFx.cs`, `RyougiShikiFxMeshes.cs`, `RyougiShikiVfxEngine.cs`, `RyougiShikiLoadoutView.cs`, `RyougiKnife.shader`, `RyougiGroundMarker.shader`, `RyougiShikiKitVfxAudit.cs`):
  upgraded Q/W/E/D/F/T/R combat feel & 15 m presence (HDR bloom crimson palette, full-sweep MDX without hard-kills, diagonal Q/E/F cleaves, wider W dash corridor & cone fade, stronger shakes, pickup AoE enemy hits, terrain floor-Y, sticky Q ricochet, R Thrust 1 hit-flash); removed AA slash VFX; reworked planted tantos (URP 2-pass ink, broadside orientation, anti-foreshortening, mirror-steel glint, calligraphic ground slit + ring).
- **Ryougi Shiki G Prototype & E Mid-Jump Throw** (`RyougiShikiG.cs`, `RyougiBoundaryArenaView.cs`, `RyougiBoundarySlashFx.cs`, `RyougiVoidAnime2D.shader`, `RyougiShikiE.cs`):
  sandbox G Reality Marble in `MapNavGrid.ZoneVoid` (panoramic `24°` MOBA split, 2D cel-and-ink `void_shiki.fbx` anime cut-in staging with side-profile Mystic Eyes & top-down space/earth cleave with reality shear); E `0.0` s backhop throwing mid-jump at `0.10` s.
- **Dark Sakura & Stage 5 Angra Mainyu (`0.6.26`–`0.6.27`)** (`AngraMainyuEventState.cs`, `SimulationMatch.AngraMainyu.cs`, `MasterDarkSakura.cs`, `DarkSakuraDevourView.cs`, `AngraMainyuEventView.cs`, `AngraCinematicOverlay.cs`):
  shared 5 stages starting at Stage 1 (`0 / 5k / 15k / 25k / 65k` × Sakura count; seals 5 → +1 on 2–4, +2 on 5 = 10), Stage 1–2 **Black Shadow** (`black_shadow.fbx`) -> Stage 3 **Dark Sakura**; **R Corpse Devour** -> **Grail Corruption**; Stage 5 PvPvE Black Grail (`RoundEventId.AngraMainyu`, 8 s cutscene, eclipse sky, F10 & Encyclopedia).
- **Len Snowstorm, Triad Scope/UI & Quickbuy (`0.6.26`)** (`MasterLen.Snowstorm.cs`, `DuelState.cs`, `PlayerInput.Triad.cs`, `TriadRolePanel.cs`, `TriadScopeOverlay.cs`, `EventEncyclopediaPanel.cs`, `ShopQuickBuyView.cs`):
  defers Snowstorm exit in combos; Triad Hands AWP scope + Head/Legs split; fixed Triad/Encyclopedia layout; Quickbuy (F5/F6); `>50%` skip vote.

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Packages/packages-lock.json`, `Assets/Art/Heroes/billy_kid/*.fbx.meta`, and `ProjectSettings/`.

## Open threads, in order

1. Playtest **Valencina `0.6.25`** (G music, bass and finale, Candela in overheat), **Illya F** (+35% dmg, +50% resource, +1 LVL capped at LVL 2, no item effect), **Hei** (hitbox 40, Q 14 s / alt default, W 15 s, E no wall-pass & 2.5 s invis, 3 daggers 8/6 s, R ring = max, G +1 W / 0.5× CD, 600 MS), and **Master Len**.
2. Playtest **Round 8/16 Duel Event**, **Bruno Bucciarati**, **Ricardo `RicardoTalents.StrictRules`**, and **4v4 FPS-spike pass** (F8).
3. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectiles).
4. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) WC3 VFX; playtest **Ryougi Shiki** kit & G visual prototype (`RyougiShikiG`, `RyougiBoundaryArenaView`) before final G combat mechanics.
