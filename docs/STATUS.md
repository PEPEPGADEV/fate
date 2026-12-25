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
**Yoshikage Kira** `Loadouts.Kira` — `Loadouts.KiraStand`, `Loadouts.SheerHeartAttack`, `ItemId.KiraRelic`, `TalentCatalog.KiraTree`) + sandbox-only **Okada Izo** `Loadouts.Okada` (`ItemId.OkadaRelic`, `TalentCatalog.OkadaTree`) and **Lancelot** `Loadouts.Lancelot` (`ItemId.LancelotRelic`, `TalentCatalog.LancelotTree`); 14 relic-bearing Servants have 14-node custom emblem trees via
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
(`VmdlModelImporter`, `BillyFpsImporter`, `VfxPlayer`, `MdxInstance`, `VfxCatalogGenerator`, `UnitViews.Bisection.cs`), Windows delta launcher (`ReleasePublisherWindow`), and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-25)

- **Lancelot stage 1** (`Assets/Fbt/Core/Heroes/Lancelot/`, `LancelotLoadoutView.cs`, `LancelotFx.cs`, `LancelotHands.cs`, `LancelotCables.cs`, `LancelotHeld.cs`, `LancelotTrophies.cs`, `LancelotDouble.cs`, `LancelotStyles.cs`, `LancelotMarks.cs`, `LancelotBareHands.cs`, `LancelotBlades.cs`, `LancelotShade.cs`, `LancelotShots.cs`, `LancelotLine.cs`, `LancelotMadness.cs`, `LancelotMadnessButtons.cs`, `LancelotTests.cs`): FGO Arcade model, look 3, 28 clips (was WC3), bare hands, club, trophy, moves of Zenitsu, Metal Bat, Li Shuwen, Ricardo, Bruno, Rohan, Kira, Ikki, Okada, Tohno Shiki, Valencina, Lei Heng, Vespa, Hei, Billy (all planned heroes), E and R by the kind of weapon (`LancelotMoves.cs`, `LancelotThrow.cs`), props that differ (`LancelotProps.cs`), D hurl, spare weapon on the back, new bare Q, relic (`OverheadEmoji`), G `LancelotMadness` with six buttons of its own (`LancelotFx.Madness.cs`, `LancelotLoadoutView.Audio.cs`); form music `Lancelot/madness_ost`; D swaps a club for the next prop, bare E drags and slams (`LancelotLoadoutView.Lunge.cs`), street props in his hands are black with red veins (`LancelotPaint.cs`); T guns and gatling (`LancelotGuns.cs`, `LancelotGunHold.cs`), F fog and double (`LancelotFog.cs`); talent tree (`LancelotTalents.cs`, `LancelotTalentTree.cs`, `LancelotD.Talents.cs`, `TalentVisuals.LancelotLake.cs`); next: balance.
- **Okada Izo (`Loadouts.Okada`, sandbox-only, `0.6.24`)** (`Assets/Fbt/Core/Heroes/Okada/`, `OkadaLoadoutView.cs`, `OkadaVfxEngine.cs`, `OkadaCloneRig.cs`, `PatchNotesPanel.cs`, `OkadaTests.cs`):
  Q reverse blink-dash (`360` u pass-through on hit); W single iaido decoy matching E `OkadaIaidoStanceModifier` (charge up to `+75%` dmg); F Hitokiri Pincers; T `380` u terrain-draped slash dome; D `ParryKind.ReflectProjectiles` (stops dashes via `DashEnd.Blocked`, reflects projectiles, intercepts unit-target casts, `0.35` s close-range melee channel stagger); `snt_s03` calm lobby/podium idle; `okada.fbtmodel.json` scale `110.0`; audited `AbilityMimicKind` across roster.
- **Billy FP balance nerfs & Kira W coin 4 s gate (`0.6.24`)**:
  hard-locked FP `BillyQ` LVL 0 (`ProjectileParams.LevelLocked`), −30% FP Q dmg (`0.60 → 0.42`), bhop caps `450/650`; `KiraW.CoinKnockbackDelay` (`4.0` s `KiraMine.GroundAge` gate for enemy knockback/root).

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`,
  `Packages/packages-lock.json`, `Assets/Art/Heroes/billy_kid/*.fbx.meta`, and `ProjectSettings/`.

## Open threads, in order

1. Playtest **Illya F** (+35% dmg, +50% resource, +1 LVL capped at LVL 2, no item effect), **Hei** (hitbox 40, Q 14 s / alt default, W 15 s, E no wall-pass & 2.5 s invis, 3 daggers 8/6 s, R ring = max, G +1 W / 0.5× CD, 600 MS), and **Master Len**.
2. Playtest **Round 8/16 Duel Event**, **Bruno Bucciarati**, **Ricardo `RicardoTalents.StrictRules`**, and **4v4 FPS-spike pass** (F8).
3. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectiles).
4. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) WC3 VFX.
