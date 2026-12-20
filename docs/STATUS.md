# Status

Snapshot of the project; history is in git. Last update: 2026-12-20.

## Where we are

Steps 1–7 done: 11 playable Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat, Billy the Kid
`Loadouts.Billy`, **Ricardo** `Loadouts.Ricardo` (`ItemId.RicardoRelic`, `StrictRulesPanel`, `TalentCatalog.RicardoTree`),
**Hei** `Loadouts.Hei` (`HeiDaggerNetwork`, `ItemId.HeiRelic`, `TalentCatalog.HeiTree`), **Bruno Bucciarati**
`Loadouts.Bruno` (`Loadouts.BrunoStand`, `ItemId.BrunoRelic`, `TalentCatalog.BrunoTree`), and **Kishibe Rohan**
`Loadouts.Rohan` (`Loadouts.RohanStand`, `CommandBookPanel`, `ItemId.RohanRelic`, `TalentCatalog.RohanTree`)) + sandbox
**Tohno Shiki** (`Loadouts.TohnoShiki`); all 11 playable Servants have 14-node custom emblem trees via
`TalentCatalog`/`TalentTreePanel`/`TalentVisual`,
batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`,
`MapNavGrid.DynamicProps.cs`, `MapPropViews`, `CaptureZoneEditorWindow`, `MapNightLight`), 5 Masters & Seals (`Loadouts`,
Rin `RinBoundedField`, Illya `HeraclesCharge`, Len `LenSleepOrb`/`LenSnowstorm`, Shirou stages 1–7 + 4 mega-items),
Rounds & Economy (`RoundState` 5×3 capture zones + KOTH overtime/shrink, Grail 3 boons, Round 8/16 `DuelState` event,
Relics, `Simulation.Rematch`, 13 Base Shop items incl. `ItemId.Kaleidoscope`, `ItemId.DustOfAppearance`,
`ItemId.TeterivBeer` & `ItemId.DoomShroom`, `BlackMarketState` incl. `ItemId.Squash`, `ItemId.HitogamiRat`, `ItemId.BlinkDagger`,
`ItemId.Contract` & `ItemId.CraftBeer`), unified server-timeline 60 Hz sim / 30 Hz snapshot netcode (`GameNet`, `ClientPrediction`,
`RemoteInterpolation`, `ServerInputQueue`), lobby/draft + 3D stage & podium (`MatchMenu`, `LobbyStagePreview`,
`MatchPodiumStage`), Codex & Patch Notes (`CodexPanel`, `PatchNotesPanel`, `PatchNotesPanel.Archive.cs`,
`DescriptionBlocks`), FoW (`FogOfWarView`), 3-style HUD (`HudStyleEngine`, `HeroPanel`, `DuelTopBar`, `ScoreboardPanel`,
`DeathRecapPanel`, `MapPingController`, `HudMinimap`, `UnitBars`, `UnitBars.AmmoDrum.cs`, `UnitBars.ChargeBar.cs`,
`UnitBars.RoundRule.cs`, `UnitBars.ConditionBar.cs`, `FirstPersonAimOverlay`, `PlayerInput`, `ContractTargetPanel`,
`StrictRulesPanel`), outline/decals/Sumi-E/NoirAim (`HoverOutlineRenderFeature`, `HoverOutlineRenderFeature.NoirAim.cs`,
`GameCursor`), F10 dummy (`TrainingDummyState`, `GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), FBX/VFX/MDX pipelines
(`VmdlModelImporter`, `BillyFpsImporter`, `VfxPlayer`, `MdxInstance`, `VfxCatalogGenerator`, `UnitViews.Bisection.cs`),
Windows delta launcher (`ReleasePublisherWindow`), and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-20)

- **Kishibe Rohan balance & book UX (`0.6.17`)** (`rohan_abilities.kv.txt`, `RohanR.cs`, `RohanT.cs`, `RohanStand.cs`,
  `RohanBookCommand.cs`, `RohanBookData.cs`, `RohanModifiers.cs`, `RohanAllyModifiers.cs`, `RohanTalents.cs`,
  `AbilityRoles.cs`, `CommandBookPanel.cs`, `DuelTopBar.cs`, `GameSettings.cs`, `PlayerInput.cs`, `PatchNotesPanel.cs`):
  reworked `RohanR` into a non-targeted LVL 2 Stand dash (`440` u, like `BrunoR`); gated `RohanT` early cancel
  (Stop / recast T) behind `RohanT.CancelDelay` (`0.5` s); added weighted pseudo-random dealing in `RohanBookCommand`,
  `RohanBookData.ShowBackRohanMaxDistance` (`1500` u), `RohanTalents.ZealDashRange` (`2000` u), `RohanTalents.BeneficialArtDuration`
  (`15` s) with unawakened self-cast (`RohanAllyCondition.SideBySide` on self checks nearby ally), `RohanTalents.HarmfulArt`
  first-15 s global top-bar D casting (`DuelTopBar` / `PlayerInput`), owner+violator-only D reveal banner, and `GameSettings.LockCommandBookWhenFull`.
- **Bruno portal balance & Q ring fix (`0.6.17`)** (`bruno_abilities.kv.txt`, `BrunoD.cs`, `BrunoD.Talents.cs`,
  `BrunoTalents.cs`, `UnitViews.BrunoQ.cs`, `UnitViews.Bruno.cs`, `AbilityVisuals.Bruno.cs`, `TalentVisuals.Bruno.cs`,
  `PatchNotesPanel.cs`, `PatchNotesPanel.Archive.cs`, `PatchNotesPanel.ArchiveLegacy.cs`, `BrunoTests.cs`, `BrunoTalentTests.cs`):
  reverted `BrunoD.EnterDuration` `0.36` → `0.50` s, removed stun/knockback enter immunity from
  `BrunoTalents.OldOpezdalMemories`, extended portal-enter charge recharge pause to `BrunoZipperPhase.Entering`,
  and removed stale portal-ID-only caching in `UnitViews.BrunoQ.cs` (which left Q reach/target circles at prior-round coordinates after `BrunoD.OnRoundReset`).
- **Billy the Kid, Ricardo, Bruno, Hitogami Rat & Rohan (`0.6.16`)** (`billy_abilities.kv.txt`, `BillyTalents.cs`,
  `RicardoTalents.cs`, `BrunoD.cs`, `HitogamiRat.cs`, `TohnoQteTrial.cs`, `RohanCombo.cs`, `RohanStory.cs`):
  Billy R max mult `4` → `3` & Quickdraw/Red 1 LVL 0 tuning; Ricardo aura `1000` u, `RicardoTalents.StrictRules` `30` s & Bruno `BrunoD.MinPortalSpacing` `350` u + `OrderKind.RemoveZone`; Hitogami Rat building infestation & Duel Big Bob lock; Tohno QTE & Kishibe Rohan release.

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`,
  `Packages/packages-lock.json`, `Assets/Art/Heroes/billy_kid/*.fbx.meta`, and `ProjectSettings/`.

## Open threads, in order

1. Playtest **Hei** (base AGI 63, −20% R, `800` u Cond 2, 5-bolt `750`/`1500` u shadow rings, Yellow 3 W+T) and **Master Len**
   (3 s sleep mark + vision debuff → Snowstorm 1v1).
2. Playtest **Round 8/16 Duel Event**, **Bruno Bucciarati**, **Ricardo `RicardoTalents.StrictRules`**, and **4v4 FPS-spike pass** (F8).
3. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectiles).
4. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) WC3 VFX.
