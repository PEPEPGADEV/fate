# Status

Snapshot of the project; history is in git. Last update: 2026-12-18.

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

## Last session (2026-12-18)

- **Hei W 25-Damage Threshold & Ikki T No Early Release (`0.6.14`)** (`HeiTalents.cs`, `HeiW.Anchor.cs`,
  `IkkiT.cs`, `AbilityVisuals.Hei.cs`, `AbilityVisuals.Ikki.cs`, `TalentVisuals.Ikki.cs`, `PatchNotesPanel.cs`,
  `HeiDaggerHoverTests.cs`, `IkkiTalentTests.cs`): `HeiW` requires damage `>= 25` (`HeiTalents.WInterruptMinDamage`)
  for `HeiGrappleState.StunFall`; `IkkiTalents.PhantomStrike` removes early T recast/hold-release.
- **Master Shirou Routes (Fate / UBW / Heaven's Feel) — paused (`ShiroEvolution.RoutesEnabled = false`)**
  (`shirou.vmdl`, `shiro.kv.txt`, `MasterShiro.cs`, `MasterShiroRoutes.cs`, `MasterShiroBarrage.cs`,
  `UnitViews.Shiro.cs`, `UnitViews.ShiroFx.cs`, `ShiroTraceFx.shader`, `ShiroDarkFx.shader`,
  `MasterShiroRouteTests.cs`): all FUC strike clips (`caliburn`, `nine_lives`, `azoth_strike`, `nl_chop`,
  `nl_uppercut`, `nl_cleave`, `nl_slam`), shaders & route code kept in repo for future return; classic
  Shirou active in-game (12 s orbit & no Contract projection from `0.6.14` preserved).
- **Tohno Shiki `NanayaR`, Q/W, G Combo & Hand Winding Fix (sandbox)** (`tohno_shiki_abilities.kv.txt`,
  `NanayaR.cs`, `TohnoShikiCombo.cs`, `TohnoShikiQ.cs`, `NanayaQ.cs`, `NanayaW.cs`, `MysticEyes.shader`,
  `HoverOutlineRenderFeature.MysticEyes.cs`, `TohnoShikiLoadoutView.cs`, `AbilityVisuals.TohnoShiki.cs`,
  `HeroModelPostprocessor.cs`, `HeroMeshSimplifier.cs`, `TohnoShikiTests.cs`): ported jo_fbt 30-stack
  Nanaya R (46 u / 0.50x hold, symmetric zhanji-blue-shu/kuriyamaq), W/Q & Tohno Q parity; G combo
  `TohnoShikiCombo` slices frontal LVL 1 projectiles (240 u / 150°, `ISpatialBarrierAbility`), permanently
  decays vision (−25 u/s), renders Death Lines + slice VFX; fixed 803 inverted hand/collar triangles on
  `toono_shiki2.fbx`/`qiye1.fbx` via `HeroMeshSimplifier.RepairMixedWinding`.
- **Bruno R, T2 Arrivederci & G Combo Tuning (`0.6.14`)** (`bruno_abilities.kv.txt`, `BrunoR.cs`,
  `BrunoTArrivederci.cs`, `BrunoCombo.cs`, `UnitViews.BrunoR.cs`, `UnitViews.BrunoT.cs`,
  `UnitViews.BrunoGangCombo.cs`, `UnitViews.BrunoGangComboCam.cs`, `AbilityVisuals.Bruno.cs`,
  `PatchNotesPanel.cs`, `BrunoRTests.cs`, `BrunoTTests.cs`, `BrunoComboTests.cs`, `BrunoTests.cs`):
  sped up `BrunoR` by 35% (`1.74 → 1.28 s` hold, `BrunoR.KnockupDuration`
  `1.05 → 0.95 s`), shortened `BrunoTArrivederci` hold `3.80 → 2.06 s` (`BrunoTArrivederci.FinisherPostStunDuration`
  `0.55 → 0.35 s`), and shortened `BrunoCombo` hold `8.72 → 5.24 s` (`BrunoCombo.PostStunDuration`
  `0.55 → 0.40 s`), syncing all animations/zippers/camera with unchanged damage (kept `BrunoT` CD at `3.0` s).
- **Ikki Red 1 Burning Shura Non-Lethal Expiry (`0.6.14`)** (`Ikki.cs`, `IkkiTalents.cs`,
  `TalentVisuals.Ikki.cs`, `AbilityVisuals.Ikki.cs`, `HudModifiers.Ikki.cs`, `PatchNotesPanel.cs`,
  `IkkiTalentTests.cs`): when a `CombatBoostModifier` burn tick under `IkkiTalents.EternalShura`
  would kill Ikki, Burning Shura ends instead of calling `Simulation.ForceKill`, leaving Ikki at 1 HP.

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`,
  `Packages/packages-lock.json`, `Assets/Art/Heroes/billy_kid/*.fbx.meta`, and `ProjectSettings/`.

## Open threads, in order

1. Playtest **Hei** (base AGI 63, −20% R, `800` u Cond 2, 5-bolt `750`/`1500` u shadow rings, Yellow 3 W+T) and **Master Len**
   (3 s sleep mark + vision debuff → Snowstorm 1v1).
2. Playtest **Round 8/16 Duel Event**, **Bruno Bucciarati**, **Ricardo `RicardoTalents.StrictRules`**, and **4v4 FPS-spike pass** (F8).
3. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectiles).
4. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) WC3 VFX.
