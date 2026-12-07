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

- **WC3 `_SoftFade` tuning & HDR hue-shift fix** (`MdxDefinition.cs`, `VfxPlayer.Wc3.cs`, `VfxPlayer.Collect.cs`,
  `VfxPlayer.cs`, `Assets/Fbt/View/Vfx/Wc3Mdx.shader`): tightened WC3 depth soft-fade `0.90 → 0.25 m` after Heracles
  A/B comparison, disabled soft-fade & depth requests on `Wc3RibbonTrail` blade ribbons and `MdxFilterMode.Modulate` /
  `MdxFilterMode.Modulate2x`, and preserved HDR peak in ShiftHueLinear.
- **Zenitsu G-Q stuck fix & Li Shuwen / Strashilka / Shirou / Zenitsu D fixes** (`ZenitsuCombo.cs`, `ZenitsuE.cs`,
  `LiShuwen*.cs`, `Strashilka.cs`, `Items.cs`, `MasterShiro.cs`, `UnitViews.LiShuwenE.cs`, `PatchNotesPanel.cs`):
  anchored `ZenitsuCombo` to `ZenitsuCombo.LaunchOrigin`'s `(zone, component)` via `DashTerrainMode.PassThroughAndSettle`
  (+ `ZenitsuE` drag settle); fixed `LiShuwenE` `LiShuwenTalents.TwinBarge` clone wall-pass, hit-ellipse mirror, tick sync,
  forced backstab, knockback-intercept prediction (for Q-Q2-W-E) & `DashParams.FrontOnly` clone hits; limited `LiShuwenT` 1st-jab lock to `<= 150`; raised `ItemId.Strashilka` to `12500` g with `20` s
  armed-time ramp (`0.5->4.5` s); enabled Harmony CDR on `LiShuwenCombo`; raised Shirou BM crafting to `+75%`; nerfed
  `ZenitsuD` base finisher to `1.75`.
- **Structured descriptions (`DescriptionBlocks`) & fullscreen `TalentTreePanel`** (`DescriptionBlocks.cs`,
  `HeroPanel*.cs`, `KitInspectorView.cs`, `TalentTreePanel*.cs`, `CodexPanel.Items.cs`, `ItemVisuals.cs`,
  `AbilityVisuals.*.cs`, `TalentVisuals.*.cs`, `GameHud.uss`): migrated skills & 14 talents for Li Shuwen, Ikki,
  Zenitsu plus all items, Grail boons, Master shop, Black Market & Shirou Projection tooltips; fixed Li Shuwen
  Harmony `Q + Q2` double-CDR, Q2 no-LVL/`1.0`, `LiShuwenD.KnockbackBaseMultiplier` & meditation drain.
- **Round timeout, KOTH overtime/shrink, VFX `GraphicsBuffer.SetData` restore & guidelines hygiene** (`RoundState.cs`,
  `SimulationMatch.cs`, `VfxPlayer*.cs`, `AGENTS.md`, `.agents/rules/`, `DocsFreshnessTests.cs`): paused timer during
  defeat-confirm, added KOTH overtime (`RoundState.OvertimeActive`, `+5%`/s dmg, `-5%`/s shrink) &
  `RoundEndReason.TimeoutZone`; restored `GraphicsBuffer.SetData` to fix D3D12 overwrite race; normalized 17 Ikki
  stereo clips; rebalanced Zenitsu W/E/F/R/T/G; tightened rules & View hero-isolation checks.
- **Merged `origin/main` (Metal Bat, Capture Zone Editor & Lei Heng Capo IIII rework)**: integrated Metal Bat hero
  (full kit, 14 talents, `MapPropViews`, audio, demon aura, «Жестокий Натиск» G rework, balance/corner-slam fixes),
  dockable `CaptureZoneEditorWindow` (`FuyukiMetadata.asset`), and `LeiHengTalents.CapoIIII` live-aim/gap-close/LVL 3 rework.

## Not committed

- None (pushed to `origin/main`).

## Open threads, in order

1. Migrate remaining descriptions to `DescriptionBlocks` + strict Russian style (Vespa, Lei Heng, Metal Bat — skills & talents, Masters) following `.agents/rules/view.md` and `AbilityVisuals.LiShuwen.cs` / `TalentVisuals.LiShuwen.cs`.
2. Play Mode & MPPM feel check: Metal Bat G «Жестокий Натиск» & Red 1 T counter, Contract, Dust/ward stocks, upgraded Tohsaka/Kawarimi/Bat, Len stealth vs wards/zone, KOTH overtime, Patch Notes & Codex `"НОВОЕ"`, hero balance tweaks.
3. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) placeholder WC3 VFX; port next hero when requested.
