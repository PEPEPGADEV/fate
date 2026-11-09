---
paths:
  - "Assets/Fbt/View/**"
---

# Fbt.View rules

- View reads Core state and never changes it. Input leaves as an `Order` through
  `GameNet.QueueOrder`.
- Simulation ↔ Unity coordinates only through `WorldScale` (100 units = 1 m, sim XY →
  Unity XZ).
- Own unit is drawn through `VisualSmoothing` (predicted, corrections fade). Others are
  drawn through `RemoteInterpolation` (server snapshots, adaptive delay, fed by
  `ClientPrediction.Restored`). Do not draw others from the predicted mirror: they
  teleport at high ping (docs/DECISIONS.md).
- The HUD uses UI Toolkit; layout and styles are in `Assets/Fbt/View/Resources/Hud`.
  Its default WASD navigation conflicts with ability keys: ignore directional focus moves
  during combat; retain menu/lobby navigation, Tab focus and pointer tooltips.
  Handle navigation at the panel root: with no focus, events bypass the UIDocument root.
  Unit models come from `Assets/Art` through
  `VmdlModelImporter`; a new hero model needs its .vmdl, .vmat and .png beside the FBX.
  Addon FBX contain a portrait camera: an FBX imported outside that importer must have
  camera import off, or each unit instance renders over the game camera.
- Feel is checked by the user in Multiplayer Play Mode with the Latency Simulator; give
  them a short checklist.
