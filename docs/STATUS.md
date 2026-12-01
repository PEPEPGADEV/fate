# Status

Snapshot of the project; history is in git. Last update: 2026-12-01.

## Where we are

Steps 4–7 done (2026-11-29): Ikki, Zenitsu & Vespa Crabro kits, batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`,
`FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`), 4 Masters & Seals (`Loadouts`), Rounds & Economy
(`RoundState`, `RoundState.InBuyPhase`, Grail, Relics, `Simulation.Rematch`), 9 Base Shop items,
Kiritsugu's Black Market (`BlackMarketState`, `BlackMarketPanel`), lobby & two-stage draft + pause/reconnect
(`GameNet`, `LobbyPhase`, `MatchMenu`), Codex & Kit Inspector (`CodexPanel`, `KitInspectorView`),
fog of war (`MapNavGrid.HasLineOfSight`, `MapNavGrid.CliffSightHeight`, `Simulation.IsVisibleToTeam`,
`FogOfWarView`), MOBA HUD & inspection (`HeroPanel`, `DuelTopBar`, `ScoreboardPanel`, `HudMinimap`,
`UnitBars`, `PlayerInput`), outline/cursors & hero translucency (`HoverOutlineRenderFeature`,
`Assets/Fbt/View/HoverOutline.shader`, `Assets/Fbt/View/Resources/HeroTranslucent.shader`, `GameCursor`),
F10 dummy & hitboxes (`TrainingDummyState`, `GameNet.ShowHitboxes`), `.fbtmodel.json` & `.vmdl` FBX import
(`VmdlModelImporter`), Source 2 `.vpcf` & WC3 `.mdx` VFX (`VfxPlayer`, `MdxInstance`, `Wc3MdxImporter`),
`ViewClock` time scaling, and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`: 796/796 green).

## Last session (2026-12-01)

- Full audit & fix pass across `Fbt.Core`, `Fbt.Net`, `MapNavGrid`, and `Fbt.View`/HUD + split clash callouts
  (`SimEventKind.AttackClash` / `SimEventKind.DefensePierced`), `CombatAuditFixTests`, `LayerAuditFixTests`,
  and updated `docs/API_INDEX.md`.
- Added Unity-native FBX import (`VmdlModelImporter` supports `.fbtmodel.json` + direct `.png` materials without
  `.vmat`, paired with external 3ds Max NeoDex `Export to Unity?` preserving non-uniform bone scales and
  deduplicating only duplicate bone names); kept `Bodygroups` for instant CrossFade visibility under Legacy `Animation`.
- Added runtime hero alpha transparency (`Assets/Fbt/View/Resources/HeroTranslucent.shader` using UniversalFragmentPBR
  for 1:1 URP Lit lighting + whole-unit Pass 4 depth pre-pass in `Assets/Fbt/View/HoverOutline.shader` &
  `HoverOutlineRenderFeature`) for stealth and `ItemId.VanishStep` in `UnitViews`; verified in Play Mode on Ikki & Vespa
  (rejected `Fbt/ParticleModel` due to `SampleSH * 0.4` dim/warm shift and per-mesh double-alpha overlap).

## Not committed

`ProjectSettings/UnityConnectSettings.asset` (noisy Unity editor toggle, intentionally excluded).

## Open threads, in order

1. Play Mode & MPPM visual/feel check: Kiritsugu bullet vs Zenitsu dash + clash/pierce callouts, `GameNet.RequestReturnToDraft` & QuickPlay 1v1 join, Fog of War, Fuyuki edge dashes, and first hero import via NeoDex `Export to Unity?` → FBX.
2. Replace/rework **Vespa F** (`VespaF` — Lightning Fast) VFX visuals (placeholder recolored WC3 effects need visual overhaul).
3. Port next hero (Nanaya) or remaining Ikki book particles when requested; tune 1280×720 HUD spacing if needed.
