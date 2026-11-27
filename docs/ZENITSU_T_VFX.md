<!-- Created by ChatGPT/Codex. -->
# Zenitsu T particle port

The user chose original Dota effects. Current Lua/KV are the reference; Warcraft is
excluded. The view uses the original spell9 charge (stretched over six charge units),
spell15 dash, icon, Zenitsu.T voice and Zenitsu.E.Drop on each final contact.

The active closure has 48 effects, including charge, simple/protected lightning,
close-pass trail/endcap, opening aftershock and charge seal. Every active dependency
and texture exists; implemented functions have zero unread fields. Canonical pass
and fading-ray sources replace their stale compiled copies, including disabled data.
The disabled copy-for-impact reference is not used at runtime.

<!-- Created by ChatGPT/Codex. -->
Renderer defaults are audited as effective dependencies, not only resource strings.
The original base_sprite and base_trail textures are imported from the Dota VPK at
materials/particle/base_sprite and materials/particle/base_trail. Runtime texture
loading and the importer regression tests cover both; no replacement texture is used.

| Added function | Source behavior retained |
| --- | --- |
| RemapSpeedtoCP | CP delta/step speed, optional velocity change, clamped remap and component write |
| RadiusDecay | Kill at or below the minimum radius |
| RemapCPtoScalar | Input/output ranges, alpha limits, set methods, creation window and interpolation clock |
| MaintainEmitter | Target/scale, duration/start, rate budget, distributed/instant births and final top-up |
| SetPerChildControlPoint | Group, count/source/increment, particle count and velocity/vector orientation |
| RestartAfterDuration | Random duration, optional CP scale, system or selected child restart |
| PinParticleToCP | Selection, offsets, interpolation, all release policies and retained initial velocity |
| SetControlPointOrientation | World/head-relative QAngle, once/random modes and interpolation |

Per-function state belongs to each system instance. Restart preserves age and live
particles, restarts burst/finite emitters and the relevant path/warp/count counters.
The pass trail updates CP2 on the drawn dash clock; stopping it starts its real
endcap. The seal follows CP0 on the caster clock. Both trees finish after stopping.

The opening also uses the original Source sphere model: 354 vertices, 648 triangles,
source-space scale and selected skin 12. Its original shield material and color/
translucency textures are imported, with additive blend, backfaces and UV rotation.
See Assets/Art/Vfx/Models/SourceSphere/README.md for conversion and material limits.
The stock-prefab scanner preserves its Source-path registration during later imports.

Remaining limits are explicit:

- Projected ground decals, deferred particle lights and particle-driven screen shake
  remain unsupported in the shared aftershock renderer. Their original data is kept.
- MaintainEmitter uses authored counts instead of compiled particle snapshots; these
  effects do not bind a snapshot. Pin center-distance release uses live position bounds;
  the seal uses the default no-break mode, so that limit does not affect it.
- The sphere uses the existing neutral-light model shader. Dota hero lighting/cloak
  and unused sphere skins are outside this port.

Verification: 26 T mechanic cases cover both branches, pulses, interruption, target
loss/displacement, parry, direct-only protection, authority, malformed state, snapshot
resumption and delayed/lossy prediction. Particle cases cover all eight new functions,
real trees, textures, field reads, cleanup and actual skinned animation movement.
An isolated model-drawer check also produced two sphere draws with skin 12, both maps,
additive/backface flags and 90-degree UV rotation. No shader or compile errors remain.
Live gameplay and the final visual/sound balance have not been checked this task.
