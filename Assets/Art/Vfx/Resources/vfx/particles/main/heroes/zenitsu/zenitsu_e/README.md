<!-- Created by ChatGPT/Codex. Import notes; the particle assets belong to the original addon. -->
# Zenitsu E particles

The four roots are kez_katana_impale (rise), zen_lighting_impale_strike (fall),
zen_e_dust and zen_aftershock_crack (landing). Their closure contains 28 effects.
Canonical vpcf66 sources were copied from the addon; the vpcf61 lines child was
decompiled from its compiled addon asset through Source2Viewer. Five missing
addon textures were extracted with the project's existing importer.

Rise sets CP0 at caster height +200 and CP3 at the 800-unit destination.
Fall sets CP0 at the caster +256 and CP3 at the caster -768, beginning 0.075 s
before the final 0.2 s fall. The crack uses CP0/CP3 at ground and CP1 = (300,300,300).
All effects use the caster's clock. Full-charge lightning follows CP2 and hides
the falling mesh; interrupted rise and displaced caster effects are removed.

The supported function audit has no unread fields. Added runtime support:
C_OP_OscillateVector (rise embers), C_OP_NormalLock (rise streak orientation),
C_OP_RemapDirectionToCPToVector (landing shockwave radial normals), and
C_OP_InheritFromParentParticlesV2 (debris glows inherit position and radius x5).

shortcut: stock aftershock children still skip C_OP_RenderProjected,
and C_OP_RenderDeferredLight.
Add these when full landing parity is needed. Creation noise, speed remapping and
the parent-particle initializer are supported by the functions added for F.
C_OP_RenderScreenShake is represented by the view's existing camera-shake hook.
The original light_glow_01 and point_spotlight_cone textures are imported from
game/core/pak01_dir.vpk. The importer checks addon, Dota and core in that order.
No replacement textures are needed for this closure.

<!-- Created by ChatGPT/Codex. -->
The V2 operator reads all eight source fields. It retains the parent id through
buffer compaction, supports forward/reverse/fractional/random binding and all four
missing-parent policies, and applies the source's vector/scalar interpolation rules.
Tests cover those cases and the original aftershock glow. Its seven instances across
four imported effects have no unread fields. Bone-index streams remain the existing
skeletal-rendering limitation; these landing operators use radius and position.
