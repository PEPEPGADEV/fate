# Status

Snapshot of where the project stands. Rewritten in full by /handoff at the end of every
session; history is in git. Last update: 2026-11-08.

## Where we are

Step 4 (View) is done for the alpha. Step 5 (VFX): the simulation and the spritecard
renderers (sprites, trails, ropes) are ported from Source2Viewer (VRF,
H:\mcp\ValveResourceFormat) in full; the user checked them in VfxPreview and saw no
problems. Classes are now added by the coverage report: 150 of 352 effects fully supported,
coverage.txt lists no unread fields.

## Last session (2026-11-08)

- Renderer port: `SpriteCard` and its three renderers, `SheetCache`, the
  `Fbt/ParticleSpritecard` shader, `VfxRenderFeature` on PC_Renderer and Mobile_Renderer.
  User verified by eye.
- C_INIT_CreateFromParentParticles: children spawn on parent particles (walk or random,
  fractional blend, sub-frame placement, velocity scale, parent links from behavior
  version 9, rope segment id). The parent rebinds child links after pruning kills.
  `ParticleRandom.NextOrSeeded` added. 65/65 tests pass.

## Not committed

All VFX work (Fbt.Vfx, importer, view, renderer feature, imported effects, docs, tests).

## Open threads, in order

1. User looks at effects whose children spawn on parent particles: the roots of
   zenitsu_strike_sparks / zenitsu_strike_glow (zenitsu_f), ikki_f_f_glow.
2. Next classes from coverage.txt: RenderModels (28), CreateSequentialPathV2 (14),
   SetChildControlPoints (12), CreateOnModel (12), LockToBone (12), ...
3. RenderDeferredLight (18): decide whether to fake it with a URP point light or skip.
4. Spawning effects from gameplay under prediction: decide with the first hero (step 6).
5. Before playing over the internet: snapshots on the unreliable channel, inputs sent with
   the last 3–4 frames; a 1–2 frame input buffer on the server if corrections show up.
6. If dashes aimed at moving targets miss: capped server-side lag compensation (~100 ms).
