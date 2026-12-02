# Status

Snapshot of the project; history is in git. Last update: 2026-12-02.

## Where we are

Steps 4–7 done: Ikki, Zenitsu & Vespa Crabro kits, batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`,
`FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`, `MapNightLight`), 4 Masters & Seals (`Loadouts`),
Rounds & Economy (`RoundState`, Grail, Relics, `Simulation.Rematch`), 9 Base Shop items, Black Market
(`BlackMarketState`, `BlackMarketPanel`), lobby & two-stage draft + pause/reconnect (`GameNet`, `LobbyPhase`,
`MatchMenu`), Codex (`CodexPanel`, `KitInspectorView`), fog of war (`MapNavGrid.HasLineOfSight`, `FogOfWarView`),
MOBA HUD (`HeroPanel`, `DuelTopBar`, `ScoreboardPanel`, `HudMinimap`, `UnitBars`, `PlayerInput`), outline/cursors
& hero translucency (`HoverOutlineRenderFeature`, `Assets/Fbt/View/Resources/HeroTranslucent.shader`, `GameCursor`),
F10 dummy & hitboxes (`TrainingDummyState`, `GameNet.ShowHitboxes`), `.fbtmodel.json`/`.vmdl` FBX import
(`VmdlModelImporter`), Source 2 `.vpcf` & classic WC3 `.mdx` VFX (`VfxPlayer`, `MdxInstance`, `Wc3RibbonStrip.cs`,
`Wc3MdxImporter`), Windows delta launcher (`ReleasePublisherWindow`, `Tools/Launcher/publish-release.ps1`),
and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`: 854/854 green).

## Last session (2026-12-02)

- MOBA chase-to-cast for unit-targeted abilities and items (`Ability.UnitCastRange`, `Unit.PendingCastAbilityIndex`,
  `Unit.PendingCastTargetId`, `Unit.HasPendingCast`, `SimulationOrders.cs`, `SimulationItems.cs`,
  `SimulationItems.Deployables.cs`, `SimulationState.Units.cs`, `PlayerInput.cs`, `LiShuwenTests`,
  `ShopAndBlackMarketTests`): split target-eligibility (`Ability.CanTarget`) from range (`Ability.UnitCastRange`) on
  `LiShuwenW`, `LiShuwenR`, `ZenitsuT`, and `IkkiBookDash` (Book E), removed client "ВНЕ ДАЛЬНОСТИ" rejection in
  `PlayerInput`, and extended `Simulation` + `Unit.HasPendingItem` (`ItemId.PigBrick`) to chase moving targets into cast range
  (preserving invisibility until cast start, cancelling on Move/Stop/Stun/silence/target loss/book close, and
  round-tripping in snapshots).
- **Li Shuwen** hero foundation & Q/W/E/R (`Loadouts.LiShuwen`, `LiShuwen.cs`, `LiShuwenQ`, `LiShuwenW`,
  `LiShuwenE`, `LiShuwenR`, `Ability.OnKnockbackWallHit`, `KnockbackState.SourceAbilityIndex`,
  `AbilityVisuals.LiShuwen.cs`, `UnitViews.LiShuwen.cs`, `HeroVisual`, `UnitViews`,
  `Assets/Art/Heroes/li_shuwen/li_shuwen.fbtmodel.json`, `LiShuwenTests`, `LiShuwenPresentationTests`):
  playable hero with Q (1.0 s crane-stance cast holding from 0.9 s into 750 u dash + stripped
  `li_shuwen_q_dash.mdx` burst), W (0.2 s targeted strike on `attack_3` with screen shake & 350 u knockback), E (0.2 s shoulder-charge
  dash on `tsk` with 350 u knockback, obstacle wall-slam stun + bonus damage, `dustwindfaster3.mdx.bytes`/`cf2.mdx.bytes` dash-start,
  `nitu.mdx.bytes`/`warstompcaster.mdx.bytes`/`qqqqq.mdx.bytes` hit VFX via `LiShuwenE.HitSeq`, `qqqqq.mdx.bytes`/`white-qiquan.mdx.bytes`/
  `fuzzystomp.mdx.bytes` wall-slam VFX via `LiShuwenE.WallHitSeq`, and `ancientprotectormissile.mdx.bytes`
  knockback dust trail; fixed `Wc3CascReader` multi-segment TVFS paths and `MdxFilterMode.Additive` texture alpha), and R (0.5 s `wuerda`
  glasses-removal cast -> teleport behind for 3 strikes -> teleport in front for 3 strikes with 0.1 s
  lunge-into-punch windup, 0.06 s hitstop + per-hit shake, 0.175 s interval, 45 u knockback, and non-repeating
  `attack_1`/`attack_2`/`cc`/`zp`/`zp2` clips),
  wired in `Assets/Scenes/Fuyuki.unity` and `Assets/Scenes/SampleScene.unity`.
