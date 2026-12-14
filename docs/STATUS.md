# Status

Snapshot of the project; history is in git. Last update: 2026-12-14.

## Where we are

Steps 1–7 done: all 9 playable Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat, Billy the Kid
`Loadouts.Billy`, **Ricardo** `Loadouts.Ricardo` with `ItemId.RicardoRelic`, `StrictRulesPanel` & custom
`TalentCatalog.RicardoTree`, and **Hei** `Loadouts.Hei` with full `Q W E D F R T G` kit, `HeiDaggerNetwork`,
`ItemId.HeiRelic` & porcelain-mask `TalentCatalog.HeiTree`; all 9 Servants have 14-node custom emblem talent trees
via `TalentCatalog`/`TalentTreePanel`/`TalentVisual`), batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`,
`FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`, `MapPropViews`, `CaptureZoneEditorWindow`, `MapNightLight`),
5 Masters & Seals (`Loadouts`, incl. Emiya Shirou stages 1–7 with LVL 1 swords & +10% stats/−10% CDR), Rounds & Economy
(`RoundState` 5×3 capture zones + KOTH overtime/shrink, Grail 3 boons, Relics, `Simulation.Rematch`, 13 Base Shop items
incl. `ItemId.Kaleidoscope`, `ItemId.DustOfAppearance`, `ItemId.TeterivBeer` & `ItemId.DoomShroom`, ward stock pools,
`BlackMarketState` incl. `ItemId.Squash`, `ItemId.BlinkDagger`, `ItemId.Contract` & `ItemId.CraftBeer`), unified
server-timeline 60 Hz netcode (`GameNet`, `ClientPrediction`, `RemoteInterpolation`, `ServerInputQueue`), lobby/draft +
3D stage & podium (`MatchMenu`, `LobbyStagePreview`, `MatchPodiumStage`), Codex & Patch Notes (`CodexPanel`,
`PatchNotesPanel`, `PatchNotesPanel.Archive.cs`, `DescriptionBlocks`), fog of war (`FogOfWarView`), 3-style HUD
(`HudStyleEngine`, `HeroPanel`, `DuelTopBar`, `ScoreboardPanel`, `HudMinimap`, `UnitBars`, `UnitBars.AmmoDrum.cs`,
`UnitBars.RoundRule.cs`, `FirstPersonAimOverlay`, `PlayerInput`, `ContractTargetPanel`, `StrictRulesPanel`),
outline/decals/Sumi-E/NoirAim (`HoverOutlineRenderFeature`, `HoverOutlineRenderFeature.NoirAim.cs`,
`Assets/Fbt/View/Resources/NoirAim.shader`, `Assets/Fbt/View/Resources/HeroTranslucent.shader`, `GameCursor`), F10 dummy
(`TrainingDummyState`, `GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), FBX/VFX/MDX pipelines (`VmdlModelImporter`,
`BillyFpsImporter`, `VfxPlayer`, `MdxInstance`, `VfxCatalogGenerator`, `UnitViews.Bisection.cs`), Windows delta launcher
(`ReleasePublisherWindow`), and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-14)

- **Hei Red 1 (`HeiTalents.ShadowInfiltration`), dagger prop electrification & F/T trail refresh** (`Ability.cs`, `Dash.cs`, `SimulationDash.cs`, `HeiTalents.cs`, `HeiDaggerNetwork.Props.cs`, `HeiF.cs`, `HeiT.cs`, `HeiR.cs`, `HeiR.Shadow.cs`, `UnitViews.HeiR.cs`, `UnitViews.HeiShadowEnter.cs`, `UnitViews.HeiDaggerHover.cs`, `UnitViews.HeiPropElectric.cs`, `AbilityVisuals.Hei.cs`, `TalentVisuals.Hei.cs`, `PatchNotesPanel.cs`, `HeiReworkTests.cs`):
  shadow charges an ally-only `250 → 2000` u field launching up to 24 conductive props; Red 1 R scatters the 6-dagger ring across AoE, targeted, and shadow burst R; airborne W → Shadow R dissolves smoothly in mid-air (5 s cap); daggers electrify conductive props; `HeiF` flies wire-free; `HeiF` & `HeiT` refresh range/time along dagger trails (anti-pile, 1× `+25%` dmg); removed Zenitsu voice clips from Hei audio.
- **CraftBeer Blue tier & Master Shirou crafting/F nerfs** (`BlackMarketState.cs`, `craft_beer.kv.txt`, `shiro.kv.txt`,
  `MasterShiro.cs`, `MasterShiroBarrage.cs`, `Items.cs`, `SimulationMatch.cs`, `SimulationMasters.cs`,
  `SimulationItems.cs`, `SimEvent.cs`, `SimulationState.cs`, `PredictedEventFilter.cs`, `UnitViews.Events.cs`,
  `ShiroProjectionPanel.cs`, `HeroPanel.MasterAndTooltips.cs`, `CodexPanel.Items.cs`, `AbilityVisuals.Masters.cs`):
  moved `ItemId.CraftBeer` (`2000` g base) to `BlackMarketTier.Blue` (`1500` g start, projection forbidden); gated Black Market
  projection on `Unit.MasterUpgraded`; projected usable BM items (`ItemId.DanteClock`, etc.) break after 1 use via
  `SimEventKind.ItemBroken` with shatter SFX; nerfed `ShiroSwordBarrage` CD `20 → 25` s & orbit regen `3 → 5` s.
- **Ricardo balance, Strict Rules violator portrait & interrupt-safety audit** (`ricardo_abilities.kv.txt`, `RicardoQ.cs`,
  `RicardoW.cs`, `RicardoE.cs`, `RicardoF.cs`, `RicardoR.cs`, `RicardoT.cs`, `RicardoCombo.cs`, `StrictRulesPanel.cs`,
  `AbilityVisuals.Ricardo.cs`, `CodexCatalog.cs`, `PatchNotesPanel.cs`, `RicardoTests.cs`):
  cut `RicardoT` dmg 20% and shield to LVL 1 (LVL 2 at 10 stacks); lowered `RicardoD.MarkDuration` `25 → 10` s; Q/E stun
  strictly on wall slam; cut `RicardoCombo` G ~25%; in-place 10-stack counter T + violator portrait & interrupt audit.

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`,
  `Packages/packages-lock.json`, and `ProjectSettings/`.

## Open threads, in order

1. Playtest & feel check of **Hei** (Red 1 shadow electric charge up to 2000 u + flying conductive props, W → Shadow R
   5 s cap, Q through walls & surviving W landing, W elevation targeting, combined audio), **CraftBeer** Blue tier, and
   **Master Shirou** (BM Master Upgrade lock, single-use shattering projected BM items like `ItemId.DanteClock`, F 25 s
   CD & 5 s orbit regen).
2. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping,
   projectile smoothness).
3. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) placeholder WC3 VFX.
