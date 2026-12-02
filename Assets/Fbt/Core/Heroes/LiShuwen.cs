using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Li Shuwen Q (li_shuwen_q): 1.0s crane-stance castpoint followed by a 750-unit piercing dash
    /// (stops at walls), dealing magical damage to enemies along the line and opening a 3s backdash-teleport
    /// recast (<see cref="LiShuwenQRecast"/>) onto the struck enemy.
    /// </summary>
    public sealed class LiShuwenQ : Ability
    {
        public const string Name = "li_shuwen_q";

        public int CombatLevel { get; set; } = 1;
        public float DashDistance { get; private set; }
        public float DashSpeed { get; private set; }
        public float HitRadius { get; private set; }
        public float CollisionRadius { get; private set; }
        public float DamageMultiplier { get; private set; }
        public float RecastWindow { get; private set; } = 3f;
        public LiShuwenQRecast Recast { get; internal set; }

        public float RecastRemaining { get; private set; }
        public int RecastTargetId { get; private set; } = -1;
        public bool RecastOpen => RecastRemaining > 1e-4f && RecastTargetId >= 0;

        public static LiShuwenQ Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.LiShuwen && unit.Abilities.Count > 0 && unit.Abilities[0] is LiShuwenQ q)
                return q;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is LiShuwenQ found) return found;
            return null;
        }

        public static LiShuwenQ FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new LiShuwenQ
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 1f),
                CastTime = Kv1.Float(values, "custom_cast_time"),
                Cooldown = Kv1.Float(values, "custom_cooldown"),
                DashDistance = Kv1.Float(values, "dash_distance"),
                DashSpeed = Kv1.Float(values, "dash_speed"),
                HitRadius = Kv1.Float(values, "hit_radius"),
                CollisionRadius = Kv1.Float(values, "collision_radius"),
                DamageMultiplier = Kv1.Float(values, "damage_multiplier"),
                RecastWindow = Kv1.Float(values, "recast_window", 3f),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => DashDistance;
        public override bool AimOnHudClick => true;

        protected internal override Ability ActiveForm(Simulation sim, Unit caster) =>
            RecastOpen && Recast != null ? Recast : this;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (RecastOpen && RecastWindow > 0f)
            {
                remainingSeconds = RecastRemaining;
                return Math.Clamp(RecastRemaining / RecastWindow, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            var dp = new DashParams
            {
                Duration = DashSpeed > 0f ? DashDistance / DashSpeed + 0.1f : 0.4f,
                HitRadius = HitRadius,
                ForwardRadius = -1f,
                CollisionRadius = CollisionRadius,
                Level = EffectiveCombatLevel(caster),
                StopOnHit = false,
                TerrainMode = DashTerrainMode.Stop,
            };
            caster.Knockback = null;
            sim.StartDash(caster, this, caster.Position + dir * DashDistance, DashSpeed, dp);
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, caster.Agility * DamageMultiplier, magical: true);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            float dealt = sim.ApplyMagicalDamage(caster, target, caster.Agility * DamageMultiplier);
            bool countered = sim.IsAuthority ? dealt <= 0f : LiShuwenF.Of(target)?.Stage == LiShuwenFStage.Stance;
            if (!countered && target.IsAlive && RecastWindow > 0f)
            {
                RecastTargetId = target.Id;
                RecastRemaining = RecastWindow;
            }
        }

        internal void ConsumeRecast()
        {
            RecastRemaining = 0f;
            RecastTargetId = -1;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (RecastRemaining <= 0f) return;
            RecastRemaining -= dt;
            var target = sim.GetUnit(RecastTargetId);
            if (RecastRemaining <= 1e-4f || target == null || !target.IsAlive)
                ConsumeRecast();
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ConsumeRecast();
        internal override void OnRoundReset(Simulation sim, Unit caster) => ConsumeRecast();
        internal override void ResetSnapshotState() => ConsumeRecast();

        internal override bool HasSnapshotState => RecastRemaining > 0f || RecastTargetId >= 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(RecastRemaining);
            w.Write(RecastTargetId);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            RecastRemaining = r.ReadSingle();
            RecastTargetId = r.ReadInt32();
            if (!(RecastRemaining >= 0f && RecastRemaining <= 60f)
                || RecastTargetId < -1 || (RecastTargetId >= 0 && sim.GetUnit(RecastTargetId) == null))
                throw new InvalidDataException("Bad LiShuwenQ state.");
        }
    }

    /// <summary>
    /// Li Shuwen Q recast (li_shuwen_q_recast): K-BW D-style backdash (300u backwards keeping facing at 3000 u/s),
    /// then teleports in front of the Q-struck enemy facing them and lands a LVL 1 magical strike with stun.
    /// </summary>
    public sealed class LiShuwenQRecast : Ability
    {
        public const string Name = "li_shuwen_q_recast";

        public int CombatLevel { get; set; } = 1;
        public float BackdashDistance { get; private set; } = 300f;
        public float BackdashSpeed { get; private set; } = 3000f;
        public float ArriveOffset { get; private set; } = 100f;
        public float DamageMultiplier { get; private set; } = 1.8f;
        public float StunDuration { get; private set; } = 0.45f;
        public LiShuwenQ Primary { get; internal set; }

        public int PendingTargetId { get; private set; } = -1;
        public int TeleportSeq { get; private set; }
        public int HitSeq { get; private set; }
        public int LastHitTargetId { get; private set; } = -1;

        public static LiShuwenQRecast Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.LiShuwen && unit.Abilities.Count > 6 && unit.Abilities[6] is LiShuwenQRecast q2)
                return q2;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is LiShuwenQRecast found) return found;
            return null;
        }

        public static LiShuwenQRecast FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new LiShuwenQRecast
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 1f),
                CastTime = Kv1.Float(values, "custom_cast_time", 0f),
                Cooldown = Kv1.Float(values, "custom_cooldown", 0f),
                BackdashDistance = Kv1.Float(values, "backdash_distance", 300f),
                BackdashSpeed = Kv1.Float(values, "backdash_speed", 3000f),
                ArriveOffset = Kv1.Float(values, "arrive_offset", 100f),
                DamageMultiplier = Kv1.Float(values, "damage_multiplier", 1.8f),
                StunDuration = Kv1.Float(values, "stun_duration", 0.45f),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            Primary != null && Primary.RecastOpen
            && sim.GetUnit(Primary.RecastTargetId) is Unit t
            && t.IsAlive && t.IsTargetable && !t.IsHiddenByItem;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Primary != null) return Primary.ActiveWindowFraction(sim, caster, out remainingSeconds);
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            int targetId = Primary != null ? Primary.RecastTargetId : -1;
            Primary?.ConsumeRecast();
            var victim = sim.GetUnit(targetId);
            if (victim == null || !victim.IsAlive || !victim.IsTargetable || victim.IsHiddenByItem) return;

            PendingTargetId = targetId;
            var backDir = -Simulation.SafeForward(caster);
            var dp = new DashParams
            {
                Duration = BackdashSpeed > 0f ? BackdashDistance / BackdashSpeed + 0.05f : 0.15f,
                Level = 0,
                NoUnitHits = true,
                KeepFacing = true,
                TerrainMode = DashTerrainMode.Slide,
            };
            caster.Knockback = null;
            sim.StartDash(caster, this, caster.Position + backDir * BackdashDistance, BackdashSpeed, dp);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            int targetId = PendingTargetId;
            PendingTargetId = -1;
            if (reason != DashEnd.Completed || !caster.IsAlive || caster.IsStunned) return;

            var victim = sim.GetUnit(targetId);
            if (victim == null || !victim.IsAlive || !victim.IsTargetable || victim.IsHiddenByItem) return;

            var forward = Simulation.SafeForward(caster);
            var desired = victim.Position - forward * ArriveOffset;
            caster.Position = sim.FindClearSpace(caster, desired);
            caster.LastTeleportTick = sim.Tick;
            caster.MoveTarget = null;
            caster.Knockback = null;
            caster.ClearBufferedOrders();
            var faceDir = Simulation.SafeDirection(caster.Position, victim.Position, forward, out _);
            Simulation.Face(caster, faceDir, instant: true);
            TeleportSeq++;

            if (!sim.CanHitEnemy(caster, victim, isDirect: true)) return;
            var seen = sim.SeenPosition(caster, victim);
            var def = sim.ResolveDefense(victim, EffectiveCombatLevel(caster), faceDir, caster.Position, canParry: false, out _, seen,
                blockedDamage: sim.EstimateHitDamage(caster, victim, caster.Agility * DamageMultiplier, magical: true));
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried) return;

            float dealt = sim.ApplyMagicalDamage(caster, victim, caster.Agility * DamageMultiplier);
            bool countered = sim.IsAuthority ? dealt <= 0f : LiShuwenF.Of(victim)?.Stage == LiShuwenFStage.Stance;
            if (countered) return;

            LastHitTargetId = victim.Id;
            HitSeq++;
            if (victim.IsAlive && StunDuration > 0f)
                sim.ApplyModifier<StunModifier>(victim, caster, StunDuration);
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) => PendingTargetId = -1;
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => PendingTargetId = -1;
        internal override void CancelActive(Simulation sim, Unit caster) => PendingTargetId = -1;
        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetSnapshotState();

        internal override void ResetSnapshotState()
        {
            PendingTargetId = -1;
            TeleportSeq = 0;
            HitSeq = 0;
            LastHitTargetId = -1;
        }

        internal override bool HasSnapshotState => PendingTargetId >= 0 || TeleportSeq != 0 || HitSeq != 0 || LastHitTargetId >= 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(PendingTargetId);
            w.Write(TeleportSeq);
            w.Write(HitSeq);
            w.Write(LastHitTargetId);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            PendingTargetId = r.ReadInt32();
            TeleportSeq = r.ReadInt32();
            HitSeq = r.ReadInt32();
            LastHitTargetId = r.ReadInt32();
            if (PendingTargetId < -1 || (PendingTargetId >= 0 && sim.GetUnit(PendingTargetId) == null)
                || TeleportSeq < 0 || HitSeq < 0
                || LastHitTargetId < -1 || (LastHitTargetId >= 0 && sim.GetUnit(LastHitTargetId) == null))
                throw new InvalidDataException("Bad LiShuwenQRecast state.");
        }
    }

    /// <summary>
    /// Li Shuwen W (li_shuwen_w): short 0.1s unit-targeted shoulder strike within CastRange
    /// (leashed to LeashRange on completion), dealing magical damage and a brief stun.
    /// </summary>
    public sealed class LiShuwenW : Ability
    {
        public const string Name = "li_shuwen_w";

        public int CombatLevel { get; set; } = 1;
        public float CastRange { get; private set; }
        public float LeashRange { get; private set; }
        public float DamageMultiplier { get; private set; }
        public float StunDuration { get; private set; }
        public float KnockbackDistance { get; private set; }
        public float KnockbackDuration { get; private set; }

        public static LiShuwenW FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new LiShuwenW
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 1f),
                CastTime = Kv1.Float(values, "custom_cast_time"),
                Cooldown = Kv1.Float(values, "custom_cooldown"),
                CastRange = Kv1.Float(values, "cast_range"),
                LeashRange = Kv1.Float(values, "leash_range"),
                DamageMultiplier = Kv1.Float(values, "damage_multiplier"),
                StunDuration = Kv1.Float(values, "stun_duration"),
                KnockbackDistance = Kv1.Float(values, "knockback_distance"),
                KnockbackDuration = Kv1.Float(values, "knockback_duration"),
            };
        }

        public override bool RequiresUnitTarget => true;
        public override float UnitCastRange => CastRange;
        public override float RangeHint => CastRange;
        public override bool AimOnHudClick => true;
        public override DamageKind DamageKind => DamageKind.Magical;
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
            sim.CanHitEnemy(caster, target.Unit, isDirect: true)
            && sim.IsVisibleToTeam(target.Unit, caster.Team);

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var target = caster.CastTarget.Unit;
            if (target == null) return;
            var dir = Simulation.SafeDirection(caster.Position, sim.SeenPosition(caster, target), caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var victim = target.Unit;
            if (victim == null || !sim.CanHitEnemy(caster, victim, isDirect: true)) return;
            var seen = sim.SeenPosition(caster, victim);
            if (Vector2.Distance(caster.Position, seen) > LeashRange) return;
            var strikeDir = Simulation.SafeDirection(caster.Position, seen, caster.Facing, out _);
            Simulation.Face(caster, strikeDir, instant: true);
            var defense = sim.ResolveDefense(victim, EffectiveCombatLevel(caster), strikeDir, caster.Position, canParry: false, out _, seen,
                blockedDamage: sim.EstimateHitDamage(caster, victim, caster.Agility * DamageMultiplier, magical: true));
            if (defense == DefenseResult.Blocked || defense == DefenseResult.Parried) return;
            sim.ApplyMagicalDamage(caster, victim, caster.Agility * DamageMultiplier);
            if (victim.IsAlive)
            {
                if (StunDuration > 0f)
                    sim.ApplyModifier<StunModifier>(victim, caster, StunDuration);
                if (KnockbackDistance > 0f && KnockbackDuration > 0f)
                    sim.ApplyKnockback(victim, caster, strikeDir, KnockbackDistance, KnockbackDuration);
            }
        }
    }

    /// <summary>
    /// Li Shuwen E (li_shuwen_e): 0.2s castpoint into a stop-on-hit dash that deals magical damage
    /// and knocks the struck enemy back; slamming them into impassable terrain stuns and deals bonus damage.
    /// </summary>
    public sealed class LiShuwenE : Ability
    {
        public const string Name = "li_shuwen_e";

        public int CombatLevel { get; set; } = 1;
        public float DashDistance { get; private set; }
        public float DashSpeed { get; private set; }
        public float HitRadius { get; private set; }
        public float ForwardRadius { get; private set; }
        public float CollisionRadius { get; private set; }
        public float DamageMultiplier { get; private set; }
        public float KnockbackDistance { get; private set; }
        public float KnockbackDuration { get; private set; }
        public float WallStunDuration { get; private set; }
        public float WallDamageMultiplier { get; private set; }
        public int HitSeq { get; private set; }
        public int HitTargetId { get; private set; } = -1;
        public int WallHitSeq { get; private set; }
        public int WallHitTargetId { get; private set; } = -1;

        public static LiShuwenE Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.LiShuwen && unit.Abilities.Count > 2 && unit.Abilities[2] is LiShuwenE e)
                return e;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is LiShuwenE found) return found;
            return null;
        }

        public static LiShuwenE FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new LiShuwenE
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 1f),
                CastTime = Kv1.Float(values, "custom_cast_time"),
                Cooldown = Kv1.Float(values, "custom_cooldown"),
                DashDistance = Kv1.Float(values, "dash_distance"),
                DashSpeed = Kv1.Float(values, "dash_speed"),
                HitRadius = Kv1.Float(values, "hit_radius"),
                ForwardRadius = Kv1.Float(values, "hit_forward_radius", 80f),
                CollisionRadius = Kv1.Float(values, "collision_radius"),
                DamageMultiplier = Kv1.Float(values, "damage_multiplier"),
                KnockbackDistance = Kv1.Float(values, "knockback_distance"),
                KnockbackDuration = Kv1.Float(values, "knockback_duration"),
                WallStunDuration = Kv1.Float(values, "wall_stun_duration"),
                WallDamageMultiplier = Kv1.Float(values, "wall_damage_multiplier"),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => DashDistance;
        public override bool AimOnHudClick => true;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            var dp = new DashParams
            {
                Duration = DashSpeed > 0f ? DashDistance / DashSpeed + 0.1f : 0.35f,
                HitRadius = HitRadius,
                ForwardRadius = ForwardRadius,
                CollisionRadius = CollisionRadius,
                Level = EffectiveCombatLevel(caster),
                StopOnHit = true,
                TerrainMode = DashTerrainMode.Stop,
            };
            caster.Knockback = null;
            sim.StartDash(caster, this, caster.Position + dir * DashDistance, DashSpeed, dp);
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, caster.Agility * DamageMultiplier, magical: true);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            float dealt = sim.ApplyMagicalDamage(caster, target, caster.Agility * DamageMultiplier);
            if (sim.IsAuthority ? dealt <= 0f : LiShuwenF.Of(target)?.Stage == LiShuwenFStage.Stance)
                return;
            HitTargetId = target.Id;
            HitSeq++;
            sim.ApplyKnockback(target, caster, Simulation.SafeForward(caster), KnockbackDistance, KnockbackDuration, height: 0f, isDirect: true, source: this);
        }

        protected internal override void OnKnockbackWallHit(Simulation sim, Unit caster, Unit target)
        {
            if (!target.IsAlive) return;
            WallHitTargetId = target.Id;
            WallHitSeq++;
            sim.ApplyModifier<StunModifier>(target, caster, WallStunDuration, isDirect: false);
            sim.ApplyMagicalDamage(caster, target, caster.Agility * WallDamageMultiplier, isDirect: false);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetSnapshotState();

        internal override void ResetSnapshotState()
        {
            HitSeq = 0;
            HitTargetId = -1;
            WallHitSeq = 0;
            WallHitTargetId = -1;
        }

        internal override bool HasSnapshotState => HitSeq != 0 || HitTargetId >= 0 || WallHitSeq != 0 || WallHitTargetId >= 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(HitSeq);
            w.Write(HitTargetId);
            w.Write(WallHitSeq);
            w.Write(WallHitTargetId);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            HitSeq = r.ReadInt32();
            HitTargetId = r.ReadInt32();
            WallHitSeq = r.ReadInt32();
            WallHitTargetId = r.ReadInt32();
            if (HitSeq < 0 || HitTargetId < -1 || (HitTargetId >= 0 && sim.GetUnit(HitTargetId) == null)
                || WallHitSeq < 0 || WallHitTargetId < -1 || (WallHitTargetId >= 0 && sim.GetUnit(WallHitTargetId) == null))
                throw new InvalidDataException("Bad LiShuwenE state.");
        }
    }

    /// <summary>
    /// Li Shuwen R (li_shuwen_r): 0.5s unit-targeted cast that teleports past the target along Shuwen's
    /// cast direction for 3 rapid strikes (each with knockback and stun), then teleports to the opposite side for 3 more strikes.
    /// </summary>
    public sealed class LiShuwenR : Ability
    {
        public const string Name = "li_shuwen_r";
        public const int AnimCount = 5;
        // Fixed 6-hit kata: attack_1 -> zp2 -> cc | [teleport] | attack_1 -> zp -> attack_2 (finisher).
        static readonly int[] StrikeAnimOrder = { 0, 4, 2, 0, 3, 1 };

        public int CombatLevel { get; set; } = 2;
        public float CastRange { get; private set; }
        public float LeashRange { get; private set; }
        public float TeleportOffset { get; private set; }
        public int StrikesPerPhase { get; private set; } = 3;
        public float StrikeWindup { get; private set; }
        public float StrikeInterval { get; private set; }
        public float StrikeDamageMultiplier { get; private set; }
        public float StrikeKnockbackDistance { get; private set; }
        public float StrikeKnockbackDuration { get; private set; }
        public float StrikeStunDuration { get; private set; }

        public bool Active { get; private set; }
        public int TargetId { get; private set; } = -1;
        public int StrikeIndex { get; private set; }
        public bool WaitingHit { get; private set; }
        public float Timer { get; private set; }
        public Vector2 SavedTargetFacing { get; private set; }
        public int StrikeSeq { get; private set; }
        public int HitSeq { get; private set; }
        public int CurrentAnimIndex { get; private set; } = -1;

        public static LiShuwenR FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new LiShuwenR
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 2f),
                CastTime = Kv1.Float(values, "custom_cast_time"),
                Cooldown = Kv1.Float(values, "custom_cooldown"),
                CastRange = Kv1.Float(values, "cast_range"),
                LeashRange = Kv1.Float(values, "leash_range"),
                TeleportOffset = Kv1.Float(values, "teleport_offset"),
                StrikesPerPhase = Math.Max(1, (int)Kv1.Float(values, "strikes_per_phase", 3f)),
                StrikeWindup = Kv1.Float(values, "strike_windup"),
                StrikeInterval = Kv1.Float(values, "strike_interval"),
                StrikeDamageMultiplier = Kv1.Float(values, "strike_damage_multiplier"),
                StrikeKnockbackDistance = Kv1.Float(values, "strike_knockback_distance"),
                StrikeKnockbackDuration = Kv1.Float(values, "strike_knockback_duration"),
                StrikeStunDuration = Kv1.Float(values, "strike_stun_duration"),
            };
        }

        public static LiShuwenR Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.LiShuwen && unit.Abilities.Count > 3 && unit.Abilities[3] is LiShuwenR r)
                return r;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is LiShuwenR found) return found;
            return null;
        }

        public override bool RequiresUnitTarget => true;
        public override float UnitCastRange => CastRange;
        public override float RangeHint => CastRange;
        public override bool AimOnHudClick => true;
        public override DamageKind DamageKind => DamageKind.Magical;
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);

        protected internal override bool CanCast(Simulation sim, Unit caster) => !Active;

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
            caster.Casting == this
            || (sim.CanHitEnemy(caster, target.Unit, isDirect: true)
                && sim.IsVisibleToTeam(target.Unit, caster.Team));

        internal override bool BlocksActions(Unit caster) => Active;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var target = caster.CastTarget.Unit;
            if (target == null) return;
            var dir = Simulation.SafeDirection(caster.Position, sim.SeenPosition(caster, target), caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var victim = target.Unit;
            if (victim == null || !sim.CanHitEnemy(caster, victim, isDirect: true)) return;
            if (Vector2.Distance(caster.Position, sim.SeenPosition(caster, victim)) > LeashRange) return;

            TargetId = victim.Id;
            // Negated cast direction so Phase 1 teleports past the target (+castDir) and strikes back along -castDir.
            SavedTargetFacing = -Simulation.SafeForward(caster);

            Active = true;
            StrikeIndex = 0;
            TeleportRelativeToTarget(sim, caster, victim, behind: true);
            BeginStrike();
        }

        internal override bool StepPostTurn(Simulation sim, Unit caster, float dt)
        {
            if (!Active) return false;
            var victim = sim.GetUnit(TargetId);
            if (!caster.IsAlive || caster.IsStunned || victim == null || !victim.IsAlive || !victim.IsTargetable || victim.IsHiddenByItem)
            {
                StopSequence();
                return false;
            }

            var faceDir = Simulation.SafeDirection(caster.Position, victim.Position, caster.Facing, out _);
            Simulation.Face(caster, faceDir, instant: true);

            // Lunge forward INTO the punch during the 0.10s windup, then plant feet solid on impact (zero ice-skating).
            if (WaitingHit && StrikeWindup > 1e-4f)
            {
                var axis = SavedTargetFacing.LengthSquared() > 1e-6f ? SavedTargetFacing : -Simulation.SafeForward(caster);
                var strikeAxis = StrikeIndex < StrikesPerPhase ? axis : -axis;
                float ahead = Vector2.Dot(victim.Position - caster.Position, strikeAxis);
                const float contactSep = 105f;
                float budget = ahead - contactSep;
                float speed = StrikeKnockbackDistance / StrikeWindup;
                if (speed > 0f && budget > 1e-3f)
                {
                    float step = Math.Min(budget, speed * dt);
                    var desired = caster.Position + strikeAxis * step;
                    if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceSegment(caster.Position, desired, out var safe))
                        desired = safe;
                    caster.Position = sim.FindClearSpace(caster, desired);
                }
            }

            Timer -= dt;
            if (Timer > 1e-4f) return true;

            if (WaitingHit)
            {
                var seen = sim.SeenPosition(caster, victim);
                var strikeDir = Simulation.SafeDirection(caster.Position, seen, caster.Facing, out _);
                Simulation.Face(caster, strikeDir, instant: true);
                var def = sim.ResolveDefense(victim, EffectiveCombatLevel(caster), strikeDir, caster.Position, canParry: false, out _, seen,
                    blockedDamage: sim.EstimateHitDamage(caster, victim, caster.Agility * StrikeDamageMultiplier, magical: true));
                if (def != DefenseResult.Blocked && def != DefenseResult.Parried)
                {
                    float dealt = sim.ApplyMagicalDamage(caster, victim, caster.Agility * StrikeDamageMultiplier);
                    bool countered = sim.IsAuthority ? dealt <= 0f : LiShuwenF.Of(victim)?.Stage == LiShuwenFStage.Stance;
                    if (!countered)
                    {
                        HitSeq++;
                        if (victim.IsAlive)
                        {
                            if (StrikeStunDuration > 0f)
                                sim.ApplyModifier<StunModifier>(victim, caster, StrikeStunDuration);
                            if (StrikeKnockbackDistance > 0f && StrikeKnockbackDuration > 0f)
                                sim.ApplyKnockback(victim, caster, strikeDir, StrikeKnockbackDistance, StrikeKnockbackDuration);
                        }
                    }
                }

                if (!victim.IsAlive || StrikeIndex + 1 >= StrikesPerPhase * 2)
                {
                    StopSequence();
                    return true;
                }
                WaitingHit = false;
                Timer = StrikeInterval;
                return true;
            }

            StrikeIndex++;
            if (StrikeIndex == StrikesPerPhase)
                TeleportRelativeToTarget(sim, caster, victim, behind: false);
            BeginStrike();
            return true;
        }

        void TeleportRelativeToTarget(Simulation sim, Unit caster, Unit victim, bool behind)
        {
            var axis = SavedTargetFacing.LengthSquared() > 1e-6f ? SavedTargetFacing : -Simulation.SafeForward(caster);
            var desired = victim.Position + (behind ? -axis : axis) * TeleportOffset;
            caster.Position = sim.FindClearSpace(caster, desired);
            caster.LastTeleportTick = sim.Tick;
            caster.MoveTarget = null;
            caster.Knockback = null;
            caster.ClearBufferedOrders();
            var faceDir = Simulation.SafeDirection(caster.Position, victim.Position, behind ? axis : -axis, out _);
            Simulation.Face(caster, faceDir, instant: true);
        }

        void BeginStrike()
        {
            CurrentAnimIndex = StrikeAnimOrder[StrikeIndex % StrikeAnimOrder.Length];
            StrikeSeq++;
            WaitingHit = true;
            Timer = StrikeWindup;
        }

        void StopSequence()
        {
            Active = false;
            TargetId = -1;
            StrikeIndex = 0;
            WaitingHit = false;
            Timer = 0f;
            SavedTargetFacing = default;
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) => StopSequence();
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => StopSequence();
        internal override void CancelActive(Simulation sim, Unit caster) => StopSequence();

        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetSnapshotState();

        internal override void ResetSnapshotState()
        {
            StopSequence();
            StrikeSeq = 0;
            HitSeq = 0;
            CurrentAnimIndex = -1;
        }

        internal override bool HasSnapshotState => Active || StrikeSeq != 0 || HitSeq != 0 || CurrentAnimIndex >= 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(Active);
            w.Write(TargetId);
            w.Write((byte)StrikeIndex);
            w.Write(WaitingHit);
            w.Write(Timer);
            w.Write(SavedTargetFacing.X);
            w.Write(SavedTargetFacing.Y);
            w.Write(StrikeSeq);
            w.Write(HitSeq);
            w.Write((sbyte)CurrentAnimIndex);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            Active = r.ReadBoolean();
            TargetId = r.ReadInt32();
            StrikeIndex = r.ReadByte();
            WaitingHit = r.ReadBoolean();
            Timer = r.ReadSingle();
            float fx = r.ReadSingle();
            float fy = r.ReadSingle();
            StrikeSeq = r.ReadInt32();
            HitSeq = r.ReadInt32();
            CurrentAnimIndex = r.ReadSByte();

            if (!(Timer >= 0f && Timer <= 10f)
                || !float.IsFinite(fx) || !float.IsFinite(fy)
                || StrikeIndex > 32
                || CurrentAnimIndex < -1 || CurrentAnimIndex >= AnimCount
                || StrikeSeq < 0
                || HitSeq < 0
                || TargetId < -1 || (TargetId >= 0 && sim.GetUnit(TargetId) == null)
                || (Active && TargetId < 0))
                throw new InvalidDataException("Bad LiShuwenR state.");

            var f = new Vector2(fx, fy);
            SavedTargetFacing = f.LengthSquared() > 1e-6f ? Vector2.Normalize(f) : default;
        }
    }
}
