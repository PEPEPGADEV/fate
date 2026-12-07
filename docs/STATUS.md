# Status

Snapshot of the project; history is in git. Last update: 2026-12-07.

## Where we are

Steps 1–7 done: 5 Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng) with full `Q W E D F R T G` kits &
14-node talent trees (`TalentCatalog`, fullscreen `TalentTreePanel`), batch-optimized Fuyuki
(`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`, `MapNightLight`),
5 Masters & Seals (`Loadouts`, incl. Emiya Shirou stages 1–6), Rounds & Economy (`RoundState` 5×3 capture
zones + KOTH overtime/shrink, Grail 3 boons, Relics, `Simulation.Rematch`, 11 Base Shop items incl.
`ItemId.DustOfAppearance` & `ItemId.TeterivBeer`, ward stock pools, `BlackMarketState` incl.
`ItemId.BlinkDagger` & `ItemId.Contract`), lobby/draft + 3D stage & podium (`GameNet`, `MatchMenu`,
`LobbyStagePreview`, `MatchPodiumStage`), Codex & Patch Notes (`CodexPanel`, `PatchNotesPanel`,
`DescriptionBlocks`), fog of war (`FogOfWarView`), 3-style HUD (`HudStyleEngine`, `HeroPanel`, `DuelTopBar`,
`ScoreboardPanel`, `HudMinimap`, `UnitBars`, `PlayerInput`, `ContractTargetPanel`), outline/decals/Sumi-E
(`HoverOutlineRenderFeature`, `Assets/Fbt/View/Resources/HeroTranslucent.shader`, `GameCursor`), F10 dummy
(`TrainingDummyState`, `GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), FBX/VFX/MDX pipelines
(`VmdlModelImporter`, `VfxPlayer`, `MdxInstance`, `UnitViews.Bisection.cs`), Windows delta launcher
(`ReleasePublisherWindow`), and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-07)

- **Zenitsu G-Q stuck fix & Li Shuwen / Strashilka / Shirou / Zenitsu D fixes** (`ZenitsuCombo.cs`, `ZenitsuE.cs`,
  `LiShuwen*.cs`, `Strashilka.cs`, `Items.cs`, `MasterShiro.cs`, `UnitViews.LiShuwenE.cs`,
  `AbilityVisuals.LiShuwen.cs`, `TalentVisuals.*.cs`, `PatchNotesPanel.cs` + KVs/tooltips): anchored `ZenitsuCombo`
  to `ZenitsuCombo.LaunchOrigin`'s connected `(zone, component)` via `DashTerrainMode.PassThroughAndSettle` (plus
  `ZenitsuE` drag settle); let `LiShuwenE` `LiShuwenTalents.TwinBarge` clone spawn/pass through walls with full
  hit-ellipse mirror (`baseReach + entry`), `LiShuwenE.CloneDelay`/`LiShuwenE.CloneSpeed` same-tick sync, smooth
  impact interpolation & forced backstab; limited `LiShuwenT` 1st-jab stun & lock to point-blank (`<= 150`); raised
  `ItemId.Strashilka` to `12500` g with armed-time ramp (`0.5->4.5 s` / `20 s`), enabled Harmony CDR on
  `LiShuwenCombo`, raised Shirou BM crafting `+50%->+75%`, nerfed `ZenitsuD` base finisher `2.0->1.75`.
- **Structured descriptions (`DescriptionBlocks`), fullscreen `TalentTreePanel`, Li Shuwen/Ikki/Zenitsu & Items migration**
  (`DescriptionBlocks.cs`, `HeroPanel*.cs`, `KitInspectorView.cs`, `TalentTreePanel*.cs`, `CodexPanel.Items.cs`,
  `CodexCatalog.cs`, `BlackMarketPanel.cs`, `ShiroProjectionPanel.cs`, `ItemVisuals.cs`, `GameHud.uss`,
  `AbilityVisuals.LiShuwen.cs`, `TalentVisuals.LiShuwen.cs`, `AbilityVisuals.Ikki.cs`, `TalentVisuals.Ikki.cs`,
  `AbilityVisuals.Zenitsu.cs`, `TalentVisuals.Zenitsu.cs`, `LiShuwen*.cs`, `li_shuwen_abilities.kv.txt`,
  `PatchNotesPanel.cs`): shipped 3-part descriptions (icon chips, 2-column stat table, stance notes, blue recast
  cards, bulleted icon-framed talent callouts, footer hints) + fullscreen Talent Tree with right-side inspector;
  migrated all skills & 14 talents for Li Shuwen, Ikki, Zenitsu plus all 23 items, 3 Grail boons, Master shop
  services, Black Market & Shirou Projection tooltips (with LVL badges, live stock/sell hints, Guard callouts);
  fixed Li Shuwen Harmony `Q + Q2` double-CDR, Q2 no-LVL/`1.0`, `LiShuwenD.KnockbackBaseMultiplier` (`1.0`),
  and `LiShuwenD.DestructionLossPerSecondMeditation` (`12.5/s`).
- **Guidelines & docs hygiene** (`AGENTS.md`, `.agents/rules/`, `.agents/skills/handoff/SKILL.md`,
  `DocsFreshnessTests.cs`, `docs/ROADMAP.md`, `docs/ARCHITECTURE.md`, `docs/DECISIONS.md`): deduplicated
  layer rules, switched `API_INDEX.md`/`DECISIONS.md` to section-search + TOC, aligned byte-first budgets,
  added Patch Notes/Codex sync rule, added View hero-isolation ratchet, and recorded description standards.
- **Round timeout, KOTH overtime & shrink** (`RoundState.cs`, `SimulationMatch.cs`, `ScoreboardPanel.cs`,
  `GameHud*.cs`, `MatchEconomyTests.cs`): paused timer during defeat-confirm, added KOTH overtime
  (`RoundState.OvertimeActive`, `+5%` dmg/s, `-5%`/s shrink) and `RoundEndReason.TimeoutZone`.
- **VFX `GraphicsBuffer.SetData` restore, Ikki audio & Zenitsu balance**: reverted D3D12 `GraphicsBuffer.UsageFlags.LockBufferForWrite`
  race back to `GraphicsBuffer.SetData`, normalized all 17 Ikki stereo clips, rebalanced Zenitsu W/E/F/R/T/G.

## Not committed

- Uncommitted work in tree: Zenitsu G-Q/E stuck fix, Strashilka ramp & price, Li Shuwen G/T/E fixes, Shirou +75% BM crafting, Zenitsu D 1.75, structured descriptions + fullscreen Talent Tree, KOTH overtime, Ikki audio, Zenitsu balance, VFX `GraphicsBuffer.SetData` restore, and guidelines hygiene.

## Open threads, in order

1. Migrate remaining descriptions to `DescriptionBlocks` + strict Russian style (Vespa, Lei Heng — skills & talents, Masters) following `.agents/rules/view.md` and `AbilityVisuals.LiShuwen.cs` / `TalentVisuals.LiShuwen.cs`.
2. Play Mode & MPPM feel check: Contract, Dust/ward stocks, upgraded Tohsaka/Kawarimi/Bat, Len stealth vs wards/zone, KOTH overtime, Patch Notes & Codex `"НОВОЕ"`, hero balance tweaks.
3. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) placeholder WC3 VFX; port next hero when requested.
