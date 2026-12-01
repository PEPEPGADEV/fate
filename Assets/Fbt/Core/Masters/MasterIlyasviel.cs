using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum HeraclesStage : byte
    {
        None,
        Appear,
        Roar,
        Charge,
        StrikeWindup,
        Linger,
    }

    /// <summary>
    /// Ilyasviel F: Ilyasviel's Blessing (player_support_ilyasviel_master_ability) — usable while hero is stunned;
    /// grants 30 s +1 Combat LVL (up to 5), +15%/25% damage, +25%/35% resource gain, and upgraded strong dispel.
    /// </summary>
    public sealed class IlyasvielBlessing : MasterCastAbility
    {
        public const string Name = "player_support_ilyasviel_master_ability";
        public const float BuffDuration = 30f;

        public float BonusDamagePct { get; set; }
        public float UpgradedBonusDamagePct { get; set; }
        public float GainPct { get; set; }
        public float UpgradedGainPct { get; set; }

        public bool CastFxActive { get; private set; }
        public int CastStartEvent { get; private set; }
        public int CompleteEvent { get; private set; }

        public static IlyasvielBlessing FromData() => new IlyasvielBlessing
        {
            CastTime = HeroData.Value(Name, "custom_cast_time"),
            Cooldown = HeroData.Value(Name, "custom_cooldown"),
            BonusDamagePct = HeroData.Value(Name, "bonus_damage_pct"),
            UpgradedBonusDamagePct = HeroData.Value(Name, "upgraded_bonus_damage_pct"),
            GainPct = HeroData.Value(Name, "gain_pct"),
            UpgradedGainPct = HeroData.Value(Name, "upgraded_gain_pct"),
        };

        public static IlyasvielBlessing Of(Unit master)
        {
            if (master != null)
                for (int i = 0; i < master.Abilities.Count; i++)
                    if (master.Abilities[i] is IlyasvielBlessing b) return b;
            return null;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            base.OnCastStart(sim, caster);
            var hero = sim.GetHero(caster);
            if (hero == null || !hero.IsAlive) return;
            var facing = MasterCore.SafeForward(hero);
            MasterCore.Manifest(sim, caster, CastTime, hero.Position - facing * 200f);
            Simulation.Face(caster, facing, instant: true);
            caster.MasterCastFacingLocked = true;
            CastFxActive = true;
            CastStartEvent++;
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            CastFxActive = false;
            base.OnCastInterrupted(sim, caster);
        }

        internal override void CancelActive(Simulation sim, Unit caster) => CastFxActive = false;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            StartMasterCooldown(sim, caster, CastTime);
            CastFxActive = false;
            var hero = sim.GetHero(caster);
            if (hero == null || !hero.IsAlive) return;

            bool upgraded = caster.MasterUpgraded;
            if (upgraded) sim.Dispel(hero, strong: true, buffs: false, debuffs: true);

            var mod = sim.ApplyModifier<IlyasvielBlessingModifier>(hero, caster, BuffDuration);
            if (mod != null)
            {
                mod.DamagePct = upgraded ? UpgradedBonusDamagePct : BonusDamagePct;
                mod.GainPct = upgraded ? UpgradedGainPct : GainPct;
                mod.TotalDuration = BuffDuration;
            }
            CompleteEvent++;
        }

        internal override bool HasSnapshotState => CastFxActive || CastStartEvent != 0 || CompleteEvent != 0;
        internal override void WriteState(BinaryWriter w)
        {
            w.Write(CastFxActive);
            w.Write(CastStartEvent);
            w.Write(CompleteEvent);
        }
        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            CastFxActive = r.ReadBoolean();
            CastStartEvent = r.ReadInt32();
            CompleteEvent = r.ReadInt32();
            if (CastStartEvent < 0 || CompleteEvent < 0 || CompleteEvent > CastStartEvent)
                throw new InvalidDataException("Bad Ilyasviel blessing state.");
        }
        internal override void ResetSnapshotState()
        {
            CastFxActive = false;
            CastStartEvent = CompleteEvent = 0;
        }
    }

    /// <summary>
    /// Ilyasviel Upgraded Q: Heracles' Charge (player_support_ilyasviel_upgraded_q) — spawns invulnerable Heracles
    /// (0.75 s fire appear -> 1.0 s 10-pulse roar -> LVL 3 grab charge -> 500 AoE slam + 1.0 s linger).
    /// </summary>
    public sealed class HeraclesCharge : MasterAbilityBase
    {
        public const string Name = "player_support_ilyasviel_upgraded_q";
        public const float RoarTime = 1.0f;
        public const float RoarAnimRate = 0.9f;
        public const float StrikeAnimRate = 0.9f;
        public const float PlainStrikeDelay = 0.43f / StrikeAnimRate;
        public const float GrabStrikeDelay = 0.75f / StrikeAnimRate;
        public const float HeraclesLinger = 1.0f;
        public const float IlyaSummonLinger = 1.2f;
        public const float CarryOffset = 120f;
        public const float HitOffset = 100f;

        public int CombatLevel { get; set; } = 3;
        public float HoldTime { get; set; }
        public float Speed { get; set; }
        public float MaxDistance { get; set; }
        public float AoeRadius { get; set; }
        public float StrMultiplier { get; set; }
        public float PulseStrMultiplier { get; set; }
        public float GrabBonusStrMultiplier { get; set; }
        public float GrabStunDuration { get; set; }
        public int PulseCount { get; set; }
        public float PulseRadius { get; set; }
        public float PulsePushDistance { get; set; }

        public HeraclesStage Stage { get; private set; }
        public float StageRemaining { get; private set; }
        public float LingerRemaining { get; private set; }
        public float PulseTimer { get; private set; }
        public int PulsesDone { get; private set; }
        public int HeraclesUnitId { get; private set; } = -1;
        public int GrabbedUnitId { get; private set; } = -1;
        public bool GrabOwned { get; private set; }
        public bool Carried { get; private set; }
        public Vector2 ChargeOrigin { get; private set; }
        public Vector2 ChargeDirection { get; private set; } = Vector2.UnitX;
        public float ChargeDistance { get; private set; }
        public Vector2 EndCenter { get; private set; }
        public Vector2 EndFacing { get; private set; } = Vector2.UnitX;
        public Vector2 HitPosition { get; private set; }
        public int SummonEvent { get; private set; }
        public int RoarEvent { get; private set; }
        public int SlamEvent { get; private set; }

        public override bool RequiresHeroUnstunned => true;
        public override bool BypassesMasterBusy => true;
        public override bool AimOnHudClick => true;
        public override bool CenterRangeOnOwnerHero => true;
        public override int BaseCombatLevel => CombatLevel;
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => MaxDistance;

        public static HeraclesCharge FromData()
        {
            var kv = HeroData.Ability(Name);
            return new HeraclesCharge
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 3f),
                BaseManaCost = (int)Kv1.Float(kv, "AbilityManaCost", 1f),
                Cooldown = HeroData.Value(Name, "custom_cooldown"),
                HoldTime = HeroData.Value(Name, "hold_time"),
                Speed = HeroData.Value(Name, "speed"),
                MaxDistance = HeroData.Value(Name, "distance"),
                AoeRadius = HeroData.Value(Name, "aoe_radius"),
                StrMultiplier = HeroData.Value(Name, "str_multiplier"),
                PulseStrMultiplier = HeroData.Value(Name, "pulse_str_multiplier"),
                GrabBonusStrMultiplier = HeroData.Value(Name, "grab_bonus_str_multiplier"),
                GrabStunDuration = HeroData.Value(Name, "grab_stun_duration"),
                PulseCount = (int)HeroData.Value(Name, "pulse_count"),
                PulseRadius = HeroData.Value(Name, "pulse_radius"),
                PulsePushDistance = HeroData.Value(Name, "pulse_push_distance"),
            };
        }

        public static HeraclesCharge Of(Unit master)
        {
            if (master != null)
                for (int i = 0; i < master.Abilities.Count; i++)
                    if (master.Abilities[i] is HeraclesCharge h) return h;
            return null;
        }

        protected override bool ExtraCanCast(Simulation sim, Unit caster, Unit hero) =>
            caster.MasterUpgraded && Stage == HeraclesStage.None;

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit unit, Ability source)
        {
            if (GrabOwned && unit.Id == GrabbedUnitId) GrabOwned = false;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var hero = sim.GetHero(caster);
            if (hero == null || !hero.IsAlive) return;

            StartMasterCooldown(sim, caster);
            var facing = MasterCore.SafeDirection(hero.Position, target.Point, MasterCore.SafeForward(hero));
            if (MasterCore.Activate(sim, caster, HoldTime + IlyaSummonLinger, hero.Position - facing * 200f))
                Simulation.Face(caster, facing, instant: true);

            caster.LockRemaining = Math.Max(caster.LockRemaining, HoldTime + IlyaSummonLinger);
            var rawOrigin = caster.MasterState == MasterState.Active ? caster.Position + facing * 100f : hero.Position;
            var origin = sim.ClampBlink(hero.Position, rawOrigin);
            var dir = MasterCore.SafeDirection(origin, target.Point, facing);
            float dist = Math.Clamp(Vector2.Distance(origin, target.Point), 1f, MaxDistance);

            var heracles = sim.SpawnOrReuseCompanion(caster, UnitKind.Summon, Loadouts.HeraclesSummon, 1000f, 0f);
            if (heracles == null) return;
            HeraclesUnitId = heracles.Id;
            MasterCore.SnapUnit(sim, heracles, origin);
            Simulation.Face(heracles, dir, instant: true);

            ChargeOrigin = origin;
            ChargeDirection = dir;
            ChargeDistance = dist;
            GrabbedUnitId = -1;
            GrabOwned = false;
            Carried = false;
            PulsesDone = 0;
            PulseTimer = 0f;
            LingerRemaining = 0f;
            Stage = HeraclesStage.Appear;
            StageRemaining = HoldTime;
            SummonEvent++;
        }

        internal override void CancelActive(Simulation sim, Unit caster) => Despawn(sim.GetUnit(HeraclesUnitId));

        internal override void StepAbility(Simulation sim, Unit master, float masterDt, float heroDt)
        {
            if (Stage == HeraclesStage.None) return;
            var heracles = sim.GetUnit(HeraclesUnitId);
            var hero = sim.GetHero(master);
            if (heracles == null || !heracles.IsAlive || hero == null || !hero.IsAlive)
            {
                Despawn(heracles);
                return;
            }
            heracles.BaseTimeScale = master.BaseTimeScale;
            heracles.SetEffectiveTimeScale(master.TimeScale);

            if (Stage == HeraclesStage.Appear)
            {
                StageRemaining -= masterDt;
                if (StageRemaining <= 1e-4f)
                {
                    Stage = HeraclesStage.Roar;
                    StageRemaining = RoarTime;
                    PulsesDone = 0;
                    PulseTimer = 0f;
                    RoarEvent++;
                    StepRoarPulses(sim, master, hero, heracles, 0f);
                }
                return;
            }

            if (Stage == HeraclesStage.Roar)
            {
                StepRoarPulses(sim, master, hero, heracles, masterDt);
                StageRemaining -= masterDt;
                if (StageRemaining <= 1e-4f)
                {
                    Stage = HeraclesStage.Charge;
                    StageRemaining = 0f;
                    var dashAbility = heracles.Abilities[0];
                    sim.StartDash(heracles, dashAbility, ChargeOrigin + ChargeDirection * ChargeDistance, Speed, new DashParams
                    {
                        Duration = ChargeDistance / Speed + 0.5f,
                        HitRadius = 96f,
                        ForwardRadius = -1f,
                        CollisionRadius = 96f,
                        Level = CombatLevel,
                        StopOnHit = false,
                    });
                    if (heracles.Dash == null) BeginPostCharge(sim, heracles);
                }
                return;
            }

            if (Stage == HeraclesStage.StrikeWindup)
            {
                LingerRemaining = Math.Max(0f, LingerRemaining - masterDt);
                StageRemaining -= masterDt;
                if (StageRemaining <= 1e-4f)
                {
                    ExecuteSlam(sim, hero);
                    Stage = HeraclesStage.Linger;
                    StageRemaining = 0f;
                }
                if (LingerRemaining <= 1e-4f) Despawn(heracles);
                return;
            }

            if (Stage == HeraclesStage.Linger)
            {
                LingerRemaining -= masterDt;
                if (LingerRemaining <= 1e-4f) Despawn(heracles);
            }
        }

        void StepRoarPulses(Simulation sim, Unit master, Unit hero, Unit heracles, float dt)
        {
            if (PulseCount <= 0) return;
            float interval = RoarTime / PulseCount;
            PulseTimer -= dt;
            while (PulsesDone < PulseCount && PulseTimer <= 1e-4f)
            {
                PulsesDone++;
                PulseTimer += interval;
                if (!hero.IsAlive) continue;
                float r2 = PulseRadius * PulseRadius;
                float dmgBase = hero.Strength * PulseStrMultiplier;
                foreach (var enemy in sim.Units)
                {
                    if (!sim.CanHitEnemy(hero, enemy, isDirect: false)) continue;
                    var delta = sim.SeenPosition(hero, enemy) - heracles.Position;
                    if (delta.LengthSquared() > r2) continue;
                    sim.ApplyMagicalDamage(hero, enemy, dmgBase);
                    if (enemy.IsAlive && enemy.IsTargetable)
                    {
                        sim.ApplyModifier<StunModifier>(enemy, hero, interval);
                        sim.ApplyKnockback(enemy, master, delta, PulsePushDistance, interval);
                    }
                }
            }
        }

        internal void OnHeraclesDashHit(Simulation sim, Unit heracles, Unit victim)
        {
            if (Stage != HeraclesStage.Charge || Carried) return;
            var master = sim.GetUnit(heracles.OwnerUnitId);
            var hero = sim.GetHero(master);
            if (master == null || hero == null || !hero.IsAlive) return;

            Carried = true;
            GrabbedUnitId = victim.Id;
            float remDist = heracles.Dash != null ? Vector2.Distance(heracles.Position, heracles.Dash.Destination) : 0f;
            sim.ApplyModifier<StunModifier>(victim, hero, remDist / Speed + GrabStrikeDelay + 0.1f);
            if (!victim.IsAnchored)
            {
                sim.DisplaceUnit(victim, this);
                sim.EndDash(victim, DashEnd.Interrupted);
                victim.Knockback = null;
                victim.MoveTarget = null;
                GrabOwned = true;
            }
        }

        internal override void FollowAfterDashes(Simulation sim, Unit master)
        {
            if (Stage != HeraclesStage.Charge || !GrabOwned) return;
            var heracles = sim.GetUnit(HeraclesUnitId);
            var victim = sim.GetUnit(GrabbedUnitId);
            if (heracles == null || victim == null || !victim.IsAlive || !victim.IsTargetable)
            {
                GrabOwned = false;
                return;
            }
            victim.Position = sim.ClampBlink(heracles.Position, heracles.Position + MasterCore.SafeForward(heracles) * CarryOffset);
        }

        internal void OnHeraclesDashFinish(Simulation sim, Unit heracles) =>
            BeginPostCharge(sim, heracles);

        void BeginPostCharge(Simulation sim, Unit heracles)
        {
            GrabOwned = false;
            EndCenter = heracles.Position;
            EndFacing = MasterCore.SafeForward(heracles);
            Stage = HeraclesStage.StrikeWindup;
            StageRemaining = Carried ? GrabStrikeDelay : PlainStrikeDelay;
            LingerRemaining = HeraclesLinger;
        }

        void ExecuteSlam(Simulation sim, Unit hero)
        {
            var grabbed = GrabbedUnitId >= 0 ? sim.GetUnit(GrabbedUnitId) : null;
            HitPosition = Carried && grabbed != null && grabbed.IsAlive ? grabbed.Position : EndCenter + EndFacing * HitOffset;
            SlamEvent++;
            if (!hero.IsAlive) return;

            float r2 = AoeRadius * AoeRadius;
            float str = hero.Strength;
            foreach (var enemy in sim.Units)
            {
                if (!sim.CanHitEnemy(hero, enemy, isDirect: false)) continue;
                var seenPos = Carried && enemy.Id == GrabbedUnitId ? enemy.Position : sim.SeenPosition(hero, enemy);
                if (Vector2.DistanceSquared(seenPos, EndCenter) > r2) continue;
                float mult = StrMultiplier + (Carried && enemy.Id == GrabbedUnitId ? GrabBonusStrMultiplier : 0f);
                sim.ApplyMagicalDamage(hero, enemy, str * mult);
                if (Carried && enemy.IsAlive && enemy.IsTargetable)
                    sim.ApplyModifier<StunModifier>(enemy, hero, GrabStunDuration);
            }
        }

        void Despawn(Unit heracles)
        {
            if (heracles != null)
            {
                heracles.Dash = null;
                heracles.Health = 0f;
            }
            GrabOwned = false;
            Carried = false;
            GrabbedUnitId = -1;
            Stage = HeraclesStage.None;
            StageRemaining = LingerRemaining = PulseTimer = 0f;
            PulsesDone = 0;
        }

        internal override bool HasSnapshotState => Stage != HeraclesStage.None || StageRemaining != 0f || LingerRemaining != 0f
            || PulseTimer != 0f || PulsesDone != 0 || HeraclesUnitId != -1 || GrabbedUnitId != -1 || GrabOwned || Carried
            || ChargeOrigin != default || ChargeDirection != Vector2.UnitX || ChargeDistance != 0f
            || EndCenter != default || EndFacing != Vector2.UnitX || HitPosition != default
            || SummonEvent != 0 || RoarEvent != 0 || SlamEvent != 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(StageRemaining);
            w.Write(LingerRemaining);
            w.Write(PulseTimer);
            w.Write((byte)PulsesDone);
            w.Write(HeraclesUnitId);
            w.Write(GrabbedUnitId);
            w.Write(GrabOwned);
            w.Write(Carried);
            w.Write(ChargeOrigin.X); w.Write(ChargeOrigin.Y);
            w.Write(ChargeDirection.X); w.Write(ChargeDirection.Y);
            w.Write(ChargeDistance);
            w.Write(EndCenter.X); w.Write(EndCenter.Y);
            w.Write(EndFacing.X); w.Write(EndFacing.Y);
            w.Write(HitPosition.X); w.Write(HitPosition.Y);
            w.Write(SummonEvent);
            w.Write(RoarEvent);
            w.Write(SlamEvent);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            Stage = (HeraclesStage)r.ReadByte();
            StageRemaining = r.ReadSingle();
            LingerRemaining = r.ReadSingle();
            PulseTimer = r.ReadSingle();
            PulsesDone = r.ReadByte();
            HeraclesUnitId = r.ReadInt32();
            GrabbedUnitId = r.ReadInt32();
            GrabOwned = r.ReadBoolean();
            Carried = r.ReadBoolean();
            ChargeOrigin = new Vector2(r.ReadSingle(), r.ReadSingle());
            ChargeDirection = new Vector2(r.ReadSingle(), r.ReadSingle());
            ChargeDistance = r.ReadSingle();
            EndCenter = new Vector2(r.ReadSingle(), r.ReadSingle());
            EndFacing = new Vector2(r.ReadSingle(), r.ReadSingle());
            HitPosition = new Vector2(r.ReadSingle(), r.ReadSingle());
            SummonEvent = r.ReadInt32();
            RoarEvent = r.ReadInt32();
            SlamEvent = r.ReadInt32();
            if (Stage > HeraclesStage.Linger || !float.IsFinite(StageRemaining) || !float.IsFinite(LingerRemaining) || !float.IsFinite(PulseTimer)
                || PulsesDone > 32
                || (HeraclesUnitId != -1 && sim.GetUnit(HeraclesUnitId) == null)
                || (GrabbedUnitId != -1 && sim.GetUnit(GrabbedUnitId) == null)
                || !Simulation.IsFinite(ChargeOrigin) || !Simulation.IsFinite(ChargeDirection) || !float.IsFinite(ChargeDistance)
                || !Simulation.IsFinite(EndCenter) || !Simulation.IsFinite(EndFacing) || !Simulation.IsFinite(HitPosition)
                || SummonEvent < 0 || RoarEvent < 0 || SlamEvent < 0)
                throw new InvalidDataException("Bad Heracles charge state.");
        }

        internal override void ResetSnapshotState()
        {
            Stage = HeraclesStage.None;
            StageRemaining = LingerRemaining = PulseTimer = ChargeDistance = 0f;
            PulsesDone = 0;
            HeraclesUnitId = GrabbedUnitId = -1;
            GrabOwned = Carried = false;
            ChargeOrigin = EndCenter = HitPosition = default;
            ChargeDirection = EndFacing = Vector2.UnitX;
            SummonEvent = RoarEvent = SlamEvent = 0;
        }
    }

    /// <summary>Forwarding dash ability attached to the Heracles summon unit.</summary>
    public sealed class HeraclesDashAbility : Ability
    {
        public override bool IsPassive => true;
        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target) =>
            HeraclesCharge.Of(sim.GetUnit(caster.OwnerUnitId))?.OnHeraclesDashHit(sim, caster, target);

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason) =>
            HeraclesCharge.Of(sim.GetUnit(caster.OwnerUnitId))?.OnHeraclesDashFinish(sim, caster);
    }
}
