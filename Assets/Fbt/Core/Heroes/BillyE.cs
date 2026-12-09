using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Billy E — Skedaddle: LVL 0 backdash away from cursor (stops on walls; passes through walls with Yellow 2
    /// <see cref="BillyTalents.EscapeArt"/>) + 3 s buff (+600 Q/W range, +600 vision, +40 AGI).
    /// Under D: spends 1 bullet to fire 3 LVL 1 linear fan bullets toward the cursor (with Yellow 2, limits hit enemies' vision to 200 u for 1.5 s).
    /// </summary>
    public sealed class BillyE : Ability
    {
        public const string Name = "billy_skedaddle";
        public const short CueDashPlain = 1;
        public const short CueDashShoot = 2;
        public const short CueBulletHit = 3;
        public const byte VariantFanBullet = 1;

        public int CombatLevel { get; set; } = 1;
        public float DashDistance { get; set; } = 600f;
        public float DashSpeed { get; set; } = 2000f;
        public float BuffDuration { get; set; } = 3f;
        public float BonusRange { get; set; } = 600f;
        public float BonusVision { get; set; } = 600f;
        public float BonusAgi { get; set; } = 10f;
        public int BulletCount { get; set; } = 3;
        public float BulletSpread { get; set; } = 15f;
        public float BulletRange { get; set; } = 900f;
        public float BulletWidth { get; set; } = 70f;
        public float BulletSpeed { get; set; } = 7000f;
        public float BulletAgiMult { get; set; } = 1.20f;

        public bool LastDashUsedD { get; private set; }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public int EffectiveDashDefenseLevel(Unit caster) =>
            BillyTalents.HasSlipGuard(caster) ? Simulation.BoostDefenseLevel(caster, BillyTalents.SlipGuardShieldLevel) : 0;
        public float EffectiveBuffDuration(Unit caster) =>
            BuffDuration + (BillyTalents.HasSteadyAim(caster) ? BillyTalents.SteadyAimBuffDurationBonus : 0f);
        public float EffectiveBonusAgi(Unit caster) =>
            BonusAgi + (BillyTalents.HasSteadyAim(caster) ? BillyTalents.SteadyAimBonusAgi : 0f);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => DashDistance;
        public override bool AimOnHudClick => true;

        public static BillyE FromData() => new BillyE
        {
            CombatLevel = (int)Kv1.Float(HeroData.Ability(Name), "CombatLevel", 1f),
            CastTime = HeroData.Value(Name, "custom_cast_time"),
            Cooldown = HeroData.Value(Name, "custom_cooldown"),
            DashDistance = HeroData.Value(Name, "dash_distance"),
            DashSpeed = HeroData.Value(Name, "dash_speed"),
            BuffDuration = HeroData.Value(Name, "buff_duration"),
            BonusRange = HeroData.Value(Name, "bonus_range"),
            BonusVision = HeroData.Value(Name, "bonus_vision"),
            BonusAgi = HeroData.Value(Name, "bonus_agi"),
            BulletCount = Math.Max(1, (int)HeroData.Value(Name, "bullet_count")),
            BulletSpread = HeroData.Value(Name, "bullet_spread"),
            BulletRange = HeroData.Value(Name, "bullet_range"),
            BulletWidth = HeroData.Value(Name, "bullet_width"),
            BulletSpeed = HeroData.Value(Name, "bullet_speed"),
            BulletAgiMult = HeroData.Value(Name, "bullet_agi_mult"),
        };

        public static BillyE Of(Unit unit)
        {
            if (unit == null) return null;
            var list = unit.Abilities;
            if (unit.Loadout == Loadouts.Billy)
                return list.Count > 2 ? list[2] as BillyE : null;
            for (int i = 0; i < list.Count; i++)
                if (list[i] is BillyE e) return e;
            return null;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var forward = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, forward, instant: true);
            var dashDir = BillyTalents.HasFirstPerson(caster) && target.IsVector && float.IsFinite(target.Angle)
                ? new Vector2(MathF.Cos(target.Angle), MathF.Sin(target.Angle))
                : -forward;
            var shootDir = -dashDir;

            var dash = new DashParams
            {
                Duration = DashSpeed > 1f ? DashDistance / DashSpeed + 0.05f : 0.35f,
                HitRadius = 0f,
                ForwardRadius = -1f,
                CollisionRadius = 0f,
                Level = 0,
                NoUnitHits = true,
                KeepFacing = true,
                TerrainMode = BillyTalents.HasEscapeArt(caster) ? DashTerrainMode.PassThroughAndSettle : DashTerrainMode.Stop,
            };
            int shieldLevel = EffectiveDashDefenseLevel(caster);
            if (shieldLevel > 0)
                sim.ApplyDefense(caster, caster, shieldLevel, dash.Duration, BillyTalents.SlipGuardShieldAngle, ParryKind.None, source: this);
            caster.Knockback = null;
            sim.StartDash(caster, this, caster.Position + dashDir * DashDistance, DashSpeed, dash);
            if (caster.Dash == null && shieldLevel > 0)
                sim.RemoveDefense(caster, this);

            float buffDur = EffectiveBuffDuration(caster);
            var buff = sim.ApplyModifier<BillySkedaddleBuffModifier>(caster, caster, buffDur);
            if (buff != null)
            {
                buff.BonusAgi = EffectiveBonusAgi(caster);
                buff.BonusVision = BonusVision;
                buff.BonusRange = BonusRange;
                buff.TotalDuration = buffDur;
            }

            bool dUsed = BillyD.Of(caster)?.TrySpend(sim, caster, 1, requireArmed: true) ?? false;
            LastDashUsedD = dUsed;
            int idx = caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position,
                secondaryId: dUsed ? CueDashShoot : CueDashPlain);

            if (!dUsed) return;

            int count = Math.Max(1, BulletCount);
            float halfRad = BulletSpread * 0.5f * (MathF.PI / 180f);
            float baseAngle = MathF.Atan2(shootDir.Y, shootDir.X);
            float dur = BulletSpeed > 1f ? BulletRange / BulletSpeed + 0.1f : 0.5f;
            var pp = ProjectileParams.Linear(radius: BulletWidth * 0.5f, level: EffectiveCombatLevel(caster), destroyOnHit: true);
            for (int i = 0; i < count; i++)
            {
                float t = count > 1 ? (float)i / (count - 1) : 0.5f;
                float ang = baseAngle - halfRad + 2f * halfRad * t;
                var dir = new Vector2(MathF.Cos(ang), MathF.Sin(ang));
                var proj = sim.LaunchProjectile(caster, this, dir, BulletSpeed, BulletRange, dur, pp);
                if (proj != null) proj.Variant = VariantFanBullet;
            }
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            sim.RemoveDefense(caster, this);
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            return sim.EstimateHitDamage(attacker, target, attacker.Agility * BulletAgiMult, magical: true);
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            float raw = attacker.Agility * BulletAgiMult;
            float dealt = sim.ApplyMagicalDamage(attacker, target, raw);
            if (sim.WasHitCountered(attacker, target, dealt)) return;
            if (BillyTalents.HasEscapeArt(attacker) && target.IsAlive)
            {
                var blind = sim.ApplyModifier<BillyEscapeBlindModifier>(target, attacker, BillyTalents.EscapeArtBlindDuration);
                if (blind != null)
                {
                    blind.VisionCap = BillyTalents.EscapeArtVisionCap;
                    blind.TotalDuration = BillyTalents.EscapeArtBlindDuration;
                }
            }
            int idx = source.abilities.IndexOf(this);
            sim.EmitEvent(source.Id, SimEventKind.AbilityCue, idx, position: target.Position, secondaryId: CueBulletHit);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster) => LastDashUsedD = false;
        internal override bool HasSnapshotState => LastDashUsedD;
        internal override void ResetSnapshotState() => LastDashUsedD = false;
        internal override void WriteState(BinaryWriter w) => w.Write(LastDashUsedD);
        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster) => LastDashUsedD = r.ReadBoolean();
    }
}
