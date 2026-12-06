# Status

Snapshot of the project; history is in git. Last update: 2026-12-07.

## Where we are

Steps 4–7 done: all 6 Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat) with full kits &
14-node talent trees (`TalentCatalog`), batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`,
`FuyukiNavBaker`, `MapNavGrid`, `MapPropViews`, `MapNightLight`), 5 Masters & Seals (`Loadouts`, incl. 7-stage Emiya Shirou),
Rounds & Economy (`RoundState` 5×3 dynamic capture zones, Grail 3 boons, Relics granting talent currency,
`Simulation.Rematch`, 10 Base Shop items incl. `ItemId.TeterivBeer`, `50%` base selling & RMB menu, `BlackMarketState`
incl. `ItemId.BlinkDagger`), lobby/draft + 3D stage & podium (`GameNet`, `MatchMenu`, `LobbyStagePreview`,
`MatchPodiumStage`), Codex (`CodexPanel`), fog of war (`FogOfWarView`), 3-style HUD (`HudStyleEngine`, `HeroPanel`,
`DuelTopBar`, `ScoreboardPanel`, `HudMinimap`, `UnitBars`, `PlayerInput`), outline/ground-decals/translucency/Sumi-E
(`HoverOutlineRenderFeature`, `Assets/Fbt/View/Resources/HeroTranslucent.shader`, `GameCursor`), F10 dummy & drawer
(`TrainingDummyState`, `GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), FBX/VFX/MDX/Limbus pipelines (`VmdlModelImporter`,
`VfxPlayer`, `MdxInstance`, `UnitViews.Bisection.cs`), Windows delta launcher (`ReleasePublisherWindow`), and EditMode
suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-07)

- **Metal Bat G rework («Жестокий Натиск»)** (`metal_bat_abilities.kv.txt`, `MetalBatCombo.cs`, `MetalBatD.cs`, `MetalBatModifiers.cs`, `Simulation.cs`, `Assets/Fbt/View/HoverOutline.shader`, `UnitViews.MetalBatComboFx.cs`, `UnitViews.LiShuwenGComboFx.cs`, `UnitViews.MetalBat.cs`, `UnitViews.MetalBatAudio.cs`, `UnitViews.MetalBatDemonAura.cs`, `AbilityVisuals.MetalBat.cs`, `HudModifiers.MetalBat.cs`, `CodexCatalog.cs`, `MetalBatTests.cs`): replaced single-target G with a `1.0` s windup → `6.0` s mobile `spell_channel` ground-pounding rampage (`-60%` MS, 360° LVL 3 `DefenseModifier`, dispellable-stun/knockback immunity, `24` slams at `0.25` s in `420` u AoE with stun & `2.2 × STR` cataclysm finisher), multi-victim `MetalBatCombo.HitVictims` cinematic camera + shake + Pass 9 manga impact frames, 3D boulder/crater VFX, synthesized cast-iron radiator-pipe clang SFX & continuous screaming, and `Simulation.CanAct` `!Simulation.IsEffectivelyStunned` movement fix.
- **Metal Bat damage balance audit & `MetalBatTalents.ProAthlete` expansion** (`metal_bat_abilities.kv.txt`, `MetalBatD.cs`, `MetalBatQ.cs`, `MetalBatE.cs`, `MetalBatF.cs`, `MetalBatR.cs`, `MetalBatT.cs`, `MetalBatTalents.cs`, `AbilityVisuals.MetalBat.cs`, `TalentVisuals.MetalBat.cs`, `CodexCatalog.cs`, `MetalBatTests.cs`): trimmed kit damage ~20–35% to match the post-2026-12-05 roster (`MetalBatQ` `2.2→1.6`, `MetalBatE` `1.8→1.45`, `MetalBatF` `0.55→0.40`/tick, `MetalBatR` `3.4→2.5`, `MetalBatDHeavyBall` `1.6→1.2` & Q bonus `0.8→0.6`, wall/unit/prop collisions `1.8/2.0/1.6→1.15/1.30/1.05`, props `3.4..2.2→2.4..1.55` & `MetalBatD.AirborneBattedMinMultiplier` `2.9→2.0`, `MetalBatTUnbroken` `3.0–7.5→2.2–5.2`, `MetalBatTCatch` `1.6/2.4→1.2/1.8`); lowered base prop caps (`MetalBatE.MaxPropsPerDash` `2→1`, `MetalBatR.MaxPropsLaunched` `3→2`) and expanded `MetalBatTalents.ProAthlete` with a 2nd Q charge (`IChargeAbility` on `MetalBatQ` w/ `MetalBatTalents.Baseball` charge refund & snapshot state) and `+1` launched object on E (`1→2`) and R (`2→3`).
- **Metal Bat hit-only Fighting Spirit** (`MetalBatD.cs`, `MetalBatCombo.cs`, `MetalBatQ.cs`, `MetalBatT.cs`, `MetalBatTalents.cs`, `AbilityVisuals.MetalBat.cs`, `TalentVisuals.MetalBat.cs`, `CodexCatalog.cs`, `MetalBatTests.cs`): removed free Fighting Spirit gain from launching street/W/R props, batting own/allied projectiles, and casting/whiffing G; `MetalBatD.SpiritOnBat` (`+8`/`+12` w/ `MetalBatTalents.SpiritGrip`) now triggers only on deflecting enemy projectiles or when launched props hit non-ward enemies (`MetalBatD.OnProjectileHit`), `MetalBatCombo` fills Spirit only on hitting an enemy, and wards/countered hits grant `0` Spirit.
- **Metal Bat v3 kit, Red 1 T anti-bypass counter, bespoke ground-shatter VFX, JP voiceover & demon aura** (`MetalBatD.cs`, `MetalBatT.cs`, `FuyukiNavBaker.Props.cs`, `MapPropViews.Debris.cs`, `UnitViews.MetalBatAudio.cs`, `UnitViews.MetalBatDemonAura.cs`, `Assets/Fbt/View/Vfx/Wc3Mdx.shader`, `Assets/Fbt/View/Vfx/MetalBatDemonAura.shader`): `MapPropKind.Manhole` road bake, `MapPropKind.Tire` contextual clutter, `MetalBatTUnbroken` dash-halt stagger (`0.66` s), 3 ground-shatter MDX + 3D debris/shards, `43` Normal/Low-HP JP voice lines + `32` SFX + G OST, HDR silver→crimson Spirit tinting, and Red 1 obsidian-blood demon aura.

## Not committed

Metal Bat full hero port (model, custom silver→crimson Spirit VFX + Red 1 Blood-Red Battle Demon aura, manga portrait/top banner, full 14-node talents & both Red T ultimates, full Normal/Low-HP JP voiceover + SFX + G OST, Core/View/Tools/Tests, Fuyuki `403`-prop + `5222`-road nav bake with contextual prop-batter-only clutter & `MapPropKind.Tire`, `API_INDEX.md`, docs) + pre-existing `Fonts/*.asset` / `ProjectSettings/` changes.

## Open threads, in order

1. Play Mode & MPPM feel check: Metal Bat G «Жестокий Натиск» (`1.0` s windup → `6.0` s mobile `spell_channel` pounding, radiator-pipe clang SFX + continuous screaming, multi-victim cinematic camera + shake + Pass 9 manga impact frames), Spirit reddening (`0 → 100 → 150`), Red 1 Blood-Red Battle Demon aura, contextual Fuyuki clutter (`MapPropKind.Tire`), audio mix, Red 1 T counter slam, and shattered-ground crater VFX.
2. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested.
3. Replace/rework **Vespa F** (`VespaF`) placeholder WC3 VFX visuals; port next hero when requested.
