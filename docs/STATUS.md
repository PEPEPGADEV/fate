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

- **Fast-timer fix & deep audit (Batches 1–4)**: isolated `GameNet` ticks, `ClientPrediction.SyncLocalHost`, and broadcasts in `try/catch` so FishNet `TimeManager` never speeds up or stalls snapshots; fixed `Simulation.ReadState` / stuck-unit triggers (`ZenitsuCombo`, `ZenitsuR`, `ZenitsuT`, `ZenitsuF`, `LeiHengModifiers.cs`, `MasterIlyasviel.cs`, `Modifier.OnDisplaced`, `IkkiCombo`, `LiShuwenF`, `PlayerInput`); hardened netcode (`"localhost"` host join, lobby host/epoch guards, batched `ClientPrediction.IngestSnapshot`/`ClientPrediction.ReconcilePending`, `SnapshotAssembler.Add` `accepted` flag, `ServerInputQueue.ClearPendingForPause`, `ServerInputQueue.ApplyTick` overflow guard, paused `RemoteInterpolation.World`, 15 s timeout & token takeover); fixed `Simulation.SetHeroLoadout`/`Simulation.SetMasterLoadout` ref-scrub, `ItemId.BlackMarketGuard` projection, `ItemSlot.RefundUnitCost`, `VfxPlayer.Workers.cs` deadlock, tracking-projectile invulnerability absorption, `Simulation.StepMove`/knockback/spawn/round/clash/hero/master bugs, View pointer captures, spectator mode, and `ClientPrediction.RemoteWorld` FoW (`SyncTests.cs`, `CombatAuditFixTests.cs`).

- **Post-match camera & ward round-cleanup / ally timer fixes** (`FollowCamera.cs`, `GameHud.cs`, `MatchMenu.cs`, `LobbyStagePreview.cs`, `MatchPodiumStage.cs`, `UnitViews.LeiHeng.cs`, `SimulationMatch.cs`, `SimulationItems.Deployables.cs`, `UnitBars.cs`, `HudModifiers.cs`, `HeroPanel.cs`, `HeroPanel.Slots.cs`, `ItemVisuals.cs`, `GameHud.uss`, `ShopAndBlackMarketTests.cs`): release inactive 3D stages before activating the next stage and restore gameplay FOV in `FollowCamera`; despawn `UnitKind.Ward` units & modifiers at round end, and display remaining ward lifetime (`m:ss` + shrinking bar + buff entry) to allies only.
- **Balance & polish (Zenitsu, Ikki FF, Shirou, Li Shuwen)** (`ZenitsuCombo.cs`, `UnitViews.Zenitsu.cs`, `IkkiFF.cs`, `MasterShiro.cs`, `MasterShiroBarrage.cs`, `LiShuwenT.cs`, `Assets/Art/Masters/Shiro/shirou.vmdl`): `ZenitsuCombo` lightnings ramp during charge to `1–2 / 0.1 s` (hitting allies, quiet/throttled SFX); `IkkiFF` `25` s CD + `<= 50%` HP wall pass-through; Shirou `20` seals / `0.75` s F cast / `"death"` anim; Li Shuwen R/T CDs `30/38` s, shorter stuns, faster talented W & base R.
- **Post-merge smoke-test fixes (`d223297`)**: wrapped Shirou barrage damage in `DamageSourceKind.Master`, let Shirou orbit shield intercept LVL 0 `DashParams.ClashesAtZeroLevel` dashes & projectiles, fixed `LeiHengF`/`LeiHengCombo` cooldown parity & `Simulation.CanReceiveItem` (`ItemSlot.Projected` isolation), switched main-menu Vespa preview to calm `lancer2_idle_true`, suppressed Sumi-E/RendSpace FX on 3D podium, added `Simulation.HasLenStealth` spatial audio to Lei Heng G-Combo OST, and wired `leiHengModel` in `SampleScene.unity`.
- **Li Shuwen Q `1650` max range & Ikki Cursed Shura drain rebalance** (`li_shuwen_abilities.kv.txt`, `LiShuwen.cs`, `Modifier.cs`, `Unit.cs`, `Simulation.cs`, `IkkiTalents.cs`, `HudModifiers.Ikki.cs`, `AbilityVisuals.Ikki.cs`, `TalentVisuals.Ikki.cs`): raised `LiShuwenQ.MaxDashDistance` (`1250 → 1650`), halved `IkkiShuraDrainModifier` stat drain (`-1 → -0.5` STR/AGI/INT per s), and added `Modifier.DashSpeedPercent` / `Unit.DashSpeedMultiplier` (`-0.2%` dash speed per s on all Ikki dashes, synced to dash anims/ribbon, preserving dash distance).

## Not committed

- Fast-timer/stuck fix + deep audit Batches 1–4 across `Fbt.Net`, `Fbt.Core`, `Fbt.View`, `Fbt.Core.Tests`, and docs (`docs/DECISIONS.md`, `docs/API_INDEX.md`, `docs/STATUS.md`).

## Open threads, in order

1. Play Mode & MPPM feel check: merged 3-style HUD + F10 drawer + dual Harmony/Destruction bars + Shirou Projection + RMB item menu, Ikki Cursed Shura cast-time scaling, Li Shuwen Shadow F `1.5` s scramble / Shadow-Walk, Vespa/Lei Heng balance & dynamic capture zones.
2. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested.
3. Replace/rework **Vespa F** (`VespaF`) placeholder WC3 VFX visuals; port next hero when requested.
