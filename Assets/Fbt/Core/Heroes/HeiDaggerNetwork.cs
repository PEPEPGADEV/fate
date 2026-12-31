using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Hei basekit Dagger Network (upgraded by Yellow 4 «Сеть клинков»): grants 3 basekit rechargeable electric
    /// dagger charges (6 with Yellow 4, plus faster recharge, extra throw range, and higher shock damage) thrown via
    /// Attack-Move (A-click ground or over an enemy to throw a linear electric dagger; RMB attacks remain melee /
    /// E backstab) or released as an aerial ring volley via <see cref="LaunchAirVolley"/>. Planted daggers electrify
    /// their radius and stretch conductive wires to every other planted dagger within <see cref="MaxLinkRange"/> in
    /// the same nav zone, heavily slowing and periodically shocking crossing enemies (without micro-stuns).
    /// </summary>
    public sealed partial class HeiDaggerNetwork : Ability, IAttackMoveGroundAbility, IChargeAbility, ITeamVisionSpotsAbility
    {
        public const string Name = "hei_dagger_network";
        public const byte VariantAirVolley = 1;
        public const byte VariantAoERRing = 2;

        public const int CueDaggerThrow = 1;
        public const int CueDaggerPlant = 2;
        public const int CueWireLink = 3;
        public const int CueDaggerShock = 4;
        public const int CueDaggerSelfSurge = 5;
        public const int CueDaggerAirHover = 6;
        public const int CueDaggerConsume = 7;
        public const int CueDaggerPropElectrify = 8;

        public struct PlantedDagger
        {
            public Vector2 Position;
            public float Remaining;
            public float TotalDuration;
            public int Seq;
            public float Height;
            public float HoverRemaining;
            public float LaunchElapsed;
            public float LaunchDuration;
            public Vector2 LaunchStart;
            public Vector2 LaunchEnd;
            public float LaunchStartHeight;
            public float LaunchTargetHeight;
            public bool IsAirborneAnchor => HoverRemaining > 1e-4f || LaunchDuration > 1e-4f || Height >= 120f;
        }

        public int CombatLevel { get; set; } = 1;
        public int MaxCharges { get; set; } = HeiTalents.DaggerBaseMaxCharges;
        public float ChargeRestoreTime { get; set; } = HeiTalents.DaggerChargeRestoreTime;
        public float Range { get; set; } = HeiTalents.DaggerThrowRange;
        public float Speed { get; set; } = HeiTalents.DaggerProjectileSpeed;
        public float Lifetime { get; set; } = HeiTalents.DaggerLifetime;
        public float MaxLinkRange { get; set; } = HeiTalents.DaggerMaxLinkRange;
        public float NodeRadius { get; set; } = HeiTalents.DaggerNodeRadius;
        public float WireTouchRadius { get; set; } = HeiTalents.DaggerWireTouchRadius;
        public float WireSlowPercent { get; set; } = HeiTalents.DaggerWireSlowPercent;
        public float WireSlowDuration { get; set; } = HeiTalents.DaggerWireSlowDuration;
        public float WireShockInterval { get; set; } = HeiTalents.DaggerWireShockInterval;
        public float HitAgiMult { get; set; } = HeiTalents.DaggerHitAgiMult;
        public float WireShockAgiMult { get; set; } = HeiTalents.DaggerWireShockAgiMult;
        public float AttackInterval { get; set; } = HeiTalents.DaggerAttackInterval;
        public float AttackPoint { get; set; } = HeiTalents.DaggerAttackPoint;

        public int Charges { get; internal set; }
        public float ChargeRestoreRemaining { get; internal set; }
        public float SelfSurgeCooldown { get; private set; }
        public bool PendingGroundThrow { get; internal set; }
        public Vector2 PendingThrowPoint { get; internal set; }
        public float ThrowSwingRemaining { get; internal set; }

        const float BoundsEpsilon = 1e-2f;
        readonly List<PlantedDagger> daggers = new List<PlantedDagger>(8);
        readonly List<(int i, int j)> linkedPairs = new List<(int, int)>(28);
        readonly List<(int i, int j)> groundedLinkedPairs = new List<(int, int)>(28);
        byte[] cachedDaggerZones = new byte[8];
        bool linksDirty = true;
        MapNavGrid cachedNav;
        bool cachedNavLoaded;
        float cachedMaxLinkRange;
        int cachedGroundedCount;
        float allMinX, allMaxX, allMinY, allMaxY;
        float linkedMinX, linkedMaxX, linkedMinY, linkedMaxY;
        float groundedMinX, groundedMaxX, groundedMinY, groundedMaxY;
        float groundedLinkedMinX, groundedLinkedMaxX, groundedLinkedMinY, groundedLinkedMaxY;
        public IReadOnlyList<PlantedDagger> Daggers => daggers;
        int nextDaggerSeq;
        long lastStaticPropScanTick = long.MinValue;
        ulong lastStaticPropDaggerHash;
        int lastStaticPropDynCount = -1;
        ulong lastStaticPropMaskHash;

        public HeiDaggerNetwork()
        {
            Charges = MaxCharges;
        }

        public override bool IsPassive => true;
        internal override bool IsHiddenSlot(Unit caster) => true;
        public override int BaseCombatLevel => CombatLevel;
        public override DamageKind DamageKind => DamageKind.Magical;
        public override (int current, int max) SlotCounter(Unit caster) => (Charges, EffectiveMaxCharges(caster));
        public override (float remaining, float total) ChargeCooldown =>
            ChargeRestoreRemaining > 0f ? (ChargeRestoreRemaining, ChargeRestoreTime) : (0f, 0f);

        internal override bool HasSnapshotState =>
            Charges != MaxCharges
            || ChargeRestoreRemaining > 0f
            || SelfSurgeCooldown > 1e-4f
            || PendingGroundThrow
            || daggers.Count > 0
            || nextDaggerSeq != 0;

        public static HeiDaggerNetwork FromData()
        {
            var data = HeroData.Ability(Name);
            var v = Kv1.Block(data, "AbilityValues");
            int maxCharges = Math.Max(1, (int)Kv1.Float(v, "max_charges", HeiTalents.DaggerBaseMaxCharges));
            return new HeiDaggerNetwork
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(data, "CombatLevel", 1f)),
                MaxCharges = maxCharges,
                Charges = maxCharges,
                ChargeRestoreTime = Math.Max(0.25f, Kv1.Float(v, "charge_restore_time", HeiTalents.DaggerChargeRestoreTime)),
                Range = Math.Max(120f, Kv1.Float(v, "range", HeiTalents.DaggerThrowRange)),
                Speed = Math.Max(200f, Kv1.Float(v, "speed", HeiTalents.DaggerProjectileSpeed)),
                Lifetime = Math.Max(1.0f, Kv1.Float(v, "lifetime", HeiTalents.DaggerLifetime)),
                MaxLinkRange = Math.Max(60f, Kv1.Float(v, "max_link_range", HeiTalents.DaggerMaxLinkRange)),
                NodeRadius = Math.Max(24f, Kv1.Float(v, "node_radius", HeiTalents.DaggerNodeRadius)),
                WireTouchRadius = Math.Max(16f, Kv1.Float(v, "wire_touch_radius", HeiTalents.DaggerWireTouchRadius)),
                WireSlowPercent = Math.Clamp(Kv1.Float(v, "wire_slow_pct", HeiTalents.DaggerWireSlowPercent), 0f, 95f),
                WireSlowDuration = Math.Max(0.10f, Kv1.Float(v, "wire_slow_duration", HeiTalents.DaggerWireSlowDuration)),
                WireShockInterval = Math.Max(0.05f, Kv1.Float(v, "wire_shock_interval", HeiTalents.DaggerWireShockInterval)),
                HitAgiMult = Math.Max(0f, Kv1.Float(v, "hit_agi_mult", HeiTalents.DaggerHitAgiMult)),
                WireShockAgiMult = Math.Max(0f, Kv1.Float(v, "wire_shock_agi_mult", HeiTalents.DaggerWireShockAgiMult)),
                AttackInterval = Math.Max(0.10f, Kv1.Float(v, "attack_interval", HeiTalents.DaggerAttackInterval)),
                AttackPoint = Math.Clamp(Kv1.Float(v, "attack_point", HeiTalents.DaggerAttackPoint), 0.02f, 1.0f),
            };
        }

        public static HeiDaggerNetwork Of(Unit unit) => unit?.FindAbility<HeiDaggerNetwork>();

        public int EffectiveMaxCharges(Unit caster) =>
            MaxCharges + (HeiTalents.HasDaggerNetwork(caster) ? HeiTalents.DaggerTalentBonusCharges : 0);

        public float EffectiveChargeRestoreTime(Unit caster) =>
            HeiTalents.HasDaggerNetwork(caster) ? HeiTalents.DaggerTalentChargeRestoreTime : ChargeRestoreTime;

        public float EffectiveRange(Unit caster) =>
            Range + (HeiTalents.HasDaggerNetwork(caster) ? HeiTalents.DaggerTalentRangeBonus : 0f);

        public float EffectiveAirRange(Unit caster) =>
            EffectiveRange(caster) * HeiTalents.DaggerAirThrowRangeMultiplier;

        public float EffectiveWireShockAgiMult(Unit caster) =>
            WireShockAgiMult + (HeiTalents.HasDaggerNetwork(caster) ? HeiTalents.DaggerTalentShockBonusAgiMult : 0f);

        public float RawHitDamage(Unit caster) => (caster?.Agility ?? 0f) * HitAgiMult;
        public float RawWireShockDamage(Unit caster) => (caster?.Agility ?? 0f) * EffectiveWireShockAgiMult(caster);

        public bool CanLinkDaggers(Simulation sim, Vector2 a, Vector2 b)
        {
            float maxR = MaxLinkRange;
            if (Vector2.DistanceSquared(a, b) > maxR * maxR) return false;
            if (sim?.Nav != null && sim.Nav.IsLoaded
                && sim.Nav.ZoneId(a.X, a.Y) != sim.Nav.ZoneId(b.X, b.Y))
                return false;
            return true;
        }

        public float RefillCharges(Unit caster)
        {
            int cap = EffectiveMaxCharges(caster);
            float total = EffectiveChargeRestoreTime(caster) * (caster != null ? caster.CooldownMultiplier : 1f);
            int missing = Math.Max(0, cap - Charges);
            float restored = missing > 0
                ? (ChargeRestoreRemaining > 1e-4f ? ChargeRestoreRemaining : total) + Math.Max(0, missing - 1) * total
                : 0f;
            Charges = cap;
            ChargeRestoreRemaining = 0f;
            return restored;
        }

        public bool TryGetDaggerBySeq(int seq, out PlantedDagger found)
        {
            if (seq > 0)
            {
                for (int i = 0; i < daggers.Count; i++)
                {
                    if (daggers[i].Seq == seq)
                    {
                        found = daggers[i];
                        return true;
                    }
                }
            }
            found = default;
            return false;
        }

        internal bool RefreshDaggerLifetime(int seq, float minRemaining)
        {
            if (seq <= 0) return false;
            for (int i = 0; i < daggers.Count; i++)
            {
                if (daggers[i].Seq != seq) continue;
                var d = daggers[i];
                d.Remaining = MathF.Max(d.Remaining, minRemaining);
                d.TotalDuration = MathF.Max(d.TotalDuration, d.Remaining);
                daggers[i] = d;
                return true;
            }
            return false;
        }

        internal bool TryFindDaggerOnSegment(Vector2 from, Vector2 to, float hitRadius, out PlantedDagger found, bool airborneOnly = false)
        {
            found = default;
            if (daggers.Count == 0 || hitRadius < 0f) return false;
            float hitSq = hitRadius * hitRadius;
            var seg = to - from;
            float lenSq = seg.LengthSquared();
            float bestT = float.PositiveInfinity;
            float bestDistSq = float.PositiveInfinity;
            bool hit = false;
            for (int i = 0; i < daggers.Count; i++)
            {
                var d = daggers[i];
                if (airborneOnly ? !d.IsAirborneAnchor : d.LaunchDuration > 1e-4f) continue;
                float t = lenSq > 1e-6f
                    ? Math.Clamp(Vector2.Dot(d.Position - from, seg) / lenSq, 0f, 1f)
                    : 0f;
                var pt = from + seg * t;
                float dSq = Vector2.DistanceSquared(d.Position, pt);
                if (dSq > hitSq) continue;
                if (t < bestT - 1e-4f || (MathF.Abs(t - bestT) <= 1e-4f && dSq < bestDistSq))
                {
                    bestT = t;
                    bestDistSq = dSq;
                    found = d;
                    hit = true;
                }
            }
            return hit;
        }

        internal bool TryFindAirborneDaggerNearPoint(Vector2 point, float snapRadius, out PlantedDagger found)
        {
            found = default;
            if (daggers.Count == 0 || !Simulation.IsFinite(point) || snapRadius < 0f) return false;
            float bestSq = snapRadius * snapRadius;
            bool hit = false;
            for (int i = 0; i < daggers.Count; i++)
            {
                var d = daggers[i];
                if (!d.IsAirborneAnchor) continue;
                Vector2 pos = d.LaunchDuration > 1e-4f ? d.LaunchEnd : d.Position;
                float dSq = Vector2.DistanceSquared(pos, point);
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    found = d;
                    hit = true;
                }
            }
            return hit;
        }

        internal bool TryFindAirborneDaggerOnRay(Vector2 origin, Vector2 dir, float minRange, float maxRange, float corridorRadius, out PlantedDagger found)
        {
            found = default;
            if (daggers.Count == 0 || dir.LengthSquared() < 1e-6f || maxRange <= 0f) return false;
            var nDir = Vector2.Normalize(dir);
            float corSq = corridorRadius * corridorRadius;
            float bestAlong = float.PositiveInfinity;
            bool hit = false;
            for (int i = 0; i < daggers.Count; i++)
            {
                var d = daggers[i];
                if (!d.IsAirborneAnchor) continue;
                Vector2 rel = d.Position - origin;
                float along = Vector2.Dot(rel, nDir);
                if (along < minRange || along > maxRange) continue;
                float perpSq = (rel - nDir * along).LengthSquared();
                if (perpSq <= corSq && along < bestAlong)
                {
                    bestAlong = along;
                    found = d;
                    hit = true;
                }
            }
            return hit;
        }

        internal bool TryConsumeDaggerOnSegment(Simulation sim, Unit caster, Vector2 from, Vector2 to, float hitRadius, out Vector2 consumedPos)
        {
            consumedPos = default;
            if (daggers.Count == 0 || hitRadius < 0f || !Simulation.IsFinite(from) || !Simulation.IsFinite(to))
                return false;
            float hitSq = hitRadius * hitRadius;
            var seg = to - from;
            float lenSq = seg.LengthSquared();
            float bestT = float.PositiveInfinity;
            float bestDistSq = float.PositiveInfinity;
            int bestIdx = -1;
            for (int i = 0; i < daggers.Count; i++)
            {
                var d = daggers[i];
                if (d.LaunchDuration > 1e-4f || d.Height >= 140f) continue;
                float t = lenSq > 1e-6f
                    ? Math.Clamp(Vector2.Dot(d.Position - from, seg) / lenSq, 0f, 1f)
                    : 0f;
                var pt = from + seg * t;
                float dSq = Vector2.DistanceSquared(d.Position, pt);
                if (dSq > hitSq) continue;
                if (t < bestT - 1e-4f || (MathF.Abs(t - bestT) <= 1e-4f && dSq < bestDistSq))
                {
                    bestT = t;
                    bestDistSq = dSq;
                    bestIdx = i;
                }
            }
            if (bestIdx < 0) return false;
            consumedPos = daggers[bestIdx].Position;
            daggers.RemoveAt(bestIdx);
            linksDirty = true;
            if (sim != null && caster != null)
            {
                int idx = caster.abilities.IndexOf(this);
                if (idx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: consumedPos, secondaryId: CueDaggerConsume);
            }
            return true;
        }

        internal bool LaunchDaggerToAirHover(Simulation sim, Unit caster, int seq, Vector2 aimXY, out Vector2 startPos)
        {
            startPos = default;
            if (seq <= 0) return false;
            for (int i = 0; i < daggers.Count; i++)
            {
                if (daggers[i].Seq != seq) continue;
                var d = daggers[i];
                startPos = d.Position;
                Vector2 dest = Simulation.IsFinite(aimXY) ? aimXY : d.Position;
                if (sim?.Nav != null && sim.Nav.IsLoaded && sim.Nav.ZoneId(dest.X, dest.Y) == MapNavGrid.ZoneOutside)
                {
                    Vector2 refPos = caster != null ? caster.Position : d.Position;
                    dest = sim.Nav.NearestFree(dest, sim.Nav.ZoneId(refPos.X, refPos.Y));
                }
                float dist = Vector2.Distance(d.Position, dest);
                bool alreadyHoveringInPlace = dist < 8f && d.Height >= HeiTalents.DaggerAirHoverHeight - 10f && d.LaunchDuration <= 1e-4f;
                if (alreadyHoveringInPlace)
                {
                    d.Height = MathF.Max(d.Height, HeiTalents.DaggerAirHoverHeight);
                    d.LaunchTargetHeight = d.Height;
                    d.HoverRemaining = HeiTalents.DaggerAirHoverDuration;
                    d.Remaining = MathF.Max(d.Remaining, HeiTalents.DaggerAirHoverDuration + 2.5f);
                    d.TotalDuration = MathF.Max(d.TotalDuration, d.Remaining);
                    daggers[i] = d;
                    linksDirty = true;
                    int abIdx = sim != null && caster != null ? caster.abilities.IndexOf(this) : -1;
                    if (abIdx >= 0)
                        sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abIdx, position: d.Position, secondaryId: CueDaggerAirHover);
                    return true;
                }
                float dur = Math.Clamp(dist / HeiTalents.DaggerAirLaunchSpeed, 0.18f, 0.42f);
                d.LaunchStart = d.Position;
                d.LaunchEnd = dest;
                d.LaunchStartHeight = MathF.Max(0f, d.Height);
                d.LaunchTargetHeight = HeiTalents.DaggerAirHoverHeight;
                d.LaunchElapsed = 0f;
                d.LaunchDuration = dur;
                d.HoverRemaining = 0f;
                d.Remaining = MathF.Max(d.Remaining, dur + HeiTalents.DaggerAirHoverDuration + 2.0f);
                d.TotalDuration = MathF.Max(d.TotalDuration, d.Remaining);
                daggers[i] = d;
                linksDirty = true;
                return true;
            }
            return false;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }

        // ── IAttackMoveGroundAbility ─────────────────────────────────────────

        public bool HasGroundAttackReady(Simulation sim, Unit caster) =>
            caster != null && caster.IsAlive && !caster.IsDisarmed && Charges > 0;

        public float GroundAttackRange(Unit caster) =>
            HeiW.Of(caster) is HeiW w && w.IsAirborne && !w.IsGroundPulling
                ? EffectiveAirRange(caster)
                : EffectiveRange(caster);

        public bool TryExecuteAttackMoveGround(Simulation sim, Unit caster, Vector2 point)
        {
            if (sim == null || !HasGroundAttackReady(sim, caster) || Simulation.IsEffectivelyStunned(caster))
                return false;

            caster.AttackWardId = -1;
            caster.AttackSwingRemaining = 0f;

            float range = EffectiveRange(caster);
            Vector2 dir;
            Vector2 dest;
            if (Simulation.TryDirection(caster.Position, point, out var toPoint, out double dist) && dist >= 32.0)
            {
                dir = toPoint;
                dest = dist > range ? caster.Position + dir * range : point;
            }
            else
            {
                dir = Simulation.SafeForward(caster);
                dest = caster.Position + dir * 90f;
            }

            if (!caster.MoveTarget.HasValue)
                Simulation.Face(caster, dir, instant: false);
            caster.modifiers.RemoveAll(m => m is InvisibleModifier);

            PendingGroundThrow = true;
            PendingThrowPoint = dest;
            float wait = caster.WardAttackCooldown;
            ThrowSwingRemaining = wait > 1e-4f ? wait + AttackPoint : AttackPoint;
            if (wait <= 1e-4f)
                caster.LastAttackTick = sim.Tick;
            return true;
        }

        internal override bool OnOwnerOrder(Simulation sim, Unit caster, Order order)
        {
            if (!PendingGroundThrow) return false;
            if (order.Kind == OrderKind.Stop
                || order.Kind == OrderKind.Cast
                || (order.Kind == OrderKind.AttackMove && order.TargetUnitId >= 0))
            {
                ClearPendingThrow();
            }
            return false;
        }

        internal override void OnOwnerOtherCastStart(Simulation sim, Unit caster, Ability other) =>
            ClearPendingThrow();

        // ── Projectile Launch & Planting ─────────────────────────────────────

        void SpendDaggerCharge(Simulation sim, Unit caster)
        {
            if (sim.Wtf) return;
            Charges = Math.Max(0, Charges - 1);
            if (ChargeRestoreRemaining <= 0f)
                ChargeRestoreRemaining = EffectiveChargeRestoreTime(caster) * caster.CooldownMultiplier;
        }

        void LaunchDaggerProjectile(Simulation sim, Unit caster, Vector2 destination)
        {
            SpendDaggerCharge(sim, caster);

            var dir = Simulation.SafeDirection(caster.Position, destination, caster.Facing, out double rawDist);
            float dist = Math.Clamp((float)rawDist, 40f, EffectiveRange(caster));
            if (!caster.MoveTarget.HasValue)
                Simulation.Face(caster, dir, instant: true);

            var pp = ProjectileParams.Linear(radius: 52f, level: 0, destroyOnHit: true, dieWithSource: false);
            pp.StopOnTerrain = !HeiTalents.HasFakeDeath(caster);
            pp.CanHitWards = true;
            pp.CollisionRadius = 36f;

            float duration = Speed > 1e-3f ? dist / Speed + 0.05f : 0.25f;
            sim.LaunchProjectile(caster, this, dir, Speed, dist, duration, pp);

            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position, secondaryId: CueDaggerThrow);
        }

        internal bool LaunchSingleAirDagger(Simulation sim, Unit caster, Vector2 targetPoint)
        {
            if (sim == null || caster == null || !caster.IsAlive || caster.IsDisarmed
                || (!sim.Wtf && Charges <= 0) || caster.WardAttackCooldown > 1e-4f)
                return false;

            ClearPendingThrow();
            caster.modifiers.RemoveAll(m => m is InvisibleModifier);

            SpendDaggerCharge(sim, caster);

            caster.WardAttackCooldown = MathF.Max(0.18f, AttackInterval - AttackPoint);
            caster.LastAttackTick = sim.Tick;

            float range = EffectiveAirRange(caster);
            Vector2 dest;
            if (Simulation.IsFinite(targetPoint)
                && Simulation.TryDirection(caster.Position, targetPoint, out var aimDir, out double aimDist)
                && aimDist >= 32.0)
            {
                dest = aimDist > range ? caster.Position + aimDir * range : targetPoint;
            }
            else
            {
                dest = caster.Position + Simulation.SafeForward(caster) * 260f;
            }

            if (sim.Nav != null && sim.Nav.IsLoaded && sim.Nav.ZoneId(dest.X, dest.Y) == MapNavGrid.ZoneOutside)
                dest = sim.Nav.NearestFree(dest, sim.Nav.ZoneId(caster.Position.X, caster.Position.Y));

            var dir = Simulation.SafeDirection(caster.Position, dest, caster.Facing, out _);
            float dist = MathF.Max(24f, Vector2.Distance(caster.Position, dest));
            float throwSpeed = Speed * 1.15f;

            var pp = ProjectileParams.Linear(radius: 52f, level: 0, destroyOnHit: true, dieWithSource: false);
            pp.StopOnTerrain = false;
            pp.CanHitWards = true;
            pp.CollisionRadius = 36f;

            float duration = throwSpeed > 1e-3f ? dist / throwSpeed + 0.05f : 0.20f;
            var proj = sim.LaunchProjectile(caster, this, dir, throwSpeed, dist, duration, pp);
            if (proj != null)
                proj.Variant = VariantAirVolley;

            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position, secondaryId: CueDaggerThrow);
            return true;
        }

        internal bool LaunchAirVolleyDagger(Simulation sim, Unit caster, Vector2 center, int daggerIndex, int totalCount, float baseAngle)
        {
            if (sim == null || caster == null || !caster.IsAlive || caster.IsDisarmed)
                return false;
            if (!sim.Wtf && Charges <= 0)
                return false;

            ClearPendingThrow();
            caster.modifiers.RemoveAll(m => m is InvisibleModifier);

            SpendDaggerCharge(sim, caster);

            if (!Simulation.IsFinite(center))
                center = caster.Position;
            if (!float.IsFinite(baseAngle))
                baseAngle = 0f;

            Vector2 dest;
            if (totalCount <= 1)
            {
                dest = center;
            }
            else
            {
                float ang = baseAngle + daggerIndex * (MathF.PI * 2f / totalCount);
                var rawDest = center + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * HeiTalents.DaggerVolleyRingRadius;
                dest = sim.Nav != null && sim.Nav.IsLoaded
                    ? (sim.Nav.TraceSegment(center, rawDest, out var c) ? rawDest : c)
                    : rawDest;
            }

            var baseDir = new Vector2(MathF.Cos(baseAngle), MathF.Sin(baseAngle));
            var dir = Simulation.SafeDirection(caster.Position, dest, baseDir, out _);
            float dist = MathF.Max(24f, Vector2.Distance(caster.Position, dest));
            float volleySpeed = Speed * 1.15f;

            var pp = ProjectileParams.Linear(radius: 52f, level: 0, destroyOnHit: true, dieWithSource: false);
            pp.StopOnTerrain = false;
            pp.CanHitWards = true;
            pp.CollisionRadius = 36f;

            float duration = volleySpeed > 1e-3f ? dist / volleySpeed + 0.05f : 0.20f;
            var proj = sim.LaunchProjectile(caster, this, dir, volleySpeed, dist, duration, pp);
            if (proj != null)
                proj.Variant = VariantAirVolley;

            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position, secondaryId: CueDaggerThrow);

            return true;
        }

        internal int LaunchAirVolley(Simulation sim, Unit caster, Vector2 center)
        {
            if (sim == null || caster == null || !caster.IsAlive || caster.IsDisarmed)
                return 0;

            int cap = EffectiveMaxCharges(caster);
            int count = sim.Wtf ? cap : Charges;
            if (count <= 0) return 0;

            if (!Simulation.IsFinite(center))
                center = caster.Position;
            var baseDir = Simulation.SafeDirection(caster.Position, center, caster.Facing, out _);
            float baseAngle = MathF.Atan2(baseDir.Y, baseDir.X);

            int launched = 0;
            for (int i = 0; i < count; i++)
            {
                if (!LaunchAirVolleyDagger(sim, caster, center, i, count, baseAngle))
                    break;
                launched++;
            }
            return launched;
        }

        internal void ScatterRingFromAoER(Simulation sim, Unit caster, Vector2 center, float radius, int count)
        {
            if (sim == null || caster == null || !caster.IsAlive || count <= 0 || radius <= 1f)
                return;
            if (!Simulation.IsFinite(center))
                center = caster.Position;

            var fwd = Simulation.SafeForward(caster);
            float baseAngle = MathF.Atan2(fwd.Y, fwd.X);
            float throwSpeed = Speed * 1.15f;

            var pp = ProjectileParams.Linear(radius: 52f, level: 0, destroyOnHit: false, dieWithSource: false);
            pp.HitUnits = false;
            pp.CollideWithAttacks = false;
            pp.StopOnTerrain = false;
            pp.StopOnProps = false;
            pp.CanHitWards = false;
            pp.CollisionRadius = 0f;

            bool launchedAny = false;
            for (int i = 0; i < count; i++)
            {
                float ang = baseAngle + i * (MathF.PI * 2f / count);
                var rayDir = new Vector2(MathF.Cos(ang), MathF.Sin(ang));
                var rawDest = center + rayDir * radius;
                Vector2 dest = sim.Nav != null && sim.Nav.IsLoaded
                    ? (sim.Nav.TraceSegment(center, rawDest, out var hit) ? rawDest : hit)
                    : rawDest;
                var dir = Simulation.SafeDirection(center, dest, rayDir, out double distD);
                float dist = MathF.Max(4f, (float)distD);
                float duration = throwSpeed > 1e-3f ? dist / throwSpeed + 0.05f : 0.20f;
                var proj = sim.LaunchProjectile(caster, this, dir, throwSpeed, dist, duration, pp, origin: center);
                if (proj != null)
                {
                    proj.Variant = VariantAoERRing;
                    launchedAny = true;
                }
            }

            if (launchedAny)
            {
                int idx = caster.abilities.IndexOf(this);
                if (idx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: center, secondaryId: CueDaggerThrow);
            }
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            float raw = (attacker?.Agility ?? 0f) * HitAgiMult * (projectile?.DamageScale ?? 1f);
            return sim.EstimateHitDamage(attacker, target, raw, magical: false);
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (sim == null || source == null || target == null) return;
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);

            if (target.Kind == UnitKind.Ward)
            {
                sim.DamageWardHit(attacker, target);
            }
            else if (sim.IsAuthority && attacker != null)
            {
                float raw = attacker.Agility * HitAgiMult * (projectile?.DamageScale ?? 1f);
                var prevSource = sim.activeDamageSource;
                sim.activeDamageSource = DamageSourceKind.BasicAttack;
                try { sim.ApplyDamage(attacker, target, raw, isDirect: true); }
                finally { sim.activeDamageSource = prevSource; }

                if (!target.IsAlive && attacker.AttackWardId == target.Id)
                    attacker.AttackWardId = -1;
            }

            if (projectile == null || !projectile.Parried)
                PlantDagger(sim, source, target.Position);
        }

        protected internal override bool OnProjectileTerrainHit(Simulation sim, Unit source, Projectile projectile, Vector2 hitPos, Vector2 hitNormal)
        {
            if (sim != null && source != null && (projectile == null || !projectile.Parried))
            {
                var normal = hitNormal.LengthSquared() > 1e-6f
                    ? Vector2.Normalize(hitNormal)
                    : -(projectile?.Direction ?? Simulation.SafeForward(source));
                PlantDagger(sim, source, hitPos + normal * 16f);
            }
            return false;
        }

        protected internal override void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason)
        {
            if (sim == null || source == null || projectile == null || projectile.Parried) return;
            if (reason == ProjectileEnd.Distance || reason == ProjectileEnd.Duration)
                PlantDagger(sim, source, projectile.Position);
        }

        void PlantDagger(Simulation sim, Unit caster, Vector2 pos)
        {
            if (sim == null || caster == null || !Simulation.IsFinite(pos)) return;

            if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.IsWalkablePoint(pos.X, pos.Y))
            {
                byte zone = sim.Nav.ZoneId(caster.Position.X, caster.Position.Y);
                var nearest = sim.Nav.NearestFree(pos, zone);
                if (Vector2.DistanceSquared(pos, nearest) > 64f * 64f
                    || sim.Nav.ZoneId(pos.X, pos.Y) == MapNavGrid.ZoneOutside)
                    pos = nearest;
            }

            int maxCount = Math.Max(1, EffectiveMaxCharges(caster));
            while (daggers.Count >= maxCount)
                daggers.RemoveAt(0);

            bool linked = false;
            for (int i = 0; i < daggers.Count; i++)
            {
                if (CanLinkDaggers(sim, daggers[i].Position, pos))
                {
                    linked = true;
                    break;
                }
            }

            float lifetime = MathF.Max(0.5f, Lifetime);
            daggers.Add(new PlantedDagger
            {
                Position = pos,
                Remaining = lifetime,
                TotalDuration = lifetime,
                Seq = ++nextDaggerSeq,
            });
            linksDirty = true;

            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0)
            {
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: pos, secondaryId: CueDaggerPlant);
                if (linked)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: pos, secondaryId: CueWireLink);
            }

            ElectrifyConductivePropsNearPoint(sim, caster, pos, NodeRadius);
        }

        // ── Stepping & Wire Hazards ──────────────────────────────────────────

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            int maxCharges = EffectiveMaxCharges(caster);
            float restoreTime = EffectiveChargeRestoreTime(caster);
            if (sim.Wtf)
            {
                Charges = maxCharges;
                ChargeRestoreRemaining = 0f;
            }
            else if (Charges > maxCharges)
            {
                Charges = maxCharges;
                ChargeRestoreRemaining = 0f;
            }
            else if (Charges < maxCharges)
            {
                if (ChargeRestoreRemaining <= 0f)
                    ChargeRestoreRemaining = restoreTime * caster.CooldownMultiplier;
                ChargeRestoreRemaining -= cdDt;
                if (ChargeRestoreRemaining <= 1e-4f)
                {
                    Charges++;
                    ChargeRestoreRemaining = Charges < maxCharges
                        ? restoreTime * caster.CooldownMultiplier
                        : 0f;
                }
            }
            else if (ChargeRestoreRemaining > 0f)
            {
                ChargeRestoreRemaining = 0f;
            }

            if (PendingGroundThrow)
            {
                if (!caster.IsAlive || caster.IsDisarmed || Simulation.IsEffectivelyStunned(caster)
                    || caster.Casting != null || caster.Dash != null || caster.HasActionBlocker
                    || sim.Rounds.InBuyPhase || !HasGroundAttackReady(sim, caster))
                {
                    ClearPendingThrow();
                }
                else
                {
                    float prevRemain = ThrowSwingRemaining;
                    ThrowSwingRemaining = MathF.Max(0f, ThrowSwingRemaining - dt);
                    if (prevRemain > AttackPoint + 1e-4f && ThrowSwingRemaining <= AttackPoint + 1e-4f)
                        caster.LastAttackTick = sim.Tick;
                    if (ThrowSwingRemaining <= 1e-4f)
                    {
                        var dest = PendingThrowPoint;
                        ClearPendingThrow();
                        caster.WardAttackCooldown = MathF.Max(0f, AttackInterval - AttackPoint);
                        LaunchDaggerProjectile(sim, caster, dest);
                    }
                }
            }

            StepPlantedDaggers(sim, caster, dt);
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt)
        {
            ClearPendingThrow();
            StepPlantedDaggers(sim, caster, dt);
        }

        void StepPlantedDaggers(Simulation sim, Unit caster, float dt)
        {
            if (SelfSurgeCooldown > 0f)
                SelfSurgeCooldown = MathF.Max(0f, SelfSurgeCooldown - dt);
            if (daggers.Count == 0) return;

            int abIdx = sim != null && caster != null ? caster.abilities.IndexOf(this) : -1;
            for (int i = daggers.Count - 1; i >= 0; i--)
            {
                var d = daggers[i];
                var prevPos = d.Position;
                bool prevGrounded = d.Height < 95f && d.LaunchDuration <= 1e-4f;
                if (d.LaunchDuration > 1e-4f)
                {
                    d.LaunchElapsed += dt;
                    float u = Math.Clamp(d.LaunchElapsed / d.LaunchDuration, 0f, 1f);
                    d.Position = Vector2.Lerp(d.LaunchStart, d.LaunchEnd, u);
                    float easeOut = 1f - (1f - u) * (1f - u);
                    d.Height = d.LaunchStartHeight + (d.LaunchTargetHeight - d.LaunchStartHeight) * easeOut + 90f * 4f * u * (1f - u);
                    if (u >= 1f)
                    {
                        d.LaunchDuration = 0f;
                        d.LaunchElapsed = 0f;
                        d.Position = d.LaunchEnd;
                        d.Height = d.LaunchTargetHeight;
                        d.HoverRemaining = HeiTalents.DaggerAirHoverDuration;
                        if (abIdx >= 0)
                            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abIdx, position: d.Position, secondaryId: CueDaggerAirHover);
                    }
                }
                else if (d.HoverRemaining > 1e-4f)
                {
                    d.HoverRemaining = MathF.Max(0f, d.HoverRemaining - dt);
                    d.Height = MathF.Max(d.LaunchTargetHeight, HeiTalents.DaggerAirHoverHeight);
                    d.Remaining = MathF.Max(d.Remaining, d.HoverRemaining + 0.5f);
                }
                else if (d.Height > 0.5f)
                {
                    d.Height = MathF.Max(0f, d.Height - HeiTalents.DaggerAirFallSpeed * dt);
                    if (d.Height <= 0.5f)
                    {
                        d.Height = 0f;
                        d.LaunchStartHeight = 0f;
                        d.LaunchTargetHeight = 0f;
                        d.LaunchStart = default;
                        d.LaunchEnd = default;
                        if (abIdx >= 0)
                            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abIdx, position: d.Position, secondaryId: CueDaggerPlant);
                    }
                }

                d.Remaining -= dt;
                if (d.Remaining <= 1e-4f)
                {
                    daggers.RemoveAt(i);
                    linksDirty = true;
                }
                else
                {
                    bool nowGrounded = d.Height < 95f && d.LaunchDuration <= 1e-4f;
                    if (d.Position != prevPos || nowGrounded != prevGrounded)
                        linksDirty = true;
                    daggers[i] = d;
                }
            }

            if (sim == null || caster == null || sim.Rounds.InBuyPhase || daggers.Count == 0)
                return;

            if (!sim.IsAuthority)
                return;

            ElectrifyConductivePropsFromNetwork(sim, caster);

            float nodeRadiusSq = NodeRadius * NodeRadius;
            if (caster.IsAlive && !caster.IsHiddenFromMap && SelfSurgeCooldown <= 1e-4f && sim.UnitHeight(caster) < 95f
                && TryFindTouchingNetworkPoint(sim, caster.Position, nodeRadiusSq, out var sparkPos))
            {
                SelfSurgeCooldown = HeiTalents.ElectricPropSurgeIcd;
                HeiD.Of(caster)?.OnElectrifiedPropShock(sim, caster, -1, sparkPos);
                if (abIdx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abIdx, position: sparkPos, secondaryId: CueDaggerSelfSurge);
            }

            var units = sim.Units;
            for (int uIdx = 0; uIdx < units.Count; uIdx++)
            {
                var u = units[uIdx];
                if (u == null || !u.IsAlive || u.IsHiddenFromMap || u.IgnoresGroundObjectTriggers)
                    continue;
                bool validKind = u.Kind == UnitKind.Hero
                    || (u.Kind == UnitKind.Master && (u.MasterState == MasterState.Active || u.MasterState == MasterState.LenLastStand));
                if (!validKind) continue;
                if (sim.UnitHeight(u) >= 95f) continue;

                if (!IsTouchingNetwork(sim, u.Position, nodeRadiusSq))
                    continue;
                if (!sim.CanHitEnemy(caster, u, isDirect: false))
                    continue;

                var mod = sim.ApplyModifier<HeiDaggerWireSlowModifier>(u, caster, WireSlowDuration, isDirect: false);
                if (mod == null) continue;
                mod.TotalDuration = WireSlowDuration;
                mod.SlowPercent = WireSlowPercent;

                if (mod.ShockCooldownRemaining <= 1e-4f)
                {
                    mod.ShockCooldownRemaining = WireShockInterval;
                    float rawDmg = RawWireShockDamage(caster);
                    float dealt = 0f;
                    if (rawDmg > 0f)
                    {
                        var prevSource = sim.activeDamageSource;
                        sim.activeDamageSource = DamageSourceKind.Ability;
                        try { dealt = sim.ApplyMagicalDamage(caster, u, rawDmg, isDirect: false, breaksInvisibility: false); }
                        finally { sim.activeDamageSource = prevSource; }
                    }
                    if ((dealt > 0f || rawDmg <= 0f) && abIdx >= 0)
                        sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abIdx, position: u.Position, secondaryId: CueDaggerShock);
                }
            }
        }

        static Vector2 ClosestPointOnSegment(Vector2 point, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float lenSq = ab.LengthSquared();
            if (lenSq <= 1e-6f) return a;
            float t = Math.Clamp(Vector2.Dot(point - a, ab) / lenSq, 0f, 1f);
            return a + ab * t;
        }

        void EnsureLinkCache(Simulation sim)
        {
            var nav = sim?.Nav;
            bool navLoaded = nav != null && nav.IsLoaded;
            if (!linksDirty && cachedNav == nav && cachedNavLoaded == navLoaded && cachedMaxLinkRange == MaxLinkRange)
                return;

            linksDirty = false;
            cachedNav = nav;
            cachedNavLoaded = navLoaded;
            cachedMaxLinkRange = MaxLinkRange;

            linkedPairs.Clear();
            groundedLinkedPairs.Clear();
            cachedGroundedCount = 0;

            float aMinX = float.PositiveInfinity, aMaxX = float.NegativeInfinity;
            float aMinY = float.PositiveInfinity, aMaxY = float.NegativeInfinity;
            float lMinX = float.PositiveInfinity, lMaxX = float.NegativeInfinity;
            float lMinY = float.PositiveInfinity, lMaxY = float.NegativeInfinity;
            float gMinX = float.PositiveInfinity, gMaxX = float.NegativeInfinity;
            float gMinY = float.PositiveInfinity, gMaxY = float.NegativeInfinity;
            float glMinX = float.PositiveInfinity, glMaxX = float.NegativeInfinity;
            float glMinY = float.PositiveInfinity, glMaxY = float.NegativeInfinity;

            int count = daggers.Count;
            if (count > 0)
            {
                if (cachedDaggerZones.Length < count)
                    cachedDaggerZones = new byte[Math.Max(count, cachedDaggerZones.Length * 2)];

                for (int i = 0; i < count; i++)
                {
                    var d = daggers[i];
                    var p = d.Position;
                    if (p.X < aMinX) aMinX = p.X;
                    if (p.X > aMaxX) aMaxX = p.X;
                    if (p.Y < aMinY) aMinY = p.Y;
                    if (p.Y > aMaxY) aMaxY = p.Y;

                    if (navLoaded)
                        cachedDaggerZones[i] = nav.ZoneId(p.X, p.Y);

                    if (d.Height < 95f && d.LaunchDuration <= 1e-4f)
                    {
                        cachedGroundedCount++;
                        if (p.X < gMinX) gMinX = p.X;
                        if (p.X > gMaxX) gMaxX = p.X;
                        if (p.Y < gMinY) gMinY = p.Y;
                        if (p.Y > gMaxY) gMaxY = p.Y;
                    }
                }

                if (count >= 2)
                {
                    float maxRSq = MaxLinkRange * MaxLinkRange;
                    for (int i = 0; i < count; i++)
                    {
                        var di = daggers[i];
                        var a = di.Position;
                        bool gi = di.Height < 95f && di.LaunchDuration <= 1e-4f;
                        byte zi = navLoaded ? cachedDaggerZones[i] : (byte)0;
                        for (int j = i + 1; j < count; j++)
                        {
                            if (navLoaded && zi != cachedDaggerZones[j]) continue;
                            var dj = daggers[j];
                            var b = dj.Position;
                            if (Vector2.DistanceSquared(a, b) > maxRSq) continue;

                            linkedPairs.Add((i, j));
                            float pMinX = MathF.Min(a.X, b.X);
                            float pMaxX = MathF.Max(a.X, b.X);
                            float pMinY = MathF.Min(a.Y, b.Y);
                            float pMaxY = MathF.Max(a.Y, b.Y);
                            if (pMinX < lMinX) lMinX = pMinX;
                            if (pMaxX > lMaxX) lMaxX = pMaxX;
                            if (pMinY < lMinY) lMinY = pMinY;
                            if (pMaxY > lMaxY) lMaxY = pMaxY;

                            if (gi && dj.Height < 95f && dj.LaunchDuration <= 1e-4f)
                            {
                                groundedLinkedPairs.Add((i, j));
                                if (pMinX < glMinX) glMinX = pMinX;
                                if (pMaxX > glMaxX) glMaxX = pMaxX;
                                if (pMinY < glMinY) glMinY = pMinY;
                                if (pMaxY > glMaxY) glMaxY = pMaxY;
                            }
                        }
                    }
                }
            }

            allMinX = aMinX; allMaxX = aMaxX; allMinY = aMinY; allMaxY = aMaxY;
            linkedMinX = lMinX; linkedMaxX = lMaxX; linkedMinY = lMinY; linkedMaxY = lMaxY;
            groundedMinX = gMinX; groundedMaxX = gMaxX; groundedMinY = gMinY; groundedMaxY = gMaxY;
            groundedLinkedMinX = glMinX; groundedLinkedMaxX = glMaxX; groundedLinkedMinY = glMinY; groundedLinkedMaxY = glMaxY;
        }

        bool TryFindTouchingNetworkPoint(Simulation sim, Vector2 pos, float nodeRadiusSq, out Vector2 closestPoint)
        {
            int count = daggers.Count;
            closestPoint = default;
            if (count == 0) return false;
            EnsureLinkCache(sim);

            float maxPad = MathF.Max(NodeRadius, WireTouchRadius) + BoundsEpsilon;
            if (!(pos.X >= allMinX - maxPad && pos.X <= allMaxX + maxPad
                && pos.Y >= allMinY - maxPad && pos.Y <= allMaxY + maxPad))
                return false;

            float bestDistSq = float.PositiveInfinity;
            bool hit = false;

            float nodePad = NodeRadius + BoundsEpsilon;
            if (pos.X >= allMinX - nodePad && pos.X <= allMaxX + nodePad
                && pos.Y >= allMinY - nodePad && pos.Y <= allMaxY + nodePad)
            {
                for (int i = 0; i < count; i++)
                {
                    var p = daggers[i].Position;
                    float dSq = Vector2.DistanceSquared(pos, p);
                    if (dSq <= nodeRadiusSq && dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        closestPoint = p;
                        hit = true;
                    }
                }
            }
            if (linkedPairs.Count > 0)
            {
                float wirePad = WireTouchRadius + BoundsEpsilon;
                if (pos.X >= linkedMinX - wirePad && pos.X <= linkedMaxX + wirePad
                    && pos.Y >= linkedMinY - wirePad && pos.Y <= linkedMaxY + wirePad)
                {
                    float wireRadiusSq = WireTouchRadius * WireTouchRadius;
                    for (int k = 0; k < linkedPairs.Count; k++)
                    {
                        var pair = linkedPairs[k];
                        var a = daggers[pair.i].Position;
                        var b = daggers[pair.j].Position;
                        var pt = ClosestPointOnSegment(pos, a, b);
                        float dSq = Vector2.DistanceSquared(pos, pt);
                        if (dSq <= wireRadiusSq && dSq < bestDistSq)
                        {
                            bestDistSq = dSq;
                            closestPoint = pt;
                            hit = true;
                        }
                    }
                }
            }
            return hit;
        }

        bool IsTouchingNetwork(Simulation sim, Vector2 pos, float nodeRadiusSq) =>
            TryFindTouchingNetworkPoint(sim, pos, nodeRadiusSq, out _);

        // ── Lifecycle & Snapshot State ───────────────────────────────────────

        void ClearPendingThrow()
        {
            PendingGroundThrow = false;
            PendingThrowPoint = default;
            ThrowSwingRemaining = 0f;
        }

        internal void OnTalentsChanged(Unit caster, int unlockedNode)
        {
            int cap = EffectiveMaxCharges(caster);
            if (unlockedNode == HeiTalents.DaggerNetwork)
            {
                Charges = Math.Min(cap, Charges + HeiTalents.DaggerTalentBonusCharges);
                if (Charges >= cap) ChargeRestoreRemaining = 0f;
            }
            else
            {
                Charges = Math.Min(Charges, cap);
                while (daggers.Count > cap)
                {
                    daggers.RemoveAt(0);
                    linksDirty = true;
                }
                if (Charges >= cap) ChargeRestoreRemaining = 0f;
            }
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) => ClearPendingThrow();
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ClearPendingThrow();
        internal override void CancelActive(Simulation sim, Unit caster) => ClearPendingThrow();

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            ClearPendingThrow();
            daggers.Clear();
            linksDirty = true;
            Charges = EffectiveMaxCharges(caster);
            ChargeRestoreRemaining = 0f;
            SelfSurgeCooldown = 0f;
            nextDaggerSeq = 0;
            lastStaticPropScanTick = long.MinValue;
            lastStaticPropDynCount = -1;
        }

        internal override void ResetSnapshotState()
        {
            Charges = MaxCharges;
            ChargeRestoreRemaining = 0f;
            SelfSurgeCooldown = 0f;
            ClearPendingThrow();
            daggers.Clear();
            linksDirty = true;
            nextDaggerSeq = 0;
            lastStaticPropScanTick = long.MinValue;
            lastStaticPropDynCount = -1;
        }

        internal override void WriteState(BinaryWriter w)
        {
            int maxAllowed = Math.Max(1, MaxCharges + HeiTalents.DaggerTalentBonusCharges);
            w.Write((byte)Math.Clamp(Charges, 0, maxAllowed));
            w.Write(ChargeRestoreRemaining);
            w.Write(SelfSurgeCooldown);
            w.Write(PendingGroundThrow);
            if (PendingGroundThrow)
            {
                w.Write(PendingThrowPoint.X);
                w.Write(PendingThrowPoint.Y);
                w.Write(ThrowSwingRemaining);
            }
            w.Write(nextDaggerSeq);
            int count = Math.Min(daggers.Count, maxAllowed);
            w.Write((byte)count);
            for (int i = 0; i < count; i++)
            {
                var d = daggers[i];
                w.Write(d.Position.X);
                w.Write(d.Position.Y);
                w.Write(d.Remaining);
                w.Write(d.TotalDuration);
                w.Write(d.Seq);
                bool hasAir = d.Height > 0.5f || d.HoverRemaining > 1e-4f || d.LaunchDuration > 1e-4f;
                w.Write(hasAir);
                if (hasAir)
                {
                    w.Write(d.Height);
                    w.Write(d.HoverRemaining);
                    w.Write(d.LaunchDuration);
                    w.Write(d.LaunchElapsed);
                    w.Write(d.LaunchStart.X);
                    w.Write(d.LaunchStart.Y);
                    w.Write(d.LaunchEnd.X);
                    w.Write(d.LaunchEnd.Y);
                    w.Write(d.LaunchStartHeight);
                    w.Write(d.LaunchTargetHeight);
                }
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            int charges = r.ReadByte();
            float restoreRem = r.ReadSingle();
            float selfSurgeCd = r.ReadSingle();
            bool pending = r.ReadBoolean();
            Vector2 pendingPoint = default;
            float swingRem = 0f;
            if (pending)
            {
                pendingPoint = new Vector2(r.ReadSingle(), r.ReadSingle());
                swingRem = r.ReadSingle();
            }
            int seq = r.ReadInt32();
            int count = r.ReadByte();

            int maxAllowed = Math.Max(1, MaxCharges + HeiTalents.DaggerTalentBonusCharges);
            if (charges > maxAllowed
                || !(restoreRem >= 0f && restoreRem <= 120f)
                || !(selfSurgeCd >= 0f && selfSurgeCd <= 30f)
                || seq < 0
                || count > maxAllowed
                || (pending && (!Simulation.IsFinite(pendingPoint) || !(swingRem >= 0f && swingRem <= 10f))))
            {
                throw new InvalidDataException("Bad HeiDaggerNetwork snapshot state.");
            }

            daggers.Clear();
            linksDirty = true;
            for (int i = 0; i < count; i++)
            {
                var pos = new Vector2(r.ReadSingle(), r.ReadSingle());
                float rem = r.ReadSingle();
                float total = r.ReadSingle();
                int dSeq = r.ReadInt32();
                bool hasAir = r.ReadBoolean();
                float height = 0f, hoverRem = 0f, launchDur = 0f, launchElapsed = 0f, launchStartH = 0f, launchTargetH = 0f;
                Vector2 launchStart = default, launchEnd = default;
                if (hasAir)
                {
                    height = r.ReadSingle();
                    hoverRem = r.ReadSingle();
                    launchDur = r.ReadSingle();
                    launchElapsed = r.ReadSingle();
                    launchStart = new Vector2(r.ReadSingle(), r.ReadSingle());
                    launchEnd = new Vector2(r.ReadSingle(), r.ReadSingle());
                    launchStartH = r.ReadSingle();
                    launchTargetH = r.ReadSingle();
                }
                if (!Simulation.IsFinite(pos)
                    || !(rem >= 0f && rem <= 120f)
                    || !(total > 0f && total <= 120f)
                    || dSeq < 0
                    || (hasAir && (!(height >= 0f && height <= 3000f)
                        || !(hoverRem >= 0f && hoverRem <= 30f)
                        || !(launchDur >= 0f && launchDur <= 10f)
                        || !(launchElapsed >= 0f && launchElapsed <= 10f)
                        || !Simulation.IsFinite(launchStart)
                        || !Simulation.IsFinite(launchEnd)
                        || !(launchStartH >= 0f && launchStartH <= 3000f)
                        || !(launchTargetH >= 0f && launchTargetH <= 3000f))))
                {
                    daggers.Clear();
                    throw new InvalidDataException("Bad HeiDaggerNetwork planted dagger state.");
                }
                daggers.Add(new PlantedDagger
                {
                    Position = pos,
                    Remaining = rem,
                    TotalDuration = total,
                    Seq = dSeq,
                    Height = height,
                    HoverRemaining = hoverRem,
                    LaunchDuration = launchDur,
                    LaunchElapsed = launchElapsed,
                    LaunchStart = launchStart,
                    LaunchEnd = launchEnd,
                    LaunchStartHeight = launchStartH,
                    LaunchTargetHeight = launchTargetH,
                });
            }

            Charges = charges;
            ChargeRestoreRemaining = restoreRem;
            SelfSurgeCooldown = selfSurgeCd;
            PendingGroundThrow = pending;
            PendingThrowPoint = pendingPoint;
            ThrowSwingRemaining = swingRem;
            nextDaggerSeq = seq;
            lastStaticPropScanTick = long.MinValue;
            lastStaticPropDynCount = -1;
        }
    }
}
