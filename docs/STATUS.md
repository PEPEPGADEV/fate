# Status

Snapshot of the project; history is in git. Last update: 2026-12-04.

## Where we are

Steps 4–7 done: Ikki, Zenitsu, Vespa Crabro, Li Shuwen (full `Q W E D F R T G` kit incl. `LiShuwenT`) & Lei Heng
(`Loadouts.LeiHeng`) playable kits (skills, G combos & 14-node talent trees via `TalentCatalog`), batch-optimized
Fuyuki (`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`, `MapNightLight`), 4 Masters
& Seals (`Loadouts`), Rounds & Economy (`RoundState`, Grail, Relics, `Simulation.Rematch`, 9 Base Shop items,
`BlackMarketState`), lobby & draft + pause/reconnect (`GameNet`, `LobbyPhase`, `MatchMenu`), 3D end-of-match awards
podium (`MatchAwards`, `MatchPodiumStage`, `MatchPodiumMeshes`, `MatchPodiumOverlay`), Codex (`CodexPanel`,
`KitInspectorView`), fog of war (`MapNavGrid.HasLineOfSight`, `FogOfWarView`), architectural 3-style `Q W E D F R T G`
HUD & 3D stage Main Menu (`LobbyStagePreview`, `HudStyleEngine`, `DuelHeaderChrome`, `HudSurfaceTextures`, `HudChrome`,
`HudBars.cs`, `HeroPanel`, `DuelTopBar`, `ScoreboardPanel`, `HudMinimap`, `UnitBars`, `PlayerInput`), outline/cursors &
translucency (`HoverOutlineRenderFeature`, `Assets/Fbt/View/Resources/HeroTranslucent.shader`, `GameCursor`), F10 dummy
& hitboxes (`TrainingDummyState`, `GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), `.fbtmodel.json`/`.vmdl` FBX
import (`VmdlModelImporter`), Source 2 `.vpcf` & WC3 `.mdx` VFX (`VfxPlayer`, `MdxInstance`, `Wc3RibbonStrip.cs`,
`Wc3MdxImporter`), bespoke Lei Heng Limbus VFX/audio & lethal 3D bisection (`LeiHengSlash.shader`, `LeiHengVfx.shader`,
`UnitViews.LeiHengThrusters.cs`, `UnitViews.LeiHengFx.cs`, `UnitViews.LeiHengAudio.cs`, `UnitViews.Bisection.cs`),
Windows delta launcher (`ReleasePublisherWindow`, `Tools/Launcher/publish-release.ps1`), and EditMode suites
(`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-04)

- **Lei Heng kit, bespoke Limbus VFX/audio, G-combo rework & 3D vertical bisection** (`Loadouts.LeiHeng`,
  `Assets/Art/Heroes/lei_heng/lei_heng.fbx`, `LeiHengCombo.cs`, `UnitViews.Bisection.cs`, `MeshBisector.cs`,
  `UnitViews.LeiHeng.cs`, `UnitViews.LeiHengThrusters.cs`, `UnitViews.LeiHengFx.cs`, `UnitViews.LeiHengComboFx.cs`,
  `UnitViews.LeiHengAudio.cs`, `LeiHengSlash.shader`, `LeiHengVfx.shader`, `LeiHengTests.cs`): full kit with
  Tigermark/Savage rounds, 6-nozzle thrusters, ultra-low crouch & pass-through G combo, `520` u non-lethal knockback,
  and solid above-ground 3D vertical bisection on lethal finisher.
- **3D End-of-Match Podium, 3-style UI & open-stage Draft, `VespaCombo` reflection** (`MatchAwards`,
  `MatchPodiumStage`, `MatchPodiumMeshes`, `MatchPodiumOverlay`, `HudStyleEngine`, `LobbyStagePreview`, `VespaCombo`).
- **Li Shuwen T (One-Inch Punch) & WC3 Classic SD `.mdx` parity** (`LiShuwenT`, `LiShuwenTStanceModifier`,
  `SimEventKind.AbilityCue`, `UnitViews.LiShuwenT.cs`, `HudModifiers.LiShuwen.cs`, `MdxInstance`,
  `Assets/Fbt/View/Vfx/Wc3Mdx.shader`, `LiShuwenTTests`): merged from `origin/main` (`cc78775`).

## Not committed

None.

## Open threads, in order

1. Play Mode & MPPM visual/feel check: Lei Heng G combo & 3D bisection, Li Shuwen T slow-walk & One-Inch Punch, 3D podium & 3-style HUD, Vespa Hwando/Gungnir/Rend Space, WC3 SD VFX parity.
2. Rework `VespaF` VFX.
3. Port next hero (Nanaya) or remaining Ikki book particles when requested.
