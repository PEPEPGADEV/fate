# Status

Snapshot of the project; history is in git. Last update: 2026-12-01.

## Where we are

Steps 4–7 done (2026-11-29): Ikki, Zenitsu & Vespa Crabro kits, batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`,
`FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`), 4 Masters & Seals (`Loadouts`), Rounds & Economy
(`RoundState`, 5 s `RoundState.InBuyPhase`, Grail, Relics, `Simulation.Rematch`), 9 Base Shop items,
Kiritsugu's Black Market (`BlackMarketState`, `BlackMarketPanel`), lobby & two-stage draft + pause/reconnect
(`GameNet`, `LobbyPhase`, `MatchMenu`), Codex & Kit Inspector (`CodexPanel`, `KitInspectorView`),
fog of war (`MapNavGrid.HasLineOfSight`, `MapNavGrid.CliffSightHeight`, `Simulation.IsVisibleToTeam`,
`FogOfWarView`), MOBA HUD & inspection (`HeroPanel`, `DuelTopBar`, `ScoreboardPanel`, `HudMinimap`,
`UnitBars`, `PlayerInput`), outline/cursors (`HoverOutlineRenderFeature`, `Assets/Fbt/View/HoverOutline.shader`,
`GameCursor`), F10 dummy & hitboxes (`TrainingDummyState`, `GameNet.ShowHitboxes`), Source 2 `.vpcf` &
WC3 `.mdx` VFX (`VfxPlayer`, `MdxInstance`, `Wc3MdxImporter`), `ViewClock` time scaling, and split EditMode
suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-01)

- Implemented third hero **Vespa Crabro** (`Loadouts.Vespa`, `VespaQ`, `VespaQRecast`, `VespaW`,
  `VespaE`, `VespaEStinger`, `VespaD`, `VespaF`, `VespaT`, `VespaTReturn`, `TremorModifier`,
  `YellowHarpoonModifier`, `LightningFastModifier`) with full KV data (`vespa.kv.txt`,
  `vespa_abilities.kv.txt`), imported `vespa.fbx` / `vespa_harpoon.fbx`, portraits
  (`vespa_portrait.png`, `vespa_top.png`) & skill/status icons (`vespa_f.png`,
  `vespa_lightning_fast.png`), dual combat/calm idle (`lancer2_idle` / `lancer2_idle_true`), audio
  under `Assets/Art/Audio/Resources/Audio/Vespa`, Source 2 `.vpcf` + recolored WC3 `.mdx` VFX
  (`UnitViews.Vespa.cs`, `UnitViews.VespaHarpoon.cs`, `AbilityVisuals.Vespa.cs`), screen shakes on
  E2/F/T1/T2, `0.05` s E cast-freeze, aligned flying/impaled 3D harpoon, and `VespaTests` /
  `VespaPresentationTests`.
- Tuned **Vespa Crabro** & HUD charges: raised `VespaT` range/speed (`1500` / `4200`) and
  `VespaTReturn` return speed (`6000`) with recolored yellow WC3 spear lightning
  (`vespa_spear_lightning_yellow.mdx`), made `VespaW` pending pokes survive rapid W recasts unless
  stunned/dead, moved `VespaEStinger` stack consumption to dash launch (preserving 3 stacks on Len
  prep cancel), made `VespaE` E2 shield (`immunity_sphere_buff_red.vpcf`) more transparent, upgraded
  `VespaF` sprint to `1500` speed with hero afterimage clones instead of body aura/trail and faster
  `8400`-speed `DashTerrainMode.PassThroughAndSettle` flurry dashes with `0.1` s turn pauses, and
  added a sky-blue recharge ring + top-right countdown badge on charge-based `HeroPanel` buttons.
- Fixed Windows music folder opening in `NativeFilePicker.OpenFolder` (path normalization +
  native ShellExecuteW).
- Added in-game Codex & Kit Inspector (`CodexCatalog`, `CodexPanel`, `KitInspectorView`), split
  deployable item logic (`SimulationItems.Deployables.cs`), refined nav/fog/Black Market/lobby polish,
  and updated `docs/ABILITIES.md`, `docs/API_INDEX.md`, `docs/ARCHITECTURE.md`, and `docs/DECISIONS.md`.

## Not committed

Nothing.

## Open threads, in order

1. Replace/rework **Vespa F** (`VespaF` — Lightning Fast) VFX visuals (placeholder recolored WC3 effects need visual overhaul).
2. Play Mode visual/feel check of Vespa Crabro kit, Lobby/Draft, Codex, Buy-Time & `ScoreboardPanel`, Fog of War & status FX, and F10 Smart Dummy + Hitboxes.
3. Port next hero (Nanaya) or remaining Ikki book particles when requested; tune 1280×720 HUD spacing if needed.
