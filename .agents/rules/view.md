---
trigger: glob
globs: "**/Assets/Fbt/View/**"
---
# Fbt.View rules

- View reads Core state and never mutates it. Input leaves as `Order` via `GameNet.QueueOrder`.
  Simulation ↔ Unity coordinates go only through `WorldScale` (100 u = 1 m, sim XY → Unity XZ).
- Draw own unit via `VisualSmoothing` (predicted) and non-local units via `ClientPrediction.RemoteWorld`
  (`ClientPrediction.World` + 1-tick `VisualSmoothing` on local host; 60 Hz `ClientPrediction.Remote` /
  `RemoteInterpolation.World` on remote clients). Only positional grabs (`ZenitsuE`, `HeraclesCharge`,
  `LiShuwenR`) smoothly blend remote pose onto predicted coordinates without switching state/event/HUD timelines.
- HUD uses UI Toolkit (`Assets/Fbt/View/Resources/Hud`). Keep hero names out of HUD code (`HeroPanel`,
  `GameHud`): slots come from `Loadouts.Slots`, visuals from `AbilityVisual` / `HeroVisual`, numbers from
  `Ability`. Ignore WASD directional focus moves during combat at the panel root while keeping menu/Tab/tooltips.
- Models import via `VmdlModelImporter` (`.fbtmodel.json` + `.png`, or `.vmdl`/`.vmat`/`.png` beside FBX; portrait cameras stripped).
  Read FBX take metadata in OnPreprocessAnimation (not OnPreprocessModel) and verify clips move skinned bones.
  For attachments, prefer exact vmdl parent name, then fallback to spaces in place of underscores.
- Runtime hero translucency uses `Assets/Fbt/View/Resources/HeroTranslucent.shader` (UniversalFragmentPBR)
  paired with whole-unit Pass 4 depth pre-pass in `HoverOutlineRenderFeature`; never fade live heroes
  with `Fbt/ParticleModel` (`SampleSH * 0.4` tint shift) or per-mesh depth pre-pass (double-alpha geoset seams).
  Two-sided hero materials (`.fbtmodel.json` twoSided or `.vmat` F_RENDER_BACKFACES 1) use
  `Assets/Fbt/View/Resources/HeroLitTwoSided.shader` so backfaces flip normals cleanly.
- Local slow motion uses scaled time for snapshot arrival and remote interpolation. Feel is checked by the
  user in Multiplayer Play Mode with Latency Simulator; give a short checklist.
- Animated particle attachments update in `VfxPlayer` LateUpdate before simulation; reading sword bones in
  `UnitViews` Update lags Unity's pose by a frame. Play cues on the drawn timeline (`IkkiFF.HitTargetIds` for F-F).
- Assign new model refs via `SerializedObject` after compile and save through Unity (no inline YAML comments).
- Keep `MonoBehaviour` primary filenames/GUIDs (`UnitViews.cs`, `VfxPlayer.cs`, `PlayerInput.cs`, `GameHud.cs`),
  `[DefaultExecutionOrder]`, and `[SerializeField]` intact; split via `partial` files (≤ 800 lines, target ≤ 700)
  and check `docs/API_INDEX.md` first.
- Projectile VFX in `UnitViews.Events.cs` must use simulation speed (never fake CP2.x speeds) and steer CP1
  via 5-sample median ground height + clamped lookahead with slope-scaled CP2 speed.
- Bind every gameplay `VfxPlayer.Play` effect via `VfxPlayer.Effect.BindClock` (including one-shots and
  `VfxPlayer.Effect.Stop` endcaps), use remaining unit-clock timers (`Entry.ActionRemaining`) instead of `Time.time`,
  and keep 3D `AudioSource` + `AudioLowPassFilter` on child `"Audio"` so 2D `Entry.ComboMusic` is never muffled.
- Gate dead/downed enemy inspection (`HeroPanel`, hiding live `Ability.ActiveForm` swaps and fogged hero items
  when inspecting their visible Master, and blocking `FollowCamera.CenterOn` onto fogged enemies), `DuelTopBar`
  round HP resets, `FogOfWarView` summon vision (`Loadouts.StrashilkaMine`/`Loadouts.StrashilkaHunter` give 0),
  and looping/trail/bone VFX destruction strictly on fog visibility.
- Register new one-shot combat callout `SimEventKind`s in `PredictedEventFilter.IsTracked` so rollback tick
  shifts never replay predicted callouts twice.
