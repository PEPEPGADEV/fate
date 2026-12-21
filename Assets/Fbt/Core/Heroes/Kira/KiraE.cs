using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Yoshikage Kira E (kira_e — Stray Cat: Air Bomb):
    /// Killer Queen opens its abdominal Stray Cat hatch and releases a drifting air bubble (2 charges, 8.5 s restore)
    /// that stops at the target point as a hovering <see cref="KiraMineKind.AirBubble"/> anchor in <see cref="KiraD"/>
    /// (kickable by <see cref="KiraQ"/>, Bubble Billiards, or <see cref="KiraTalents.StrayCatVacuum"/>),
    /// or pops immediately for base mine damage if an enemy walks into its initial flight.
    /// </summary>
    public sealed class KiraE : Ability, IChargeAbility, IPlacementLinkPreviewAbility
    {
        public const string Name = "kira_e";
        public const int MaxDriftingBubbles = 4;

        struct DriftingBubble
        {
            public Vector2 StartPosition;
            public Vector2 Position;
            public Vector2 Direction;
            public float TotalDistance;
            public float RemainingDistance;
        }

        public int CombatLevel { get; set; } = 2;
        public int MaxCharges { get; set; } = 2;
        public float ChargeRestoreTime { get; set; } = 8.5f;
        public float CastRange { get; set; } = 900f;
        public float DriftSpeed { get; set; } = 680f;
        public float HoverDuration { get; set; } = 12.0f;
        public float BubbleRadius { get; set; } = 74f;
        public float RevealRadius { get; set; } = 320f;
        public float PushedSpeed { get; set; } = 1480f;
        public float PushedDistance { get; set; } = 920f;
        public float VacuumCarryDistance { get; set; } = 320f;

        ChargePool charges = new ChargePool(2, 8.5f);
        readonly List<DriftingBubble> drifting = new List<DriftingBubble>(MaxDriftingBubbles);

        public int Charges => charges.Charges;
        public float ChargeRestoreRemaining => charges.RestoreRemaining;
        public int DriftingCount => drifting.Count;

        public int CopyDriftingBubbles(Span<KiraDriftingBubbleView> buffer)
        {
            int count = Math.Min(drifting.Count, buffer.Length);
            for (int i = 0; i < count; i++)
            {
                var b = drifting[i];
                buffer[i] = new KiraDriftingBubbleView
                {
                    StartPosition = b.StartPosition,
                    Position = b.Position,
                    Direction = b.Direction,
                    TotalDistance = b.TotalDistance,
                    RemainingDistance = b.RemainingDistance,
                };
            }
            return count;
        }

        public static KiraE Of(Unit owner) => owner?.FindAbility<KiraE>();

        public static KiraE FromData()
        {
            int maxCharges = 2;
            float restore = 8.5f;
            var e = new KiraE
            {
                CombatLevel = 2,
                CastTime = 0.12f,
                Cooldown = 0.40f,
            };
            if (HeroData.HasAbility(Name))
            {
                var kv = HeroData.Ability(Name);
                var v = Kv1.Block(kv, "AbilityValues");
                maxCharges = Math.Clamp((int)Kv1.Float(v, "max_charges", 2f), 1, 8);
                restore = Math.Max(0.5f, Kv1.Float(v, "charge_restore_time", 8.5f));
                e.CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 2f);
                e.CastTime = Kv1.Float(v, "custom_cast_time", 0.12f);
                e.Cooldown = Kv1.Float(v, "custom_cooldown", 0.40f);
                e.CastRange = Math.Max(150f, Kv1.Float(v, "cast_range", 900f));
                e.DriftSpeed = Math.Max(150f, Kv1.Float(v, "drift_speed", 680f));
                e.HoverDuration = Math.Max(1f, Kv1.Float(v, "hover_duration", 12.0f));
                e.BubbleRadius = Math.Max(24f, Kv1.Float(v, "bubble_radius", 74f));
                e.RevealRadius = Math.Max(50f, Kv1.Float(v, "reveal_radius", 320f));
                e.PushedSpeed = Math.Max(300f, Kv1.Float(v, "pushed_speed", 1480f));
                e.PushedDistance = Math.Max(200f, Kv1.Float(v, "pushed_distance", 920f));
                e.VacuumCarryDistance = Math.Max(80f, Kv1.Float(v, "vacuum_carry_distance", 320f));
            }
            e.MaxCharges = maxCharges;
            e.ChargeRestoreTime = restore;
            e.charges = new ChargePool(maxCharges, restore);
            return e;
        }

        public float EffectiveChargeRestoreTime(Unit caster) =>
            Math.Max(0.5f, ChargeRestoreTime) * (caster?.CooldownMultiplier ?? 1f);

        public float EffectiveCastRange(Unit caster) =>
            CastRange + (caster != null && caster.HasTalent(KiraTalents.BubbleLongevity) ? KiraTalents.BonusBubbleRange : 0f);

        public float EffectiveHoverDuration(Unit caster) =>
            HoverDuration + (caster != null && caster.HasTalent(KiraTalents.BubbleLongevity) ? KiraTalents.BonusBubbleHoverSeconds : 0f);

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => CastRange;
        public override float RangeHintFor(Unit caster) => EffectiveCastRange(caster);
        public override bool AimOnHudClick => true;
        internal override bool PreservesMoveOnCast => true;
        internal override bool AllowsMovementDuringCast => true;
        public override bool SuppressesDefaultCastClip(Unit caster) => caster != null && caster.MoveTarget.HasValue;

        public override (int current, int max) SlotCounter(Unit caster) =>
            charges.SlotCounter(MaxCharges);

        public override (float remaining, float total) ChargeCooldown =>
            charges.ChargeCooldown(MaxCharges);

        static bool IsStandBlocked(Simulation sim, Unit caster) =>
            KiraCombo.Of(caster)?.LocksStand == true
            || KiraStandController.Of(caster)?.IsStandStunned(sim ?? caster?.ownerSim) == true;

        public override bool IsLocked(Simulation sim, Unit caster) =>
            KiraCombo.Of(caster)?.LocksStand == true;

        public override bool IsReadyFor(Unit caster) =>
            IsReady && !IsStandBlocked(caster?.ownerSim, caster);

        public override bool IsReadyFor(Simulation sim, Unit caster) =>
            IsReady && !IsStandBlocked(sim ?? caster?.ownerSim, caster);

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            charges.Charges > 0 && !IsStandBlocked(sim, caster);

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target) =>
            !IsStandBlocked(sim, caster);

        public float RefillCharges(Unit caster = null) =>
            charges.Refill(MaxCharges, MaxCharges, EffectiveChargeRestoreTime(caster));

        public int GetPlacementLinkAnchors(Unit caster, Span<PlacementLinkAnchor> anchors) =>
            KiraD.Of(caster)?.GetPlacementLinkAnchors(caster, anchors) ?? 0;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            if (caster != null && !caster.MoveTarget.HasValue && Simulation.TryDirection(caster.Position, caster.CastTarget.Point, out var dir, out _))
                Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (sim == null || caster == null || !caster.IsAlive || IsStandBlocked(sim, caster)) return;

            charges.SpendCharge(MaxCharges, EffectiveChargeRestoreTime(caster), sim.Wtf);

            float maxRange = EffectiveCastRange(caster);
            var dir = Simulation.SafeDirection(caster.Position, target.Point, Simulation.SafeForward(caster), out double rawDist);
            if (!caster.MoveTarget.HasValue)
                Simulation.Face(caster, dir, instant: true);

            var standPos = caster.Position + dir * 95f;
            if (sim.Nav != null && sim.Nav.IsLoaded)
                standPos = sim.ClampBlink(caster.Position, standPos);
            var stand = KiraStandController.Of(caster)?.CommandStand(
                sim,
                caster,
                standPos,
                dir,
                KiraStandAction.BubbleRelease,
                holdDuration: 0.42f);

            var spawnOrigin = stand != null ? stand.Position : caster.Position + dir * 64f;
            if (sim.Nav != null && sim.Nav.IsLoaded)
                spawnOrigin = sim.ClampBlink(caster.Position, spawnOrigin);

            var clampedGoal = rawDist <= 1e-3
                ? caster.Position + dir * Math.Min(220f, maxRange)
                : Simulation.ClampPointInRange(caster.Position, target.Point, dir, maxRange);
            var driftDir = Simulation.SafeDirection(spawnOrigin, clampedGoal, dir, out double driftDist);
            float travelDist = Math.Clamp((float)driftDist, 0f, maxRange);

            EmitCue(sim, caster, KiraCue.BubbleSpawn, spawnOrigin);

            if (travelDist <= 12f)
            {
                SettleHoveringBubble(sim, caster, spawnOrigin);
                return;
            }

            if (drifting.Count >= MaxDriftingBubbles)
            {
                var oldest = drifting[0];
                drifting.RemoveAt(0);
                SettleHoveringBubble(sim, caster, oldest.Position);
            }

            drifting.Add(new DriftingBubble
            {
                StartPosition = spawnOrigin,
                Position = spawnOrigin,
                Direction = driftDir,
                TotalDistance = travelDist,
                RemainingDistance = travelDist,
            });
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt)
        {
            drifting.Clear();
            float cdDt = Simulation.TickDt * (caster != null ? caster.TimeScaleFor(TimeChannel.Cooldown) : 1f);
            charges.Step(MaxCharges, MaxCharges, EffectiveChargeRestoreTime(caster), cdDt, sim != null && sim.Wtf);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            charges.Step(MaxCharges, MaxCharges, EffectiveChargeRestoreTime(caster), cdDt, sim != null && sim.Wtf);
        }

        internal override void StepAlways(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null || drifting.Count == 0) return;
            if (!caster.IsAlive)
            {
                drifting.Clear();
                return;
            }

            float dt = Simulation.TickDt * caster.TimeScaleFor(TimeChannel.Projectile);
            for (int i = 0; i < drifting.Count;)
            {
                var b = drifting[i];
                float step = Math.Min(b.RemainingDistance, DriftSpeed * dt);
                var from = b.Position;
                var desired = from + b.Direction * step;

                Vector2 safePos = desired;
                bool hitWall = sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceDashSegment(from, desired, out safePos);
                var to = hitWall ? safePos : desired;

                Unit hitEnemy = FindEnemyWalkingIntoBubble(sim, caster, from, to);
                if (hitEnemy != null)
                {
                    drifting.RemoveAt(i);
                    using (sim.Acting(caster, this))
                    {
                        KiraD.Of(caster)?.DetonateDriftingBubbleImpact(sim, caster, hitEnemy.Position, b.Direction, sourceAbility: this);
                    }
                    continue;
                }

                float moved = Vector2.Distance(from, to);
                b.Position = to;
                b.RemainingDistance = hitWall ? 0f : Math.Max(0f, b.RemainingDistance - Math.Max(step, moved));

                if (b.RemainingDistance <= 1e-3f)
                {
                    drifting.RemoveAt(i);
                    SettleHoveringBubble(sim, caster, to);
                }
                else
                {
                    drifting[i] = b;
                    i++;
                }
            }
        }

        Unit FindEnemyWalkingIntoBubble(Simulation sim, Unit caster, Vector2 from, Vector2 to)
        {
            Unit best = null;
            float bestDistSq = float.PositiveInfinity;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                if (u.IsProtected || u.IsComboProtected) continue;
                if (Simulation.DistanceToSegment(u.Position, from, to) > BubbleRadius + u.HullRadius) continue;
                float dSq = Vector2.DistanceSquared(from, u.Position);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = u;
                }
            }
            return best;
        }

        void SettleHoveringBubble(Simulation sim, Unit caster, Vector2 pos)
        {
            var hoverPos = sim.Nav != null && sim.Nav.IsLoaded ? sim.SettleOnNav(pos) : pos;
            var kiraD = KiraD.Of(caster);
            if (kiraD != null && kiraD.TryAddMine(sim, caster, KiraMineKind.AirBubble, hoverPos, EffectiveHoverDuration(caster), out var placedPos, armDelay: 0f) >= 0)
                EmitCue(sim, caster, KiraCue.BubbleHover, placedPos);
        }

        internal override void CancelActive(Simulation sim, Unit caster) => drifting.Clear();
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => drifting.Clear();

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            drifting.Clear();
            ResetSnapshotState();
            RefillCharges(caster);
        }

        internal override bool HasSnapshotState =>
            charges.HasNonDefaultState(MaxCharges) || drifting.Count > 0;

        internal override void WriteState(BinaryWriter w)
        {
            charges.WriteState(w);
            w.Write((byte)drifting.Count);
            for (int i = 0; i < drifting.Count; i++)
            {
                var b = drifting[i];
                w.Write(b.StartPosition.X);
                w.Write(b.StartPosition.Y);
                w.Write(b.Position.X);
                w.Write(b.Position.Y);
                w.Write(b.Direction.X);
                w.Write(b.Direction.Y);
                w.Write(b.TotalDistance);
                w.Write(b.RemainingDistance);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            var nextCharges = charges;
            nextCharges.ReadState(r, MaxCharges, nameof(KiraE));
            byte count = r.ReadByte();
            if (nextCharges.RestoreRemaining > 60f || count > MaxDriftingBubbles)
                throw new InvalidDataException("Bad KiraE header.");

            var nextDrifting = new List<DriftingBubble>(count);
            for (int i = 0; i < count; i++)
            {
                float sx = r.ReadSingle();
                float sy = r.ReadSingle();
                float px = r.ReadSingle();
                float py = r.ReadSingle();
                float dx = r.ReadSingle();
                float dy = r.ReadSingle();
                float tot = r.ReadSingle();
                float rem = r.ReadSingle();
                if (!float.IsFinite(sx) || !float.IsFinite(sy)
                    || !float.IsFinite(px) || !float.IsFinite(py)
                    || !float.IsFinite(dx) || !float.IsFinite(dy)
                    || !(tot >= 0f && tot <= 5000f)
                    || !(rem >= 0f && rem <= 5000f))
                    throw new InvalidDataException("Bad KiraE drifting bubble.");
                var rawDir = new Vector2(dx, dy);
                float dirLenSq = rawDir.LengthSquared();
                var dir = MathF.Abs(dirLenSq - 1f) <= 1e-4f
                    ? rawDir
                    : Simulation.SafeForwardOr(rawDir, Vector2.UnitX);
                nextDrifting.Add(new DriftingBubble
                {
                    StartPosition = new Vector2(sx, sy),
                    Position = new Vector2(px, py),
                    Direction = dir,
                    TotalDistance = tot,
                    RemainingDistance = rem,
                });
            }

            nextCharges.LastRestoreTotal = EffectiveChargeRestoreTime(caster);
            charges = nextCharges;
            drifting.Clear();
            drifting.AddRange(nextDrifting);
        }

        internal override void ResetSnapshotState()
        {
            charges.Reset(MaxCharges, ChargeRestoreTime);
            drifting.Clear();
        }
    }
}
