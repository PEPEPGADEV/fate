using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Trophy Q: the one signature move a caught hero always gives. It is Lancelot's own ability with his STR and at most LVL 2,
    /// never a call into the other hero's code, so no foreign stacks, marks or resources come along.
    /// </summary>
    public abstract class LancelotTechnique : LancelotWeaponAbility
    {
        public override LancelotButton Button => LancelotButton.Hit;
        /// <summary>Loadout whose weapon gives this move (KV "SourceHero"); null for the fallback.</summary>
        public string SourceHero { get; private set; }
        /// <summary>How E and R of this weapon work (KV "WeaponKind"), and what its owner adds to them (KV "Perk").</summary>
        public LancelotTrophyKind TrophyKind { get; private set; }
        public LancelotPerk Perk { get; private set; }

        /// <summary>With «Рыцарь-вор» the stolen Q shows how many times it still works.</summary>
        public override (int current, int max) SlotCounter(Unit caster) =>
            Button == LancelotButton.Hit && LancelotD.Of(caster) is LancelotD d && d.RepeatUsesLeft > 0 ? (d.RepeatUsesLeft, 2) : (0, 0);

        protected void LoadTechnique(string name)
        {
            LoadBase(name);
            SourceHero = HeroData.Ability(name).TryGetValue("SourceHero", out var hero) ? hero as string : null;
            TrophyKind = Named<LancelotTrophyKind>(name, "WeaponKind");
            Perk = Named<LancelotPerk>(name, "Perk");
        }

        static T Named<T>(string ability, string key) where T : struct =>
            !HeroData.Ability(ability).TryGetValue(key, out var value) ? default
            : Enum.TryParse(value as string, out T parsed) ? parsed : throw new InvalidDataException($"{ability}: unknown {key} '{value}'.");
    }

    /// <summary>
    /// A move in two presses. While it waits for the second one, Q belongs to it whatever is in his hands by now. The second press
    /// is a half of the same button: it costs nothing and does not wait for the pause between buttons.
    /// </summary>
    public abstract class LancelotTwoPress : LancelotTechnique, ISlotHighlightAbility
    {
        public abstract bool AwaitsSecondPress(Unit caster);
        /// <summary>Seconds left for the second press, and how many there were.</summary>
        protected abstract float WindowLeft(Unit caster);
        protected abstract float WindowLength { get; }
        protected virtual float SecondCastTime => 0f;
        protected virtual bool CanPressAgain(Unit caster) => true;
        protected abstract void ExecuteFirst(Simulation sim, Unit caster, CastTarget target);
        protected abstract void ExecuteSecond(Simulation sim, Unit caster, CastTarget target);

        protected override float MinCastTime => 0f;
        public override float CastTimeFor(Unit caster) => AwaitsSecondPress(caster) ? SecondCastTime : CastTime;
        public override bool IsExhausted(Simulation sim, Unit caster) => !AwaitsSecondPress(caster) && base.IsExhausted(sim, caster);
        public bool IsSlotHighlighted(Simulation sim, Unit caster) => AwaitsSecondPress(caster);
        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            AwaitsSecondPress(caster) ? CanPressAgain(caster) : base.CanCast(sim, caster);

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            remainingSeconds = WindowLeft(caster);
            return remainingSeconds > 0f ? Math.Clamp(remainingSeconds / WindowLength, 0f, 1f) : -1f;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            if (!AwaitsSecondPress(caster)) base.OnCastStart(sim, caster);
        }

        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster)
        {
            if (!AwaitsSecondPress(caster)) base.ApplyCompleteCooldown(sim, caster);
        }

        protected internal sealed override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (AwaitsSecondPress(caster)) ExecuteSecond(sim, caster, target);
            else ExecuteFirst(sim, caster, target);
        }
    }

    /// <summary>Fallback for everyone without a move of their own: a thrust with a black sword.</summary>
    public sealed class LancelotThrust : LancelotTechnique
    {
        public const string Name = "lancelot_technique_thrust";
        public float Length { get; private set; }
        public float Width { get; private set; }

        public static LancelotThrust FromData()
        {
            var a = new LancelotThrust { Length = LancelotCommon.Value(Name, "length"), Width = LancelotCommon.Value(Name, "width") };
            a.LoadTechnique(Name);
            return a;
        }

        public override float RangeHint => Length;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = LancelotCommon.FaceAim(caster, target.Point);
            EmitCue(sim, caster, LancelotCues.Start);
            var end = caster.Position + dir * Length;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!sim.CanHitEnemy(caster, enemy)) continue;
                if (Simulation.DistanceToSegment(sim.SeenPosition(caster, enemy), caster.Position, end) > Width * 0.5f + enemy.HullRadius) continue;
                if (LancelotCommon.Strike(sim, caster, this, enemy, CombatLevel, dir, DamageMultiplier, out _))
                    EmitCue(sim, caster, LancelotCues.Hit, enemy.Position);
            }
        }
    }

    /// <summary>Thunder dash through everyone: hold to go further and hit harder, release or press again to go.</summary>
    public sealed class LancelotThunder : LancelotTechnique
    {
        public const string Name = "lancelot_technique_thunder";
        public float MinDistance { get; private set; }
        public float MaxDistance { get; private set; }
        public float Speed { get; private set; }
        public float HitRadius { get; private set; }
        public float MinDamageMultiplier { get; private set; }
        public float MaxDamageMultiplier { get; private set; }
        /// <summary>Charge of the running dash, 0..1.</summary>
        public float LaunchProgress { get; private set; }

        public static LancelotThunder FromData()
        {
            var a = new LancelotThunder
            {
                MinDistance = LancelotCommon.Value(Name, "min_distance"),
                MaxDistance = LancelotCommon.Value(Name, "max_distance"),
                Speed = LancelotCommon.Value(Name, "speed"),
                HitRadius = LancelotCommon.Value(Name, "hit_radius"),
                MinDamageMultiplier = LancelotCommon.Value(Name, "min_strength_mult"),
                MaxDamageMultiplier = LancelotCommon.Value(Name, "max_strength_mult"),
            };
            a.LoadTechnique(Name);
            return a;
        }

        // A released charge may be complete at once.
        protected override float MinCastTime => 0f;
        public override float RangeHint => MaxDistance;
        public override bool CanSteerCast => true;
        public override bool SupportsHoldChargeRelease(Unit caster) => true;
        public override bool CastCountsUp => true;
        public override float CastDisplayValue(Unit caster) => Progress(caster) * CastTime;

        public float Progress(Unit caster) =>
            caster.CastRemaining <= 1e-4f || CastTime <= 1e-4f ? 1f : Math.Clamp(1f - caster.CastRemaining / CastTime, 0f, 1f);

        float Scale(float min, float max, float progress) => min + (max - min) * progress;

        protected internal override bool CanCast(Simulation sim, Unit caster) => !caster.IsRooted && base.CanCast(sim, caster);

        public override bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            (caster.Casting == this && caster.IsAlive && !caster.IsStunned) || base.CanUseInCurrentState(sim, caster);

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            handled = caster.Casting == this && caster.IsAlive && !caster.IsStunned;
            if (handled)
            {
                caster.CastTarget = CastTarget.At(target.Point);
                sim.CompleteCast(caster, notifyReaction: true);
            }
            return handled;
        }

        protected internal override bool OnCastAim(Simulation sim, Unit caster, Vector2 point)
        {
            if (!Simulation.TryDirection(caster.Position, point, out _, out _)) return false;
            LancelotCommon.FaceAim(caster, point);
            caster.CastTarget = CastTarget.At(point);
            return true;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            LaunchProgress = Progress(caster);
            var dir = LancelotCommon.FaceAim(caster, target.Point);
            float distance = Scale(MinDistance, MaxDistance, LaunchProgress);
            EmitCue(sim, caster, LancelotCues.Start);
            sim.StartDash(caster, this, caster.Position + dir * distance, Speed,
                LancelotCommon.Dash(caster, CombatLevel, HitRadius, distance, Speed));
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, caster.Strength * Scale(MinDamageMultiplier, MaxDamageMultiplier, LaunchProgress), magical: true);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (LancelotCommon.Damage(sim, caster, target, Scale(MinDamageMultiplier, MaxDamageMultiplier, LaunchProgress), out _))
                EmitCue(sim, caster, LancelotCues.Hit, target.Position);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason) => LaunchProgress = 0f;

        internal override void OnRoundReset(Simulation sim, Unit caster) => LaunchProgress = 0f;

        internal override bool HasSnapshotState => LaunchProgress > 0f;
        internal override void WriteState(BinaryWriter w) => w.Write(LaunchProgress);

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            float progress = r.ReadSingle();
            if (!(progress >= 0f && progress <= 1f)) throw new InvalidDataException("Bad LancelotThunder charge.");
            LaunchProgress = progress;
        }

        internal override void ResetSnapshotState() => LaunchProgress = 0f;
    }

    /// <summary>Home run: a wide swing that sends enemies and their projectiles away.</summary>
    public sealed class LancelotHomeRun : LancelotTechnique
    {
        public const string Name = "lancelot_technique_home_run";
        public float Reach { get; private set; }
        public float Angle { get; private set; }
        public float Knockback { get; private set; }
        public float KnockbackDuration { get; private set; }
        public float BatSpeedMultiplier { get; private set; }
        public float BatMinSpeed { get; private set; }
        public float BatDistance { get; private set; }
        public float BatDuration { get; private set; }

        public static LancelotHomeRun FromData()
        {
            var a = new LancelotHomeRun
            {
                Reach = LancelotCommon.Value(Name, "reach"),
                Angle = LancelotCommon.Value(Name, "angle"),
                Knockback = LancelotCommon.Value(Name, "knockback"),
                KnockbackDuration = LancelotCommon.Value(Name, "knockback_duration"),
                BatSpeedMultiplier = LancelotCommon.Value(Name, "bat_speed_mult"),
                BatMinSpeed = LancelotCommon.Value(Name, "bat_min_speed"),
                BatDistance = LancelotCommon.Value(Name, "bat_distance"),
                BatDuration = LancelotCommon.Value(Name, "bat_duration"),
            };
            a.LoadTechnique(Name);
            return a;
        }

        public override float RangeHint => Reach;
        public override float ConeAngleHintFor(Unit caster) => Angle;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = LancelotCommon.FaceAim(caster, target.Point);
            EmitCue(sim, caster, LancelotCues.Start);
            sim.BatProjectilesInArc(caster, dir, Reach, Angle, maxEnemyLevel: EffectiveCombatLevel(caster),
                BatMinSpeed, BatSpeedMultiplier, BatDistance, BatDuration, levelBonus: 0, maxLevelCap: 5,
                includeOwn: false, includeAlly: false, includeEnemy: true);
            StrikeArc(sim, caster, dir, Reach, Angle, Knockback, KnockbackDuration);
        }
    }
}
