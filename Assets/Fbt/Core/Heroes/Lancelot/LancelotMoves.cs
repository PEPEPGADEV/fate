using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    // E of a stolen weapon, one per kind of weapon. The hero it came from may add one feature of their own (LancelotPerk).

    interface ILancelotTrophyMove : ILancelotMove
    {
        LancelotTrophyKind Kind { get; }
    }

    /// <summary>An E in two presses; the second one is a half of the same button.</summary>
    public abstract class LancelotTwoPressMove : LancelotRecast, ILancelotTrophyMove
    {
        public sealed override LancelotButton Button => LancelotButton.Move;
        LancelotTrophyKind ILancelotTrophyMove.Kind => MoveKind;
        protected abstract LancelotTrophyKind MoveKind { get; }

        // One E locks the others, so the cooldown is already running when the second press comes.
        public override bool CanBypassCooldown(Unit caster) => AwaitsSecondPress(caster);
        public override bool IsReadyFor(Unit caster) => AwaitsSecondPress(caster) || base.IsReadyFor(caster);
        protected override bool CanPressAgain(Unit caster) => !caster.IsRooted;
        protected internal override bool CanCast(Simulation sim, Unit caster) => !caster.IsRooted && base.CanCast(sim, caster);
        protected bool IsDashing(Unit caster) => caster.Dash != null && caster.Dash.AbilityIndex == caster.abilities.IndexOf(this);
        protected override bool HoldsWindow(Unit caster) => base.HoldsWindow(caster) || IsDashing(caster);
        protected void LockOthers(Unit caster) => LancelotD.Of(caster)?.LockMoves(caster, this);
    }

    /// <summary>Sword: a cut straight through everyone on the way. Ikki's leaves a shadow at the start to return to.</summary>
    public sealed class LancelotTrophyCut : LancelotTwoPressMove
    {
        public const string Name = "lancelot_trophy_cut";
        protected override LancelotTrophyKind MoveKind => LancelotTrophyKind.Sword;
        public float Distance { get; private set; }
        public float Speed { get; private set; }
        public float HitRadius { get; private set; }
        /// <summary>Where the shadow stands while <see cref="LancelotTwoPress.AwaitsSecondPress"/>.</summary>
        public Vector2 Origin { get; private set; }

        public static LancelotTrophyCut FromData()
        {
            var a = new LancelotTrophyCut
            {
                Distance = LancelotCommon.Value(Name, "distance"),
                Speed = LancelotCommon.Value(Name, "speed"),
                HitRadius = LancelotCommon.Value(Name, "hit_radius"),
            };
            a.LoadRecast(Name);
            return a;
        }

        public override float RangeHint => Distance;
        protected override bool CanPressAgain(Unit caster) => base.CanPressAgain(caster) && !caster.IsTeleportLocked;

        protected override void ExecuteFirst(Simulation sim, Unit caster, CastTarget target)
        {
            LockOthers(caster);
            var dir = LancelotCommon.FaceAim(caster, target.Point);
            if (LancelotD.PerkOf(caster) == LancelotPerk.Return)
            {
                Origin = caster.Position;
                OpenWindow();
            }
            EmitCue(sim, caster, LancelotCues.Start);
            sim.StartDash(caster, this, caster.Position + dir * Distance, Speed, LancelotCommon.Dash(caster, CombatLevel, HitRadius, Distance, Speed));
        }

        protected override void ExecuteSecond(Simulation sim, Unit caster, CastTarget target)
        {
            CloseWindow();
            if (!CanPressAgain(caster)) return;
            var from = caster.Position;
            sim.DisplaceUnit(caster, this);
            caster.MoveTarget = null;
            sim.EmitEvent(caster.Id, SimEventKind.Blink, caster.abilities.IndexOf(this), position: from);
            caster.SnapPosition(sim.FindClearSpace(caster, sim.ClampBlink(from, Origin)), sim.Tick);
            Simulation.Face(caster, Simulation.SafeDirection(caster.Position, from, caster.Facing, out _), instant: true);
            EmitCue(sim, caster, LancelotCues.Second, caster.Position);
        }

        protected override void OnWindowOver(Simulation sim, Unit caster) => EmitCue(sim, caster, LancelotCues.Faded, Origin);

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, caster.Strength * DamageMultiplier, magical: true);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (LancelotCommon.Damage(sim, caster, target, DamageMultiplier, out _))
                EmitCue(sim, caster, LancelotCues.Hit, target.Position);
        }

        internal override void WriteState(BinaryWriter w)
        {
            base.WriteState(w);
            WritePoint(w, Origin);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            base.ReadState(r, sim, caster);
            Origin = ReadPoint(r);
        }

        internal override void ResetSnapshotState()
        {
            base.ResetSnapshotState();
            Origin = default;
        }
    }

    /// <summary>Knife: two short dashes, the second one in any direction.</summary>
    public sealed class LancelotKnifeStep : LancelotTwoPressMove
    {
        public const string Name = "lancelot_trophy_knife";
        protected override LancelotTrophyKind MoveKind => LancelotTrophyKind.Knife;
        public float Distance { get; private set; }
        public float Speed { get; private set; }
        public float HitRadius { get; private set; }

        public static LancelotKnifeStep FromData()
        {
            var a = new LancelotKnifeStep
            {
                Distance = LancelotCommon.Value(Name, "distance"),
                Speed = LancelotCommon.Value(Name, "speed"),
                HitRadius = LancelotCommon.Value(Name, "hit_radius"),
            };
            a.LoadRecast(Name);
            return a;
        }

        public override float RangeHint => Distance;

        protected override void ExecuteFirst(Simulation sim, Unit caster, CastTarget target)
        {
            LockOthers(caster);
            OpenWindow();
            EmitCue(sim, caster, LancelotCues.Start);
            Go(sim, caster, target);
        }

        protected override void ExecuteSecond(Simulation sim, Unit caster, CastTarget target)
        {
            CloseWindow();
            if (!CanPressAgain(caster)) return;
            EmitCue(sim, caster, LancelotCues.Second, caster.Position);
            Go(sim, caster, target);
        }

        void Go(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = LancelotCommon.FaceAim(caster, target.Point);
            sim.StartDash(caster, this, caster.Position + dir * Distance, Speed, LancelotCommon.Dash(caster, CombatLevel, HitRadius, Distance, Speed));
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, caster.Strength * DamageMultiplier, magical: true);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (LancelotCommon.Damage(sim, caster, target, DamageMultiplier, out _))
                EmitCue(sim, caster, LancelotCues.Hit, target.Position);
        }
    }

    /// <summary>Heavy blade: a step and a blow all around. Lei Heng's throws up, Valencina's rings once more on the beat.</summary>
    public sealed class LancelotHeavySlam : LancelotTwoPressMove
    {
        public const string Name = "lancelot_trophy_slam";
        protected override LancelotTrophyKind MoveKind => LancelotTrophyKind.Heavy;
        public float Distance { get; private set; }
        public float MinDistance { get; private set; }
        public float Speed { get; private set; }
        public float SlamRadius { get; private set; }
        public float Knockback { get; private set; }
        public float KnockbackDuration { get; private set; }
        public float LaunchDuration { get; private set; }
        public float LaunchHeight { get; private set; }
        public float BeatMultiplier { get; private set; }
        /// <summary>The beat, in seconds after the blow.</summary>
        public float BeatStart { get; private set; }
        public float BeatLength { get; private set; }

        public static LancelotHeavySlam FromData()
        {
            var a = new LancelotHeavySlam
            {
                Distance = LancelotCommon.Value(Name, "distance"),
                MinDistance = LancelotCommon.Value(Name, "min_distance"),
                Speed = LancelotCommon.Value(Name, "speed"),
                SlamRadius = LancelotCommon.Value(Name, "slam_radius"),
                Knockback = LancelotCommon.Value(Name, "knockback"),
                KnockbackDuration = LancelotCommon.Value(Name, "knockback_duration"),
                LaunchDuration = LancelotCommon.Value(Name, "launch_duration"),
                LaunchHeight = LancelotCommon.Value(Name, "launch_height"),
                BeatMultiplier = LancelotCommon.Value(Name, "beat_strength_mult"),
                BeatStart = LancelotCommon.Value(Name, "beat_start"),
                BeatLength = LancelotCommon.Value(Name, "beat_length"),
            };
            a.LoadRecast(Name);
            return a;
        }

        public override float RangeHint => Distance;
        public override float AreaHint => SlamRadius;

        public bool IsOnBeat
        {
            get
            {
                float since = Window - WindowRemaining;
                return WindowRemaining > 0f && since + 1e-4f >= BeatStart && since <= BeatStart + BeatLength + 1e-4f;
            }
        }

        protected override void ExecuteFirst(Simulation sim, Unit caster, CastTarget target)
        {
            LockOthers(caster);
            var dir = LancelotCommon.FaceAim(caster, target.Point);
            float distance = Math.Clamp(Vector2.Distance(caster.Position, target.Point), MinDistance, Distance);
            var dash = LancelotCommon.Dash(caster, CombatLevel, SlamRadius * 0.4f, distance, Speed);
            dash.NoUnitHits = true;
            EmitCue(sim, caster, LancelotCues.Start);
            sim.StartDash(caster, this, caster.Position + dir * distance, Speed, dash);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            // A wall in the way does not stop the blow, a stun or a stronger attack does.
            if (!caster.IsAlive || (reason != DashEnd.Completed && reason != DashEnd.Duration && reason != DashEnd.Blocked)) return;
            var perk = LancelotD.PerkOf(caster);
            EmitCue(sim, caster, LancelotCues.Land);
            if (perk == LancelotPerk.Launch) StrikeArc(sim, caster, Simulation.SafeForward(caster), SlamRadius, 360f, 1f, LaunchDuration, height: LaunchHeight);
            else StrikeArc(sim, caster, Simulation.SafeForward(caster), SlamRadius, 360f, Knockback, KnockbackDuration);
            if (perk == LancelotPerk.Beat) OpenWindow();
        }

        protected override void ExecuteSecond(Simulation sim, Unit caster, CastTarget target)
        {
            bool onBeat = IsOnBeat;
            CloseWindow();
            if (!onBeat) return;
            EmitCue(sim, caster, LancelotCues.Second, caster.Position);
            StrikeArc(sim, caster, Simulation.SafeForward(caster), SlamRadius, 360f, 0f, 0f, BeatMultiplier);
        }
    }

    /// <summary>Harpoon and wire: throws the end to the point and pulls himself there through everyone.</summary>
    public sealed class LancelotReel : LancelotWeaponAbility, ILancelotTrophyMove
    {
        public const string Name = "lancelot_trophy_reel";
        public LancelotTrophyKind Kind => LancelotTrophyKind.Line;
        public override LancelotButton Button => LancelotButton.Move;
        public float Distance { get; private set; }
        public float MinDistance { get; private set; }
        public float Speed { get; private set; }
        public float HitRadius { get; private set; }

        public static LancelotReel FromData()
        {
            var a = new LancelotReel
            {
                Distance = LancelotCommon.Value(Name, "distance"),
                MinDistance = LancelotCommon.Value(Name, "min_distance"),
                Speed = LancelotCommon.Value(Name, "speed"),
                HitRadius = LancelotCommon.Value(Name, "hit_radius"),
            };
            a.LoadBase(Name);
            return a;
        }

        public override float RangeHint => Distance;
        protected internal override bool CanCast(Simulation sim, Unit caster) => !caster.IsRooted && base.CanCast(sim, caster);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            LancelotD.Of(caster)?.LockMoves(caster, this);
            var dir = LancelotCommon.FaceAim(caster, target.Point);
            float distance = Math.Clamp(Vector2.Distance(caster.Position, target.Point), MinDistance, Distance);
            var end = caster.Position + dir * distance;
            if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceDashSegment(caster.Position, end, out var stop)) end = stop;
            EmitCue(sim, caster, LancelotCues.Second, end);
            sim.StartDash(caster, this, end, Speed, LancelotCommon.Dash(caster, CombatLevel, HitRadius, distance, Speed));
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, caster.Strength * DamageMultiplier, magical: true);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (LancelotCommon.Damage(sim, caster, target, DamageMultiplier, out _))
                EmitCue(sim, caster, LancelotCues.Hit, target.Position);
        }
    }

    /// <summary>Crushing weapon: runs into enemies and pushes them ahead of himself; a wall stuns.</summary>
    public sealed class LancelotRam : LancelotWeaponAbility, ILancelotTrophyMove
    {
        public const string Name = "lancelot_trophy_ram";
        public LancelotTrophyKind Kind => LancelotTrophyKind.Crush;
        public override LancelotButton Button => LancelotButton.Move;
        public float Distance { get; private set; }
        public float Speed { get; private set; }
        public float HitRadius { get; private set; }
        /// <summary>How far from the end of the run they are left.</summary>
        public float PushAhead { get; private set; }
        public float WallStun { get; private set; }

        public static LancelotRam FromData()
        {
            var a = new LancelotRam
            {
                Distance = LancelotCommon.Value(Name, "distance"),
                Speed = LancelotCommon.Value(Name, "speed"),
                HitRadius = LancelotCommon.Value(Name, "hit_radius"),
                PushAhead = LancelotCommon.Value(Name, "push_ahead"),
                WallStun = LancelotCommon.Value(Name, "wall_stun"),
            };
            a.LoadBase(Name);
            return a;
        }

        public override float RangeHint => Distance;
        protected internal override bool CanCast(Simulation sim, Unit caster) => !caster.IsRooted && base.CanCast(sim, caster);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            LancelotD.Of(caster)?.LockMoves(caster, this);
            var dir = LancelotCommon.FaceAim(caster, target.Point);
            EmitCue(sim, caster, LancelotCues.Start);
            sim.StartDash(caster, this, caster.Position + dir * Distance, Speed, LancelotCommon.Dash(caster, CombatLevel, HitRadius, Distance, Speed));
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, caster.Strength * DamageMultiplier, magical: true);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (!LancelotCommon.Damage(sim, caster, target, DamageMultiplier, out bool canDisplace)) return;
            EmitCue(sim, caster, LancelotCues.Hit, target.Position);
            if (canDisplace) LancelotCommon.DriveAhead(sim, caster, this, target, PushAhead, Speed);
        }

        protected internal override void OnKnockbackWallHit(Simulation sim, Unit caster, Unit target)
        {
            if (!sim.CanHitEnemy(caster, target)) return;
            sim.ApplyModifier<StunModifier>(target, caster, WallStun);
            EmitCue(sim, caster, LancelotCues.WallHit, target.Position);
        }
    }

    /// <summary>Gun: slides to the point and fires at the nearest enemy he sees; the bullet can be sidestepped.</summary>
    public sealed class LancelotSlideShot : LancelotWeaponAbility, ILancelotTrophyMove
    {
        public const string Name = "lancelot_trophy_slide";
        public LancelotTrophyKind Kind => LancelotTrophyKind.Gun;
        public override LancelotButton Button => LancelotButton.Move;
        public float Distance { get; private set; }
        public float MinDistance { get; private set; }
        public float Speed { get; private set; }
        public float ShotDistance { get; private set; }
        public float ShotSpeed { get; private set; }
        public float ShotRadius { get; private set; }
        /// <summary>From Billy: a hit brings D closer by this much.</summary>
        public float Reload { get; private set; }

        public static LancelotSlideShot FromData()
        {
            var a = new LancelotSlideShot
            {
                Distance = LancelotCommon.Value(Name, "distance"),
                MinDistance = LancelotCommon.Value(Name, "min_distance"),
                Speed = LancelotCommon.Value(Name, "speed"),
                ShotDistance = LancelotCommon.Value(Name, "shot_distance"),
                ShotSpeed = LancelotCommon.Value(Name, "shot_speed"),
                ShotRadius = LancelotCommon.Value(Name, "shot_radius"),
                Reload = LancelotCommon.Value(Name, "reload"),
            };
            a.LoadBase(Name);
            return a;
        }

        public override float RangeHint => Distance;
        /// <summary>Only while a gun is in his hand and this shot is still there.</summary>
        public override float AmbientRangeHintFor(Unit caster) =>
            LancelotD.TrophyOf(caster)?.TrophyKind == LancelotTrophyKind.Gun && LancelotD.Of(caster).CanUse(Button) ? ShotDistance : 0f;
        protected internal override bool CanCast(Simulation sim, Unit caster) => !caster.IsRooted && base.CanCast(sim, caster);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            LancelotD.Of(caster)?.LockMoves(caster, this);
            var slide = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            float distance = Math.Clamp(Vector2.Distance(caster.Position, target.Point), MinDistance, Distance);
            var enemy = LancelotCommon.NearestSeen(sim, caster, caster.Position, ShotDistance);
            var aim = enemy != null ? Simulation.SafeDirection(caster.Position, sim.SeenPosition(caster, enemy), slide, out _) : slide;
            Simulation.Face(caster, aim, instant: true);
            EmitCue(sim, caster, LancelotCues.Start);
            var p = ProjectileParams.Linear(ShotRadius, EffectiveCombatLevel(caster));
            p.StopOnTerrain = true;
            sim.LaunchProjectile(caster, this, aim, ShotSpeed, ShotDistance, ShotDistance / ShotSpeed + 0.1f, p);
            var dash = LancelotCommon.Dash(caster, CombatLevel, Simulation.HullRadius, distance, Speed);
            dash.NoUnitHits = true;
            dash.KeepFacing = true;
            sim.StartDash(caster, this, caster.Position + slide * distance, Speed, dash);
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target) =>
            LancelotCommon.EstimateProjectile(sim, source, projectile, target, DamageMultiplier);

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (!LancelotCommon.ProjectileDamage(sim, source, projectile, target, DamageMultiplier, out _)) return;
            EmitCue(sim, source, LancelotCues.Hit, target.Position);
            if (projectile.Parried || !(LancelotD.Of(source) is LancelotD d)) return;
            d.CooldownRemaining = MathF.Max(0f, d.CooldownRemaining - Reload);
        }
    }

    /// <summary>Bare-handed owner: a lunge to the first enemy, and a moment later the dark double strikes the same spot.</summary>
    public sealed class LancelotDoubleRush : LancelotWeaponAbility, ILancelotTrophyMove
    {
        public const string Name = "lancelot_trophy_double";
        public LancelotTrophyKind Kind => LancelotTrophyKind.Double;
        public override LancelotButton Button => LancelotButton.Move;
        public float Distance { get; private set; }
        public float Speed { get; private set; }
        public float HitRadius { get; private set; }
        public float EchoMultiplier { get; private set; }
        public float EchoDelay { get; private set; }
        public float EchoRadius { get; private set; }
        /// <summary>Features: the double shoves (Li Shuwen) or slows (Rohan).</summary>
        public float ShoveDistance { get; private set; }
        public float ShoveDuration { get; private set; }
        public float SlowPercent { get; private set; }
        public float SlowDuration { get; private set; }

        /// <summary>Time until the double strikes at <see cref="EchoPoint"/>, or 0.</summary>
        public float EchoRemaining { get; private set; }
        public Vector2 EchoPoint { get; private set; }
        // Of the weapon he struck with: it can leave his hand before the double strikes.
        LancelotPerk echoPerk;
        internal override bool IsRunning => EchoRemaining > 0f;

        public static LancelotDoubleRush FromData()
        {
            var a = new LancelotDoubleRush
            {
                Distance = LancelotCommon.Value(Name, "distance"),
                Speed = LancelotCommon.Value(Name, "speed"),
                HitRadius = LancelotCommon.Value(Name, "hit_radius"),
                EchoMultiplier = LancelotCommon.Value(Name, "echo_strength_mult"),
                EchoDelay = LancelotCommon.Value(Name, "echo_delay"),
                EchoRadius = LancelotCommon.Value(Name, "echo_radius"),
                ShoveDistance = LancelotCommon.Value(Name, "shove_distance"),
                ShoveDuration = LancelotCommon.Value(Name, "shove_duration"),
                SlowPercent = LancelotCommon.Value(Name, "slow_percent"),
                SlowDuration = LancelotCommon.Value(Name, "slow_duration"),
            };
            a.LoadBase(Name);
            return a;
        }

        public override float RangeHint => Distance;
        protected internal override bool CanCast(Simulation sim, Unit caster) => !caster.IsRooted && base.CanCast(sim, caster);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            LancelotD.Of(caster)?.LockMoves(caster, this);
            var dir = LancelotCommon.FaceAim(caster, target.Point);
            var dash = LancelotCommon.Dash(caster, CombatLevel, HitRadius, Distance, Speed);
            dash.StopOnHit = true;
            if (LancelotD.PerkOf(caster) == LancelotPerk.Ghost) dash.TerrainMode = DashTerrainMode.PassThroughAndSettle;
            EmitCue(sim, caster, LancelotCues.Start);
            sim.StartDash(caster, this, caster.Position + dir * Distance, Speed, dash);
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, caster.Strength * DamageMultiplier, magical: true);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (!LancelotCommon.Damage(sim, caster, target, DamageMultiplier, out _)) return;
            EmitCue(sim, caster, LancelotCues.Hit, target.Position);
            EchoPoint = target.Position;
            EchoRemaining = EchoDelay;
            echoPerk = LancelotD.PerkOf(caster);
            if (echoPerk == LancelotPerk.Hold && target.IsAlive) sim.ApplyModifier<StunModifier>(target, caster, EchoDelay + 0.02f);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (EchoRemaining <= 0f) return;
            EchoRemaining = MathF.Max(0f, EchoRemaining - dt);
            if (EchoRemaining > 1e-4f) return;
            EchoRemaining = 0f;
            bool shove = echoPerk == LancelotPerk.Shove, slow = echoPerk == LancelotPerk.Slow;
            EmitCue(sim, caster, LancelotCues.Second, EchoPoint);
            LancelotCommon.StrikeCircle(sim, caster, this, CombatLevel, EchoPoint, EchoRadius, EchoMultiplier,
                shove ? ShoveDistance : 0f, ShoveDuration, slowPercent: slow ? SlowPercent : 0f, slowDuration: SlowDuration);
        }

        internal override void CancelActive(Simulation sim, Unit caster) => ResetSnapshotState();
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ResetSnapshotState();
        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetSnapshotState();
        internal override bool HasSnapshotState => EchoRemaining > 0f;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(EchoRemaining);
            w.Write(EchoPoint.X);
            w.Write(EchoPoint.Y);
            w.Write((byte)echoPerk);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            float left = r.ReadSingle();
            var point = new Vector2(r.ReadSingle(), r.ReadSingle());
            var perk = (LancelotPerk)r.ReadByte();
            if (!(left >= 0f && left <= EchoDelay + 0.01f) || !Simulation.IsFinite(point) || !Enum.IsDefined(typeof(LancelotPerk), perk)) throw new InvalidDataException("Bad LancelotDoubleRush echo.");
            EchoRemaining = left;
            EchoPoint = point;
            echoPerk = perk;
        }

        internal override void ResetSnapshotState()
        {
            EchoRemaining = 0f;
            EchoPoint = default;
            echoPerk = default;
        }
    }

    /// <summary>R right after Vespa's harpoon was thrown into an enemy: he flies to it. No damage.</summary>
    public sealed class LancelotReelIn : Ability
    {
        public const string Name = "lancelot_reel_in";
        public float Speed { get; private set; }
        public float MinDistance { get; private set; }
        public float MaxDistance { get; private set; }

        public static LancelotReelIn FromData() => new LancelotReelIn
        {
            CastTime = LancelotCommon.Value(Name, "custom_cast_time"),
            Cooldown = LancelotCommon.Value(Name, "custom_cooldown"),
            Speed = LancelotCommon.Value(Name, "speed"),
            MinDistance = LancelotCommon.Value(Name, "min_distance"),
            MaxDistance = LancelotCommon.Value(Name, "max_distance"),
        };

        protected internal override bool CanCast(Simulation sim, Unit caster) => !caster.IsRooted
            && LancelotR.Of(caster)?.HookedUnit(sim) is Unit hooked && (sim == null || sim.IsVisibleTo(hooked, caster));

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            var r = LancelotR.Of(caster);
            remainingSeconds = r?.HookRemaining ?? 0f;
            return remainingSeconds > 0f ? Math.Clamp(remainingSeconds / r.HookDuration, 0f, 1f) : -1f;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var r = LancelotR.Of(caster);
            var victim = r?.HookedUnit(sim);
            r?.Unhook();
            if (victim == null || caster.IsRooted) return;
            var spot = sim.SeenPosition(caster, victim);
            var dir = LancelotCommon.FaceAim(caster, spot);
            float distance = Math.Clamp(Vector2.Distance(caster.Position, spot) - Simulation.HullRadius * 2f, MinDistance, MaxDistance);
            var dash = LancelotCommon.Dash(caster, 1, Simulation.HullRadius, distance, Speed);
            dash.NoUnitHits = true;
            EmitCue(sim, caster, LancelotCues.Second, spot);
            sim.StartDash(caster, this, caster.Position + dir * distance, Speed, dash);
        }
    }
}