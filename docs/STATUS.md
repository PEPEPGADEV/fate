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

- **Agent rules, API index & tech-debt cleanup** (`AGENTS.md`, `docs/STATUS.md`, `.agents/rules`,
  `ApiIndexGenerator`, `DocsFreshnessTests`, `Unit.FindAbility`, `Unit.FindModifier`, `SimEventKind.DashHit`,
  `WorldScale.ToRotation`, `UnitViews.FxHelpers.cs`, `UnitViews.LiShuwenCombo.cs`, `UnitViews.LiShuwenF.cs`):
  fixed 24 KB rule truncation, expanded `docs/API_INDEX.md` hooks/facades, eliminated all 14 concrete-hero
  leaks in shared `Fbt.Core` via role interfaces (`IChargeAbility`, `IRewindableResourceAbility`,
  `IAttackMoveBlinkAbility`), replaced `UnitViews.Vespa.cs` E2 hit-guessing & `UnitViews.NeedsHeroSnapTurn` chains with
  `SimEventKind.DashHit` & `IUnitLoadoutView.SnapsTurn`, and consolidated duplicate View helpers.
- **Vespa Crabro** Hwando & Gungnir Red talents, Dota `Q W E D F R T G` slot order & Fuyuki Matou/school polish
  (`VespaHwandoD`, `VespaTDash`, `VespaT`, `Order.NoCancel`, `FuyukiMatouBuilder`, `FuyukiSWParkBuilder`):
  added active D Hwando spin-reflect + W flurry + E wave + once-per-round death save, Gungnir harpoon dash,
  Stop-only cancel option, and Matou Residence / school stairs / playground map updates.
- **Li Shuwen** talents, G combo & Q/W/E polish (`LiShuwenTalents`, `LiShuwenCombo`, `LiShuwenW`, `LiShuwenE`,
  `LiShuwenR`, `LiShuwenF`): added W/E wall-slams, Yellow/Red talents, slot G `LiShuwenCombo`, steerable Q
  cone vision (`VisionProfile`), and non-spending `Ability.CanCompleteCast` leash cancel.
- **WC3 Classic SD VFX restoration** (`Assets/Fbt/View/Vfx/Wc3Mdx.shader`, `MdxInstance`, `VfxPlayer.Wc3.cs`,
  `Wc3MdxImporter`): restored spec-faithful linear additive/cutout/Lambert shading, sort order, X-locked
  billboarding, step visibility tracks, `DontInherit*` flags, and `49/49` local `.mdx.bytes` coverage.

## Not committed

Nothing.

## Open threads, in order

1. Play Mode & MPPM visual/feel check: Vespa Hwando/Gungnir/Guard/R2 poses/Rend Space, Li Shuwen talents & `LiShuwenCombo`, Dota `Q W E D F R T G` HUD & `Order.NoCancel`, WC3 SD VFX restoration, Fuyuki Matou/playground/school stairs, and Fog of War.
2. Replace/rework **Vespa F** (`VespaF` — Lightning Fast) placeholder recolored WC3 VFX visuals.
3. Port next hero (Nanaya) or remaining Ikki book particles when requested.