- Zero-lag local host sync, 60 Hz snapshots & monotonic remote timelines (`SnapshotChunks.TicksPerSnapshot`,
  `ClientPrediction.SyncLocalHost`, `ClientPrediction.CreateLocalHostFrame`, `ClientPrediction.IsLocalHost`,
  `ClientPrediction.RemoteWorld`, `Simulation.ApplyKnockback`, `GameNet`, `GameNet.Training.cs`,
  `UnitViews`, `GameHud`, `PlayerInput`, `SyncTests`, `HudAndInputTests`):
  upgraded remote snapshots to 60 Hz (`TicksPerSnapshot = 1`, `MaxPartial = 6`), wired local host to
  apply inputs on the same tick and sync directly from `server` with zero loopback or `RemoteInterpolation`
  buffer, routed all HUD/view non-local lookups through `ClientPrediction.RemoteWorld`, kept client-mirror
  knockback prediction self-only (`target == caster`), and switched remote grab pairing (`ZenitsuE`,
  `HeraclesCharge`, `LiShuwenR`) to smoothly blended pose-only sync so events/HP/stuns never jump backward.
- **Vespa Crabro** **Rend Space** G combo & harpoon recall poses (`VespaCombo.cs`, `VespaComboHoldModifier`,
  `UnitViews.VespaCombo.cs`, `UnitViews.VespaComboFx.cs`, `UnitViews.VespaHarpoon.cs`,
  `UnitViews.Decapitation.cs`, `HoverOutlineRenderFeature.cs`, `HoverOutline.shader` Pass 5, `VespaComboTests`,
  `VespaComboPresentationTests`): `0.65` s anchored windup with global 2D audio & cross-map enemy fog reveal
  (`Unit.RevealsOwnerToEnemies`, `FogOfWarView`), LVL 3 `3000`-range harpoon throw (`7500` speed) that overshoots
  behind the victim while Vespa sprints to intercept it, `4` non-lethal back-and-forth slashes under
  `VespaComboHoldModifier` + `Unit.IsComboProtected`, Limbus Company-style **Rend Space** finisher (`10.5 × AGI`
  + `VespaD.TriggerTremorBurst`, URP screen-split/shear pass for participants + 3D spatial rift shards for all
  viewers + procedural `LateUpdate` skeleton poses), real 3D skinned-mesh head decapitation on lethal kills
  and Training Dummy hits, and initial procedural poses for `VespaTReturn` harpoon return.
- Talent tree scaffold (`Talents.cs`, `TalentTier`, `TalentNodeDef`, `TalentCatalog`,
  `Simulation.AddTalentCurrency`, `Simulation.UnlockTalent`, `Simulation.ResetTalents`,
  `MatchActionKind.UnlockTalent`, `GameNet.RequestUnlockTalent`, `TalentTreePanel`, `TalentVisual`,
  `TalentTests`, `TalentPresentationTests`): 14-node bottom-up binary skill tree (8 White -> 4 Yellow
  -> 2 Red) with three separate tier currencies, compact snapshot sync, HUD button & procedural
  `Painter2D` modal, and F10 sandbox currency/reset controls (no gameplay effects yet).
- Zenitsu combo minimal HUD (`Ability.HidesHud`, `Simulation.HidesHud`, `ZenitsuCombo`,
  `ZenitsuComboDash.ActiveWindowFraction`, `GameHud`, `HeroPanel`, `MatchMenu`, `ScoreboardPanel`,
  `GameHud.uss`): during combo flight (`ZenitsuCombo.InFlight`), hides all HUD chrome except the
  centered Q button (with radial charge ring) and restores everything on combo end.
- Two-sided hero PBR shading (`Assets/Fbt/View/Resources/HeroLitTwoSided.shader`, `VmdlModel.TwoSidedMaterials`,
  `VmdlModelImporter`, `Assets/Fbt/View/Resources/HeroTranslucent.shader`, `Assets/Fbt/View/HoverOutline.shader`):
  respects `twoSided` from `.fbtmodel.json` (NeoDex `Export to Unity?`) and `F_RENDER_BACKFACES 1` from `.vmat`
  (Vespa) with backface normal flipping; verified on `Assets/Art/Heroes/li_shuwen/li_shuwen.fbx` and `vespa.fbx`.
