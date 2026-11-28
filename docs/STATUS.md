# Status

Snapshot of the project; history is in git. Last update: 2026-11-28.

## Where we are

Step 6: Ikki and Zenitsu full kits, Fuyuki (`Assets/Scenes/Fuyuki.unity`, `FuyukiNavBaker`, `MapNavGrid`),
all 4 Masters & Seals (`Loadouts`), Rounds & Economy (`RoundState`, Grail, Relics), 9 Base Shop items,
and Kiritsugu's Black Market (`BlackMarketState`, `BlackMarketPanel`) work in Core, Net, VFX and View
(`Assets/Scenes/SampleScene.unity` remains flat fallback). Includes VFX audit fixes, `VisualSmoothing`
teleport snap, 3D projectile steering/trails, and cleaned Fuyuki heightmap.

## Last session (2026-11-28)

- Audited `Assets/Fbt/Vfx`, `VfxPlayer`, `VfxModelDrawer`, and `VfxImporter`, adding `VfxAuditFixTests`:
  fixed CreateSpiralSphere, RemapScalarOnceTimed, RemapScalar, MoveToHitbox, `RenderModels` isolation,
  ContinuousEmitter.Restart, `SpriteSheet`, `VectorInput`, MovementRotateParticleAroundAxis,
  `ModelHitboxCache` restart, ground slope lifting/LOS, and `ParticleSystem.SetControlPointModel`.
- Fixed teleport glide in `VisualSmoothing` (`Unit.LastBlinkTick`, `Unit.LastTeleportTick`, `ZenitsuCombo`,
  `VisualSmoothingTests`) and removed visual-vs-simulation speed overrides on `AbilityVisual`.
- Fixed Kiritsugu bullet trapezoid (`Fbt/ParticleSpritecard` 16x anisotropic samplers), vertical terrain
  jerking / cliff burying (`UnitViews.Events.cs`: 5-sample median ground + unified clamped lookahead and
  slope-scaled speed), and Rin's 3D-tilted 64/s sprite trail (rin_projectile_self and rin_projectile_glow).
- Cleaned `FuyukiNavBaker` heightmap baking (removed vertex-max stamping overhang, added 1-cell trench
  bridging) and rebaked `Assets/Data/Resources/Maps/fuyuki.nav.bytes` (walkable cracks 565 -> 1, deep Arena
  dips 39 -> 0, guarded by `MapNavGridTests`; 605/605 EditMode tests green).

## Not committed

None.

## Open threads, in order

1. User verifies Shop/Black Market, Rounds, Masters, and Fuyuki seams in Play Mode.
2. Tune `MapMetadata.SecretShop` and 1280x720 HUD spacing if needed; port Nanaya or hook Ikki F/book particles.
