# Status

Snapshot of the project; history is in git. Last update: 2026-12-14.

## Where we are

Steps 1–7 done: all 9 playable Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat, Billy the Kid
`Loadouts.Billy`, **Ricardo** `Loadouts.Ricardo` with `ItemId.RicardoRelic`, `StrictRulesPanel` & custom
`TalentCatalog.RicardoTree`, and **Hei** `Loadouts.Hei` with full `Q W E D F R T G` kit, `HeiDaggerNetwork`,
`ItemId.HeiRelic` & porcelain-mask `TalentCatalog.HeiTree`; all 9 Servants have 14-node custom emblem talent trees
via `TalentCatalog`/`TalentTreePanel`/`TalentVisual`), batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`,
`FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`, `MapPropViews`, `CaptureZoneEditorWindow`, `MapNightLight`),
5 Masters & Seals (`Loadouts`, incl. Emiya Shirou stages 1–6), Rounds & Economy (`RoundState` 5×3 capture zones +
KOTH overtime/shrink, Grail 3 boons, Relics, `Simulation.Rematch`, 14 Base Shop items incl. `ItemId.Kaleidoscope`,
`ItemId.Squash`, `ItemId.DustOfAppearance`, `ItemId.TeterivBeer` & `ItemId.DoomShroom`, ward stock pools,
`BlackMarketState` incl. `ItemId.BlinkDagger`, `ItemId.Contract` & `ItemId.CraftBeer`), unified server-timeline 60 Hz
netcode (`GameNet`, `ClientPrediction`, `RemoteInterpolation`, `ServerInputQueue`), lobby/draft + 3D stage & podium
(`MatchMenu`, `LobbyStagePreview`, `MatchPodiumStage`), Codex & Patch Notes (`CodexPanel`, `PatchNotesPanel`,
`PatchNotesPanel.Archive.cs`, `DescriptionBlocks`), fog of war (`FogOfWarView`), 3-style HUD (`HudStyleEngine`,
`HeroPanel`, `DuelTopBar`, `ScoreboardPanel`, `HudMinimap`, `UnitBars`, `UnitBars.AmmoDrum.cs`, `UnitBars.RoundRule.cs`,
`FirstPersonAimOverlay`, `PlayerInput`, `ContractTargetPanel`, `StrictRulesPanel`), outline/decals/Sumi-E/NoirAim
(`HoverOutlineRenderFeature`, `HoverOutlineRenderFeature.NoirAim.cs`, `Assets/Fbt/View/Resources/NoirAim.shader`,
`Assets/Fbt/View/Resources/HeroTranslucent.shader`, `GameCursor`), F10 dummy (`TrainingDummyState`,
`GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), FBX/VFX/MDX pipelines (`VmdlModelImporter`, `BillyFpsImporter`,
`VfxPlayer`, `MdxInstance`, `VfxCatalogGenerator`, `UnitViews.Bisection.cs`), Windows delta launcher
(`ReleasePublisherWindow`), and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-14)

- **Ricardo balance, Strict Rules violator portrait & interrupt-safety audit** (`ricardo_abilities.kv.txt`, `RicardoQ.cs`,
  `RicardoW.cs`, `RicardoE.cs`, `RicardoF.cs`, `RicardoR.cs`, `RicardoT.cs`, `RicardoCombo.cs`, `StrictRulesPanel.cs`,
  `AbilityVisuals.Ricardo.cs`, `CodexCatalog.cs`, `PatchNotesPanel.cs`, `RicardoTests.cs`):
  cut `RicardoT` damage 20% (`3.68 / +1.28 × STR`) and cast shield to LVL 1 (LVL 2 at `10` stacks, stun-immune while
  intact); lowered `RicardoD.MarkDuration` `25 → 10` s; removed `RicardoF` marked CD reset and gated F / `RicardoDFamily`
  counter proc on `> 100` received damage; Q/E stun strictly on wall slam; cut `RicardoCombo` G multipliers ~25%;
  10-stack counter T slams in place (no teleport, halts non-combo dashes); added violator portrait to `StrictRulesPanel`,
  fixed main-menu 9-Servant dock overlap (`GameHud.uss`) and unfair interrupts across `RicardoF`/`RicardoR`/`RicardoW`/`RicardoE`.
- **Squash 5000 price & Hei balance tuning** (`squash.kv.txt`, `Items.cs`, `hei_abilities.kv.txt`, `HeiTalents.cs`,
  `HeiQ.cs`, `HeiW.cs`, `HeiW.Tow.cs`, `HeiW.SpinThrow.cs`, `HeiE.cs`, `HeiF.cs`, `HeiT.cs`, `HeiR.cs`, `HeiCombo.cs`,
  `HeiDaggerNetwork.cs`, `HeiModifiers.cs`, `Modifier.cs`, `Ability.cs`, `SimulationCombat.cs`, `AbilityVisuals.Hei.cs`,
  `TalentVisuals.Hei.cs`, `HudModifiers.Hei.cs`, `CodexCatalog.cs`, `PatchNotesPanel.cs`, `SquashTests.cs`,
  `HeiComboTests.cs`, `HeiDaggerHoverTests.cs`):
  raised `ItemId.Squash` cost to `5000`; lowered all Hei AGI damage scales by ~15%; raised `HeiCombo.EnemyVisionCap`
  `500 → 650` u and replaced G prop micro-stuns with an `80%` (`0.85` s) slow (`HeiComboPropSlowModifier`); wired
  `Ability.OnEnemyDispelled` so basic dispels cancel targeted Yellow 3 `HeiR` and active Red 1 `HeiR.ShadowBursting`;
  raised airborne W dagger throw multiplier `HeiTalents.DaggerAirThrowRangeMultiplier` `1.20 → 1.55` (`1178` / `1364` u).
- **Hei porcelain-mask talent tree & playable release** (`Loadouts.cs`, `Talents.cs`, `TalentVisuals.cs`,
  `TalentVisuals.Hei.cs`, `HeiW.Anchor.cs`, `UnitViews.HeiCombo.cs`, `HeroVisuals.cs`, `TalentPresentationTests.cs`):
  promoted `Loadouts.Hei` into `Loadouts.PlayableHeroes`, added 3D visible-only `HeiCombo` music, W damage `HeiGrappleState.StunFall`,
  and sculpted the 14-zone `Painter2D` porcelain mask emblem (`8` White outer plates, `4` Yellow inner plates + cobalt
  bolt/fang, `2` Red almond eyes).

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`,
  `Packages/packages-lock.json`, and `ProjectSettings/`.

## Open threads, in order

1. 2-player MPPM feel & Fog-of-War check of **Hei** (playable draft/Codex, spatial 3D combo music, W damage stun-fall,
   night vision cap, Fake Death, Red 1 shadow), **Ricardo** (W/T/G feel, Strict Rules banner/A-blink, OST) & **Billy the Kid** (Red 1 FPS 3D jumps, Red 2 Quickdraw, FPS Master/Len).
2. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectile smoothness).
3. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) placeholder WC3 VFX.
