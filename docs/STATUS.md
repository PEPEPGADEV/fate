# Status

Snapshot of the project; history is in git. Last update: 2026-12-06.

## Where we are

Steps 4–7 done: all 5 Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng) with full `Q W E D F R T G` kits &
14-node talent trees (`TalentCatalog`), batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`,
`FuyukiNavBaker`, `MapNavGrid`, `MapNightLight`), 5 Masters & Seals (`Loadouts`, incl. 7-stage Emiya Shirou),
Rounds & Economy (`RoundState` 5×3 dynamic capture zones, Grail 3 boons, Relics granting talent currency,
`Simulation.Rematch`, 10 Base Shop items incl. `ItemId.TeterivBeer`, `50%` base selling & RMB menu, `BlackMarketState`
incl. `ItemId.BlinkDagger`), lobby/draft + 3D stage & podium (`GameNet`, `MatchMenu`, `LobbyStagePreview`,
`MatchPodiumStage`), Codex (`CodexPanel`), fog of war (`FogOfWarView`), 3-style HUD (`HudStyleEngine`, `HeroPanel`,
`DuelTopBar`, `ScoreboardPanel`, `HudMinimap`, `UnitBars`, `PlayerInput`), outline/ground-decals/translucency/Sumi-E
(`HoverOutlineRenderFeature`, `Assets/Fbt/View/Resources/HeroTranslucent.shader`, `GameCursor`), F10 dummy & drawer
(`TrainingDummyState`, `GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), FBX/VFX/MDX/Limbus pipelines (`VmdlModelImporter`,
`VfxPlayer`, `MdxInstance`, `UnitViews.Bisection.cs`), Windows delta launcher (`ReleasePublisherWindow`), and EditMode
suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-06)

- **Li Shuwen Q `1650` max range & Ikki Cursed Shura drain rebalance** (`li_shuwen_abilities.kv.txt`, `LiShuwen.cs`, `Modifier.cs`, `Unit.cs`, `Simulation.cs`, `IkkiTalents.cs`, `HudModifiers.Ikki.cs`, `AbilityVisuals.Ikki.cs`, `TalentVisuals.Ikki.cs`): raised `LiShuwenQ.MaxDashDistance` (`1250 → 1650`), halved `IkkiShuraDrainModifier` stat drain (`-1 → -0.5` STR/AGI/INT per s), and added `Modifier.DashSpeedPercent` / `Unit.DashSpeedMultiplier` (`-0.2%` dash speed per s on all Ikki dashes, synced to dash anims/ribbon, preserving dash distance).
- **Source line cap relaxed (`DocsFreshnessTests.DefaultMaxSourceLines` `800 → 1200`)**: removed legacy per-file ratchet caps in `DocsFreshnessTests.cs` and updated `AGENTS.md`, `.agents/rules/core.md`, `.agents/rules/view.md`, and `docs/DECISIONS.md` to keep `~700–800` lines as a soft guideline without forcing line-cramming or artificial partial splits.
- **Merged `origin/main` with Master Shirou, hero talent trees, Li Shuwen rework & balance pass**: unified all 5 hero kits & talent trees (`ItemCatalog.GrantsTalentCurrencyOnAcquire` on all 5 relics), 5 Masters, `ItemId.BlinkDagger` (`ItemSellable = 1`, projected unsellable) + `ItemId.TeterivBeer`, 3 Grail boons, dynamic 5×3 capture zones, 3-style HUD + 3D podium + F10 drawer, and 10-pass `HoverOutline.shader` (GroundDecals `6–7`, Sumi-E `8–9`).
- **Li Shuwen Shadow F `1.5` s scramble & Ilyasviel Blessing Harmony/Destruction gain** (`li_shuwen_abilities.kv.txt`, `LiShuwenShadowF.cs`, `TalentVisuals.LiShuwen.cs`, `AbilityVisuals.Masters.cs`, `HudModifiers.cs`, `CodexCatalog.cs`): lowered `LiShuwenShadowF.ScrambleDuration` (`3.0 → 1.5` s), verified `LiShuwenD` Harmony/Destruction gain scales with `Unit.ResourceGainMultiplier` (`IlyasvielBlessingModifier` `+25%` / `+35%`, loss unscaled) with tests and updated tooltips.
- **Hero damage balance pass & Ikki Cursed Shura cast-time drain** (`ikki_abilities.kv.txt`, `IkkiTalents.cs`, `li_shuwen_abilities.kv.txt`, `LiShuwenD.cs`, `zenitsu.kv.txt`, `zenitsu_abilities.kv.txt`): Ikki `-35%` + `+0.05` s/10 s Shura drain cast penalty, Li Shuwen unified scalings / `0.1` Destruction stats / `0.25%` MR shred / G no-backstab, Zenitsu T `-35%` & AGI `57`.

## Not committed

None.

## Open threads, in order

1. Play Mode & MPPM feel check: merged 3-style HUD + F10 drawer + dual Harmony/Destruction bars + Shirou Projection + RMB item menu, Ikki Cursed Shura cast-time scaling, Li Shuwen Shadow F `1.5` s scramble / Shadow-Walk, Vespa/Lei Heng balance & dynamic capture zones.
2. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested.
3. Replace/rework **Vespa F** (`VespaF`) placeholder WC3 VFX visuals; port next hero when requested.
