# Status

Snapshot of the project; history is in git. Last update: 2026-12-01.

## Where we are

Steps 4–7 done: Ikki, Zenitsu & Vespa Crabro kits, batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`,
`FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`, `MapNightLight`), 4 Masters & Seals (`Loadouts`),
Rounds & Economy (`RoundState`, Grail, Relics, `Simulation.Rematch`), 9 Base Shop items, Black Market
(`BlackMarketState`, `BlackMarketPanel`), lobby & two-stage draft + pause/reconnect (`GameNet`, `LobbyPhase`,
`MatchMenu`), Codex (`CodexPanel`, `KitInspectorView`), fog of war (`MapNavGrid.HasLineOfSight`, `FogOfWarView`),
MOBA HUD (`HeroPanel`, `DuelTopBar`, `ScoreboardPanel`, `HudMinimap`, `UnitBars`, `PlayerInput`), outline/cursors
& hero translucency (`HoverOutlineRenderFeature`, `Assets/Fbt/View/Resources/HeroTranslucent.shader`, `GameCursor`),
F10 dummy & hitboxes (`TrainingDummyState`, `GameNet.ShowHitboxes`), `.fbtmodel.json`/`.vmdl` FBX import
(`VmdlModelImporter`), Source 2 `.vpcf` & classic WC3 `.mdx` VFX (`VfxPlayer`, `MdxInstance`, `Wc3RibbonStrip.cs`,
`Wc3MdxImporter`), Windows delta launcher (`ReleasePublisherWindow`, `Tools/Launcher/publish-release.ps1`),
and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`: 821/821 green).

## Last session (2026-12-01)

- Talent tree scaffold (`Talents.cs`, `TalentTier`, `TalentNodeDef`, `TalentCatalog`,
  `Simulation.AddTalentCurrency`, `Simulation.UnlockTalent`, `Simulation.ResetTalents`,
  `MatchActionKind.UnlockTalent`, `GameNet.RequestUnlockTalent`, `TalentTreePanel`, `TalentVisual`,
  `TalentTests`, `TalentPresentationTests`): 14-node bottom-up binary skill tree (8 White -> 4 Yellow
  -> 2 Red) with three separate tier currencies, compact snapshot sync, HUD button & procedural
  `Painter2D` modal, and F10 sandbox currency/reset controls (no gameplay effects yet).
- Zenitsu combo minimal HUD (`Ability.HidesHud`, `Simulation.HidesHud`, `ZenitsuCombo`,
  `ZenitsuComboDash.ActiveWindowFraction`, `GameHud`, `HeroPanel`, `MatchMenu`, `ScoreboardPanel`,
  `GameHud.uss`): during combo flight (`ZenitsuCombo.InFlight`), hides all HUD chrome except the
  centered Q button (with radial charge ring) and restores everything on combo end.
- Two-sided hero PBR shading (`Assets/Fbt/View/Resources/HeroLitTwoSided.shader`, `VmdlModel.TwoSidedMaterials`,
  `VmdlModelImporter`, `Assets/Fbt/View/Resources/HeroTranslucent.shader`, `Assets/Fbt/View/HoverOutline.shader`):
  respects `twoSided` from `.fbtmodel.json` (NeoDex `Export to Unity?`) and `F_RENDER_BACKFACES 1` from `.vmat`
  (Vespa) with backface normal flipping; verified on `Assets/Art/Heroes/li_shuwen/li_shuwen.fbx` and `vespa.fbx`.
- Unified WC3 ribbon architecture (`Wc3RibbonStrip.cs`, `Wc3RibbonTrail`, `MdxInstance.Emitters.cs`, `VfxPlayer.Wc3.cs`,
  `UnitViews.Ikki.cs`): merged `Wc3RibbonTrail` & `MdxInstance` ribbons onto one core with sliding tail cutoff (incl. sole-segment
  live head), live-head commit, teleport/`MdxInstance.BreakRibbons` breaks (incl. Ikki F hand ribbons), stationary pause anchors,
  tail-edge-only additive fade (0.85..1.0, rejecting full-length linear double-fade), and post-animation `LateUpdate` sword ribbon sync.
- Restored URP main light shadows in `Assets/Settings/PC_RPAsset.asset` (2048 / 42 m / 2 cascades) and sped up EditMode tests
  (`TestData.EnsureNpcLoaded`/`TestData.FuyukiNav` cache, removed hot-loop NUnit boxing in `VfxClosureAuditHelper.CheckFinite`,
  `MapNavGridTests`, `MapNavigationTests`, `ZenitsuComboTests`; tagged Slow/AssetAudit categories without Explicit).
- **Vespa Crabro** Shin/Mang passive, personal relic, voice & VFX polish (`VespaD.cs`, `ShinModifier`,
  `MangModifier`, `VespaBleedModifier`, `ItemId.VespaRelic`, `UnitViews.VespaMang.cs`,
  `UnitViews.VespaShin.cs`, `UnitViews.VespaVoice.cs`, `HudModifiers.Vespa.cs`, `MangRing.shader`,
  `ShinAura.shader`, `ShinParticle.shader`, `VespaRelicTests`, `VespaRelicPresentationTests`):
  `0..1000` Shin/Mang resource cycle with volumetric weapon rings & flowing aura, `Modifier.DefenseLevelBonus`
  split from `Modifier.CombatLevelBonus`, Harpoon moved to slot R (`Loadouts.Slots`), Distortion Detective
  relic (`VespaF.HasFreePathing` free pathing + `VespaBleedModifier` cast-proc bleed & `vespa_bleed.mdx`),
  Vespa voice lines & SFX (`Assets/Art/Audio/Resources/Audio/Vespa/Voice`), and `VmdlModelImporter` loop-seam
  and boundary-tangent fixes.
- WC3 MDX runtime audit & fixes (`fd05af1`: `Wc3DrawCommand.FadeOpaque` for `MdxFilterMode.None`/`MdxFilterMode.Transparent`/`MdxFilterMode.AlphaKey`,
  `DontInherit*` child-pivot orbit & negative-scale decomposition, cached-camera billboard `MdxInstance.Step` & lock precedence,
  inverse-transpose skinned normals, spawn-locked XY-quads, static alpha fallbacks, hemisphere SQUAD, stable keyframe sort;
  kept `Assets/Fbt/View/Vfx/Wc3Mdx.shader` gamma/alpha lift curves untouched per user preference).

## Not committed

Nothing.

## Open threads, in order

1. Play Mode & MPPM visual/feel check: unified Ikki sword & F-hand ribbons + restored Fuyuki shadows, Kiritsugu bullet vs Zenitsu dash + clash/pierce callouts, `GameNet.RequestReturnToDraft` & QuickPlay 1v1 join, Fog of War, and first NeoDex FBX hero import.
2. Replace/rework **Vespa F** (`VespaF` — Lightning Fast) VFX visuals (placeholder recolored WC3 effects need visual overhaul).
3. Port next hero (Nanaya) or remaining Ikki book particles when requested; tune 1280×720 HUD spacing if needed.
