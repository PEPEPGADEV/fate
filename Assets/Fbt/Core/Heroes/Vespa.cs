using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Vespa D passive (vespa_d_passive): Vespa's skills apply Tremor stacks on hit (up to MaxTremorStacks,
    /// refreshing duration). Specific skills trigger Tremor Burst, consuming stacks to stun for
    /// StunPerStack * min(stacks, MaxTremorStacks).
    /// </summary>
    public sealed class VespaD : Ability
    {
        public const string Name = "vespa_d_passive";

        public float TremorDuration { get; private set; }
        public int MaxTremorStacks { get; private set; }
        public float StunPerStack { get; private set; }
        public long LastBurstTick { get; private set; } = -1;
        public int LastBurstTargetId { get; private set; } = -1;

        public override bool IsPassive => true;

        public static VespaD Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.Vespa && unit.Abilities.Count > 5 && unit.Abilities[5] is VespaD d)
                return d;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is VespaD found) return found;
            return null;
        }

        public static VespaD FromData()
        {
            var values = Kv1.Block(HeroData.Ability(Name), "AbilityValues");
            return new VespaD
            {
                TremorDuration = Kv1.Float(values, "tremor_duration", 9f),
                MaxTremorStacks = Math.Max(1, (int)Kv1.Float(values, "max_tremor_stacks", 10f)),
                StunPerStack = Kv1.Float(values, "stun_per_stack", 0.2f),
            };
        }

        internal static void ApplyTremor(Simulation sim, Unit caster, Unit target, int stacks)
        {
            if (!sim.IsAuthority || stacks <= 0 || caster == null || caster.ArePassivesDisabled) return;
            if (!sim.CanHitEnemy(caster, target, isDirect: true)) return;

            var passive = Of(caster);
            float duration = passive != null ? passive.TremorDuration : 9f;
            int maxStacks = passive != null ? passive.MaxTremorStacks : 10;
            float stunPerStack = passive != null ? passive.StunPerStack : 0.2f;

            var existing = TremorModifier.Of(target);
            if (existing != null)
            {
                existing.Caster = caster;
                existing.Stacks = Math.Min(maxStacks, existing.Stacks + stacks);
                existing.MaxStacks = maxStacks;
                existing.StunPerStack = stunPerStack;
                existing.TotalDuration = duration;
                existing.Remaining = Math.Max(existing.Remaining, duration);
                return;
            }

            target.modifiers.Add(new TremorModifier
            {
                Parent = target,
                Caster = caster,
                Remaining = duration,
                Stacks = Math.Min(maxStacks, stacks),
                MaxStacks = maxStacks,
                TotalDuration = duration,
                StunPerStack = stunPerStack,
            });
        }

        internal static float TriggerTremorBurst(Simulation sim, Unit caster, Unit target)
        {
            if (!sim.IsAuthority || !sim.CanHitEnemy(caster, target, isDirect: false)) return 0f;
            var tremor = TremorModifier.Of(target);
            if (tremor == null || tremor.Stacks <= 0) return 0f;

            int stacks = Math.Min(tremor.Stacks, tremor.MaxStacks);
            float stun = stacks * tremor.StunPerStack;
            target.modifiers.Remove(tremor);
            if (stun > 0f)
                sim.ApplyModifier<StunModifier>(target, caster, stun, isDirect: true);

            if (Of(caster) is VespaD passive)
            {
                passive.LastBurstTick = sim.Tick;
                passive.LastBurstTargetId = target.Id;
            }
            return stun;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }

        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetSnapshotState();

        internal override bool HasSnapshotState => LastBurstTick >= 0 || LastBurstTargetId >= 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(LastBurstTick);
            w.Write(LastBurstTargetId);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            LastBurstTick = r.ReadInt64();
            LastBurstTargetId = r.ReadInt32();
            if (LastBurstTick < -1 || LastBurstTick > sim.Tick
                || LastBurstTargetId < -1
                || (LastBurstTargetId >= 0 && sim.GetUnit(LastBurstTargetId) == null))
                throw new InvalidDataException("Bad VespaD state.");
        }

        internal override void ResetSnapshotState()
        {
            LastBurstTick = -1;
            LastBurstTargetId = -1;
        }
    }

    /// <summary>
    /// Vespa Q (vespa_q — Chaincleave): 0.1s cast, 6s cooldown, LVL 1 piercing dash up to 800 units
    /// (stops at walls), dealing magical damage and applying Tremor; opens a 3s Double Chaincleave recast.
    /// </summary>
    public sealed class VespaQ : Ability
    {
        public const string Name = "vespa_q";

        public int CombatLevel { get; set; } = 1;
        public float DashDistance { get; private set; }
        public float DashSpeed { get; private set; }
        public float HitRadius { get; private set; }
        public float CollisionRadius { get; private set; }
        public float DamageMultiplier { get; private set; }
        public float RecastWindow { get; private set; }
        public int TremorStacks { get; private set; }
        public VespaQRecast Recast { get; internal set; }

        public float RecastRemaining { get; private set; }
        public Vector2 SavedDirection { get; private set; }
        public bool RecastOpen => RecastRemaining > 1e-4f;

        public static VespaQ FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new VespaQ
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 1f),
                CastTime = Kv1.Float(values, "custom_cast_time"),
                Cooldown = Kv1.Float(values, "custom_cooldown"),
                DashDistance = Kv1.Float(values, "dash_distance"),
                DashSpeed = Kv1.Float(values, "dash_speed"),
                HitRadius = Kv1.Float(values, "hit_radius"),
                CollisionRadius = Kv1.Float(values, "collision_radius"),
                DamageMultiplier = Kv1.Float(values, "damage_multiplier"),
                RecastWindow = Kv1.Float(values, "recast_window"),
                TremorStacks = (int)Kv1.Float(values, "tremor_stacks", 1f),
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
            SavedDirection = dir;
            RecastRemaining = RecastWindow;
            VespaE.ResetCooldown(caster);
            LaunchCleaveDash(sim, caster, this, dir, DashDistance, DashSpeed, HitRadius, CollisionRadius, EffectiveCombatLevel(caster));
        }

        internal static void LaunchCleaveDash(Simulation sim, Unit caster, Ability source, Vector2 dir,
            float distance, float speed, float hitRadius, float collisionRadius, int level)
        {
            var dp = new DashParams
            {
                Duration = speed > 0f ? distance / speed + 0.1f : 0.35f,
                HitRadius = hitRadius,
                ForwardRadius = -1f,
                CollisionRadius = collisionRadius,
                Level = level,
                StopOnHit = false,
                TerrainMode = DashTerrainMode.Stop,
            };
            caster.Knockback = null;
            sim.StartDash(caster, source, caster.Position + dir * distance, speed, dp);
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            sim.ApplyMagicalDamage(caster, target, caster.Agility * DamageMultiplier);
            VespaD.ApplyTremor(sim, caster, target, TremorStacks);
        }

        internal void ConsumeRecast()
        {
            RecastRemaining = 0f;
            SavedDirection = default;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (RecastRemaining > 0f)
            {
                RecastRemaining -= dt;
                if (RecastRemaining <= 1e-4f) ConsumeRecast();
            }
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ConsumeRecast();
        internal override void OnRoundReset(Simulation sim, Unit caster) => ConsumeRecast();

        internal override bool HasSnapshotState => RecastRemaining > 0f || SavedDirection != default;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(RecastRemaining);
            w.Write(SavedDirection.X);
            w.Write(SavedDirection.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            RecastRemaining = r.ReadSingle();
            float dx = r.ReadSingle();
            float dy = r.ReadSingle();
            if (!(RecastRemaining >= 0f && RecastRemaining <= 60f) || !float.IsFinite(dx) || !float.IsFinite(dy))
                throw new InvalidDataException("Bad VespaQ state.");
            var v = new Vector2(dx, dy);
            SavedDirection = v.LengthSquared() > 1e-6f ? Vector2.Normalize(v) : default;
        }

        internal override void ResetSnapshotState() => ConsumeRecast();
    }

    /// <summary>
    /// Vespa Q recast (vespa_q_recast — Double Chaincleave): instant dash in the exact opposite
    /// direction of Chaincleave, dealing magical damage and applying Tremor along the line.
    /// </summary>
    public sealed class VespaQRecast : Ability
    {
        public const string Name = "vespa_q_recast";

        public int CombatLevel { get; set; } = 1;
        public float DashDistance { get; private set; }
        public float DashSpeed { get; private set; }
        public float HitRadius { get; private set; }
        public float CollisionRadius { get; private set; }
        public float DamageMultiplier { get; private set; }
        public int TremorStacks { get; private set; }
        public VespaQ Primary { get; internal set; }

        public static VespaQRecast FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new VespaQRecast
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 1f),
                CastTime = Kv1.Float(values, "custom_cast_time"),
                Cooldown = Kv1.Float(values, "custom_cooldown"),
                DashDistance = Kv1.Float(values, "dash_distance"),
                DashSpeed = Kv1.Float(values, "dash_speed"),
                HitRadius = Kv1.Float(values, "hit_radius"),
                CollisionRadius = Kv1.Float(values, "collision_radius"),
                DamageMultiplier = Kv1.Float(values, "damage_multiplier"),
                TremorStacks = (int)Kv1.Float(values, "tremor_stacks", 1f),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => DashDistance;

        protected internal override bool CanCast(Simulation sim, Unit caster) => Primary != null && Primary.RecastOpen;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Primary != null) return Primary.ActiveWindowFraction(sim, caster, out remainingSeconds);
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = Primary != null && Primary.SavedDirection.LengthSquared() > 1e-6f
                ? -Primary.SavedDirection
                : -Simulation.SafeForward(caster);
            Primary?.ConsumeRecast();
            VespaE.ResetCooldown(caster);
            Simulation.Face(caster, dir, instant: true);
            VespaQ.LaunchCleaveDash(sim, caster, this, dir, DashDistance, DashSpeed, HitRadius, CollisionRadius, EffectiveCombatLevel(caster));
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            sim.ApplyMagicalDamage(caster, target, caster.Agility * DamageMultiplier);
            VespaD.ApplyTremor(sim, caster, target, TremorStacks);
        }
    }

    /// <summary>
    /// Vespa W (vespa_w — High Speed Movement): 0 castpoint, 0.5s cooldown, 4 charges (4s restore each).
    /// Dashes up to 375 units over 0.3s with a LVL 1 shield, then after 0.1s thrusts the closest enemy within 450
    /// for magical damage + Tremor (no root, no lock, no sequence 3).
    /// </summary>
    public sealed class VespaW : Ability
    {
        public const string Name = "vespa_w";

        public int CombatLevel { get; set; } = 1;
        public int MaxCharges { get; private set; } = 4;
        public float ChargeRestoreTime { get; private set; } = 4f;
        public float DashDistance { get; private set; } = 375f;
        public float DashDuration { get; private set; } = 0.3f;
        public int DefenseLevel { get; private set; } = 1;
        public float DefenseAngle { get; private set; } = 360f;
        public float StrikeSearchRadius { get; private set; } = 450f;
        public float StrikeDelay { get; private set; } = 0.1f;
        public float DamageMultiplier { get; private set; } = 2f;
        public int TremorStacks { get; private set; } = 1;

        public int Charges { get; private set; } = 4;
        public float ChargeRestoreRemaining { get; private set; }
        public int PendingStrikeTargetId { get; private set; } = -1;
        public float PendingStrikeRemaining { get; private set; }
        public long LastPokeStartTick { get; private set; } = -1;
        public long LastPokeHitTick { get; private set; } = -1;
        public int LastPokeHitTargetId { get; private set; } = -1;

        public static VespaW Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.Vespa && unit.Abilities.Count > 2 && unit.Abilities[2] is VespaW w)
                return w;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is VespaW found) return found;
            return null;
        }

        public static VespaW FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            int maxCharges = Math.Max(1, (int)Kv1.Float(values, "max_charges", 4f));
            return new VespaW
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 1f),
                CastTime = Kv1.Float(values, "custom_cast_time"),
                Cooldown = Kv1.Float(values, "custom_cooldown"),
                MaxCharges = maxCharges,
                Charges = maxCharges,
                ChargeRestoreTime = Kv1.Float(values, "charge_restore_time", 4f),
                DashDistance = Kv1.Float(values, "dash_distance", 375f),
                DashDuration = Kv1.Float(values, "dash_duration", 0.3f),
                DefenseLevel = Math.Max(1, (int)Kv1.Float(values, "defense_level", 1f)),
                DefenseAngle = Kv1.Float(values, "defense_angle", 360f),
                StrikeSearchRadius = Kv1.Float(values, "strike_search_radius", 450f),
                StrikeDelay = Kv1.Float(values, "strike_delay", 0.1f),
                DamageMultiplier = Kv1.Float(values, "damage_multiplier", 2f),
                TremorStacks = (int)Kv1.Float(values, "tremor_stacks", 1f),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => DashDistance;
        public override bool AimOnHudClick => true;
        public override (int current, int max) SlotCounter(Unit caster) => (Charges, MaxCharges);
        public override (float remaining, float total) ChargeCooldown => Charges < MaxCharges ? (ChargeRestoreRemaining, ChargeRestoreTime) : (0f, 0f);

        protected internal override bool CanCast(Simulation sim, Unit caster) => Charges > 0;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (sim.Wtf)
            {
                Charges = MaxCharges;
                ChargeRestoreRemaining = 0f;
            }
            else
            {
                if (Charges >= MaxCharges) ChargeRestoreRemaining = ChargeRestoreTime;
                Charges = Math.Max(0, Charges - 1);
            }

            VespaE.ResetCooldown(caster);

            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out double dist);
            Simulation.Face(caster, dir, instant: true);

            float travelDist = Math.Clamp((float)dist, 1f, DashDistance);
            float speed = travelDist / Math.Max(0.01f, DashDuration);
            int shieldLevel = Simulation.BoostCombatLevel(caster, DefenseLevel);
            sim.ApplyDefense(caster, caster, shieldLevel, DashDuration, DefenseAngle, ParryKind.None, source: this);

            var dp = new DashParams
            {
                Duration = DashDuration,
                HitRadius = 0f,
                ForwardRadius = -1f,
                CollisionRadius = 0f,
                Level = 0,
                NoUnitHits = true,
                TerrainMode = DashTerrainMode.Stop,
            };
            caster.Knockback = null;
            sim.StartDash(caster, this, caster.Position + dir * travelDist, speed, dp);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            sim.RemoveDefense(caster, this);
            if ((reason != DashEnd.Completed && reason != DashEnd.Duration) || !caster.IsAlive || caster.IsStunned)
                return;

            // If a rapid recast finished another W dash before the previous 0.1s strike landed (e.g. wall stop in WTF),
            // deliver the pending strike immediately so unstunned W never drops damage.
            if (PendingStrikeTargetId >= 0)
                ResolvePendingStrike(sim, caster);

            Unit closest = null;
            float bestDistSq = StrikeSearchRadius * StrikeSearchRadius;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                float d2 = Vector2.DistanceSquared(caster.Position, sim.SeenPosition(caster, u));
                if (d2 <= bestDistSq)
                {
                    bestDistSq = d2;
                    closest = u;
                }
            }
            if (closest == null) return;

            var dir = Simulation.SafeDirection(caster.Position, sim.SeenPosition(caster, closest), caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            PendingStrikeTargetId = closest.Id;
            PendingStrikeRemaining = StrikeDelay;
            LastPokeStartTick = sim.Tick;
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt)
        {
            PendingStrikeTargetId = -1;
            PendingStrikeRemaining = 0f;
            StepCharges(sim, Simulation.TickDt * caster.TimeScaleFor(TimeChannel.Cooldown));
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            StepCharges(sim, cdDt);
            if (PendingStrikeTargetId < 0) return;

            if (!caster.IsAlive || caster.IsStunned)
            {
                PendingStrikeTargetId = -1;
                PendingStrikeRemaining = 0f;
                return;
            }

            PendingStrikeRemaining -= dt;
            if (PendingStrikeRemaining > 1e-4f) return;

            ResolvePendingStrike(sim, caster);
        }

        void ResolvePendingStrike(Simulation sim, Unit caster)
        {
            int victimId = PendingStrikeTargetId;
            PendingStrikeTargetId = -1;
            PendingStrikeRemaining = 0f;
            if (victimId < 0 || !caster.IsAlive || caster.IsStunned) return;

            var victim = sim.GetUnit(victimId);
            if (!sim.CanHitEnemy(caster, victim, isDirect: false)) return;

            var victimPos = sim.SeenPosition(caster, victim);
            float maxRange = StrikeSearchRadius + Simulation.HullRadius;
            if (Vector2.DistanceSquared(caster.Position, victimPos) > maxRange * maxRange) return;

            var strikeDir = Simulation.SafeDirection(caster.Position, victimPos, caster.Facing, out _);
            var def = sim.ResolveDefense(victim, EffectiveCombatLevel(caster), strikeDir, victimPos, canParry: false, out _, victimPos);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried) return;

            sim.ApplyMagicalDamage(caster, victim, caster.Agility * DamageMultiplier);
            VespaD.ApplyTremor(sim, caster, victim, TremorStacks);
            LastPokeHitTick = sim.Tick;
            LastPokeHitTargetId = victim.Id;
        }

        internal void RefillCharges()
        {
            Charges = MaxCharges;
            ChargeRestoreRemaining = 0f;
        }

        void StepCharges(Simulation sim, float cdDt)
        {
            if (sim.Wtf)
            {
                Charges = MaxCharges;
                ChargeRestoreRemaining = 0f;
                return;
            }
            if (Charges >= MaxCharges) return;
            ChargeRestoreRemaining -= cdDt;
            while (Charges < MaxCharges && ChargeRestoreRemaining <= 1e-4f)
            {
                Charges++;
                if (Charges < MaxCharges) ChargeRestoreRemaining += ChargeRestoreTime;
                else ChargeRestoreRemaining = 0f;
            }
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            PendingStrikeTargetId = -1;
            PendingStrikeRemaining = 0f;
            sim.RemoveDefense(caster, this);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            PendingStrikeTargetId = -1;
            PendingStrikeRemaining = 0f;
            sim.RemoveDefense(caster, this);
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            PendingStrikeTargetId = -1;
            PendingStrikeRemaining = 0f;
            sim.RemoveDefense(caster, this);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            CancelActive(sim, caster);
            ResetSnapshotState();
        }

        internal override bool HasSnapshotState =>
            Charges != MaxCharges || ChargeRestoreRemaining > 0f || PendingStrikeTargetId >= 0
            || LastPokeStartTick >= 0 || LastPokeHitTick >= 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(Charges);
            w.Write(ChargeRestoreRemaining);
            w.Write(PendingStrikeTargetId);
            w.Write(PendingStrikeRemaining);
            w.Write(LastPokeStartTick);
            w.Write(LastPokeHitTick);
            w.Write(LastPokeHitTargetId);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            Charges = r.ReadInt32();
            ChargeRestoreRemaining = r.ReadSingle();
            PendingStrikeTargetId = r.ReadInt32();
            PendingStrikeRemaining = r.ReadSingle();
            LastPokeStartTick = r.ReadInt64();
            LastPokeHitTick = r.ReadInt64();
            LastPokeHitTargetId = r.ReadInt32();
            if (Charges < 0 || Charges > MaxCharges
                || !(ChargeRestoreRemaining >= 0f && ChargeRestoreRemaining <= 60f)
                || PendingStrikeTargetId < -1 || (PendingStrikeTargetId >= 0 && sim.GetUnit(PendingStrikeTargetId) == null)
                || !(PendingStrikeRemaining >= 0f && PendingStrikeRemaining <= 10f)
                || LastPokeStartTick < -1 || LastPokeStartTick > sim.Tick
                || LastPokeHitTick < -1 || LastPokeHitTick > sim.Tick
                || LastPokeHitTargetId < -1 || (LastPokeHitTargetId >= 0 && sim.GetUnit(LastPokeHitTargetId) == null))
                throw new InvalidDataException("Bad VespaW state.");
        }

        internal override void ResetSnapshotState()
        {
            Charges = MaxCharges;
            ChargeRestoreRemaining = 0f;
            PendingStrikeTargetId = -1;
            PendingStrikeRemaining = 0f;
            LastPokeStartTick = -1;
            LastPokeHitTick = -1;
            LastPokeHitTargetId = -1;
        }
    }
}
