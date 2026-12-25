using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Lancelot T, the guns: draws the automatic and the rifle by turns. Each fights with its own Q, E and R like any other weapon;
    /// T with a gun in hand is <see cref="LancelotGatling"/>. While he holds the automatic, his basic attack is a shot.
    /// </summary>
    public sealed class LancelotArmory : Ability, IRangedBasicAttackAbility
    {
        public const string Name = "lancelot_armory";

        public float ShotRange { get; private set; }
        public float ShotInterval { get; private set; }
        public float ShotPoint { get; private set; }
        public float ShotSpeed { get; private set; }
        public float ShotRadius { get; private set; }
        /// <summary>Share of his Agility one basic shot deals.</summary>
        public float ShotAgility { get; private set; }

        /// <summary>What the next press draws.</summary>
        public LancelotWeapon Next { get; private set; } = LancelotWeapon.Automatic;
        public LancelotGatling Gatling { get; internal set; }

        public static LancelotArmory Of(Unit unit) => unit?.FindAbility<LancelotArmory>();
        public static bool IsGun(LancelotWeapon weapon) => weapon is LancelotWeapon.Automatic or LancelotWeapon.Rifle;
        public static bool HoldsGun(Unit unit) => LancelotD.Of(unit) is LancelotD d && IsGun(d.Weapon);

        public static LancelotArmory FromData() => new LancelotArmory
        {
            CastTime = LancelotCommon.Value(Name, "custom_cast_time"),
            Cooldown = LancelotCommon.Value(Name, "custom_cooldown"),
            ShotRange = LancelotCommon.Value(Name, "shot_range"),
            ShotInterval = LancelotCommon.Value(Name, "shot_interval"),
            ShotPoint = LancelotCommon.Value(Name, "shot_point"),
            ShotSpeed = LancelotCommon.Value(Name, "shot_speed"),
            ShotRadius = LancelotCommon.Value(Name, "shot_radius"),
            ShotAgility = LancelotCommon.Value(Name, "shot_agility_mult"),
        };

        public override float EffectiveCooldown(Unit caster) => base.EffectiveCooldown(caster)
            - LancelotTalents.Bonus(caster, LancelotTalents.FullMagazine, LancelotTalents.FullMagazineCooldown) * (caster?.CooldownMultiplier ?? 1f);
        internal override bool AllowsMovementDuringCast => true;
        public override bool AimOnHudClick => false;
        public override bool IsExhausted(Simulation sim, Unit caster) => LancelotMadness.FormOf(caster) != null;
        protected internal override bool CanCast(Simulation sim, Unit caster) => LancelotMadness.FormOf(caster) == null;
        protected internal override Ability ActiveForm(Simulation sim, Unit caster) => Gatling != null && HoldsGun(caster) ? Gatling : this;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            LancelotD.Of(caster)?.DrawGun(caster, Next);
            Next = Next == LancelotWeapon.Automatic ? LancelotWeapon.Rifle : LancelotWeapon.Automatic;
            EmitCue(sim, caster, LancelotCues.Drawn);
        }

        // ------------------------------------------------------------------ basic attack with the automatic

        public bool IsRangedBasicAttackActive(Unit caster) => LancelotD.Of(caster)?.Weapon == LancelotWeapon.Automatic;
        public float BasicAttackRange(Unit caster) => ShotRange;
        public float BasicAttackInterval(Unit caster) => ShotInterval;
        public float BasicAttackPoint(Unit caster) => ShotPoint;

        public bool TryFireRangedBasicAttack(Simulation sim, Unit caster, Unit target)
        {
            if (target == null || !target.IsAlive) return false;
            EmitCue(sim, caster, LancelotCues.Shot, target.Position);
            var p = ProjectileParams.Tracking(target.Id, ShotRadius, level: 0);
            p.CollideWithAttacks = false;
            p.CanHitWards = true;
            sim.LaunchTrackingProjectile(caster, this, target, ShotSpeed, 3f, p);
            return true;
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            if (target.Kind == UnitKind.Ward) sim.DamageWardHit(attacker, target);
            else
                using (sim.BeginDamageSourceScope(DamageSourceKind.BasicAttack))
                    sim.ApplyDamage(attacker, target, attacker.Agility * ShotAgility, isDirect: true);
            EmitCue(sim, source, LancelotCues.Hit, target.Position);
            if (!target.IsAlive && attacker.AttackWardId == target.Id) attacker.AttackWardId = -1;
        }

        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetSnapshotState();
        internal override bool HasSnapshotState => Next != LancelotWeapon.Automatic;
        internal override void WriteState(BinaryWriter w) => w.Write((byte)Next);

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            var next = (LancelotWeapon)r.ReadByte();
            if (!IsGun(next)) throw new InvalidDataException("Bad LancelotArmory state.");
            Next = next;
        }

        internal override void ResetSnapshotState() => Next = LancelotWeapon.Automatic;
    }

    /// <summary>
    /// A stream of bullets fired for the whole cast. The barrel follows the cursor no faster than <see cref="TurnSpeed"/>, without one it keeps the line of the press.
    /// The button is spent by the first bullet, so a stun in the middle does not give it back.
    /// </summary>
    public abstract class LancelotGunfire : LancelotWeaponAbility
    {
        /// <summary>Seconds between two bullets.</summary>
        public float ShotGap { get; private set; }
        public float Distance { get; private set; }
        public float Speed { get; private set; }
        public float Radius { get; private set; }
        /// <summary>Degrees per second.</summary>
        public float TurnSpeed { get; private set; }

        public int ShotsDone { get; private set; }
        /// <summary>Where the barrel looks, and where the cursor pulls it.</summary>
        public Vector2 Aim { get; private set; } = Vector2.UnitX;
        Vector2 aimGoal = Vector2.UnitX;

        protected void LoadGunfire(string name)
        {
            LoadBase(name);
            ShotGap = LancelotCommon.Value(name, "shot_gap");
            Distance = LancelotCommon.Value(name, "distance");
            Speed = LancelotCommon.Value(name, "speed");
            Radius = LancelotCommon.Value(name, "radius");
            TurnSpeed = LancelotCommon.Value(name, "turn_speed");
        }

        public abstract int ShotsFor(Unit caster);
        /// <summary>× STR of one bullet that hits now.</summary>
        public virtual float BulletMultiplier(Unit caster) => DamageMultiplier;
        protected virtual Vector2 DirectionOf(int shot, Unit caster) => Aim;
        /// <summary>Where the barrel looks this tick; <paramref name="byCursor"/> is where the cursor has pulled it.</summary>
        protected virtual Vector2 AimFor(Simulation sim, Unit caster, Vector2 byCursor) => byCursor;

        public override float RangeHint => Distance;
        public override float CastTimeFor(Unit caster) => CastTime + ShotsFor(caster) * ShotGap;
        public override bool CanSteerCast => TurnSpeed > 0f;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            base.OnCastStart(sim, caster);
            ShotsDone = 0;
            Aim = aimGoal = Simulation.SafeForward(caster);
        }

        protected internal override bool OnCastAim(Simulation sim, Unit caster, Vector2 point)
        {
            if (!Simulation.TryDirection(caster.Position, point, out var dir, out _)) return false;
            aimGoal = dir;
            return true;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (caster.Casting != this || Simulation.IsEffectivelyStunned(caster)) return;
            Aim = AimFor(sim, caster, Simulation.StepDirectionToward(Aim, aimGoal, TurnSpeed * dt * (MathF.PI / 180f)));
            int shots = ShotsFor(caster);
            float fired = CastTimeFor(caster) - CastTime - caster.CastRemaining;
            while (ShotsDone < shots && fired + 1e-4f >= ShotsDone * ShotGap)
            {
                if (ShotsDone == 0) BeginFire(sim, caster);
                var dir = DirectionOf(ShotsDone, caster);
                ShotsDone++;
                EmitCue(sim, caster, LancelotCues.Shot, caster.Position + dir * 100f);
                var p = ProjectileParams.Linear(Radius, EffectiveCombatLevel(caster));
                p.StopOnTerrain = true;
                sim.LaunchProjectile(caster, this, dir, Speed, Distance, Distance / Speed + 0.1f, p);
            }
        }

        /// <summary>He may walk one way and fire another: the barrel decides where he looks.</summary>
        internal override bool StepPostTurn(Simulation sim, Unit caster, float dt)
        {
            if (caster.Casting == this) Simulation.Face(caster, Aim, instant: true);
            return false;
        }

        protected virtual void BeginFire(Simulation sim, Unit caster) => EmitCue(sim, caster, LancelotCues.Start);

        protected internal override void ApplyInterruptCooldown(Simulation sim, Unit caster, bool startCooldown, bool beforeCastStart = false)
        {
            if (ShotsDone > 0) ApplyCompleteCooldown(sim, caster);
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            if (ShotsDone > 0) EndFire(sim, caster);
            ShotsDone = 0;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            EndFire(sim, caster);
            ShotsDone = 0;
        }

        /// <summary>The last bullet is out, or the stream was broken.</summary>
        protected virtual void EndFire(Simulation sim, Unit caster) { }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target) =>
            LancelotCommon.EstimateProjectile(sim, source, projectile, target, BulletMultiplier(source));

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (LancelotCommon.ProjectileDamage(sim, source, projectile, target, BulletMultiplier(source), out _))
                EmitCue(sim, source, LancelotCues.Hit, target.Position);
        }

        internal override bool HasSnapshotState => ShotsDone > 0 || Aim != Vector2.UnitX || aimGoal != Vector2.UnitX;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)ShotsDone);
            w.Write(Aim.X);
            w.Write(Aim.Y);
            w.Write(aimGoal.X);
            w.Write(aimGoal.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            int done = r.ReadByte();
            var aim = new Vector2(r.ReadSingle(), r.ReadSingle());
            var goal = new Vector2(r.ReadSingle(), r.ReadSingle());
            if (done > 200 || !Simulation.IsFinite(aim) || !Simulation.IsFinite(goal)) throw new InvalidDataException("Bad gunfire state.");
            ShotsDone = done;
            Aim = aim;
            aimGoal = goal;
        }

        internal override void ResetSnapshotState()
        {
            ShotsDone = 0;
            Aim = aimGoal = Vector2.UnitX;
        }

        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetSnapshotState();
    }

    /// <summary>Automatic Q: a burst on the move that finds the nearest enemy he sees in range by itself; with nobody there the barrel follows the cursor.</summary>
    public sealed class LancelotBurst : LancelotGunfire
    {
        public const string Name = "lancelot_automatic_burst";
        public override LancelotButton Button => LancelotButton.Hit;
        public int Shots { get; private set; }

        public static LancelotBurst FromData()
        {
            var a = new LancelotBurst { Shots = (int)LancelotCommon.Value(Name, "shots") };
            a.LoadGunfire(Name);
            return a;
        }

        internal override bool AllowsMovementDuringCast => true;
        public override int ShotsFor(Unit caster) => Shots + (LancelotTalents.Has(caster, LancelotTalents.FullMagazine) ? LancelotTalents.FullMagazineShots : 0);

        protected override Vector2 AimFor(Simulation sim, Unit caster, Vector2 byCursor)
        {
            var enemy = LancelotCommon.NearestSeen(sim, caster, caster.Position, Distance);
            return enemy == null ? byCursor : Simulation.SafeDirection(caster.Position, sim.SeenPosition(caster, enemy), byCursor, out _);
        }
    }

    /// <summary>Automatic R: the rest of the magazine in one quick burst straight ahead, and the empty gun is thrown away. The line is fixed by the press: whoever steps off it is safe from the rest.</summary>
    public sealed class LancelotMagazine : LancelotGunfire
    {
        public const string Name = "lancelot_automatic_magazine";
        public override LancelotButton Button => LancelotButton.Throw;
        public int Shots { get; private set; }
        /// <summary>Degrees between the outermost bullets: the shake of the barrel, not a fan.</summary>
        public float Angle { get; private set; }
        /// <summary>So many bullets carry the whole damage of R; the rest pass the same enemy.</summary>
        public int FullHits { get; private set; }

        /// <summary>Damage of the whole R, fixed by the first bullet: the gun leaves his hands before the last one lands.</summary>
        public float TotalMultiplier { get; private set; }
        int victimA = -1, victimB = -1, hitsA, hitsB;
        // Spreads the bullets evenly and in no visible order, the first one goes straight.
        const float GoldenStep = 0.618034f;

        public static LancelotMagazine FromData()
        {
            var a = new LancelotMagazine
            {
                Shots = (int)LancelotCommon.Value(Name, "shots"),
                Angle = LancelotCommon.Value(Name, "angle"),
                FullHits = (int)LancelotCommon.Value(Name, "full_hits"),
            };
            a.LoadGunfire(Name);
            return a;
        }

        public override int ShotsFor(Unit caster) => Shots;
        public override float BulletMultiplier(Unit caster) => TotalMultiplier / FullHits;

        protected override Vector2 DirectionOf(int shot, Unit caster) =>
            LancelotCommon.Rotated(Aim, Angle * ((0.5f + shot * GoldenStep) % 1f - 0.5f));

        protected override void BeginFire(Simulation sim, Unit caster)
        {
            TotalMultiplier = LancelotR.Of(caster)?.MultiplierFor(caster) ?? DamageMultiplier;
            victimA = victimB = -1;
            hitsA = hitsB = 0;
            LancelotD.Of(caster)?.BeginThrow();
            base.BeginFire(sim, caster);
        }

        protected override void EndFire(Simulation sim, Unit caster) => LancelotD.Of(caster)?.GiveAway();

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            // Two enemies on the line are counted apart; a third one is rare and takes what hits it.
            // A Stand and its hero share one health.
            int id = target.SharesOwnerHealth && sim.GetHero(target) is Unit owner ? owner.Id : target.Id;
            if (victimA < 0 || victimA == id)
            {
                victimA = id;
                if (++hitsA > FullHits) return;
            }
            else if (victimB < 0 || victimB == id)
            {
                victimB = id;
                if (++hitsB > FullHits) return;
            }
            base.OnProjectileHit(sim, source, projectile, target);
        }

        internal override bool HasSnapshotState => TotalMultiplier > 0f || base.HasSnapshotState;

        internal override void WriteState(BinaryWriter w)
        {
            base.WriteState(w);
            w.Write(TotalMultiplier);
            w.Write(victimA);
            w.Write(victimB);
            w.Write((byte)Math.Min(hitsA, 255));
            w.Write((byte)Math.Min(hitsB, 255));
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            base.ReadState(r, sim, caster);
            float total = r.ReadSingle();
            int a = r.ReadInt32(), b = r.ReadInt32();
            int countA = r.ReadByte(), countB = r.ReadByte();
            if (!(total >= 0f && total <= 100f) || a < -1 || b < -1) throw new InvalidDataException("Bad LancelotMagazine state.");
            TotalMultiplier = total;
            victimA = a;
            victimB = b;
            hitsA = countA;
            hitsB = countB;
        }

        internal override void ResetSnapshotState()
        {
            base.ResetSnapshotState();
            TotalMultiplier = 0f;
            victimA = victimB = -1;
            hitsA = hitsB = 0;
        }
    }

    /// <summary>
    /// T with a gun in hand: the black gatling. It burns every button the gun still has, and each one is a while of fire.
    /// He stands and the barrel turns slowly, so it is walked around. The gun is gone afterwards.
    /// </summary>
    public sealed class LancelotGatling : LancelotGunfire
    {
        public const string Name = "lancelot_gatling";
        // It belongs to no single button: CanCast, the cooldown and the price are its own.
        public override LancelotButton Button => LancelotButton.None;
        public int ShotsPerButton { get; private set; }

        public static LancelotGatling FromData()
        {
            var a = new LancelotGatling { ShotsPerButton = (int)LancelotCommon.Value(Name, "shots_per_button") };
            a.LoadGunfire(Name);
            return a;
        }

        public override int ShotsFor(Unit caster) => ShotsPerButton * Math.Max(1, LancelotD.Of(caster)?.ButtonsLeft ?? 0);
        public override bool IsExhausted(Simulation sim, Unit caster) => false;
        protected internal override bool CanCast(Simulation sim, Unit caster) => LancelotArmory.HoldsGun(caster) && LancelotD.Of(caster).ButtonsLeft > 0;
        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster) { }

        /// <summary>The second press lets go of the trigger, but not the double press that started it.</summary>
        bool CanLetGo(Unit caster) => caster.Casting == this && caster.IsAlive && !caster.IsStunned && ShotsDone >= LetGoShots;
        const int LetGoShots = 4;
        public override bool CanUseInCurrentState(Simulation sim, Unit caster) => CanLetGo(caster) || base.CanUseInCurrentState(sim, caster);

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            handled = CanLetGo(caster);
            if (handled) sim.CancelCast(caster, startCooldown: false);
            return handled;
        }

        protected override void EndFire(Simulation sim, Unit caster)
        {
            LancelotD.Of(caster)?.Drop();
            EmitCue(sim, caster, LancelotCues.WeaponExpired);
        }
    }

    /// <summary>Automatic E: a slide in any direction with a burst into the nearest enemy he sees.</summary>
    public sealed class LancelotSlideFire : LancelotWeaponAbility, ILancelotMove
    {
        public const string Name = "lancelot_automatic_slide";
        public override LancelotButton Button => LancelotButton.Move;
        public float Distance { get; private set; }
        public float MinDistance { get; private set; }
        public float Speed { get; private set; }
        public int Shots { get; private set; }
        public float ShotGap { get; private set; }
        public float ShotDistance { get; private set; }
        public float ShotSpeed { get; private set; }
        public float ShotRadius { get; private set; }

        public int ShotsLeft { get; private set; }
        public float ShotRemaining { get; private set; }
        /// <summary>Where the last bullet went.</summary>
        public Vector2 Aim { get; private set; } = Vector2.UnitX;

        internal override bool IsRunning => ShotsLeft > 0;

        public static LancelotSlideFire FromData()
        {
            var a = new LancelotSlideFire
            {
                Distance = LancelotCommon.Value(Name, "distance"),
                MinDistance = LancelotCommon.Value(Name, "min_distance"),
                Speed = LancelotCommon.Value(Name, "speed"),
                Shots = (int)LancelotCommon.Value(Name, "shots"),
                ShotGap = LancelotCommon.Value(Name, "shot_gap"),
                ShotDistance = LancelotCommon.Value(Name, "shot_distance"),
                ShotSpeed = LancelotCommon.Value(Name, "shot_speed"),
                ShotRadius = LancelotCommon.Value(Name, "shot_radius"),
            };
            a.LoadBase(Name);
            return a;
        }

        public override float RangeHint => Distance;
        /// <summary>Only while the automatic is in his hand and the slide is still there.</summary>
        public override float AmbientRangeHintFor(Unit caster) =>
            LancelotD.Of(caster) is LancelotD d && d.Weapon == LancelotWeapon.Automatic && d.CanUse(Button) ? ShotDistance : 0f;
        protected internal override bool CanCast(Simulation sim, Unit caster) => !caster.IsRooted && base.CanCast(sim, caster);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            LancelotD.Of(caster)?.LockMoves(caster, this);
            var slide = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            float distance = Math.Clamp(Vector2.Distance(caster.Position, target.Point), MinDistance, Distance);
            Aim = slide;
            ShotsLeft = Shots;
            ShotRemaining = 0f;
            TurnToEnemy(sim, caster);
            Simulation.Face(caster, Aim, instant: true);
            EmitCue(sim, caster, LancelotCues.Start);
            var dash = LancelotCommon.Dash(caster, CombatLevel, Simulation.HullRadius, distance, Speed);
            dash.NoUnitHits = true;
            dash.KeepFacing = true;
            sim.StartDash(caster, this, caster.Position + slide * distance, Speed, dash);
        }

        void TurnToEnemy(Simulation sim, Unit caster)
        {
            var enemy = LancelotCommon.NearestSeen(sim, caster, caster.Position, ShotDistance);
            if (enemy != null) Aim = Simulation.SafeDirection(caster.Position, sim.SeenPosition(caster, enemy), Aim, out _);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (ShotsLeft <= 0) return;
            if (!caster.IsAlive || Simulation.IsEffectivelyStunned(caster))
            {
                ShotsLeft = 0;
                return;
            }
            for (ShotRemaining -= dt; ShotsLeft > 0 && ShotRemaining <= 1e-4f; ShotRemaining += ShotGap)
            {
                ShotsLeft--;
                TurnToEnemy(sim, caster);
                Simulation.Face(caster, Aim, instant: true);
                EmitCue(sim, caster, LancelotCues.Shot, caster.Position + Aim * 100f);
                var p = ProjectileParams.Linear(ShotRadius, EffectiveCombatLevel(caster));
                p.StopOnTerrain = true;
                sim.LaunchProjectile(caster, this, Aim, ShotSpeed, ShotDistance, ShotDistance / ShotSpeed + 0.1f, p);
            }
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target) =>
            LancelotCommon.EstimateProjectile(sim, source, projectile, target, DamageMultiplier);

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (LancelotCommon.ProjectileDamage(sim, source, projectile, target, DamageMultiplier, out _))
                EmitCue(sim, source, LancelotCues.Hit, target.Position);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ResetSnapshotState();
        internal override void CancelActive(Simulation sim, Unit caster) => ResetSnapshotState();
        internal override bool HasSnapshotState => ShotsLeft > 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)ShotsLeft);
            w.Write(ShotRemaining);
            w.Write(Aim.X);
            w.Write(Aim.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            int left = r.ReadByte();
            float wait = r.ReadSingle();
            var aim = new Vector2(r.ReadSingle(), r.ReadSingle());
            if (left > Shots || !(wait >= -1f && wait <= 10f) || !Simulation.IsFinite(aim)) throw new InvalidDataException("Bad LancelotSlideFire state.");
            ShotsLeft = left;
            ShotRemaining = wait;
            Aim = aim;
        }

        internal override void ResetSnapshotState()
        {
            ShotsLeft = 0;
            ShotRemaining = 0f;
        }
    }

    /// <summary>Rifle Q: takes aim, then one bullet through everyone on the line. While he aims, the barrel follows the cursor slowly.</summary>
    public sealed class LancelotPierceShot : LancelotWeaponAbility
    {
        public const string Name = "lancelot_rifle_shot";
        public override LancelotButton Button => LancelotButton.Hit;
        public float Distance { get; private set; }
        public float Speed { get; private set; }
        public float Radius { get; private set; }
        /// <summary>Degrees per second.</summary>
        public float TurnSpeed { get; private set; }
        Vector2 aimGoal = Vector2.UnitX;

        public static LancelotPierceShot FromData()
        {
            var a = new LancelotPierceShot
            {
                Distance = LancelotCommon.Value(Name, "distance"),
                Speed = LancelotCommon.Value(Name, "speed"),
                Radius = LancelotCommon.Value(Name, "radius"),
                TurnSpeed = LancelotCommon.Value(Name, "turn_speed"),
            };
            a.LoadBase(Name);
            return a;
        }

        public override float RangeHint => Distance;
        public override bool CanSteerCast => true;
        public float MultiplierFor(Unit caster) => DamageMultiplier + LancelotTalents.Bonus(caster, LancelotTalents.FullMagazine, LancelotTalents.FullMagazinePierce);

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            base.OnCastStart(sim, caster);
            aimGoal = Simulation.SafeForward(caster);
        }

        protected internal override bool OnCastAim(Simulation sim, Unit caster, Vector2 point)
        {
            if (!Simulation.TryDirection(caster.Position, point, out var dir, out _)) return false;
            aimGoal = dir;
            return true;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (caster.Casting != this || Simulation.IsEffectivelyStunned(caster)) return;
            Simulation.Face(caster, Simulation.StepDirectionToward(Simulation.SafeForward(caster), aimGoal, TurnSpeed * dt * (MathF.PI / 180f)), instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            EmitCue(sim, caster, LancelotCues.Start);
            var p = ProjectileParams.Linear(Radius, EffectiveCombatLevel(caster), destroyOnHit: false);
            p.StopOnTerrain = true;
            sim.LaunchProjectile(caster, this, Simulation.SafeForward(caster), Speed, Distance, Distance / Speed + 0.1f, p);
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target) =>
            LancelotCommon.EstimateProjectile(sim, source, projectile, target, MultiplierFor(source));

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (LancelotCommon.ProjectileDamage(sim, source, projectile, target, MultiplierFor(source), out _))
                EmitCue(sim, source, LancelotCues.Hit, target.Position);
        }

        internal override bool HasSnapshotState => aimGoal != Vector2.UnitX;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(aimGoal.X);
            w.Write(aimGoal.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            var goal = new Vector2(r.ReadSingle(), r.ReadSingle());
            if (!Simulation.IsFinite(goal)) throw new InvalidDataException("Bad LancelotPierceShot state.");
            aimGoal = goal;
        }

        internal override void ResetSnapshotState() => aimGoal = Vector2.UnitX;
    }

    /// <summary>Rifle E: a shot at point blank, and the recoil carries him back.</summary>
    public sealed class LancelotRecoil : LancelotWeaponAbility, ILancelotMove
    {
        public const string Name = "lancelot_rifle_recoil";
        public override LancelotButton Button => LancelotButton.Move;
        public float Reach { get; private set; }
        public float Angle { get; private set; }
        public float Knockback { get; private set; }
        public float KnockbackDuration { get; private set; }
        public float Distance { get; private set; }
        public float Speed { get; private set; }

        public static LancelotRecoil FromData()
        {
            var a = new LancelotRecoil
            {
                Reach = LancelotCommon.Value(Name, "reach"),
                Angle = LancelotCommon.Value(Name, "angle"),
                Knockback = LancelotCommon.Value(Name, "knockback"),
                KnockbackDuration = LancelotCommon.Value(Name, "knockback_duration"),
                Distance = LancelotCommon.Value(Name, "distance"),
                Speed = LancelotCommon.Value(Name, "speed"),
            };
            a.LoadBase(Name);
            return a;
        }

        public override float RangeHint => Reach;
        public override float ConeAngleHintFor(Unit caster) => Angle;
        protected internal override bool CanCast(Simulation sim, Unit caster) => !caster.IsRooted && base.CanCast(sim, caster);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            LancelotD.Of(caster)?.LockMoves(caster, this);
            var dir = LancelotCommon.FaceAim(caster, target.Point);
            EmitCue(sim, caster, LancelotCues.Start);
            StrikeArc(sim, caster, dir, Reach, Angle, Knockback, KnockbackDuration);
            // Whoever was hit may have answered with a stun or a counter: then there is no recoil.
            if (!caster.IsAlive || Simulation.IsEffectivelyStunned(caster)) return;
            var dash = LancelotCommon.Dash(caster, CombatLevel, Simulation.HullRadius, Distance, Speed);
            dash.NoUnitHits = true;
            dash.KeepFacing = true;
            sim.StartDash(caster, this, caster.Position - dir * Distance, Speed, dash);
        }
    }
}
