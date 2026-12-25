using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    // The buttons of Madness (LancelotMadness): Arondight in hand, nothing to steal and nothing to spend.

    public abstract class LancelotMadnessButton : Ability
    {
        public int CombatLevel { get; private set; }
        public float DamageMultiplier { get; private set; }

        protected void LoadBase(string name)
        {
            CastTime = LancelotCommon.Value(name, "custom_cast_time");
            Cooldown = LancelotCommon.Value(name, "custom_cooldown");
            CombatLevel = LancelotCommon.Level(name);
            DamageMultiplier = LancelotCommon.Value(name, "strength_mult");
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override bool AimOnHudClick => true;
        protected internal override bool CanCast(Simulation sim, Unit caster) => LancelotMadness.FormOf(caster) != null;
        protected internal override void OnCastStart(Simulation sim, Unit caster) => LancelotCommon.FaceAim(caster, caster.CastTarget.Point);
        protected internal override void ApplyInterruptCooldown(Simulation sim, Unit caster, bool startCooldown, bool beforeCastStart = false) { }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, caster.Strength * DamageMultiplier, magical: true);

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ResetSnapshotState();
        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetSnapshotState();
    }

    /// <summary>Up to three presses in a row: a hit opens the next one, a miss ends the row and starts the cooldown.</summary>
    public abstract class LancelotMadnessChain : LancelotMadnessButton, ISlotHighlightAbility
    {
        public const int MaxSteps = 3;
        public float Window { get; private set; }
        /// <summary>Blows of the row that have already landed.</summary>
        public int Step { get; private set; }
        public float WindowRemaining { get; private set; }

        protected void LoadChain(string name)
        {
            LoadBase(name);
            Window = LancelotCommon.Value(name, "window");
        }

        public bool IsLastStep => Step == MaxSteps - 1;
        public bool IsSlotHighlighted(Simulation sim, Unit caster) => WindowRemaining > 0f;
        public override string SlotBadgeText(Unit caster) => WindowRemaining > 0f ? $"{Step + 1}/{MaxSteps}" : null;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            remainingSeconds = WindowRemaining;
            return remainingSeconds > 0f ? Math.Clamp(remainingSeconds / Window, 0f, 1f) : -1f;
        }

        /// <summary>The blow of this press is over. Its cooldown is already running.</summary>
        protected void Advance(Simulation sim, Unit caster, bool hit)
        {
            LancelotMadness.Report(sim, caster, hit);
            if (hit && !IsLastStep)
            {
                Step++;
                WindowRemaining = Window;
                CooldownRemaining = 0f;
            }
            else
            {
                Step = 0;
                WindowRemaining = 0f;
            }
        }

        protected virtual bool IsStriking(Unit caster) => caster.Casting == this;

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (WindowRemaining <= 0f || IsStriking(caster)) return;
            WindowRemaining = MathF.Max(0f, WindowRemaining - dt);
            if (WindowRemaining > 0f) return;
            Step = 0;
            CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
        }

        internal override bool HasSnapshotState => WindowRemaining > 0f || Step > 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Step);
            w.Write(WindowRemaining);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            int step = r.ReadByte();
            float left = r.ReadSingle();
            if (step >= MaxSteps || !(left >= 0f && left <= Window + 0.01f)) throw new InvalidDataException("Bad Lancelot chain.");
            Step = step;
            WindowRemaining = left;
        }

        internal override void ResetSnapshotState()
        {
            Step = 0;
            WindowRemaining = 0f;
        }
    }

    /// <summary>Q of Madness: two quick cuts with a step and a two-handed blow that throws back.</summary>
    public sealed class LancelotOnslaught : LancelotMadnessChain
    {
        public const string Name = "lancelot_madness_onslaught";
        public float Reach { get; private set; }
        public float Angle { get; private set; }
        public float StepDistance { get; private set; }
        public float LastCastTime { get; private set; }
        public float LastMultiplier { get; private set; }
        public float LastKnockback { get; private set; }
        public float LastKnockbackDuration { get; private set; }

        public static LancelotOnslaught FromData()
        {
            var a = new LancelotOnslaught
            {
                Reach = LancelotCommon.Value(Name, "reach"),
                Angle = LancelotCommon.Value(Name, "angle"),
                StepDistance = LancelotCommon.Value(Name, "step_distance"),
                LastCastTime = LancelotCommon.Value(Name, "last_cast_time"),
                LastMultiplier = LancelotCommon.Value(Name, "last_strength_mult"),
                LastKnockback = LancelotCommon.Value(Name, "last_knockback"),
                LastKnockbackDuration = LancelotCommon.Value(Name, "last_knockback_duration"),
            };
            a.LoadChain(Name);
            return a;
        }

        public override float RangeHint => StepDistance + Reach;
        public override float ConeAngleHintFor(Unit caster) => Angle;
        public override float CastTimeFor(Unit caster) => IsLastStep ? LastCastTime : CastTime;
        protected override float MinCastTime => MathF.Min(CastTime, LastCastTime);

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            base.StepAbility(sim, caster, dt, cdDt);
            if (caster.Casting != this || caster.IsRooted || caster.Knockback != null || Simulation.IsEffectivelyStunned(caster)) return;
            MeleeStep.Forward(sim, caster, Simulation.SafeForward(caster), StepDistance * MathF.Min(1f, dt / MathF.Max(dt, CastTimeFor(caster))), attackLevel: CombatLevel);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            bool last = IsLastStep;
            EmitCue(sim, caster, last ? LancelotCues.Second : LancelotCues.Start);
            bool hit = LancelotCommon.StrikeArc(sim, caster, this, CombatLevel, Simulation.SafeForward(caster), Reach, Angle,
                last ? LastMultiplier : DamageMultiplier, last ? LastKnockback : 0f, LastKnockbackDuration);
            Advance(sim, caster, hit);
        }
    }

    /// <summary>
    /// W of Madness: meets an enemy skill with the sword, cuts it and runs to whoever sent it. He knows a cut skill:
    /// until the form is over it does not reach him from the front any more.
    /// </summary>
    public sealed class LancelotCleave : LancelotMadnessButton, IKnownAttackDefense
    {
        public const string Name = "lancelot_madness_cleave";
        const int MaxKnown = 32;
        public float StanceDuration { get; private set; }
        public float StanceAngle { get; private set; }
        /// <summary>The rest of a multi-hit attack is still stopped for this long after the cut.</summary>
        public float StanceGrace { get; private set; }
        public float LeapRange { get; private set; }
        public float LeapSpeed { get; private set; }
        public float HitRadius { get; private set; }
        public float StunDuration { get; private set; }
        public float SuccessCooldown { get; private set; }
        public float KnownAngle { get; private set; }

        public float StanceRemaining { get; private set; }
        /// <summary>Whom he runs to after the cut, or -1.</summary>
        public int LeapTargetId { get; private set; } = -1;
        readonly List<(int Owner, short Ability)> known = new List<(int, short)>();
        public int KnownCount => known.Count;
        public bool IsStanceActive => StanceRemaining > 1e-4f;

        public static LancelotCleave FromData()
        {
            var a = new LancelotCleave
            {
                StanceDuration = LancelotCommon.Value(Name, "stance_duration"),
                StanceAngle = LancelotCommon.Value(Name, "stance_angle"),
                StanceGrace = LancelotCommon.Value(Name, "stance_grace"),
                LeapRange = LancelotCommon.Value(Name, "leap_range"),
                LeapSpeed = LancelotCommon.Value(Name, "leap_speed"),
                HitRadius = LancelotCommon.Value(Name, "hit_radius"),
                StunDuration = LancelotCommon.Value(Name, "stun_duration"),
                SuccessCooldown = LancelotCommon.Value(Name, "success_cooldown"),
                KnownAngle = LancelotCommon.Value(Name, "known_angle"),
            };
            a.LoadBase(Name);
            return a;
        }

        public override bool IsDefensiveAbility(Unit caster) => true;
        public override float RangeHint => LeapRange;
        internal override bool BlocksActions(Unit caster) => IsStanceActive;
        public bool Knows(int ownerId, int ability) => known.Contains((ownerId, (short)ability));
        internal void Forget() => known.Clear();

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            LancelotCommon.FaceAim(caster, target.Point);
            caster.MoveTarget = null;
            StanceRemaining = StanceDuration;
            LeapTargetId = -1;
            sim.ApplyDefense(caster, caster, Simulation.BoostDefenseLevel(caster, CombatLevel), StanceDuration, StanceAngle, ParryKind.None, source: this);
            EmitCue(sim, caster, LancelotCues.Start);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (IsStanceActive)
            {
                caster.MoveTarget = null;
                StanceRemaining = MathF.Max(0f, StanceRemaining - dt);
                if (caster.IsStunned) End(sim, caster);
                else if (!IsStanceActive)
                {
                    StanceRemaining = 0f;
                    EmitCue(sim, caster, LancelotCues.Whiff);
                    LancelotMadness.Report(sim, caster, hit: false);
                }
            }
            // The run starts here and not inside the attack he has just cut.
            if (LeapTargetId >= 0 && caster.Dash == null) Leap(sim, caster);
        }

        void Leap(Simulation sim, Unit caster)
        {
            var enemy = sim.GetUnit(LeapTargetId);
            if (enemy == null || !enemy.IsAlive || caster.IsRooted || caster.IsStunned)
            {
                LeapTargetId = -1;
                return;
            }
            var dir = LancelotCommon.FaceAim(caster, enemy.Position);
            float gap = Simulation.HullRadius + enemy.HullRadius + 20f;
            float distance = Math.Clamp(Vector2.Distance(caster.Position, enemy.Position) - gap, 10f, LeapRange);
            EmitCue(sim, caster, LancelotCues.Second);
            sim.StartDash(caster, this, caster.Position + dir * distance, LeapSpeed, LancelotCommon.Dash(caster, CombatLevel, HitRadius, distance, LeapSpeed));
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (target.Id != LeapTargetId || !LancelotCommon.Damage(sim, caster, target, DamageMultiplier, out bool canDisplace)) return;
            EmitCue(sim, caster, LancelotCues.Hit, target.Position);
            if (canDisplace) sim.ApplyModifier<StunModifier>(target, caster, StunDuration);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason) => LeapTargetId = -1;

        protected internal override void OnDefenseBlockedAttack(
            Simulation sim, Unit caster, Unit attacker, Unit attackerAbilityOwner,
            Ability attackerAbility, int attackerAbilityIndex, bool parried,
            bool isProjectile, bool isDash, int attackLevel)
        {
            if (!sim.IsAuthority || !IsStanceActive || !caster.IsAlive || attacker == null) return;
            var enemy = LancelotW.HeroOf(sim, attacker);
            StanceRemaining = 0f;
            LancelotW.TrimDefense(caster, this, StanceGrace);
            CooldownRemaining = MathF.Min(CooldownRemaining, SuccessCooldown * caster.CooldownMultiplier);
            if (enemy != null && caster.IsSkillOpponent(enemy)) LeapTargetId = enemy.Id;
            var owner = attackerAbilityOwner ?? attacker;
            if (attackerAbility != null && attackerAbilityIndex >= 0 && !attackerAbility.IsComboFor(owner)
                && known.Count < MaxKnown && !Knows(owner.Id, attackerAbilityIndex))
                known.Add((owner.Id, (short)attackerAbilityIndex));
            EmitCue(sim, caster, LancelotCues.Caught);
            LancelotMadness.Report(sim, caster, hit: true);
        }

        bool IKnownAttackDefense.Repels(Simulation sim, Unit owner, Unit attacker, int attackAbility, Vector2 travel)
        {
            // A Stand attacks with the skill of its hero, and that is what he has learned.
            int ownerId = attacker.Id;
            if (known.Count > 0 && attackAbility >= 0 && attackAbility < attacker.abilities.Count
                && attacker.abilities[attackAbility].TryResolveDelegatedAttackAbility(sim, attacker, out var hero, out var skill) && hero != null
                && hero.abilities.IndexOf(skill) is int index && index >= 0)
            {
                ownerId = hero.Id;
                attackAbility = index;
            }
            // In the stance the same skill is cut again and brings him to the enemy again.
            if (IsStanceActive || known.Count == 0 || !Knows(ownerId, attackAbility)
                || !owner.IsAlive || owner.IsStunned || LancelotMadness.FormOf(owner) == null) return false;
            float length = travel.Length();
            if (length < 1e-6f || -Vector2.Dot(Simulation.SafeForward(owner), travel) < length * MathF.Cos(KnownAngle * MathF.PI / 360f) - 1e-6f) return false;
            EmitCue(sim, owner, LancelotCues.Stopped);
            return true;
        }

        void End(Simulation sim, Unit caster)
        {
            StanceRemaining = 0f;
            LancelotW.TrimDefense(caster, this, 0f);
        }

        protected internal override void OnDefensePierced(Simulation sim, Unit caster)
        {
            if (IsStanceActive) LancelotMadness.Report(sim, caster, hit: false);
            StanceRemaining = 0f;
        }

        internal override void CancelActive(Simulation sim, Unit caster) => End(sim, caster);
        internal override bool HasSnapshotState => StanceRemaining > 0f || LeapTargetId >= 0 || known.Count > 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(StanceRemaining);
            w.Write(LeapTargetId);
            w.Write((byte)known.Count);
            foreach (var (owner, ability) in known)
            {
                w.Write(owner);
                w.Write(ability);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            float stance = r.ReadSingle();
            int target = r.ReadInt32();
            int count = r.ReadByte();
            if (!(stance >= 0f && stance <= StanceDuration + 0.01f) || target < -1 || count > MaxKnown) throw new InvalidDataException("Bad LancelotCleave.");
            known.Clear();
            for (int i = 0; i < count; i++)
            {
                int owner = r.ReadInt32();
                short ability = r.ReadInt16();
                if (owner < 0 || ability < 0) throw new InvalidDataException("Bad LancelotCleave skill.");
                known.Add((owner, ability));
            }
            StanceRemaining = stance;
            LeapTargetId = target;
        }

        internal override void ResetSnapshotState()
        {
            StanceRemaining = 0f;
            LeapTargetId = -1;
            known.Clear();
        }
    }

    /// <summary>E of Madness: a dash through the enemies, up to three in a row.</summary>
    public sealed class LancelotPursuit : LancelotMadnessChain
    {
        public const string Name = "lancelot_madness_pursuit";
        public float Distance { get; private set; }
        public float Speed { get; private set; }
        public float HitRadius { get; private set; }
        bool landed;

        public static LancelotPursuit FromData()
        {
            var a = new LancelotPursuit
            {
                Distance = LancelotCommon.Value(Name, "distance"),
                Speed = LancelotCommon.Value(Name, "speed"),
                HitRadius = LancelotCommon.Value(Name, "hit_radius"),
            };
            a.LoadChain(Name);
            return a;
        }

        public override float RangeHint => Distance;
        protected override bool IsStriking(Unit caster) => base.IsStriking(caster) || (caster.Dash != null && caster.Dash.AbilityIndex == caster.abilities.IndexOf(this));
        protected internal override bool CanCast(Simulation sim, Unit caster) => !caster.IsRooted && base.CanCast(sim, caster);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            landed = false;
            var dir = LancelotCommon.FaceAim(caster, target.Point);
            EmitCue(sim, caster, LancelotCues.Start);
            sim.StartDash(caster, this, caster.Position + dir * Distance, Speed, LancelotCommon.Dash(caster, CombatLevel, HitRadius, Distance, Speed));
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (!LancelotCommon.Damage(sim, caster, target, DamageMultiplier, out _)) return;
            EmitCue(sim, caster, LancelotCues.Hit, target.Position);
            landed |= LancelotMadness.Feeds(target);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            Advance(sim, caster, landed);
            landed = false;
        }

        internal override bool HasSnapshotState => landed || base.HasSnapshotState;

        internal override void WriteState(BinaryWriter w)
        {
            base.WriteState(w);
            w.Write(landed);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            base.ReadState(r, sim, caster);
            landed = r.ReadBoolean();
        }

        internal override void ResetSnapshotState()
        {
            base.ResetSnapshotState();
            landed = false;
        }
    }

    /// <summary>R of Madness: blade against blade. Breaks a raised guard and drives the enemy in front of him, into a wall if there is one.</summary>
    public sealed class LancelotBreak : LancelotMadnessButton
    {
        public const string Name = "lancelot_madness_break";
        public float Distance { get; private set; }
        public float Speed { get; private set; }
        public float HitRadius { get; private set; }
        public float PushAhead { get; private set; }
        /// <summary>Added to the blow against an enemy whose guard he has just broken.</summary>
        public float BrokenMultiplier { get; private set; }
        public float WallMultiplier { get; private set; }
        public float WallStun { get; private set; }

        bool landed;
        // The enemies whose guard this press broke.
        const int MaxBroken = 8;
        readonly System.Collections.Generic.List<int> broken = new System.Collections.Generic.List<int>(MaxBroken);

        public static LancelotBreak FromData()
        {
            var a = new LancelotBreak
            {
                Distance = LancelotCommon.Value(Name, "distance"),
                Speed = LancelotCommon.Value(Name, "speed"),
                HitRadius = LancelotCommon.Value(Name, "hit_radius"),
                PushAhead = LancelotCommon.Value(Name, "push_ahead"),
                BrokenMultiplier = LancelotCommon.Value(Name, "broken_strength_mult"),
                WallMultiplier = LancelotCommon.Value(Name, "wall_strength_mult"),
                WallStun = LancelotCommon.Value(Name, "wall_stun"),
            };
            a.LoadBase(Name);
            return a;
        }

        public override float RangeHint => Distance;
        protected internal override bool CanCast(Simulation sim, Unit caster) => !caster.IsRooted && base.CanCast(sim, caster);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            ResetSnapshotState();
            var dir = LancelotCommon.FaceAim(caster, target.Point);
            EmitCue(sim, caster, LancelotCues.Start);
            BreakGuards(sim, caster, dir);
            sim.StartDash(caster, this, caster.Position + dir * Distance, Speed, LancelotCommon.Dash(caster, CombatLevel, HitRadius, Distance, Speed));
        }

        protected internal override void OnDashStep(Simulation sim, Unit caster, DashState dash, Vector2 fromPos, Vector2 toPos) =>
            BreakGuards(sim, caster, Simulation.SafeForward(caster));

        // The dash meets a guard before the ability hears of the hit, so the guard breaks one step ahead of the contact.
        void BreakGuards(Simulation sim, Unit caster, Vector2 dir)
        {
            if (!sim.IsAuthority) return;
            var ahead = caster.Position + dir * (Speed * Simulation.TickDt * 1.5f);
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!sim.CanHitEnemy(caster, enemy)) continue;
                if (Simulation.DistanceToSegment(sim.SeenPosition(caster, enemy), caster.Position, ahead) > HitRadius + enemy.HullRadius) continue;
                if (!sim.BreakDefense(enemy)) continue;
                if (broken.Count < MaxBroken && !broken.Contains(enemy.Id)) broken.Add(enemy.Id);
                EmitCue(sim, caster, LancelotCues.Second, enemy.Position);
            }
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (!LancelotCommon.Damage(sim, caster, target, DamageMultiplier + (broken.Contains(target.Id) ? BrokenMultiplier : 0f), out bool canDisplace)) return;
            EmitCue(sim, caster, LancelotCues.Hit, target.Position);
            landed |= LancelotMadness.Feeds(target);
            if (!canDisplace) return;
            LancelotCommon.DriveAhead(sim, caster, this, target, PushAhead, Speed);
        }

        protected internal override void OnKnockbackWallHit(Simulation sim, Unit caster, Unit target)
        {
            if (!sim.CanHitEnemy(caster, target)) return;
            LancelotCommon.Damage(sim, caster, target, WallMultiplier, out _);
            sim.ApplyModifier<StunModifier>(target, caster, WallStun);
            EmitCue(sim, caster, LancelotCues.WallHit, target.Position);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            LancelotMadness.Report(sim, caster, landed);
            ResetSnapshotState();
        }

        internal override bool HasSnapshotState => landed || broken.Count > 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(landed);
            w.Write((byte)broken.Count);
            foreach (int id in broken) w.Write(id);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            landed = r.ReadBoolean();
            int count = r.ReadByte();
            if (count > MaxBroken) throw new InvalidDataException("Bad LancelotBreak.");
            broken.Clear();
            for (int i = 0; i < count; i++) broken.Add(r.ReadInt32());
        }

        internal override void ResetSnapshotState()
        {
            landed = false;
            broken.Clear();
        }
    }

    /// <summary>D of Madness: the cables of his armour catch the first enemy, drag them closer and do not let them go far.</summary>
    public sealed class LancelotShackle : LancelotMadnessButton
    {
        public const string Name = "lancelot_madness_shackle";
        public float Distance { get; private set; }
        public float Speed { get; private set; }
        public float Radius { get; private set; }
        public float HoldDuration { get; private set; }
        /// <summary>The held enemy cannot be further from him than this.</summary>
        public float Leash { get; private set; }
        public float PullSpeed { get; private set; }
        /// <summary>He walks away himself: at this distance the cables jerk the enemy up to <see cref="YankStop"/> from him, every time.</summary>
        public float YankDistance { get; private set; }
        public float YankStop { get; private set; }
        public float YankSpeed { get; private set; }
        public float BreakDistance { get; private set; }

        public static LancelotShackle FromData()
        {
            var a = new LancelotShackle
            {
                Distance = LancelotCommon.Value(Name, "distance"),
                Speed = LancelotCommon.Value(Name, "speed"),
                Radius = LancelotCommon.Value(Name, "radius"),
                HoldDuration = LancelotCommon.Value(Name, "hold_duration"),
                Leash = LancelotCommon.Value(Name, "leash"),
                PullSpeed = LancelotCommon.Value(Name, "pull_speed"),
                YankDistance = LancelotCommon.Value(Name, "yank_distance"),
                YankStop = LancelotCommon.Value(Name, "yank_stop"),
                YankSpeed = LancelotCommon.Value(Name, "yank_speed"),
                BreakDistance = LancelotCommon.Value(Name, "break_distance"),
            };
            a.LoadBase(Name);
            return a;
        }

        public static LancelotShackleModifier HoldOf(Unit caster) => LancelotCommon.MarkOf<LancelotShackleModifier>(caster);
        public override float RangeHint => Distance;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = LancelotCommon.FaceAim(caster, target.Point);
            EmitCue(sim, caster, LancelotCues.Start);
            var p = ProjectileParams.Linear(Radius, EffectiveCombatLevel(caster), dieWithSource: true);
            p.StopOnTerrain = true;
            sim.LaunchProjectile(caster, this, dir, Speed, Distance, Distance / Speed + 0.1f, p);
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target) =>
            LancelotCommon.EstimateProjectile(sim, source, projectile, target, DamageMultiplier);

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (!LancelotCommon.ProjectileDamage(sim, source, projectile, target, DamageMultiplier, out bool canDisplace)) return;
            EmitCue(sim, source, LancelotCues.Hit, target.Position);
            if (projectile.Parried || !source.IsAlive || target.Kind == UnitKind.Ward) return;
            LancelotMadness.Report(sim, source, hit: LancelotMadness.Feeds(target));
            if (!target.IsAlive) return;
            var hold = sim.ApplyModifier<LancelotShackleModifier>(target, source, HoldDuration);
            if (hold == null) return;
            hold.LastPosition = target.Position;
            var towards = Simulation.SafeDirection(target.Position, source.Position, -projectile.Direction, out _);
            float pull = Vector2.Distance(source.Position, target.Position) - Leash;
            if (canDisplace && pull > 1f && Simulation.CanGrabEnemy(sim, source, target, EffectiveCombatLevel(source)))
                sim.ApplyKnockback(target, source, towards, pull, pull / PullSpeed, source: this);
        }

        protected internal override void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason)
        {
            if (!projectile.HitEnemy) LancelotMadness.Report(sim, source, hit: false);
        }

        internal override void FollowAfterDashes(Simulation sim, Unit caster)
        {
            if (!sim.IsAuthority) return;
            var hold = HoldOf(caster);
            if (hold == null) return;
            var enemy = hold.Parent;
            int level = EffectiveCombatLevel(caster);
            if (!LancelotWire.KeepOnLeash(sim, caster, enemy, level, ref hold.LastPosition, Leash, BreakDistance))
            {
                enemy.modifiers.Remove(hold);
                return;
            }
            float distance = Vector2.Distance(caster.Position, enemy.Position);
            if (distance < YankDistance || enemy.Knockback != null || !Simulation.CanGrabEnemy(sim, caster, enemy, level, maintainingLeash: true)) return;
            float pull = distance - YankStop;
            if (enemy.Dash != null) sim.EndDash(enemy, DashEnd.Interrupted);
            sim.ApplyKnockback(enemy, caster, Simulation.SafeDirection(enemy.Position, caster.Position, -Simulation.SafeForward(caster), out _), pull, pull / YankSpeed, source: this);
            EmitCue(sim, caster, LancelotCues.Second, enemy.Position);
        }
    }
}