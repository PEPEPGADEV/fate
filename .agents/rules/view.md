---
trigger: manual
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
- HUD uses UI Toolkit (`Assets/Fbt/View/Resources/Hud`); ignore WASD directional focus moves during combat at the panel root. Never set `UsageHints.GroupTransform` on containers with `GradientBar` (`generateVisualContent`), nested `UsageHints.DynamicTransform` children, or `DisplayStyle` toggles (breaks Unity 6 UIR rendering).
- Models import via `VmdlModelImporter` (`.fbtmodel.json` + `.png`, or `.vmdl`/`.vmat`/`.png` beside FBX; portrait cameras stripped).
  Read FBX take metadata in OnPreprocessAnimation and verify clips move skinned bones; prefer exact vmdl parent name before space fallback.
- Character models import on `Assets/Fbt/View/Resources/HeroLit.shader` (shared `Assets/Fbt/View/Resources/FbtHeroLighting.hlsl`:
  matte-first stylized lighting, baked UV2 AO & height via `HeroMeshAoBaker`, auto surface profiles, true-night Fresnel rim,
  optional `_MaskMap`/`_BumpMap`, and stencil bit 5 `Ref 32` + hero silhouette mask driving `HoverOutlineRenderFeature` Pass 10–11
  outer+inner character inking; units ground with `Assets/Fbt/View/Resources/HeroContactShadow.shader`). Runtime translucency &
  invisibility use `Assets/Fbt/View/Resources/HeroTranslucent.shader` (same `FbtHeroLighting.hlsl` for 1-to-1 opaque parity +
  2-pass depth pre-pass + optical-cloak Fresnel) at AfterRenderingTransparents (before `VfxRenderFeature`; never `Fbt/ParticleModel`
  or UnitStatusOverlay for stealth). Non-character two-sided materials use `Assets/Fbt/View/Resources/HeroLitTwoSided.shader`.
- Keep `MonoBehaviour` primary filenames/GUIDs (`UnitViews.cs`, `VfxPlayer.cs`, `PlayerInput.cs`, `GameHud.cs`),
  `[DefaultExecutionOrder]`, and `[SerializeField]` intact; assign new model refs via `SerializedObject` after compile.
- Animated particle attachments update in `VfxPlayer` LateUpdate before simulation; reading sword bones in `UnitViews` Update lags a frame.
- Projectile VFX in `UnitViews.Events.cs` use simulation speed and steer CP1 via 5-sample median ground height + slope-scaled CP2 speed.
- Bind every gameplay `VfxPlayer.Play` effect via `VfxPlayer.Effect.BindClock`, use unit-clock timers (`Entry.ActionRemaining`) instead of `Time.time`,
  and keep 3D `AudioSource` + `AudioLowPassFilter` on child `"Audio"` so 2D `Entry.ComboMusic` is never muffled.
- Gate dead/downed enemy inspection (`HeroPanel`, `FollowCamera.CenterOn`), `DuelTopBar` round HP resets, `FogOfWarView`
  summon vision (`Loadouts.StrashilkaMine`/`Loadouts.StrashilkaHunter` give 0), and looping/trail/bone VFX strictly on fog visibility.
- **Structured descriptions & strict Russian copy (`DescriptionBlocks`, reference: `AbilityVisuals.TohnoShiki.cs`, `TalentVisuals.TohnoShiki.cs`, `AbilityVisuals.LiShuwen.cs`)**:
  - Build ability, talent, item, and complex buff descriptions via `DescriptionBlocks.Create` (rendered uniformly in `432px` HUD tooltips,
    `KitInspectorView`, and `TalentTreePanel` with string-cached rebuilds and inline `\n` encoding; legacy plain strings fall back to `Label`).
  - Layout order: `.AbilityIcon` chips -> `.Summary` (1–2 crisp combat-scannable sentences without repeating header LVL/damage-kind/cast/CD
    pills; split Active/Passive into two `.Summary` blocks with `Активно:` / `Пассивно:`) -> `.Stat` rows (1 fact = 1 short row,
    using `DescriptionBlocks.Damage`, `DescriptionBlocks.DamageRange`, `DescriptionBlocks.Sec`, `DescriptionBlocks.Num`, `DescriptionBlocks.Ctrl`,
    `DescriptionBlocks.Guard`; omit internal physics trivia like offsets/step intervals/heights)
    -> `.Note` (brief caveats only; never repeat `TalentTreePanel` header `TalentCatalog.AutoUnlockReason`) -> `.Recast` / `.RecastPoints`
    (blue card inside primary skills with recasts/follow-ups pulling live stats) -> `.Section` / `.Talent` / `.TalentPoints`
    (bullet cards for stance/control rules or talent effects — never duplicate the same facts across `.Summary`, `.Stat`, and `.TalentPoints`).
  - Strict, natural Russian prose: avoid stiff legalese, slang, and anglicisms (use оглушение, отбрасывание, удар, отскок назад,
    применение способностей, по площади — never тычка/стан/отброс/бекдеш/скиллы/прожектайлы/таргетные/AoE/unit `u`); keep a single
    glossary (здоровье, не HP/ОЗ/ХП; перезарядка, не КД внутри текста); state exact area geometry and live KV rates.
