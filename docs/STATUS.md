# Status

Snapshot of where the project stands. Rewritten in full by /handoff at the end of every
session; history is in git. Last update: 2026-11-08.

## Where we are

Step 4 (View) is done for the alpha. Step 5 (VFX): simulation, spritecard renderers
(sprites, trails, ropes; checked by the user) and model renderers are ported from
Source2Viewer (VRF, H:\mcp\ValveResourceFormat). Classes come by the coverage report:
166 of 352 effects fully supported, coverage.txt lists no unread fields. The user has not
yet seen model renderers or afterimages.

## Last session (2026-11-08)

- Committed the VFX work up to spritecards (a6c82fc). Then: C_INIT_CreateFromParentParticles,
  C_OP_RenderModels (`VfxModelDrawer`, `Fbt/ParticleModel` ghost stand-in chosen by the user).
- Afterimages: C_INIT_RadiusFromCPObject, InitialSequenceFromModel, Orient2DRelToCP,
  RemapTransformOrientationToRotations, C_OP_Orient2DRelToCP. `ControlPoint.ModelObject`
  (live caster: clip, scale) via `SceneModelObject`; VfxPreview has an "Ikki (CP0 caster)"
  child playing a clip.
- CP change age: outside moves are stamped at the next step start (DECISIONS), so
  ikki_shura_afterimage emits while CP0 moves. Play Mode check: copies trail the hero,
  face its way, posed in its clip. 72/72 tests pass. Skipped: RenderDeferredLight (user).
- Model copies without an override material fade with the particle alpha (user's choice):
  own base maps in `Fbt/ParticleModel` with a depth pre-pass; they lose URP Lit shading.

## Not committed

Everything after a6c82fc: parent particles, model renderers, afterimage initializers, docs.

## Open threads, in order

1. User looks in VfxPreview: ikki_shura_afterimage (CP1 = 0 0 0.6, CP2 = frame, e.g. 10),
   drag CP0 (faded copies of Ikki, alpha up to 0.5); ikki_e_main. Judge the ghost look
   (_RimPower, _Inner).
2. Model copies' neutral light vs URP Lit: if faded copies look flat, keep the original
   material while the alpha is 1.
3. Import Len (models/masters/len) and Strashilka (bashenan_hei) like hero models, so
   len_clone and strashilka effects draw; Dota stock models are listed in coverage.txt.
4. Next classes from coverage.txt: CreateSequentialPathV2 (14), SetChildControlPoints (12),
   CreateOnModel (12), LockToBone (12). RenderDeferredLight (18) skipped by the user.
5. Spawning effects from gameplay under prediction: decide with the first hero (step 6).
6. Before playing over the internet: snapshots on the unreliable channel, inputs sent with
   the last 3–4 frames; a 1–2 frame input buffer on the server if corrections show up.
7. If dashes aimed at moving targets miss: capped server-side lag compensation (~100 ms).
