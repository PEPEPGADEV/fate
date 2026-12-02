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
and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-02)

- **Vespa Crabro** T skill **Cautious Movement** (`VespaGuard.cs`, `VespaGuardRecast`, `ParryKind.ReflectProjectiles`,
  `SimulationCombat.cs`, `SimulationDash.cs`, `SimulationProjectile.cs`, `VespaD.cs`, `VespaTalents.cs`,
  `Loadouts.cs`, `vespa_abilities.kv.txt`, `UnitViews.VespaGuardPose.cs`, `AbilityVisuals.Vespa.cs`,
  `HudModifiers.cs`, `TalentVisuals.Vespa.cs`, `CodexCatalog.cs`, `vespa_guard.png`, `vespa_hex_shield.mdx.bytes`,
  `vespa_hex_wall.png`, `vespa_hex_glow.png`, `VespaTalentTests`, `VespaGuardPresentationTests`): unlocked by
  `VespaTalents.CautiousMovement` (slot T hidden until learned); `0` s castpoint, `20` s cooldown; up to `3` s
  defensive stance with a `180°` frontal LVL 3 shield (dynamically upgraded to LVL 4 via `ShinModifier`) that
  reflects projectiles and blocks attacks/dashes; blocked and reflected damage feeds `VespaD` Shin charge without
  draining active Shin; Recast T cancels the stance and leaps `600` units backward over terrain
  (`DashTerrainMode.PassThroughAndSettle`, `VespaGuard.BackstepJumpHeight`; no backstep if pierced, stunned,
  or expired); includes procedural sideways Limbus-style guard pose (gripping sheathed katana in scabbard
  with harpoon stowed on back) and 180° frontal yellow-black geodesic dome shield VFX.
- **Vespa Crabro** talent system & relic rework (`VespaTalents.cs`, `VespaModifiers.cs`, `Talents.cs`,
  `TalentCatalog.VespaTree`, `VespaD.cs`, `Vespa.cs`, `VespaET.cs`, `VespaF.cs`, `VespaCombo.cs`,
  `SimulationMatch.cs`, `SimulationCombat.cs`, `SimulationItems.cs`, `Unit.cs`, `Modifier.cs`,
  `TalentVisuals.Vespa.cs`, `AbilityVisuals.Vespa.cs`, `HudModifiers.Vespa.cs`, `FogOfWarView.cs`,
  `HudChrome.cs`, `UnitBars.cs`, `HeroPanel.cs`, `CodexCatalog.cs`, `ItemVisuals.cs`,
  `vespa_tremor_reverb.png`, `vespa_tremor_entangled.png`, `VespaTalentTests`): reworked `ItemId.VespaRelic` to unlock `VespaCombo`
  and grant `+1` Yellow / `+1` Red talent currency with no other passive bonuses; lifted wing-level
  Yellow mutual exclusion on `TalentCatalog.VespaTree` (allowing both Yellow talents of one wing);
  implemented 4 Yellow talents (`VespaTalents.Beesting` with `9` s `VespaBleedModifier`,
  `VespaTalents.Waspsting` with **Tremor - Reverb** `+2%` damage amp via `Unit.IncomingDamageMultiplier`
  and independent stacking `TremorReverbDebuffModifier`, combined as **Amplitude Entanglement** when both are learned, `VespaTalents.MaximizeSpeed` with `VespaF`
  free pathing and once-per-damaging-skill `-1` s `VespaF` CD reduction, and `VespaTalents.CautiousMovement`
  placeholder) and 8 White talents (`VespaTalents.MangMastery` `+10`/`+20` AGI after zeroing baseline
  Mang AGI, `VespaTalents.ShinMastery` `+10%` DR / `+30` MS, `VespaTalents.HigherSpeedMovement` raising
  `VespaW` from new baseline `3` to `4` charges, `VespaTalents.HarpoonOfReverberation`, `VespaTalents.Relic`,
  `VespaTalents.ProtectionOfHeart` `20%` MaxHealth `Unit.Barrier` on `ShinModifier` with HUD shield overlay,
  `VespaTalents.PerfectAttunement` impaled true-sight reveal via `Simulation.HasTeamTargetReveal` & `FogOfWarView`,
  and `VespaTalents.Instinct` Shin stun cleanse / same-tick stun guard).
