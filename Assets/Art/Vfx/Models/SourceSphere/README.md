<!-- Created by ChatGPT/Codex: conversion and integration notes; Valve owns the source asset. -->
# Source particle sphere

Original models/particle/sphere.vmdl from Dota game/dota/pak01_dir.vpk, exported
with Source2Viewer CLI as glTF. The mesh asset preserves its 354 vertices and 648
triangles. Undo the exporter's 0.0254 scale, apply this project's 0.01 scale,
convert Source axes through UnityParticleModel, reverse winding for Unity and flip V.
No generated replacement geometry is used. The original decompiled vmdl is retained.

ParticleModelSkins records the source path and 14 material-group slots. Only skin 12,
the one the current aftershock uses, is imported here. It selects the original
sphere_shield material and its exported color/translucency textures, at their source
paths under Resources/vfx. Other current sphere effects already override materials.
The model table scanner retains this prefab during a future particle import.

shortcut: particle model materials retain the existing neutral-light shader;
Dota's full hero lighting, cloak and material families are not reproduced. Skin 12
has cloak disabled, flat normals and zero specular/rim/bloom. Its additive blend,
backfaces, base/translucency textures and authored UV rotation are connected.
