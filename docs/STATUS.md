# Status

Snapshot of the project; history is in git. Last update: 2026-12-03.

## Where we are

Steps 4–7 done: Ikki, Zenitsu, Vespa Crabro (full 14-node talent tree + both Red capstones),
and Li Shuwen kits; batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`,
`FuyukiNavBaker`, `MapNavGrid`, `MapNightLight`), 4 Masters & Seals (`Loadouts`), Rounds &
Economy (`RoundState`, Grail, Relics, `Simulation.Rematch`), 9 Base Shop items, Black Market
(`BlackMarketState`, `BlackMarketPanel`), lobby & two-stage draft + pause/reconnect (`GameNet`,
`LobbyPhase`, `MatchMenu`), Codex (`CodexPanel`, `KitInspectorView`), fog of war (`FogOfWarView`),
Dota `Q W E D F R T G` MOBA HUD (`HeroPanel`, `DuelTopBar`, `ScoreboardPanel`, `HudMinimap`,
`UnitBars`, `PlayerInput`), F10 dummy/hitboxes & solo non-switching enemy control (`TrainingDummyState`),
`.fbtmodel.json`/`.vmdl` FBX import (`VmdlModelImporter`), `.vpcf` & `.mdx` VFX (`VfxPlayer`,
`MdxInstance`, `Wc3RibbonStrip.cs`), Windows delta launcher (`ReleasePublisherWindow`), and
EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`). Live Play Mode & MPPM feel check pending.

## Last session (2026-12-03)

- **Vespa Crabro — Hwando Red talent & balance** (`VespaTalents.Hwando`, `VespaHwandoD`, `Vespa.cs`,
  `VespaD.cs`, `VespaET.cs`, `VespaGuard.cs`, `VespaModifiers.cs`, `VespaT.cs`, `Ability.cs`,
  `Simulation.cs`, `SimulationCombat.cs`, `SimulationDash.cs`, `IkkiT.cs`, `ZenitsuD.cs`,
  `UnitViews.VespaHwando.cs`, `UnitViews.VespaHwandoPose.cs`, `UnitViews.VespaHwandoSpinPose.cs`,
  `VespaHwandoTests`): added active D `VespaHwandoD` (`0.15` s cast, `25` s CD, `0.28` s 360° LVL 3
  spin reflect + knockback/stun via `Ability.HasActiveForm`), W multi-charge katana flurry, E
  `1050`-range LVL 2 slash wave + melee stun/knockback, E2 cast/dash stun immunity
  (`Ability.IgnoresStunDuringCast`/`Ability.IgnoresStunDuringDash`), and Shin `20%` lifesteal +
  `+1` shield LVL + once-per-round lethal-damage death save (`Ability.TryPreventLethalDamage`/
  `Ability.OnTargetSavedFromDeath`). Lowered baseline `VespaEStinger` and `VespaGuard` to LVL 2,
  moved baseline `ShinModifier.ShieldLevelBonus` into Hwando, and added LVL 1 `VespaT` cast shield
  to `VespaTalents.Instinct`.
- **Fuyuki School Campus & Konbini plaza** (`FuyukiSWParkBuilder`, `FuyukiGroundBaker`,
  `Assets/Data/Resources/Maps/fuyuki.nav.bytes`): extended NE diagonal front school stairs flush
  into a collinear east cheek wall, relocated two clipping vending machines onto the Konbini plaza,
  expanded granite paving on the triangular plateau, and rebaked prefabs/meshes/nav.

## Not committed

Nothing (docs & session changes committed and pushed to `main`).

## Open threads, in order

1. Play Mode & MPPM visual/feel check: Vespa Crabro **Hwando** (D spin, W flurry, E slash wave, E2 stun immunity, Shin lifesteal & death save), **Gungnir Mastery**, **Cautious Movement**, **Rend Space**, R2 poses, Dota `Q W E D F R T G` slot order, Li Shuwen kit, solo F10 training UX, and Fuyuki School/Matou/South Plaza updates.
2. Replace/rework **Vespa F** (`VespaF` — Lightning Fast) placeholder recolored WC3 VFX visuals.
3. Port next hero (Nanaya) or remaining Ikki book particles when requested; tune 1280×720 HUD spacing if needed.