- Ground dashes pass through small obstacles while stopping at buildings & cliffs (`MapNavGrid.Dash.cs`,
  `MapNavGrid.NavDashPassable`, `MapNavGrid.TraceDashSegment`, `MapNavGrid.SettleDashPosition`,
  `SimulationDash.cs`, `Modifier.cs`, `UnitViews.Vespa.cs`, `FuyukiNavBaker`, `fuyuki.nav.bytes`,
  `DashSmallObstacleTests`): baked `MapNavGrid.NavDashPassable` for small street props (`vending_machines`,
  `jp_cars`, `o_harincity_*` poles/signs, central bridge flowerbeds, park/courtyard/quay benches,
  lanterns, planters, school/graveyard props) plus automatic small-island
  classification (standalone trees, tiny pillars/curb specks) with full `MapNavGrid.MaxStepHeight`
  cliff protection; ground dashes (including Vespa Q/Q2/E2/W and matching Vespa dash VFX) fly cleanly
  through small objects and settle out via `MapNavGrid.SettleDashPosition` if ending inside one, while
  houses/buildings, retaining walls, cliffs, and map borders remain solid.
- **Vespa Crabro** emblem talent tree & per-wing/capstone mutual exclusion (`Talents.cs`,
  `TalentNodeDef.ExclusiveGroup`, `TalentCatalog.VespaTree`, `TalentCatalog.IsExcluded`,
  `TalentCatalog.TryGetExcludedBy`, `TalentVisuals.cs`, `TalentVisuals.Vespa.cs`, `TalentTreePanel`,
  `GameHud.uss`, `TalentTests`, `TalentPresentationTests`): removed prerequisite chains so any
  non-excluded talent unlocks directly with matching tier currency while enforcing mutual exclusion
  across both `TalentCatalog.DefaultTree` and `TalentCatalog.VespaTree` (at most 1 Yellow per
  left/right wing pair and 1 Red total, with `state-excluded` visual lockout and reset refund),
  extracted `TalentVisual` into hero-extensible partials (`TalentVisuals.cs` + `TalentVisuals.Vespa.cs`)
  keeping `TalentTreePanel.cs` hero-agnostic, and rendered Vespa's hornet crest emblem procedurally in
  `Painter2D` as 14 directly hoverable/clickable logo objects (4 faceted wings, 6 frame segments, 2
  glowing eyes, 2 crimson-gold split stinger blades via `TalentVisual.HitTestCustomStage`) with tiny
  minimal marker pins (`.emblem-pins`) and post-factum energy conduits that ignite between unlocked nodes.
- **Vespa Crabro** R2 (`VespaTReturn`) smooth multi-keyframe animation & in-hand VFX
  (`UnitViews.VespaHarpoonPose.cs`, `UnitViews.VespaHarpoon.cs`, `UnitViews.Vespa.cs`,
  `UnitViews.VespaCombo.cs`, `UnitViews.cs`, `VespaPresentationTests`): expanded the 3 standing
  R2 poses into 7 Recall + 8 Catch/Recovery keyposes evaluated via monotone cubic Hermite (PCHIP)
  splines (elbow-lead lift, open palm, fist clench yank, wide leftward arm sweep without torso
  clipping, sideways pivot, impact recoil, iconic rear-catch hold, shaft-anchored behind-back stow,
  and smooth unwind back to idle with `Animation.CrossFade`), enabled across idle, running/sprint,
  auto-attacks, and harmless returns whenever Vespa is not busy with skills
  (`UnitViews.CanPlayVespaHarpoonPose`, smooth upper-body overlay preserving live walk/sprint legs
  and head gaze), added distance-adaptive recall timing + seamless early-catch
  pose handoff (`UnitViews.BlendVespaHarpoonCatchEntry`), and moved the in-hand golden palm glint,
  converging/expanding energy ring, 6 sparks, and clench/catch flashes into post-pose `LateUpdate`.
- Narrowed project test policy (`AGENTS.md`, `.agents/rules/tests.md`, `.agents/skills/handoff/SKILL.md`,
  `docs/DECISIONS.md`, `README.md`): write new EditMode tests only for critical logic (netcode/snapshot
  sync, prediction, core combat/tick-order invariants, `MapNavGrid`/FoW geometry, complex multi-phase
  Core mechanics), skip new View/HUD/VFX/animation presentation tests unless asked, and run only
  affected fixtures + `DocsFreshnessTests` at completion/`/handoff` (full `Fbt.Core.Tests` only when
  shared Core/netcode plumbing changes).
