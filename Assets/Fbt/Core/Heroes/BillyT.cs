using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum ThundererStage : byte { None, Ambush, Firing }

    /// <summary>
    /// Billy T — Thunderer (LVL 2, Magical; unlocked by Yellow 3 <see cref="BillyTalents.Thunderer"/>): 6 s ambush stance
    /// NOT broken by stun or silence, with a 30° cone growing 0 → 2500 u over 1 s (granting cone vision). Own order after
    /// 0.3 s grace cancels ambush. When any enemy hero inside the cone starts any non-item ability (even invisible or invulnerable),
    /// fires 3 tracking LVL 2 shots bypassing invulnerability: AGI-scaled damage + 0.5 s stun + 3 s mark (-7.5% MR per hole stack,
    /// fog reveal, bullet holes) + -100% MS slow.
    /// </summary>
    public sealed class BillyT : Ability, IEnemyCastReactionAbility
    {
        public const string Name = "billy_thunderer";
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.WindBlade;
        public const int CueAmbushStart = 1;
        public const int CueAmbushEnd = 2;
        public const int CueTrigger = 3;
        public const int CueShot = 4;
        public const int CueHit = 5;
        public const byte VariantShot = 1;

        public static short EncodeCue(int kind, int targetId = -1) =>
            (short)((kind << 10) | (targetId >= 0 ? (targetId & 0x3FF) : 0x3FF));

        public static void DecodeCue(int secondaryId, out int kind, out int targetId)
        {
            kind = (secondaryId >> 10) & 0x1F;
            int raw = secondaryId & 0x3FF;
            targetId = raw == 0x3FF ? -1 : raw;
        }

        public int CombatLevel { get; set; } = 2;
        public float AmbushDuration { get; set; } = 6f;
        public float CancelGrace { get; set; } = 0.3f;
        public float ConeAngle { get; set; } = 30f;
        public float MaxRange { get; set; } = 2500f;
        public float GrowTime { get; set; } = 1f;
        public float FireDelay { get; set; } = 0.2f;
        public int ShotCount { get; set; } = 3;
        public float ShotInterval { get; set; } = 0.1f;
        public float ShotSpeed { get; set; } = 8000f;
        public float ShotAgiMult { get; set; } = 2.40f;
        public float StunDuration { get; set; } = 0.5f;
        public float MarkDuration { get; set; } = 3f;
        public float MrReductionPct { get; set; } = 7.5f;
        public float SlowPct { get; set; } = 100f;

        public ThundererStage Stage { get; private set; }
        public float StageElapsed { get; private set; }
        public Vector2 AimDir { get; private set; } = Vector2.UnitX;
        public int TargetUnitId { get; private set; } = -1;
        public int ShotsFired { get; private set; }
        public float NextShotTime { get; private set; }

        public float CurrentRange => Stage == ThundererStage.Ambush
            ? MaxRange * (GrowTime > 1e-4f ? Math.Clamp(StageElapsed / GrowTime, 0f, 1f) : 1f)
            : (Stage == ThundererStage.Firing ? MaxRange : 0f);

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => MaxRange;
        public override float ConeAngleHintFor(Unit caster) => ConeAngle;
        public override bool AimOnHudClick => true;
        public override bool IsCounterAbility(Unit caster) => true;
        internal override bool IsHiddenSlot(Unit caster) => !BillyTalents.HasThunderer(caster);
        protected internal override bool CanCast(Simulation sim, Unit caster) => BillyTalents.HasThunderer(caster);

        internal override bool BlocksActions(Unit caster) => Stage != ThundererStage.None;
        internal override bool IgnoresStunDuringActive(Unit caster) => Stage != ThundererStage.None;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Stage == ThundererStage.Ambush && AmbushDuration > 1e-4f)
            {
                remainingSeconds = Math.Max(0f, AmbushDuration - StageElapsed);
                return Math.Clamp(remainingSeconds / AmbushDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        public static BillyT FromData() => new BillyT
        {
            CombatLevel = (int)Kv1.Float(HeroData.Ability(Name), "CombatLevel", 2f),
            CastTime = HeroData.Value(Name, "custom_cast_time"),
            Cooldown = HeroData.Value(Name, "custom_cooldown"),
            AmbushDuration = HeroData.Value(Name, "ambush_duration"),
            CancelGrace = HeroData.Value(Name, "cancel_grace"),
            ConeAngle = HeroData.Value(Name, "cone_angle"),
            MaxRange = HeroData.Value(Name, "max_range"),
            GrowTime = HeroData.Value(Name, "grow_time"),
            FireDelay = HeroData.Value(Name, "fire_delay"),
            ShotCount = Math.Max(1, (int)HeroData.Value(Name, "shot_count")),
            ShotInterval = HeroData.Value(Name, "shot_interval"),
            ShotSpeed = HeroData.Value(Name, "shot_speed"),
            ShotAgiMult = HeroData.Value(Name, "shot_agi_mult"),
            StunDuration = HeroData.Value(Name, "stun_duration"),
            MarkDuration = HeroData.Value(Name, "mark_duration"),
            MrReductionPct = HeroData.Value(Name, "mr_reduction_pct"),
            SlowPct = HeroData.Value(Name, "slow_pct"),
        };

        public static BillyT Of(Unit unit)
        {
            if (unit == null) return null;
            var list = unit.Abilities;
            if (unit.Loadout == Loadouts.Billy)
                return list.Count > 6 ? list[6] as BillyT : null;
            for (int i = 0; i < list.Count; i++)
                if (list[i] is BillyT t) return t;
            return null;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            AimDir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, AimDir, instant: true);
            caster.MoveTarget = null;
            Stage = ThundererStage.Ambush;
            StageElapsed = 0f;
            TargetUnitId = -1;
            ShotsFired = 0;
            NextShotTime = 0f;

            int abIdx = caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abIdx, position: caster.Position,
                secondaryId: EncodeCue(CueAmbushStart));
        }

        internal override bool TryModifyVision(Unit owner, float baseRadius, out VisionProfile profile)
        {
            if (owner == null || !owner.IsAlive || Stage != ThundererStage.Ambush || baseRadius <= 0f)
            {
                profile = default;
                return false;
            }
            float cosHalf = MathF.Cos(ConeAngle * 0.5f * (MathF.PI / 180f));
            profile = VisionProfile.Directional(baseRadius, Math.Max(baseRadius, CurrentRange), AimDir, cosHalf, cosHalf, unobstructed: true, hideEnemyCone: true);
            return true;
        }

        internal override bool OnOwnerOrder(Simulation sim, Unit caster, Order order)
        {
            if (Stage != ThundererStage.Ambush) return false;
            if (StageElapsed < CancelGrace) return true;
            EndAmbush(sim, caster, emitEnd: true);
            return order.Kind == OrderKind.Stop;
        }

        void IEnemyCastReactionAbility.OnEnemyCastStarted(Simulation sim, Unit owner, Unit enemy, bool isItem)
        {
            if (isItem || Stage != ThundererStage.Ambush || !owner.IsAlive) return;
            if (enemy == null || !enemy.IsAlive || enemy.Kind != UnitKind.Hero || !owner.IsSkillOpponent(enemy) || enemy.IsComboProtected)
                return;

            float range = CurrentRange;
            if (range <= 1f) return;
            var delta = enemy.Position - owner.Position;
            float forward = Vector2.Dot(delta, AimDir);
            if (forward < 0f || forward > range) return;
            float halfRad = Math.Clamp(ConeAngle, 2f, 170f) * 0.5f * (MathF.PI / 180f);
            float side = MathF.Abs(delta.X * AimDir.Y - delta.Y * AimDir.X);
            if (side > forward * MathF.Tan(halfRad) + enemy.HullRadius) return;
            if (delta.LengthSquared() > 1e-4f)
                Simulation.Face(owner, Vector2.Normalize(delta), instant: true);

            Stage = ThundererStage.Firing;
            StageElapsed = 0f;
            TargetUnitId = enemy.Id;
            ShotsFired = 0;
            NextShotTime = FireDelay;
            float totalLock = FireDelay + Math.Max(0, ShotCount - 1) * ShotInterval + 0.2f;
            owner.LockRemaining = totalLock;

            int abIdx = owner.abilities.IndexOf(this);
            sim.EmitEvent(owner.Id, SimEventKind.AbilityCue, abIdx, position: enemy.Position,
                secondaryId: EncodeCue(CueTrigger, enemy.Id));
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (Stage == ThundererStage.None) return;
            if (!caster.IsAlive)
            {
                EndAmbush(sim, caster, emitEnd: false);
                return;
            }

            StageElapsed += dt;
            if (Stage == ThundererStage.Ambush)
            {
                Simulation.Face(caster, AimDir, instant: true);
                if (StageElapsed >= AmbushDuration - 1e-4f)
                    EndAmbush(sim, caster, emitEnd: true);
                return;
            }

            if (Stage == ThundererStage.Firing)
            {
                var target = sim.GetUnit(TargetUnitId);
                if (target != null && target.IsAlive && Simulation.TryDirection(caster.Position, target.Position, out var toTarget, out _))
                    Simulation.Face(caster, toTarget, instant: true);

                while (ShotsFired < ShotCount && StageElapsed >= NextShotTime - 1e-4f)
                {
                    LaunchShot(sim, caster, target);
                    ShotsFired++;
                    NextShotTime += ShotInterval;
                }

                float totalLock = FireDelay + Math.Max(0, ShotCount - 1) * ShotInterval + 0.2f;
                caster.LockRemaining = Math.Max(0f, totalLock - StageElapsed);
                if (ShotsFired >= ShotCount && StageElapsed >= totalLock - 1e-4f)
                {
                    Stage = ThundererStage.None;
                    StageElapsed = 0f;
                    TargetUnitId = -1;
                    ShotsFired = 0;
                    NextShotTime = 0f;
                    caster.LockRemaining = 0f;
                }
            }
        }

        void LaunchShot(Simulation sim, Unit caster, Unit target)
        {
            if (target == null || !target.IsAlive || !target.IsTargetable || target.IsComboProtected) return;
            int abIdx = caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abIdx, position: target.Position,
                secondaryId: EncodeCue(CueShot, target.Id));

            var tp = ProjectileParams.Tracking(target.Id, radius: 48f, level: EffectiveCombatLevel(caster));
            tp.BypassInvulnerability = true;
            var proj = sim.LaunchTrackingProjectile(caster, this, target, ShotSpeed, 2.5f, tp);
            if (proj != null) proj.Variant = VariantShot;
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            return sim.EstimateHitDamage(attacker, target, attacker.Agility * ShotAgiMult, magical: true);
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            float raw = attacker.Agility * ShotAgiMult;
            float dealt = sim.ApplyMagicalDamage(attacker, target, raw, bypassInvulnerability: true, isDirect: true);
            if (sim.IsAuthority ? dealt <= 0f : sim.IsCounterBlocked(attacker, target)) return;
            sim.ApplyModifier<StunModifier>(target, attacker, StunDuration, isDirect: true, bypassInvulnerability: true);

            bool hadMark = false;
            for (int i = 0; i < target.modifiers.Count; i++)
                if (target.modifiers[i] is BillyThundererMarkModifier m && m.Caster == attacker) { hadMark = true; break; }
            var mark = sim.ApplyModifier<BillyThundererMarkModifier>(target, attacker, MarkDuration, isDirect: true, bypassInvulnerability: true);
            if (mark != null)
            {
                mark.MrReductionPct = MrReductionPct;
                mark.TotalDuration = MarkDuration;
                mark.Holes = hadMark ? (byte)Math.Min(3, mark.Holes + 1) : (byte)1;
            }

            var slow = sim.ApplyModifier<BillyThundererSlowModifier>(target, attacker, MarkDuration, isDirect: true, bypassInvulnerability: true);
            if (slow != null)
            {
                slow.SlowPercent = SlowPct;
                slow.TotalDuration = MarkDuration;
            }

            int abIdx = source.abilities.IndexOf(this);
            sim.EmitEvent(source.Id, SimEventKind.AbilityCue, abIdx, position: target.Position,
                secondaryId: EncodeCue(CueHit, target.Id));
        }

        void EndAmbush(Simulation sim, Unit caster, bool emitEnd)
        {
            if (Stage == ThundererStage.None) return;
            Stage = ThundererStage.None;
            StageElapsed = 0f;
            TargetUnitId = -1;
            ShotsFired = 0;
            NextShotTime = 0f;
            caster.LockRemaining = 0f;
            if (emitEnd)
            {
                int abIdx = caster.abilities.IndexOf(this);
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abIdx, position: caster.Position,
                    secondaryId: EncodeCue(CueAmbushEnd));
            }
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => EndAmbush(sim, caster, emitEnd: false);
        internal override void CancelActive(Simulation sim, Unit caster) => EndAmbush(sim, caster, emitEnd: false);

        internal override bool HasSnapshotState =>
            Stage != ThundererStage.None || StageElapsed != 0f || TargetUnitId != -1 || ShotsFired != 0 || NextShotTime != 0f;

        internal override void ResetSnapshotState()
        {
            Stage = ThundererStage.None;
            StageElapsed = NextShotTime = 0f;
            AimDir = Vector2.UnitX;
            TargetUnitId = -1;
            ShotsFired = 0;
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(StageElapsed);
            w.Write(AimDir.X);
            w.Write(AimDir.Y);
            w.Write(TargetUnitId);
            w.Write((byte)Math.Clamp(ShotsFired, 0, 255));
            w.Write(NextShotTime);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte st = r.ReadByte();
            float elapsed = r.ReadSingle();
            var dir = new Vector2(r.ReadSingle(), r.ReadSingle());
            int tid = r.ReadInt32();
            int fired = r.ReadByte();
            float nextTime = r.ReadSingle();
            if (st > (byte)ThundererStage.Firing || !(elapsed >= 0f && elapsed <= 30f)
                || !Simulation.IsFinite(dir) || dir.LengthSquared() < 1e-6f
                || (tid != -1 && sim.GetUnit(tid) == null)
                || fired > 16 || !(nextTime >= 0f && nextTime <= 30f))
                throw new InvalidDataException("Bad BillyT state.");
            Stage = (ThundererStage)st;
            StageElapsed = elapsed;
            AimDir = Vector2.Normalize(dir);
            TargetUnitId = tid;
            ShotsFired = fired;
            NextShotTime = nextTime;
        }
    }
}
