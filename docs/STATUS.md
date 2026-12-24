# Status

Snapshot of the project; history is in git. Last update: 2026-12-24.

## Where we are

Steps 1–7 done: 14 playable Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat, Billy the Kid
`Loadouts.Billy`, **Ricardo** `Loadouts.Ricardo` (`ItemId.RicardoRelic`, `StrictRulesPanel`, `TalentCatalog.RicardoTree`),
**Hei** `Loadouts.Hei` (`HeiDaggerNetwork`, `ItemId.HeiRelic`, `TalentCatalog.HeiTree`), **Bruno Bucciarati**
`Loadouts.Bruno` (`Loadouts.BrunoStand`, `ItemId.BrunoRelic`, `TalentCatalog.BrunoTree`), **Kishibe Rohan**
`Loadouts.Rohan` (`Loadouts.RohanStand`, `CommandBookPanel`, `ItemId.RohanRelic`, `TalentCatalog.RohanTree`),
**Valencina** `Loadouts.Valencina` (`ItemId.ValencinaRelic`, `TalentCatalog.ValencinaTree`, `TalentVisuals.ValencinaSwords.cs`),
**Tohno Shiki** `Loadouts.TohnoShiki` — no personal relic, 6-node evolution tree `TalentCatalog.TohnoShikiTree`,
**Yoshikage Kira** `Loadouts.Kira` — `Loadouts.KiraStand`, `Loadouts.SheerHeartAttack`, `ItemId.KiraRelic`, `TalentCatalog.KiraTree`) + sandbox-only **Okada Izo** `Loadouts.Okada` (`ItemId.OkadaRelic`, `TalentCatalog.OkadaTree`); 14 relic-bearing Servants have 14-node custom emblem trees via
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

## Last session (2026-12-24)

- **Pulled `origin/main` through `0.6.22`** (`4ac88049`): merged Satsujinki 3rd-route/Void Mansion/Round 10 fixes, `0.6.21` archive, Ricardo `RicardoTalents.TheMiddle` D cooldown (`28 → 50` s), and Master Len `LenSwap` range cap (`2000`) & telegraph visibility under local uncommitted work.
- **Billy the Kid Red 1 (`BillyTalents.FirstPerson`) balance nerfs** (`BillyQ.cs`, `BillyTalents.cs`, `SimulationProjectile.cs`, `SimulationState.cs`, `SimulationCombat.cs`, `SimulationClashes.cs`, `SimulationHits.cs`, `SimulationProps.cs`, `MetalBatD.cs`, `MetalBatF.cs`, `RohanStory.cs`, `RohanAllyModifiers.cs`, `FirstPersonAimOverlay.ReticleHud.cs`, `AbilityVisuals.Billy.cs`, `TalentVisuals.Billy.cs`, `PatchNotesPanel.cs`, `BillyTests.cs`):
  hard-locked FP LMB `BillyQ` to LVL 0 (`ProjectileParams.LevelLocked` + `Ability.EffectiveCombatLevel` = `0`), cut FP LMB damage −30% (`BillyTalents.FirstPersonQDamageMult` `0.60 → 0.42`), and lowered bhop speed caps (`500 → 450` revolver / `750 → 650` knife).
- **Kira W coin 4 s ground-age gate for enemy knockback & flight root** (`KiraContracts.cs`, `KiraW.cs`, `KiraD.cs`, `KiraWView.cs`, `kira_abilities.kv.txt`, `AbilityVisuals.Kira.cs`, `TalentVisuals.Kira.cs`, `CodexCatalog.cs`, `PatchNotesPanel.cs`, `KiraTests.cs`, `KiraFTests.cs`):
  added `KiraMine.GroundAge` (snapshot-serialized) and `KiraW.CoinKnockbackDelay` (`4.0` s) so `KiraMineKind.Coin` blasts only knock back/root enemies after `4` s on the ground; damage, Heat Mark, and self Blast Jump stay immediate.
- **Okada Izo (`Loadouts.Okada`, `0.6.22`)** (`Assets/Fbt/Core/Heroes/Okada/`, `OkadaLoadoutView.cs`, `OkadaVfxEngine.cs`, `OkadaCloneRig.cs`, `PatchNotesPanel.cs`, `OkadaTests.cs`):
  Q returns to origin on whiff and passes `360` u through hit target; W decoy matches E `OkadaIaidoStanceModifier` (charge up to `+75%` dmg); F Hitokiri Pincers; T `380` u 3D slash dome; D parry uses `ParryKind.ReflectProjectiles` (stops dashes via `DashEnd.Blocked`, reflects projectiles back, intercepts unit-target casts, `0.35` s close-range melee channel stagger); trimmed HDR VFX + ground-clipping fix; audited `AbilityMimicKind` across all 15 heroes.

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`,
  `Packages/packages-lock.json`, `Assets/Art/Heroes/billy_kid/*.fbx.meta`, and `ProjectSettings/`.

## Open threads, in order

1. Playtest **Illya F** (+35% dmg, +50% resource, +1 LVL capped at LVL 2, no item effect), **Hei** (hitbox 40, Q 14 s / alt default, W 15 s, E no wall-pass & 2.5 s invis, 3 daggers 8/6 s, R ring = max, G +1 W / 0.5× CD, 600 MS), and **Master Len**.
2. Playtest **Round 8/16 Duel Event**, **Bruno Bucciarati**, **Ricardo `RicardoTalents.StrictRules`**, and **4v4 FPS-spike pass** (F8).
3. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectiles).
4. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) WC3 VFX.