- Solo training lobby UX & F10 drawer optimization (`TrainingDummyState.InfiniteHp`, `TrainingDummyState.IsInfiniteHpTarget`,
  `SimulationCombat.cs`, `VespaCombo.cs`, `GameNet.SelectedTestUnitId`, `GameNet.QueueOrder`, `GameNet.Training.cs`,
  `GameNet.Lobby.cs`, `PlayerInput.CanCommandInspected`, `PlayerInput.CommandHeroId`, `PlayerInput.QueueCommandOrder`,
  `HeroPanel`, `DuelTopBar`, `HudMinimap`, `UnitBars`, `MatchMenu.Drawer.cs`, `GameHud.uxml`, `GameHud.uss`,
  `MobaFightingSystemsTests`, `HudAndInputTests`):
  - **Non-switching enemy selection**: LMB-clicking an enemy hero/master (or portrait in `DuelTopBar` / F10 list) in solo
    test lobby selects them for full command control (move, attack, skills, items, master toggle, shop/F10 actions) via
    per-unit local solo queues without flipping `ClientPrediction.OwnUnitId`, `FogOfWarView`, team colors, or dummy ownership.
  - **Solo lobby defaults**: enables `RoundState.NoTimeLimit` (`∞`) and spawns an infinite-HP (`TrainingDummyState.InfiniteHp`,
    HP clamped at `1` while recording full damage and showing `∞` on `UnitBars`/`HeroPanel`) training dummy `400` u in front of
    the player hero by default on solo QuickPlay and solo Lobby start (wiped cleanly if a remote peer joins).
  - **Optimized F10 drawer**: restructured `MatchMenu` into a pinned header + quick bar (Restore, WTF, speed) + 3 compact tabs
    (`ГЕРОИ` / `МАНЕКЕН` / `МАТЧ`) + pinned footer (0.25 s throttled diagnostics, Settings, Leave), hiding defense level/sector
    dropdowns when defense is None and caching all UI Toolkit text/toggle/class state for zero steady-state per-frame allocations.
- MOBA chase-to-cast for unit-targeted abilities and items (`Ability.UnitCastRange`, `Unit.PendingCastAbilityIndex`,
  `Unit.PendingCastTargetId`, `Unit.HasPendingCast`, `SimulationOrders.cs`, `SimulationItems.cs`,
  `SimulationItems.Deployables.cs`, `SimulationState.Units.cs`, `PlayerInput.cs`, `LiShuwenTests`,
  `ShopAndBlackMarketTests`): split target-eligibility (`Ability.CanTarget`) from range (`Ability.UnitCastRange`) on
  `LiShuwenW`, `LiShuwenR`, `ZenitsuT`, and `IkkiBookDash` (Book E), removed client "ВНЕ ДАЛЬНОСТИ" rejection in
  `PlayerInput`, and extended `Simulation` + `Unit.HasPendingItem` (`ItemId.PigBrick`) to chase moving targets into cast range
  (preserving invisibility until cast start, cancelling on Move/Stop/Stun/silence/target loss/book close, and
  round-tripping in snapshots).
