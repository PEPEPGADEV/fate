# Status

Snapshot of where the project stands. Rewritten in full by /handoff at the end of every
session; history is in git. Last update: 2026-11-08.

## Where we are

Roadmap steps 1–3 are done. Step 3 (network) was checked by the user in Multiplayer Play
Mode at 60 Hz with 200 ms simulated latency: own unit responds instantly, others move
smoothly. Next is step 4 (View).

## Last session (2026-11-08)

- Steps 1–3: skeleton, Core simulation, FishNet 4.7.3 with prediction and
  reconciliation in Core, other units drawn by adaptive interpolation, tick 60 Hz.
- Tried and rejected for drawing others: fixed 100 ms interpolation (too late) and
  extrapolation (teleports at 200 ms). See docs/DECISIONS.md.
- Agent memory system set up: this file, .claude/rules/, the session-start hook,
  the /handoff skill, `DocsFreshnessTests`.

## Not committed

Nothing at the end of the session.

## Open threads, in order

1. Next roadmap step: 4, View (Dota models via Source2Viewer → glTF, animations).
2. Before playing over the internet: snapshots on the unreliable channel, inputs sent with
   the last 3–4 frames; a 1–2 frame input buffer on the server if corrections show up.
3. If dashes aimed at moving targets miss: capped server-side lag compensation (~100 ms).
