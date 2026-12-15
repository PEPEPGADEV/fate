# Status

Snapshot of the project; history is in git. Last update: 2026-12-15.

## Where we are

Steps 1–7 done: all 9 playable Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat, Billy the Kid
`Loadouts.Billy`, **Ricardo** `Loadouts.Ricardo` with `ItemId.RicardoRelic`, `StrictRulesPanel` & custom
`TalentCatalog.RicardoTree`, and **Hei** `Loadouts.Hei` with full `Q W E D F R T G` kit, `HeiDaggerNetwork`,
`ItemId.HeiRelic` & porcelain-mask `TalentCatalog.HeiTree`; all 9 Servants have 14-node custom emblem talent trees
via `TalentCatalog`/`TalentTreePanel`/`TalentVisual`), batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`,
`FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`, `MapPropViews`, `CaptureZoneEditorWindow`, `MapNightLight`),
5 Masters & Seals (`Loadouts`, incl. Emiya Shirou stages 1–7 with LVL 1 swords & +10% stats/−10% CDR), Rounds & Economy
(`RoundState` 5×3 capture zones + KOTH overtime/shrink, Grail 3 boons, Round 8 1v1 `DuelState` event, Relics, `Simulation.Rematch`, 13 Base Shop items
incl. `ItemId.Kaleidoscope`, `ItemId.DustOfAppearance`, `ItemId.TeterivBeer` & `ItemId.DoomShroom`, ward stock pools,
`BlackMarketState` incl. `ItemId.Squash`, `ItemId.BlinkDagger`, `ItemId.Contract` & `ItemId.CraftBeer`), unified
server-timeline 60 Hz netcode (`GameNet`, `ClientPrediction`, `RemoteInterpolation`, `ServerInputQueue`), lobby/draft +
3D stage & podium (`MatchMenu`, `LobbyStagePreview`, `MatchPodiumStage`), Codex & Patch Notes (`CodexPanel`,
`PatchNotesPanel`, `PatchNotesPanel.Archive.cs`, `DescriptionBlocks`), fog of war (`FogOfWarView`), 3-style HUD
(`HudStyleEngine`, `HeroPanel`, `DuelTopBar`, `ScoreboardPanel`, `HudMinimap`, `UnitBars`, `UnitBars.AmmoDrum.cs`,
`UnitBars.RoundRule.cs`, `UnitBars.ConditionBar.cs`, `FirstPersonAimOverlay`, `PlayerInput`, `ContractTargetPanel`, `StrictRulesPanel`),
outline/decals/Sumi-E/NoirAim (`HoverOutlineRenderFeature`, `HoverOutlineRenderFeature.NoirAim.cs`,
`Assets/Fbt/View/Resources/NoirAim.shader`, `Assets/Fbt/View/Resources/HeroTranslucent.shader`, `GameCursor`), F10 dummy
(`TrainingDummyState`, `GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), FBX/VFX/MDX pipelines (`VmdlModelImporter`,
`BillyFpsImporter`, `VfxPlayer`, `MdxInstance`, `VfxCatalogGenerator`, `UnitViews.Bisection.cs`), Windows delta launcher
(`ReleasePublisherWindow`), and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-15)

- **Round 8 & 16 1v1 Duel Event, Cavern Redesign & Pig Merchant** (`DuelState.cs`, `SimulationMatch.Duel.cs`, `Squash.cs`,
  `BlackMarketState.cs`, `BlackMarketPanel.cs`, `FuyukiDuelZoneBuilder.cs`, `DuelZoneView.cs`, `DuelMerchantPanel.cs`,
  `DuelIntroTheaterView.cs`, `GameHud.Overlays.cs`, `EventEncyclopediaCatalog.cs`, `DuelEventTests.cs`):
  expanded cavern (`79.4×53.8 m`, `±32.6 m` spawns, `"cavern"` `MapSky`, 3D Intro barriers, Duelist camera/minimap/FoW
  isolation), Pig Merchant `"БОЛЬШИЕ ВЫИГРЫШИ"` (WC3 `packhorse.mdx` Motivation `+15`/Disrespect `−15`, Li Shuwen
  close-T jab Assassin `−100` MS + undispellable vision + overhead emote & meme flash + `+25%`/`+3` s buyout, `ItemId.DuelTagIn`,
  `ItemId.DuelSquashRain` 15 s (+35% rate), Squash Squad 8×30 s, `ItemId.DuelTomato` 500 g×10, `2×` bets), Kiritsugu-only Selection Black Market (no Red/Contract/Guard), own Master F/R (Rin Zelretch blocked), HUD/UI redesigned, and
  host-toggled Lobby Multiplayer Test Mode (`GameNet.IsMultiplayerTestMode`, `TestActionBroadcast`).
