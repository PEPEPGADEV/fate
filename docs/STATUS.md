# Status

Snapshot of where the project stands. Rewritten in full by /handoff at the end of every
session; history is in git. Last update: 2026-11-08.

## Where we are

Roadmap steps 1–3 are done; step 4 (View) is in progress. Four hero models (Ikki, Zenitsu,
Nanaya, Cunzheng) import from the addon's FBX with clips from their .vmdl. Every unit is
drawn as Ikki with a team ring; the camera follows the own unit. The user checked Ikki
alone (before rings, camera follow and the 1.25 vmdl scale); the rest is not checked.

## Last session (2026-11-08)

- Models are the addon's own FBX, not Dota's: no Source2Viewer/glTF. `VmdlModelImporter`
  reads the .vmdl beside the FBX via `VmdlModel` and `Kv3`, including clips from
  animation-only FBX (Zenitsu's E finisher "1") and the vmdl scale modifier. Alpha test
  was added and removed: the vmats' F_ALPHA_TEST was set by mistake.
- `UnitViews` draws the model with a ground ring; `FollowCamera` on Main Camera.
- Trap hit: the FBX carries Dota's portrait camera, which rendered over the game. The
  importer now skips cameras and lights.

## Not committed

All of the above (models, importer, view, docs) is uncommitted.

## Open threads, in order

1. User check: rings, camera follow, Ikki at 2.4 m; look at the other models in the scene.
2. Model per hero once units have a hero (roadmap step 6); clip names per hero.
3. Cunzheng has huge WC3 effect geosets visible in the bind pose; check in game.
4. Run clip rate vs move speed: no source data, tune by eye; read vmdl attachments (VFX).
5. Before playing over the internet: snapshots on the unreliable channel, inputs sent with
   the last 3–4 frames; a 1–2 frame input buffer on the server if corrections show up.
6. If dashes aimed at moving targets miss: capped server-side lag compensation (~100 ms).
