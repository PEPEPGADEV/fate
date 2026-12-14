using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum RicardoWStage : byte
    {
        None = 0,
        Dashing = 1,
        Driving = 2,
    }

    /// <summary>
    /// Ricardo W (ricardo_w — Middle Breakthrough / «Пролом Среднего»): LVL 1 steerable high-speed dash-grab
    /// that catches a hero or active Master and drives them forward across 3 strikes (0.21 / 0.57 / 0.90 s),
    /// finishing with a heavy knockback, move-speed slow, and Bleed. Empowered against marked targets or at 10 stacks
    /// for bonus finisher damage and extended finisher stun.
    /// </summary>
    public sealed class RicardoW : Ability
    {
        public const string Name = "ricardo_w";

        public const int CueDashStart = 1;
        public const int CueGrab = 2;
        public const int CueEmpoweredFinisher = 3;
        public const int CueHitBase = 100; // 100 + hitIndex(0..2)*64 + (victimId & 63)

        static readonly float[] HitTimes = { 0.21f, 0.57f, 0.90f };

        public static float TimeToNextHit(int hitIndex) =>
            hitIndex >= 0 && hitIndex < HitTimes.Length - 1 ? HitTimes[hitIndex + 1] - HitTimes[hitIndex] : 0f;

        public int CombatLevel { get; set; } = 1;
        public float DashDistance { get; private set; } = 680f;
        public float DashSpeed { get; private set; } = 1450f;
        public float CatchRadius { get; private set; } = 125f;
        public float SteerTurnRate { get; private set; } = 2.8f;
        public float DriveDuration { get; private set; } = 1.14f;
        public float DriveSpeed { get; private set; } = 420f;
        public float Hit12DamageMultiplier { get; private set; } = 0.95f;
        public float Hit3DamageMultiplier { get; private set; } = 1.30f;
        public float MarkedBonusMultiplier { get; private set; } = 0.65f;
        public float HitStun { get; private set; } = 0.40f;
        public float Hit3Stun { get; private set; } = 0.25f;
        public float EmpoweredBonusStun { get; private set; } = 0.25f;
        public float KnockbackDistance { get; private set; } = 290f;
        public float KnockbackDuration { get; private set; } = 0.30f;
        public float SlowPct { get; private set; } = 30f;
        public float SlowDuration { get; private set; } = 2.0f;

        public RicardoWStage Stage { get; private set; }
        public int VictimId { get; private set; } = -1;
        public float Elapsed { get; private set; }
        public float Traveled { get; private set; }
        public Vector2 MoveDir { get; private set; } = Vector2.UnitX;
        public Vector2 AimPoint { get; private set; }
        public byte HitMask { get; private set; }
        public bool DriveEmpowered { get; private set; }
        public bool DriveHadMark { get; private set; }

        public bool Active => Stage != RicardoWStage.None;

        public static RicardoW Of(Unit unit) => unit?.FindAbility<RicardoW>();

        public static RicardoW FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            return new RicardoW
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 1f)),
                CastTime = Math.Max(0.02f, Kv1.Float(v, "custom_cast_time", 0.08f)),
                Cooldown = Math.Max(1f, Kv1.Float(v, "custom_cooldown", 11f)),
                DashDistance = Math.Max(200f, Kv1.Float(v, "dash_distance", 680f)),
                DashSpeed = Math.Max(400f, Kv1.Float(v, "dash_speed", 1450f)),
                CatchRadius = Math.Max(50f, Kv1.Float(v, "catch_radius", 125f)),
                SteerTurnRate = Math.Max(0.5f, Kv1.Float(v, "steer_turn_rate", 2.8f)),
                DriveDuration = Math.Max(0.4f, Kv1.Float(v, "drive_duration", 1.14f)),
                DriveSpeed = Math.Max(100f, Kv1.Float(v, "drive_speed", 420f)),
                Hit12DamageMultiplier = Math.Max(0f, Kv1.Float(v, "hit12_damage_multiplier", 0.95f)),
                Hit3DamageMultiplier = Math.Max(0f, Kv1.Float(v, "hit3_damage_multiplier", 1.30f)),
                MarkedBonusMultiplier = Math.Max(0f, Kv1.Float(v, "marked_bonus_multiplier", 0.65f)),
                HitStun = Math.Max(0f, Kv1.Float(v, "hit_stun", 0.40f)),
                Hit3Stun = Math.Max(0f, Kv1.Float(v, "hit3_stun", 0.25f)),
                EmpoweredBonusStun = Math.Max(0f, Kv1.Float(v, "empowered_bonus_stun", 0.25f)),
                KnockbackDistance = Math.Max(0f, Kv1.Float(v, "knockback_distance", 290f)),
                KnockbackDuration = Math.Max(0.05f, Kv1.Float(v, "knockback_duration", 0.30f)),
                SlowPct = Math.Clamp(Kv1.Float(v, "slow_pct", 30f), 0f, 90f),
                SlowDuration = Math.Max(0.1f, Kv1.Float(v, "slow_duration", 2.0f)),
            };
        }

        public static int EncodeHitCue(int hitIndex, int victimUnitId) =>
            CueHitBase + ((hitIndex & 3) << 6) + (victimUnitId & 63);

        public static bool TryDecodeHitCue(int secondaryId, out int hitIndex, out int victimUnitId)
        {
            if (secondaryId >= CueHitBase && secondaryId < CueHitBase + HitTimes.Length * 64)
            {
                int raw = secondaryId - CueHitBase;
                hitIndex = raw >> 6;
                victimUnitId = raw & 63;
                return true;
            }
            hitIndex = 0;
            victimUnitId = -1;
            return false;
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override bool AimOnHudClick => true;
        public override float RangeHint => DashDistance;
        public override bool CanSteerActive(Unit caster) => Active;

        protected internal override bool CanCast(Simulation sim, Unit caster) => !Active;
        internal override bool BlocksActions(Unit caster) => Active;
        internal override bool BlocksOrder(Unit caster, Order order) => Active && order.Kind != OrderKind.Aim;

        protected internal override bool OnActiveAim(Simulation sim, Unit caster, Vector2 point)
        {
            if (!Active || !Simulation.IsFinite(point)) return false;
            AimPoint = point;
            return true;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            AimPoint = caster.CastTarget.Point;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            MoveDir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            AimPoint = target.Point;
            Simulation.Face(caster, MoveDir, instant: true);
            Stage = RicardoWStage.Dashing;
            VictimId = -1;
            Elapsed = 0f;
            Traveled = 0f;
            HitMask = 0;
            DriveEmpowered = false;
            DriveHadMark = false;
            caster.MoveTarget = null;
            caster.Knockback = null;

            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position, secondaryId: CueDashStart);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!Active) return;
            if (!caster.IsAlive || caster.IsStunned)
            {
                End(sim, caster);
                return;
            }

            SteerMoveDir(caster, dt);
            Elapsed += dt;

            if (Stage == RicardoWStage.Dashing)
                StepDash(sim, caster, dt);
            else
                StepDrive(sim, caster, dt);
        }

        void SteerMoveDir(Unit caster, float dt)
        {
            if (!Simulation.TryDirection(caster.Position, AimPoint, out var desired, out double dist) || dist < 12.0)
                return;
            float cur = MathF.Atan2(MoveDir.Y, MoveDir.X);
            float goal = MathF.Atan2(desired.Y, desired.X);
            float delta = goal - cur;
            while (delta > MathF.PI) delta -= 2f * MathF.PI;
            while (delta < -MathF.PI) delta += 2f * MathF.PI;
            float maxStep = SteerTurnRate * dt;
            float next = MathF.Abs(delta) <= maxStep ? goal : cur + MathF.Sign(delta) * maxStep;
            MoveDir = new Vector2(MathF.Cos(next), MathF.Sin(next));
            Simulation.Face(caster, MoveDir, instant: true);
        }

        void StepDash(Simulation sim, Unit caster, float dt)
        {
            float step = Math.Min(DashSpeed * dt, Math.Max(0f, DashDistance - Traveled));
            var start = caster.Position;
            bool hitWall = false;
            if (sim.Nav != null && sim.Nav.IsLoaded)
            {
                caster.Position = Simulation.SlideStep(sim.Nav, start, MoveDir, step);
                hitWall = step > 1e-3f && Vector2.Distance(start, caster.Position) < Math.Min(step * 0.15f, 1.5f);
            }
            else
            {
                caster.Position = start + MoveDir * step;
            }
            Traveled += step;

            var caught = RicardoR.FindCatchTarget(sim, caster, start, caster.Position, CatchRadius);
            if (caught != null)
            {
                int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
                if (RicardoR.ResolveGrabDashClash(sim, caster, caught, lvl, clampDelta, MoveDir, isComboGrab: false) == RicardoGrabClash.Abort)
                {
                    End(sim, caster);
                    return;
                }

                var d = RicardoD.Of(caster);
                bool previewEmp = d != null && d.IsEmpoweredTarget(caster, caught);
                bool previewMarked = d != null && d.HasMark(caster, caught);
                float brawlerBonus = RicardoTalents.HasRelentlessBrawler(caster) ? RicardoTalents.RelentlessBrawlerStrMult : 0f;
                float estRaw = caster.Strength * ((Hit12DamageMultiplier + brawlerBonus) * 2f + (Hit3DamageMultiplier + brawlerBonus) + (previewEmp ? MarkedBonusMultiplier : 0f));
                float estScaled = d != null ? d.ScaleSkillDamage(caster, caught, estRaw, previewMarked) : estRaw;

                var def = sim.ResolveDefense(caught, lvl, MoveDir, caster.Position, canParry: false, out _,
                    targetPosition: sim.SeenPosition(caster, caught),
                    blockedDamage: sim.EstimateHitDamage(caster, caught, estScaled, magical: true),
                    attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried
                    || !RicardoR.CanGrabNonComboTarget(sim, caster, caught))
                {
                    End(sim, caster);
                    return;
                }

                DriveEmpowered = false;
                DriveHadMark = false;
                if (d != null && d.TryConsumeEmpowered(sim, caster, caught, out bool hadMark))
                {
                    DriveEmpowered = true;
                    DriveHadMark = hadMark;
                }

                if (caught.Dash != null && !RicardoF.IsUnstoppableDash(caught, caught.Dash))
                {
                    sim.EndDash(caught, DashEnd.Collide);
                    sim.EmitEvent(caught.Id, SimEventKind.DefensePierced);
                }

                VictimId = caught.Id;
                Stage = RicardoWStage.Driving;
                Elapsed = 0f;
                HitMask = 0;
                caught.MoveTarget = null;
                caught.Knockback = null;
                sim.DisplaceUnit(caught, this);
                if (sim.IsAuthority)
                    sim.ApplyModifier<StunModifier>(caught, caster, 0.35f, isDirect: true);

                int idx = caster.abilities.IndexOf(this);
                if (idx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caught.Position, secondaryId: CueGrab);
                return;
            }

            if (hitWall || Traveled >= DashDistance - 1f)
                End(sim, caster);
        }

        void StepDrive(Simulation sim, Unit caster, float dt)
        {
            var victim = sim.GetUnit(VictimId);
            if (!RicardoR.CanCarry(victim) || victim.IsComboProtected
                || victim.IsAnchored || sim.IsKnockbackBlocked(victim, caster))
            {
                End(sim, caster);
                return;
            }

            // Drive forward until punch 3 knocks the victim away.
            bool beforeKick = (HitMask & (1 << 2)) == 0;
            if (beforeKick)
            {
                if (Vector2.DistanceSquared(caster.Position, victim.Position) > 360f * 360f)
                {
                    End(sim, caster);
                    return;
                }

                if (sim.Nav != null && sim.Nav.IsLoaded)
                    caster.Position = Simulation.SlideStep(sim.Nav, caster.Position, MoveDir, DriveSpeed * dt);
                else
                    caster.Position += MoveDir * (DriveSpeed * dt);

                if (!victim.IsAnchored)
                {
                    var desiredVictim = caster.Position + MoveDir * 85f;
                    if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceDashSegment(victim.Position, desiredVictim, out var vStop))
                        victim.Position = vStop;
                    else
                        victim.Position = desiredVictim;
                }
            }

            var d = RicardoD.Of(caster);
            float brawlerBonus = RicardoTalents.HasRelentlessBrawler(caster) ? RicardoTalents.RelentlessBrawlerStrMult : 0f;
            for (int h = 0; h < HitTimes.Length; h++)
            {
                byte bit = (byte)(1 << h);
                if ((HitMask & bit) != 0 || Elapsed < HitTimes[h]) continue;
                HitMask |= bit;

                if (!sim.CanHitEnemy(caster, victim, isDirect: true)) continue;
                bool isFinal = h == HitTimes.Length - 1;
                float mult = (isFinal
                    ? Hit3DamageMultiplier + (DriveEmpowered ? MarkedBonusMultiplier : 0f)
                    : Hit12DamageMultiplier) + brawlerBonus;
                float rawDmg = caster.Strength * mult;
                float scaledDmg = d != null ? d.ScaleSkillDamage(caster, victim, rawDmg, DriveHadMark) : rawDmg;

                int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
                var def = sim.ResolveDefense(victim, lvl, MoveDir, caster.Position, canParry: false, out _,
                    sim.SeenPosition(caster, victim),
                    blockedDamage: sim.EstimateHitDamage(caster, victim, scaledDmg, magical: true),
                    attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                int selfIdx = caster.abilities.IndexOf(this);
                if (selfIdx >= 0)
                {
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, selfIdx, position: victim.Position,
                        secondaryId: EncodeHitCue(h, victim.Id));
                    if (isFinal && DriveEmpowered)
                        sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, selfIdx, position: victim.Position,
                            secondaryId: CueEmpoweredFinisher);
                }

                float preHp = victim.Health;
                float dealt = sim.ApplyMagicalDamage(caster, victim, scaledDmg, isDirect: true);
                bool lethalSaved = dealt <= 0f && victim.IsAlive && preHp <= 1.001f && !sim.IsCounterBlocked(caster, victim);
                if (!lethalSaved && sim.WasHitCountered(caster, victim, dealt)) continue;

                if (victim.IsAlive)
                {
                    if (!isFinal)
                    {
                        if (HitStun > 0f)
                            sim.ApplyModifier<StunModifier>(victim, caster, HitStun, isDirect: true);
                    }
                    else
                    {
                        float finalStun = Hit3Stun + (DriveEmpowered ? EmpoweredBonusStun : 0f);
                        if (finalStun > 0f)
                            sim.ApplyModifier<StunModifier>(victim, caster, finalStun, isDirect: true);
                        if (sim.CanDisplaceAfterHit(caster, victim, preHp, dealt))
                            sim.ApplyKnockback(victim, caster, MoveDir, KnockbackDistance, KnockbackDuration,
                                height: 35f, isDirect: true, source: this);
                        var slow = sim.ApplyModifier<RicardoSlowModifier>(victim, caster, SlowDuration, isDirect: true);
                        if (slow != null)
                        {
                            slow.SlowPct = SlowPct;
                            slow.TotalDuration = SlowDuration;
                        }
                        d?.ApplyBleed(sim, caster, victim, 3, DriveHadMark);
                    }
                }
            }

            if (Elapsed >= DriveDuration)
                End(sim, caster);
        }

        void End(Simulation sim, Unit caster)
        {
            if (VictimId >= 0 && sim.Nav != null && sim.Nav.IsLoaded)
            {
                var victim = sim.GetUnit(VictimId);
                if (RicardoR.CanCarry(victim) && !sim.Nav.IsWalkablePoint(victim.Position.X, victim.Position.Y))
                    victim.Position = sim.SettleOnNav(victim.Position);
            }
            Stage = RicardoWStage.None;
            VictimId = -1;
            Elapsed = 0f;
            Traveled = 0f;
            HitMask = 0;
            DriveEmpowered = false;
            DriveHadMark = false;
            if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.IsWalkablePoint(caster.Position.X, caster.Position.Y))
                caster.Position = sim.SettleOnNav(caster.Position);
        }

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displacedUnit, Ability byAbility)
        {
            if (Stage == RicardoWStage.Driving && displacedUnit != null && displacedUnit.Id == VictimId && byAbility != this)
                End(sim, owner);
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (Active) End(sim, caster);
        }

        internal override void OnOwnerStunned(Simulation sim, Unit owner, bool subTick)
        {
            if (Active) End(sim, owner);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit owner) => End(sim, owner);
        internal override void OnRoundReset(Simulation sim, Unit caster) => End(sim, caster);

        internal override bool HasSnapshotState => Stage != RicardoWStage.None || DriveEmpowered || DriveHadMark;

        internal override void ResetSnapshotState()
        {
            Stage = RicardoWStage.None;
            VictimId = -1;
            Elapsed = 0f;
            Traveled = 0f;
            MoveDir = Vector2.UnitX;
            AimPoint = default;
            HitMask = 0;
            DriveEmpowered = false;
            DriveHadMark = false;
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(VictimId);
            w.Write(Elapsed);
            w.Write(Traveled);
            w.Write(MoveDir.X);
            w.Write(MoveDir.Y);
            w.Write(AimPoint.X);
            w.Write(AimPoint.Y);
            w.Write(HitMask);
            w.Write(DriveEmpowered);
            w.Write(DriveHadMark);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            Stage = (RicardoWStage)r.ReadByte();
            VictimId = r.ReadInt32();
            Elapsed = r.ReadSingle();
            Traveled = r.ReadSingle();
            MoveDir = new Vector2(r.ReadSingle(), r.ReadSingle());
            AimPoint = new Vector2(r.ReadSingle(), r.ReadSingle());
            HitMask = r.ReadByte();
            DriveEmpowered = r.ReadBoolean();
            DriveHadMark = r.ReadBoolean();
            if ((byte)Stage > (byte)RicardoWStage.Driving || !(Elapsed >= 0f && Elapsed <= 10f)
                || !(Traveled >= 0f && Traveled <= 5000f)
                || !Simulation.IsFinite(MoveDir) || !Simulation.IsFinite(AimPoint))
                throw new InvalidDataException("Bad Ricardo W state.");
        }
    }
}
