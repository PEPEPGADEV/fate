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

        const float CarryOffset = 85f;
        const float DashCollisionRadius = 85f;
        static readonly float[] HitTimes = { 0.16f, 0.44f, 0.70f };

        public static float TimeToNextHit(int hitIndex) =>
            hitIndex >= 0 && hitIndex < HitTimes.Length - 1 ? HitTimes[hitIndex + 1] - HitTimes[hitIndex] : 0f;

        public int CombatLevel { get; set; } = 1;
        public float DashDistance { get; private set; } = 680f;
        public float DashSpeed { get; private set; } = 1450f;
        public float CatchRadius { get; private set; } = 125f;
        public float SteerTurnRate { get; private set; } = 2.8f;
        public float DriveDuration { get; private set; } = 0.88f;
        public float DriveSpeed { get; private set; } = 540f;
        public float Hit12DamageMultiplier { get; private set; } = 0.85f;
        public float Hit3DamageMultiplier { get; private set; } = 1.17f;
        public float MarkedBonusMultiplier { get; private set; } = 0.58f;
        public float HitStun { get; private set; } = 0.29f;
        public float Hit3Stun { get; private set; } = 0f;
        public float EmpoweredBonusStun { get; private set; } = 0f;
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
                CastTime = Math.Max(0.02f, Kv1.Float(v, "custom_cast_time", 0.10f)),
                Cooldown = Math.Max(1f, Kv1.Float(v, "custom_cooldown", 14f)),
                DashDistance = Math.Max(200f, Kv1.Float(v, "dash_distance", 680f)),
                DashSpeed = Math.Max(400f, Kv1.Float(v, "dash_speed", 1450f)),
                CatchRadius = Math.Max(50f, Kv1.Float(v, "catch_radius", 125f)),
                SteerTurnRate = Math.Max(0.5f, Kv1.Float(v, "steer_turn_rate", 2.8f)),
                DriveDuration = Math.Max(0.4f, Kv1.Float(v, "drive_duration", 0.88f)),
                DriveSpeed = Math.Max(100f, Kv1.Float(v, "drive_speed", 540f)),
                Hit12DamageMultiplier = Math.Max(0f, Kv1.Float(v, "hit12_damage_multiplier", 0.85f)),
                Hit3DamageMultiplier = Math.Max(0f, Kv1.Float(v, "hit3_damage_multiplier", 1.17f)),
                MarkedBonusMultiplier = Math.Max(0f, Kv1.Float(v, "marked_bonus_multiplier", 0.58f)),
                HitStun = Math.Max(0f, Kv1.Float(v, "hit_stun", 0.29f)),
                Hit3Stun = Math.Max(0f, Kv1.Float(v, "hit3_stun", 0f)),
                EmpoweredBonusStun = Math.Max(0f, Kv1.Float(v, "empowered_bonus_stun", 0f)),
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
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.DashSlash;
        public override bool AimOnHudClick => true;
        public override float RangeHint => DashDistance;
        public override bool CanSteerActive(Unit caster) => Active;

        protected internal override bool CanCast(Simulation sim, Unit caster) => !Active;
        internal override bool BlocksActions(Unit caster) => Stage == RicardoWStage.Driving;
        internal override bool BlocksOrder(Unit caster, Order order) => Stage == RicardoWStage.Driving && order.Kind != OrderKind.Aim;

        bool IsOwnDash(Unit caster) =>
            caster?.Dash is DashState d && d.AbilityIndex >= 0
            && d.AbilityIndex < caster.abilities.Count && caster.abilities[d.AbilityIndex] == this;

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
            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            MoveDir = dir;
            AimPoint = target.Point;
            Simulation.Face(caster, dir, instant: true);
            Stage = RicardoWStage.Dashing;
            VictimId = -1;
            Elapsed = 0f;
            Traveled = 0f;
            HitMask = 0;
            DriveEmpowered = false;
            DriveHadMark = false;
            caster.MoveTarget = null;
            caster.Knockback = null;

            int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            var dp = new DashParams
            {
                Duration = DashDistance / Math.Max(1f, DashSpeed),
                HitRadius = Math.Max(1f, CatchRadius - Simulation.HullRadius),
                ForwardRadius = -1f,
                FrontOnly = false,
                CollisionRadius = DashCollisionRadius,
                Level = lvl,
                LevelClampDelta = (sbyte)clampDelta,
                StopOnHit = false,
                NoUnitHits = false,
                KeepFacing = false,
                TerrainMode = DashTerrainMode.Slide,
            };
            sim.StartDash(caster, this, caster.Position + dir * DashDistance, DashSpeed, dp);
            if (IsOwnDash(caster))
            {
                int idx = caster.abilities.IndexOf(this);
                if (idx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position, secondaryId: CueDashStart);
            }
            else
            {
                End(sim, caster);
            }
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!Active) return;
            if (!caster.IsAlive || Simulation.IsEffectivelyStunned(caster))
            {
                End(sim, caster, caster.IsAlive ? DashEnd.Stunned : DashEnd.Interrupted);
                return;
            }

            if (Stage == RicardoWStage.Dashing)
            {
                if (!IsOwnDash(caster))
                {
                    End(sim, caster);
                    return;
                }
                var dash = caster.Dash;
                if (!dash.Parried && !caster.IsRooted)
                {
                    float dashScale = caster.TimeScaleFor(TimeChannel.Dash) * caster.DashSpeedMultiplier * dash.Clock.Scale;
                    SteerMoveDir(caster, Simulation.TickDt * dashScale);
                    float remainingDist = Math.Max(1f, DashDistance - dash.Elapsed * dash.Speed);
                    dash.Destination = caster.Position + MoveDir * remainingDist;
                    Simulation.Face(caster, MoveDir, instant: true);
                }
                Traveled = Math.Min(DashDistance, dash.Elapsed * dash.Speed);
                Elapsed += dt;
                return;
            }

            SteerMoveDir(caster, dt);
            Elapsed += dt;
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

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target)
        {
            if (sim == null || caster == null || target == null) return 0f;
            var d = RicardoD.Of(caster);
            bool previewEmp = d != null && d.IsEmpoweredTarget(caster, target);
            bool previewMarked = d != null && d.HasMark(caster, target);
            float brawlerBonus = RicardoTalents.HasRelentlessBrawler(caster) ? RicardoTalents.RelentlessBrawlerStrMult : 0f;
            float estRaw = caster.Strength * ((Hit12DamageMultiplier + brawlerBonus) * 2f + (Hit3DamageMultiplier + brawlerBonus) + (previewEmp ? MarkedBonusMultiplier : 0f));
            float estScaled = d != null ? d.ScaleSkillDamage(caster, target, estRaw, previewMarked) : estRaw;
            return sim.EstimateHitDamage(caster, target, estScaled, magical: true);
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (Stage != RicardoWStage.Dashing || sim == null || caster == null || !caster.IsAlive || target == null || !target.IsAlive)
                return;
            if (caster.Dash?.Parried == true && sim.AreAllies(caster, target))
                return;
            if (!RicardoR.CanCarry(target) || RicardoGrabHoldModifier.Of(target) != null)
                return;
            int wLvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int wClamp);
            if (!Simulation.CanGrabEnemy(sim, caster, target, wLvl, wClamp) || sim.IsSkillControlIntercepted(caster, target, this))
            {
                End(sim, caster);
                return;
            }

            var d = RicardoD.Of(caster);
            DriveEmpowered = false;
            DriveHadMark = false;
            if (d != null && d.TryConsumeEmpowered(sim, caster, target, out bool hadMark))
            {
                DriveEmpowered = true;
                DriveHadMark = hadMark;
            }

            if (target.Dash != null)
            {
                sim.EndDash(target, DashEnd.Collide);
                sim.EmitEvent(target.Id, SimEventKind.DefensePierced);
            }

            MoveDir = caster.Dash?.Parried == true
                ? Simulation.SafeForwardOr(caster.Facing, MoveDir)
                : Simulation.SafeForwardOr(MoveDir, caster.Facing);
            VictimId = target.Id;
            Stage = RicardoWStage.Driving;
            Elapsed = 0f;
            HitMask = 0;

            sim.EndDash(caster, DashEnd.Hit);

            target.MoveTarget = null;
            target.Knockback = null;
            sim.DisplaceUnit(target, this);
            if (sim.IsAuthority)
                sim.ApplyModifier<StunModifier>(target, caster, 0.22f, isDirect: true);

            var desiredVictim = caster.Position + MoveDir * CarryOffset;
            if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceDashSegment(target.Position, desiredVictim, out var vStop))
                target.Position = vStop;
            else
                target.Position = desiredVictim;

            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: target.Position, secondaryId: CueGrab);
        }

        protected internal override void OnDashStep(Simulation sim, Unit caster, DashState dash, Vector2 fromPos, Vector2 toPos)
        {
            if (Stage != RicardoWStage.Dashing || dash == null || dash.Parried || sim?.Nav == null || !sim.Nav.IsLoaded)
                return;
            float expectedStep = dash.Speed * Simulation.TickDt * caster.TimeScaleFor(TimeChannel.Dash) * caster.DashSpeedMultiplier * dash.Clock.Scale;
            if (expectedStep > 2f && Vector2.Distance(fromPos, toPos) < Math.Min(expectedStep * 0.15f, 1.5f)
                && !sim.Nav.TraceDashSegment(fromPos, fromPos + MoveDir * Math.Max(expectedStep, 4f), out _))
                sim.EndDash(caster, DashEnd.Completed);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (Stage == RicardoWStage.Dashing)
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

                int driveLvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int driveClamp);
                caster.Position = sim.SlideStep(caster, caster.Position, MoveDir, DriveSpeed * dt, driveLvl, driveClamp);

                if (!victim.IsAnchored)
                {
                    var desiredVictim = caster.Position + MoveDir * CarryOffset;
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
                        d?.ApplyBleed(sim, caster, victim, 2, DriveHadMark);
                    }
                }
            }

            if (Elapsed >= DriveDuration)
                End(sim, caster);
        }

        void End(Simulation sim, Unit caster, DashEnd dashReason = DashEnd.Interrupted)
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
            if (IsOwnDash(caster))
                sim.EndDash(caster, dashReason);
            if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.IsWalkablePoint(caster.Position.X, caster.Position.Y))
                caster.Position = sim.SettleOnNav(caster.Position);
        }

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displacedUnit, Ability byAbility)
        {
            if (displacedUnit == null || byAbility == this) return;
            if (Stage == RicardoWStage.Dashing && owner != null && displacedUnit.Id == owner.Id)
                End(sim, owner);
            else if (Stage == RicardoWStage.Driving && displacedUnit.Id == VictimId)
                End(sim, owner);
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (Active) End(sim, caster);
        }

        internal override void OnOwnerStunned(Simulation sim, Unit owner, bool subTick)
        {
            if (Active && Simulation.IsEffectivelyStunned(owner)) End(sim, owner, DashEnd.Stunned);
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
            if ((byte)Stage > (byte)RicardoWStage.Driving || !(Elapsed >= 0f && Elapsed <= 60f)
                || !(Traveled >= 0f && Traveled <= 5000f)
                || !Simulation.IsFinite(MoveDir) || !Simulation.IsFinite(AimPoint))
                throw new InvalidDataException("Bad Ricardo W state.");
        }
    }
}
