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
- Capsules and the IMGUI HUD are placeholders until roadmap step 4.
- Feel is checked by the user in Multiplayer Play Mode with the Latency Simulator; give
  them a short checklist.
