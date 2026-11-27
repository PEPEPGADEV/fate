<!-- Created by ChatGPT/Codex: implementation notes; particle art belongs to its original authors. -->
# Zenitsu R presentation

R uses the current Dota Lua/KV and original particle sources. Its four roots are the
shared charge, simple dash, hidden dash and particles/main/vfx/vfx_hit_impulse.vpcf.
Their active closure contains 22 effects. The dash follows CP2; the charge and
victim's impulse follow CP0. All use the caster's clock; moving lightning additionally
uses its dash clock. The lift keeps the original gravity/air-drag height curve.

The original spell9 charge/windup and spell15 dash clips move the actual skinned
model. The source icon, Zenitsu.R release sample and Zenitsu.E.Drop hit sample are
connected. Each retained contact plays once on the drawn simulation timeline.

The current addon also stores older vpcf45 children. Their legacy sphere CP/range,
radius/speed scaling, local-axis convention and offset CP use the same existing
initializer as the newer transform form, following VRF's format-upgrade rules.
Three additional original textures were imported at their authored paths, including
the hit impulse's shockwave texture. There are no substituted texture aliases.

shortcut: deferred particle lights do not illuminate the arena/models; implement
C_OP_RenderDeferredLight when that renderer integration is added. The three light
children retain their source data. Supported active functions have no unread fields.
The original sprite/trail effects are present. No Warcraft source or staging was used.

<!-- Created by ChatGPT/Codex. -->
All 299 EditMode tests pass, including 17 R mechanic cases, original particle trees
and actual skinned pose movement. A solo Host connected but the transport failed
before R was exercised; Play Mode was stopped. The user chose to check the live
presentation after restarting Unity. The editor was left open with their unsaved
Shader Graph intact; no scene or shader graph was saved during the attempt.
