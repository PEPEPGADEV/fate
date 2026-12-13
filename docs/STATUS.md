# Status

Snapshot of the project; history is in git. Last update: 2026-12-13.

## Where we are

Steps 1–7 done: all 8 Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat, Billy the Kid, and **Ricardo**
`Loadouts.Ricardo` with reworked `Q W E D F R T G` kit, `ItemId.RicardoRelic` unlocking `RicardoCombo`, and custom
14-node `TalentCatalog.RicardoTree`; all 8 Servants have custom 14-node talent trees via `TalentCatalog`/`TalentTreePanel`)
plus Polygon-only prototype `Loadouts.Hei` (`HeiQ`, `HeiW`, `HeiD`), batch-optimized Fuyuki
(`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`, `MapPropViews`,
`CaptureZoneEditorWindow`, `MapNightLight`), 5 Masters & Seals (`Loadouts`, incl. Emiya Shirou stages 1–6),
Rounds & Economy (`RoundState` 5×3 capture zones + KOTH overtime/shrink, Grail 3 boons, Relics,
`Simulation.Rematch`, 12 Base Shop items incl. `ItemId.DustOfAppearance`, `ItemId.TeterivBeer` & `ItemId.DoomShroom`,
ward stock pools, `BlackMarketState` incl. `ItemId.BlinkDagger`, `ItemId.Contract` & `ItemId.CraftBeer`), unified
server-timeline 60 Hz netcode (`GameNet`, `ClientPrediction`, `RemoteInterpolation`, `ServerInputQueue`), lobby/draft +
3D stage & podium (`MatchMenu`, `LobbyStagePreview`, `MatchPodiumStage`), Codex & Patch Notes (`CodexPanel`,
`PatchNotesPanel`, `PatchNotesPanel.Archive.cs`, `DescriptionBlocks`), fog of war (`FogOfWarView`), 3-style HUD
(`HudStyleEngine`, `HeroPanel`, `DuelTopBar`, `ScoreboardPanel`, `HudMinimap`, `UnitBars`, `UnitBars.AmmoDrum.cs`,
`UnitBars.RoundRule.cs`, `FirstPersonAimOverlay`, `PlayerInput`, `ContractTargetPanel`, `StrictRulesPanel`), outline/decals/Sumi-E/NoirAim
(`HoverOutlineRenderFeature`, `HoverOutlineRenderFeature.NoirAim.cs`, `Assets/Fbt/View/Resources/NoirAim.shader`,
`Assets/Fbt/View/Resources/HeroTranslucent.shader`, `GameCursor`), F10 dummy (`TrainingDummyState`,
`GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), FBX/VFX/MDX pipelines (`VmdlModelImporter`, `BillyFpsImporter`,
`VfxPlayer`, `MdxInstance`, `UnitViews.Bisection.cs`), Windows delta launcher (`ReleasePublisherWindow`), and
EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-13)

- **Ricardo combat and HUD follow-up** (`RicardoCombo.cs`, `RicardoQ.cs`, `RicardoT.cs`, `RicardoD.cs`, `RicardoDForms.cs`, `StrictRulesPanel.cs`, `UnitViews.RicardoAudio.cs`, `RicardoInteractionTests.cs`).
  G protects Ricardo and blocks victim movement/Master W through impact (`AbilityVisual.RicardoT1Mdx` restored on G & T).
  Q stuns only on the final kick; E (`11` s CD) stuns only on empowered hit 2 (`1.65 × STR` hit 1); F counter halts dashing attackers at contact, holds them until F/E/T lands (allowing Master W escape), and scales strictly upward (`0–4`: `1.15×`/`0.25` s, `5–9`: free E with `0.40` s base counter stun, `10`: free T); T stuns `0.3` s (`1.0` s marked); R (`22` s / `8` s miss CD) allows Master W (`SealShortTeleport`) escape while Ricardo lands alone for ground AoE; Family D pushes allies `520` u with a cast voice line.
  Strict Rules pick window is Buy Phase + first `15` s with a minimum `10` s delay before activation (while dead in a round match, Ricardo can queue/change next round's rule via `RoundRuleViewState.PickingForNextRound`), stays active after death, hides expired banners, and grants `1×` A-blink (`<= 700` u) onto enemy violators (`IAttackMoveBlinkAbility`).
  Overhead Vendetta Mark is ~3× larger and anchored cleanly above heads; active Strict Rules display the looming-Ricardo meme overhead mark (`UnitBars.RoundRule.cs`, `Assets/Fbt/View/Resources/Hud/ricardo_strict_active.png`) above living heroes; Ricardo SFX/Voice are leveled and `Hero_Ricardo_Music1.mp3` boosted.
- **Ricardo talents and art** (`TalentVisuals.Ricardo.cs`, `StrictRulesPanel.cs`). The 14 nodes form
  Ricardo's silhouette. Added violation artwork, ability and relic icons, top bar and pick portraits.
- **Ricardo kit** (`RicardoD.cs`, `RicardoTalents.cs`, `RicardoTests.cs`). D grants +2 STR per stack,
  shared strength-scaled Bleed, glow and looping music. Q and E slam into walls, W carries a target,
  F counters at 0/5/10 stacks, R carries into the air, T slams the ground and G throws then dives.
- **Ricardo GGST 3D model, intersection fixes & 17-clip retargeting** (`ricardo.fbx`, `ricardo.fbtmodel.json`,
  `ricardo_base.png`, `ricardo_decal.png`) + **mastered Limbus audio** (`Assets/Art/Audio/Resources/Audio/Ricardo`).
- **FPS Master/Len-cat controls, Alt HUD fix & bottom-left minimap** (`GameSettings.FirstPersonMaster`,
  `GameSettings.FirstPersonMinimapBottom`, `HudChrome.AllowModifierClicks`, `PlayerInput.FirstPersonMaster.cs`).

## Not committed

- Local HUD font assets, `Assets/Settings/PC_RPAsset.asset`, Unity project settings, Metal Bat audio source files,
  the exception log, and Billy animation metadata.

## Open threads, in order

1. Play-mode feel check of **Ricardo** (W hit timing, T and G impact scale vs R, top-right rule banner,
   G grab/throw/leap camera and OST). Full Core has 55 known failures matching the pre-Ricardo run.
2. Play-mode feel check of **Billy the Kid** (Red 2 Quickdraw, Red 1 FPS 3D jumps & FPS Master/Len controls) & **Hei**.
3. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectile smoothness).
4. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) placeholder WC3 VFX; expand Hei's kit when requested.
