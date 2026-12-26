using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum RyougiShikiEPhase : byte
    {
        None = 0,
        Backhop = 1,
        FallingInterrupted = 2,
    }

    /// <summary>
    /// Ryougi Shiki E (<c>ryougi_shiki_e</c>): Shoichi-style backhop knife throw.
    /// Immediately hops backwards away from the aim direction and throws a fast linear knife forward mid-jump.
    /// Spawns a ground knife behind the hit target ONLY when the thrown knife connects with an enemy.
    /// </summary>
    public sealed class RyougiShikiE : Ability
    {
        public const string Name = "ryougi_shiki_e";

        const float InterruptedFallDuration = 0.14f;
        const float TakeoffLiftHeight = 8f;

        public int CombatLevel { get; set; } = 1;
        public float Range { get; set; } = 760f;
        public float Speed { get; set; } = 2000f;
        public float HitRadius { get; set; } = 52f;
        public float DamageAgiMult { get; set; } = 1.55f;
        public float BackhopDistance { get; set; } = 240f;
        public float BackhopDuration { get; set; } = 0.35f;
        public float BackhopHeight { get; set; } = 56f;
        public float BackhopThrowTime { get; set; } = 0.10f;
        public float KnifeDropOffset { get; set; } = 75f;

        // Snapshot-serialized runtime state
        public RyougiShikiEPhase Phase { get; internal set; }
        public float Timer { get; internal set; }
        public Vector2 AimDir { get; internal set; } = Vector2.UnitX;
        public Vector2 HopStartPos { get; internal set; }
        public Vector2 HopEndPos { get; internal set; }
        public float CasterHeight { get; internal set; }
        public float FallStartHeight { get; internal set; }
        public bool KnifeThrown { get; internal set; }
        public bool IsHopping { get; internal set; }

        public static RyougiShikiE Of(Unit unit) => unit?.FindAbility<RyougiShikiE>();

        public static RyougiShikiE FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            float backhopDur = Math.Max(0.08f, Kv1.Float(v, "backhop_duration", 0.35f));
            return new RyougiShikiE
            {
                CombatLevel = Math.Max(1, (int)MathF.Round(Kv1.Float(kv, "CombatLevel", 1f))),
                CastTime = Math.Max(0f, Kv1.Float(v, "custom_cast_time", 0f)),
                Cooldown = Math.Max(0.5f, Kv1.Float(v, "custom_cooldown", 8.5f)),
                Range = Math.Max(150f, Kv1.Float(v, "range", 760f)),
                Speed = Math.Max(300f, Kv1.Float(v, "speed", 2000f)),
                HitRadius = Math.Max(16f, Kv1.Float(v, "hit_radius", 52f)),
                DamageAgiMult = Math.Max(0f, Kv1.Float(v, "damage_agi_mult", 1.55f)),
                BackhopDistance = Math.Max(0f, Kv1.Float(v, "backhop_distance", 240f)),
                BackhopDuration = backhopDur,
                BackhopHeight = Math.Max(0f, Kv1.Float(v, "backhop_height", 56f)),
                BackhopThrowTime = Math.Clamp(Kv1.Float(v, "backhop_throw_time", 0.10f), 0f, backhopDur),
                KnifeDropOffset = Math.Max(0f, Kv1.Float(v, "knife_drop_offset", 75f)),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => Range;
        public override bool AimOnHudClick => true;
        internal override bool PreservesAirArcOnWallHit => true;
        internal override bool AffectsUnitHeight => true;

        protected internal override bool CanCast(Simulation sim, Unit caster) => Phase == RyougiShikiEPhase.None;

        internal override bool BlocksActions(Unit caster) => Phase == RyougiShikiEPhase.Backhop;

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit) =>
            unit == owner && (Phase == RyougiShikiEPhase.Backhop || Phase == RyougiShikiEPhase.FallingInterrupted)
                ? Math.Max(0f, CasterHeight)
                : 0f;

        public float RawDamage(Unit caster) => (caster?.Agility ?? 0f) * DamageAgiMult;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            caster.MoveTarget = null;

            bool hasHostileKb = caster.Knockback != null && caster.Knockback.ClockOwnerId != caster.Id;
            bool hop = !caster.IsRooted && !hasHostileKb && BackhopDistance > 0.5f;

            var startPos = caster.Position;
            var endPos = startPos;
            if (hop)
            {
                if (caster.Knockback != null && caster.Knockback.ClockOwnerId == caster.Id)
                    caster.Knockback = null;

                var rawEnd = startPos - dir * BackhopDistance;
                if (sim.Nav != null && sim.Nav.IsLoaded)
                {
                    if (!sim.Nav.TraceDashSegment(startPos, rawEnd, out var safe))
                        rawEnd = safe;
                    rawEnd = sim.SettleOnNav(rawEnd);
                }
                if (Vector2.DistanceSquared(startPos, rawEnd) > 1e-6f
                    && sim.TraceDynamicObstacleSegment(caster, startPos, rawEnd, Simulation.HullRadius * 0.65f, out var obsSafe, out _))
                {
                    rawEnd = sim.Nav != null && sim.Nav.IsLoaded ? sim.SettleOnNav(obsSafe) : obsSafe;
                }
                endPos = rawEnd;
            }

            Phase = RyougiShikiEPhase.Backhop;
            Timer = 0f;
            AimDir = dir;
            HopStartPos = startPos;
            HopEndPos = endPos;
            IsHopping = hop;
            CasterHeight = hop ? Math.Min(TakeoffLiftHeight, BackhopHeight) : 0f;
            FallStartHeight = 0f;
            KnifeThrown = false;

            EmitCue(sim, caster, RyougiShikiCues.EBackhop, caster.Position);

            if (BackhopThrowTime <= 0f)
            {
                KnifeThrown = true;
                LaunchKnife(sim, caster);
                if (!hop)
                    ResetState();
            }
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (Phase == RyougiShikiEPhase.None || !(dt > 0f)) return;

            if (Phase == RyougiShikiEPhase.Backhop)
            {
                Timer += dt;
                float dur = Math.Max(0.05f, BackhopDuration);
                float throwTime = Math.Clamp(BackhopThrowTime, 0f, dur);

                if (IsHopping)
                {
                    float u = Math.Clamp(Timer / dur, 0f, 1f);
                    // Snappy spring takeoff with controlled athletic deceleration into landing.
                    float horizU = 1f - (1f - u) * (1f - u);
                    if (!caster.IsRooted)
                    {
                        var desired = HopStartPos + (HopEndPos - HopStartPos) * horizU;
                        if (Vector2.DistanceSquared(caster.Position, desired) > 1e-6f
                            && sim.TraceDynamicObstacleSegment(caster, caster.Position, desired, Simulation.HullRadius * 0.65f, out var obsSafe, out _))
                        {
                            desired = obsSafe;
                            HopEndPos = obsSafe;
                        }
                        caster.Position = sim.Nav != null && sim.Nav.IsLoaded ? sim.SettleOnNav(desired) : desired;
                    }
                    float arc = 4f * u * (1f - u);
                    float liftStart = (1f - u) * (1f - u) * Math.Min(TakeoffLiftHeight, BackhopHeight);
                    CasterHeight = Math.Max(0f, BackhopHeight * arc + liftStart);
                }

                Simulation.Face(caster, AimDir, instant: true);

                if (!KnifeThrown && Timer >= throwTime)
                {
                    KnifeThrown = true;
                    LaunchKnife(sim, caster);
                    if (!IsHopping)
                    {
                        ResetState();
                        return;
                    }
                }

                if (Timer >= dur)
                {
                    if (!KnifeThrown)
                    {
                        KnifeThrown = true;
                        LaunchKnife(sim, caster);
                    }
                    ResetState();
                }
                return;
            }

            if (Phase == RyougiShikiEPhase.FallingInterrupted)
            {
                Timer += dt;
                float u = Math.Clamp(Timer / InterruptedFallDuration, 0f, 1f);
                CasterHeight = Math.Max(0f, FallStartHeight * (1f - u * u));
                if (u >= 1f)
                    ResetState();
            }
        }

        void LaunchKnife(Simulation sim, Unit caster)
        {
            // Preserve the aimed forward reach shown by the range indicator even though Ryougi threw mid-backhop.
            float backhopOffset = MathF.Max(0f, Vector2.Dot(HopStartPos - caster.Position, AimDir));
            float totalRange = Range + backhopOffset;
            float dur = Speed > 1f ? totalRange / Speed + 0.10f : 0.5f;
            var pp = ProjectileParams.Linear(radius: HitRadius, level: EffectiveCombatLevel(caster), destroyOnHit: true);
            pp.StopOnTerrain = true;
            pp.StopOnProps = false;

            sim.LaunchProjectile(caster, this, AimDir, Speed, totalRange, dur, pp);
            EmitCue(sim, caster, RyougiShikiCues.EThrow, caster.Position);
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            return sim.EstimateHitDamage(attacker, target, RawDamage(attacker) * projectile.DamageScale, magical: true);
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            float raw = RawDamage(attacker) * projectile.DamageScale;
            float dealt = sim.ApplyMagicalDamage(attacker, target, raw, isDirect: false);

            // Spawn a ground knife behind the hit target ONLY when the throw connects cleanly.
            bool landed = (dealt > 0f && !sim.WasHitIntercepted(attacker, target))
                || (!sim.IsAuthority && !sim.WasHitCountered(attacker, target, dealt));
            if (landed && !projectile.Parried && source != null && source.IsAlive)
            {
                var dropPos = target.Position + projectile.Direction * KnifeDropOffset;
                float angle = MathF.Atan2(projectile.Direction.Y, projectile.Direction.X);
                RyougiShikiD.Of(source)?.SpawnKnife(sim, source, dropPos, angle, armDelay: 0.06f);
                EmitCue(sim, source, RyougiShikiCues.EHit, target.Position);
            }
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (Phase == RyougiShikiEPhase.None) return;
            if (Phase == RyougiShikiEPhase.Backhop && CasterHeight > 1f)
            {
                Phase = RyougiShikiEPhase.FallingInterrupted;
                FallStartHeight = CasterHeight;
                Timer = 0f;
                KnifeThrown = true;
                IsHopping = false;
            }
            else if (Phase != RyougiShikiEPhase.FallingInterrupted)
            {
                ResetState();
            }
        }

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (displaced != owner || source == this || Phase == RyougiShikiEPhase.None) return;
            if (Phase == RyougiShikiEPhase.Backhop && CasterHeight > 1f && owner.Knockback == null)
            {
                Phase = RyougiShikiEPhase.FallingInterrupted;
                FallStartHeight = CasterHeight;
                Timer = 0f;
                KnifeThrown = true;
                IsHopping = false;
            }
            else if (Phase != RyougiShikiEPhase.FallingInterrupted)
            {
                ResetState();
            }
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ResetState();
        internal override void CancelActive(Simulation sim, Unit caster) => ResetState();
        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetState();

        void ResetState()
        {
            Phase = RyougiShikiEPhase.None;
            Timer = 0f;
            AimDir = Vector2.UnitX;
            HopStartPos = default;
            HopEndPos = default;
            CasterHeight = 0f;
            FallStartHeight = 0f;
            KnifeThrown = false;
            IsHopping = false;
        }

        internal override bool HasSnapshotState => Phase != RyougiShikiEPhase.None || CasterHeight > 0f;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Phase);
            w.Write(Timer);
            w.Write(AimDir.X);
            w.Write(AimDir.Y);
            w.Write(HopStartPos.X);
            w.Write(HopStartPos.Y);
            w.Write(HopEndPos.X);
            w.Write(HopEndPos.Y);
            w.Write(CasterHeight);
            w.Write(FallStartHeight);
            w.Write(KnifeThrown);
            w.Write(IsHopping);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte phaseByte = r.ReadByte();
            float timer = r.ReadSingle();
            float ax = r.ReadSingle();
            float ay = r.ReadSingle();
            float hsx = r.ReadSingle();
            float hsy = r.ReadSingle();
            float hex = r.ReadSingle();
            float hey = r.ReadSingle();
            float ch = r.ReadSingle();
            float fh = r.ReadSingle();
            bool thrown = r.ReadBoolean();
            bool hopping = r.ReadBoolean();

            if (phaseByte > (byte)RyougiShikiEPhase.FallingInterrupted
                || !float.IsFinite(timer) || timer < 0f
                || !float.IsFinite(ax) || !float.IsFinite(ay)
                || !float.IsFinite(hsx) || !float.IsFinite(hsy)
                || !float.IsFinite(hex) || !float.IsFinite(hey)
                || !float.IsFinite(ch) || ch < 0f
                || !float.IsFinite(fh) || fh < 0f)
                throw new InvalidDataException("Corrupt RyougiShikiE snapshot state.");

            Phase = (RyougiShikiEPhase)phaseByte;
            Timer = timer;
            AimDir = new Vector2(ax, ay);
            HopStartPos = new Vector2(hsx, hsy);
            HopEndPos = new Vector2(hex, hey);
            CasterHeight = ch;
            FallStartHeight = fh;
            KnifeThrown = thrown;
            IsHopping = hopping;
        }

        internal override void ResetSnapshotState() => ResetState();
    }
}
