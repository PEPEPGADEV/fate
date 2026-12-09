# Status

Snapshot of the project; history is in git. Last update: 2026-12-09.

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

## Last session (2026-12-09)

- **Merged Billy the Kid (`origin/codex/billy-fps-gameplay`) into `main`** (`Loadouts.Billy`, `Billy*.cs`,
  `UnitViews.Billy*.cs`, `FirstPersonAimOverlay*.cs`, `BillyFpsImporter.cs`, `SettingsMenu.FirstPerson.cs`,
  `TalentVisuals.Billy.cs`, `AbilityVisuals.Billy.cs`, `PatchNotesPanel.cs`, `BillyTests.cs`, `BillyFirstPersonTests.cs`):
  full 7th playable Servant (`Q W E D F R T G` + `ItemId.BillyRelic` + Red 1 permanent FPS mode, CS2 rigged
  knives/gloved hands + 46 skins, 3P knife visuals, vertical left-wall `.fp-mode-hud`, FPS item targeting/raycast,
  custom URP 3D bullets & trails, and Lei Heng/Vespa/Metal Bat balance updates), preserving `main` item balance.
- **Polygon-only prototype hero Hei (`Loadouts.Hei`)** (`hei.fbtmodel.json`, `hei.kv.txt`, `hei_abilities.kv.txt`,
  `Loadouts.SandboxHeroes`, `HeiD.cs`, `HeiQ.cs`, `HeiW.cs`, `MapWorld.Obstacles.cs`, `PlayerInput.Grapple.cs`,
  `UnitViews.Hei.cs`, `UnitViews.HeiPose.cs`, `UnitViews.HeiWire.cs`, `HeiTests.cs`): sandbox-only hero gating,
  1.99 m model scale, electric dagger `HeiQ`, 3D Newtonian snap-pull grapple `HeiW` with mid-air re-grapple chaining,
  gliding & crouch-slide landing, matte steel wire & pose rig, and mystery `?` enemy HP bar (`HeiD`).
- **Pure offline Polygon & balance sweep** (`GameNet.cs`, `GameNet.Lobby.cs`, `Items.cs`, `SimulationItems.cs`,
  `PatchNotesPanel.cs`): offline `GameNet.IsSoloSandbox`, verified lobby bind, VanishStep 1s fade, CraftBeer
  2000g/30s CD, DanteClock Purple tier 10000g/90s CD basic-dispellable, and targeted PigBrick dispel.

- **Billy FPS fixes & balance** (`UnitViews.BillyKnifeRigs.cs`, `HoverOutlineRenderFeature.NoirAim.cs`, `BillyTalents.cs`,
  `BillyQ.cs`, `AbilityVisuals.Billy.cs`, `TalentVisuals.Billy.cs`, `PatchNotesPanel.cs`, `BillyFirstPersonTests.cs`):
  normalized `cs2_gloves_pack.fbx` non-Driver glove bindposes, matched MSAA sample count on `_FbtNoirGunDepth`, and
  halved Red 1 FPS Q damage (`BillyTalents.FirstPersonQDamageMult = 0.5f`).

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`, `Packages/packages-lock.json`, and `ProjectSettings/`.

## Open threads, in order

1. Play-mode feel check of **Billy the Kid** (Red 1 FPS, 3P knife, CS2 inspect/skins) & **Hei** (Polygon grapple/dagger/`?` HP bar); design Billy Red 2 when requested.
2. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectile smoothness).
3. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) placeholder WC3 VFX; expand Hei's kit when requested.
