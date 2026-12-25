using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    // Signature moves stolen together with a blade: Ikki, Okada, Tohno Shiki, Valencina, Lei Heng.

    /// <summary>A move in two presses whose second press has to come within a time of its own.</summary>
    public abstract class LancelotRecast : LancelotTwoPress
    {
        public float Window { get; private set; }
        public float WindowRemaining { get; private set; }

        protected void LoadRecast(string name)
        {
            LoadTechnique(name);
            Window = LancelotCommon.Value(name, "second_window");
        }

        // The stolen blade does not burn out between the two presses.
        internal override bool IsRunning => WindowRemaining > 0f;
        public override bool AwaitsSecondPress(Unit caster) => WindowRemaining > 0f;
        protected override float WindowLeft(Unit caster) => WindowRemaining;
        protected override float WindowLength => Window;
        protected virtual bool HoldsWindow(Unit caster) => caster.Casting == this;

        protected void OpenWindow() => WindowRemaining = Window;
        protected void CloseWindow() => WindowRemaining = 0f;

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (WindowRemaining <= 0f || HoldsWindow(caster)) return;
            WindowRemaining = MathF.Max(0f, WindowRemaining - dt);
            if (WindowRemaining <= 0f) OnWindowOver(sim, caster);
        }

        protected virtual void OnWindowOver(Simulation sim, Unit caster) { }

        // A Master carried him away: the second press must not bring him back.
        internal override void CancelActive(Simulation sim, Unit caster) => ResetSnapshotState();
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ResetSnapshotState();
        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetSnapshotState();
        internal override bool HasSnapshotState => WindowRemaining > 0f;
        internal override void WriteState(BinaryWriter w) => w.Write(WindowRemaining);

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            float left = r.ReadSingle();
            if (!(left >= 0f && left <= Window + 0.01f)) throw new InvalidDataException("Bad Lancelot second press window.");
            WindowRemaining = left;
        }

        internal override void ResetSnapshotState() => WindowRemaining = 0f;

        protected static Vector2 ReadPoint(BinaryReader r)
        {
            var point = new Vector2(r.ReadSingle(), r.ReadSingle());
            if (!Simulation.IsFinite(point)) throw new InvalidDataException("Bad Lancelot move point.");
            return point;
        }

        protected static void WritePoint(BinaryWriter w, Vector2 point)
        {
            w.Write(point.X);
            w.Write(point.Y);
        }
    }

    /// <summary>From Ikki: his shadow runs ahead; the second press brings him out of it with a cut all around.</summary>
    public sealed class LancelotShadow : LancelotRecast
    {
        public const string Name = "lancelot_technique_shadow";
        public float Distance { get; private set; }
        public float Speed { get; private set; }
        public float CutRadius { get; private set; }
        float comeOutTime;

        Vector2 from, to;

        public static LancelotShadow FromData()
        {
            var a = new LancelotShadow
            {
                Distance = LancelotCommon.Value(Name, "distance"),
                Speed = LancelotCommon.Value(Name, "speed"),
                CutRadius = LancelotCommon.Value(Name, "cut_radius"),
                comeOutTime = LancelotCommon.Value(Name, "come_out_time"),
            };
            a.LoadRecast(Name);
            return a;
        }

        public override float RangeHint => Distance;
        protected override float SecondCastTime => comeOutTime;
        protected override bool CanPressAgain(Unit caster) => !caster.IsRooted && !caster.IsTeleportLocked;

        /// <summary>Where the shadow is now; it stands still while he is coming out.</summary>
        public Vector2 ShadowPosition
        {
            get
            {
                float length = Vector2.Distance(from, to);
                return length <= 1e-3f ? to : Vector2.Lerp(from, to, Math.Clamp(Speed * (Window - WindowRemaining) / length, 0f, 1f));
            }
        }

        public Vector2 ShadowDirection => Simulation.SafeDirection(from, to, Vector2.UnitX, out _);

        protected override void ExecuteFirst(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = LancelotCommon.FaceAim(caster, target.Point);
            from = caster.Position;
            to = from + dir * Distance;
            if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceDashSegment(from, to, out var stop)) to = stop;
            OpenWindow();
            EmitCue(sim, caster, LancelotCues.Start);
        }

        protected override void ExecuteSecond(Simulation sim, Unit caster, CastTarget target)
        {
            var spot = ShadowPosition;
            var dir = ShadowDirection;
            CloseWindow();
            if (!CanPressAgain(caster)) return;
            sim.DisplaceUnit(caster, this);
            caster.MoveTarget = null;
            sim.EmitEvent(caster.Id, SimEventKind.Blink, caster.abilities.IndexOf(this), position: caster.Position);
            caster.SnapPosition(sim.FindClearSpace(caster, sim.ClampBlink(caster.Position, spot)), sim.Tick);
            Simulation.Face(caster, dir, instant: true);
            EmitCue(sim, caster, LancelotCues.Second, caster.Position);
            StrikeArc(sim, caster, dir, CutRadius, 360f, 0f, 0f);
        }

        protected override void OnWindowOver(Simulation sim, Unit caster) => EmitCue(sim, caster, LancelotCues.Faded, to);

        internal override void WriteState(BinaryWriter w)
        {
            base.WriteState(w);
            WritePoint(w, from);
            WritePoint(w, to);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            base.ReadState(r, sim, caster);
            from = ReadPoint(r);
            to = ReadPoint(r);
        }

        internal override void ResetSnapshotState()
        {
            base.ResetSnapshotState();
            from = to = default;
        }
    }

    /// <summary>From Okada: vanishes, comes out behind the point and cuts back through it.</summary>
    public sealed class LancelotAmbush : LancelotTechnique
    {
        public const string Name = "lancelot_technique_ambush";
        public float Distance { get; private set; }
        public float MinDistance { get; private set; }
        /// <summary>How far behind the point he comes out.</summary>
        public float Overshoot { get; private set; }
        public float CutLength { get; private set; }
        public float Speed { get; private set; }
        public float HitRadius { get; private set; }

        public static LancelotAmbush FromData()
        {
            var a = new LancelotAmbush
            {
                Distance = LancelotCommon.Value(Name, "distance"),
                MinDistance = LancelotCommon.Value(Name, "min_distance"),
                Overshoot = LancelotCommon.Value(Name, "overshoot"),
                CutLength = LancelotCommon.Value(Name, "cut_length"),
                Speed = LancelotCommon.Value(Name, "speed"),
                HitRadius = LancelotCommon.Value(Name, "hit_radius"),
            };
            a.LoadTechnique(Name);
            return a;
        }

        public override float RangeHint => Distance;

        protected internal override bool CanCast(Simulation sim, Unit caster) => !caster.IsRooted && !caster.IsTeleportLocked && base.CanCast(sim, caster);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (caster.IsRooted || caster.IsTeleportLocked) return;
            var origin = caster.Position;
            var dir = LancelotCommon.FaceAim(caster, target.Point);
            float reach = Math.Clamp(Vector2.Distance(origin, target.Point) + Overshoot, MinDistance, Distance);
            var behind = sim.FindClearSpace(caster, sim.ClampBlink(origin, origin + dir * reach));
            var back = Vector2.DistanceSquared(behind, origin) > 100f * 100f ? Simulation.SafeDirection(behind, origin, -dir, out _) : -dir;
            EmitCue(sim, caster, LancelotCues.Start, origin);
            sim.EmitEvent(caster.Id, SimEventKind.Blink, caster.abilities.IndexOf(this), position: origin);
            caster.SnapPosition(behind, sim.Tick);
            Simulation.Face(caster, back, instant: true);
            EmitCue(sim, caster, LancelotCues.Second, behind);
            var dash = LancelotCommon.Dash(caster, CombatLevel, HitRadius, CutLength, Speed);
            dash.TerrainMode = DashTerrainMode.PassThroughAndSettle; // he may have come out on the other side of a wall
            sim.StartDash(caster, this, behind + back * CutLength, Speed, dash);
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, caster.Strength * DamageMultiplier, magical: true);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (LancelotCommon.Damage(sim, caster, target, DamageMultiplier, out _))
                EmitCue(sim, caster, LancelotCues.Hit, target.Position);
        }
    }

    /// <summary>From Valencina: a pass through the enemy; the second press, best on the beat, takes him back through.</summary>
    public sealed class LancelotPass : LancelotRecast
    {
        public const string Name = "lancelot_technique_pass";
        public float Distance { get; private set; }
        public float Speed { get; private set; }
        public float HitRadius { get; private set; }
        public float ReturnMultiplier { get; private set; }
        public float BeatBonus { get; private set; }
        /// <summary>The beat, in seconds after the first pass is over.</summary>
        public float BeatStart { get; private set; }
        public float BeatLength { get; private set; }

        /// <summary>The way back is running; with the beat hit it burns.</summary>
        public bool IsReturning { get; private set; }
        public bool HitTheBeat { get; private set; }
        Vector2 origin, direction = Vector2.UnitX;

        public static LancelotPass FromData()
        {
            var a = new LancelotPass
            {
                Distance = LancelotCommon.Value(Name, "distance"),
                Speed = LancelotCommon.Value(Name, "speed"),
                HitRadius = LancelotCommon.Value(Name, "hit_radius"),
                ReturnMultiplier = LancelotCommon.Value(Name, "return_strength_mult"),
                BeatBonus = LancelotCommon.Value(Name, "beat_strength_bonus"),
                BeatStart = LancelotCommon.Value(Name, "beat_start"),
                BeatLength = LancelotCommon.Value(Name, "beat_length"),
            };
            a.LoadRecast(Name);
            return a;
        }

        public override float RangeHint => Distance;

        public bool IsOnBeat
        {
            get
            {
                float since = Window - WindowRemaining;
                return WindowRemaining > 0f && since + 1e-4f >= BeatStart && since <= BeatStart + BeatLength + 1e-4f;
            }
        }

        // The time of the second press starts when the first pass is over.
        protected override bool HoldsWindow(Unit caster) => base.HoldsWindow(caster) || IsPassing(caster);
        bool IsPassing(Unit caster) => caster.Dash != null && caster.Dash.AbilityIndex == caster.abilities.IndexOf(this);

        protected override bool CanPressAgain(Unit caster) => !caster.IsRooted;
        protected internal override bool CanCast(Simulation sim, Unit caster) => !caster.IsRooted && base.CanCast(sim, caster);

        protected override void ExecuteFirst(Simulation sim, Unit caster, CastTarget target)
        {
            direction = LancelotCommon.FaceAim(caster, target.Point);
            origin = caster.Position;
            IsReturning = HitTheBeat = false;
            OpenWindow();
            EmitCue(sim, caster, LancelotCues.Start);
            Go(sim, caster, direction);
        }

        protected override void ExecuteSecond(Simulation sim, Unit caster, CastTarget target)
        {
            HitTheBeat = IsOnBeat;
            IsReturning = true;
            CloseWindow();
            var back = Vector2.DistanceSquared(caster.Position, origin) > 100f * 100f
                ? Simulation.SafeDirection(caster.Position, origin, -direction, out _) : -direction;
            Simulation.Face(caster, back, instant: true);
            EmitCue(sim, caster, LancelotCues.Second, caster.Position);
            Go(sim, caster, back);
        }

        void Go(Simulation sim, Unit caster, Vector2 dir) =>
            sim.StartDash(caster, this, caster.Position + dir * Distance, Speed, LancelotCommon.Dash(caster, CombatLevel, HitRadius, Distance, Speed));

        float CurrentMultiplier => IsReturning ? ReturnMultiplier + (HitTheBeat ? BeatBonus : 0f) : DamageMultiplier;

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, caster.Strength * CurrentMultiplier, magical: true);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (LancelotCommon.Damage(sim, caster, target, CurrentMultiplier, out _))
                EmitCue(sim, caster, LancelotCues.Hit, target.Position);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason) => IsReturning = HitTheBeat = false;

        internal override bool HasSnapshotState => IsReturning || base.HasSnapshotState;

        internal override void WriteState(BinaryWriter w)
        {
            base.WriteState(w);
            w.Write(IsReturning);
            w.Write(HitTheBeat);
            WritePoint(w, origin);
            WritePoint(w, direction);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            base.ReadState(r, sim, caster);
            IsReturning = r.ReadBoolean();
            HitTheBeat = r.ReadBoolean();
            origin = ReadPoint(r);
            direction = ReadPoint(r);
        }

        internal override void ResetSnapshotState()
        {
            base.ResetSnapshotState();
            IsReturning = HitTheBeat = false;
            origin = default;
            direction = Vector2.UnitX;
        }
    }

    /// <summary>Several blows after one press: the first lands with the cast, the rest follow by themselves until he is stopped.</summary>
    public abstract class LancelotSeries : LancelotTechnique
    {
        public int HitCount { get; private set; }
        public float HitInterval { get; private set; }
        /// <summary>Blows already made, 0 when the series is over.</summary>
        public int HitsDone { get; private set; }
        float elapsed;

        internal override bool IsRunning => HitsDone > 0;
        internal override bool BlocksActions(Unit caster) => IsRunning;

        protected void LoadSeries(string name)
        {
            LoadTechnique(name);
            HitCount = Math.Clamp((int)LancelotCommon.Value(name, "hit_count"), 1, 64);
            HitInterval = MathF.Max(0.01f, LancelotCommon.Value(name, "hit_interval"));
        }

        /// <summary>One blow, counted from 1.</summary>
        protected abstract void Blow(Simulation sim, Unit caster, int number);
        protected virtual void StepBetween(Simulation sim, Unit caster, float dt) { }

        protected void Begin(Simulation sim, Unit caster)
        {
            caster.MoveTarget = null;
            elapsed = 0f;
            HitsDone = 0;
            Next(sim, caster);
        }

        void Next(Simulation sim, Unit caster)
        {
            HitsDone++;
            Blow(sim, caster, HitsDone);
            if (HitsDone >= HitCount) ResetSeries();
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!IsRunning) return;
            if (!caster.IsAlive || caster.Knockback != null || Simulation.IsEffectivelyStunned(caster))
            {
                CancelActive(sim, caster);
                return;
            }
            StepBetween(sim, caster, dt);
            elapsed += dt;
            while (IsRunning && elapsed + 1e-4f >= HitsDone * HitInterval) Next(sim, caster);
        }

        void ResetSeries()
        {
            HitsDone = 0;
            elapsed = 0f;
        }

        internal override void CancelActive(Simulation sim, Unit caster) => ResetSeries();

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (Simulation.IsEffectivelyStunned(caster)) CancelActive(sim, caster);
        }

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (source != this && displaced == owner) CancelActive(sim, owner);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ResetSnapshotState();
        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetSnapshotState();
        internal override bool HasSnapshotState => IsRunning;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)HitsDone);
            w.Write(elapsed);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            int done = r.ReadByte();
            float time = r.ReadSingle();
            if (done < 1 || done >= HitCount || !(time >= 0f && time <= HitCount * HitInterval + 1f)) throw new InvalidDataException("Bad Lancelot series state.");
            HitsDone = done;
            elapsed = time;
        }

        internal override void ResetSnapshotState() => ResetSeries();
    }

    /// <summary>From Tohno Shiki: a leap to the first enemy and a web of seventeen cuts where he comes down.</summary>
    public sealed class LancelotWeb : LancelotSeries
    {
        public const string Name = "lancelot_technique_web";
        const float MinLeap = 120f;
        public float Distance { get; private set; }
        public float Speed { get; private set; }
        public float HitRadius { get; private set; }
        public float WebRadius { get; private set; }
        /// <summary>The middle of the web.</summary>
        public Vector2 Center { get; private set; }
        // Within one tick only: the enemy the leap has just touched.
        Vector2? touched;

        public static LancelotWeb FromData()
        {
            var a = new LancelotWeb
            {
                Distance = LancelotCommon.Value(Name, "distance"),
                Speed = LancelotCommon.Value(Name, "speed"),
                HitRadius = LancelotCommon.Value(Name, "hit_radius"),
                WebRadius = LancelotCommon.Value(Name, "web_radius"),
            };
            a.LoadSeries(Name);
            return a;
        }

        public override float RangeHint => Distance;
        public override float AreaHint => WebRadius;

        protected internal override bool CanCast(Simulation sim, Unit caster) => !caster.IsRooted && base.CanCast(sim, caster);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = LancelotCommon.FaceAim(caster, target.Point);
            float distance = Math.Clamp(Vector2.Distance(caster.Position, target.Point), MinLeap, Distance);
            var dash = LancelotCommon.Dash(caster, CombatLevel, HitRadius, distance, Speed);
            dash.StopOnHit = true;
            touched = null;
            EmitCue(sim, caster, LancelotCues.Start);
            sim.StartDash(caster, this, caster.Position + dir * distance, Speed, dash);
        }

        // The touch itself does not hurt: the web does.
        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target) => touched = target.Position;

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            var spot = touched;
            touched = null;
            if (!caster.IsAlive || (reason != DashEnd.Completed && reason != DashEnd.Duration && reason != DashEnd.Hit)) return;
            Center = spot ?? caster.Position;
            EmitCue(sim, caster, LancelotCues.Series, Center);
            Begin(sim, caster);
        }

        protected override void Blow(Simulation sim, Unit caster, int number)
        {
            bool shown = number % 4 != 1; // one sound for four cuts
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!sim.CanHitEnemy(caster, enemy)) continue;
                float reach = WebRadius + enemy.HullRadius;
                if (Vector2.DistanceSquared(Center, sim.SeenPosition(caster, enemy)) > reach * reach) continue;
                var dir = Simulation.SafeDirection(caster.Position, enemy.Position, caster.Facing, out _);
                if (!LancelotCommon.Strike(sim, caster, this, enemy, CombatLevel, dir, DamageMultiplier, out _) || shown) continue;
                shown = true;
                EmitCue(sim, caster, LancelotCues.Hit, enemy.Position);
            }
        }

        internal override void WriteState(BinaryWriter w)
        {
            base.WriteState(w);
            w.Write(Center.X);
            w.Write(Center.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            base.ReadState(r, sim, caster);
            Center = new Vector2(r.ReadSingle(), r.ReadSingle());
            if (!Simulation.IsFinite(Center)) throw new InvalidDataException("Bad LancelotWeb centre.");
        }

        internal override void ResetSnapshotState()
        {
            base.ResetSnapshotState();
            Center = default;
            touched = null;
        }
    }

    /// <summary>From Lei Heng: three heavy cuts with a step forward, the last one throws the enemy up.</summary>
    public sealed class LancelotTriple : LancelotSeries
    {
        public const string Name = "lancelot_technique_triple";
        public float Reach { get; private set; }
        public float Angle { get; private set; }
        public float StepDistance { get; private set; }
        public float LastMultiplier { get; private set; }
        public float LaunchDistance { get; private set; }
        public float LaunchDuration { get; private set; }
        public float LaunchHeight { get; private set; }

        public static LancelotTriple FromData()
        {
            var a = new LancelotTriple
            {
                Reach = LancelotCommon.Value(Name, "reach"),
                Angle = LancelotCommon.Value(Name, "angle"),
                StepDistance = LancelotCommon.Value(Name, "step_distance"),
                LastMultiplier = LancelotCommon.Value(Name, "last_strength_mult"),
                LaunchDistance = LancelotCommon.Value(Name, "launch_distance"),
                LaunchDuration = LancelotCommon.Value(Name, "launch_duration"),
                LaunchHeight = LancelotCommon.Value(Name, "launch_height"),
            };
            a.LoadSeries(Name);
            return a;
        }

        public override float RangeHint => Reach;
        public override float ConeAngleHintFor(Unit caster) => Angle;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            LancelotCommon.FaceAim(caster, target.Point);
            Begin(sim, caster);
        }

        protected override void StepBetween(Simulation sim, Unit caster, float dt) =>
            MeleeStep.Forward(sim, caster, Simulation.SafeForward(caster), StepDistance * dt / HitInterval, attackLevel: CombatLevel);

        protected override void Blow(Simulation sim, Unit caster, int number)
        {
            bool last = number >= HitCount;
            EmitCue(sim, caster, last ? LancelotCues.Second : LancelotCues.Start);
            StrikeArc(sim, caster, Simulation.SafeForward(caster), Reach, Angle, last ? LaunchDistance : 0f, LaunchDuration,
                last ? LastMultiplier : DamageMultiplier, last ? LaunchHeight : 0f);
        }
    }
}