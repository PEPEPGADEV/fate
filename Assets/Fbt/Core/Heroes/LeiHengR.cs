using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Lei Heng R (lei_heng_r — Tanglecleaver [快刀亂麻]):
    /// 1.0 s windup into an LVL 2 parabolic propellant leap (clamped to [180..1400] u, passing over buildings/walls
    /// and settling on clear ground). Spends all remaining Tigermark Rounds on launch (or 1 round with Tiantui Star Red 2),
    /// boosting leap speed and scaling slam damage (base + rounds × bonus, scaled by <see cref="LeiHengSlashDashBase.DashSpeedDamageFactor"/>)
    /// &amp; Burn stacks; defers Overheat until after the landing slam.
    /// </summary>
    public sealed class LeiHengR : Ability
    {
        public const string Name = "lei_heng_r";
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.CrossCleaver;
        const float LeapCollisionRadius = 100f;

        public int CombatLevel { get; set; } = 2;
        public float LeapRange { get; private set; } = 1400f;
        public float MinLeapRange { get; private set; } = 180f;
        public float LeapSpeed { get; private set; } = 2150f;
        public float LeapArcHeight { get; private set; } = 300f;
        public float SlamRadius { get; private set; } = 290f;
        public float BlastOuterRadius { get; private set; } = 420f;
        public float DamageMultiplier { get; private set; } = 1.40f;
        public float TigermarkBonusMultiplier { get; private set; } = 0.22f;
        public float SavageBonusMultiplier { get; private set; } = 0.80f;
        public float SlowPercent { get; private set; } = 35f;
        public float SlowDuration { get; private set; } = 2.0f;
        public float SlamStunDuration { get; private set; } = 0.30f;
        public float SlamKnockupDuration { get; private set; } = 0.30f;
        public float SlamKnockupHeight { get; private set; } = 155f;
        public int BurnStacks { get; private set; } = 2;
        public int SavageBurnStacks { get; private set; } = 6;
        public int TremorStacks { get; private set; } = 1;

        public bool Leaping { get; private set; }
        public LeiHengAmmoKind LeapAmmo { get; private set; }
        public int LeapRoundsSpent { get; private set; }
        public Vector2 LeapOrigin { get; private set; }
        public float LeapDistance { get; private set; }
        public float LeapSpeedMult { get; private set; }
        public int LeapAttackLevel { get; private set; } = -1;
        public sbyte LeapLevelClampDelta { get; private set; }
        public int DeferredOverheatRounds { get; private set; }

        public static LeiHengR Of(Unit unit) => unit?.FindAbility<LeiHengR>();

        public static LeiHengR FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            return new LeiHengR
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 2f)),
                CastTime = Kv1.Float(v, "custom_cast_time", 1.0f),
                Cooldown = Kv1.Float(v, "custom_cooldown", 22.0f),
                LeapRange = Kv1.Float(v, "leap_range", 1400f),
                MinLeapRange = Kv1.Float(v, "min_leap_range", 180f),
                LeapSpeed = Kv1.Float(v, "leap_speed", 2150f),
                LeapArcHeight = Kv1.Float(v, "leap_arc_height", 300f),
                SlamRadius = Kv1.Float(v, "slam_radius", 290f),
                BlastOuterRadius = Kv1.Float(v, "blast_outer_radius", 420f),
                DamageMultiplier = Kv1.Float(v, "damage_multiplier", 1.40f),
                TigermarkBonusMultiplier = Kv1.Float(v, "tigermark_bonus_multiplier", 0.22f),
                SavageBonusMultiplier = Kv1.Float(v, "savage_bonus_multiplier", 0.80f),
                SlowPercent = Kv1.Float(v, "slow_percent", 35f),
                SlowDuration = Kv1.Float(v, "slow_duration", 2.0f),
                SlamStunDuration = Math.Max(0f, Kv1.Float(v, "slam_stun_duration", 0.30f)),
                SlamKnockupDuration = Math.Max(0f, Kv1.Float(v, "slam_knockup_duration", 0.30f)),
                SlamKnockupHeight = Math.Max(0f, Kv1.Float(v, "slam_knockup_height", 155f)),
                BurnStacks = Math.Max(0, (int)Kv1.Float(v, "burn_stacks", 2f)),
                SavageBurnStacks = Math.Max(0, (int)Kv1.Float(v, "savage_burn_stacks", 6f)),
                TremorStacks = Math.Max(0, (int)Kv1.Float(v, "tremor_stacks", 1f)),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => LeapRange;
        public override float AreaHint => SlamRadius;
        public override float OuterAreaHintFor(Unit caster) =>
            (LeiHengD.Of(caster)?.Ammo ?? 0) > 0 && BlastOuterRadius > SlamRadius ? BlastOuterRadius : 0f;
        public override Vector2 ClampAreaCenter(Simulation sim, Unit caster, Vector2 point) =>
            ComputeLandingPosition(sim, caster, point);
        public override bool AimOnHudClick => true;
        internal override bool AffectsUnitHeight => true;
        internal override bool IgnoresStunDuringDash(Unit caster, DashState dash) => LeiHengShinModifier.Of(caster) != null;

        public Vector2 ComputeRawDestination(Unit caster, Vector2 aimPoint)
        {
            if (caster == null) return aimPoint;
            var dir = Simulation.SafeDirection(caster.Position, aimPoint, caster.Facing, out double rawDist);
            float minDist = Math.Max(1f, MinLeapRange);
            float maxDist = Math.Max(minDist, LeapRange);
            float clampedDist = Math.Clamp((float)rawDist, minDist, maxDist);
            return caster.Position + dir * clampedDist;
        }

        public Vector2 ComputeLandingPosition(Simulation sim, Unit caster, Vector2 aimPoint)
        {
            var dest = ComputeRawDestination(caster, aimPoint);
            if (sim?.Nav != null && sim.Nav.IsLoaded && caster != null)
            {
                sim.Nav.ResolveZoneAndComponent(caster.Position, out byte startZone, out ushort startComp);
                return sim.SettleOnNav(dest, startZone, startComp);
            }
            return dest;
        }

        public Vector2 ComputeActiveLandingPosition(Simulation sim, Unit caster)
        {
            if (caster == null) return default;
            if (Leaping && caster.Dash is DashState dash)
            {
                if (sim?.Nav != null && sim.Nav.IsLoaded)
                    return sim.SettleOnNav(dash.Destination, dash.StartZone, dash.StartComponent);
                return dash.Destination;
            }
            return ComputeLandingPosition(sim, caster, caster.CastTarget.Point);
        }

        public float EffectiveBaseDamageMultiplier(Unit caster) =>
            DamageMultiplier + (LeiHengTalents.HasLeiHengRed(caster) ? LeiHengTalents.Red1TanglecleaverBaseBonus : 0f);

        public float SlamDamageMultiplier(LeiHengAmmoKind ammo, int rounds, float speedMult) =>
            SlamDamageMultiplier(null, ammo, rounds, speedMult);

        public float SlamDamageMultiplier(Unit caster, LeiHengAmmoKind ammo, int rounds, float speedMult)
        {
            float bonusPerRound = ammo == LeiHengAmmoKind.Savage ? SavageBonusMultiplier
                : ammo == LeiHengAmmoKind.Tigermark ? TigermarkBonusMultiplier
                : 0f;
            float effectiveSpeedMult = speedMult > 0f ? speedMult : 1f;
            return (EffectiveBaseDamageMultiplier(caster) + bonusPerRound * Math.Max(0, rounds))
                * LeiHengSlashDashBase.DashSpeedDamageFactor(effectiveSpeedMult);
        }

        // The slam lands with the LVL of its leap.
        internal override int HitLevel(Unit caster) => LeapAttackLevel >= 0 ? LeapAttackLevel : EffectiveCombatLevel(caster);

        protected internal override bool CanCast(Simulation sim, Unit caster) => !Leaping;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (!caster.IsAlive || caster.IsComboAnchored) return;

            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);

            var dest = ComputeRawDestination(caster, target.Point);
            float dist = Vector2.Distance(caster.Position, dest);

            var d = LeiHengD.Of(caster);
            int leapLevel = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            LeapAttackLevel = leapLevel;
            LeapLevelClampDelta = (sbyte)clampDelta;
            LeiHengAmmoKind spentKind = LeiHengAmmoKind.None;
            int spent = 0;
            if (d != null)
            {
                if (LeiHengTalents.HasTiantuiStar(caster))
                {
                    spentKind = d.ConsumeOneRound(sim, caster, deferOverheat: true);
                    spent = spentKind != LeiHengAmmoKind.None ? 1 : 0;
                }
                else
                {
                    spent = d.ConsumeAllRounds(sim, caster, out spentKind, deferOverheat: true);
                }
            }
            LeapRoundsSpent = spent;
            LeapAmmo = spent > 0 ? spentKind : LeiHengAmmoKind.None;
            DeferredOverheatRounds = Math.Clamp(spent, 0, 20);

            float speedMult = LeiHengD.ComputeDashSpeedMultiplier(caster, LeapAmmo);
            float speed = Math.Max(1f, LeapSpeed * speedMult);

            LeapOrigin = caster.Position;
            LeapDistance = dist;
            LeapSpeedMult = speedMult;
            Leaping = true;

            var dp = new DashParams
            {
                Duration = dist / speed,
                HitRadius = 0f,
                ForwardRadius = -1f,
                CollisionRadius = LeapCollisionRadius,
                Level = leapLevel,
                LevelClampDelta = (sbyte)clampDelta,
                NoUnitHits = true,
                TerrainMode = DashTerrainMode.PassThroughAndSettle,
            };
            caster.Knockback = null;
            sim.StartDash(caster, this, dest, speed, dp);
            if (caster.Dash == null)
            {
                Leaping = false;
                LeapSpeedMult = 0f;
                LeapAttackLevel = -1;
                LeapLevelClampDelta = 0;
                FlushDeferredOverheat(sim, caster);
            }
        }

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit)
        {
            if (unit != owner || !Leaping || owner.Dash == null) return 0f;
            float dur = owner.Dash.Params.Duration;
            if (dur <= 1e-4f) return 0f;
            int idx = owner.Dash.AbilityIndex;
            if (idx < 0 || idx >= owner.Abilities.Count || owner.Abilities[idx] != this) return 0f;
            float p = Math.Clamp(owner.Dash.Elapsed / dur, 0f, 1f);
            return 4f * LeapArcHeight * p * (1f - p);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            Leaping = false;
            float speedMult = LeapSpeedMult > 0f ? LeapSpeedMult : 1f;
            LeapSpeedMult = 0f;
            try
            {
                if (!caster.IsAlive || (reason != DashEnd.Completed && reason != DashEnd.Duration))
                {
                    FlushDeferredOverheat(sim, caster);
                    return;
                }

                var d = LeiHengD.Of(caster);
                int rounds = Math.Max(0, LeapRoundsSpent);
                int attackLevel = LeapAttackLevel >= 0 ? LeapAttackLevel : EffectiveCombatLevel(caster);
                int clampDelta = LeapAttackLevel >= 0 ? LeapLevelClampDelta : 0;
                float innerRawDmg = LeiHengD.AttackPower(caster) * SlamDamageMultiplier(caster, LeapAmmo, rounds, speedMult);
                float outerRawDmg = innerRawDmg * 0.5f;
                int burnPerRound = LeapAmmo == LeiHengAmmoKind.Savage ? SavageBurnStacks
                    : LeapAmmo == LeiHengAmmoKind.Tigermark ? BurnStacks
                    : 0;
                int burnStacks = burnPerRound * rounds;

                float slamR = SlamRadius + Simulation.HullRadius;
                float outerR = BlastOuterRadius + Simulation.HullRadius;
                float slamR2 = slamR * slamR;
                float outerR2 = outerR * outerR;
                bool hasOuterBlast = rounds > 0 && BlastOuterRadius > SlamRadius;
                float searchR2 = hasOuterBlast ? outerR2 : slamR2;
                var forward = Simulation.SafeForward(caster);
                d?.TriggerBladeDeflection(sim, caster, forward, SlamRadius, 360f);

                var units = sim.Units;
                for (int i = 0; i < units.Count; i++)
                {
                    var enemy = units[i];
                    if (!sim.CanHitEnemy(caster, enemy)) continue;
                    var seen = sim.SeenPosition(caster, enemy);
                    var delta = seen - caster.Position;
                    float distSq = delta.LengthSquared();
                    if (distSq > searchR2) continue;

                    var travel = distSq > 1e-6f ? delta : forward;
                    if (distSq <= slamR2)
                    {
                        var def = sim.ResolveDefense(enemy, attackLevel, travel, caster.Position, canParry: false, out _, seen,
                            blockedDamage: sim.EstimateHitDamage(caster, enemy, innerRawDmg, magical: true),
                            attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                        if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                            continue;

                        float preHitHp = enemy.Health;
                        float dealt = sim.ApplyMagicalDamage(caster, enemy, innerRawDmg);
                        if (sim.WasHitCountered(caster, enemy, dealt)) continue;
                        if (enemy.IsAlive)
                        {
                            d?.AddTremor(sim, caster, enemy, TremorStacks);
                            if (burnStacks > 0)
                                d?.ApplyBurn(sim, caster, enemy, burnStacks);
                            ApplyBlastSlow(sim, caster, enemy);
                            if (SlamStunDuration > 0f)
                                sim.ApplyModifier<StunModifier>(enemy, caster, SlamStunDuration);
                            if (SlamKnockupHeight > 0f && SlamKnockupDuration > 0f && sim.CanDisplaceAfterHit(caster, enemy, preHitHp, dealt))
                                sim.ApplyKnockback(enemy, caster, travel, 0f, SlamKnockupDuration, height: SlamKnockupHeight, source: this);
                            d?.TriggerTremorBurst(sim, caster, enemy, isScorch: false);
                        }
                    }
                    else if (hasOuterBlast)
                    {
                        var def = sim.ResolveDefense(enemy, attackLevel, travel, caster.Position, canParry: false, out _, seen,
                            blockedDamage: sim.EstimateHitDamage(caster, enemy, outerRawDmg, magical: true),
                            attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                        if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                            continue;

                        float dealt = sim.ApplyMagicalDamage(caster, enemy, outerRawDmg);
                        if (sim.WasHitCountered(caster, enemy, dealt)) continue;
                        if (enemy.IsAlive)
                        {
                            if (TremorStacks > 0)
                                d?.AddTremor(sim, caster, enemy, TremorStacks);
                            if (burnStacks > 0)
                                d?.ApplyBurn(sim, caster, enemy, burnStacks);
                            ApplyBlastSlow(sim, caster, enemy);
                        }
                    }
                }

                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this),
                    position: caster.Position, secondaryId: (int)LeapAmmo);
                caster.MoveTarget = null;
                caster.LockRemaining = Math.Max(caster.LockRemaining, 0.30f);
                FlushDeferredOverheat(sim, caster);
            }
            finally
            {
                LeapAttackLevel = -1;
                LeapLevelClampDelta = 0;
            }
        }

        void FlushDeferredOverheat(Simulation sim, Unit caster)
        {
            if (DeferredOverheatRounds <= 0) return;
            int rounds = DeferredOverheatRounds;
            DeferredOverheatRounds = 0;
            if (caster != null && caster.IsAlive)
                LeiHengD.Of(caster)?.AddOverheatStacks(sim, caster, rounds);
        }

        void ApplyBlastSlow(Simulation sim, Unit caster, Unit target)
        {
            if (!(SlowDuration > 0f) || !(SlowPercent > 0f)) return;
            var slow = sim.ApplyModifier<LeiHengSlowModifier>(target, caster, SlowDuration);
            if (slow != null)
            {
                slow.SlowPercent = Math.Max(slow.SlowPercent, SlowPercent);
                slow.TotalDuration = Math.Max(slow.TotalDuration, SlowDuration);
            }
        }

        protected internal override void OnAttackBlockedByDefense(Simulation sim, Unit caster, Unit defender, float estimatedDamage, bool parried) =>
            LeiHengF.Of(caster)?.NotifySkillCombat(sim, caster, defender);

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (subTick || !Simulation.IsEffectivelyStunned(caster)) return;
            if (caster.Dash is DashState d && d.AbilityIndex == caster.abilities.IndexOf(this))
            {
                sim.EndDash(caster, DashEnd.Stunned);
                return;
            }
            Leaping = false;
            LeapSpeedMult = 0f;
            FlushDeferredOverheat(sim, caster);
        }
        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            Leaping = false;
            LeapSpeedMult = 0f;
            DeferredOverheatRounds = 0;
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            Leaping = false;
            LeapSpeedMult = 0f;
            if (caster?.Dash is DashState d && d.AbilityIndex >= 0 && d.AbilityIndex < caster.Abilities.Count
                && caster.Abilities[d.AbilityIndex] == this)
                sim?.EndDash(caster, DashEnd.Interrupted);
            FlushDeferredOverheat(sim, caster);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            DeferredOverheatRounds = 0;
            CancelActive(sim, caster);
            ResetSnapshotState();
        }

        internal override bool HasSnapshotState =>
            Leaping || LeapAmmo != LeiHengAmmoKind.None || LeapRoundsSpent != 0
            || LeapOrigin != default || LeapDistance != 0f || LeapSpeedMult != 0f
            || LeapAttackLevel >= 0 || LeapLevelClampDelta != 0
            || DeferredOverheatRounds != 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(Leaping);
            w.Write((byte)LeapAmmo);
            w.Write((byte)Math.Clamp(LeapRoundsSpent, 0, 32));
            w.Write(LeapOrigin.X);
            w.Write(LeapOrigin.Y);
            w.Write(LeapDistance);
            w.Write(LeapSpeedMult);
            w.Write((sbyte)Math.Clamp(LeapAttackLevel, -1, 5));
            w.Write(LeapLevelClampDelta);
            w.Write(DeferredOverheatRounds);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            Leaping = r.ReadBoolean();
            byte leapAmmoByte = r.ReadByte();
            byte roundsSpent = r.ReadByte();
            var origin = new Vector2(r.ReadSingle(), r.ReadSingle());
            LeapDistance = r.ReadSingle();
            float leapSpeedMult = r.ReadSingle();
            sbyte leapLevel = r.ReadSByte();
            sbyte leapClamp = r.ReadSByte();
            int deferredOverheat = r.ReadInt32();

            if (leapAmmoByte > (byte)LeiHengAmmoKind.Savage
                || roundsSpent > 32
                || !Simulation.IsFinite(origin)
                || !(LeapDistance >= 0f && LeapDistance <= 10000f)
                || !float.IsFinite(leapSpeedMult) || leapSpeedMult < 0f || leapSpeedMult > 5f
                || leapLevel < -1 || leapLevel > 5
                || leapClamp < -5 || leapClamp > 5
                || deferredOverheat < 0 || deferredOverheat > 20)
                throw new InvalidDataException("Bad LeiHengR snapshot state.");

            LeapAmmo = (LeiHengAmmoKind)leapAmmoByte;
            LeapRoundsSpent = roundsSpent;
            LeapOrigin = origin;
            LeapSpeedMult = leapSpeedMult;
            LeapAttackLevel = leapLevel;
            LeapLevelClampDelta = leapClamp;
            DeferredOverheatRounds = deferredOverheat;
        }

        internal override void ResetSnapshotState()
        {
            Leaping = false;
            LeapAmmo = LeiHengAmmoKind.None;
            LeapRoundsSpent = 0;
            LeapOrigin = default;
            LeapDistance = 0f;
            LeapSpeedMult = 0f;
            LeapAttackLevel = -1;
            LeapLevelClampDelta = 0;
            DeferredOverheatRounds = 0;
        }
    }
}
