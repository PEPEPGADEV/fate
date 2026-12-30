using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        struct ProjectilePoseTrack
        {
            public long Tick;
            public System.Numerics.Vector2 PrevPos;
            public System.Numerics.Vector2 CurPos;
            public System.Numerics.Vector2 VelocityStep;
            public bool HasMoved;
            public bool PortalTeleported;
            public bool Seen;
        }

        readonly Dictionary<int, ProjectilePoseTrack> ownProjPoses = new Dictionary<int, ProjectilePoseTrack>(16);
        readonly Dictionary<int, ProjectilePoseTrack> remoteProjPoses = new Dictionary<int, ProjectilePoseTrack>(16);
        readonly List<int> staleProjPoseIds = new List<int>(8);

        void ClearProjectilePoseTracks()
        {
            ownProjPoses.Clear();
            remoteProjPoses.Clear();
        }

        void SyncProjectilePoseTracks(Simulation ownWorld, Simulation remoteWorld, int ownUnitId)
        {
            SyncProjectilePoseTracksForWorld(ownWorld, ownProjPoses, ownUnitId, own: true);
            SyncProjectilePoseTracksForWorld(remoteWorld, remoteProjPoses, ownUnitId, own: false);
        }

        void SyncProjectilePoseTracksForWorld(Simulation world, Dictionary<int, ProjectilePoseTrack> tracks, int ownUnitId, bool own)
        {
            if (world == null)
            {
                tracks.Clear();
                return;
            }
            staleProjPoseIds.Clear();
            foreach (var key in tracks.Keys) staleProjPoseIds.Add(key);
            for (int i = 0; i < staleProjPoseIds.Count; i++)
            {
                int id = staleProjPoseIds[i];
                var tr = tracks[id];
                tr.Seen = false;
                tracks[id] = tr;
            }

            var projectiles = world.Projectiles;
            for (int i = 0; i < projectiles.Count; i++)
            {
                var p = projectiles[i];
                var source = world.GetUnit(p.SourceId);
                if (IsLocalOwned(world, source, ownUnitId) != own) continue;

                float scale = (source?.TimeScaleFor(TimeChannel.Projectile) ?? world.GlobalTimeScale) * p.Clock.Scale;
                float tick = Simulation.TickDt * scale;

                if (tracks.TryGetValue(p.Id, out var tr))
                {
                    if (world.Tick > tr.Tick)
                    {
                        bool warped = !tr.PortalTeleported && p.PortalTeleported;
                        if (warped)
                        {
                            tr.PrevPos = p.Position;
                            tr.CurPos = p.Position;
                            tr.VelocityStep = default;
                        }
                        else
                        {
                            long dticks = world.Tick - tr.Tick;
                            var delta = p.Position - tr.CurPos;
                            tr.PrevPos = dticks == 1 ? tr.CurPos : p.Position - delta / dticks;
                            tr.CurPos = p.Position;
                            tr.VelocityStep = tr.CurPos - tr.PrevPos;
                        }
                        tr.HasMoved = true;
                        tr.PortalTeleported = p.PortalTeleported;
                        tr.Tick = world.Tick;
                    }
                    else if (world.Tick < tr.Tick)
                    {
                        bool warped = !tr.PortalTeleported && p.PortalTeleported;
                        tr.PrevPos = warped ? p.Position : p.Position - tr.VelocityStep;
                        tr.CurPos = p.Position;
                        tr.PortalTeleported = p.PortalTeleported;
                        tr.Tick = world.Tick;
                    }
                    else
                    {
                        // Same tick updated by snapshot reconciliation: keep previous tick anchor steady.
                        if (!tr.PortalTeleported && p.PortalTeleported)
                        {
                            tr.PrevPos = p.Position;
                            tr.VelocityStep = default;
                        }
                        tr.CurPos = p.Position;
                        tr.PortalTeleported = p.PortalTeleported;
                        if (tr.VelocityStep.LengthSquared() <= 1e-4f)
                            tr.VelocityStep = tr.CurPos - tr.PrevPos;
                    }
                    tr.Seen = true;
                    tracks[p.Id] = tr;
                }
                else
                {
                    bool freshSpawn = p.Traveled <= 0.01f;
                    var backStep = p.Direction * System.Math.Min(p.CurrentSpeed * tick, System.Math.Max(0f, p.Traveled));
                    tracks[p.Id] = new ProjectilePoseTrack
                    {
                        Tick = world.Tick,
                        PrevPos = p.Position - backStep,
                        CurPos = p.Position,
                        VelocityStep = backStep,
                        HasMoved = !freshSpawn,
                        PortalTeleported = p.PortalTeleported,
                        Seen = true,
                    };
                }
            }

            staleProjPoseIds.Clear();
            foreach (var kv in tracks)
                if (!kv.Value.Seen) staleProjPoseIds.Add(kv.Key);
            for (int i = 0; i < staleProjPoseIds.Count; i++)
                tracks.Remove(staleProjPoseIds[i]);
        }

        System.Numerics.Vector2 SampleTrackedProjectileSimPos(
            Projectile p,
            Simulation world,
            float t,
            bool own,
            out bool pushed,
            out System.Numerics.Vector2 actualStep)
        {
            var source = world.GetUnit(p.SourceId);
            float scale = (source?.TimeScaleFor(TimeChannel.Projectile) ?? world.GlobalTimeScale) * p.Clock.Scale;
            float tick = Simulation.TickDt * scale;
            var nominalStep = p.Direction * System.Math.Min(p.CurrentSpeed * tick, System.Math.Max(0f, p.Distance - p.Traveled));
            var tracks = own ? ownProjPoses : remoteProjPoses;
            bool hasTrack = tracks.TryGetValue(p.Id, out var tr);
            bool freshSpawn = p.Traveled <= 0.01f && (!hasTrack || !tr.HasMoved);
            if (freshSpawn)
            {
                actualStep = nominalStep;
                pushed = false;
            }
            else
            {
                actualStep = hasTrack ? tr.CurPos - tr.PrevPos : p.Position - p.From;
                pushed = System.Numerics.Vector2.DistanceSquared(actualStep, nominalStep) > 4f;
            }
            if (boundClient != null && !boundClient.UsesLocalTimeline
                && boundClient.Remote.TryGetProjectilePosition(p.Id, out var interpPos))
                return interpPos;
            float clampedT = Mathf.Clamp01(t);
            if (hasTrack)
                return System.Numerics.Vector2.Lerp(tr.PrevPos, tr.CurPos, clampedT);
            return pushed ? p.Position + actualStep * clampedT : p.Position + nominalStep * clampedT;
        }
    }
}
