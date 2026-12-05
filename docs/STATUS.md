# Status

Snapshot of the project; history is in git. Last update: 2026-12-05.

## Where we are

Steps 4–7 done: Ikki, Zenitsu, Vespa Crabro, Li Shuwen (`Q W E D F R T G`) & Lei Heng (`Loadouts.LeiHeng`) playable
kits, batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`,
`MapNightLight`), 4 Masters & Seals (`Loadouts`), Rounds & Economy (`RoundState`, Grail, Relics, `Simulation.Rematch`,
10 Base Shop items, `BlackMarketState`), lobby & draft + pause/reconnect (`GameNet`, `LobbyPhase`, `MatchMenu`), 3D
end-of-match awards podium (`MatchAwards`, `MatchPodiumStage`, `MatchPodiumMeshes`, `MatchPodiumOverlay`), Codex
(`CodexPanel`, `KitInspectorView`), fog of war (`MapNavGrid.HasLineOfSight`, `FogOfWarView`), architectural 3-style HUD
& 3D stage Main Menu (`LobbyStagePreview`, `HudStyleEngine`, `HeroPanel`, `DuelTopBar`, `ScoreboardPanel`, `HudMinimap`,
`UnitBars`, `PlayerInput`), outline/cursors & translucency (`HoverOutlineRenderFeature`, `GameCursor`), F10 dummy &
hitboxes (`TrainingDummyState`, `GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), `.fbtmodel.json`/`.vmdl` FBX import
(`VmdlModelImporter`), Source 2 `.vpcf` & WC3 `.mdx` VFX (`VfxPlayer`, `MdxInstance`, `Wc3MdxImporter`), bespoke Lei Heng
Limbus VFX/audio & lethal 3D bisection (`LeiHengSlash.shader`, `LeiHengVfx.shader`, `UnitViews.LeiHengThrusters.cs`,
`UnitViews.LeiHengSwordTrail.cs`, `UnitViews.LeiHengFx.cs`, `UnitViews.LeiHengAudio.cs`, `UnitViews.Bisection.cs`), Windows delta launcher
(`ReleasePublisherWindow`, `Tools/Launcher/publish-release.ps1`), and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-05)

- **Combo cooldown balance** (`vespa_abilities.kv.txt`, `VespaCombo.cs`, `lei_heng_abilities.kv.txt`, `LeiHengCombo.cs`, `VespaComboTests.cs`, `LeiHengTests.cs`): raised `VespaCombo` cooldown `120 → 240` s and `LeiHengCombo` cooldown `110 → 350` s.
- **RMB item context menu & half-price base selling** (`Items.cs`, `SimulationMatch.cs`, `SimulationState.Units.cs`, `GameNet.cs`, `HeroPanel.ItemMenu.cs`, `HeroPanel.Economy.cs`, `GameHud.uxml`, `GameHud.uss`, `CombatSystemsTests.cs`): enabled `50%` base-only selling for shop & Black Market items (preserving `10` s `100%` unused Base Shop grace via `ItemSlot.RefundCharges`), 1-by-1 and whole-stack selling with proportional `ItemId.PigBrick`/`ItemId.PigBrickPoint` refunds, and a Dota 2-style RMB context menu in `HeroPanel`.
- **Lei Heng & Vespa ground indicators, aim-cone fix, G-combo line corridor, R/G knockup+stun & HUD dock jitter fix** (`lei_heng_abilities.kv.txt`, `Ability.cs`, `Simulation.cs`, `SimulationDash.cs`, `LeiHengCombo.cs`, `LeiHengR.cs`, `VespaET.cs`, `VespaT.cs`, `HoverOutlineRenderFeature.cs`, `UnitViews.GroundDecals.cs`, `GameHud.AimOverlays.cs`, `PlayerInput.Overlays.cs`, `LeiHengTests.cs`, `VespaTests.cs`): converted `LeiHengCombo` Coins 1–5 capture/hit/indicator to a `300` u-wide pass-dash corridor (`LeiHengCombo.ComboLineHalfWidth` = `150` u) with guaranteed Coin 6 finisher hit + `280` u crater, added Tremor-independent `0.30` s vertical knockup & stun to `LeiHengR` inner slam (`155` u) and `LeiHengCombo` Finisher (`200` u), upgraded non-mipmapped dark-framed ground decals, fixed frontal aim cones (`Ability.ConeAngleHintFor`) + Q/W `280` u inner ring (`Ability.InnerRangeHintFor`), and eliminated 60 Hz 1 px `#bottom-dock` jitter on Master F2 selection.
- **Dynamic 15-zone capture layout & activation delay** (`RoundState.cs`, `SimulationMatch.cs`, `MapMetadata.cs`, `Assets/Art/Maps/Fuyuki/FuyukiMetadata.asset`, `MapWorld.cs`, `GameNet.cs`, `GameHud.Overlays.cs`, `HudMinimap.cs`, `FogOfWarView.cs`, `CaptureZoneTests.cs`): replaced fixed center zone with a `5 × 3` score-shifted layout (random Bot/Mid/Top lane), `25` s post-buy activation delay (`RoundState.DefaultZoneActivationDelay`), `20` s capture (`RoundState.ZoneCaptureTime`), dashed preview + countdown HUD, active-only zone fog sight, and Fuyuki `300` u/s reachability (`≥ 3` s margin).
- **Match talent currency progression** (`Unit.cs`, `Talents.cs`, `SimulationMatch.cs`, `SimulationState.Units.cs`, `TalentVisuals.cs`, `TalentTests.cs`): losing-team round heroes gain `+1` `TalentTier.White` per lost round up to `8` (`Unit.LostRoundWhiteTalentsGranted`), and `+1` `TalentTier.Yellow` once on first Holy Grail shard (`Unit.GrailYellowTalentGranted`).

## Not committed

None.

## Open threads, in order

1. Play Mode & MPPM feel check: Vespa LVL 0 pacing without Mang & `LVL 0` HUD badges, Vespa G solo damage (~1000) & Kiritsugu Break suppression, Lei Heng Red 1 tankiness, Red 2 1-bullet R + post-slam Overheat, Q/W speed-to-damage feel, and Capo IIII vs Zenitsu dash.
2. Rework `VespaF` VFX; port next hero when requested.
