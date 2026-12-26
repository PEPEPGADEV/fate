---
trigger: model_decision
description: Fbt.Net FishNet glue, server/client tick pipeline, MTU chunking, epoch guards, and spectator/reconnect rules. Apply when planning or editing Assets/Fbt/Net or netcode.
---
# Fbt.Net rules

- FishNet carries connections, the tick and broadcasts only. No game state in
  `NetworkBehaviour`s, no FishNet prediction attributes: all simulation and unified-timeline
  interpolation live in Core (`docs/DECISIONS.md`).
- FishNet is pinned to git tag 4.7.3 in `Packages/manifest.json`. Tag 4.7.4 does not
  compile from git. Before bumping, check that the new tag compiles.
- Tick & input cadence in `GameNet`:
  - `GameNet.BeforeNetworkTick` fires in `TimeManager.OnUpdate` before `TimeManager.OnTick` so `PlayerInput` samples combat input before the current frame's 60 Hz tick.
  - On host: enqueue local input via `ClientPrediction.CreateLocalHostFrame`, run `ServerInputQueue.ApplyTick` per player, `Simulation.Step`, sync host directly via `ClientPrediction.SyncLocalHost` (zero loopback or interpolation buffer), and send 30 Hz `SnapshotBroadcast` (`SnapshotChunks.TicksPerSnapshot`) to authenticated remote connections only.
  - On remote clients: fresh discrete orders flush immediately after `GameNet.BeforeNetworkTick` (deduped against same-frame ticks), while 60 Hz client ticks stream continuous moves/aims, unacked UDP resends, and 4 Hz idle RTT heartbeats.
  - `GameNet` enables FishNet variable network timing, flushes Tugboat socket wakeups only on dirty frames (plus LateUpdate outgoing flush for late-frame UI/HUD broadcasts), and keeps LiteNetLib's default 15 ms sleep so internal disconnect timers stay accurate.
- Broadcast fields are primitives and byte arrays; `GameNet` converts game types. Every
  value from a client is validated by `Simulation.Apply`.
- The tick rate comes from `Simulation.TickRate` and is set on `TimeManager` in
  `GameNet`. Never set it in the inspector.
- Local training control transfers use `ClientPrediction.ResetControl` together with
  `ServerInputQueue.DiscardThrough`; clear old orders on both sides without restarting input sequences.
- Subscribe to `NetworkManager` events in Start, not OnEnable: `NetworkManager` creates its
  sub-managers in its own Awake.
- Game traffic is on the unreliable channel: inputs as `InputPacket` (resent until acked),
  snapshots as LZ4-compressed `SnapshotChunks` (`SnapshotCompressor`, capped at 1100 B chunk MTU to
  avoid Radmin/PPPoE VPN fragmentation). Every unreliable message must fit the transport's MTU, or
  FishNet silently sends it reliably: size chunks from `TransportManager.GetLowestMTU`.
  New per-tick data goes inside these packets, not into new reliable broadcasts.
- Carry `LobbyStateBroadcast.MatchEpoch` / `MatchActionBroadcast.MatchEpoch` / `SnapshotBroadcast.MatchEpoch`
  and a monotonic `SnapshotBroadcast.Sequence` into `SnapshotAssembler.Add` so `GameNet.RequestReturnToDraft` /
  `Simulation.Rematch` and same-tick mutations never splice chunks or yank clients across epochs.
- Skip `ClientPrediction.Tick` and `InputBroadcast` for spectators (`ClientPrediction.OwnUnitId < 0`), and
  never auto-pause a live match on spectator disconnect.
- Reject `InputBroadcast` when `Simulation.Paused` or `InputBroadcast.MatchEpoch` mismatches (`GameNet.TryEnqueueEpochInputs`)
  so paused/stale packets never enqueue into `ServerInputQueue`.
- Reject stale-epoch `SnapshotBroadcast` while in PreMatch lobby (`GameNet.ApplySnapshotPacket` with
  epoch-advance check) so late UDP chunks from an ended match cannot pull clients out of lobby.
