# Status

Snapshot of the project; history is in git. Last update: 2026-12-03.

## Where we are

Steps 4–7 done: Ikki, Zenitsu, Vespa Crabro (full 14-node talent tree + both Red capstones) & Li Shuwen
kits (full `Q W E D F R T G` kit, `LiShuwenCombo` & talent tree via `TalentCatalog`), batch-optimized Fuyuki
(`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`, `MapNightLight`), 4 Masters
& Seals (`Loadouts`), Rounds & Economy (`RoundState`, Grail, Relics, `Simulation.Rematch`, 9 Base Shop items,
`BlackMarketState`), lobby & two-stage draft + pause/reconnect (`GameNet`, `LobbyPhase`, `MatchMenu`), Codex
(`CodexPanel`, `KitInspectorView`), fog of war (`MapNavGrid.HasLineOfSight`, `FogOfWarView`), Dota `Q W E D F R T G`
MOBA HUD (`HeroPanel`, `DuelTopBar`, `ScoreboardPanel`, `HudMinimap`, `UnitBars`, `PlayerInput`), outline/cursors
& hero translucency (`HoverOutlineRenderFeature`, `Assets/Fbt/View/Resources/HeroTranslucent.shader`, `GameCursor`),
F10 dummy & hitboxes (`TrainingDummyState`, `GameNet.ShowHitboxes`), `.fbtmodel.json`/`.vmdl` FBX import
(`VmdlModelImporter`), Source 2 `.vpcf` & classic WC3 `.mdx` VFX (`VfxPlayer`, `MdxInstance`, `Wc3RibbonStrip.cs`,
`Wc3MdxImporter`), Windows delta launcher (`ReleasePublisherWindow`, `Tools/Launcher/publish-release.ps1`),
and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-03)

- **Li Shuwen T — One-Inch Punch** (`LiShuwenT`, `LiShuwenTStanceModifier`, `SimEventKind.AbilityCue`,
  `UnitViews.LiShuwenT.cs`, `HudModifiers.LiShuwen.cs`, `AbilityVisuals.LiShuwen.cs`, `LiShuwenTTests`):
  added base-kit slot T unstoppable walk stance (`170` fixed speed, `35%` DR, normal-stun & knockback immune,
  proximity auto-trigger or manual T recast) into chest-contact crimson qi charge (`cqq`) and 4-tick escalating
  LVL 2 piercing shockwave cone (`LiShuwenD` 4-stack shred + `580` u blast), procedural slow-walk, and WC3 `.mdx` VFX.
- **WC3 Classic SD VFX & Ikki/Heracles `war3map.j` parity** (`Assets/Fbt/View/Vfx/Wc3Mdx.shader`, `MdxInstance`,
  `MdxInstance.Emitters.cs`, `MdxDefinition.cs`, `VfxPlayer.Wc3.cs`, `Wc3MdxImporter`): `MdxInstance.UnitScale`-only
  PRE2 head quads, foreshortened world-scaled PRE2 tails, coupled Both pairs, 2D gimbal cone, single-scaled model-space
  gravity, `mdx-m3-viewer` `setupgroups.ts` draw sorting, 4× aniso mip LOD `<= 2.0`, `51/51` `.mdx.bytes`.
- **Vespa Crabro audit, Hwando 1-HP removal & refactoring** (`VespaD`, `VespaW.cs`, `VespaT`, `VespaF`, `VespaCombo`,
  `Modifier.Anchors`, `SimulationOrders.cs`, `UnitViews.VespaFx.cs`, `AbilityVisual.For`, `VespaHwandoTests`):
  removed 1-HP death-save from `VespaTalents.Hwando`, hardened cast-start reaction stuns, Master harpoon release,
  `VespaF` blink-stack spoofing, `VespaCombo` anchoring, and split `VespaW.cs` & `UnitViews.VespaFx.cs`.
- **Agent rules, API index & tech-debt cleanup** (`AGENTS.md`, `.agents/rules`, `ApiIndexGenerator`,
  `DocsFreshnessTests`, `Unit.FindAbility`, `SimEventKind.DashHit`, `UnitViews.FxHelpers.cs`):
  fixed 24 KB rule truncation, expanded `docs/API_INDEX.md`, removed shared-`Fbt.Core` hero leaks via role interfaces.

## Not committed

None.

## Open threads, in order

1. Play Mode & MPPM visual/feel check: Li Shuwen T slow-walk & One-Inch Punch staging/VFX, Vespa Hwando/Gungnir/Guard/R2 poses/Rend Space, Li Shuwen talents & `LiShuwenCombo`, Dota `Q W E D F R T G` HUD, WC3 SD VFX restoration, Fuyuki polish, and Fog of War.
2. Replace/rework **Vespa F** (`VespaF` — Lightning Fast) placeholder recolored WC3 VFX visuals.
3. Port next hero (Nanaya) or remaining Ikki book particles when requested.
