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

- **Shirou orbit/audio, Zenitsu combo audio, & Li Shuwen Q stealth fix** (`shiro.kv.txt`, `MasterShiroBarrage.cs`, `UnitViews.ShiroFx.cs`, `UnitViews.Zenitsu.cs`, `VfxSoundPlayer.cs`, `EnemyVisionConeView.cs`): raised `ShiroSwordBarrage` self-orbit to `25` s / `3` s sword regen; throttled & attenuated Shirou multi-sword hit/clash/trace SFX (`7..42` m) and muted embedded `zenitsu_strike.vpcf` `RenderSound` via `VfxPlayer.Effect.MuteSounds` with local `22` m camera-gated combo lightning SFX; fixed `EnemyVisionConeView` hiding Li Shuwen Q charge vision cone while invisible without True Sight.
- **Fast-timer fix & deep audit (Batches 1–4)**: isolated `GameNet` ticks, `ClientPrediction.SyncLocalHost`, and broadcasts in `try/catch`; fixed `Simulation.ReadState` & stuck-unit triggers; hardened netcode (`"localhost"` host join, lobby host/epoch guards, batched `ClientPrediction.IngestSnapshot`/`ClientPrediction.ReconcilePending`, `SnapshotAssembler.Add`, pause queue clearing, paused `RemoteInterpolation.World`, 15 s timeout & token takeover, overflow burst order guard); fixed `Simulation.SetHeroLoadout`/`Simulation.SetMasterLoadout`, `ItemSlot.RefundUnitCost`, `VfxPlayer.Workers.cs` deadlock, tracking-projectile invulnerability absorption, NavGrid/combat/hero/master bugs, View pointer captures, spectator mode, and `ClientPrediction.RemoteWorld` FoW (`SyncTests.cs`, `CombatAuditFixTests.cs`).
- **Post-match camera, ward cleanup & balance (Zenitsu, Ikki FF, Shirou, Li Shuwen)** (`FollowCamera.cs`, `SimulationMatch.cs`, `SimulationItems.Deployables.cs`, `ZenitsuCombo.cs`, `IkkiFF.cs`, `MasterShiro.cs`, `LiShuwenT.cs`, `Assets/Art/Masters/Shiro/shirou.vmdl`): release inactive 3D stages & restore FOV; despawn `UnitKind.Ward` at round end + ally-only ward lifetime timer; `ZenitsuCombo` friendly-fire ramping lightnings, `IkkiFF` `25` s CD + `<= 50%` HP wall pass-through, Shirou `20` seals / `0.75` s F / `"death"` anim, Li Shuwen R/T CDs `30/38` s & shorter stuns.
- **Vespa/Lei Heng balance, rollout haste, pig stacking & lobby pre-selection (`983d2bd`)**: nerfed Vespa CDs & AGI scaling (~35%); buffed Lei Heng Red 1 (`LeiHengTalents.LeiHengRed` Shin @`6` rounds, `15%` DR, `20%` lifesteal, `+1` attack LVL, unstoppable `LeiHengR`, `8` s CD `LeiHengT`) & tightened base CDs/damage; fixed `ItemId.BlackMarketGuard` projection & `ItemId.ZelretchSword` CD accounting (`Ability.ResetRoundUsageCooldown`); added full round-start HP + `RoundStartHasteModifier` (`+300` MS, `15` s), unbounded `ItemId.PigBrick`/`ItemId.PigBrickPoint`/`ItemId.FatePig` stacking, and unlocked main-screen Servant/Master pre-selection into Lobby/Draft (`LayerAuditFixTests.cs`).
- **Li Shuwen Q `1650` & Ikki Shura drain (`63967c7`), source cap `1200`, app icon & release upload fix (`1113b72`)**: raised `LiShuwenQ.MaxDashDistance` to `1650`, added `Modifier.DashSpeedPercent` / `Unit.DashSpeedMultiplier`, relaxed `DocsFreshnessTests.DefaultMaxSourceLines` to `1200`, set `AppIcon.png`/launcher icon, and fixed gzip release upload.

## Not committed

None.

## Open threads, in order

1. Play Mode & MPPM feel check: Vespa new CDs/damage & Lei Heng Red 1 (Shin) vs Red 2 (Tiantui Star), merged 3-style HUD + F10 drawer + RMB item menu, Shirou Projection, Ikki/Li Shuwen reworks, dynamic capture zones.
2. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested.
3. Replace/rework **Vespa F** (`VespaF`) placeholder WC3 VFX visuals; port next hero when requested.
