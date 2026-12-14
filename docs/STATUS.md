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

- **Agent instructions, doc budgets & extension cleanup** (`AGENTS.md`, `.agents/rules/core.md`,
  `.agents/rules/view.md`, `.agents/rules/tests.md`, `.agents/skills/handoff/SKILL.md`,
  `DocsFreshnessTests.cs`, `docs/ARCHITECTURE.md`, `docs/DECISIONS.md`,
  `docs/archive/DECISIONS_2026_12_LOG.md`, `AbilityRoles.cs`, `Ability.cs`, `UnitViews.cs`,
  `UnitViews.Events.cs`, `UnitViews.FxHelpers.cs`, `UnitViews.StatusFx.cs`):
  switched rule/status/architecture budgets to byte-only (`ARCHITECTURE.md` trimmed from 25.7 → 10.3 KB,
  cap 36 KB), relaxed `.cs` safety brake `1200 → 2400` lines, scaled doc ceremony by task size, archived
  the 439 KB Dec 2026 session log out of `DECISIONS.md` (distilling key architecture entries into topic
  sections and skipping `docs/archive/` in `DocsFreshnessTests`), extracted 30 `I*` role interfaces into
  `AbilityRoles.cs`, and made `UnitViews.IUnitLoadoutView`, `UnitViews.Entry`, and shared `UnitViews`
  helpers `internal` so new hero views can live in standalone classes under `Assets/Fbt/View/Heroes/<Hero>/`.
- **Hei Red 1 (`HeiTalents.ShadowInfiltration`), dagger prop electrification & F/T trail refresh**
  (`Ability.cs`, `Dash.cs`, `SimulationDash.cs`, `HeiTalents.cs`, `HeiDaggerNetwork.Props.cs`, `HeiF.cs`,
  `HeiT.cs`, `HeiR.cs`, `HeiR.Shadow.cs`, `UnitViews.HeiR.cs`, `UnitViews.HeiShadowEnter.cs`,
  `UnitViews.HeiDaggerHover.cs`, `UnitViews.HeiPropElectric.cs`, `AbilityVisuals.Hei.cs`,
  `TalentVisuals.Hei.cs`, `PatchNotesPanel.cs`, `HeiReworkTests.cs`):
  shadow charges an ally-only `250 → 2000` u field launching up to 24 conductive props; Red 1 R scatters
  the 6-dagger ring across all R variants; airborne W → Shadow R dissolves mid-air (5 s cap); daggers
  electrify conductive props; wire-free `HeiF` & `HeiT` refresh range along dagger trails (1× `+25%` dmg).
- **CraftBeer Blue tier, Master Shirou nerfs & Ricardo balance/interrupt audit** (`BlackMarketState.cs`,
  `MasterShiro.cs`, `MasterShiroBarrage.cs`, `Items.cs`, `SimulationItems.cs`, `SimEvent.cs`,
  `RicardoQ.cs`..`RicardoCombo.cs`, `StrictRulesPanel.cs`, `PatchNotesPanel.cs`):
  moved `ItemId.CraftBeer` to Blue tier (projection forbidden), gated BM projection on `Unit.MasterUpgraded`
  with 1-use `SimEventKind.ItemBroken` shatter, nerfed `ShiroSwordBarrage` CD `20 → 25` s & orbit `3 → 5` s;
  trimmed `RicardoT` dmg/shield, `RicardoD.MarkDuration` `25 → 10` s, wall-only Q/E stun, in-place 10-stack T.

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`,
  `Packages/packages-lock.json`, `Assets/Art/Heroes/billy_kid/*.fbx.meta`, and `ProjectSettings/`.

## Open threads, in order

1. Playtest & feel check of **Hei** (Red 1 shadow electric charge up to 2000 u + flying conductive props, W → Shadow R
   5 s cap, Q through walls & surviving W landing, W elevation targeting, combined audio), **CraftBeer** Blue tier, and
   **Master Shirou** (BM Master Upgrade lock, single-use shattering projected BM items like `ItemId.DanteClock`, F 25 s
   CD & 5 s orbit regen).
2. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping,
   projectile smoothness).
3. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) placeholder WC3 VFX.
