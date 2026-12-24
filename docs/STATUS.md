# Status

Snapshot of the project; history is in git. Last update: 2026-12-24.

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

## Last session (2026-12-24)

- **Tohno Void 2D chasing apparition (Nextbot)** (`TohnoVoidNextbot.cs`, `TohnoVoidTrial.cs`, `AbilityRoles.cs`, `TohnoShikiD.cs`, `TohnoVoidNextbot.shader`, `TohnoVoidNextbotView.cs`, `TohnoVoidEventView.cs`, `TohnoVoidAudioView.cs`, `UnitViews.Precache.cs`, `void_nextbot_face.png`, `VoidNextbotLoop.ogg`, `VoidNextbotScare.ogg`, `TohnoSchizophreniaTests.cs`, `PatchNotesPanel.cs`):
  added corridor-chasing sinister 2D apparition (analog-horror VHS shader, piercing sclera in darkness, crimson chasing afterimages, jumpscare slam, 3D low-pass horror-adapted choir audio, +3 Nanaya stacks & 5 s glasses CD on catch, full snapshot round-trip) (`0.6.22`).
- **Satsujinki G CDs, lethal-only seal lock & Tohno Mansion / Schizo rework** (`TrueTohnoCombo.cs`, `PureNanayaCombo.cs`, `SimulationMatch.TohnoMansion.cs`, `TohnoShikiD.cs`, `EventEncyclopediaCatalog.cs`, `PatchNotesPanel.cs`, `DuelEventTests.cs`, `TohnoShikiTests.cs`):
  Satsujinki G puts both G on CD (refunding ready other G on hero kill); both G combos lock target Seals/Master only on lethal; Round 10 Mansion always triggers on Schizo route, runs FFA until last survivor (Tohno death/eyes exhaustion don't end early), and rolls Satsujinki post-battle (`10%` base, `+3.5%`/round, `+5%`/Tohno kill); candelabras grant `1300` vision/`10 s` + gradual `35%` HP heal/`7 s` (`MansionBeaconHealModifier`); Tohno excluded from heartbeat echoes; top hero bar hidden; Rohan Master allowed in Mansion (`IMansionMasterExemptionAbility`); Satsujinki & events unhidden in Encyclopedia/Patch Notes; Schizo passive Nanaya stacks (`60 s`) tick while dead (except Void/Mansion) with independent damage/kill `+5 s` bonuses (`0.6.22`).
- **Tohno/Nanaya balance, Billy FPS Q & Len Snowstorm capture** (`tohno_shiki_abilities.kv.txt`, `TohnoShikiW.cs`, `TohnoShikiR.cs`, `NanayaW.cs`, `SatsujinkiF.cs`, `TrueTohnoT.cs`, `BillyQ.cs`, `TohnoShikiD.cs`, `MasterCore.cs`, `MasterLen.Snowstorm.cs`, `RoundState.cs`, `SimulationMatch.cs`, `PatchNotesPanel.cs`):
  Tohno Q/W/E & Nanaya W/E CDs `12.5` s, `TohnoShikiW` dash-LVL guard, `TohnoShikiR` slow clear, `NanayaW` LVL 1 (Pure LVL 2), `SatsujinkiF` `280`/no stun, `TohnoShikiE` no stun, `TrueTohnoT` LVL 2; FPS `BillyQ` non-clashable; 50/50 Schizo entry & allied Duelist Master; `LenSnowstorm` capture suspension holds overtime/timeout, skips Void-trial enemies, avoids 1-tick activation flicker (`0.6.22`).

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`,
  `Packages/packages-lock.json`, `Assets/Art/Heroes/billy_kid/*.fbx.meta`, and `ProjectSettings/`.

## Open threads, in order

1. Playtest **Illya F** (+35% dmg, +50% resource, +1 LVL capped at LVL 2, no item effect), **Hei** (hitbox 40, Q 14 s / alt default, W 15 s, E no wall-pass & 2.5 s invis, 3 daggers 8/6 s, R ring = max, G +1 W / 0.5× CD, 600 MS), and **Master Len**.
2. Playtest **Round 8/16 Duel Event**, **Bruno Bucciarati**, **Ricardo `RicardoTalents.StrictRules`**, and **4v4 FPS-spike pass** (F8).
3. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectiles).
4. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) WC3 VFX.
