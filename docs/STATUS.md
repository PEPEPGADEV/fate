# Status

Snapshot of the project; history is in git. Last update: 2026-12-07.

## Where we are

Steps 4–7 done: all 6 Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat) with full kits &
14-node talent trees (`TalentCatalog`), batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`,
`FuyukiNavBaker`, `MapNavGrid`, `MapPropViews`, `MapNightLight`), 5 Masters & Seals (`Loadouts`, incl. 7-stage Emiya Shirou),
Rounds & Economy (`RoundState` 5×3 dynamic capture zones, Grail 3 boons, Relics granting talent currency,
`Simulation.Rematch`, 11 Base Shop items incl. `ItemId.DustOfAppearance` & `ItemId.TeterivBeer`, per-team ward stock pools,
`50%` base selling & RMB menu, `BlackMarketState` incl. `ItemId.BlinkDagger` & `ItemId.Contract`), lobby/draft + 3D stage &
podium (`GameNet`, `MatchMenu`, `LobbyStagePreview`, `MatchPodiumStage`), Codex (`CodexPanel`), Patch Notes (`PatchNotesPanel`),
fog of war (`FogOfWarView`), 3-style HUD (`HudStyleEngine`, `HeroPanel`, `DuelTopBar`, `ScoreboardPanel`, `HudMinimap`,
`UnitBars`, `PlayerInput`, `ContractTargetPanel`), outline/ground-decals/translucency/Sumi-E (`HoverOutlineRenderFeature`,
`Assets/Fbt/View/Resources/HeroTranslucent.shader`, `GameCursor`), F10 dummy & drawer (`TrainingDummyState`,
`GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), FBX/VFX/MDX/Limbus pipelines (`VmdlModelImporter`, `VfxPlayer`,
`MdxInstance`, `UnitViews.Bisection.cs`), Windows delta launcher (`ReleasePublisherWindow`), and EditMode suites
(`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-07)

- **Merged Metal Bat with `origin/main` (`v0.6.1`) & adopted all new systems** (`Items.cs`, `Modifier.cs`, `SimulationCombat.cs`, `MetalBatT.cs`, `MetalBatD.cs`, `MetalBatF.cs`, `MetalBatTalents.cs`, `UnitViews.MetalBatAudio.cs`, `UnitViews.MetalBatDemonAura.cs`, `UnitViews.StatusFx.cs`, `UnitViews.Events.cs`, `MapPropViews.cs`, `MapPropViews.Meshes.cs`, `MapPropViews.Indicators.cs`, `HudModifiers.MetalBat.cs`, `PatchNotesPanel.cs`, `MetalBatDemonAura.shader`): appended `ItemId.MetalBatRelic = 25` & 7 `MetalBat*Modifier`s after `origin/main` IDs; guarded `Ability.TryInterceptDamage` against `ItemId.Contract` mirror damage; added `Simulation.IsVisibleToTeam` stealth/fog guards and `Unit.LastTeleportTick` updates to `MetalBatTCatch` / `MetalBatTUnbroken`; fixed Unity 6 `AudioLowPassFilter` warnings in `UnitViews.MetalBatAudio.cs` (reusing `Entry.VoiceAudio` + inactive `"MetalBatAudio"` 3D host); switched `MapPropViews` shield halo to bundled `Fbt/ShinParticle` and FoW checks to O(1) `FogOfWarView.TrySampleSimPointVisible`; adopted `ShinAura.shader` 2-octave Hash4 noise, zero-GC HUD/Core loops, and `PatchNotesPanel` `v0.6.1` + Codex `"НОВОЕ"` badges for Metal Bat.
- **Metal Bat G rework («Жестокий Натиск») & audio/camera polish** (`MetalBatCombo.cs`, `UnitViews.MetalBatComboFx.cs`, `UnitViews.MetalBatAudio.cs`, `UnitViews.LiShuwenGComboFx.cs`, `Assets/Fbt/View/HoverOutline.shader`): `1.0` s windup → `6.0` s mobile `spell_channel` pounding rampage (`-60%` MS, 360° LVL 3 defense, dispellable-stun/knockback immunity, `24` slams + cataclysm finisher), normal caster camera + victim-only crane camera / Pass 9 manga impact frames, and real metallic tonk/crash SFX + Wataru Hatano scream chain.
- **Metal Bat balance audit, hit-only Fighting Spirit & full v3 kit** (`metal_bat_abilities.kv.txt`, `MetalBat*.cs`, `MapProp.cs`, `SimulationProps.cs`, `FuyukiNavBaker.Props.cs`, `MapPropViews.Debris.cs`, `MetalBatTests.cs`): cross-roster damage trim (`20–35%`), `MetalBatTalents.ProAthlete` 2nd Q charge + E/R prop caps, hit-only Spirit gain, Red 1 T counter & Blood-Red Battle Demon aura, contextual Fuyuki clutter (`403` props, `5222` road cells), and synced stale `v0.6.1` Zenitsu/Li Shuwen test assertions.

## Not committed

None (all Metal Bat + `v0.6.1` merge changes committed and pushed to `main`; pre-existing local `Fonts/*.asset` / `ProjectSettings/` left untouched).

## Open threads, in order

1. Play Mode & MPPM feel check: Metal Bat G «Жестокий Натиск» & audio mix, Red 1 T counter & demon aura, `ItemId.Contract` picker & next-round activation, `ItemId.DustOfAppearance`/ward stock UI, upgraded Tohsaka/Kawarimi/Bat, Len stealth, `PatchNotesPanel` `v0.6.1` & Codex `"НОВОЕ"` badges.
2. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested.
3. Replace/rework **Vespa F** (`VespaF`) placeholder WC3 VFX visuals; port next hero when requested.
