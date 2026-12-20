# Status

Snapshot of the project; history is in git. Last update: 2026-12-20.

## Where we are

Steps 1–7 done: 11 playable Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat, Billy the Kid
`Loadouts.Billy`, **Ricardo** `Loadouts.Ricardo` (`ItemId.RicardoRelic`, `StrictRulesPanel`, `TalentCatalog.RicardoTree`),
**Hei** `Loadouts.Hei` (`HeiDaggerNetwork`, `ItemId.HeiRelic`, `TalentCatalog.HeiTree`), **Bruno Bucciarati**
`Loadouts.Bruno` (`Loadouts.BrunoStand`, `ItemId.BrunoRelic`, `TalentCatalog.BrunoTree`), and **Kishibe Rohan**
`Loadouts.Rohan` (`Loadouts.RohanStand`, `CommandBookPanel`, `ItemId.RohanRelic`, `TalentCatalog.RohanTree`)) + sandbox
**Tohno Shiki** (`Loadouts.TohnoShiki`); all 11 playable Servants have 14-node custom emblem trees via
`TalentCatalog`/`TalentTreePanel`/`TalentVisual`,
batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`,
`MapNavGrid.DynamicProps.cs`, `MapPropViews`, `CaptureZoneEditorWindow`, `MapNightLight`), 5 Masters & Seals (`Loadouts`,
Rin `RinBoundedField`, Illya `HeraclesCharge`, Len `LenSleepOrb`/`LenSnowstorm`, Shirou stages 1–7 + 4 mega-items),
Rounds & Economy (`RoundState` 5×3 capture zones + KOTH overtime/shrink, Grail 3 boons, Round 8/16 `DuelState` event,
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

## Last session (2026-12-20)

- **Billy the Kid balance (`0.6.16`)** (`billy_abilities.kv.txt`, `BillyTalents.cs`, `BillyQ.cs`, `BillyR.cs`,
  `LeiHengD.cs`, `VespaHwandoD.cs`, `AbilityVisuals.Billy.cs`, `TalentVisuals.Billy.cs`, `HudModifiers.Billy.cs`,
  `PatchNotesPanel.cs`, `BillyTests.Red2.cs`, `BillyFirstPersonTests.cs`):
  lowered `BillyR.MaxDamageMult` `4` → `3`; tuned `BillyTalents.Quickdraw` (normal Q & ricochets `−15%`,
  W `−30%` dmg / `0.15` s stun keeping `+75%` speed, E target range `750` u, stance `3.2` s / `0.1` s CD / `55%` dmg
  with instant Q refresh on entry); switched Quickdraw EQ stance and Red 1 (`BillyTalents.FirstPerson`) LMB bullets
  to weak combat LVL 0 (`Simulation.BoostWeakCombatLevel` + `ProjectileParams.CollideWithAttacks`).
- **Ricardo & Bruno balance (`0.6.16`)** (`RicardoTalents.cs`, `RicardoD.cs`, `RicardoE.cs`, `StrictRulesPanel.cs`,
  `BrunoD.cs`, `BrunoTalents.cs`, `PlayerInput.cs`, `UnitBars.Badges.cs`, `RicardoTests.cs`, `BrunoTests.cs`):
  `RicardoTalents.TheFamilyAuraRadius` `1000` u + ally push fixes, `RicardoTalents.BrushItOff` point-dash enemy
  trigger, `RicardoTalents.StrictRulePenaltyDuration` `30` s + `10` s repeatable A-blink CD indicator & rule tuning
  (`ItemCatalog.IsCounterOrDefensiveItem`, `IRoundRuleAbility.RoundRuleViolatorIds`); `BrunoD.MinPortalSpacing`
  (`350` u), `BrunoTalents.ZipperMineTriggerRadius` `200` u, and `ActionBinding.RemovePortal` (`OrderKind.RemoveZone`).
- **Hitogami Rat building rework & Duel Big Bob lock (`0.6.16`)** (`HitogamiRat.cs`, `MapNavGrid.Buildings.cs`,
  `SimulationItems.Deployables.cs`, `SimulationItems.cs`, `DuelEventTests.cs`, `HitogamiRatTests.cs`):
  `ItemId.HitogamiRat` targets buildings (`600` u), hides (`HitogamiRatStage.Infested`) until `300` u, chases `3.0` s
  (`460` spd), inflates `3.37` s, explodes (`450` u, LVL 2, `450` dmg + `10` s `35` DPS poison); locked `ItemId.BigBob`
  during `DuelState` (`Simulation.IsItemLockedInDuel`, `12500`g / `30` s CD, `DuelState.SquashRainCost` `8500`).
- **Tohno Shiki QTE Mindscape, Pure Nanaya F/Q2/E2 & Kishibe Rohan (`0.6.16`)** (`TohnoQteTrial.cs`, `NanayaF.cs`,
  `NanayaQ2.cs`, `NanayaE2.cs`, `NanayaFView.cs`, `NanayaPostWView.cs`, `RohanCombo.cs`, `RohanStory.cs`):
  12-act QTE duels (`TohnoQteOpponent.EnemyNanaya` & `TohnoQteOpponent.EnemyTohno`), `NanayaF` wall/roof perch +
  post-W `NanayaQ2`/`NanayaE2`, and all 14 Rohan talents + awakened G (`Unit.BlocksRoundEnd`).

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`,
  `Packages/packages-lock.json`, `Assets/Art/Heroes/billy_kid/*.fbx.meta`, and `ProjectSettings/`.

## Open threads, in order

1. Playtest **Hei** (base AGI 63, −20% R, `800` u Cond 2, 5-bolt `750`/`1500` u shadow rings, Yellow 3 W+T) and **Master Len**
   (3 s sleep mark + vision debuff → Snowstorm 1v1).
2. Playtest **Round 8/16 Duel Event**, **Bruno Bucciarati**, **Ricardo `RicardoTalents.StrictRules`**, and **4v4 FPS-spike pass** (F8).
3. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectiles).
4. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) WC3 VFX.
