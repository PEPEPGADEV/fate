# Status

Snapshot of the project; history is in git. Last update: 2026-12-15.

## Where we are

Steps 1–7 done: all 10 playable Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat, Billy the Kid
`Loadouts.Billy`, **Ricardo** `Loadouts.Ricardo` (`ItemId.RicardoRelic`, `StrictRulesPanel`, `TalentCatalog.RicardoTree`),
**Hei** `Loadouts.Hei` (full `Q W E D F R T G`, `HeiDaggerNetwork`, `ItemId.HeiRelic`, `TalentCatalog.HeiTree`), and
**Bruno Bucciarati** `Loadouts.Bruno` with Sticky Fingers `Loadouts.BrunoStand`, `ItemId.BrunoRelic`,
`TalentCatalog.BrunoTree`; all 10 have 14-node custom emblem trees via `TalentCatalog`/`TalentTreePanel`/`TalentVisual`),
batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`,
`MapNavGrid.DynamicProps.cs`, `MapPropViews`, `CaptureZoneEditorWindow`, `MapNightLight`), 5 Masters & Seals (`Loadouts`,
Rin `RinBoundedField`, Illya `HeraclesCharge`, Len `LenSleepOrb`/`LenSnowstorm`, Shirou stages 1–7 + 4 mega-items),
Rounds & Economy (`RoundState` 5×3 capture zones + KOTH overtime/shrink, Grail 3 boons, Round 8/16 `DuelState` event,
Relics, `Simulation.Rematch`, 13 Base Shop items incl. `ItemId.Kaleidoscope`, `ItemId.DustOfAppearance`,
`ItemId.TeterivBeer` & `ItemId.DoomShroom`, `BlackMarketState` incl. `ItemId.Squash`, `ItemId.BlinkDagger`,
`ItemId.Contract` & `ItemId.CraftBeer`), unified server-timeline 60 Hz netcode (`GameNet`, `ClientPrediction`,
`RemoteInterpolation`, `ServerInputQueue`), lobby/draft + 3D stage & podium (`MatchMenu`, `LobbyStagePreview`,
`MatchPodiumStage`), Codex & Patch Notes (`CodexPanel`, `PatchNotesPanel`, `PatchNotesPanel.Archive.cs`,
`DescriptionBlocks`), FoW (`FogOfWarView`), 3-style HUD (`HudStyleEngine`, `HeroPanel`, `DuelTopBar`, `ScoreboardPanel`,
`DeathRecapPanel`, `MapPingController`, `HudMinimap`, `UnitBars`, `UnitBars.AmmoDrum.cs`, `UnitBars.ChargeBar.cs`,
`UnitBars.RoundRule.cs`, `UnitBars.ConditionBar.cs`, `FirstPersonAimOverlay`, `PlayerInput`, `ContractTargetPanel`,
`StrictRulesPanel`), outline/decals/Sumi-E/NoirAim (`HoverOutlineRenderFeature`, `HoverOutlineRenderFeature.NoirAim.cs`,
`GameCursor`), F10 dummy (`TrainingDummyState`, `GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), FBX/VFX/MDX pipelines
(`VmdlModelImporter`, `BillyFpsImporter`, `VfxPlayer`, `MdxInstance`, `VfxCatalogGenerator`, `UnitViews.Bisection.cs`),
Windows delta launcher (`ReleasePublisherWindow`), and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-15)

