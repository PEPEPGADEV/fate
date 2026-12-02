using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Vespa T (vespa_guard — Cautious Movement, unlocked by the <see cref="VespaTalents.CautiousMovement"/> talent):
    /// 0 castpoint, 20s cooldown. Enters a defensive stance for up to 3s with a frontal 180-degree LVL 2 shield
    /// (+1 LVL while Shin is active with Hwando) that reflects projectiles and blocks attacks. Damage blocked/reflected feeds
    /// Shin charge (without draining Shin when active). Recasting T cancels the stance and leaps backward 600 units;
    /// getting pierced, stunned, or letting the stance expire ends it without a backstep.
    /// </summary>
    public sealed class VespaGuard : Ability
    {
        public const string Name = "vespa_guard";

        public int DefenseLevel { get; private set; } = 2;
        public float DefenseAngle { get; private set; } = 180f;
        public float StanceDuration { get; private set; } = 3f;
        public float BackstepDistance { get; private set; } = 600f;
        public float BackstepSpeed { get; private set; } = 2400f;
        public float BackstepJumpHeight { get; private set; } = 140f;
        public VespaGuardRecast Recast { get; internal set; }

        public bool StanceActive { get; private set; }
        public float StanceRemaining { get; private set; }
        public long LastBlockTick { get; private set; } = -1;

        public static VespaGuard Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.Vespa && unit.Abilities.Count > 10 && unit.Abilities[10] is VespaGuard g)
                return g;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is VespaGuard found) return found;
            return null;
        }

        public static VespaGuard FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new VespaGuard
            {
                CastTime = Kv1.Float(values, "custom_cast_time", 0f),
                Cooldown = Kv1.Float(values, "custom_cooldown", 20f),
                StanceDuration = Kv1.Float(values, "stance_duration", 3f),
                DefenseLevel = Math.Max(1, (int)Kv1.Float(values, "defense_level", 2f)),
                DefenseAngle = Kv1.Float(values, "defense_angle", 180f),
                BackstepDistance = Kv1.Float(values, "backstep_distance", 600f),
                BackstepSpeed = Kv1.Float(values, "backstep_speed", 2400f),
                BackstepJumpHeight = Kv1.Float(values, "backstep_jump_height", 140f),
            };
        }

        public int EffectiveDefenseLevel(Unit caster) =>
            Simulation.BoostDefenseLevel(caster, DefenseLevel + (ShinModifier.Of(caster)?.ShieldLevelBonus ?? 0));

        public override int BaseCombatLevel => DefenseLevel;
        public override int EffectiveCombatLevel(Unit caster) => EffectiveDefenseLevel(caster);
        public override float RangeHint => BackstepDistance;
        public override bool AimOnHudClick => true;
        internal override bool IsHiddenSlot(Unit caster) => !VespaTalents.HasCautiousMovement(caster);
        internal override bool BlocksActions(Unit caster) => StanceActive;
        internal override bool AllowsOrderBuffering(Unit caster) => !StanceActive;
        internal override bool BypassesOrderBuffer => StanceActive;

        internal override bool BlocksOrder(Unit caster, Order order)
        {
            if (!StanceActive) return false;
            int myIndex = caster.abilities.IndexOf(this);
            return !(order.Kind == OrderKind.Cast && order.AbilityIndex == myIndex);
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            VespaTalents.HasCautiousMovement(caster) && !StanceActive;

        protected internal override Ability ActiveForm(Simulation sim, Unit caster) =>
            StanceActive && Recast != null ? Recast : this;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (StanceActive && StanceDuration > 0f)
            {
                remainingSeconds = StanceRemaining;
                return Math.Clamp(StanceRemaining / StanceDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            caster.MoveTarget = null;
            caster.ClearBufferedOrders();

            StanceActive = true;
            StanceRemaining = StanceDuration;
            sim.ApplyDefense(caster, caster, EffectiveDefenseLevel(caster), StanceDuration, DefenseAngle, ParryKind.ReflectProjectiles, source: this);
        }

        internal void ExecuteRecast(Simulation sim, Unit caster)
        {
            if (!StanceActive || !caster.IsAlive || caster.IsStunned) return;
            var forward = Simulation.SafeForward(caster);
            EndStance(sim, caster);

            var backDir = -forward;
            float dist = Math.Max(1f, BackstepDistance);
            float speed = Math.Max(1f, BackstepSpeed);
            var dp = new DashParams
            {
                Duration = dist / speed + 0.1f,
                HitRadius = 0f,
                ForwardRadius = -1f,
                CollisionRadius = 0f,
                Level = 0,
                NoUnitHits = true,
                KeepFacing = true,
                TerrainMode = DashTerrainMode.PassThroughAndSettle,
            };
            caster.Knockback = null;
            sim.StartDash(caster, Recast ?? (Ability)this, caster.Position + backDir * dist, speed, dp);
        }

        void SyncActiveDefense(Simulation sim, Unit caster)
        {
            if (!sim.IsAuthority || caster == null || !StanceActive) return;
            int myIndex = caster.abilities.IndexOf(this);
            int targetLevel = Math.Min(6, EffectiveDefenseLevel(caster));
            for (int i = 0; i < caster.modifiers.Count; i++)
            {
                if (caster.modifiers[i] is DefenseModifier d && !d.Persistent && d.SourceAbility == myIndex)
                {
                    d.Level = targetLevel;
                    d.Remaining = Math.Max(0.01f, StanceRemaining);
                    return;
                }
            }
        }

        void EndStance(Simulation sim, Unit caster)
        {
            if (StanceActive)
            {
                StanceActive = false;
                StanceRemaining = 0f;
            }
            if (caster != null)
                sim?.RemoveDefense(caster, this);
        }

        protected internal override void OnDefenseBlockedDamage(Simulation sim, Unit caster, float blockedDamage, bool parried)
        {
            if (!StanceActive || caster == null || !caster.IsAlive) return;
            LastBlockTick = sim.Tick;
            if (blockedDamage > 0f)
            {
                VespaD.Of(caster)?.AddShinChargeFromBlockedDamage(sim, caster, blockedDamage);
                SyncActiveDefense(sim, caster);
            }
        }

        protected internal override void OnDefensePierced(Simulation sim, Unit caster) => EndStance(sim, caster);
        protected internal override void OnDefenseEnded(Simulation sim, Unit caster) => EndStance(sim, caster);

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!StanceActive) return;
            if (!caster.IsAlive || caster.IsStunned || !VespaTalents.HasCautiousMovement(caster))
            {
                EndStance(sim, caster);
                return;
            }
            StanceRemaining -= dt;
            if (StanceRemaining <= 1e-4f)
            {
                EndStance(sim, caster);
                return;
            }
            SyncActiveDefense(sim, caster);
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) => EndStance(sim, caster);
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => EndStance(sim, caster);
        internal override void CancelActive(Simulation sim, Unit caster) => EndStance(sim, caster);

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            EndStance(sim, caster);
            ResetSnapshotState();
        }

        internal override bool HasSnapshotState => StanceActive || StanceRemaining > 0f || LastBlockTick >= 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(StanceActive);
            w.Write(StanceRemaining);
            w.Write(LastBlockTick);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            StanceActive = r.ReadBoolean();
            StanceRemaining = r.ReadSingle();
            LastBlockTick = r.ReadInt64();
            if (!(StanceRemaining >= 0f && StanceRemaining <= 60f)
                || (!StanceActive && StanceRemaining > 1e-4f)
                || LastBlockTick < -1 || LastBlockTick > sim.Tick)
                throw new InvalidDataException("Bad VespaGuard state.");
        }

        internal override void ResetSnapshotState()
        {
            StanceActive = false;
            StanceRemaining = 0f;
            LastBlockTick = -1;
        }
    }

    /// <summary>
    /// Vespa T recast (vespa_guard_recast): cancels <see cref="VespaGuard"/> defensive stance and leaps backward 600 units.
    /// </summary>
    public sealed class VespaGuardRecast : Ability
    {
        public const string Name = "vespa_guard_recast";

        public VespaGuard Primary { get; internal set; }

        public static VespaGuardRecast FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new VespaGuardRecast
            {
                CastTime = Kv1.Float(values, "custom_cast_time", 0f),
                Cooldown = Kv1.Float(values, "custom_cooldown", 0f),
            };
        }

        public override float RangeHint => Primary?.BackstepDistance ?? 600f;
        internal override bool BypassesOrderBuffer => true;
        internal override bool AffectsUnitHeight => true;

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit)
        {
            if (owner != unit || owner?.Dash is not DashState dash || Primary == null || Primary.BackstepJumpHeight <= 0f)
                return 0f;
            if (dash.AbilityIndex < 0 || dash.AbilityIndex >= owner.abilities.Count || owner.abilities[dash.AbilityIndex] != this)
                return 0f;
            float travelDur = Primary.BackstepSpeed > 0f ? Primary.BackstepDistance / Primary.BackstepSpeed : 0.25f;
            if (travelDur <= 1e-4f) return 0f;
            float u = Math.Clamp(dash.Elapsed / travelDur, 0f, 1f);
            return Primary.BackstepJumpHeight * 4f * u * (1f - u);
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            Primary != null && Primary.StanceActive && caster.IsAlive && !caster.IsStunned;

        public override bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            Primary != null && Primary.StanceActive && caster.IsAlive && !caster.IsStunned && !caster.IsSilenced;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Primary != null) return Primary.ActiveWindowFraction(sim, caster, out remainingSeconds);
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            if (Primary != null && Primary.StanceActive && caster.IsAlive && !caster.IsStunned && !caster.IsSilenced)
            {
                int idx = caster.abilities.IndexOf(this);
                sim.RecordCastStart(caster, idx);
                sim.TriggerBleedOnSkillCast(caster);
                if (!caster.IsAlive || !Primary.StanceActive)
                {
                    handled = true;
                    return true;
                }
                sim.RecordCastExecute(caster, idx);
                Primary.ExecuteRecast(sim, caster);
                handled = true;
                return true;
            }
            handled = false;
            return false;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) =>
            Primary?.ExecuteRecast(sim, caster);
    }
}