- Unified WC3 ribbon architecture (`Wc3RibbonStrip.cs`, `Wc3RibbonTrail`, `MdxInstance.Emitters.cs`, `VfxPlayer.Wc3.cs`,
  `UnitViews.Ikki.cs`): merged `Wc3RibbonTrail` & `MdxInstance` ribbons onto one core with sliding tail cutoff (incl. sole-segment
  live head), live-head commit, teleport/`MdxInstance.BreakRibbons` breaks (incl. Ikki F hand ribbons), stationary pause anchors,
  tail-edge-only additive fade (0.85..1.0, rejecting full-length linear double-fade), and post-animation `LateUpdate` sword ribbon sync.
- Restored URP main light shadows in `Assets/Settings/PC_RPAsset.asset` (2048 / 42 m / 2 cascades) and sped up EditMode tests
  (`TestData.EnsureNpcLoaded`/`TestData.FuyukiNav` cache, removed hot-loop NUnit boxing in `VfxClosureAuditHelper.CheckFinite`,
  `MapNavGridTests`, `MapNavigationTests`, `ZenitsuComboTests`; tagged Slow/AssetAudit categories without Explicit).
- **Vespa Crabro** Shin/Mang passive, personal relic, voice & VFX polish (`VespaD.cs`, `ShinModifier`,
  `MangModifier`, `VespaBleedModifier`, `ItemId.VespaRelic`, `UnitViews.VespaMang.cs`,
  `UnitViews.VespaShin.cs`, `UnitViews.VespaVoice.cs`, `HudModifiers.Vespa.cs`, `MangRing.shader`,
  `ShinAura.shader`, `ShinParticle.shader`, `VespaRelicTests`, `VespaRelicPresentationTests`):
  `0..1000` Shin/Mang resource cycle (Shin charging scales with `Unit.ResourceGainMultiplier` such as
  `IlyasvielBlessingModifier`) with volumetric weapon rings & flowing aura, `Modifier.DefenseLevelBonus`
  split from `Modifier.CombatLevelBonus`, Harpoon moved to slot R (`Loadouts.Slots`), Distortion Detective
  relic (`VespaF.HasFreePathing` free pathing + `VespaBleedModifier` cast-proc bleed & `vespa_bleed.mdx`),
  Vespa voice lines & SFX (`Assets/Art/Audio/Resources/Audio/Vespa/Voice`), and `VmdlModelImporter` loop-seam
  and boundary-tangent fixes.
- WC3 MDX runtime audit & fixes (`fd05af1`: `Wc3DrawCommand.FadeOpaque` for `MdxFilterMode.None`/`MdxFilterMode.Transparent`/`MdxFilterMode.AlphaKey`,
  `DontInherit*` child-pivot orbit & negative-scale decomposition, cached-camera billboard `MdxInstance.Step` & lock precedence,
  inverse-transpose skinned normals, spawn-locked XY-quads, static alpha fallbacks, hemisphere SQUAD, stable keyframe sort;
  kept `Assets/Fbt/View/Vfx/Wc3Mdx.shader` gamma/alpha lift curves untouched per user preference).

## Not committed

Nothing.

## Open threads, in order

1. Play Mode & MPPM visual/feel check: Vespa G **Rend Space** combo (global sound, fog reveal, harpoon overshoot/catch, poses, screen shear, 3D decapitation on kill/dummy), unified Ikki sword & F-hand ribbons + restored Fuyuki shadows, Kiritsugu bullet vs Zenitsu dash + clash/pierce callouts, `GameNet.RequestReturnToDraft` & QuickPlay 1v1 join, Fog of War, and first NeoDex FBX hero import.
2. Polish **Vespa R2** (`VespaTReturn`, `UnitViews.VespaHarpoon.cs`): finish the in-hand particle effect on R2 and add more animation frames/keyposes for the harpoon return animation.
3. Replace/rework **Vespa F** (`VespaF` — Lightning Fast) VFX visuals (placeholder recolored WC3 effects need visual overhaul).
4. Port next hero (Nanaya) or remaining Ikki book particles when requested; tune 1280×720 HUD spacing if needed.
