<!-- Created by ChatGPT/Codex: import notes; the particle art belongs to its original authors. -->
F uses the current Dota addon sources, with canonical vpcf66 text preferred over
older compiled assets. The seven roots and their active children form 63 effects:
charge, owner route beam/precast, enemy warning, release blast, strike and dash trail.
All active texture paths resolve to original imported PNG/sheet resources; no aliases.
The existing importer checks addon, Dota and core for stock texture dependencies.

The view sets the same control points as zenitsu_f.lua: range CP0/CP2 start, CP1 end,
CP4 white and CP6.x one; precast/warning CP0 start and CP2 end; strike CP0 50 units
above the start and CP1 another 1400 units above it; trail CP2 follows the dasher.
Charge/preparation use the caster clock; the moving lightning uses the dash clock.
Old route segments keep their particle ages when Q adds a new point. Their camera
anchor follows the final endpoint only for the owner.

GodspeedPaths.cs, GodspeedRemaps.cs and GodspeedVectors.cs port 23 missing functions.
Every field of a supported active function is read. Tests load the original trees,
check dependencies and fields, then simulate start/endcap and check finite positions.
The charge and release clips also have tests proving that the skinned bones move.
The source RenderSound Harpy cue is imported and played explicitly by UnitViews.

<!-- Created by ChatGPT/Codex. -->
C_INIT_CreateOnModel and C_OP_LockToBone use the original hitboxes, mesh skin and
live animated bones. Hidden heroes still evaluate their skeletons. Placement supports
hitbox/bone and mesh modes, shell/bias/volume sampling and inherited bone velocity;
locking supports lifetime fade, rigid motion and normal/angle rotation.
Remaining renderer limitations (shortcut: implement when full Source lighting is
needed): C_OP_RenderDeferredLight and C_OP_ControlpointLight. General
C_OP_RenderSound is unsupported; this skill's cue is handled explicitly. Particle
lighting does not illuminate the arena/model. Original sprite/rope/trail data is intact.
LOS sees the flat arena floor; noise uses collection age in place of world time.
The Harpy event selects one of its four original samples without its small random pitch.

An isolated editor render of route/blast/strike is saved in Temp/zenitsu-f-effects.png.
No FishNet Host or Play Mode was started for that isolated render. A later authorized
solo Host run checked early/full release, actual poses, camera, hidden mesh, damage,
D burst, non-damaging blast and cleanup. Live phase captures and result logs are in
Temp/zenitsu-f-live-*. The game was stopped cleanly after both scenarios.
