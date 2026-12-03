# Status

Snapshot of the project; history is in git. Last update: 2026-12-03.

## Where we are

Steps 4–7 done: Ikki, Zenitsu, Vespa Crabro (full 14-node talent tree + both Red capstones) & Li Shuwen
kits (skills, G combos & talent trees via `TalentCatalog`), batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`,
`FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`, `MapNightLight`), 4 Masters & Seals (`Loadouts`),
Rounds & Economy (`RoundState`, Grail, Relics, `Simulation.Rematch`, 9 Base Shop items, `BlackMarketState`),
lobby & two-stage draft + pause/reconnect (`GameNet`, `LobbyPhase`, `MatchMenu`), Codex (`CodexPanel`,
`KitInspectorView`), fog of war (`MapNavGrid.HasLineOfSight`, `FogOfWarView`), Dota `Q W E D F R T G` MOBA HUD
(`HeroPanel`, `DuelTopBar`, `ScoreboardPanel`, `HudMinimap`, `UnitBars`, `PlayerInput`), outline/cursors & hero
translucency (`HoverOutlineRenderFeature`, `Assets/Fbt/View/Resources/HeroTranslucent.shader`, `GameCursor`),
F10 dummy & hitboxes (`TrainingDummyState`, `GameNet.ShowHitboxes`), `.fbtmodel.json`/`.vmdl` FBX import
(`VmdlModelImporter`), Source 2 `.vpcf` & classic WC3 `.mdx` VFX (`VfxPlayer`, `MdxInstance`, `Wc3RibbonStrip.cs`,
`Wc3MdxImporter`), Windows delta launcher (`ReleasePublisherWindow`, `Tools/Launcher/publish-release.ps1`),
and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-03)

- **Vespa Crabro audit, Hwando 1-HP removal & refactoring** (`VespaD`, `VespaW.cs`, `VespaT`, `VespaF`, `VespaCombo`,
  `Modifier.Anchors`, `SimulationOrders.cs`, `UnitViews.VespaFx.cs`, `AbilityVisual.For`, `VespaHwandoTests`):
  removed 1-HP death-save from `VespaTalents.Hwando` (and dead Core/Relic hooks), fixed cast-start reaction stuns
  vs `VespaEStinger`, downed/parked Master harpoon release, `VespaF` blink-stack spoofing, `VespaCombo` victim
  anchoring (`Modifier.Anchors`), and `VespaW` defense/hull settle; split `VespaW.cs` & `UnitViews.VespaFx.cs`,
  removing 3 files from `DocsFreshnessTests` legacy line-cap exceptions.
- **Agent rules, API index & tech-debt cleanup** (`AGENTS.md`, `.agents/rules`, `ApiIndexGenerator`,
  `DocsFreshnessTests`, `Unit.FindAbility`, `SimEventKind.DashHit`, `UnitViews.FxHelpers.cs`):
  fixed 24 KB rule truncation, expanded `docs/API_INDEX.md`, eliminated shared `Fbt.Core` hero leaks via role
  interfaces (`IChargeAbility`, `IRewindableResourceAbility`, `IAttackMoveBlinkAbility`), and unified View helpers.
- **Li Shuwen** talents, G combo & Q/W/E polish (`LiShuwenTalents`, `LiShuwenCombo`, `LiShuwenW`, `LiShuwenE`,
  `LiShuwenR`, `LiShuwenF`): W/E wall-slams, Yellow/Red talents, `LiShuwenCombo`, steerable Q cone (`VisionProfile`),
  and non-spending `Ability.CanCompleteCast` leash cancel.
- **WC3 Classic SD VFX restoration** (`Assets/Fbt/View/Vfx/Wc3Mdx.shader`, `MdxInstance`, `VfxPlayer.Wc3.cs`,
  `Wc3MdxImporter`): spec-faithful shading, sort order, X-locked billboarding, step visibility, and `49/49` `.mdx.bytes`.

## Not committed

Nothing.

## Open threads, in order

1. Play Mode & MPPM visual/feel check: Vespa Hwando/Gungnir/Guard/R2 poses/Rend Space, Li Shuwen talents & `LiShuwenCombo`, Dota `Q W E D F R T G` HUD & `Order.NoCancel`, WC3 SD VFX restoration, Fuyuki Matou/playground/school stairs, and Fog of War.
2. Replace/rework **Vespa F** (`VespaF` — Lightning Fast) placeholder recolored WC3 VFX visuals.
3. Port next hero (Nanaya) or remaining Ikki book particles when requested.
