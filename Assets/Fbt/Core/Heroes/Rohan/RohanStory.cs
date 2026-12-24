using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum RohanStoryStrokeKind : byte
    {
        Wall = 0,
        Eraser = 1,
    }

    public struct RohanStorySegment
    {
        public Vector2 A;
        public Vector2 B;
        public float Remaining;
        public float MaxDuration;
        public RohanStoryStrokeKind Kind;
        public ushort StrokeId;
    }

    /// <summary>
    /// Kishibe Rohan Yellow talent «Написать историю» (<see cref="RohanTalents.WriteStory"/>):
    /// freehand world-space drawing mode activated via dedicated keybind.
    /// LMB draws impassable 6 s calligraphic ink walls (consuming slowly regenerating ink);
    /// RMB draws thick 6 s eraser corridors (and erases Rohan's own ink walls) letting Rohan pass freely
    /// through map walls, highgrounds, and ink walls.
    /// </summary>
    public sealed class RohanStoryAbility : Ability, IDynamicTerrainAbility, ISpatialBarrierAbility, IInkDrawingAbility,
        IRewindableResourceAbility, IUniqueResourceRefillAbility
    {
        public const string Name = "rohan_story";

        public const int OpLift = 0;
        public const int OpWallStart = 1;
        public const int OpWallMove = 2;
        public const int OpEraseStart = 3;
        public const int OpEraseMove = 4;

        public const int CueWallStart = 1;
        public const int CueWallStep = 2;
        public const int CueEraseStart = 3;
        public const int CueEraseStep = 4;
        public const int CueInkEmpty = 5;
        public const int CueWallBlock = 6;
        public const int CueWallBreak = 7;
        public const int CueObstacleEject = 8;

        public const int MaxSegments = 96;
        const float MinStepDist = 18f;
        const float MaxSubSegmentLen = 72f;
        const float InitialDabHalfLen = 10f;

        const float BoundsEpsilon = 1e-2f;
        readonly List<RohanStorySegment> segments = new List<RohanStorySegment>(64);
        bool segmentCacheDirty = true;
        int wallSegmentCount;
        int eraserSegmentCount;
        float wallMinX, wallMaxX, wallMinY, wallMaxY;
        float eraserMinX, eraserMaxX, eraserMinY, eraserMaxY;

        public float Ink { get; private set; } = RohanTalents.StoryMaxInk;
        float regenPauseRemaining;
        float insideObstacleTime;
        byte activeStrokeMode; // 0 = none, 1 = wall, 2 = eraser
        ushort activeStrokeId;
        ushort nextStrokeId = 1;
        bool hasLastPoint;
        Vector2 lastPoint;

        public IReadOnlyList<RohanStorySegment> Segments => segments;
        public bool IsActivelyDrawing => activeStrokeMode != 0;
        public float InsideObstacleElapsed => insideObstacleTime;
        public float InsideObstacleRemaining =>
            insideObstacleTime > 1e-4f ? MathF.Max(0f, RohanTalents.StoryMaxInsideObstacleDuration - insideObstacleTime) : 0f;
        public bool IsPointInEraser(Vector2 point)
        {
            EnsureSegmentCache();
            if (eraserSegmentCount == 0) return false;
            float r = RohanTalents.StoryEraserHalfWidth;
            float pad = r + BoundsEpsilon;
            if (point.X < eraserMinX - pad || point.X > eraserMaxX + pad
                || point.Y < eraserMinY - pad || point.Y > eraserMaxY + pad)
                return false;
            float rSq = r * r;
            for (int i = 0; i < segments.Count; i++)
                if (segments[i].Kind == RohanStoryStrokeKind.Eraser && segments[i].Remaining > 1e-4f
                    && DistSqPointToSegment(point, segments[i].A, segments[i].B, out _) <= rSq)
                    return true;
            return false;
        }
        public override bool IsPassive => true;
        public override DamageKind DamageKind => DamageKind.None;

        public float DrawCanvasRadius => RohanTalents.StoryCanvasRadius;
        public float EraserHalfWidth => RohanTalents.StoryEraserHalfWidth;
        public float WallHalfWidth => RohanTalents.StoryWallHalfWidth;
        public float CurrentInk => Ink;
        public float MaxInk => RohanTalents.StoryMaxInk;

        public static RohanStoryAbility Of(Unit u) => u?.FindAbility<RohanStoryAbility>();

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }

        public bool CanDrawStory(Simulation sim, Unit owner) =>
            owner != null
            && owner.IsAlive
            && RohanTalents.HasWriteStory(owner)
            && !owner.IsHiddenFromMap
            && Simulation.CanUnitAct(owner)
            && !owner.IsSilenced
            && !(sim != null && sim.Rounds.Enabled && sim.Rounds.InBuyPhase);

        public override bool TryGetResourceBar(Unit caster, out ResourceBarState state)
        {
            if (caster != null && RohanTalents.HasWriteStory(caster))
            {
                state = new ResourceBarState(ResourceBarStyle.Ink, Ink, 0f, RohanTalents.StoryMaxInk, stepTick: 25f);
                return true;
            }
            state = default;
            return false;
        }

        internal void OnTalentUnlocked()
        {
            Ink = RohanTalents.StoryMaxInk;
            regenPauseRemaining = 0f;
            LiftPen();
        }

        internal void OnTalentRemoved(Simulation sim, Unit owner)
        {
            bool hadErasers = HasAnyKind(RohanStoryStrokeKind.Eraser);
            segments.Clear();
            segmentCacheDirty = true;
            LiftPen();
            Ink = RohanTalents.StoryMaxInk;
            regenPauseRemaining = 0f;
            insideObstacleTime = 0f;
            if (hadErasers && sim != null && owner != null && owner.IsAlive && !owner.HasFreePathing
                && sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.IsWalkablePoint(owner.Position.X, owner.Position.Y))
                sim.SettleAfterFreePathing(owner);
        }

        void LiftPen()
        {
            activeStrokeMode = 0;
            activeStrokeId = 0;
            hasLastPoint = false;
        }

        void EnsureSegmentCache()
        {
            if (!segmentCacheDirty) return;
            segmentCacheDirty = false;
            wallSegmentCount = 0;
            eraserSegmentCount = 0;
            float wMinX = float.PositiveInfinity, wMaxX = float.NegativeInfinity;
            float wMinY = float.PositiveInfinity, wMaxY = float.NegativeInfinity;
            float eMinX = float.PositiveInfinity, eMaxX = float.NegativeInfinity;
            float eMinY = float.PositiveInfinity, eMaxY = float.NegativeInfinity;

            for (int i = 0; i < segments.Count; i++)
            {
                var seg = segments[i];
                if (seg.Remaining <= 1e-4f) continue;
                float sMinX = MathF.Min(seg.A.X, seg.B.X);
                float sMaxX = MathF.Max(seg.A.X, seg.B.X);
                float sMinY = MathF.Min(seg.A.Y, seg.B.Y);
                float sMaxY = MathF.Max(seg.A.Y, seg.B.Y);
                if (seg.Kind == RohanStoryStrokeKind.Wall)
                {
                    wallSegmentCount++;
                    if (sMinX < wMinX) wMinX = sMinX;
                    if (sMaxX > wMaxX) wMaxX = sMaxX;
                    if (sMinY < wMinY) wMinY = sMinY;
                    if (sMaxY > wMaxY) wMaxY = sMaxY;
                }
                else
                {
                    eraserSegmentCount++;
                    if (sMinX < eMinX) eMinX = sMinX;
                    if (sMaxX > eMaxX) eMaxX = sMaxX;
                    if (sMinY < eMinY) eMinY = sMinY;
                    if (sMaxY > eMaxY) eMaxY = sMaxY;
                }
            }

            wallMinX = wMinX; wallMaxX = wMaxX; wallMinY = wMinY; wallMaxY = wMaxY;
            eraserMinX = eMinX; eraserMaxX = eMaxX; eraserMinY = eMinY; eraserMaxY = eMaxY;
        }

        bool HasAnyKind(RohanStoryStrokeKind kind)
        {
            EnsureSegmentCache();
            return kind == RohanStoryStrokeKind.Wall ? wallSegmentCount > 0 : eraserSegmentCount > 0;
        }

        public bool HandleDrawStroke(Simulation sim, Unit owner, Vector2 point, int op)
        {
            if (sim == null || owner == null || !RohanTalents.HasWriteStory(owner)) return false;
            if (op == OpLift)
            {
                LiftPen();
                return true;
            }
            if (!CanDrawStory(sim, owner) || !Simulation.IsFinite(point))
            {
                LiftPen();
                return false;
            }

            bool isWall = op == OpWallStart || op == OpWallMove;
            bool isErase = op == OpEraseStart || op == OpEraseMove;
            if (!isWall && !isErase) return false;
            bool isStart = op == OpWallStart || op == OpEraseStart;
            byte wantedMode = isWall ? (byte)1 : (byte)2;

            // Clamp drawing point inside Rohan's canvas radius & playable arena bounds.
            Vector2 clamped = ClampToCanvas(sim, owner, point);
            if (sim.Nav != null && sim.Nav.IsLoaded)
            {
                byte zone = ResolveZone(sim, owner.Position);
                if (sim.Nav.IsExterior(clamped.X, clamped.Y, zone))
                {
                    if (!isStart && hasLastPoint) return true;
                    return false;
                }
            }

            // Face toward the brush tip when not busy moving/casting.
            if (owner.Dash == null && owner.Casting == null
                && Simulation.TryDirection(owner.Position, clamped, out var faceDir, out _))
                Simulation.Face(owner, faceDir, instant: false);

            var kind = isWall ? RohanStoryStrokeKind.Wall : RohanStoryStrokeKind.Eraser;
            float duration = isWall ? RohanTalents.StoryWallDuration : RohanTalents.StoryEraserDuration;
            float startCost = isWall ? RohanTalents.StoryWallStartInk : RohanTalents.StoryEraserStartInk;
            float inkPerUnit = (isWall ? RohanTalents.StoryWallInkPer100 : RohanTalents.StoryEraserInkPer100) * 0.01f;

            if (isStart || activeStrokeMode != wantedMode || !hasLastPoint)
            {
                if (!sim.Wtf && Ink < startCost)
                {
                    LiftPen();
                    EmitCue(sim, owner, clamped, CueInkEmpty);
                    return false;
                }
                if (!sim.Wtf) Ink = MathF.Max(0f, Ink - startCost);
                regenPauseRemaining = RohanTalents.StoryInkRegenDelay;
                activeStrokeMode = wantedMode;
                activeStrokeId = AllocateStrokeId();
                lastPoint = clamped;
                hasLastPoint = true;

                var fwd = Simulation.SafeForward(owner);
                var perp = new Vector2(-fwd.Y, fwd.X);
                var dabA = clamped - perp * InitialDabHalfLen;
                var dabB = clamped + perp * InitialDabHalfLen;
                AddSegment(sim, owner, dabA, dabB, duration, kind, activeStrokeId);
                EmitCue(sim, owner, clamped, isWall ? CueWallStart : CueEraseStart);
                return true;
            }

            var delta = clamped - lastPoint;
            float dist = delta.Length();
            if (dist < MinStepDist) return true;

            float cost = dist * inkPerUnit;
            Vector2 targetEnd = clamped;
            bool outOfInk = false;
            if (!sim.Wtf && cost > Ink)
            {
                float affordable = inkPerUnit > 1e-6f ? Ink / inkPerUnit : 0f;
                if (affordable < MinStepDist * 0.75f)
                {
                    LiftPen();
                    EmitCue(sim, owner, lastPoint, CueInkEmpty);
                    return false;
                }
                targetEnd = lastPoint + (delta / dist) * affordable;
                dist = affordable;
                Ink = 0f;
                outOfInk = true;
            }
            else if (!sim.Wtf)
            {
                Ink = MathF.Max(0f, Ink - cost);
            }

            regenPauseRemaining = RohanTalents.StoryInkRegenDelay;

            int subs = Math.Max(1, (int)MathF.Ceiling(dist / MaxSubSegmentLen));
            Vector2 cur = lastPoint;
            for (int s = 1; s <= subs; s++)
            {
                Vector2 next = s == subs ? targetEnd : Vector2.Lerp(lastPoint, targetEnd, s / (float)subs);
                AddSegment(sim, owner, cur, next, duration, kind, activeStrokeId);
                cur = next;
            }
            lastPoint = targetEnd;
            EmitCue(sim, owner, targetEnd, isWall ? CueWallStep : CueEraseStep);

            if (outOfInk)
                LiftPen();
            return true;
        }

        void AddSegment(Simulation sim, Unit owner, Vector2 a, Vector2 b, float duration, RohanStoryStrokeKind kind, ushort strokeId)
        {
            if (kind == RohanStoryStrokeKind.Eraser)
                EraseOverlappingWalls(a, b);

            while (segments.Count >= MaxSegments)
                segments.RemoveAt(0);

            segments.Add(new RohanStorySegment
            {
                A = a,
                B = b,
                Remaining = duration,
                MaxDuration = duration,
                Kind = kind,
                StrokeId = strokeId,
            });
            segmentCacheDirty = true;

            if (kind == RohanStoryStrokeKind.Wall)
                NudgeUnitsOutOfWall(sim, owner, a, b);
        }

        void EraseOverlappingWalls(Vector2 eraseA, Vector2 eraseB)
        {
            EnsureSegmentCache();
            if (wallSegmentCount == 0) return;
            float clearR = RohanTalents.StoryEraserHalfWidth + RohanTalents.StoryWallHalfWidth * 0.85f;
            float clearRSq = clearR * clearR;
            for (int i = segments.Count - 1; i >= 0; i--)
            {
                var seg = segments[i];
                if (seg.Kind != RohanStoryStrokeKind.Wall) continue;
                var mid = (seg.A + seg.B) * 0.5f;
                if (DistSqPointToSegment(mid, eraseA, eraseB, out _) <= clearRSq
                    || DistSqPointToSegment(seg.A, eraseA, eraseB, out _) <= clearRSq
                    || DistSqPointToSegment(seg.B, eraseA, eraseB, out _) <= clearRSq)
                {
                    segments.RemoveAt(i);
                    segmentCacheDirty = true;
                }
            }
        }

        static void NudgeUnitsOutOfWall(Simulation sim, Unit owner, Vector2 a, Vector2 b)
        {
            if (sim == null) return;
            float pushR = RohanTalents.StoryWallHalfWidth + Simulation.HullRadius * 0.72f + 2f;
            float pushRSq = pushR * pushR;
            var ab = b - a;
            Vector2 fallbackNormal = ab.LengthSquared() > 1e-4f
                ? Vector2.Normalize(new Vector2(-ab.Y, ab.X))
                : Vector2.UnitY;

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!u.IsAlive || u.IsHiddenFromMap || !u.IsTargetable
                    || u.Kind == UnitKind.Ward || u.Kind == UnitKind.Decoy || u.Kind == UnitKind.Summon) continue;
                if (owner != null && sim.AreAllies(owner, u)) continue;
                if (u.HasFreePathing || u.IsProtected || u.IsComboProtected || u.IsComboAnchored || u.IsAnchored
                    || u.Dash != null || u.Knockback != null || RohanThrowCarryModifier.Of(u) != null) continue;

                float dSq = DistSqPointToSegment(u.Position, a, b, out var closest);
                if (dSq >= pushRSq) continue;

                Vector2 away = dSq > 1e-4f ? (u.Position - closest) / MathF.Sqrt(dSq) : fallbackNormal;
                Vector2 cand = closest + away * pushR;
                if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.IsWalkablePoint(cand.X, cand.Y))
                {
                    Vector2 opp = closest - away * pushR;
                    if (sim.Nav.IsWalkablePoint(opp.X, opp.Y)) cand = opp;
                    else continue;
                }
                u.Position = cand;
            }
        }

        static Vector2 ClampToCanvas(Simulation sim, Unit owner, Vector2 point)
        {
            var delta = point - owner.Position;
            float r = RohanTalents.StoryCanvasRadius;
            float dSq = delta.LengthSquared();
            if (dSq > r * r)
                return owner.Position + delta / MathF.Sqrt(dSq) * r;
            return point;
        }

        static byte ResolveZone(Simulation sim, Vector2 pos)
        {
            byte zone = sim.Nav.ZoneId(pos.X, pos.Y);
            if (zone != MapNavGrid.ZoneOutside) return zone;
            var free = sim.Nav.NearestFree(pos, MapNavGrid.ZoneOutside);
            byte freeZone = sim.Nav.ZoneId(free.X, free.Y);
            return freeZone != MapNavGrid.ZoneOutside ? freeZone : MapNavGrid.ZoneArena;
        }

        ushort AllocateStrokeId()
        {
            ushort id = nextStrokeId;
            nextStrokeId = nextStrokeId == ushort.MaxValue ? (ushort)1 : (ushort)(nextStrokeId + 1);
            return id;
        }

        void EmitCue(Simulation sim, Unit owner, Vector2 pos, int cueKind) =>
            base.EmitCue(sim, owner, cueKind, position: pos);

        void RemoveEraserStrokesAt(Vector2 point)
        {
            EnsureSegmentCache();
            if (eraserSegmentCount == 0) return;
            float r = RohanTalents.StoryEraserHalfWidth + 10f;
            float pad = r + BoundsEpsilon;
            if (point.X < eraserMinX - pad || point.X > eraserMaxX + pad
                || point.Y < eraserMinY - pad || point.Y > eraserMaxY + pad)
                return;
            float rSq = r * r;
            Span<ushort> hitStrokes = stackalloc ushort[MaxSegments];
            int hitCount = 0;

            for (int i = 0; i < segments.Count; i++)
            {
                var seg = segments[i];
                if (seg.Kind != RohanStoryStrokeKind.Eraser || seg.Remaining <= 1e-4f) continue;
                if (DistSqPointToSegment(point, seg.A, seg.B, out _) > rSq) continue;

                ushort sid = seg.StrokeId;
                bool seen = false;
                for (int k = 0; k < hitCount; k++)
                    if (hitStrokes[k] == sid) { seen = true; break; }
                if (!seen && hitCount < hitStrokes.Length)
                    hitStrokes[hitCount++] = sid;
            }

            if (hitCount == 0) return;

            for (int i = segments.Count - 1; i >= 0; i--)
            {
                var seg = segments[i];
                if (seg.Kind != RohanStoryStrokeKind.Eraser) continue;
                ushort sid = seg.StrokeId;
                for (int k = 0; k < hitCount; k++)
                {
                    if (hitStrokes[k] == sid)
                    {
                        segments.RemoveAt(i);
                        segmentCacheDirty = true;
                        break;
                    }
                }
            }
        }

        internal override void StepAlways(Simulation sim, Unit owner)
        {
            if (sim == null || owner == null) return;
            float worldDt = Simulation.TickDt * sim.GlobalTimeScale;

            bool eraserExpired = false;
            for (int i = segments.Count - 1; i >= 0; i--)
            {
                var seg = segments[i];
                seg.Remaining -= worldDt;
                if (seg.Remaining <= 1e-4f)
                {
                    if (seg.Kind == RohanStoryStrokeKind.Eraser) eraserExpired = true;
                    segments.RemoveAt(i);
                    segmentCacheDirty = true;
                }
                else
                {
                    segments[i] = seg;
                }
            }

            bool onEraser = owner.IsAlive && IsPointInTerrainBypassInternal(owner, owner, owner.Position);
            bool inUnwalkable = owner.IsAlive && !owner.IsHiddenFromMap && !owner.HasFreePathing
                && sim.Nav != null && sim.Nav.IsLoaded
                && !sim.Nav.IsWalkablePoint(owner.Position.X, owner.Position.Y);

            if (!inUnwalkable)
            {
                insideObstacleTime = 0f;
            }
            else if (owner.Dash == null && owner.Knockback == null)
            {
                if (eraserExpired && !onEraser)
                {
                    sim.SettleAfterFreePathing(owner);
                    insideObstacleTime = 0f;
                    onEraser = IsPointInTerrainBypassInternal(owner, owner, owner.Position);
                }
                else
                {
                    insideObstacleTime += worldDt;
                    if (insideObstacleTime >= RohanTalents.StoryMaxInsideObstacleDuration - 1e-4f)
                    {
                        Vector2 prevPos = owner.Position;
                        RemoveEraserStrokesAt(prevPos);
                        if (activeStrokeMode == 2) LiftPen();
                        sim.SettleAfterFreePathing(owner);
                        owner.MoveTarget = null;
                        owner.moveWaypoints.Clear();
                        insideObstacleTime = 0f;
                        onEraser = IsPointInTerrainBypassInternal(owner, owner, owner.Position);
                        EmitCue(sim, owner, owner.Position, CueObstacleEject);
                    }
                }
            }
            else
            {
                insideObstacleTime = MathF.Min(RohanTalents.StoryMaxInsideObstacleDuration, insideObstacleTime + worldDt);
            }

            if (!RohanTalents.HasWriteStory(owner)) return;

            if (sim.Wtf)
            {
                Ink = RohanTalents.StoryMaxInk;
                regenPauseRemaining = 0f;
                return;
            }

            if (regenPauseRemaining > 0f)
            {
                regenPauseRemaining = MathF.Max(0f, regenPauseRemaining - worldDt);
                return;
            }

            if (onEraser)
                return;

            if (Ink < RohanTalents.StoryMaxInk)
                Ink = MathF.Min(RohanTalents.StoryMaxInk, Ink + RohanTalents.StoryInkRegenPerSec * owner.ResourceGainMultiplier * worldDt);
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) => LiftPen();
        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            LiftPen();
            insideObstacleTime = 0f;
        }
        internal override void CancelActive(Simulation sim, Unit caster) => LiftPen();

        internal override void ClearInSnowSlot(Simulation sim, Unit caster, int slot)
        {
            for (int i = segments.Count - 1; i >= 0; i--)
            {
                var s = segments[i];
                if (MapNavGrid.SnowArenaSlotOf(s.A.X, s.A.Y) == slot
                    || MapNavGrid.SnowArenaSlotOf(s.B.X, s.B.Y) == slot)
                {
                    segments.RemoveAt(i);
                    segmentCacheDirty = true;
                }
            }
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            base.OnRoundReset(sim, caster);
            segments.Clear();
            segmentCacheDirty = true;
            LiftPen();
            Ink = RohanTalents.StoryMaxInk;
            regenPauseRemaining = 0f;
            insideObstacleTime = 0f;
        }

        // ---- IDynamicTerrainAbility ----

        bool IDynamicTerrainAbility.HasDynamicObstacles
        {
            get
            {
                EnsureSegmentCache();
                return wallSegmentCount > 0;
            }
        }

        bool IDynamicTerrainAbility.HasTerrainBypassFor(Unit owner, Unit mover) =>
            owner != null && mover == owner && HasAnyKind(RohanStoryStrokeKind.Eraser);

        bool IDynamicTerrainAbility.IsPointInTerrainBypass(Unit owner, Unit mover, Vector2 point) =>
            IsPointInTerrainBypassInternal(owner, mover, point);

        bool IsPointInTerrainBypassInternal(Unit owner, Unit mover, Vector2 point)
        {
            if (owner == null || mover != owner) return false;
            EnsureSegmentCache();
            if (eraserSegmentCount == 0) return false;
            float r = RohanTalents.StoryEraserHalfWidth + 10f;
            float pad = r + BoundsEpsilon;
            if (point.X < eraserMinX - pad || point.X > eraserMaxX + pad
                || point.Y < eraserMinY - pad || point.Y > eraserMaxY + pad)
                return false;
            float rSq = r * r;
            for (int i = 0; i < segments.Count; i++)
            {
                var seg = segments[i];
                if (seg.Kind != RohanStoryStrokeKind.Eraser || seg.Remaining <= 1e-4f) continue;
                if (DistSqPointToSegment(point, seg.A, seg.B, out _) <= rSq)
                    return true;
            }
            return false;
        }

        bool IDynamicTerrainAbility.TrySlideAlongTerrainBypass(Unit owner, Unit mover, Vector2 from, Vector2 goal, float budget, out Vector2 next)
        {
            next = from;
            if (owner == null || mover != owner || budget <= 1e-4f) return false;
            EnsureSegmentCache();
            if (eraserSegmentCount == 0) return false;
            float passR = RohanTalents.StoryEraserHalfWidth + 10f;
            float pad = passR + BoundsEpsilon;
            if (from.X < eraserMinX - pad || from.X > eraserMaxX + pad
                || from.Y < eraserMinY - pad || from.Y > eraserMaxY + pad)
                return false;
            var toGoal = goal - from;
            float goalDistSq = toGoal.LengthSquared();
            if (goalDistSq <= 1e-4f) return false;
            var goalDir = toGoal / MathF.Sqrt(goalDistSq);

            float passRSq = passR * passR;
            Vector2 bestCand = from;
            float bestScore = float.NegativeInfinity;

            for (int i = 0; i < segments.Count; i++)
            {
                var seg = segments[i];
                if (seg.Kind != RohanStoryStrokeKind.Eraser || seg.Remaining <= 1e-4f) continue;
                if (DistSqPointToSegment(from, seg.A, seg.B, out var closest) > passRSq) continue;

                var ab = seg.B - seg.A;
                float abLenSq = ab.LengthSquared();
                if (abLenSq <= 1e-6f) continue;
                var segDir = ab / MathF.Sqrt(abLenSq);
                float dot = Vector2.Dot(goalDir, segDir);
                var slideDir = dot >= 0f ? segDir : -segDir;

                // Blend gently toward segment centerline so the unit never drifts out the side of a curved corridor.
                var toCenter = closest - from;
                float centerDist = toCenter.Length();
                var moveDir = slideDir;
                if (centerDist > passR * 0.45f)
                    moveDir = Vector2.Normalize(slideDir + (toCenter / centerDist) * 0.55f);

                var cand = from + moveDir * budget;
                if (!IsPointInTerrainBypassInternal(owner, mover, cand)) continue;
                float progress = Vector2.Dot(cand - from, goalDir);
                if (progress > bestScore)
                {
                    bestScore = progress;
                    bestCand = cand;
                }
            }

            if (bestScore <= 1e-3f) return false;
            next = bestCand;
            return true;
        }

        bool IDynamicTerrainAbility.TryBuildTerrainBypassPath(Simulation sim, Unit owner, Unit mover,
            Vector2 from, Vector2 goal, List<Vector2> outWaypoints)
        {
            if (sim == null || owner == null || mover != owner || sim.Nav == null || !sim.Nav.IsLoaded)
                return false;
            if (!HasAnyKind(RohanStoryStrokeKind.Eraser)) return false;

            float directDist = Vector2.Distance(from, goal);
            if (directDist <= 8f) return false;

            // Find the best eraser stroke whose entry is near/reachable from 'from' and exit brings us closer to 'goal'.
            ushort bestStroke = 0;
            bool bestReverse = false;
            float bestTotalDist = float.PositiveInfinity;
            int bestEntryIdx = -1, bestExitIdx = -1;
            Vector2 bestEntryPt = default, bestExitPt = default;

            // Scan distinct eraser strokes
            for (int i = 0; i < segments.Count; i++)
            {
                if (segments[i].Kind != RohanStoryStrokeKind.Eraser || segments[i].Remaining <= 1e-4f) continue;
                ushort sid = segments[i].StrokeId;
                bool seenBefore = false;
                for (int p = 0; p < i; p++)
                    if (segments[p].Kind == RohanStoryStrokeKind.Eraser && segments[p].StrokeId == sid && segments[p].Remaining > 1e-4f)
                    { seenBefore = true; break; }
                if (seenBefore) continue;

                // Find closest point on this stroke to 'from' (entry) and closest point on this stroke to 'goal' (exit).
                int entryIdx = -1, exitIdx = -1;
                float entryDistSq = float.PositiveInfinity, exitDistSq = float.PositiveInfinity;
                Vector2 entryPt = default, exitPt = default;

                for (int j = i; j < segments.Count; j++)
                {
                    var s = segments[j];
                    if (s.Kind != RohanStoryStrokeKind.Eraser || s.StrokeId != sid || s.Remaining <= 1e-4f) continue;
                    float df = DistSqPointToSegment(from, s.A, s.B, out var cf);
                    if (df < entryDistSq) { entryDistSq = df; entryPt = cf; entryIdx = j; }
                    float dg = DistSqPointToSegment(goal, s.A, s.B, out var cg);
                    if (dg < exitDistSq) { exitDistSq = dg; exitPt = cg; exitIdx = j; }
                }

                if (entryIdx < 0 || exitIdx < 0) continue;
                // Only use this stroke if the entry is reasonably near and walking via it stays within sensible detour.
                float dEntry = MathF.Sqrt(entryDistSq);
                float dExit = MathF.Sqrt(exitDistSq);
                if (dEntry > 520f) continue;
                float approxTotal = dEntry + Vector2.Distance(entryPt, exitPt) + dExit;
                if (approxTotal > directDist * 1.65f + 220f) continue;

                // Ensure we can actually walk from 'from' to entryPt (either already in bypass or clear walk segment).
                bool entryOk = dEntry <= RohanTalents.StoryEraserHalfWidth + 24f
                    || sim.Nav.TraceSegment(from, entryPt, out _);
                if (!entryOk) continue;

                if (approxTotal < bestTotalDist)
                {
                    bestTotalDist = approxTotal;
                    bestStroke = sid;
                    bestEntryIdx = entryIdx;
                    bestExitIdx = exitIdx;
                    bestEntryPt = entryPt;
                    bestExitPt = exitPt;
                    bestReverse = exitIdx < entryIdx;
                }
            }

            if (bestStroke == 0) return false;

            outWaypoints.Clear();
            if (Vector2.DistanceSquared(from, bestEntryPt) > 16f * 16f)
                outWaypoints.Add(bestEntryPt);

            if (!bestReverse)
            {
                for (int j = bestEntryIdx; j <= bestExitIdx; j++)
                {
                    var s = segments[j];
                    if (s.Kind != RohanStoryStrokeKind.Eraser || s.StrokeId != bestStroke || s.Remaining <= 1e-4f) continue;
                    if (j < bestExitIdx) outWaypoints.Add(s.B);
                }
            }
            else
            {
                for (int j = bestEntryIdx; j >= bestExitIdx; j--)
                {
                    var s = segments[j];
                    if (s.Kind != RohanStoryStrokeKind.Eraser || s.StrokeId != bestStroke || s.Remaining <= 1e-4f) continue;
                    if (j > bestExitIdx) outWaypoints.Add(s.A);
                }
            }

            if (outWaypoints.Count == 0 || Vector2.DistanceSquared(outWaypoints[outWaypoints.Count - 1], bestExitPt) > 12f * 12f)
                outWaypoints.Add(bestExitPt);
            if (Vector2.DistanceSquared(bestExitPt, goal) > 12f * 12f)
                outWaypoints.Add(goal);

            return outWaypoints.Count > 0;
        }

        static int EffectiveDashLevelAgainstWall(Unit dasher, Unit wallOwner, DashState dash)
        {
            if (dash == null) return 0;
            if (dash.Params.Level <= 0 && !dash.Params.ClashesAtZeroLevel) return 0;
            return Simulation.BoostLevelAgainst(dasher, wallOwner, dash.Params.Level, dash.Params.LevelClampDelta,
                minLevel: dash.Params.ClashesAtZeroLevel ? 0 : 1);
        }

        void BreachWallAt(Vector2 center, float breachRadius)
        {
            EnsureSegmentCache();
            if (wallSegmentCount == 0) return;
            float r = breachRadius + RohanTalents.StoryWallHalfWidth;
            float pad = r + BoundsEpsilon;
            if (center.X < wallMinX - pad || center.X > wallMaxX + pad
                || center.Y < wallMinY - pad || center.Y > wallMaxY + pad)
                return;
            float rSq = r * r;
            for (int i = segments.Count - 1; i >= 0; i--)
            {
                var seg = segments[i];
                if (seg.Kind != RohanStoryStrokeKind.Wall) continue;
                if (DistSqPointToSegment(center, seg.A, seg.B, out _) <= rSq)
                {
                    segments.RemoveAt(i);
                    segmentCacheDirty = true;
                }
            }
        }

        bool FindWallSegmentHit(Vector2 from, Vector2 to, float extraRadius, out Vector2 hitPos, out Vector2 hitNormal)
        {
            hitPos = to;
            hitNormal = Vector2.Zero;
            EnsureSegmentCache();
            if (wallSegmentCount == 0) return false;
            var d = to - from;
            float dLenSq = d.LengthSquared();
            if (dLenSq <= 1e-8f) return false;

            float radius = RohanTalents.StoryWallHalfWidth + MathF.Max(0f, extraRadius);
            float pad = radius + BoundsEpsilon;
            float qMinX = MathF.Min(from.X, to.X);
            float qMaxX = MathF.Max(from.X, to.X);
            float qMinY = MathF.Min(from.Y, to.Y);
            float qMaxY = MathF.Max(from.Y, to.Y);
            if (qMaxX < wallMinX - pad || qMinX > wallMaxX + pad
                || qMaxY < wallMinY - pad || qMinY > wallMaxY + pad)
                return false;

            float radiusSq = radius * radius;
            bool hit = false;
            float bestT = 2f;
            Vector2 bestNormal = Vector2.Zero;

            for (int i = 0; i < segments.Count; i++)
            {
                var seg = segments[i];
                if (seg.Kind != RohanStoryStrokeKind.Wall || seg.Remaining <= 1e-4f) continue;

                float minX = MathF.Min(seg.A.X, seg.B.X) - radius;
                float maxX = MathF.Max(seg.A.X, seg.B.X) + radius;
                float minY = MathF.Min(seg.A.Y, seg.B.Y) - radius;
                float maxY = MathF.Max(seg.A.Y, seg.B.Y) + radius;
                if (qMaxX < minX || qMinX > maxX || qMaxY < minY || qMinY > maxY)
                    continue;

                if (SweepCircleVsSegment(from, d, seg.A, seg.B, radius, radiusSq, out float t, out var n) && t < bestT)
                {
                    bestT = t;
                    bestNormal = n;
                    hit = true;
                }
            }

            if (!hit) return false;
            float clampedT = MathF.Max(0f, bestT - 0.002f);
            hitPos = from + d * clampedT;
            hitNormal = bestNormal;
            return true;
        }

        bool IDynamicTerrainAbility.TraceDynamicObstacle(Simulation sim, Unit owner, Unit mover,
            Vector2 from, Vector2 to, float moverRadius, out Vector2 safe, out Vector2 normal)
        {
            safe = to;
            normal = Vector2.Zero;
            // Allies and Rohan himself are never blocked by Rohan's ink walls.
            if (mover != null && owner != null && (sim != null ? sim.AreAllies(owner, mover) : owner.IsAlly(mover)))
                return false;
            // Enemy dashes exceeding wall shield LVL (or combo dashes) pass straight through in MoveDash and shatter the wall in ResolveSpatialBarrier.
            int wallLvl = EffectiveWallShieldLevel(owner);
            if (mover != null && mover.Dash != null)
            {
                var d = mover.Dash;
                bool isComboDash = d.AbilityIndex >= 0 && d.AbilityIndex < mover.abilities.Count
                    && mover.abilities[d.AbilityIndex].IsCombo;
                if (isComboDash || EffectiveDashLevelAgainstWall(mover, owner, d) > wallLvl)
                    return false;
            }
            return FindWallSegmentHit(from, to, moverRadius, out safe, out normal);
        }

        bool IDynamicTerrainAbility.IsPointInsideDynamicObstacle(Unit owner, Unit mover, Vector2 point, float moverRadius)
        {
            if (mover != null && owner != null && owner.IsAlly(mover))
                return false;
            EnsureSegmentCache();
            if (wallSegmentCount == 0) return false;
            float r = RohanTalents.StoryWallHalfWidth + MathF.Max(0f, moverRadius);
            float pad = r + BoundsEpsilon;
            if (point.X < wallMinX - pad || point.X > wallMaxX + pad
                || point.Y < wallMinY - pad || point.Y > wallMaxY + pad)
                return false;
            float rSq = r * r;
            for (int i = 0; i < segments.Count; i++)
            {
                var seg = segments[i];
                if (seg.Kind != RohanStoryStrokeKind.Wall || seg.Remaining <= 1e-4f) continue;
                if (DistSqPointToSegment(point, seg.A, seg.B, out _) < rSq)
                    return true;
            }
            return false;
        }

        bool IDynamicTerrainAbility.TryBreachDynamicObstacle(Simulation sim, Unit owner, Unit mover,
            Vector2 from, Vector2 to, float moverRadius, int attackLevel, int attackLevelClampDelta)
        {
            if (sim == null || owner == null || mover == null || sim.AreAllies(owner, mover) || attackLevel <= 0)
                return false;
            if (!HasAnyKind(RohanStoryStrokeKind.Wall)) return false;
            int wallLvl = EffectiveWallShieldLevel(owner);
            int effAtkLvl = Simulation.BoostLevelAgainst(mover, owner, attackLevel, attackLevelClampDelta, minLevel: 1);
            if (effAtkLvl <= wallLvl) return false;

            bool breachedAny = false;
            while (FindWallSegmentHit(from, to, moverRadius, out var hitPos, out _))
            {
                int before = segments.Count;
                BreachWallAt(hitPos, RohanTalents.StoryWallBreachRadius);
                if (segments.Count == before) break;
                breachedAny = true;
                sim.EmitEvent(mover.Id, SimEventKind.DefensePierced, position: hitPos);
                EmitCue(sim, owner, hitPos, CueWallBreak);
                if (!HasAnyKind(RohanStoryStrokeKind.Wall)) break;
            }
            return breachedAny;
        }

        public static int EffectiveWallShieldLevel(Unit owner) =>
            Simulation.BoostDefenseLevel(owner, RohanTalents.StoryWallShieldLevel);

        void ISpatialBarrierAbility.ResolveSpatialBarrier(Simulation sim, Unit owner)
        {
            if (sim == null || owner == null || !HasAnyKind(RohanStoryStrokeKind.Wall)) return;
            int wallLvl = EffectiveWallShieldLevel(owner);
            float breachR = RohanTalents.StoryWallBreachRadius;

            // 1. Enemy dashes crossing ink walls: LVL 2+ (or combo-protected) shatter the wall section;
            //    LVL 1 dashes already stopped on the wall emit a clash/block cue.
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!enemy.IsAlive || !sim.AreHostile(owner, enemy)) continue;
                var dash = enemy.Dash;
                if (dash == null || dash.PendingEnd != null || !dash.Moved) continue;

                int effDashLvl = EffectiveDashLevelAgainstWall(enemy, owner, dash);
                bool isComboDash = dash.AbilityIndex >= 0 && dash.AbilityIndex < enemy.abilities.Count
                    && enemy.abilities[dash.AbilityIndex].IsCombo;
                bool canBreak = enemy.IsComboProtected || enemy.IsComboAnchored || isComboDash || effDashLvl > wallLvl;
                float checkR = MathF.Max(Simulation.HullRadius * 0.65f, MathF.Min(48f, dash.Params.CollisionRadius));
                if (canBreak)
                {
                    if (FindWallSegmentHit(dash.From, enemy.Position, checkR, out var hitPos, out _))
                    {
                        BreachWallAt(hitPos, breachR);
                        sim.EmitEvent(enemy.Id, SimEventKind.DefensePierced, position: hitPos);
                        EmitCue(sim, owner, hitPos, CueWallBreak);
                    }
                }
                else if (dash.HitTerrain && effDashLvl == wallLvl
                    && FindWallSegmentHit(dash.From, dash.Destination, checkR, out var blockPos, out _))
                {
                    sim.EmitEvent(enemy.Id, SimEventKind.AttackClash, position: blockPos);
                    EmitCue(sim, owner, blockPos, CueWallBlock);
                }
            }

            if (!HasAnyKind(RohanStoryStrokeKind.Wall)) return;

            // 2. Enemy projectiles crossing ink walls behave against a LVL 1 shield:
            //    - LVL 2+ enemy projectiles shatter the wall section and continue flying.
            //    - LVL 0/1 enemy projectiles are blocked by the wall (allied projectiles pass freely).
            for (int i = 0; i < sim.Projectiles.Count; i++)
            {
                var p = sim.Projectiles[i];
                if (p.PendingEnd != null) continue;
                if (!p.Params.HitUnits || p.Params.BypassInvulnerability) continue;
                if (p.Params.Level <= 0 && !p.Params.StopOnTerrain && !p.Params.CollideWithAttacks) continue;

                var source = sim.GetUnit(p.SourceId);
                var attacker = sim.EffectiveProjectileAttacker(p, source);
                if (attacker != null ? !sim.AreHostile(owner, attacker) : (!sim.IsFreeForAll && p.Team == owner.Team))
                    continue;

                float hitR = MathF.Min(24f, MathF.Max(6f, p.Params.Radius * 0.35f));
                if (!FindWallSegmentHit(p.From, p.Position, hitR, out var hitPos, out _))
                    continue;

                int effProjLvl = p.Params.Level > 0
                    ? Simulation.BoostLevelAgainst(attacker, owner, p.Params.Level, 0, minLevel: p.Params.CollideWithAttacks ? 0 : 1, isItem: p.SourceItem != ItemId.None)
                    : 0;

                if (effProjLvl > wallLvl)
                {
                    BreachWallAt(hitPos, breachR);
                    sim.EmitEvent(p.SourceId >= 0 ? p.SourceId : owner.Id, SimEventKind.DefensePierced, position: hitPos);
                    EmitCue(sim, owner, hitPos, CueWallBreak);
                    if (!HasAnyKind(RohanStoryStrokeKind.Wall)) break;
                }
                else
                {
                    p.Position = hitPos;
                    p.PendingEnd = ProjectileEnd.Blocked;
                    if (effProjLvl == wallLvl)
                        sim.EmitEvent(owner.Id, SimEventKind.AttackClash, position: hitPos);
                    EmitCue(sim, owner, hitPos, CueWallBlock);
                }
            }
        }

        static bool SweepCircleVsSegment(Vector2 from, Vector2 d, Vector2 a, Vector2 b, float r, float rSq,
            out float hitT, out Vector2 hitNormal)
        {
            hitT = 2f;
            hitNormal = Vector2.Zero;

            // If starting already inside or right on the capsule boundary, only block motion heading deeper into the wall; allow exiting.
            float startDistSq = DistSqPointToSegment(from, a, b, out var startClosest);
            if (startDistSq <= rSq + 1e-3f)
            {
                var outVec = from - startClosest;
                Vector2 n;
                if (outVec.LengthSquared() > 1e-6f)
                {
                    n = Vector2.Normalize(outVec);
                }
                else
                {
                    var ab0 = b - a;
                    n = ab0.LengthSquared() > 1e-6f ? Vector2.Normalize(new Vector2(-ab0.Y, ab0.X)) : -Vector2.Normalize(d);
                    if (Vector2.Dot(d, n) > 0f) n = -n;
                }
                if (Vector2.Dot(d, n) < -1e-4f)
                {
                    hitT = 0f;
                    hitNormal = n;
                    return true;
                }
                return false;
            }

            bool found = false;
            float bestT = 2f;
            Vector2 bestN = Vector2.Zero;

            // 1. Test end-cap circles at A and B.
            if (RayVsCircle(from, d, a, rSq, out float tA) && tA < bestT)
            {
                bestT = tA;
                var p = from + d * tA;
                bestN = Vector2.Normalize(p - a);
                found = true;
            }
            if (RayVsCircle(from, d, b, rSq, out float tB) && tB < bestT)
            {
                bestT = tB;
                var p = from + d * tB;
                bestN = Vector2.Normalize(p - b);
                found = true;
            }

            // 2. Test the two parallel side slabs of segment AB at offset ±r * perp.
            var ab = b - a;
            float abLenSq = ab.LengthSquared();
            if (abLenSq > 1e-6f)
            {
                float abLen = MathF.Sqrt(abLenSq);
                var dir = ab / abLen;
                var perp = new Vector2(-dir.Y, dir.X);
                for (int side = -1; side <= 1; side += 2)
                {
                    var n = perp * side;
                    float denom = Vector2.Dot(d, n);
                    if (denom >= -1e-6f) continue; // Moving away from or parallel to this face
                    float dist0 = Vector2.Dot(from - a, n);
                    float t = (r - dist0) / denom;
                    if (t < 0f || t > 1f || t >= bestT) continue;
                    var p = from + d * t;
                    float proj = Vector2.Dot(p - a, dir);
                    if (proj >= 0f && proj <= abLen)
                    {
                        bestT = t;
                        bestN = n;
                        found = true;
                    }
                }
            }

            if (!found) return false;
            hitT = bestT;
            hitNormal = bestN;
            return true;
        }

        static bool RayVsCircle(Vector2 ro, Vector2 rd, Vector2 center, float rSq, out float t)
        {
            t = 2f;
            var oc = ro - center;
            float a = Vector2.Dot(rd, rd);
            float b = Vector2.Dot(oc, rd);
            if (b >= 0f) return false; // Moving away from circle center
            float c = Vector2.Dot(oc, oc) - rSq;
            float disc = b * b - a * c;
            if (disc < 0f) return false;
            float root = (-b - MathF.Sqrt(disc)) / a;
            if (root < 0f || root > 1f) return false;
            t = root;
            return true;
        }

        static float DistSqPointToSegment(Vector2 p, Vector2 a, Vector2 b, out Vector2 closest)
        {
            var ab = b - a;
            float abLenSq = ab.LengthSquared();
            if (abLenSq <= 1e-8f)
            {
                closest = a;
                return Vector2.DistanceSquared(p, a);
            }
            float t = Math.Clamp(Vector2.Dot(p - a, ab) / abLenSq, 0f, 1f);
            closest = a + ab * t;
            return Vector2.DistanceSquared(p, closest);
        }

        // ---- IRewindableResourceAbility & IUniqueResourceRefillAbility ----

        float IRewindableResourceAbility.CaptureClockResource() => Ink;

        void IRewindableResourceAbility.RestoreClockResource(float value)
        {
            Ink = Math.Clamp(value, 0f, RohanTalents.StoryMaxInk);
            regenPauseRemaining = 0f;
        }

        bool IUniqueResourceRefillAbility.RefillUniqueResource(Simulation sim, Unit owner, float fraction)
        {
            if (owner == null || !owner.IsAlive || !(fraction > 0f)
                || !RohanTalents.HasWriteStory(owner) || Ink >= RohanTalents.StoryMaxInk - 1e-3f)
                return false;
            Ink = Math.Min(RohanTalents.StoryMaxInk, Ink + RohanTalents.StoryMaxInk * Math.Clamp(fraction, 0f, 1f));
            regenPauseRemaining = 0f;
            return true;
        }

        // ---- Snapshot Serialization ----

        internal override bool HasSnapshotState =>
            segments.Count > 0
            || MathF.Abs(Ink - RohanTalents.StoryMaxInk) > 1e-4f
            || regenPauseRemaining > 0f
            || insideObstacleTime > 1e-4f
            || activeStrokeMode != 0
            || nextStrokeId != 1;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(Ink);
            w.Write(regenPauseRemaining);
            w.Write(insideObstacleTime);
            w.Write(activeStrokeMode);
            w.Write(activeStrokeId);
            w.Write(nextStrokeId);
            w.Write(hasLastPoint);
            if (hasLastPoint)
            {
                w.Write(lastPoint.X);
                w.Write(lastPoint.Y);
            }
            int count = Math.Min(segments.Count, MaxSegments);
            w.Write((byte)count);
            for (int i = 0; i < count; i++)
            {
                var s = segments[i];
                w.Write(s.A.X);
                w.Write(s.A.Y);
                w.Write(s.B.X);
                w.Write(s.B.Y);
                w.Write(s.Remaining);
                w.Write(s.MaxDuration);
                w.Write((byte)s.Kind);
                w.Write(s.StrokeId);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            float ink = r.ReadSingle();
            float pause = r.ReadSingle();
            float insideTime = r.ReadSingle();
            byte mode = r.ReadByte();
            ushort actId = r.ReadUInt16();
            ushort nextId = r.ReadUInt16();
            bool hasLast = r.ReadBoolean();
            Vector2 last = default;
            if (hasLast)
            {
                float lx = r.ReadSingle();
                float ly = r.ReadSingle();
                if (!float.IsFinite(lx) || !float.IsFinite(ly))
                    throw new InvalidDataException("Bad RohanStoryAbility lastPoint.");
                last = new Vector2(lx, ly);
            }
            byte count = r.ReadByte();
            if (!(ink >= 0f && ink <= RohanTalents.StoryMaxInk + 1e-2f)
                || !(pause >= 0f && pause <= 30f)
                || !(insideTime >= 0f && insideTime <= RohanTalents.StoryMaxInsideObstacleDuration + 1f)
                || mode > 2 || nextId == 0 || count > MaxSegments)
                throw new InvalidDataException("Bad RohanStoryAbility header.");

            segments.Clear();
            segmentCacheDirty = true;
            for (int i = 0; i < count; i++)
            {
                float ax = r.ReadSingle(), ay = r.ReadSingle();
                float bx = r.ReadSingle(), by = r.ReadSingle();
                float rem = r.ReadSingle(), maxDur = r.ReadSingle();
                byte kind = r.ReadByte();
                ushort strokeId = r.ReadUInt16();
                if (!float.IsFinite(ax) || !float.IsFinite(ay) || !float.IsFinite(bx) || !float.IsFinite(by)
                    || !(rem >= 0f && rem <= 60f) || !(maxDur > 0f && maxDur <= 60f)
                    || kind > (byte)RohanStoryStrokeKind.Eraser)
                    throw new InvalidDataException("Bad RohanStoryAbility segment.");
                segments.Add(new RohanStorySegment
                {
                    A = new Vector2(ax, ay),
                    B = new Vector2(bx, by),
                    Remaining = rem,
                    MaxDuration = maxDur,
                    Kind = (RohanStoryStrokeKind)kind,
                    StrokeId = strokeId,
                });
            }

            Ink = ink;
            regenPauseRemaining = pause;
            insideObstacleTime = insideTime;
            activeStrokeMode = mode;
            activeStrokeId = actId;
            nextStrokeId = nextId;
            hasLastPoint = hasLast;
            lastPoint = last;
        }

        internal override void ResetSnapshotState()
        {
            segments.Clear();
            segmentCacheDirty = true;
            Ink = RohanTalents.StoryMaxInk;
            regenPauseRemaining = 0f;
            insideObstacleTime = 0f;
            LiftPen();
            nextStrokeId = 1;
        }
    }
}
