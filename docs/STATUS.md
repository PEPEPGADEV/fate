# Status

Snapshot of the project; history is in git. Last update: 2026-12-04.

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

## Last session (2026-12-04)

- **Lei Heng balance & bugs** (`LeiHengTalents.cs`, `LeiHengD.cs`, `LeiHengQ.cs`, `LeiHengR.cs`, `LeiHengF.cs`, `LeiHengModifiers.cs`, `Modifier.cs`, `Unit.cs`, `SimulationCombat.cs`, `lei_heng_abilities.kv.txt`, `AbilityVisuals.LeiHeng.cs`, `TalentVisuals.LeiHeng.cs`, `HudModifiers.LeiHeng.cs`): Red 2 `LeiHengR` spends 1 Savage bullet (`1.00×` base + speed scaling, `6` Burn), all `LeiHengR` casts defer `LeiHengOverheatModifier` until after slam, `LeiHengR` scales with bonus dash speed (`LeiHengR.LeapSpeedMult` + `LeiHengSlashDashBase.DashSpeedDamageFactor`, base `1.75×` / `+0.27×` / `+1.00×` -> `~4.38×` at 6 Tigermark, plus `+0.75×` base under Red 1 via `LeiHengTalents.Red1TanglecleaverBaseBonus`) with ammo speed text deduplicated to D & ammo buff; `LeiHengInnerStrengthModifier` grants `+7` Strength/stack (`Modifier.StrengthBonus`); Burn raised to `7` DPS/stack and exempted from Red 1/Overheat via `Modifier.AffectsDamageOverTime`; Red 1 survivability nerfed (`20` stacks, `0.5%` MR/stack, `10%` Shin DR, `12%` lifesteal, `0.5%` OOC regen -> `3761` max Magic EHP); Q/W dash speed-to-damage normalized (`1:1` cap `+100%`, base Q `0.90–1.80×` / W `0.95–1.90×`); fixed Capo IIII vs `Unit.IsDirectOnly` dashes, Red 1 full-ammo reload trap, and `LeiHengD.OnAttackBlockedByDefense`.
- **Vespa LVL 0, Combo nerf & passive Break** (`vespa_abilities.kv.txt`, `Vespa*.cs`, `Ability.cs`, `Dash.cs`, `SimulationState.Units.cs`, `SimulationCombat.cs`, `SimulationDash.cs`, `SimulationProjectile.cs`, `HeroPanel.MasterAndTooltips.cs`, `CodexCatalog.cs`, `KitInspectorView.cs`, `MatchMenu.cs`, `GameHud.uss`, `AbilityVisuals.Vespa.cs`, `TalentVisuals.Vespa.cs`, `HudModifiers.Vespa.cs`): added weak Combat LVL 0 plumbing (`DashParams.ClashesAtZeroLevel`, `Simulation.BoostWeakCombatLevel`, `Ability.HasCombatLevel`, `.lvl-0`) and lowered Vespa (`Q/Q2/W/E` = `0`, `E2/R/R2/D/F/Hwando E/Guard` = `1`, `G/Hwando D` = `2`); cut `VespaCombo` to `16× AGI` (`~840–1092` net solo); wired full `Unit.ArePassivesDisabled` suppression across Shin/Mang/Hwando/Bleed/Tremor flavors; fixed parried dashes reducing `VespaF` CD.
- **Cross-hero bugfixes & tests** (`Ikki.cs`, `IkkiT.cs`, `IkkiCombo.cs`, `ZenitsuChargedDash.cs`, `ZenitsuD.cs`, `ZenitsuQ.cs`, `ZenitsuE.cs`, `ZenitsuCombo.cs`, `SimulationCombat.cs`, `*Tests.cs`): DoTs no longer pop Reaction Charms; `IkkiT` Hit 2 & `ZenitsuChargedDash` respect `Simulation.WasHitCountered`; fixed `IkkiCombo` mirror `Unit.BaseTimeScale`, `IkkiF` blink stealth break, `ZenitsuD` round reset, `ZenitsuQ`/`ZenitsuE` full low-charge dash distance, and `ZenitsuCombo` center lightning hole; full `Fbt.Core.Tests` + `DocsFreshnessTests` green.
- **Base Shop item `ItemId.TeterivBeer` («Пиво "Тетерiв"»)** (`Items.cs`, `Modifier.cs`, `SimulationCombat.cs`, `SimulationItems.cs`, `SimulationMatch.cs`, `SimulationState.Units.cs`, `GameNet.cs`, `ItemVisuals.cs`, `HudModifiers.cs`, `CodexCatalog.cs`, `HeroPanel.cs`, `HeroPanel.Economy.cs`, `ScoreboardPanel.cs`, `UnitViews.TeterivBeer.cs`, `HoverOutlineRenderFeature.cs`, `HoverOutline.shader`, `Assets/Data/Resources/npc/items/teteriv_beer.kv.txt`, `Assets/Fbt/View/Resources/Hud/item_teteriv_beer.png`, `Assets/Fbt/View/Resources/Vfx/teteriv_ground_seal.png`, `Assets/Art/Audio/Resources/Audio/Items/teteriv_beer.mp3`): added 500 g stackable consumable (`400` HP over `5` s via `TeterivBeerModifier`, cancelled on damage via `Modifier.RemovedOnDamage`, `20` s CD), widened `ItemSlot.Charges` to `ushort`, and added bespoke foam/bubbles/heal-cross VFX, stencil-masked curb-conforming projected ground medallion/ring, and cork-pop/glug/fizz SFX.

## Not committed

None.

## Open threads, in order

1. Play Mode & MPPM feel check: Vespa LVL 0 pacing without Mang & `LVL 0` HUD badges, Vespa G solo damage (~1000) & Kiritsugu Break suppression, Lei Heng Red 1 tankiness, Red 2 1-bullet R + post-slam Overheat, Q/W speed-to-damage feel, and Capo IIII vs Zenitsu dash.
2. Rework `VespaF` VFX; port next hero when requested.
