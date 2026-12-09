# Status

Snapshot of the project; history is in git. Last update: 2026-12-09.

## Where we are

Steps 1–7 done: 7 Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat with full `Q W E D F R T G`
kits & 14-node talent trees via `TalentCatalog`/`TalentTreePanel`, plus local **Billy the Kid** `Loadouts.Billy`
with full `Q W E D F R T G` kit, `ItemId.BillyRelic` unlocking first-person `BillyCombo`, and revolver-cylinder + 8-bullets
talent display via `TalentCatalog.BillyTree`/`TalentVisuals.Billy.cs`),
batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`,
`MapPropViews`, `CaptureZoneEditorWindow`, `MapNightLight`), 5 Masters & Seals (`Loadouts`, incl. Emiya Shirou
stages 1–6), Rounds & Economy (`RoundState` 5×3 capture zones + KOTH overtime/shrink, Grail 3 boons, Relics,
`Simulation.Rematch`, 12 Base Shop items incl. `ItemId.DustOfAppearance`, `ItemId.TeterivBeer` &
`ItemId.DoomShroom`, ward stock pools,
`BlackMarketState` incl. `ItemId.BlinkDagger`, `ItemId.Contract` & `ItemId.CraftBeer`), unified server-timeline
60 Hz netcode (`GameNet`, `ClientPrediction`, `RemoteInterpolation`, `ServerInputQueue`), lobby/draft + 3D stage &
podium (`MatchMenu`, `LobbyStagePreview`, `MatchPodiumStage`), Codex & Patch Notes (`CodexPanel`, `PatchNotesPanel`,
`DescriptionBlocks`), fog of war (`FogOfWarView`), 3-style HUD (`HudStyleEngine`, `HeroPanel`, `DuelTopBar`,
`ScoreboardPanel`, `HudMinimap`, `UnitBars`, `UnitBars.AmmoDrum.cs`, `FirstPersonAimOverlay`, `PlayerInput`,
`ContractTargetPanel`), outline/decals/Sumi-E/NoirAim (`HoverOutlineRenderFeature`, `HoverOutlineRenderFeature.NoirAim.cs`,
`Assets/Fbt/View/Resources/NoirAim.shader`, `Assets/Fbt/View/Resources/HeroTranslucent.shader`, `GameCursor`),
F10 dummy (`TrainingDummyState`, `GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), FBX/VFX/MDX pipelines
(`VmdlModelImporter`, `BillyFpsImporter`, `VfxPlayer`, `MdxInstance`, `UnitViews.Bisection.cs`), Windows delta launcher
(`ReleasePublisherWindow`), and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-09)

- **Vertical left-wall FPS HUD (`.fp-mode-hud`)** (`HudBars.cs`, `HeroPanel.cs`, `HeroPanel.MasterAndTooltips.cs`,
  `HeroPanel.Resources.cs`, `ScoreboardPanel.cs`, `GameHud.cs`, `GameHud.uxml`, `GameHud.uss`): slim `126` px
  left-edge vertical rail (vertical Master `SealPipsView` + skills + `GradientBar` HP above vertical Hero skills/combo +
  vertical `GradientBar` HP blade across all 3 themes), adjacent `#buff-bar`, right-side tooltips, and
  `ScoreboardPanel.SetFirstPersonHud` keeping `#dummy-dps-card` top-right off the minimap.
- **Billy Red 1 knife balance, 3P knife visuals, FPS item targeting/raycast & CS2 inspect** (`BillyTalents.cs`,
  `BillyD.FirstPerson.cs`, `BillyFirstPersonTests.cs`, `MapWorld.cs`, `PlayerInput.FirstPerson.cs`,
  `FirstPersonAimOverlay.cs`, `FirstPersonAimOverlay.TargetLock.cs`, `UnitViews.Billy3pKnife.cs`,
  `UnitViews.BillyKnives.cs`, `TalentVisuals.Billy.cs`, `PatchNotesPanel.cs`): flat `40 / 80 / 120` backstab knife
  nerf, swap/cast lock during `BillyD.KnifeAttackCooldown`, real-damage bhop reset + slower ramp, 3P CS2 knife & slash
  animations, projected FPS target-lock circle + `MapWorld.RayGroundOrWall` point casts, and Valve-exact CS2 R-cancel &
  Talon/Skeleton spin loops.
- **Billy Red 1 CS2 skins, jump mute & locked Red 2** (`Talents.cs`, `GameSettings.cs`, `SettingsMenu.FirstPerson.cs`,
  `Assets/Fbt/View/Resources/NoirAim.shader`, `GameSettingsTests.cs`, `TalentTests.cs`): 9 knife + 7 glove CS2 skins
  (46 textures, chromatic PBR sheen), `GameSettings.FirstPersonJumpSound`, calibrated revolver grip, and locked Red 2.

## Not committed

- **Billy the Kid** full `Q W E D F R T G` kit, White 1–8, Yellow 1–4, Red 1 (`BillyTalents.FirstPerson`) & locked Red 2,
  CS2 rigged knife/hand viewmodels, 46 CS2 skins, 3P knife visuals, FPS item lock/raycast, split HUD & tests (local only).
- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`, `Packages/packages-lock.json`, and `ProjectSettings/` untouched.

## Open threads, in order

1. Play Mode feel check of Billy Red 1 knife balance (40/80/120, swap lock), bhop damage reset, 3P knife & slashes, FPS item target-lock circle + wall/ground raycast, and CS2 R-cancel / Talon spin; design Billy Red 2 when requested.
2. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectile smoothness).
3. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) placeholder WC3 VFX.
