# Status

Snapshot of the project; history is in git. Last update: 2026-12-11.

## Where we are

Steps 1–7 done: all 7 Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat, and **Billy the Kid**
`Loadouts.Billy` with full `Q W E D F R T G` kits, `ItemId.BillyRelic` unlocking first-person `BillyCombo`, and
14-node talent trees via `TalentCatalog`/`TalentTreePanel` incl. `TalentCatalog.BillyTree`/`TalentVisuals.Billy.cs`)
plus Polygon-only prototype `Loadouts.Hei` (`HeiQ`, `HeiW`, `HeiD`), batch-optimized Fuyuki
(`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`, `MapPropViews`,
`CaptureZoneEditorWindow`, `MapNightLight`), 5 Masters & Seals (`Loadouts`, incl. Emiya Shirou stages 1–6),
Rounds & Economy (`RoundState` 5×3 capture zones + KOTH overtime/shrink, Grail 3 boons, Relics,
`Simulation.Rematch`, 12 Base Shop items incl. `ItemId.DustOfAppearance`, `ItemId.TeterivBeer` & `ItemId.DoomShroom`,
ward stock pools, `BlackMarketState` incl. `ItemId.BlinkDagger`, `ItemId.Contract` & `ItemId.CraftBeer`), unified
server-timeline 60 Hz netcode (`GameNet`, `ClientPrediction`, `RemoteInterpolation`, `ServerInputQueue`), lobby/draft +
3D stage & podium (`MatchMenu`, `LobbyStagePreview`, `MatchPodiumStage`), Codex & Patch Notes (`CodexPanel`,
`PatchNotesPanel`, `DescriptionBlocks`), fog of war (`FogOfWarView`), 3-style HUD (`HudStyleEngine`, `HeroPanel`,
`DuelTopBar`, `ScoreboardPanel`, `HudMinimap`, `UnitBars`, `UnitBars.AmmoDrum.cs`, `FirstPersonAimOverlay`,
`PlayerInput`, `ContractTargetPanel`), outline/decals/Sumi-E/NoirAim (`HoverOutlineRenderFeature`,
`HoverOutlineRenderFeature.NoirAim.cs`, `Assets/Fbt/View/Resources/NoirAim.shader`,
`Assets/Fbt/View/Resources/HeroTranslucent.shader`, `GameCursor`), F10 dummy (`TrainingDummyState`,
`GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), FBX/VFX/MDX pipelines (`VmdlModelImporter`, `BillyFpsImporter`,
`VfxPlayer`, `MdxInstance`, `UnitViews.Bisection.cs`), Windows delta launcher (`ReleasePublisherWindow`), and
EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-11)

- **Billy knife hit VFX rework** (`billy_knife_hit.vpcf.txt`, `billy_knife_backstab.vpcf.txt`, `AbilityVisuals.Billy.cs`,
  `HeroVisuals.cs`, `UnitViews.BillyVfx.cs`, `UnitViews.Billy3pKnife.cs`): replaced blinding gunshot-impact flash
  (`AbilityVisual.BillyHitsparksFx` / `AbilityVisual.BillyBurstDFx`) on knife strikes with alpha-blended steel/crimson
  crescent slash + compact spark trails (`AbilityVisual.BillyKnifeHitFx`, `AbilityVisual.BillyKnifeBackstabFx`, no
  deferred light) and softened 3P additive knife slash/stab glare; revolver bullet impacts unchanged.
- **Billy 3P jump animations (`jump` & `jump_gun`)** (`Billy_model.fbtmodel.json`, `VmdlModel.cs`,
  `VmdlModelImporter.cs`, `UnitViews.Billy.cs`, `BillyModelTests.cs`): imported `Billy_jump.fbx` &
  `Billy_jump_gun.fbx` (normalized armature scale `35 -> 100`), added `VmdlModel.Clip.BakeStaticBones` to preserve
  unkeyed wrist/finger/body poses, retimed frames `5..26` to match Core `0.667` s airtime + `0.20` s landing
  recovery, and wired gun-vs-knife/holstered jump playback with `BillyD.JumpVelocity` phase sync.
- **Merged Billy the Kid + FPS fixes (`56240ef8`)**: full 7th playable Servant (`Loadouts.Billy`), Red 1 FPS
  mode + CS2 knives/gloves (`UnitViews.BillyKnifeRigs.cs` non-Driver bindpose normalization, MSAA viewmodel depth
  fix in `HoverOutlineRenderFeature.NoirAim.cs`, halved FPS Q damage `BillyTalents.FirstPersonQDamageMult = 0.5f`).
- **Polygon-only prototype hero Hei (`Loadouts.Hei`)** (`hei.fbtmodel.json`, `HeiD.cs`, `HeiQ.cs`, `HeiW.cs`,
  `MapWorld.Obstacles.cs`, `PlayerInput.Grapple.cs`, `UnitViews.Hei.cs`, `UnitViews.HeiPose.cs`,
  `UnitViews.HeiWire.cs`, `HeiTests.cs`): sandbox-only hero with electric dagger, 3D snap-pull grapple, and `?` HP.

## Not committed

- Local HUD font assets, `Assets/Settings/PC_RPAsset.asset`, Unity project settings, Metal Bat audio source files,
  and the exception log.

## Open threads, in order

1. Play-mode feel check of **Billy the Kid** (Red 1 FPS, 3P knife, CS2 inspect/skins) & **Hei** (Polygon grapple/dagger/`?` HP bar); design Billy Red 2 when requested.
2. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectile smoothness).
3. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) placeholder WC3 VFX; expand Hei's kit when requested.
