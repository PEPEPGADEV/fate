# Status

Snapshot of the project; history is in git. Last update: 2026-11-29.

## Where we are

Step 6 & Step 7 (done 2026-11-29): Ikki and Zenitsu full kits, batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`,
`FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`), all 4 Masters & Seals (`Loadouts`), Rounds & Economy
(`RoundState`, Grail, Relics), 9 Base Shop items, Kiritsugu's Black Market (`BlackMarketState`, `BlackMarketPanel`),
`fate-standalone` MOBA HUD (`HeroPanel`, `DuelTopBar`, `MatchMenu`, `HudMinimap`), hardware cursors & hover outline,
both Source 2 `.vpcf` and Warcraft 3 classic SD `.mdx` VFX runtimes (`VfxPlayer`, `MdxInstance`, `Wc3RibbonTrail`,
`Wc3MdxImporter`), and unified presentation time scaling (`ViewClock`, `Effect.BindClock`) work across Core, Net,
VFX, and View (`640/640` EditMode tests; user checked time-slow audio feel and is checking remaining Ikki WC3 `.mdx` visuals).

## Last session (2026-11-29)

- Built and audited native WC3 classic SD `.mdx` VFX runtime, blade ribbon trail, and importer (`MdxDefinition`,
  `MdxParser`, `MdxInstance`, `Wc3RibbonTrail`, `Wc3MdxImporter`, `Wc3CascReader`, `Wc3BlpDecoder`,
  `Assets/Fbt/View/Vfx/Wc3Mdx.shader`, `VfxPlayer`, `Wc3MdxTests`, `Wc3MdxSpecTests`) across `1,963/1,963` map `.mdx`
  files; wired Ikki's `htyh2222.mdx` RibbonBlur1 sword trail (`VfxPlayer.CreateBladeRibbon`, `IkkiEE`
  `Unit.LastTeleportTick`) and Ikki F `.mdx` cast/stance/blink effects + pooled 0.20 s walk afterimages.
- Unified presentation time scaling (`ViewClock`, `Effect.BindClock`, `VfxPlayer.UnitClockResolver`,
  `SceneModelObject.UnitTimeScale`): bound all `.vpcf` and `.mdx` one-shots, loops, and `Effect.Stop` / Death endcaps
  to unit/global/dash/projectile clocks; replaced wall-clock `Time.time` deadlines with remaining unit-clock timers
  (`Entry.ActionRemaining`, `Entry.KiritsuguHideRemaining`), live clip speeds, scaled crossfades, unit-clock walk
  thresholds, 60 Hz `FollowCamera.Shake`, `_FbtMapTime` map foliage/water shaders, and bullet-time 3D audio
  (`ViewClock.ApplyBulletTimeAudio`: `[0.82..1.0]` pitch + logarithmic `AudioLowPassFilter`).
- Rejected: Dota's `ikki_shura_afterimage.vpcf` (36 frozen clones/s smear), cutting `ldqs_tx.mdx` early on WC3
  TimedLife, and raw `AudioSource.pitch = scale` (2+ octave demonic growl at `0.20x`).

## Not committed

Nothing.

## Open threads, in order

1. Port third hero (Nanaya) or remaining Ikki book particles; tune `MapMetadata.SecretShop` and 1280×720 HUD spacing if needed.