- **Li Shuwen** hero foundation & Q/Q2/W/E/R/D/F (`Loadouts.LiShuwen`, `LiShuwen.cs`, `LiShuwenD.cs`, `LiShuwenF.cs`, `LiShuwenQ`, `LiShuwenQRecast`, `LiShuwenW`,
  `LiShuwenE`, `LiShuwenR`, `LiShuwenD`, `LiShuwenF`, `Ability.TryInterceptDamage`, `Ability.BlocksSameTickCounterHit`, `Ability.OnKnockbackWallHit`,
  `KnockbackState.SourceAbilityIndex`, `AbilityVisuals.LiShuwen.cs`, `UnitViews.LiShuwen.cs`, `HudModifiers.cs`, `HeroVisual`, `UnitViews`,
  `Assets/Fbt/View/Vfx/ParticleModel.shader`, `Assets/Art/Heroes/li_shuwen/li_shuwen.fbtmodel.json`, `LiShuwenTests`, `LiShuwenFTests`, `LiShuwenPresentationTests`):
  playable hero with Q (1.0 s crane-stance cast holding from 0.9 s into 750 u dash + stripped
  `li_shuwen_q_dash.mdx` burst; hitting an enemy opens a 3 s `LiShuwenQRecast` K-BW-style 300 u `zj` backdash at 3000 u/s keeping facing with `LiShuwen/K-UW-DHB.wav` SFX and natural-color translucent afterimages, then teleports 100 u in front of the struck enemy for a `cc` LVL 1 strike with stun, `qqqqq.mdx.bytes` chest VFX, `LiShuwen/K-UW-FHit.wav` SFX, and camera shake),
  W (0.2 s targeted strike on `attack_3` with screen shake & 350 u knockback), E (0.2 s shoulder-charge
  dash on `tsk` with 350 u knockback, `LiShuwen/K-UW-HitDuang.wav` hit SFX, obstacle wall-slam stun + bonus damage, `dustwindfaster3.mdx.bytes`/`cf2.mdx.bytes` dash-start,
  `nitu.mdx.bytes`/`warstompcaster.mdx.bytes`/`qqqqq.mdx.bytes` hit VFX via `LiShuwenE.HitSeq`, `qqqqq.mdx.bytes`/`white-qiquan.mdx.bytes`/
  `fuzzystomp.mdx.bytes` wall-slam VFX via `LiShuwenE.WallHitSeq`, and `ancientprotectormissile.mdx.bytes`
  knockback dust trail; fixed `Wc3CascReader` multi-segment TVFS paths and `MdxFilterMode.Additive` texture alpha), R (0.5 s `wuerda`
  glasses-removal cast -> teleport behind for 3 strikes -> teleport in front for 3 strikes with 0.1 s
  lunge-into-punch windup, 0.06 s hitstop + per-hit shake, `qqqqq.mdx.bytes` hit VFX, cool-white frozen impact-pose &
  `wuerda` departure afterimages (`UnitViews.SpawnIkkiAfterimage`), `Ikki/YY-EXG.mp3` phase-start teleport SFX, 6-hit K-BW
  F-F punch SFX (`LiShuwen/K-UW-FHit.wav`, `Items/Strashilka/K-UW-F2Hit.wav`, `LiShuwen/K-UW-FHit3.wav`,
  `LiShuwen/K-UW-FHit2.wav`), 0.175 s interval, 60 u knockback, and `attack_1`/`zp2`/`attack_3` + `attack_1`/`zp`/`attack_2` clips),
  D passive (`LiShuwenD`: standing still for 0.5 s enters Meditation, restoring 50 HP/s with a `HudModifiers` buff, broken immediately on move/cast/dash/stun/passive break), and F
  (`LiShuwenF`: 1.0 s `sp` counter stance blocking the triggering hit without invulnerability -> stops/stuns attacker & teleports behind with `LiShuwen/K-UW-DHB.wav` SFX + overhead `bq-2.mdx.bytes` horse thumbs-down emote -> synced `cqq`
  strike at 0.30 s freezing enemy via `Unit.BaseTimeScale` while `cqq` continues to 0.90 s look-down/coat-billow -> `qqqqq.mdx.bytes`
  fast burst push + eased 1.0 s stationary horizontal `zk_ms_lj_h.mdx.bytes` brown tornado without lightning spawned at fist range pushing any enemy in its corridor and visible across Fog of War),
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

1. Play Mode & MPPM visual/feel check: Vespa Crabro talents & relic currency grant (both Yellows in a wing, `vespa_tremor_reverb.png` icon, `VespaTalents.ProtectionOfHeart` barrier overlay on `UnitBars`/`HeroPanel`, `VespaTalents.PerfectAttunement` fog/invis reveal, `VespaTalents.Instinct` stun cleanse), Vespa R2 (`VespaTReturn`) smooth multi-keyframe recall/catch/recovery animation & in-hand golden palm FX (across close, mid, and max range), Vespa G **Rend Space** combo (global sound, fog reveal, harpoon overshoot/catch, poses, screen shear, 3D decapitation on kill/dummy), unified Ikki sword & F-hand ribbons + restored Fuyuki shadows, Kiritsugu bullet vs Zenitsu dash + clash/pierce callouts, `GameNet.RequestReturnToDraft` & QuickPlay 1v1 join, Fog of War, and first NeoDex FBX hero import.
2. Replace/rework **Vespa F** (`VespaF` — Lightning Fast) VFX visuals (placeholder recolored WC3 effects need visual overhaul).
3. Port next hero (Nanaya) or remaining Ikki book particles when requested; tune 1280×720 HUD spacing if needed.
