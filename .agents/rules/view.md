---
trigger: model_decision
description: Fbt.View presentation, unified timeline, GPU/MonoBehaviour lifecycle hygiene, UI Toolkit, HeroLit/HeroTranslucent shaders, FoW, audio, and View facades. Apply when planning or editing Assets/Fbt/View.
---
# Fbt.View rules

- View reads Core state and never mutates it. Input leaves as `Order` via `GameNet.QueueOrder`.
  Simulation ↔ Unity coordinates go only through `WorldScale` (100 u = 1 m, sim XY → Unity XZ;
  `WorldScale.ToWorld` already samples `WorldScale.GroundY` — never re-wrap or call `WorldScale.GroundY` twice).
- Draw all units on one unified server timeline (`ClientPrediction.World`): local host uses authoritative
  60 Hz state + 1-tick `VisualSmoothing`; remote clients render all units (including own hero/master)
  and projectiles via 60 Hz `ClientPrediction.Remote` (`RemoteInterpolation.World` + `RemoteInterpolation.TryGetProjectilePosition`),
  with zero rollback/pose-blend hacks. Show real RTT via `GameNet.PingMs` (`0 ms` on host) and buffer
  delay separately via `UnitViews.RemoteDelayMs`.
- **View facades & lifecycle hygiene** (global anti-duplication/hero-isolation/non-`partial` `UnitViews` rules live in `AGENTS.md`):
  - Check `Fbt.View` in `docs/API_INDEX.md` and shared facades (`ViewRuntimeUtils`, `HudAssets`, `HudFormat`, `IHudModal`, `HudChrome`, `RasterEmblemCompositor`, `MeshClusterUtils`, `BaseZoneView`, `UnitViews.SyncLoopEffect`, `UnitViews.SpawnTimed`, `UnitViews.PlayFromStart`, `UnitViews.PlayOut`, `UnitViews.PlaySound`, `UnitViews.HitPos`) first; deduplicate one-shots via `PredictedEventFilter.IsTracked`.
  - **GPU resource & `MonoBehaviour` lifecycle**: never call `Resources.Load`/`Shader.Find` per frame or per proc (use `HudAssets.LoadTexture` / `ViewRuntimeUtils.ResolveShader`); never instantiate `new MaterialPropertyBlock()` in a `MonoBehaviour` field or static initializer (lazy-init on first use); every static `Mesh`/`Material`/`Texture2D` created with `HideFlags.DontSave`/`HideFlags.HideAndDontSave` MUST have a static disposal method (like `ViewRuntimeUtils.DisposeSharedAssets`) hooked to `#if UNITY_EDITOR AssemblyReloadEvents.beforeAssemblyReload` and `UnitViews.OnDestroy`; use `ViewRuntimeUtils.DestroySafe` instead of raw `Object.DestroyImmediate`.
  - Register every new transient HUD modal on `IHudModal` in `GameHud` instead of adding manual open/close checks.
  - Drive shared HUD slots from `Loadouts.Slots` and visuals from `AbilityVisual` / `HeroVisual`.
- HUD uses UI Toolkit (`Assets/Fbt/View/Resources/Hud`); ignore WASD directional focus moves during combat at the panel root. Never set `UsageHints.GroupTransform` on containers with `GradientBar` (`generateVisualContent`), nested `UsageHints.DynamicTransform` children, or `DisplayStyle` toggles (breaks Unity 6 UIR rendering).
- Models import via `VmdlModelImporter` (`.fbtmodel.json` + `.png`, or `.vmdl`/`.vmat`/`.png` beside FBX; portrait cameras stripped).
  Read FBX take metadata in OnPreprocessAnimation and verify clips move skinned bones; prefer exact vmdl parent name before space fallback.
- Character shaders:
  - Opaque character models use `Assets/Fbt/View/Resources/HeroLit.shader` (shared `Assets/Fbt/View/Resources/FbtHeroLighting.hlsl`: matte-first stylized lighting, baked UV2 AO & height via `HeroMeshAoBaker`, auto surface profiles, true-night Fresnel rim, optional `_MaskMap`/`_BumpMap`, and stencil bit 5 `Ref 32` + hero silhouette mask driving `HoverOutlineRenderFeature` Pass 10–11 outer+inner character inking; units ground with `Assets/Fbt/View/Resources/HeroContactShadow.shader`).
  - Runtime translucency & invisibility use `Assets/Fbt/View/Resources/HeroTranslucent.shader` (same `FbtHeroLighting.hlsl` for 1-to-1 opaque parity + 2-pass depth pre-pass + optical-cloak Fresnel) at AfterRenderingTransparents (before `VfxRenderFeature`; never `Fbt/ParticleModel` or UnitStatusOverlay for stealth). Non-character two-sided materials use `Assets/Fbt/View/Resources/HeroLitTwoSided.shader`.
- Keep `MonoBehaviour` primary filenames/GUIDs (`UnitViews.cs`, `VfxPlayer.cs`, `PlayerInput.cs`, `GameHud.cs`),
  `[DefaultExecutionOrder]`, and `[SerializeField]` intact; assign new model refs via `SerializedObject` after compile.
- Animated particle attachments update in `VfxPlayer` LateUpdate before simulation; reading sword bones in `UnitViews` Update lags a frame.
- Projectile VFX in `UnitViews.Events.cs` use simulation speed and steer CP1 via 5-sample median ground height + slope-scaled CP2 speed.
- Bind every gameplay `VfxPlayer.Play` effect via `VfxPlayer.Effect.BindClock`, use unit-clock timers (`Entry.ActionRemaining`) instead of `Time.time`,
  and keep 3D `AudioSource` + `AudioLowPassFilter` on child `"Audio"` so 2D `Entry.ComboMusic` is never muffled.
- Gate dead/downed enemy inspection (`HeroPanel`, `FollowCamera.CenterOn`), `DuelTopBar` round HP resets, and looping/trail/bone VFX strictly on `FogOfWarView` visibility.
- **Structured descriptions, Codex & Russian UI copy**: follow `.agents/skills/codex-and-patchnotes/SKILL.md` (`DescriptionBlocks` layout & Russian glossary).