- **Full-round Death Recap & Tab Scoreboard Nicknames** (`DeathRecap.cs`, `Unit.cs`, `Simulation.cs`, `DeathRecapPanel.cs`,
  `DeathRecapTests.cs`, `GameNet.Lobby.cs`, `ScoreboardPanel.cs`, `MatchPodiumOverlay.cs`): removed the 15 s idle combat
  reset so `DeathRecap` accumulates all incoming damage across the round (incl. Dante's Clock revives), raised
  `DeathRecap.MaxEntries` to `64`, formatted `>= 60` s durations as `Mм SSс`, and added `GameNet.GetPlayerNameForUnit`
  to show player nicknames on heroes in `ScoreboardPanel` (Tab).
- **Patch `0.6.9` — Ricardo, Vespa, Items & Duel balance** (`ricardo_abilities.kv.txt`, `vespa_abilities.kv.txt`,
  `wards.kv.txt`, `RicardoF.cs`, `RicardoE.cs`, `RicardoT.cs`, `VespaT.cs`, `VespaD.cs`, `RoundState.cs`, `DuelState.cs`,
  `PatchNotesPanel.cs`): Ricardo Brush it Off `0.5%` always, Q/W/E `+3` s CD, F `30` s CD (barrier on proc, −25% dmg `0.78×STR` & free E `75%`), R `30` s
  CD, T no cast stun immunity & dmg `2.12/+0.72×STR`; Vespa `VespaTalents.GungnirMastery` no R homing & CD `20/15` s,
  `VespaTalents.Waspsting` non-stacking; `HeiQRecast` no LVL; `ItemId.WardSentry` `750` g (`30` s), `ItemId.DustOfAppearance` `500` g, `ItemId.Kawarimi` `600–900` blink & `1.5` s stealth; Duel Horses `5k` g, Squash `10k` g (`2×` rain), victim-only Assassin flash.
- **Patch `0.6.8` — Round 8/16 Briefing sync, Minimap & Hei Red 1 R stealth** (`Prediction.cs`, `RemoteInterpolation.cs`,
  `GameNet.cs`, `HudMesh2D.cs`, `HudMinimap.cs`, `HeiR.cs`, `UnitViews.HeiR.cs`, `PatchNotesPanel.cs`, `PatchNotesPanel.Archive.cs`):
  fixed same-tick `SnapshotBroadcast.Sequence` briefing sync (`ClientPrediction.ApplySameTickUpdate`) and post-briefing
  `ClientPrediction.ShouldAdvanceRemote` deadlock; fixed CW triangle winding in `HudMeshBuilder` (capture zone/base/ping rings)
  and exact `HudMinimap` zone bounds + drag clamping (no jump to Duel arena from northern Fuyuki); kept `InvisibleModifier`
  through targeted `HeiTalents.ContractorJudgment` R cast windup with stealth-gated cast cues.
- **Round 8 & 16 1v1 Duel Event, Cavern Redesign & Pig Merchant** (`DuelState.cs`, `SimulationMatch.Duel.cs`, `Squash.cs`,
  `FuyukiDuelZoneBuilder.cs`, `DuelZoneView.cs`, `DuelMerchantPanel.cs`, `DuelIntroTheaterView.cs`, `EventEncyclopediaCatalog.cs`,
  `DuelEventTests.cs`): expanded cavern (`79.4×53.8 m`, `"cavern"` `MapSky`, 3D Intro barriers, Duelist FoW/camera/minimap
  isolation), Pig Merchant (`ItemId.DuelTagIn`, `ItemId.DuelSquashRain`, `ItemId.DuelTomato`, Motivation/Disrespect/Assassin,
  `2×` bets), Kiritsugu-only Selection BM, and Lobby Multiplayer Test Mode (`GameNet.IsMultiplayerTestMode`).
- **Master Len upgraded R (Sleep Orb → Snowstorm 1v1)** (`MasterLen.Snowstorm.cs`, `LenSnowArenaView.cs`,
  `LenSnowTransitionFx.cs`, `GameHud.GlassShatter.cs`, `MasterLenSnowstormTests.cs`): cat-only R (`120` s CD, `3` s
  `LenSleepSightModifier` `-75%` & matching `3` s `LenSleepMarkModifier`), R2 (`1000` u, `360` s CD) mirror shatter into
  `MapNavGrid.ZoneSnow` (`1536` u, `20` s, `-35%` MS, `400` u sight, FoW snow & `ViewClock.EnvironmentMuffle`).

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`,
  `Packages/packages-lock.json`, `Assets/Art/Heroes/billy_kid/*.fbx.meta`, and `ProjectSettings/`.

## Open threads, in order

1. Playtest **Hei** (base AGI 63, −20% R, `800` u Cond 2, 5-bolt `750`/`1500` u shadow rings, Yellow 3 W+T) and **Master Len**
   (3 s sleep mark + vision debuff → Snowstorm 1v1).
2. Playtest **Round 8/16 Duel Event**, **Bruno Bucciarati**, **Ricardo `RicardoTalents.StrictRules`**, and **4v4 FPS-spike pass** (F8).
3. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectiles).
4. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) WC3 VFX.
