# Status

Snapshot of the project; history is in git. Last update: 2026-12-07.

## Where we are

Steps 1–7 done: all 6 Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat) with full `Q W E D F R T G`
kits & 14-node talent trees (`TalentCatalog`, fullscreen `TalentTreePanel`), batch-optimized Fuyuki
(`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`, `MapPropViews`,
`CaptureZoneEditorWindow`, `MapNightLight`), 5 Masters & Seals (`Loadouts`, incl. Emiya Shirou stages 1–6),
Rounds & Economy (`RoundState` 5×3 capture zones + KOTH overtime/shrink, Grail 3 boons, Relics,
`Simulation.Rematch`, 11 Base Shop items incl. `ItemId.DustOfAppearance` & `ItemId.TeterivBeer`, ward stock pools,
`BlackMarketState` incl. `ItemId.BlinkDagger` & `ItemId.Contract`), lobby/draft + 3D stage & podium (`GameNet`,
`MatchMenu`, `LobbyStagePreview`, `MatchPodiumStage`), Codex & Patch Notes (`CodexPanel`, `PatchNotesPanel`,
`DescriptionBlocks`), fog of war (`FogOfWarView`), 3-style HUD (`HudStyleEngine`, `HeroPanel`, `DuelTopBar`,
`ScoreboardPanel`, `HudMinimap`, `UnitBars`, `PlayerInput`, `ContractTargetPanel`), outline/decals/Sumi-E
(`HoverOutlineRenderFeature`, `Assets/Fbt/View/Resources/HeroTranslucent.shader`, `GameCursor`), F10 dummy
(`TrainingDummyState`, `GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), FBX/VFX/MDX pipelines
(`VmdlModelImporter`, `VfxPlayer`, `MdxInstance`, `UnitViews.Bisection.cs`), Windows delta launcher
(`ReleasePublisherWindow`), and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-07)

- **Zenitsu tuning, `ZenitsuCombo` timer fix & LVL clash audit** (`zenitsu.kv.txt`, `zenitsu_abilities.kv.txt`,
  `Ability.cs`, `SimulationDash.cs`, `SimulationProjectile.cs`, `SimulationMatch.cs`, `Zenitsu*.cs`, `PatchNotesPanel.cs`): raised
  base Agility to `70`, `ZenitsuTalents.PassiveChargePerSecond` to `0.25/s`, and `zenitsu_w` speed `+25%`;
  made Q/E/R vector ricochet baseline; sped up `ZenitsuD.FinisherDelay` to `0.3` s with `-80%` `1.0` s
  `ZenitsuMarkSlowModifier`; stopped `ZenitsuCombo` flight from freezing defeat/round timers via
  `Ability.PausesDefeatTimer`; fixed LVL 1 `ItemId.PigBrick` / dash bypasses against LVL 2+ dashes.
- **Ikki RMB toggles, `IkkiT` charged-release/item reactions, Strashilka stealth & Dante's Clock audit** (`Ability.cs`,
  `SimulationOrders.cs`, `SimulationItems.cs`, `SimulationItems.Deployables.cs`, `SimulationMatch.cs`, `Strashilka.cs`,
  `GameNet.cs`, `HeroPanel.Slots.cs`, `FogOfWarView.cs`, `Ikki.cs`, `IkkiBook.cs`, `IkkiT.cs`, `LeiHengModifiers.cs`,
  `ZenitsuChargedDash.cs`, `ZenitsuF.cs`, `LiShuwen.cs`, `LeiHengQ.cs`, `PatchNotesPanel.cs`, `CombatAuditFixTests.cs`,
  `IkkiTalentTests.cs`): moved Ikki cursor-aim onto per-ability HUD RMB toggles (`IRightClickToggleAbility`), triggered
  `IkkiT` on 2nd-press charged releases and (with `IkkiTalents.PhantomStrike`) enemy items, hid armed
  `Loadouts.StrashilkaMine` from enemies while showing it stealthed to allies, and hardened `Simulation.FinishDanteClock`,
  round defeat checks, and `LeiHengBurnModifier`.
- **Li Shuwen balance, Harmony 100, F `+100`/`≥50`, shred badge & Rin `180` s Zelretch** (`li_shuwen_abilities.kv.txt`, `zelretch_sword.kv.txt`, `LiShuwen*.cs`, `SimulationCombat.cs`, `GameHud.cs`, `UnitBars.cs`, `HudModifiers.cs`): raised `LiShuwenE.BaseCombatLevel` `1 → 2`, kept `LiShuwenD.Harmony`/`LiShuwenD.Destruction` across `LiShuwenD.OnRoundReset`, raised Harmony shred cap to `100` (`LiShuwenD.Red2ShredMaxStacks`), set `LiShuwenF.ProcHarmonyRestore` to `100` & `LiShuwenF.ProcMinDamage` to `50`, added overhead shred badge, kept `LiShuwenCombo` LVL 3 + Chinese tooltip, raised `LiShuwenR.BackstabMultiplier` to `1.5`, lowered `ItemCatalog.ZelretchCooldown` `360 → 180` s.
- **Zenitsu stun/E-stun tuning, basic-dispel D marks & Red 2 RMB beacon** (`zenitsu_abilities.kv.txt`, `Order.cs`,
  `NetPackets.cs`, `PlayerInput.cs`, `ZenitsuD.cs`, `ZenitsuF.cs`, `ZenitsuR.cs`, `ZenitsuT.cs`, `UnitViews.Zenitsu.cs`,
  `Zenitsu*Tests.cs`): kept only E stun (`0.325–1.625 s`), full-E/R knockups & T micro-stuns, made `ZenitsuD` marks
  basic-dispellable, removed `ZenitsuTalents.LightningForm` AoE immunity, and added `ZenitsuTalents.EndlessThunder`
  mark lightning + RMB `OrderKind.Interact` `300 u` teleport beacon (`1000 u` spawn & click range + Zenitsu-only range ring; `ZenitsuR` knockup stun/sequence −25%; fixed `UnitViews.Zenitsu.cs` beacon guard so non-Zenitsu `IUnitLoadoutView` isn't reset).
- **Lei Heng G/Red 1, Metal Bat −25% dmg & LVL 1 props, skill-only LVL, dead CDs & Dante's Clock** (`Simulation.cs`, `LeiHengCombo.cs`, `LeiHengTalents.cs`, `LeiHengModifiers.cs`, `Ikki.cs`, `Modifier.cs`, `Unit.cs`, `SimulationCombat.cs`, `SimulationItems.cs`, `metal_bat_abilities.kv.txt`, `MetalBat*.cs`, `PatchNotesPanel.cs`, `SyncTests.cs`): `LeiHengCombo` reloads Savage ammo only on capture; nerfed `LeiHengTalents.LeiHengRed` by 30%; scoped Lei Heng (`LeiHengShinModifier`, `LeiHengPassiveStatsModifier`, `LeiHengPreyModifier`) & Ikki (`CombatBoostModifier`) LVL bonuses to skills only via `Modifier.CombatLevelAppliesToItems`; nerfed Metal Bat damage scales by 25% and set all launched street-object projectiles to LVL 1; ordinary ability cooldowns now tick while dead (`Simulation.Step`); `LiShuwenD.OnOwnerKilled` resets Destruction; raised `DanteClockModifier.Read` cap on `DanteClockModifier.SavedZenitsuCharge` (`100 → 10000`) so Metal Bat with Red 1 (`Spirit > 100`) doesn't fail snapshot read.

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`, `Packages/packages-lock.json`, and `ProjectSettings/` untouched.

## Open threads, in order

1. Play Mode & MPPM feel check: Zenitsu tuning & LVL clashes, Metal Bat G & Red 1 T counter, Contract, Dust/ward stocks, upgraded Tohsaka/Kawarimi/Bat, Len stealth vs wards/zone, KOTH overtime, Patch Notes & Codex `"НОВОЕ"`, hero balance tweaks.
2. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) placeholder WC3 VFX; port next hero when requested.
