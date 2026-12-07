# Status

Snapshot of the project; history is in git. Last update: 2026-12-07.

## Where we are

Steps 1–7 done: all 6 Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat) with full `Q W E D F R T G`
kits & 14-node talent trees (`TalentCatalog`, fullscreen `TalentTreePanel`), batch-optimized Fuyuki
(`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`, `MapPropViews`,
`CaptureZoneEditorWindow`, `MapNightLight`), 5 Masters & Seals (`Loadouts`, incl. Emiya Shirou stages 1–6),
Rounds & Economy (`RoundState` 5×3 capture zones + KOTH overtime/shrink, Grail 3 boons, Relics,
`Simulation.Rematch`, 11 Base Shop items incl. `ItemId.DustOfAppearance` & `ItemId.TeterivBeer`, ward stock pools,
`BlackMarketState` incl. `ItemId.BlinkDagger` & `ItemId.Contract`), lobby/draft + 3D stage & podium (`GameNet`,
`MatchMenu`, `LobbyStagePreview`, `MatchPodiumStage`), Codex & Patch Notes (`CodexPanel`, `PatchNotesPanel`,
`DescriptionBlocks`), fog of war (`FogOfWarView`), 3-style HUD (`HudStyleEngine`, `HeroPanel`, `DuelTopBar`,
`ScoreboardPanel`, `HudMinimap`, `UnitBars`, `PlayerInput`, `ContractTargetPanel`), outline/decals/Sumi-E
(`HoverOutlineRenderFeature`, `Assets/Fbt/View/Resources/HeroTranslucent.shader`, `GameCursor`), F10 dummy
(`TrainingDummyState`, `GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), FBX/VFX/MDX pipelines
(`VmdlModelImporter`, `VfxPlayer`, `MdxInstance`, `UnitViews.Bisection.cs`), Windows delta launcher
(`ReleasePublisherWindow`), and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-07)

- **WC3 `_SoftFade` tuning, HDR hue-shift & `LiShuwenE` TwinBarge fixes** (`MdxDefinition.cs`, `VfxPlayer*.cs`,
  `Assets/Fbt/View/Vfx/Wc3Mdx.shader`, `LiShuwenE.cs`, `LiShuwenWhiteTalentTests.cs`): tightened WC3 depth soft-fade
  `0.90 → 0.25 m`, excluded `Wc3RibbonTrail` & `MdxFilterMode.Modulate`/`MdxFilterMode.Modulate2x` from soft-fade and
  depth requests, preserved HDR peak in ShiftHueLinear, and fixed `LiShuwenTalents.TwinBarge` knockback-intercept
  prediction & `DashParams.FrontOnly` clone hits.
- **Shop 1.5× remote consumables, enemy-base 1× shop/sell & own-base stash rules** (`Items.cs`, `RoundState.cs`,
  `SimulationMatch.cs`, `SimulationMasters.cs`, `HeroPanel*.cs`, `ItemVisuals.cs`, `CodexCatalog.cs`,
  `PatchNotesPanel.cs`, `GameHud.uss`, `ShopAndBlackMarketTests.cs`): split `Simulation.IsInOwnBase` /
  `Simulation.IsInEnemyBase` under `Simulation.IsInBaseShop`; enabled all 6 consumables remotely at
  `RoundState.RemoteShopPriceMultiplier` (`1.5×`) strictly into main inventory (`allowStash: false`); allowed `1×` buys
  and main-slot sales on enemy base while keeping all stash ops & overflow strictly on own base.
- **Base Shop boundary & Buy-Phase cage VFX** (`BaseZoneView.cs`, `BaseZoneGround.shader`, `BaseZoneBarrier.shader`,
  `HudMinimap.cs`, `UnitViews.cs`): added terrain-draped `RoundState.BaseShopRadius` ground borders (fog-masked enemy
  base, mirrored on `HudMinimap`) and dual-pass `3.7` m hexagonal Bounded Field energy walls during
  `RoundState.InBuyPhase` with vertical ribs, depth seams, hero-proximity ripples, urgency pulse, and shatter dissolve.
- **Collapsible right-side Stash wing across all 5 HUD styles** (`HudStyleEngine.cs`, `GameHud.uxml`, `GameHud.uss`,
  `HeroPanel.cs`, `HeroPanel.Economy.cs`, `HeroPanel.MasterAndTooltips.cs`): moved `#stash-panel` behind a vertical
  `Т А Й Н И К` toggle tab (`StashTabChrome`) with item-count badge, auto-open on base drag, and auto-close on empty/Esc.
- **Structured descriptions (`DescriptionBlocks`) for Vespa, Lei Heng, Metal Bat & all 5 Masters** (`AbilityVisuals.*.cs`,
  `TalentVisuals.*.cs`, `CodexCatalog.cs`, `HeroVisuals.cs`, `HudModifiers.Masters.cs`, `ItemVisuals.cs`,
  `KitInspectorView.cs`, `DescriptionBlocks.cs`, `MatchMenu.cs`, `HeroPanel*.cs`, `GameHud.uss`): migrated remaining 34
  hero forms, 42 talents, and 19 Master/Seal entries to strict Russian `DescriptionBlocks`.

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`, `Packages/packages-lock.json`, and `ProjectSettings/` untouched.

## Open threads, in order

1. Play Mode & MPPM feel check: Metal Bat G «Жестокий Натиск» & Red 1 T counter, Contract, Dust/ward stocks, upgraded Tohsaka/Kawarimi/Bat, Len stealth vs wards/zone, KOTH overtime, Patch Notes & Codex `"НОВОЕ"`, hero balance tweaks.
2. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) placeholder WC3 VFX; port next hero when requested.
