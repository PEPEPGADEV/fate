# Status

Snapshot of the project; history is in git. Last update: 2026-12-22.

## Where we are

Steps 1–7 done: 13 playable Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat, Billy the Kid
`Loadouts.Billy`, **Ricardo** `Loadouts.Ricardo` (`ItemId.RicardoRelic`, `StrictRulesPanel`, `TalentCatalog.RicardoTree`),
**Hei** `Loadouts.Hei` (`HeiDaggerNetwork`, `ItemId.HeiRelic`, `TalentCatalog.HeiTree`), **Bruno Bucciarati**
`Loadouts.Bruno` (`Loadouts.BrunoStand`, `ItemId.BrunoRelic`, `TalentCatalog.BrunoTree`), **Kishibe Rohan**
`Loadouts.Rohan` (`Loadouts.RohanStand`, `CommandBookPanel`, `ItemId.RohanRelic`, `TalentCatalog.RohanTree`),
**Valencina** `Loadouts.Valencina` (`ItemId.ValencinaRelic`, `TalentCatalog.ValencinaTree`, `TalentVisuals.ValencinaSwords.cs`), and
**Tohno Shiki** `Loadouts.TohnoShiki` — no personal relic, 6-node evolution tree `TalentCatalog.TohnoShikiTree`) + sandbox
**Yoshikage Kira** `Loadouts.Kira` (`Loadouts.KiraStand`, `Loadouts.SheerHeartAttack`, `ItemId.KiraRelic`, `TalentCatalog.KiraTree`); 12 relic-bearing playable Servants + sandbox Kira have 14-node custom emblem trees via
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

- **Kira base-kit balance pass** (`kira.kv.txt`, `kira_abilities.kv.txt`, `KiraQ/W/E/D/F/R/T/Combo.cs`, `AbilityVisuals.Kira.cs`, `CodexCatalog.cs`, `PatchNotesPanel.cs`, `KiraTests.cs`, `KiraFTests.cs`):
  1950 HP / 10% MR; Q 7.5 s / 0.14 s; W 6 s; E LVL 1; D spacing 225 / rad 220 / 1.25× mine / 1.15× contact / 3× chain cap / 5.5 s Blast Jump CD (unarmed coin = 0 dmg); F SHA 400 HP / 55% MR (punt 35 / intercept 90), locked in G; R 20 s / 0.16 s / 0.13×+1.20× / +1 stack; T 28 s / 0.16 s / 1350 range / 0.48 s grab & 0.28/0.30/0.65 s stuns / strong-dispelable; G 8 s / 5.5 s min loop / heroes-only / 50% killer vs 30% assisters (≥5% HP).
- **Kira 14-node talent tree rework & polish** (`KiraTalents.cs`, `KiraSeveredHand.cs`, `KiraSeveredHandMesh.cs`, `AbilityRoles.cs`, `KiraStand.cs`, `KiraD/E/F/R/T.cs`, `InputBind.cs`, `GameSettings.cs`, `PlayerInput.cs`, `TalentVisuals.Kira.cs`, `HudModifiers.Kira.cs`):
  8 whites (zero CD/radius/weight cuts), 4 yellows (`KiraTalents.SeveredHand` on `ActionBinding.SeveredHand` Z, `KiraTalents.StrayCatVacuum`, `KiraTalents.DetonatorShow`, `KiraTalents.StrayCatMath` + Alt+E 15 s LVL 2 Air Shield), 2 reds (`KiraTalents.NoWeaknesses` 3 s F control + Alt+F recall, `KiraTalents.AlreadyTouched`); zero G buffs.
- **Kira G (`KiraCombo`) T0 rewind & D flight root / launched props** (`SimulationState.RewindBuffer.cs`, `KiraCombo.cs`, `KiraModifiers.cs`, `KiraComboView.cs`, `KiraBtdCinematicView.cs`, `KiraD.cs`, `IMapPropImpactListener`, `MetalBatD.Props.cs`, `HeiW.SpinThrow.cs`):
  on-demand T0 snapshot on stealth 1 s G cast, team-only overhead badge, rewinding world + slain allies on host death; flight-synced `RootModifier` on `KiraD`; launched mined props stay armed for manual D and auto-detonate on enemy hit.

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`,
  `Packages/packages-lock.json`, `Assets/Art/Heroes/billy_kid/*.fbx.meta`, and `ProjectSettings/`.

## Open threads, in order

1. Playtest **Illya F** (+35% dmg, +50% resource, +1 LVL capped at LVL 2, no item effect), **Hei** (hitbox 40, Q 14 s / alt default, W 15 s, E no wall-pass & 2.5 s invis, 3 daggers 8/6 s, R ring = max, G +1 W / 0.5× CD, 600 MS), and **Master Len**.
2. Playtest **Round 8/16 Duel Event**, **Bruno Bucciarati**, **Ricardo `RicardoTalents.StrictRules`**, and **4v4 FPS-spike pass** (F8).
3. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectiles).
4. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) WC3 VFX.
