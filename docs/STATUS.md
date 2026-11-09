# Status

Snapshot of the project; history is in git. Last update: 2026-11-09.

## Where we are

Step 6: Ikki Q/W/E/F work; every player spawns as Ikki. The user checked E, F and the
HUD in game. F has no effects: the user makes F's particles in Unity. The netcode was
reworked this session (below); all EditMode tests pass, the user has not played it yet.

## Last session (2026-11-09)

- Other units are drawn wholly from `RemoteInterpolation.World` (events, clips, facing,
  projectiles), not the predicted mirror: W's end slash spawned mid-dash for a watcher.
- Server input queue drains a standing backlog (`ServerInputQueue.DrainWindow`).
- Lag compensation: `InputFrame.ViewTick`, `Unit.ViewLag`, `Simulation.SeenPosition` in Q/W
  strikes, E2 and dash hits, cap `Simulation.MaxRewindTicks` (0.2 s); history in snapshots.
- Unreliable channel: `InputPacket` resends unacked frames, `SnapshotChunks` /
  `SnapshotAssembler` keep each packet under the MTU. Snapshots at 30 Hz over the 60 Hz sim
  (a 30 Hz simulation was weighed and rejected).

## Not committed

Nothing after the commit of this session, except the user's own files: Assets/_Recovery
(crash scenes), Assets/New VFX.vfx, Assets/Shaders (experiments). Keep them out of commits.

## Open threads, in order

1. User's two-player check (Latency Simulator 100–150 ms, 5–10 % loss): enemy W slash and E
   marker in place, hits on moving targets, getting hit "late" acceptable, no freezes.
2. User's F particles: plug the paths into Ikki F's `AbilityVisual` (Effect, BoostEffect, BlinkEffect).
3. Two-player check: HUD belongs to the local hero, W clash/recovery, E invisibility, F blink.
4. Ikki D (passive slow), R (book Q/W/E), T, combo. Ask about each ability's VFX.
   The first hitting projectile brings hits, defenses and clashes (use `Simulation.SeenPosition`).
5. Order buffering (clicks during a cast or lock are dropped); confirm base movement speed
   and turn rate against the source.
6. Sounds, hero-specific models, rounds (F once per round), masters and shop.
7. Importer: honour vtex NumMipLevels (star_flare_symmetric has none in Dota), when
   effects are ported again.
8. If the host's upload is short with 5–6 heroes: delta snapshots. Packet loss and clock
   drift between client and server are tested headless only.
9. Dash-dash clashes are not lag-compensated; revisit if they feel unfair.
