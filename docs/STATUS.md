# Status

Snapshot of the project; history is in git. Last update: 2026-12-25.

## Where we are

Steps 1–7 done: 14 playable Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat, Billy the Kid
`Loadouts.Billy`, **Ricardo** `Loadouts.Ricardo` (`ItemId.RicardoRelic`, `StrictRulesPanel`, `TalentCatalog.RicardoTree`),
**Hei** `Loadouts.Hei` (`HeiDaggerNetwork`, `ItemId.HeiRelic`, `TalentCatalog.HeiTree`), **Bruno Bucciarati**
`Loadouts.Bruno` (`Loadouts.BrunoStand`, `ItemId.BrunoRelic`, `TalentCatalog.BrunoTree`), **Kishibe Rohan**
`Loadouts.Rohan` (`Loadouts.RohanStand`, `CommandBookPanel`, `ItemId.RohanRelic`, `TalentCatalog.RohanTree`),
**Valencina** `Loadouts.Valencina` (`ItemId.ValencinaRelic`, `TalentCatalog.ValencinaTree`, `TalentVisuals.ValencinaSwords.cs`),
**Tohno Shiki** `Loadouts.TohnoShiki` — no personal relic, 6-node evolution tree `TalentCatalog.TohnoShikiTree`,
**Yoshikage Kira** `Loadouts.Kira` — `Loadouts.KiraStand`, `Loadouts.SheerHeartAttack`, `ItemId.KiraRelic`, `TalentCatalog.KiraTree`) + sandbox-only **Okada Izo** `Loadouts.Okada` (`ItemId.OkadaRelic`, `TalentCatalog.OkadaTree`) & **Ryougi Shiki** `Loadouts.RyougiShiki` (`shiki_ryougi.fbx`); 14 relic-bearing Servants have 14-node custom emblem trees via
`TalentCatalog`/`TalentTreePanel`/`TalentVisual`,
batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`,
`MapNavGrid.DynamicProps.cs`, `MapPropViews`, `CaptureZoneEditorWindow`, `MapNightLight`), 6 Masters & Seals (`Loadouts`,
Rin `RinBoundedField`, Illya `HeraclesCharge`, Len `LenSleepOrb`/`LenSnowstorm`, Shirou stages 1–7 + 4 mega-items,
Dark Sakura `Loadouts.DarkSakura`),
Rounds & Economy (`RoundState` 5×3 capture zones + KOTH overtime/shrink, Grail 3 boons, Round 8/16 `DuelState` incl. Round 16 3v3+ `DuelMode.Triad` & Round 12 `PepsimanRaceState` events,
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

## Last session (2026-12-25)

- **Event Briefing Skip Voting & Satsujinki Chance Balance** (`RoundEvent.cs`, `SimulationMatch.Duel.cs`, `SimulationMatch.TohnoMansion.cs`, `GameNet.cs`, `GameNet.Chat.cs`, `EventBriefingPanel.cs`, `ScoreboardPanel.cs`, `TohnoShikiD.cs`, `DuelEventTests.cs`):
  strict-majority (`>50%`) skip vote in `EventBriefingPanel` (switchable until resolution, disconnect-safe, system chat + banner) turning Round 8/16 Duel/Triad, Round 12 Pepsiman, or Round 10 Tohno Mansion into a normal Fuyuki round (Mansion skip rolls Tohno's Satsujinki chance immediately); removed Mansion kill bonus and raised Satsujinki base chance `10% → 20%`.
- **Winter Fuyuki (`FuyukiMapTheme.Winter`)** (`FuyukiWinterTheme.cs`, `FuyukiWinterFestiveProps.cs`, `FuyukiFestiveGlow.shader`, `FuyukiWinterMinimapBaker.cs`, `MapSky.cs`):
  Christmas/New Year Fuyuki (snow, icy river, 3-draw-call festive props, 4 winter `MapSky` presets, snowfall, winter minimap); selectable in Main Menu, Lobby, and F10.
- **Sandbox-only hero prototype: Ryougi Shiki (`Loadouts.RyougiShiki`)** (`RyougiShikiLoadoutView.cs`, `RyougiShikiVfxEngine.cs`, `RyougiGroundMarker.shader`, `RyougiShikiTests.cs`):
  `WireId = 35`, `Loadouts.IsSandboxOnly`, Q/W/E/D/R/T base kit (`shiki_ryougi.fbx`, 53 MBAACC SFX/voices, 3D tanto & minimalist ground markers); combat VFX & G combo removed pending redesign, while the hero-agnostic chromatic severing pipeline (`ChromaticSever.shader`, `FbtHeroLighting.hlsl`, `Modifier.TryGetChromaticDrain`) is preserved for future use.
- **Stylized anime hero pipeline & Contact Shadow** (`FbtHeroLighting.hlsl`, `HeroLit.shader`, `HeroTranslucent.shader`, `HeroContactShadow.shader`, `HoverOutlineRenderFeature.cs`, `HeroMeshAoBaker.cs`):
  matte-first hero shader (UV2 AO/height, true-night rim), outer+inner inking, contact shadow, `AmbientMode.Trilight`, clean Bloom.
- **Round 16 Triad Duel & Dark Sakura** (`DuelState.cs`, `MasterDarkSakura.cs`, `DuelEventTests.cs`, `MasterAbilitiesTests.cs`):
  3v3+ 3-pilots-1-hero cavern duel (`DuelMode.Triad`, +1 Yellow Talent to all 3) and 6th Master `Loadouts.DarkSakura` (Grail shard devour, F `DarkSakuraShadowGiant`, R `DarkSakuraCorruption`).

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`,
  `Packages/packages-lock.json`, `Assets/Art/Heroes/billy_kid/*.fbx.meta`, and `ProjectSettings/`.

## Open threads, in order

1. Playtest **Illya F** (+35% dmg, +50% resource, +1 LVL capped at LVL 2, no item effect), **Hei** (hitbox 40, Q 14 s / alt default, W 15 s, E no wall-pass & 2.5 s invis, 3 daggers 8/6 s, R ring = max, G +1 W / 0.5× CD, 600 MS), and **Master Len**.
2. Playtest **Round 8/16 Duel Event**, **Bruno Bucciarati**, **Ricardo `RicardoTalents.StrictRules`**, and **4v4 FPS-spike pass** (F8).
3. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectiles).
4. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) WC3 VFX; design **Ryougi Shiki** AA/Q/W/E/D/T/R skill VFX from scratch.
