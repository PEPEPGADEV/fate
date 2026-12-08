# Status

Snapshot of the project; history is in git. Last update: 2026-12-08.

## Where we are

Steps 1–7 done: all 6 Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat) with full `Q W E D F R T G`
kits & 14-node talent trees (`TalentCatalog`, fullscreen `TalentTreePanel`), batch-optimized Fuyuki
(`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`, `MapPropViews`,
`CaptureZoneEditorWindow`, `MapNightLight`), 5 Masters & Seals (`Loadouts`, incl. Emiya Shirou stages 1–6),
Rounds & Economy (`RoundState` 5×3 capture zones + KOTH overtime/shrink, Grail 3 boons, Relics,
`Simulation.Rematch`, 11 Base Shop items incl. `ItemId.DustOfAppearance` & `ItemId.TeterivBeer`, ward stock pools,
`BlackMarketState` incl. `ItemId.BlinkDagger` & `ItemId.Contract`), unified server-timeline 60 Hz netcode (`GameNet`,
`ClientPrediction`, `RemoteInterpolation`, `ServerInputQueue`), lobby/draft + 3D stage & podium (`MatchMenu`,
`LobbyStagePreview`, `MatchPodiumStage`), Codex & Patch Notes (`CodexPanel`, `PatchNotesPanel`,
`DescriptionBlocks`), fog of war (`FogOfWarView`), 3-style HUD (`HudStyleEngine`, `HeroPanel`, `DuelTopBar`,
`ScoreboardPanel`, `HudMinimap`, `UnitBars`, `PlayerInput`, `ContractTargetPanel`), outline/decals/Sumi-E
(`HoverOutlineRenderFeature`, `Assets/Fbt/View/Resources/HeroTranslucent.shader`, `GameCursor`), F10 dummy
(`TrainingDummyState`, `GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), FBX/VFX/MDX pipelines
(`VmdlModelImporter`, `VfxPlayer`, `MdxInstance`, `UnitViews.Bisection.cs`), Windows delta launcher
(`ReleasePublisherWindow`), and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-08)

- **Unified Server Timeline netcode, audit hardening & honest ping** (`Prediction.cs`, `RemoteInterpolation.cs`,
  `NetPackets.cs`, `SimulationState.cs`, `SimulationRewind.cs`, `GameNet.cs`, `GameNet.Lobby.cs`,
  `GameNet.Training.cs`, `Assets/link.xml`, `UnitViews.cs`, `UnitViews.Projectiles.cs`, `PlayerInput.cs`,
  `PlayerInput.Overlays.cs`, `PlayerInput.Vector.cs`, `GameHud.cs`, `SyncTests.cs`, `RemoteInterpolationTests.cs`):
  replaced split-timeline prediction + `Simulation.SeenPosition` rewind with a Dota/LoL-style unified server timeline
  (`ClientPrediction.World` = direct 60 Hz `ClientPrediction.SyncLocalHost` + `VisualSmoothing` on host,
  `RemoteInterpolation.World` on clients with zero rollback teleports and `Unit.ViewLag = 0`); hardened
  `InputPacket.WriteTo` discrete-order bitmask, `ServerInputQueue` burst shedding, `ClientPrediction.ShouldSendInputPacket`
  4 Hz idle gating, same-tick pause `ClientPrediction.Pending`/RTT cleanup, `RemoteInterpolation` freeze/hitch burst
  collapse, step-up re-anchoring, phase-error clamp & final-tick projectile interpolation, send-dirty cached Tugboat
  wakeups (keeping LiteNetLib's 15 ms clock), 5 B/unit rewind wire omission, remote `PlayerInput` cast-grace & CC/CD
  buffer lead, tracked Vespa harpoon / Li Shuwen glasses interpolation, and real `GameNet.PingMs` (`0 ms` host incl.
  lobby; `+ буф` on remote clients).
- **Hold-to-charge release toggle (`GameSettings.HoldChargeRelease`, `OrderKind.ReleaseCast`)** (`Order.cs`,
  `NetPackets.cs`, `Ability.cs`, `SimulationOrders.cs`, `LiShuwen.cs`, `LeiHengQ.cs`, `IkkiT.cs`,
  `GameSettings.cs`, `GameSettings.Storage.cs`, `SettingsMenu.Tabs.cs`, `PlayerInput.cs`, `SyncTests.cs`):
  added optional "Зарядка по удержанию клавиши" toggle in Control settings (works in `CastMode.Quick` &
  `CastMode.QuickRelease` for `Ability.SupportsHoldChargeRelease` skills: `LiShuwenQ`, `LeiHengQ`/`LeiHengW`, and
  `IkkiT` with Phantom Strike); key-down starts charging immediately and key-up emits discrete
  `Order.ReleaseCast` without risking Q2/W2 auto-recast or buffered duplicate casts.
- **Li Shuwen, Lei Heng, Metal Bat & Rin balance** (`LiShuwen*.cs`, `LeiHeng*.cs`, `MetalBat*.cs`, `Ikki.cs`,
  `SimulationCombat.cs`, `SimulationItems.cs`, `PatchNotesPanel.cs`): Li Shuwen E LVL 2, Harmony cap `100`, F `+100` /
  `≥50` dmg, R `1.5×`, Rin Zelretch `180` s, skill-only LVL (`Modifier.CombatLevelAppliesToItems`), Metal Bat −25% dmg
  & LVL 1 props, ordinary CDs tick while dead, and Dante's Clock Spirit cap `10000`.

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`, `Packages/packages-lock.json`, and `ProjectSettings/` untouched.

## Open threads, in order

1. MPPM / 2-PC feel check of Unified Server Timeline netcode (zero rollback teleports on knockbacks/dashes, click responsiveness at 40–100 ms RTT, honest `0 ms` host / real RTT client ping in HUD, projectile smoothness, and 120–240 FPS reticle tracking).
2. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) placeholder WC3 VFX; port next hero when requested.