- **Master Len upgraded R (Sleep Orb → Snowstorm 1v1)** (`MasterLen.Snowstorm.cs`, `LenSnowArenaView.cs`,
  `LenSnowTransitionFx.cs`, `GameHud.GlassShatter.cs`, `MasterLenSnowstormTests.cs`): WC3 White Len MDX/windup, cat-only
  R (`120` s CD, `LenSleepSightModifier` `-75%` sight & `LenSleepMarkModifier`), R2 (`1000` u, `360` s CD) camera push +
  glass shatter into `MapNavGrid.ZoneSnow` (`1536` u, `20` s, `-35%` MS, `400` u sight, FoW snow & `ViewClock.EnvironmentMuffle`).
- **Map ping FPS & patch 0.6.5 balance** (`HudMesh2D.cs`, `MapPingController.cs`, `HudMinimap.cs`, `zenitsu_abilities.kv.txt`,
  `MasterRin.cs`, `BlackMarketState.cs`, `PatchNotesPanel.cs`): eliminated Yoga dirties & LibTess tessellation in pings/minimap,
  pre-warmed ping audio; Zenitsu/Hei G shared vision/`ItemId.DoomShroom` 7500/BM pity/Rin F 70/60 s balance pass.
- **Hei Red 1 (`HeiTalents.ContractorJudgment`), Yellow 3 (`HeiTalents.AirVolley`), Yellow 2/4 & air kit** (`AbilityRoles.cs`,
  `HeiTalents.cs`, `HeiR.Judgment.cs`, `PlayerInput.cs`, `UnitViews.HeiAirCombo.cs`, `PatchNotesPanel.cs`): Yellow 3 unlocks W+F
  (`HeiFAirVolley`, 30 s) and W+T (`HeiTAirDrop`, 30 s: `5.5×` AGI plunge with faded slam audio + 2000 u 3× wave & 12 s night
  blackout via `Simulation.AreNightLightsDisabled`); Yellow 2 wall-piercing daggers+vision (`ITeamVisionSpotsAbility`); Red 2
  enemy W grapple; Red 1 adds 23 s AoE R, target-only W→R (incl. low-pull & proper range reject), `450+50/bolt` range, 4+
  shadow (`5`/`10` s, 5-bolt `750`/`1500` u prop rings), bolt bar (`ITargetConditionBarAbility`), 15 s `HeiRMarkModifier` (`−9%/bolt`), `+200` u night vision.

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`,
  `Packages/packages-lock.json`, `Assets/Art/Heroes/billy_kid/*.fbx.meta`, and `ProjectSettings/`.

## Open threads, in order

1. Playtest **team pings, ally gold & item transfer** (ping wheel + audio, TopBar/Scoreboard gold send, item drag/RMB + team visibility).
2. Playtest **Hei** (Red 1 `HeiTalents.ContractorJudgment` bolt bar, 23 s AoE CD, 4+ global shadow infiltration `5`/`10` s,
   5-bolt 750/1500 u props, per-round Cond 5, 15 s `HeiRMarkModifier`, target-only W→R; airborne W+E; Yellow 3
   `HeiTalents.AirVolley` W+F & W+T `HeiTAirDrop`; Yellow 2 wall-piercing daggers+vision & F; Yellow 4 3 s recharge;
   `+200` u night vision), **CraftBeer** Blue tier, and **Master Shirou** (BM upgrade lock, shattering `ItemId.DanteClock`,
   F 25 s CD & 5 s orbit regen).
3. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping,
   projectile smoothness).
4. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) placeholder WC3 VFX.
