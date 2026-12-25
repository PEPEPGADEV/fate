using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public sealed class ZenitsuF : Ability
    {
        public const float ReleaseDuration = 1.5f;
        public float MaxCharge { get; }
        public float MinSpeed { get; }
        public float MaxSpeed { get; }
        public float DamageMultiplier { get; }
        public float MinStun { get; }
        public float MaxStun { get; }
        public float RouteRange { get; }
        public int MaxSegments { get; }
        public Vector2 Origin { get; private set; }
        public Vector2 StrikeOrigin { get; private set; }
        public float ChargeCastDuration { get; private set; }
        public float ReleaseRemaining { get; private set; }
        public bool Releasing => ReleaseRemaining > 0f;
        public long LastReleaseTick { get; private set; } = -1;
        public long LastStrikeTick { get; private set; } = -1;
        public IReadOnlyList<Vector2> Points => points;
        public IReadOnlyList<int> HitTargets => hits;
        public ZenitsuRouteOrder RouteQ { get; internal set; }
        public ZenitsuRouteOrder RouteW { get; internal set; }

        readonly List<Vector2> points = new List<Vector2>();
        readonly List<int> hits = new List<int>();
        readonly float hitRadius, releaseRadius, knockbackDistance, knockbackDuration;
        readonly int level;
        float releaseCharge;

        internal float ReleaseRadius => releaseRadius;
        internal float KnockbackDistance => knockbackDistance;
        internal float KnockbackDuration => knockbackDuration;

        ZenitsuF()
        {
            var data = HeroData.Ability("zenitsu_f");
            var values = Kv1.Block(data, "AbilityValues");
            CastTime = Kv1.Float(values, "custom_cast_time");
            ChargeCastDuration = CastTime;
            Cooldown = Kv1.Float(values, "custom_cooldown");
            MaxCharge = Kv1.Float(values, "charge_duration");
            MinSpeed = Kv1.Float(values, "min_dash_speed");
            MaxSpeed = Kv1.Float(values, "max_dash_speed");
            DamageMultiplier = Kv1.Float(values, "max_damage_multiplier");
            MinStun = Kv1.Float(values, "min_hit_stun_duration");
            MaxStun = Kv1.Float(values, "max_hit_stun_duration");
            hitRadius = Kv1.Float(values, "hit_radius");
            releaseRadius = Kv1.Float(values, "release_radius");
            knockbackDistance = Kv1.Float(values, "release_knockback_distance");
            knockbackDuration = Kv1.Float(values, "release_knockback_duration");
            level = (int)Kv1.Float(data, "CombatLevel");
            RouteRange = HeroData.Value("zenitsu_f_q", "route_range");
            MaxSegments = (int)HeroData.Value("zenitsu_f_q", "max_segments");
        }

        public static ZenitsuF FromData() => new ZenitsuF();
        public static ZenitsuF Of(Unit caster) => caster?.FindAbility<ZenitsuF>();

        public override float EffectiveCooldown(Unit caster)
        {
            float baseCd = ZenitsuTalents.HasTempestWrath(caster)
                ? Math.Max(0f, Cooldown - ZenitsuTalents.TempestFCooldownReduction)
                : Cooldown;
            return baseCd * (caster?.CooldownMultiplier ?? 1f);
        }

        public float EffectiveMaxCharge(Unit caster) => MaxCharge * ZenitsuTalents.ChargeScale(caster);
        public override float CastTimeFor(Unit caster) => EffectiveMaxCharge(caster) + Math.Max(0f, CastTime - MaxCharge);
        public float GatheredCharge(Unit caster) => Math.Clamp(CastTimeFor(caster) - caster.CastRemaining, 0f, EffectiveMaxCharge(caster));
        public int MaxAllowedSegments(Unit caster) => Math.Min(MaxSegments, (int)MathF.Floor(GatheredCharge(caster) / ZenitsuTalents.ChargeScale(caster) + 0.001f));
        protected override float MinCastTime => CastTime - MaxCharge;
        internal override float CastRateMultiplier(Unit caster) => caster.ResourceGainMultiplier * ZenitsuTalents.ManualChargeRateScale(caster);
        internal override bool CancelsOnMoveOrOtherCast => true;
        protected internal override Ability OverrideSlotForm(Simulation sim, Unit caster, Ability slot) =>
            caster.Casting == this ? (RouteQ.CastFrom == slot ? RouteQ : RouteW.CastFrom == slot ? RouteW : null) : null;

        internal override bool IsHiddenSlot(Unit caster) => !ZenitsuTalents.HasRicochetFlash(caster);
        public override bool IsLocked(Simulation sim, Unit caster) => false;
        protected internal override bool CanCast(Simulation sim, Unit caster) => ZenitsuTalents.HasRicochetFlash(caster);

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            points.Clear(); hits.Clear();
            Origin = caster.Position;
            caster.CastRemaining = Math.Max(0f, caster.CastRemaining - (ZenitsuD.Of(caster)?.TakeCharge(EffectiveMaxCharge(caster)) ?? 0f));
            if (caster.CastRemaining <= 1e-4f) { sim.CompleteCast(caster); return; }
            ChargeCastDuration = caster.CastRemaining;
        }

        internal bool RouteOrder(Simulation sim, Unit caster, bool release, Vector2 target)
        {
            if (caster.Casting != this || !caster.IsAlive || caster.IsStunned || !Simulation.IsFinite(target)) return false;
            if (release) { sim.CompleteCast(caster, notifyReaction: true); return true; }
            if (points.Count >= MaxAllowedSegments(caster)) return false;
            var start = points.Count > 0 ? points[points.Count - 1] : Origin;
            if (!Simulation.TryDirection(start, target, out var dir, out double distance) || distance < 16.0) return false;
            if (distance > RouteRange) target = start + dir * RouteRange;
            points.Add(target);
            return true;
        }

        internal void CancelCharge(Simulation sim, Unit caster)
        {
            if (caster.Casting != this) return;
            sim.CancelCast(caster, startCooldown: true);
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            ZenitsuD.Of(caster)?.AddChargeFor(caster, GatheredCharge(caster));
            points.Clear();
        }

        // Hero trait: interrupting Zenitsu's abilities does not put them on cooldown.
        protected internal override void ApplyInterruptCooldown(Simulation sim, Unit caster, bool startCooldown, bool beforeCastStart = false) { }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            releaseCharge = GatheredCharge(caster);
            if (points.Count == 0) return;
            ReleaseRemaining = ReleaseDuration;
            caster.LockRemaining = Math.Max(caster.LockRemaining, ReleaseDuration);
            LastReleaseTick = sim.Tick;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var enemy = units[i];
                if (!sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;
                var delta = sim.SeenPosition(caster, enemy) - caster.Position;
                if (delta.LengthSquared() <= releaseRadius * releaseRadius)
                    sim.ApplyKnockback(enemy, caster, delta, knockbackDistance, knockbackDuration);
            }
        }

        internal void StepRelease(Simulation sim, Unit caster, float dt)
        {
            if (!Releasing) return;
            ReleaseRemaining = Math.Max(0f, ReleaseRemaining - dt);
            if (ReleaseRemaining > 1e-4f) return;
            ReleaseRemaining = 0f;
            if (caster.IsStunned || !caster.IsAlive) { points.Clear(); return; }
            float maxCh = EffectiveMaxCharge(caster);
            float progress = maxCh > 1e-4f ? Math.Clamp(releaseCharge / maxCh, 0f, 1f) : 1f;
            float speed = MinSpeed + (MaxSpeed - MinSpeed) * progress;
            float length = Simulation.RouteLength(caster.Position, points);
            var dash = DashParams.Default(hitRadius);
            dash.Level = Simulation.BoostCombatLevel(caster, level);
            dash.FrontOnly = true;
            dash.Duration = length / speed;
            dash.TerrainMode = ZenitsuTalents.DashTerrainModeFor(caster);
            StrikeOrigin = caster.Position;
            LastStrikeTick = sim.Tick;
            sim.StartDash(caster, this, points.ToArray(), speed, dash);
            points.Clear();
        }

        internal void CancelRelease(Unit caster)
        {
            if (Releasing) caster.LockRemaining = 0f;
            ReleaseRemaining = 0f;
            points.Clear();
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target)
        {
            if (dash == null || MaxSpeed <= MinSpeed) return 0f;
            float progress = Math.Clamp((dash.Speed - MinSpeed) / (MaxSpeed - MinSpeed), 0f, 1f);
            return sim.EstimateHitDamage(caster, target, caster.Agility * DamageMultiplier * progress, magical: !ZenitsuTalents.DealsPureLightning(caster, progress));
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            hits.Add(target.Id);
            float progress = Math.Clamp((caster.Dash.Speed - MinSpeed) / (MaxSpeed - MinSpeed), 0f, 1f);
            float raw = caster.Agility * DamageMultiplier * progress;
            bool pure = ZenitsuTalents.DealsPureLightning(caster, progress);
            float damage = pure ? raw : raw * (1f - target.MagicResistance);
            float hpBefore = target.Health;
            float dealt = pure
                ? sim.ApplyDamage(caster, target, raw)
                : sim.ApplyMagicalDamage(caster, target, raw);
            if (sim.WasHitCountered(caster, target, dealt)) return;
            if (!sim.SurvivedHit(caster, target, hpBefore, damage * caster.OutgoingDamageMultiplier)) return;
            float stun = MinStun + (MaxStun - MinStun) * progress;
            if (stun > 0f) sim.ApplyModifier<StunModifier>(target, caster, stun);
            // Unlike Q/W/E, the Dota F sets marks even below one charge.
            if (!sim.WasHitIntercepted(caster, target))
            {
                var passive = ZenitsuD.Of(caster);
                passive?.MarkTarget(caster, target, passive.MarkMinCharge);
            }
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason) =>
            ZenitsuD.Of(caster)?.FinishDash(sim, caster, reason);

        internal override bool BlocksOrder(Unit caster, Order order) => Releasing;
        internal override bool AllowsOrderBuffering(Unit caster) => caster.Casting != this && !Releasing;
        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt) => StepRelease(sim, caster, dt);
        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (subTick) CancelCharge(sim, caster);
        }
        internal override void CancelActive(Simulation sim, Unit caster) => CancelRelease(caster);
        internal override void OnRoundReset(Simulation sim, Unit caster) { CancelCharge(sim, caster); CancelRelease(caster); }
        internal override void OnOwnerKilled(Simulation sim, Unit caster) { CancelCharge(sim, caster); CancelRelease(caster); }
        public override int BaseCombatLevel => level;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, level);
        public override DamageKind DamageKind => DamageKind.Magical;
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.DashSlash;
        public override DamageKind DamageKindFor(Unit caster) =>
            ZenitsuTalents.HasLightningForm(caster) ? DamageKind.Adaptive : DamageKind.Magical;
        public override float RangeHint => RouteRange;
        public override bool CastCountsUp => true;
        public override float CastFraction(Unit caster)
        {
            float maxCh = EffectiveMaxCharge(caster);
            return maxCh > 0f ? Math.Clamp(GatheredCharge(caster) / maxCh, 0f, 1f) : 0f;
        }
        public override float CastDisplayValue(Unit caster) => GatheredCharge(caster);
        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (caster.Casting == this && ChargeCastDuration > 0f)
            {
                remainingSeconds = Math.Max(0f, caster.CastRemaining);
                return Math.Clamp(remainingSeconds / ChargeCastDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }
        public override (int current, int max) SlotCounter(Unit caster)
        {
            if (caster?.Casting != this) return (0, 0);
            return (points.Count, MaxAllowedSegments(caster));
        }

        internal override bool HasSnapshotState => Origin != default || StrikeOrigin != default
            || ChargeCastDuration != CastTime || ReleaseRemaining != 0f || releaseCharge != 0f
            || LastReleaseTick != -1 || LastStrikeTick != -1 || points.Count != 0 || hits.Count != 0;
        internal override void WriteState(BinaryWriter w) => Write(w);
        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster) => Read(r, sim, caster);
        internal override void ResetSnapshotState()
        {
            Origin = StrikeOrigin = default; ChargeCastDuration = CastTime; ReleaseRemaining = releaseCharge = 0f;
            LastReleaseTick = LastStrikeTick = -1; points.Clear(); hits.Clear();
        }
        internal override void ValidateSnapshotState(Unit caster) => ValidateState(caster);

        internal void Write(BinaryWriter w)
        {
            w.Write(Origin.X); w.Write(Origin.Y); w.Write(StrikeOrigin.X); w.Write(StrikeOrigin.Y);
            w.Write(ChargeCastDuration); w.Write(ReleaseRemaining); w.Write(releaseCharge);
            w.Write(LastReleaseTick); w.Write(LastStrikeTick);
            w.Write(points.Count);
            foreach (var p in points) { w.Write(p.X); w.Write(p.Y); }
            Simulation.WriteTargetIds(w, hits);
        }

        internal void Read(BinaryReader r, Simulation sim, Unit caster)
        {
            Origin = new Vector2(r.ReadSingle(), r.ReadSingle());
            StrikeOrigin = new Vector2(r.ReadSingle(), r.ReadSingle());
            ChargeCastDuration = r.ReadSingle(); ReleaseRemaining = r.ReadSingle(); releaseCharge = r.ReadSingle();
            LastReleaseTick = r.ReadInt64(); LastStrikeTick = r.ReadInt64();
            if (!Simulation.IsFinite(Origin) || !Simulation.IsFinite(StrikeOrigin)
                || !(ChargeCastDuration >= CastTime - MaxCharge && ChargeCastDuration <= CastTime)
                || !(ReleaseRemaining >= 0f && ReleaseRemaining <= ReleaseDuration)
                || !(releaseCharge >= 0f && releaseCharge <= MaxCharge)
                || LastReleaseTick < -1 || LastReleaseTick > sim.Tick || LastStrikeTick < -1 || LastStrikeTick > sim.Tick)
                throw new InvalidDataException("Bad Zenitsu F timing.");
            points.Clear();
            int count = r.ReadInt32();
            if (count < 0 || count > MaxSegments) throw new InvalidDataException("Bad Zenitsu F route count.");
            var previous = Origin;
            for (int i = 0; i < count; i++)
            {
                var p = new Vector2(r.ReadSingle(), r.ReadSingle());
                if (!Simulation.IsFinite(p) || Vector2.Distance(previous, p) > RouteRange + 0.1f)
                    throw new InvalidDataException("Bad Zenitsu F waypoint.");
                points.Add(p); previous = p;
            }
            Simulation.ReadTargetIds(r, sim, hits, forbidId: caster.Id, unique: true, strictLessThanUnitCount: true, errMsg: "Bad Zenitsu F hit.");
        }

        internal void ValidateState(Unit caster)
        {
            if ((caster.Casting == this && (!caster.IsAlive || !(caster.CastRemaining > 0f && caster.CastRemaining <= ChargeCastDuration)))
                || (Releasing && (!caster.IsAlive || caster.Casting != null || caster.Dash != null || caster.LockRemaining <= 0f || points.Count == 0))
                || (points.Count > 0 && caster.Casting != this && !Releasing))
                throw new InvalidDataException("Bad Zenitsu F stage.");
        }
    }

    public sealed class ZenitsuRouteOrder : Ability
    {
        public ZenitsuF Owner { get; }
        public bool IsRelease { get; }
        internal ZenitsuRouteOrder(ZenitsuF owner, bool release) { Owner = owner; IsRelease = release; }
        public override float RangeHint => IsRelease ? 0f : Owner.RouteRange;
        public override bool AimOnHudClick => !IsRelease;
        public override (int current, int max) SlotCounter(Unit caster) => IsRelease ? (0, 0) : Owner.SlotCounter(caster);
        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            handled = Owner.RouteOrder(sim, caster, IsRelease, target.Point);
            return true;
        }
        public override bool CanUseInCurrentState(Simulation sim, Unit caster)
        {
            if (caster.Casting != Owner || !caster.IsAlive || caster.IsStunned) return false;
            if (IsRelease) return Owner.Points.Count > 0;
            var (cur, max) = Owner.SlotCounter(caster);
            return cur < max;
        }
        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) => Owner.RouteOrder(sim, caster, IsRelease, target.Point);
    }
}
