# Fbt.View rules
Scope: `Assets/Fbt/View`

- View reads Core state and never changes it. Input leaves as an `Order` through
  `GameNet.QueueOrder`.
- Simulation ↔ Unity coordinates only through `WorldScale` (100 units = 1 m, sim XY →
  Unity XZ).
- Own unit is drawn through `VisualSmoothing` (predicted, corrections fade). Others are
  drawn wholly (position, events, clips, facing, projectiles) from `ClientPrediction.Remote`
  and its `RemoteInterpolation.World`. Do not read others from the predicted mirror: they
  teleport at high ping and run a round trip ahead (docs/DECISIONS.md). The server's lag
  compensation assumes others are drawn at `RemoteInterpolation.RenderTick`.
- The HUD uses UI Toolkit; layout and styles are in `Assets/Fbt/View/Resources/Hud`.
  Nothing hero-specific in HUD code: slots come from `Loadouts.Slots`, names, icons and
  tooltips from `AbilityVisual` and `HeroVisual`; tooltip numbers from the ability itself.
  Its default WASD navigation conflicts with ability keys: ignore directional focus moves
  during combat; retain menu/lobby navigation, Tab focus and pointer tooltips.
  Handle navigation at the panel root: with no focus, events bypass the UIDocument root.
  Unit models come from `Assets/Art` through
  `VmdlModelImporter`; a new hero model needs its .vmdl, .vmat and .png beside the FBX.
  Addon FBX contain a portrait camera: an FBX imported outside that importer must have
  camera import off, or each unit instance renders over the game camera.
- Feel is checked by the user in Multiplayer Play Mode with the Latency Simulator; give
  them a short checklist.
- Local slow motion uses scaled time for both snapshot arrival and remote interpolation;
  an unscaled interpolation clock runs test enemies ahead of the slowed simulation.
- Animated particle attachments update in VfxPlayer's LateUpdate before simulation;
  reading sword bones in UnitViews.Update lags Unity's evaluated pose by a frame.
- Play skill cues on the drawn timeline. F-F impact audio uses `IkkiFF.HitTargetIds`.
  The raw dash contacts include blocks and disappear when the dash ends.
- Assign new model references with SerializedObject after the field compiles and save
  through Unity. Editing the open scene file can block the bridge on Reload. Inline
  YAML comments can prevent Unity from reading the next serialized field.
- For model attachments, prefer the exact vmdl parent name, then try FBX names with
  spaces in place of underscores. Zenitsu's breath uses this fallback.
- Read FBX take metadata in OnPreprocessAnimation, not OnPreprocessModel. Vmdl frame
  ranges are relative to the actual take's first frame; verify that clips move skinned bones.
- Keep `MonoBehaviour` primary filenames/GUIDs (`UnitViews.cs`, `VfxPlayer.cs`, `PlayerInput.cs`,
  `GameHud.cs`), `[DefaultExecutionOrder]`, and `[SerializeField]` intact; split large View
  files into `partial` files (≤ 700 lines), check `docs/API_INDEX.md` first, and keep hero names
  out of `HeroPanel` and `GameHud`.
- Projectile VFX in `UnitViews.Events.cs` must use simulation speed (never override CP2.x with fake
  visual speeds) and steer CP1 via 5-sample median ground height + clamped lookahead with
  slope-scaled CP2 speed across all projectiles, never 32u extrapolation or far flat targets.
- Bind every gameplay `VfxPlayer.Play` effect via `Effect.BindClock` (including one-shots and
  `Effect.Stop` endcaps), use remaining unit-clock timers (`Entry.ActionRemaining`) instead of
  `Time.time` deadlines, and keep 3D `AudioSource` + `AudioLowPassFilter` on a child `"Audio"`
  object so `AudioLowPassFilter` never muffles 2D `Entry.ComboMusic` on the unit root.
