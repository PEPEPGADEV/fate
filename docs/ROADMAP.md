# Roadmap

Mark a step done with the date when it lands. Current step and open threads:
docs/STATUS.md.

1. [x] Skeleton: asmdef layers (`Fbt.Core`, `Fbt.Net`, `Fbt.View`, `Fbt.Tools`, tests),
   first EditMode test, MCP connection verified. Done 2026-11-08.
2. [x] Simulation without graphics: unit, movement, one ability with cast time,
   damage, one modifier. Tests only. Done 2026-11-08 (unit time scale included).
3. [x] Network: FishNet host + client, movement and dashes with client prediction.
   Riskiest part — prove it before investing in visuals. Done 2026-11-08 (60 Hz,
   checked by the user in Multiplayer Play Mode with simulated latency). 2026-11-09:
   others drawn wholly on the interpolated timeline, lag compensation, unreliable channel
   with resent inputs and chunked 30 Hz snapshots; the user has not checked these yet.
4. [x] View: the addon's custom FBX hero, Master, and item models with clips from their `.vmdl`, animations, UI Toolkit MOBA HUD, overhead bars, cursors, status overlay, and fog shroud.
   2026-11-08: four heroes imported, Ikki drawn for all units, team rings, follow camera.
   2026-11-09: UI Toolkit MOBA HUD with live HP, Q/W/E cooldowns and training menu.
   2026-11-10: local F10 test panel: time speeds, spawn enemy hero, select control by list or left click.
   2026-11-29: custom FBX hero/Master/item models, `fate-standalone` MOBA HUD chrome, `UnitBars` overhead bars, `GameCursor` hardware cursors, `HoverOutlineRenderFeature` unit status overlay, and `FogOfWarView` world/minimap shroud implemented; multiplayer feel check remains.
5. [x] VFX core + `.vpcf` loader. 2026-11-08: importer, CPU core with ~25 classes, sprite
   renderer; first hero effect draws. Simulation and the spritecard renderers (sprites,
   trails, ropes) then re-ported from VRF in full and checked by the user. Parent
   particles, model renderers and afterimages done (191/355 effects after F-F).
   2026-11-12: model/hitbox placement and bone locking, original hitbox import and live hidden poses.
   2026-11-29: zero-alloc `VfxPlayer` worker pool, streaming buffers, commutative batching, and `ViewClock` binding implemented; remaining VRF operators ported on demand per ability (docs/DECISIONS.md).
