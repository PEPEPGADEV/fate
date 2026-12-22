# Status

Snapshot of the project; history is in git. Last update: 2026-12-22.

## Where we are

Steps 1–7 done: 14 playable Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat, Billy the Kid
`Loadouts.Billy`, **Ricardo** `Loadouts.Ricardo` (`ItemId.RicardoRelic`, `StrictRulesPanel`, `TalentCatalog.RicardoTree`),
**Hei** `Loadouts.Hei` (`HeiDaggerNetwork`, `ItemId.HeiRelic`, `TalentCatalog.HeiTree`), **Bruno Bucciarati**
`Loadouts.Bruno` (`Loadouts.BrunoStand`, `ItemId.BrunoRelic`, `TalentCatalog.BrunoTree`), **Kishibe Rohan**
`Loadouts.Rohan` (`Loadouts.RohanStand`, `CommandBookPanel`, `ItemId.RohanRelic`, `TalentCatalog.RohanTree`),
**Valencina** `Loadouts.Valencina` (`ItemId.ValencinaRelic`, `TalentCatalog.ValencinaTree`, `TalentVisuals.ValencinaSwords.cs`),
**Tohno Shiki** `Loadouts.TohnoShiki` — no personal relic, 6-node evolution tree `TalentCatalog.TohnoShikiTree`, and
**Yoshikage Kira** `Loadouts.Kira` — `Loadouts.KiraStand`, `Loadouts.SheerHeartAttack`, `ItemId.KiraRelic`, `TalentCatalog.KiraTree`); 13 relic-bearing playable Servants have 14-node custom emblem trees via
`TalentCatalog`/`TalentTreePanel`/`TalentVisual`,
batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`,
`MapNavGrid.DynamicProps.cs`, `MapPropViews`, `CaptureZoneEditorWindow`, `MapNightLight`), 5 Masters & Seals (`Loadouts`,
Rin `RinBoundedField`, Illya `HeraclesCharge`, Len `LenSleepOrb`/`LenSnowstorm`, Shirou stages 1–7 + 4 mega-items),
Rounds & Economy (`RoundState` 5×3 capture zones + KOTH overtime/shrink, Grail 3 boons, Round 8/16 `DuelState` & Round 12 `PepsimanRaceState` events,
Relics, `Simulation.Rematch`, 13 Base Shop items incl. `ItemId.Kaleidoscope`, `ItemId.DustOfAppearance`,
`ItemId.TeterivBeer` & `ItemId.DoomShroom`, `BlackMarketState` incl. `ItemId.Squash`, `ItemId.HitogamiRat`, `ItemId.BlinkDagger`,
`ItemId.Contract` & `ItemId.CraftBeer`), unified server-timeline 60 Hz sim / 30 Hz snapshot netcode (`GameNet`, `ClientPrediction`,
`RemoteInterpolation`, `ServerInputQueue`), lobby/draft + 3D stage & podium (`MatchMenu`, `LobbyStagePreview`,
`MatchPodiumStage`), Codex & Patch Notes (`CodexPanel`, `PatchNotesPanel`, `PatchNotesPanel.Archive.cs`,
`DescriptionBlocks`), FoW (`FogOfWarView`), 3-style HUD (`HudStyleEngine`, `HeroPanel`, `DuelTopBar`, `ScoreboardPanel`,
`DeathRecapPanel`, `MapPingController`, `HudMinimap`, `UnitBars`, `UnitBars.AmmoDrum.cs`, `UnitBars.ChargeBar.cs`,
`UnitBars.RoundRule.cs`, `UnitBars.ConditionBar.cs`, `FirstPersonAimOverlay`, `PlayerInput`, `ContractTargetPanel`,
`StrictRulesPanel`), outline/decals/Sumi-E/NoirAim (`HoverOutlineRenderFeature`, `HoverOutlineRenderFeature.NoirAim.cs`,
`GameCursor`), F10 dummy (`TrainingDummyState`, `GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), FBX/VFX/MDX pipelines
(`VmdlModelImporter`, `BillyFpsImporter`, `VfxPlayer`, `MdxInstance`, `VfxCatalogGenerator`, `UnitViews.Bisection.cs`),
Windows delta launcher (`ReleasePublisherWindow`), and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-22)

