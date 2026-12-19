using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum HitogamiRatStage : byte
    {
        Idle = 0,
        Chasing = 1,
        Leaping = 2,
        Inflating = 3,
    }

    /// <summary>
    /// Apostle of Hitogami ("Апостол Хитогами") rat summon:
    /// Chasing (runs toward enemy hero with nav pathfinding) -> Leaping (0.28 s hop onto enemy head) ->
    /// Inflating (3.37 s swelling atop enemy's head, synced to im_about_to_blow.mp3) ->
    /// Detonates in an AoE dealing LVL 1 magical damage and applying 10 s HitogamiPoisonModifier.
    /// Interrupt-safe: never stuns, locks, cancels casts/dashes, or interferes with combos.
    /// </summary>
    public sealed class HitogamiRatAbility : Ability
    {
        public const float RetargetRadius = 900f;
        const float RepathTargetDelta = 48f;

        public override bool IsPassive => true;

        public HitogamiRatStage Stage { get; private set; }
        public float StageElapsed { get; private set; }
        public float StageDuration { get; private set; }
        public float LifetimeRemaining { get; private set; }
        public int TargetUnitId { get; private set; } = -1;
        public Vector2 StartPosition { get; private set; }
        public Vector2 LandPosition { get; private set; }

        public float StageProgress =>
            StageDuration > 1e-4f ? Math.Clamp(StageElapsed / StageDuration, 0f, 1f) : 1f;

        public static HitogamiRatAbility Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.Abilities.Count; i++)
                    if (unit.Abilities[i] is HitogamiRatAbility r) return r;
            return null;
        }

        internal void StartChase(Simulation sim, Unit rat, Unit target)
        {
            rat.MoveSpeed = ItemCatalog.HitogamiRatMoveSpeed;
            Stage = HitogamiRatStage.Chasing;
            StageElapsed = 0f;
            StageDuration = Math.Max(0.5f, ItemCatalog.HitogamiRatChaseLifetime);
            LifetimeRemaining = StageDuration;
            TargetUnitId = target?.Id ?? -1;
            StartPosition = rat.Position;
            LandPosition = target != null ? target.Position : rat.Position;
            if (target != null)
            {
                if (Simulation.TryDirection(rat.Position, target.Position, out var dir, out _))
                    Simulation.Face(rat, dir, instant: true);
                sim.IssueMove(rat, target.Position, allowCancel: false);
            }
        }

        internal void RemoveNow(Unit rat)
        {
            Stage = HitogamiRatStage.Idle;
            StageElapsed = 0f;
            StageDuration = 0f;
            LifetimeRemaining = 0f;
            TargetUnitId = -1;
            StartPosition = default;
            LandPosition = default;
            rat.MoveTarget = null;
            rat.Health = 0f;
        }

        internal override void OnRoundReset(Simulation sim, Unit caster) => RemoveNow(caster);
        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }
        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt) => Step(sim, caster, dt);

        internal void Step(Simulation sim, Unit rat, float dt)
        {
            if (!sim.IsAuthority || Stage == HitogamiRatStage.Idle || !rat.IsAlive) return;

            switch (Stage)
            {
                case HitogamiRatStage.Chasing:
                {
                    LifetimeRemaining -= dt;
                    StageElapsed += dt;
                    if (LifetimeRemaining <= 1e-4f)
                    {
                        RemoveNow(rat);
                        return;
                    }

                    var target = ResolveChaseTarget(sim, rat);
                    if (target == null)
                    {
                        rat.MoveTarget = null;
                        return;
                    }

                    TargetUnitId = target.Id;
                    LandPosition = target.Position;

                    float latchR = ItemCatalog.HitogamiRatLatchRange;
                    float distSq = Vector2.DistanceSquared(rat.Position, target.Position);
                    if (distSq <= latchR * latchR && CanLatchOnto(sim, rat, target))
                    {
                        BeginLeap(sim, rat, target);
                        return;
                    }

                    if (rat.MoveSpeed <= 0f)
                        rat.MoveSpeed = ItemCatalog.HitogamiRatMoveSpeed;

                    var finalGoal = rat.moveWaypoints.Count > 0
                        ? rat.moveWaypoints[rat.moveWaypoints.Count - 1]
                        : (rat.MoveTarget ?? rat.Position);
                    if (!rat.MoveTarget.HasValue
                        || Vector2.DistanceSquared(finalGoal, target.Position) > RepathTargetDelta * RepathTargetDelta)
                    {
                        if (!sim.IssueMove(rat, target.Position, allowCancel: false))
                        {
                            // Fallback direct step if nav mesh cannot path to target's exact cell.
                            var delta = target.Position - rat.Position;
                            float len = delta.Length();
                            if (len > 1e-4f)
                            {
                                var dir = delta / len;
                                Simulation.Face(rat, dir, instant: false);
                                float step = Math.Min(len, rat.CurrentMoveSpeed * dt);
                                rat.Position = sim.ClampBlink(rat.Position, rat.Position + dir * step);
                            }
                        }
                    }
                    return;
                }

                case HitogamiRatStage.Leaping:
                {
                    rat.MoveTarget = null;
                    StageElapsed += dt;
                    var target = GetRideTarget(sim);
                    if (target != null)
                    {
                        LandPosition = target.Position;
                        if (Simulation.TryDirection(StartPosition, LandPosition, out var dir, out _))
                            Simulation.Face(rat, dir, instant: true);
                    }
                    else
                    {
                        TargetUnitId = -1;
                    }

                    float p = StageProgress;
                    rat.Position = Vector2.Lerp(StartPosition, LandPosition, p);
                    if (StageElapsed + 1e-4f < StageDuration) return;

                    rat.Position = LandPosition;
                    Stage = HitogamiRatStage.Inflating;
                    StageElapsed = 0f;
                    StageDuration = Math.Max(0.1f, ItemCatalog.HitogamiRatInflateDuration);
                    sim.EmitEvent(rat.Id, SimEventKind.ItemEffect, (int)ItemId.HitogamiRat, secondaryId: 1, position: rat.Position);
                    return;
                }

                case HitogamiRatStage.Inflating:
                {
                    rat.MoveTarget = null;
                    StageElapsed += dt;
                    var target = GetRideTarget(sim);
                    if (target != null)
                    {
                        LandPosition = target.Position;
                        rat.Position = target.Position;
                        if (target.Facing.LengthSquared() > 1e-4f)
                            Simulation.Face(rat, target.Facing, instant: true);
                    }
                    else
                    {
                        TargetUnitId = -1;
                    }

                    if (StageElapsed + 1e-4f < StageDuration) return;

                    Vector2 blastPos = target != null ? target.Position : rat.Position;
                    sim.DetonateHitogamiRat(rat, blastPos);
                    RemoveNow(rat);
                    return;
                }
            }
        }

        internal override void FollowAfterDashes(Simulation sim, Unit rat)
        {
            if (rat == null || !rat.IsAlive) return;
            if (Stage == HitogamiRatStage.Leaping)
            {
                var target = GetRideTarget(sim);
                if (target != null) LandPosition = target.Position;
                rat.Position = Vector2.Lerp(StartPosition, LandPosition, StageProgress);
            }
            else if (Stage == HitogamiRatStage.Inflating)
            {
                var target = GetRideTarget(sim);
                if (target != null)
                {
                    LandPosition = target.Position;
                    rat.Position = target.Position;
                    if (target.Facing.LengthSquared() > 1e-4f)
                        Simulation.Face(rat, target.Facing, instant: true);
                }
            }
        }

        void BeginLeap(Simulation sim, Unit rat, Unit target)
        {
            rat.MoveTarget = null;
            rat.moveWaypoints.Clear();
            Stage = HitogamiRatStage.Leaping;
            StageElapsed = 0f;
            StageDuration = Math.Max(0.05f, ItemCatalog.HitogamiRatLeapDuration);
            TargetUnitId = target.Id;
            StartPosition = rat.Position;
            LandPosition = target.Position;
            if (Simulation.TryDirection(StartPosition, LandPosition, out var dir, out _))
                Simulation.Face(rat, dir, instant: true);
            sim.EmitEvent(rat.Id, SimEventKind.ItemEffect, (int)ItemId.HitogamiRat, secondaryId: 0, position: rat.Position);
        }

        Unit GetRideTarget(Simulation sim)
        {
            if (TargetUnitId < 0) return null;
            var t = sim.GetUnit(TargetUnitId);
            if (t == null || !t.IsAlive || t.IsHiddenFromMap || sim.IsBenchedInDuel(t))
                return null;
            return t;
        }

        static bool CanLatchOnto(Simulation sim, Unit rat, Unit target) =>
            target != null && target.IsAlive && !target.IsHiddenFromMap && !sim.IsBenchedInDuel(target)
            && !target.IsProtected && !target.IsComboProtected
            && sim.CanHitEnemy(rat, target, isDirect: false);

        Unit ResolveChaseTarget(Simulation sim, Unit rat)
        {
            if (TargetUnitId >= 0)
            {
                var cur = sim.GetUnit(TargetUnitId);
                if (cur != null && cur.IsAlive && cur.Team != rat.Team
                    && !cur.IsHiddenFromMap && !sim.IsBenchedInDuel(cur)
                    && (cur.Kind == UnitKind.Hero || cur.Kind == UnitKind.Decoy))
                    return cur;
            }

            float r2 = RetargetRadius * RetargetRadius;
            Unit closest = null;
            float bestD2 = float.MaxValue;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!u.IsAlive || u.Team == rat.Team || (u.Kind != UnitKind.Hero && u.Kind != UnitKind.Decoy)) continue;
                if (u.IsHiddenFromMap || sim.IsBenchedInDuel(u)) continue;
                if (!sim.IsVisibleToTeam(u, rat.Team)) continue;
                float d2 = Vector2.DistanceSquared(u.Position, rat.Position);
                if (d2 > r2 || d2 >= bestD2) continue;
                bestD2 = d2;
                closest = u;
            }
            return closest;
        }

        internal override bool HasSnapshotState =>
            Stage != HitogamiRatStage.Idle || StageElapsed != 0f || StageDuration != 0f
            || LifetimeRemaining != 0f || TargetUnitId >= 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(StageElapsed);
            w.Write(StageDuration);
            w.Write(LifetimeRemaining);
            w.Write(TargetUnitId);
            w.Write(StartPosition.X);
            w.Write(StartPosition.Y);
            w.Write(LandPosition.X);
            w.Write(LandPosition.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte st = r.ReadByte();
            StageElapsed = r.ReadSingle();
            StageDuration = r.ReadSingle();
            LifetimeRemaining = r.ReadSingle();
            TargetUnitId = r.ReadInt32();
            StartPosition = new Vector2(r.ReadSingle(), r.ReadSingle());
            LandPosition = new Vector2(r.ReadSingle(), r.ReadSingle());
            if (st > (byte)HitogamiRatStage.Inflating
                || !float.IsFinite(StageElapsed) || StageElapsed < 0f || StageElapsed > 60f
                || !float.IsFinite(StageDuration) || StageDuration < 0f || StageDuration > 60f
                || !float.IsFinite(LifetimeRemaining) || LifetimeRemaining < -1f || LifetimeRemaining > 60f
                || TargetUnitId < -1
                || !Simulation.IsFinite(StartPosition) || !Simulation.IsFinite(LandPosition))
                throw new InvalidDataException("Bad hitogami rat state.");
            Stage = (HitogamiRatStage)st;
        }

        internal override void ResetSnapshotState()
        {
            Stage = HitogamiRatStage.Idle;
            StageElapsed = 0f;
            StageDuration = 0f;
            LifetimeRemaining = 0f;
            TargetUnitId = -1;
            StartPosition = default;
            LandPosition = default;
        }
    }
}
