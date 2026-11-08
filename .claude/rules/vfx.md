---
paths:
  - "Assets/Fbt/Vfx/**"
  - "Assets/Fbt/View/Vfx/**"
  - "Assets/Fbt/Tools/Editor/VfxImporter.cs"
---

# VFX rules

- `Fbt.Vfx` is pure C# (noEngineReferences) and works in Source space: game units, Z up,
  X forward, angles stored in radians. Only `VfxPlayer` converts to Unity space.
- New class: read its whole file in H:\mcp\ValveResourceFormat\ValveResourceFormat\Particles
  (renderers: H:\mcp\ValveResourceFormat\Renderer\Particles and its shaders) plus its base
  classes, port every field, register it in `Functions`, add a test when it has logic beyond
  a formula, rerun Fbt/VFX/Import Particles. The class is done only when coverage.txt's
  "Fields set in the data but not read" lists nothing for it: each field is ported or
  `Kv.Ignore`d with the reason (`KvAudit` tracks reads). Then show the user.
- Decompiled .vpcf from compiled files spell out every input field, but a function's own
  fields only when they differ from the default: defaults come from Source2Viewer.
- Mark simplifications with `shortcut:` comments (see Functions.cs); the user compares
  effects with Dota by eye in the VfxPreview scene.
- Effects are view-only: never read or write Core state from Fbt.Vfx.
- Many effects read numbers, not positions, from control points (ikki_slash: CP2 =
  (facing angle, 0, start delay); CP59.y = time scale - 1). Before judging an effect, read
  the Lua that spawns it and set the same control points.
- UV: Fbt.Vfx and the spritecard shader use Source UV (v = 0 at the texture's top); the
  shader flips to Unity (v up) only where it samples a texture. Check every renderer for m_TextureControls (UV rotation,
  scale, offset), m_flRadiusScale and m_bDisableZBuffering: easy to miss, they change the look.
- Effects draw only through `VfxRenderFeature` on the URP renderer assets (Assets/Settings);
  a new renderer asset needs it too. A renderer port fills records and `SpritecardUniforms`
  in Fbt.Vfx (tested there); the shader mirrors VRF's .slang, keep its function names.
- Some effects emit at CP0 and draw only once it moves (dash ropes like
  zen_sword_rays_big): drag the Vfx Preview object in Play Mode to see them.
- Check m_flOpStrength and the operator fade window on every operator: they often carry
  the timing (ikki_slash's spin dies out through a strength curve).
