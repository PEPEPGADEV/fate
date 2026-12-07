using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Metal Bat R (metal_bat_r — Dragon Thrashing):
    /// Steerable 0.46 s cast (accelerated by Fighting Spirit), 20.0 s CD, LVL 2 (no bonus LVL from Spirit).
    /// Heavy overhead ground smash across a 620 × 220 u shockwave line and a 330 u crater 330 u ahead:
    /// deals 2.0 × STR + 0.65 s stun + 460 u knockback (height 160 u, aimed toward clicked point w/ Pro Athlete),
    /// bats all projectiles in line at 2.0× speed, launches up to 2 street/airborne objects (3 w/ Red 2 Technicality)
    /// within 460 u of impact, AND pops up 2 airborne street objects (3 w/ Red 2 Technicality; cast-iron manhole covers
    /// on roads; LVL 1 shields, LVL 2 w/ Pitch King) right in front of Metal Bat ready to be batted by Q!
    /// </summary>
    public sealed class MetalBatR : Ability
    {
        public const string Name = "metal_bat_r";
        public const int CueSlam = 1;
        public const int MaxPropsLaunched = 2;

        public int CombatLevel { get; set; } = 2;
        public float LineLength { get; private set; } = 620f;
        public float LineWidth { get; private set; } = 220f;
        public float CraterCenterOffset { get; private set; } = 330f;
        public float CraterRadius { get; private set; } = 330f;
        public float PropLaunchRadius { get; private set; } = 460f;
        public int PopPropCount { get; private set; } = 2;
        public float PopAirDuration { get; private set; } = 1.25f;
        public float PopPeakHeight { get; private set; } = 220f;
        public float DamageMultiplier { get; private set; } = 1.5f;
        public float StunDuration { get; private set; } = 0.65f;
        public float KnockbackDistance { get; private set; } = 460f;
        public float KnockbackDuration { get; private set; } = 0.36f;
        public float KnockbackHeight { get; private set; } = 160f;

        public byte PopVariant { get; private set; }

        public static MetalBatR Of(Unit unit) => unit?.FindAbility<MetalBatR>();

        public static MetalBatR FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            return new MetalBatR
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 2f)),
                CastTime = Kv1.Float(v, "custom_cast_time", 0.46f),
                Cooldown = Kv1.Float(v, "custom_cooldown", 20.0f),
                LineLength = Math.Max(80f, Kv1.Float(v, "line_length", 620f)),
                LineWidth = Math.Max(40f, Kv1.Float(v, "line_width", 220f)),
                CraterCenterOffset = Math.Max(0f, Kv1.Float(v, "crater_center_offset", 330f)),
                CraterRadius = Math.Max(60f, Kv1.Float(v, "crater_radius", 330f)),
                PropLaunchRadius = Math.Max(60f, Kv1.Float(v, "prop_launch_radius", 460f)),
                PopPropCount = Math.Clamp((int)Kv1.Float(v, "pop_prop_count", 2f), 0, 6),
                PopAirDuration = Math.Max(0.3f, Kv1.Float(v, "pop_air_duration", 1.25f)),
                PopPeakHeight = Math.Max(40f, Kv1.Float(v, "pop_peak_height", 220f)),
                DamageMultiplier = Kv1.Float(v, "damage_multiplier", 1.5f),
                StunDuration = Math.Max(0f, Kv1.Float(v, "stun_duration", 0.65f)),
                KnockbackDistance = Math.Max(0f, Kv1.Float(v, "knockback_distance", 460f)),
                KnockbackDuration = Math.Max(0.05f, Kv1.Float(v, "knockback_duration", 0.36f)),
                KnockbackHeight = Math.Max(0f, Kv1.Float(v, "knockback_height", 160f)),
            };
        }

        public int EffectiveMaxPropsLaunched(Unit caster) =>
            MaxPropsLaunched + (MetalBatTalents.HasTechnicality(caster) ? MetalBatTalents.TechnicalityBonusProps : 0);

        public int EffectivePopPropCount(Unit caster) =>
            PopPropCount + (MetalBatTalents.HasTechnicality(caster) ? MetalBatTalents.TechnicalityBonusRPopProps : 0);

        protected override float MinCastTime => CastTime * MetalBatD.MinCastSpeedScale;
        public override float CastTimeFor(Unit caster) => CastTime * MetalBatD.CastTimeScaleFor(caster);
        public override float CastAnimationRateScale(Unit caster) => MetalBatD.CastSpeedMultiplierFor(caster);

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => LineLength;
        public override float AreaHint => CraterRadius;
        public override bool AimOnHudClick => true;
        public override bool CanSteerCast => true;
        internal override bool CollidesKnockbackWithUnits => true;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override bool OnCastAim(Simulation sim, Unit caster, Vector2 point)
        {
            if (!Simulation.TryDirection(caster.Position, point, out var dir, out _)) return false;
            Simulation.Face(caster, dir, instant: false);
            caster.CastTarget = CastTarget.At(point);
            return true;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);

            int attackLvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            var lineEnd = caster.Position + dir * LineLength;
            var craterPos = caster.Position + dir * CraterCenterOffset;
            float halfWidth = LineWidth * 0.5f;

            var d = MetalBatD.Of(caster);
            uint castGroup = d != null ? d.BeginCastKnockbackGroup() : 0;
            if (d != null)
            {
                d.BatProjectilesInLine(sim, caster, caster.Position, lineEnd, halfWidth, attackLvl + 1,
                    speedMultiplier: 2.0f, clickPoint: target.Point, castGroup: castGroup);
                // R launches at most 2 street/airborne objects around impact (3 w/ Red 2 Technicality).
                d.LaunchPropsInRadius(sim, caster, craterPos, PropLaunchRadius, dir, maxProps: EffectiveMaxPropsLaunched(caster), clickPoint: target.Point, castGroup: castGroup);
            }

            // Pop 2 airborne street objects (3 w/ Technicality) right in front of Metal Bat (manhole covers on roads; shield + Q batting targets).
            PopAirborneDebris(sim, caster, dir, EffectivePopPropCount(caster));

            float rawDmg = MetalBatD.AttackPower(caster) * DamageMultiplier;
            float lineReach = halfWidth + Simulation.HullRadius;
            float craterReachSq = (CraterRadius + Simulation.HullRadius) * (CraterRadius + Simulation.HullRadius);
            var catchAbility = MetalBatTCatch.Of(caster);

            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var enemy = units[i];
                if (!sim.CanHitEnemy(caster, enemy)) continue;
                var seen = sim.SeenPosition(caster, enemy);

                bool inLine = Simulation.DistanceToSegment(seen, caster.Position, lineEnd) <= lineReach;
                bool inCrater = Vector2.DistanceSquared(seen, craterPos) <= craterReachSq;
                if (!inLine && !inCrater) continue;

                var kbDir = MetalBatD.ResolveAimedLaunchDir(caster, enemy.Position, target.Point, dir);
                var def = sim.ResolveDefense(enemy, attackLvl, kbDir, caster.Position, canParry: false, out _, seen,
                    blockedDamage: sim.EstimateHitDamage(caster, enemy, rawDmg, magical: true),
                    attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                float preHp = enemy.Health;
                float dealt = sim.ApplyMagicalDamage(caster, enemy, rawDmg);
                if (sim.WasHitCountered(caster, enemy, dealt)) continue;

                if (enemy.IsAlive && StunDuration > 0f)
                    sim.ApplyModifier<StunModifier>(enemy, caster, StunDuration);
                if ((KnockbackDistance > 0f || KnockbackHeight > 0f) && KnockbackDuration > 0f && sim.CanDisplaceAfterHit(caster, enemy, preHp, dealt))
                {
                    sim.ApplyKnockback(enemy, caster, kbDir, KnockbackDistance, KnockbackDuration, height: KnockbackHeight, source: this);
                    d?.MarkCastKnockback(enemy.Id, castGroup);
                    catchAbility?.TrackHero(enemy.Id, enemy.Position, kbDir);
                }
            }

            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this),
                position: craterPos, secondaryId: CueSlam);
        }

        void PopAirborneDebris(Simulation sim, Unit caster, Vector2 dir, int count)
        {
            if (count <= 0) return;
            byte shieldLvl = (byte)Math.Clamp(
                Simulation.BoostDefenseLevel(caster, 1 + (MetalBatTalents.HasPitchKing(caster) ? 1 : 0)), 1, 5);
            float baseYaw = MathF.Atan2(dir.Y, dir.X);

            for (int i = 0; i < count; i++)
            {
                float frac = count == 1 ? 0f : (i / (float)(count - 1)) * 2f - 1f; // -1 .. +1
                float angRad = frac * (34f * MathF.PI / 180f);
                float cos = MathF.Cos(angRad);
                float sin = MathF.Sin(angRad);
                var offsetDir = new Vector2(dir.X * cos - dir.Y * sin, dir.X * sin + dir.Y * cos);
                float dist = count == 1 ? 190f : (185f + (1f - MathF.Abs(frac)) * 55f); // 185 u sides, 240 u center (inside Q 290 u)
                float peak = PopPeakHeight * (0.90f + 0.14f * (1f - MathF.Abs(frac)));
                var spawnPos = caster.Position + offsetDir * dist;

                byte variant = PopVariant;
                var kind = MetalBatW.ResolveTossKindForSurface(sim, spawnPos, caster.Position, ref variant);
                PopVariant = variant;

                sim.SpawnAirborneProp(caster, kind, spawnPos, baseYaw + angRad, PopAirDuration, peak, shieldLvl);
            }
        }

        protected internal override void OnKnockbackWallHit(Simulation sim, Unit caster, Unit target) =>
            MetalBatD.Of(caster)?.HandleWallSlam(sim, caster, this, target);
        protected internal override void OnKnockbackUnitHit(Simulation sim, Unit caster, Unit knocked, Unit hitUnit) =>
            MetalBatD.Of(caster)?.HandleUnitCollision(sim, caster, this, knocked, hitUnit);
        protected internal override void OnKnockbackPropHit(Simulation sim, Unit caster, Unit knocked, int propId) =>
            MetalBatD.Of(caster)?.HandlePropCollision(sim, caster, this, knocked, propId);

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (caster?.Casting == this) sim?.CancelCast(caster, startCooldown: false);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            CancelActive(sim, caster);
            PopVariant = 0;
        }

        internal override bool HasSnapshotState => PopVariant != 0;
        internal override void WriteState(BinaryWriter w) => w.Write(PopVariant);
        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster) => PopVariant = r.ReadByte();
        internal override void ResetSnapshotState() => PopVariant = 0;
    }
}
