# Status

Snapshot of the project; history is in git. Last update: 2026-12-06.

## Where we are

Steps 4–7 done: all 5 Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng) with full `Q W E D F R T G` kits &
14-node talent trees (`TalentCatalog`), batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`,
`FuyukiNavBaker`, `MapNavGrid`, `MapNightLight`), 5 Masters & Seals (`Loadouts`, incl. 7-stage Emiya Shirou),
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

## Last session (2026-12-06)

- **Patch `v0.6.1` balance, items, masters, heroes & UX** (`Items.cs`, `ItemModifiers.cs`, `Modifier.cs`, `Unit.cs`, `SimulationState.Units.cs`, `SimulationCombat.cs`, `SimulationItems.cs`, `SimulationItems.Deployables.cs`, `MasterLen.cs`, `MasterShiro.cs`, `MasterShiroBarrage.cs`, `IkkiBook.cs`, `IkkiTalents.cs`, `ZenitsuTalents.cs`, `ZenitsuE.cs`, `ZenitsuR.cs`, `ZenitsuT.cs`, `LiShuwenD.cs`, `LiShuwenTalents.cs`, `LiShuwenF.cs`, `LiShuwenShadowF.cs`, `LiShuwenR.cs`, `LiShuwenT.cs`, `UnitViews.cs`, `UnitViews.Events.cs`, `UnitViews.LiShuwenCombo.cs`, `UnitBars.cs`, `FogOfWarView.cs`, `ContractTargetPanel.cs`, `SettingsMenu.cs`, `HeroPanel.ItemMenu.cs`, `PatchNotesPanel.cs`, `CodexPanel.cs`): 1-charge Purple-tier `ItemId.Contract` (`6000` g, consumed on use with persistent `180` s hero CD, `contract.ogg`, silhouette-only FoW vision, `2×` ally dmg, `150%` lethal mirror), Base Shop `ItemId.DustOfAppearance` (`1000` g, `1050` u ring VFX + Dota Dust SFX), ward stock pools (`5`/`10`), `1.5` s ward attack speed & `!` ward-death alert (`CombatCalloutKind.WardDestroyed`), reworked `ItemId.BlackMarketGuard` (banned from `ShiroProjection`), Round 1 `ShiroProjection` + free projections, Master Len `750` cap + stealth, Ikki Shura drain restored with `-3` MS/s + point-blank R-E + restored Q/W/F-F audio, Zenitsu W/D damage nerf + E/R speedups + close T wall fix, Li Shuwen Destruction hit-armed dash / `+20` stats / faster+longer F / no-stack knockback / Q charge corridor / hybrid target+point T / `2` s R blind / Harmony `+50` F restore, `+25%` gain, `+35%` heal, `+50` stealth MS, Unity 6 audio filter fix, solo-only F10 + Leave Match in `SettingsMenu`, drag-revealed stash, and unified `v0.6.1` `PatchNotesPanel` + Codex `"НОВОЕ"` badges.
- **Follow-up balance, shop/masters, Li Shuwen/Ikki fixes & Patches tab** (`SimulationItems.Deployables.cs`, `SimulationMatch.cs`, `MasterLen.cs`, `LiShuwenD.cs`, `IkkiFF.cs`, `UnitViews.Ikki.cs`, `PlayerInput.cs`, `HeroPanel.Economy.cs`, `MatchMenu.cs`, `PatchNotesPanel.cs`): ward attack swing windup + `2/3`-hit HP, map-wide ward/beer buy, Base Shop `3000` g seal & `5000` g CD refresh, Kiritsugu `+25%` gold, no instant Ilyasviel `ItemId.VanishStep`, Li Shuwen unseen Meditation / `5` s Shadow-Walk / `0.25` s stealth break, Ikki `0.75` s T2 & `-35%` E2 stuns / death-stopped `YH-G` audio, Dota-style ally-inspect return, tooltip anti-jitter, and Main Menu **Патчи** tab.
- **Balance pass (Zenitsu, Ikki, Li Shuwen, Shirou) & project-wide VFX/URP/FoW/HUD/Core optimization** (`Zenitsu*.cs`, `Ikki*.cs`, `LiShuwen*.cs`, `MasterShiro.cs`, `ParticleSpritecard.shader`, `VfxPlayer*.cs`, `FogOfWarView.cs`, `UnitBars.cs`, `HeroPanel*.cs`, `RemoteInterpolation.cs`): Zenitsu damage/stun nerfs & `+30%` E staging; Ikki Cursed Shura & T range; Li Shuwen Destruction/Harmony/R/T/G rework; Shirou stage discounts & free projections; standalone shader safety, zero-copy VFX buffers, parallel child/MDX stepping, O(1) FoW, and transform-only HUD.

## Not committed

None.

## Open threads, in order

1. Play Mode & MPPM feel check: Contract picker & next-round activation, Dust/ward stock UI, upgraded Tohsaka/Kawarimi/Bat, Len stealth vs wards/zone, Dota-style Patch Notes & Codex `"НОВОЕ"` badges, Shirou/Li Shuwen/Vespa/Ikki tweaks.
2. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested.
3. Replace/rework **Vespa F** (`VespaF`) placeholder WC3 VFX visuals; port next hero when requested.
