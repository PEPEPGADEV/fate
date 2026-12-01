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
(`VmdlModelImporter`), Source 2 `.vpcf` (sprites/trails/ropes/models/projected decals/lights/sound) & WC3 `.mdx`
VFX (`VfxPlayer`, `MdxInstance`, `Wc3MdxImporter`), Windows release launcher (`ReleasePublisherWindow`,
`Tools/Launcher/publish-release.ps1`), and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`: 812/812 green).

## Last session (2026-12-01)

- **Vespa Crabro** Shin/Mang passive, personal relic, voice & VFX polish (`VespaD.cs`, `ShinModifier`,
  `MangModifier`, `VespaBleedModifier`, `ItemId.VespaRelic`, `UnitViews.VespaMang.cs`,
  `UnitViews.VespaShin.cs`, `UnitViews.VespaVoice.cs`, `HudModifiers.Vespa.cs`, `MangRing.shader`,
  `ShinAura.shader`, `ShinParticle.shader`, `VespaRelicTests`, `VespaRelicPresentationTests`):
  `0..1000` Shin/Mang resource cycle with volumetric weapon rings & flowing aura, `Modifier.DefenseLevelBonus`
  split from `Modifier.CombatLevelBonus`, Harpoon moved to slot R (`Loadouts.Slots`), Distortion Detective
  relic (`VespaF.HasFreePathing` free pathing + `VespaBleedModifier` cast-proc bleed & `vespa_bleed.mdx`),
  Vespa voice lines & SFX (`Assets/Art/Audio/Resources/Audio/Vespa/Voice`), and `VmdlModelImporter` loop-seam
  and boundary-tangent fixes.
- WC3 MDX runtime & shader audit + fixes (`MdxInstance`, `MdxInstance.Emitters.cs`, `MdxTrack.cs`,
  `MdxParser`, `VfxPlayer.Wc3.cs`, `Assets/Fbt/View/Vfx/Wc3Mdx.shader`, `Wc3MdxSpecTests`):
  ribbon age-based UV + visibility-gap strip breaks + stationary gravity, `Wc3DrawCommand.FadeOpaque`
  for `MdxFilterMode.None`/`MdxFilterMode.Transparent`/`MdxFilterMode.AlphaKey`, `DontInherit*`
  child-pivot orbit & negative-scale decomposition, cached-camera billboard `MdxInstance.Step`
  emission & lock precedence, inverse-transpose skinned normals, spawn-locked XY-quads, static alpha
  fallbacks, hemisphere-aligned SQUAD, and stable keyframe sorting.

- Full audit & fix pass across `Fbt.Core`, `Fbt.Net`, `MapNavGrid`, and `Fbt.View`/HUD (`SimEventKind.AttackClash`
  / `SimEventKind.DefensePierced`, `PredictedEventFilter`, `CombatAuditFixTests`, `LayerAuditFixTests`).
- Unity-native FBX import (`VmdlModelImporter` `.fbtmodel.json` + direct `.png`, keeping `Bodygroups`), runtime
  hero translucency (`Assets/Fbt/View/Resources/HeroTranslucent.shader` + `HoverOutlineRenderFeature` Pass 4;
  rejected `Fbt/ParticleModel` due to `SampleSH * 0.4` shift & double-alpha seams), and Windows delta launcher.
- Full docs & rules catch-up pass across `docs/DECISIONS.md`, `docs/ARCHITECTURE.md`, `docs/VFX_RUNTIME.md`,
  `docs/ABILITIES.md`, `docs/ROADMAP.md`, `.agents/rules/*`, and added proactive doc-sync rule in `AGENTS.md`.

## Not committed

Nothing.

## Open threads, in order

1. Play Mode & MPPM visual/feel check: Kiritsugu bullet vs Zenitsu dash + clash/pierce callouts, `GameNet.RequestReturnToDraft` & QuickPlay 1v1 join, Fog of War, Fuyuki edge dashes, and first hero import via NeoDex `Export to Unity?` → FBX.
2. Replace/rework **Vespa F** (`VespaF` — Lightning Fast) VFX visuals (placeholder recolored WC3 effects need visual overhaul).
3. Port next hero (Nanaya) or remaining Ikki book particles when requested; tune 1280×720 HUD spacing if needed.
