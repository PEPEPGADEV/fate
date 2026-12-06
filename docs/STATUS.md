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

- **Vespa & Lei Heng balance + audit bugfixes** (`vespa_abilities.kv.txt`, `lei_heng_abilities.kv.txt`, `VespaTalents.cs`, `LeiHengTalents.cs`, `LeiHengModifiers.cs`, `LeiHengR.cs`, `LeiHengT.cs`, `SimulationMasters.cs`, `MasterShiro.cs`, `SimulationItems.cs`, `Ability.cs`, `VespaW.cs`, `ZenitsuD.cs`, `LiShuwenD.cs`):
  - Nerfed Vespa cooldowns (`Q 6→10`, `W 4→7.5`, `E 4→7`, Hwando E `10→14`, `R 20→26`, Gungnir R `10/6→16/12`, `F 20→32`, `T 20→24`) and AGI multipliers (~35%, `G 16×→12×`, Beesting `0.2→0.15`, Relic `0.3→0.2`).
  - Buffed Lei Heng Red 1 (`LeiHengTalents.LeiHengRed` Shin: `-20%→-15%`, Shin @`6` rounds, `15%` DR, `20%` lifesteal, `+1` attack LVL, unstoppable `LeiHengR` leap, bullet-free `8` s CD `LeiHengT`, `+1.5%`/stack dash speed, `1%`/s OOC regen) and tightened base Lei Heng CDs (`Q 8.5`, `W 12`, `E 15`, `R 22` s) & Q/W/E/R/G damage ~12–15%.
  - Fixed `Simulation.GrantProjectedItem` (`ItemId.BlackMarketGuard`) slot-bricking bug and upgraded `ItemId.ZelretchSword` CD accounting (`VespaW.RefillCharges`, `Ability.ResetRoundUsageCooldown`).
- **Round-start full health, rollout haste & pig/brick stacking** (`RoundState.cs`, `Modifier.cs`, `SimulationMatch.cs`, `Items.cs`, `HeroPanel.ItemMenu.cs`, `HudModifiers.cs`, `MatchEconomyTests.cs`, `CombatSystemsTests.cs`):
  - Full `Unit.MaxHealth` restore on round end/start + undispellable `RoundStartHasteModifier` (`+300` MS for `15` s post-buy); `ItemId.PigBrick`, `ItemId.PigBrickPoint`, and `ItemId.FatePig` stack unbounded with pack-aware grace/50% refunds.
- **Main-screen → Lobby/Draft unlocked pre-selection** (`MatchMenu.cs`, `MatchMenu.Lobby.cs`, `MatchMenu.Draft.cs`, `GameNet.Lobby.cs`, `GameHud.uxml`, `LayerAuditFixTests.cs`):
  - Main-screen Servant & Master picks carry as unlocked pre-selection into `LobbyPhase.PreMatch`, `LobbyPhase.DraftHero`, and `LobbyPhase.DraftMaster` across Host create, Client IP join, leave/re-enter, draft reconnect, and hero-phase master hover.
- **Li Shuwen Q `1650` & Ikki Shura drain (`63967c7`), source cap `1200`, app icon & release upload fix (`1113b72`)**: raised `LiShuwenQ.MaxDashDistance` to `1650`, added `Modifier.DashSpeedPercent` / `Unit.DashSpeedMultiplier` (`-0.2%/s` dash slow, `-0.5` stats/s on `IkkiShuraDrainModifier`), relaxed `DocsFreshnessTests.DefaultMaxSourceLines` to `1200`, set `AppIcon.png`/launcher icon, and fixed gzip release upload.

## Not committed

None.

## Open threads, in order

1. Play Mode & MPPM feel check: Vespa new CDs/damage & Lei Heng Red 1 (Shin) vs Red 2 (Tiantui Star), merged 3-style HUD + F10 drawer + RMB item menu, Shirou Projection, Ikki/Li Shuwen reworks, dynamic capture zones.
2. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested.
3. Replace/rework **Vespa F** (`VespaF`) placeholder WC3 VFX visuals; port next hero when requested.
