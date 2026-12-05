---
trigger: glob
globs: "**/Assets/Fbt/View/**"
---
# Fbt.View rules

- View reads Core state and never mutates it. Input leaves as `Order` via `GameNet.QueueOrder`.
  Simulation ↔ Unity coordinates go only through `WorldScale` (100 u = 1 m, sim XY → Unity XZ;
  `WorldScale.ToWorld` already samples `WorldScale.GroundY` — never re-wrap or call `WorldScale.GroundY` twice).
- Draw own unit via `VisualSmoothing` (predicted) and non-local units via `ClientPrediction.RemoteWorld`
  (`ClientPrediction.World` + 1-tick `VisualSmoothing` on local host; 60 Hz `ClientPrediction.Remote` /
  `RemoteInterpolation.World` on remote clients). Only positional grabs (`ZenitsuE`, `HeraclesCharge`,
  `LiShuwenR`) smoothly blend remote pose onto predicted coordinates without switching state/event/HUD timelines.
- **Anti-duplication & clean boundaries**:
  - Check `docs/API_INDEX.md` (`WorldScale`, `UnitViews`, `HudChrome`, `HudModifiers`, `PredictedEventFilter`,
    `AbilityVisual`, `VfxPlayer`) and existing `UnitViews.Events.cs` helpers (`UnitViews.SyncLoopEffect`,
    `UnitViews.SpawnTimed`, `UnitViews.PlayFromStart`, `UnitViews.PlayOut`, `UnitViews.PlaySound`, `UnitViews.HitPos`)
    before writing local helpers.
  - Consume `SimEvent` (`PredictedEventFilter.IsTracked` for rollback-safe one-shots); never infer hits from
    `Unit.LastDamagedTick` + distance or poll new per-ability `*Seq` / `Last*Tick` fields.
  - Keep hero names/types out of shared HUD/View (`HeroPanel`, `GameHud`, `UnitBars`, `FollowCamera`, `PlayerInput`): drive
    slots from `Loadouts.Slots`, visuals from `AbilityVisual` / `HeroVisual`, numbers/flags from `Ability`, and bespoke camera/rig hooks through `IUnitLoadoutView` or narrow role interfaces (`I*`).
  - Put new hero views into dedicated `IUnitLoadoutView` classes; never dump hero or shared helpers into
    another hero's or skill's `UnitViews.*.cs` partial file to bypass the 1200-line cap (`DocsFreshnessTests`; soft target ~700–800 lines).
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