6. [x] Heroes, masters, rounds, shop, talents, and match loop. Done 2026-12-07.
   2026-11-08: hero data from the addon KV, Ikki Q. VFX classes are ported by need now.
   2026-11-09: Ikki W, E, F (Combat Boost, no F-F).
   2026-11-10: R book Q/W/E, icons, clips and target orders; book effects are the user's.
   2026-11-10: D passive, independent attack clocks, Dota rings and HUD cooldown.
   2026-11-10: T heavy slash, reaction, preparation slow, delayed second hit and Dota effects.
   2026-11-11: F-F boost dash, two moving stages, miss penalty and Dota sword/rope effects.
   2026-11-11: Dota ability audio for Ikki's current skills, with victim sounds on T and F-F.
   2026-11-11: Zenitsu Q, two-hero lobby selection and a choice of training opponents.
   2026-11-11: Zenitsu D reserve refill, Q mark finisher and charge HUD.
   2026-11-11: Zenitsu W zigzag, local route preview and shared D finisher.
   2026-11-11: Zenitsu E charged dash, first-target drag, paired lift and landing finisher.
   2026-11-11: Zenitsu F route planning, release blast/preparation, routed Godspeed dash and Dota assets.
   2026-11-11: Zenitsu R launch, drag-based lift, eight-point circle, final dash and original Dota assets.
   2026-11-12: Zenitsu T close passes, distant zigzag/final dash, charge pulses and original Dota assets.
   2026-11-12: Zenitsu G combo, protected flight, rotated edge-to-edge Q, original Dota assets/audio.
   2026-11-27: Fuyuki map port (editable Unity layers, 13 URP shaders, sky presets, scene nav baker) and Core A* pathfinding + obstacle/cliff/boundary enforcement.
   2026-11-27: Ikki G combo (global time slow, cast push, Q CD reduction, Dota rings/wind/red overlay/audio) and full attacking projectile system (linear/tracking hits, defenses, clashes, book W reflection).
   2026-11-27: Masters & Command Seals — Master engine (`MasterCore`), 4 Common Seals + Empowered Seals, all 4 finished Masters (`Loadouts.Kiritsugu`, `Loadouts.Rin`, `Loadouts.Ilyasviel` + `HeraclesCharge`, `Loadouts.Len` + cat/traps/juggle/`LenSwap` decoy) + Master Upgrades, Tab HUD switch + Master status card, F10 Master/upgrade/empowered controls, 16 VRF operators, stock VPK meshes/effects, models and audio.
   2026-11-28: Core Rounds & Match Economy — `RoundState` (120 s rounds, `+2500` gold, 12 wins, 7 s defeat confirm, 1200 u / 15 s capture zone, Base/Secret Shop), 6+6 `Unit.Inventory`, Holy Grail shards & boons (now 3 after Anti-Magic Shard removal), Hero Relics (gating Ikki G/F-F and Zenitsu F/G), Rin's `ItemId.ZelretchSword`, `MatchActionBroadcast`, `CreateSpiralSphere` + `refresher.vpcf`, HUD panels/hotkeys/rings and `MatchEconomyTests`.
   2026-11-28: Regular Shop Items & Kiritsugu Black Market — 9 Base Shop items (`ItemId.PigBrick`, `ItemId.PigBrickPoint`, `ItemId.GuardCharm`, `ItemId.VanishStep`, `ItemId.TohsakaTokiomi`, `ItemId.Bat`, `ItemId.Kawarimi`, `ItemId.WardObserver`, `ItemId.WardSentry` with melee ward attacks & Sentry true sight), `BlackMarketState` 30 s auction + 4 exclusives (`ItemId.FatePig`, `ItemId.DanteClock`, `ItemId.BlackMarketGuard`, `ItemId.Strashilka` mine + Bashenan hunter), PvZ trunk `BlackMarketPanel`, 10 VRF operators (`SnapshotFunctions.cs`, `OperatorsControlPoint.cs`), 7 stock item models + audio/icons, Ikki/Zenitsu Dota sync (`Simulation.ApplyMagicalDamage`), and `ShopAndBlackMarketTests`.
   2026-11-29: Lobby/Draft (`LobbyPhase`), 5 s pre-round Buy-Time (`RoundState.InBuyPhase`), DDA Fog of War (`FogOfWarView`) & `ScoreboardPanel`, F10 Smart Dummy (`TrainingDummyState`) & Hitboxes (`GameNet.ShowHitboxes`), LMB unit inspection, and hero melee auto-attack.
   2026-11-30: 20-point codebase audit + fog/pause/VFX/map cleanup; Fuyuki districts, bridges, night lighting (`MapNightLight`), and ground decals (`Assets/Fbt/View/Map/Shaders/FuyukiDecal.shader`); VFX sound (`RenderSound`, `VfxSoundPlayer`), particle lights (`RenderDeferredLight`, `VfxLightPlayer`), and projected decals (`RenderProjected`, `Assets/Fbt/View/Vfx/ParticleProjected.shader`).
   2026-12-01: Vespa Crabro hero kit (`Loadouts.Vespa`, including `VespaF` Lightning Fast, `.vpcf`/`.mdx` VFX, audio, portraits, HUD charge-restore ring), Codex & Kit Inspector (`CodexPanel`, `KitInspectorView`), Unity-native FBX import (`.fbtmodel.json` + direct `.png` materials in `VmdlModelImporter`), runtime hero translucency (`Assets/Fbt/View/Resources/HeroTranslucent.shader` + `HoverOutlineRenderFeature` Pass 4), combat/layer audit fixes (`SimEventKind.AttackClash` / `SimEventKind.DefensePierced`, `PredictedEventFilter`), and Windows release publisher & delta launcher (`ReleasePublisherWindow`, `Tools/Launcher/publish-release.ps1`).
   2026-12-07: Completed 5 Servants (`Loadouts.Ikki`, `Loadouts.Zenitsu`, `Loadouts.Vespa`, `Loadouts.LiShuwen`, `Loadouts.LeiHeng`) with 14-node talent trees (`TalentCatalog`), 5 Masters (incl. `Loadouts.Shiro` stages 1–6), Base Shop (`ItemId.DustOfAppearance`, `ItemId.TeterivBeer`, ward stock pools), Black Market (`ItemId.BlinkDagger`, `ItemId.Contract`), KOTH overtime & shrink (`RoundState`), 3-style HUD, 3D podium, and Patch Notes. Ongoing polish & future roster/UBW tracked in `docs/STATUS.md`.
7. [x] WC3 MDX loader (classic SD models only; Reforged PopcornFX is out of scope).
   2026-11-29: pure C# MDX runtime (`Assets/Fbt/Vfx/Wc3`), on-demand map + CASC importer
   (`Wc3MdxImporter`, `Wc3CascReader`, `Wc3BlpDecoder`), procedural URP shader
   (`Assets/Fbt/View/Vfx/Wc3Mdx.shader`), `VfxPlayer` + `VfxPreview` integration, `Wc3MdxTests`,
   and Ikki F (`IkkiF` cast hand, triple stance burst, persistent hand ribbons + moving
   afterimages, and departure blink effects).

## Reference numbers (Dota addon, measured 2026-11-08)

- Lua ~20k lines (abilities 9.6k, libraries 6.9k), KV 2.5k, Panorama 4.5k.
- 3 heroes (ikki, nanaya, zenitsu) + masters.
- 653 particles using 189 operator classes; ~60 classes cover most uses,
  the rest appear 1–20 times. Implement the common ones, hand-rebuild the tail.
- 140 custom models, 285 material/texture refs in particles.
