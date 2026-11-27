<!-- Created by ChatGPT/Codex. -->
# Status

Snapshot of the project; history is in git. Last update: 2026-11-12.

## Where we are

Step 6: Ikki Q/W/E/F, R book, D, T and F-F work. Zenitsu has Q/W/E/R/D/F/T and G combo.
The lobby selects the hero; F10 controls local volume, camera, speed and test opponents.
Ikki's base F/book particles are the user's. Other current skills use Dota assets/audio.

## Last session (2026-11-12)

- Implemented CreateOnModel and LockToBone with all parsed fields: original hitboxes,
  bones, skinned mesh sampling, velocity, lifetime fade and normal/angle rotation.
- Imported hitbox metadata and readable mesh data; Zenitsu's 64 boxes resolve to real
  bones. Effects share live pose providers; target effects bind their target. Hidden
  heroes keep evaluating animation. Fixed FBX punctuation and reflected mesh winding.
- All 24 active uses have zero unread fields. Coverage: 297/388 fully supported,
  zero missing textures. Original effect placement and real hidden animated attachment
  pass; skin deformation matches Unity BakeMesh. All 437 EditMode tests pass.
- No Play/Host launch, scene or Shader Graph save. Importing the existing Nanaya FBX
  reported NaN animation curves and native bounds assertions; Zenitsu imported cleanly.
  Shared deferred/control-point lighting remains unsupported. Gameplay feel awaits review.
- Earlier F Host checks passed; R's Host failed in FishNet before the ability. The
  user chose to restart/check R. G/T and final E/F/R visuals/audio still await review.

## Not committed

Zenitsu abilities/combo, hero selection, Ikki audio/F-F/T/D/book, training, VFX, HUD, tests and docs. No commit requested.

## Open threads, in order

1. User checks G launch/camera/music, wheel/Q, repeated/final dash, restoration and attached particles.
2. User checks T/R/F/E and Ikki audio/F-F/T/D/book; multiplayer visibility unchecked.
3. Two-player selection and moving targets with 100–150 ms latency and 5–10% loss.
4. Connect the user's F/book particles when ready; ask about Ikki combo effects.
5. First attacking projectile with hits, defenses, clashes and book W reflection.
6. Map/round-zone data, rounds, masters, relic gating/bonuses and general order buffering.
