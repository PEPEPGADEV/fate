# Status

Snapshot of the project; history is in git. Last update: 2026-12-14.

## Where we are

Steps 1–7 done: all 8 playable Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat, Billy the Kid
`Loadouts.Billy`, and **Hei** `Loadouts.Hei` — full `Q W E D F R T G` kits, `HeiQ`, `HeiQRecast`, `HeiW`, `HeiE`,
`HeiD`, `HeiF`, `HeiR`, `HeiT`, `HeiCombo`, `HeiDaggerNetwork`, `ItemId.HeiRelic`, and 14-node custom emblem talent
trees for all 8 heroes via `TalentCatalog`/`TalentTreePanel`/`TalentVisual`), batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`,
`FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`, `MapPropViews`, `CaptureZoneEditorWindow`, `MapNightLight`),
5 Masters & Seals (`Loadouts`, incl. Emiya Shirou stages 1–6), Rounds & Economy (`RoundState` 5×3 capture zones +
KOTH overtime/shrink, Grail 3 boons, Relics, `Simulation.Rematch`, 14 Base Shop items incl. `ItemId.Kaleidoscope`,
`ItemId.Squash`, `ItemId.DustOfAppearance`, `ItemId.TeterivBeer` & `ItemId.DoomShroom`, ward stock pools, `BlackMarketState` incl.
`ItemId.BlinkDagger`, `ItemId.Contract` & `ItemId.CraftBeer`), unified server-timeline 60 Hz netcode (`GameNet`, `ClientPrediction`,
`RemoteInterpolation`, `ServerInputQueue`), lobby/draft + 3D stage & podium (`MatchMenu`, `LobbyStagePreview`,
`MatchPodiumStage`), Codex & Patch Notes (`CodexPanel`, `PatchNotesPanel`, `DescriptionBlocks`), fog of war
(`FogOfWarView`), 3-style HUD (`HudStyleEngine`, `HeroPanel`, `DuelTopBar`, `ScoreboardPanel`, `HudMinimap`,
`UnitBars`, `UnitBars.AmmoDrum.cs`, `FirstPersonAimOverlay`, `PlayerInput`, `ContractTargetPanel`),
outline/decals/Sumi-E/NoirAim (`HoverOutlineRenderFeature`, `HoverOutlineRenderFeature.NoirAim.cs`,
`Assets/Fbt/View/Resources/NoirAim.shader`, `Assets/Fbt/View/Resources/HeroTranslucent.shader`, `GameCursor`),
F10 dummy (`TrainingDummyState`, `GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), FBX/VFX/MDX pipelines
(`VmdlModelImporter`, `BillyFpsImporter`, `VfxPlayer`, `MdxInstance`, `UnitViews.Bisection.cs`), Windows delta
launcher (`ReleasePublisherWindow`), and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-14)

- **Squash 5000 price & Hei balance tuning** (`squash.kv.txt`, `Items.cs`, `hei_abilities.kv.txt`, `HeiTalents.cs`,
  `HeiQ.cs`, `HeiW.cs`, `HeiW.Tow.cs`, `HeiW.SpinThrow.cs`, `HeiE.cs`, `HeiF.cs`, `HeiT.cs`, `HeiR.cs`, `HeiCombo.cs`,
  `HeiModifiers.cs`, `Modifier.cs`, `Ability.cs`, `SimulationCombat.cs`, `AbilityVisuals.Hei.cs`, `TalentVisuals.Hei.cs`,
  `HudModifiers.Hei.cs`, `PatchNotesPanel.cs`, `SquashTests.cs`, `HeiComboTests.cs`, `HeiDaggerHoverTests.cs`):
  raised `ItemId.Squash` cost to `5000`; lowered all Hei AGI damage scales by ~15%; raised `HeiCombo.EnemyVisionCap`
  `500 → 650` u and replaced G prop micro-stuns with an `80%` (`0.85` s) slow (`HeiComboPropSlowModifier`); wired
  `Ability.OnEnemyDispelled` so basic dispels cancel targeted Yellow 3 `HeiR` and active Red 1 `HeiR.ShadowBursting` strikes;
  raised airborne W dagger throw multiplier `HeiTalents.DaggerAirThrowRangeMultiplier` `1.20 → 1.55` (`1178` / `1364` u).
- **Hei porcelain-mask custom talent tree emblem** (`Talents.cs`, `TalentVisuals.cs`, `TalentVisuals.Hei.cs`,
  `TalentPresentationTests.cs`):
  replaced Hei's placeholder rectangular talent grid with a sculpted `Painter2D` porcelain mask stage matching
  Hei's iconic mask (3D ceramic shell in a cobalt Contractor halo, raised cobalt-blue Z-bolt + cheek fang, crimson
  lacquer smile, twin slanted obsidian almond eyes): 8 mirrored White outer porcelain plates, 4 Yellow inner plates
  (including the upper cobalt bolt & lower fang) with translucent champagne-gold porcelain glaze, 2 mutually exclusive
  Red eye capstones igniting crimson on unlock, and post-factum conduits routed around the eyes and uncut smile.
- **Hei promoted to `Loadouts.PlayableHeroes`, 3D visible-only `HeiCombo` music & `HeiW` damage stun-fall**
  (`Loadouts.cs`, `HeiTalents.cs`, `HeiW.cs`, `HeiW.Anchor.cs`, `UnitViews.cs`, `UnitViews.Hei.cs`,
  `UnitViews.HeiCombo.cs`, `HeroVisuals.cs`, `CodexCatalog.cs`, `AbilityVisuals.Hei.cs`, `PatchNotesPanel.cs`,
  `HeiDaggerHoverTests.cs`, `Assets/Art/Audio/Resources/Audio/Hei/hei_combo_ost.mp3`):
  unlocked `Loadouts.Hei` in `Loadouts.PlayableHeroes` (`Loadouts.IsSandboxOnly` returns `false`), removed Polygon
  labels in `HeroVisuals.cs` & `PatchNotesPanel.cs`, and added full `CodexCatalog` tags for all Hei abilities;
  wired looping 3D spatial `hei_combo_ost.mp3` directly onto Hei during `HeiCombo` (audible only when visible and
  fading out on fog/stealth/fake-death without leaking Fog of War); enemy damage during active `HeiW` interrupts
  flight into gravity `HeiGrappleState.StunFall` (`0.9` s air / `0.65` s ground stun, snapshot-serialized).

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`, `Packages/packages-lock.json`, and `ProjectSettings/`.

## Open threads, in order

1. 2-player MPPM feel & Fog-of-War check of **Hei** (playable draft/Codex, spatial 3D combo music, W damage stun-fall, night vision cap, Fake Death, Red 1 shadow) & **Billy the Kid**; design Billy Red 2 when requested.
2. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectile smoothness).
3. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) placeholder WC3 VFX.
