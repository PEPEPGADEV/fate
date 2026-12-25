# Status

Snapshot of the project; history is in git. Last update: 2026-12-25.

## Where we are

Steps 1–7 done: 15 playable Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat, Billy the Kid
`Loadouts.Billy`, **Ricardo** `Loadouts.Ricardo` (`ItemId.RicardoRelic`, `StrictRulesPanel`, `TalentCatalog.RicardoTree`),
**Hei** `Loadouts.Hei` (`HeiDaggerNetwork`, `ItemId.HeiRelic`, `TalentCatalog.HeiTree`), **Bruno Bucciarati**
`Loadouts.Bruno` (`Loadouts.BrunoStand`, `ItemId.BrunoRelic`, `TalentCatalog.BrunoTree`), **Kishibe Rohan**
`Loadouts.Rohan` (`Loadouts.RohanStand`, `CommandBookPanel`, `ItemId.RohanRelic`, `TalentCatalog.RohanTree`),
**Valencina** `Loadouts.Valencina` (`ItemId.ValencinaRelic`, `TalentCatalog.ValencinaTree`, `TalentVisuals.ValencinaSwords.cs`),
**Tohno Shiki** `Loadouts.TohnoShiki` — no personal relic, 6-node evolution tree `TalentCatalog.TohnoShikiTree`,
**Yoshikage Kira** `Loadouts.Kira` — `Loadouts.KiraStand`, `Loadouts.SheerHeartAttack`, `ItemId.KiraRelic`, `TalentCatalog.KiraTree`,
**Okada Izo** `Loadouts.Okada` — `ItemId.OkadaRelic`, `TalentCatalog.OkadaTree`) + sandbox-only **Ryougi Shiki** `Loadouts.RyougiShiki` and **Lancelot** `Loadouts.Lancelot` (`ItemId.LancelotRelic`, `TalentCatalog.LancelotTree`); 14 relic-bearing Servants have 14-node custom emblem trees via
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
(`VmdlModelImporter`, `BillyFpsImporter`, `VfxPlayer`, `MdxInstance`, `VfxCatalogGenerator`, `UnitViews.Bisection.cs`), Windows delta launcher (`ReleasePublisherWindow`), and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-25)

- **Lancelot, sandbox-only** (`Assets/Fbt/Core/Heroes/Lancelot/`, `LancelotLoadoutView.cs`, `LancelotTests.cs`): steals weapons with W (one move per hero), street props D, guns T, fog F, form G `LancelotMadness`, 14 talents; spec in `docs/ABILITIES.md`.
- **Okada Izo sleeve collision postprocessor** (`OkadaSleeveCollider.cs`, `HeroAnimCurveUtils.cs`, `HeroModelPostprocessor.cs`, `KiraNecktieDrape.cs`): import-time forearm collision for the kimono sleeves on every clip and the rest pose.
- **Okada Izo, Round 12 Pepsiman Breach & Hero Balance (`0.6.25`)** (`Loadouts.cs`, `OkadaCombo.cs`, `PepsimanRaceState`, `KiraT.cs`, `MetalBatQ.cs`, `BleedModifier.cs`, `BrunoW.cs`, `FogOfWarView.cs`): promoted `Loadouts.Okada` to `Loadouts.PlayableHeroes` (15th Servant, FGO standoff G duel, 14 talents); neutral Pepsiman breach at `30` s (`AutoTriggerEnabled = true` in 2v2+, `ItemId.BigPepsiCan` MVP); Kira T air-juggle & BTD cut, Metal Bat Q/props `+15%`, Bleed cap `20` (`-40%`/stack), Bruno ~10% nerf & `BrunoW.MaxRides` (`2`), Len Snowstorm death fog fix & dead ally spectating.
- **Dark Sakura, Triad Duel, Winter Fuyuki & Event Skip Vote (`0.6.25`)** (`MasterDarkSakura.cs`, `DuelState.cs`, `FuyukiWinterTheme.cs`, `EventBriefingPanel.cs`, `FbtHeroLighting.hlsl`, `RyougiShikiLoadoutView.cs`): 6th Master `Loadouts.DarkSakura` (F `DarkSakuraShadowGiant`, R `DarkSakuraCorruption`), Round 16 3-pilots-1-hero `DuelMode.Triad`, `FuyukiMapTheme.Winter`, strict-majority briefing skip vote + `20%` Satsujinki base chance, matte hero lighting & contact shadow, chat/Alt+LMB pings, and sandbox prototype `Loadouts.RyougiShiki`.
- **Valencina Hotfix (`0.6.25`)** (`ValencinaD.cs`, `ValencinaE.cs`, `ValencinaW.cs`, `ValencinaG.cs`, `ValencinaAudio.cs`, `ValencinaFx.Disposal.cs`, `ValencinaTests.cs`): E reads LVL `3/2/1`, free W pass untouchable (`ValencinaW.Countering`, `0.3` s); G stun-immune from draw, blocks E, `1.5` s reopen after kill; Candela keeps golden zones in overheat (`ValencinaD.NoRhythm`) & burns `1 / 2` s; theme during G only, stronger VFX & finale sub-bass.

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`, `Packages/packages-lock.json`, `Assets/Art/Heroes/billy_kid/*.fbx.meta`, and `ProjectSettings/`.

## Open threads, in order

1. Playtest **Valencina `0.6.25`** (G music, bass and finale, Candela in overheat), **Illya F** (+35% dmg, +50% resource, +1 LVL capped at LVL 2, no item effect), **Hei** (hitbox 40, Q 14 s / alt default, W 15 s, E no wall-pass & 2.5 s invis, 3 daggers 8/6 s, R ring = max, G +1 W / 0.5× CD, 600 MS), and **Master Len**.
2. Playtest **Round 8/16 Duel Event**, **Bruno Bucciarati**, **Ricardo `RicardoTalents.StrictRules`**, and **4v4 FPS-spike pass** (F8).
3. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectiles).
4. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) WC3 VFX; design **Ryougi Shiki** AA/Q/W/E/D/T/R skill VFX from scratch.
