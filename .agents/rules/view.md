---
trigger: glob
globs: "**/Assets/Fbt/View/**"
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
- **View extension hygiene** (see `AGENTS.md` for global anti-duplication, `SimEvent`, and decomposition rules):
  - Search the `Fbt.View` section of `docs/API_INDEX.md` and shared facades (`ViewRuntimeUtils`, `HudAssets`, `HudFormat`, `IHudModal`, `HudChrome`, `RasterEmblemCompositor`, `MeshClusterUtils`, `BaseZoneView`, `UnitViews.SyncLoopEffect`, `UnitViews.SpawnTimed`, `UnitViews.PlayFromStart`, `UnitViews.PlayOut`, `UnitViews.PlaySound`, `UnitViews.HitPos`) before writing local helpers; deduplicate one-shots via `PredictedEventFilter.IsTracked`.
  - **GPU resource & `MonoBehaviour` lifecycle hygiene**: never call `Resources.Load`/`Shader.Find` per frame or per proc (use `HudAssets.LoadTexture` / `ViewRuntimeUtils.ResolveShader`); never instantiate `new MaterialPropertyBlock()` in a `MonoBehaviour` field or static initializer (lazy-init on first use); every static `Mesh`/`Material`/`Texture2D` created with `HideFlags.DontSave`/`HideFlags.HideAndDontSave` MUST have a static disposal method (like `ViewRuntimeUtils.DisposeSharedAssets`) hooked to `#if UNITY_EDITOR AssemblyReloadEvents.beforeAssemblyReload` and `UnitViews.OnDestroy`; use `ViewRuntimeUtils.DestroySafe` instead of raw `Object.DestroyImmediate`.
  - Register every new transient HUD modal on `IHudModal` in `GameHud` instead of adding manual open/close checks.
  - Keep hero types out of shared View/HUD (`HeroPanel`, `GameHud`, `UnitBars`, `FollowCamera`, `PlayerInput` — ratcheted in `DocsFreshnessTests`): drive slots from `Loadouts.Slots`, visuals from `AbilityVisual` / `HeroVisual`, and put **new** hero presentation in standalone non-`partial` classes under `Assets/Fbt/View/Heroes/<Hero>/` implementing `internal` `UnitViews.IUnitLoadoutView` (`DocsFreshnessTests.UnitViews_PartialFileCount_DoesNotGrow` blocks new `UnitViews*.cs` files).
- HUD uses UI Toolkit (`Assets/Fbt/View/Resources/Hud`); ignore WASD directional focus moves during combat at the panel root.
- Models import via `VmdlModelImporter` (`.fbtmodel.json` + `.png`, or `.vmdl`/`.vmat`/`.png` beside FBX; portrait cameras stripped).
  Read FBX take metadata in OnPreprocessAnimation and verify clips move skinned bones; prefer exact vmdl parent name before space fallback.
- Runtime hero translucency & invisibility use `Assets/Fbt/View/Resources/HeroTranslucent.shader` (2-pass whole-unit
  depth pre-pass + PBR/stealth optical-cloak Fresnel) rendered by `HoverOutlineRenderFeature` at AfterRenderingTransparents
  (after skybox/water/rings, before `VfxRenderFeature`; never `Fbt/ParticleModel` or UnitStatusOverlay for stealth).
  Two-sided materials use `Assets/Fbt/View/Resources/HeroLitTwoSided.shader`.
- Keep `MonoBehaviour` primary filenames/GUIDs (`UnitViews.cs`, `VfxPlayer.cs`, `PlayerInput.cs`, `GameHud.cs`),
  `[DefaultExecutionOrder]`, and `[SerializeField]` intact; assign new model refs via `SerializedObject` after compile.
- Animated particle attachments update in `VfxPlayer` LateUpdate before simulation; reading sword bones in `UnitViews` Update lags a frame.
- Projectile VFX in `UnitViews.Events.cs` use simulation speed and steer CP1 via 5-sample median ground height + slope-scaled CP2 speed.
- Bind every gameplay `VfxPlayer.Play` effect via `VfxPlayer.Effect.BindClock`, use unit-clock timers (`Entry.ActionRemaining`) instead of `Time.time`,
  and keep 3D `AudioSource` + `AudioLowPassFilter` on child `"Audio"` so 2D `Entry.ComboMusic` is never muffled.
- Gate dead/downed enemy inspection (`HeroPanel`, `FollowCamera.CenterOn`), `DuelTopBar` round HP resets, `FogOfWarView`
  summon vision (`Loadouts.StrashilkaMine`/`Loadouts.StrashilkaHunter` give 0), and looping/trail/bone VFX strictly on fog visibility.
- **Structured descriptions & strict Russian copy (`DescriptionBlocks`, reference: `AbilityVisuals.LiShuwen.cs`, `TalentVisuals.LiShuwen.cs`)**:
  - Build ability, talent, and item descriptions via `DescriptionBlocks.Create` (rendered uniformly by `HeroPanel`, `KitInspectorView`,
    and fullscreen right-inspector `TalentTreePanel` with string-cached rebuilds; legacy plain strings still fall back to `Label`).
  - Layout order: `.AbilityIcon` chips (on talents modifying specific skills) -> `.Summary` (1–2 crisp sentences without repeating
    header LVL/damage-kind/cast/CD pills; if a skill has both Active and Passive parts, always split them into two separate `.Summary`
    blocks with highlighted `Активно:` / `Пассивно:`) -> `.Stat` key-value rows (`DescriptionBlocks.Damage`, `DescriptionBlocks.DamageRange`,
    `DescriptionBlocks.Sec`, `DescriptionBlocks.Num`, `DescriptionBlocks.Ctrl`, `DescriptionBlocks.Guard`; dynamic LVL scaling belongs
    here uniformly, not mixed between summary and note) -> `.Note` (stance/caveats)
    -> `.Recast` (blue card inside any primary skill that has a recast/2nd form, pulling live stats from the recast ability so players
    can read it in combat) -> `.Talent` / `.TalentPoints` (`white`/`yellow`/`red` callouts with optional skill icon; always split
    multi-effect talent cards into short highlighted `.TalentPoints` bullets instead of multi-sentence prose walls).
  - Strict Russian prose: no slang or anglicisms in mechanic text (use оглушение, отбрасывание, удар, отскок назад, применение способностей,
    направленные в цель, по площади — never тычка/стан/отброс/бекдеш/скиллы/прожектайлы/таргетные/AoE/unit `u`); state exact area geometry
    (e.g. `длина X · ширина A → B`, never vague «конус»); show real KV/Core rates and losses instead of «слегка» or hidden base multipliers;
    omit self-evident non-effects players already infer visually.