- **Startup intro video 60 FPS & 16-character expansion** (`StartupIntroVideo.cs`, `MatchMenu.cs`, `MatchMenu.Lobby.cs`, `GameHud.uxml`, `GameHud.uss`, `UnitViews.Precache.cs`, `VfxRenderFeature.cs`, `Assets/StreamingAssets/Videos/startup_intro.mp4`, `startup_intro.webm`, `Videos/baki_remake/baki_fbt_all16.mp4`):
  rebuilt the Baki-style intro at sub-pixel 60 FPS (`1280×720`, H.264 Main `yuv420p` `bt709` `-bf 0` + VP8/Vorbis `.webm` fallback, extended 128 BPM Megalomaniac track, `23.22` s) adding Rohan, Valencina, Crying Tohno, Demon Nanaya, Bites the Dust Kira, and Squash (`16` chars in seamless panorama & solos); hardened `StartupIntroVideo` to wait for `SplashScreen.isFinished` + settle frames, suppress precache/PSO warmup/`LobbyStagePreview`/3D culling while opaque, clamp dt timeouts, guard premature clicks, auto-fallback across URL/WebM/Direct audio, and added `StartupIntroVideo.Replay` with a compact sidebar replay button in the main menu.
- **Vespa, Lei Heng & Ricardo balance pass (patch `0.6.20`)** (`vespa_abilities.kv.txt`, `lei_heng_abilities.kv.txt`, `ricardo_abilities.kv.txt`, `VespaTDash.cs`, `RicardoW.cs`, `RicardoR.cs`, `RicardoD.cs`, `RicardoTalents.cs`, `PatchNotesPanel.cs`, `VespaTests.cs`, `LeiHengTests.cs`, `RicardoTests.cs`):
  nerfed `VespaTDash` to anchored-only mobility (`1.15×` AGI, `+1` Tremor, no `VespaHarpoonState.FlyingOut`/Burst/`VespaTalents.Relic`/`VespaTalents.HarpoonOfReverberation`), cut non-combo Vespa & Lei Heng damage by ~10%, and toned down Ricardo (R `0.65` s carry / `0.45+0.15` s stun / `3.0+0.75` dmg, W `0.88` s drive / `0` s post-stun, Mark `+5%` / `RicardoTalents.Vengeance` `+15%`, lower Bleed stacks across Q/W/E/R/T/G).
- **Kira R base range buff (patch `0.6.20`)** (`kira_abilities.kv.txt`, `KiraR.cs`, `AbilityVisuals.Kira.cs`, `PatchNotesPanel.cs`, `PatchNotesPanel.Archive.cs`, `KiraTests.cs`):
  `KiraR.RushDistance` `340` → `440` (+100 base; `530` w/ `KiraTalents.RelentlessRush`), removed `leash_range` rush-distance clipping via `StandControllerAbility.LeashGraceRemaining`, archived `0.6.19`, and opened `0.6.20`.
- **Kira playable release (`v0.1.31` / patch `0.6.19`)** (`Loadouts.cs`, `HeroVisuals.cs`, `PatchNotesPanel.cs`, `PatchNotesPanel.Archive.cs`, `KiraTests.cs`):
  promoted `Loadouts.Kira` from sandbox-only into `Loadouts.PlayableHeroes` (14th Servant, draft/match/Codex/relic), archived `0.6.18`, opened `0.6.19`, and published Windows delta release `v0.1.31`.

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`,
  `Packages/packages-lock.json`, `Assets/Art/Heroes/billy_kid/*.fbx.meta`, and `ProjectSettings/`.

## Open threads, in order

1. Playtest **Illya F** (+35% dmg, +50% resource, +1 LVL capped at LVL 2, no item effect), **Hei** (hitbox 40, Q 14 s / alt default, W 15 s, E no wall-pass & 2.5 s invis, 3 daggers 8/6 s, R ring = max, G +1 W / 0.5× CD, 600 MS), and **Master Len**.
2. Playtest **Round 8/16 Duel Event**, **Bruno Bucciarati**, **Ricardo `RicardoTalents.StrictRules`**, and **4v4 FPS-spike pass** (F8).
3. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectiles).
4. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) WC3 VFX.
