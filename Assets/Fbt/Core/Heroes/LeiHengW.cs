using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Lei Heng W (lei_heng_w — Capo's Guard):
    /// Instant cast, 11 s cooldown. Enters a 1.4 s directional 180-degree LVL 2 deflecting guard stance.
    /// Blocking or deflecting an attack refunds 2 rounds (upgraded to Crimson Savage rounds with
    /// <see cref="LeiHengTalents.SavageIgnition"/>, once per guard), shaves 3.0 s off W's cooldown,
    /// and grants 18 Inner Strength. Pressing W again during the stance triggers <see cref="LeiHengWEvade"/> (Winged Step).
    /// </summary>
    public sealed class LeiHengW : Ability
    {
        public const string Name = "lei_heng_w";

        public int DefenseLevel { get; private set; } = 2;
        public float StanceDuration { get; private set; } = 1.4f;
        public float DefenseAngle { get; private set; } = 180f;
        public int BlockAmmoRefund { get; private set; } = 2;
        public float BlockCooldownRefund { get; private set; } = 3.0f;
        public float BlockInnerStrength { get; private set; } = 18f;
        public LeiHengWEvade Evade { get; internal set; }

        public float StanceRemaining { get; internal set; }
        public bool RefundedThisGuard { get; internal set; }
        public bool StanceActive => StanceRemaining > 1e-4f;

        public static LeiHengW Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.LeiHeng && unit.Abilities.Count > 2 && unit.Abilities[2] is LeiHengW w)
                return w;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is LeiHengW found) return found;
            return null;
        }

        public static LeiHengW FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            float baseLvl = Kv1.Float(kv, "CombatLevel", 2f);
            return new LeiHengW
            {
                CastTime = Kv1.Float(values, "custom_cast_time", 0f),
                Cooldown = Kv1.Float(values, "custom_cooldown", 11.0f),
                StanceDuration = Kv1.Float(values, "stance_duration", 1.4f),
                DefenseLevel = Math.Max(1, (int)Kv1.Float(values, "defense_level", baseLvl)),
                DefenseAngle = Kv1.Float(values, "defense_angle", 180f),
                BlockAmmoRefund = Math.Max(0, (int)Kv1.Float(values, "block_ammo_refund", 2f)),
                BlockCooldownRefund = Math.Max(0f, Kv1.Float(values, "block_cooldown_refund", 3.0f)),
                BlockInnerStrength = Math.Max(0f, Kv1.Float(values, "block_inner_strength", 18f)),
            };
        }

        public int EffectiveDefenseLevel(Unit caster) =>
            Simulation.BoostDefenseLevel(caster, DefenseLevel + (ShinModifier.Of(caster)?.ShieldLevelBonus ?? 0));

        public override int BaseCombatLevel => DefenseLevel;
        public override int EffectiveCombatLevel(Unit caster) => EffectiveDefenseLevel(caster);
        public override float RangeHint => Evade?.DashDistance ?? 420f;
        public override bool AimOnHudClick => true;
        public override bool CanSteerCast => true;
        internal override bool BlocksActions(Unit caster) => StanceActive;
        internal override bool AllowsOrderBuffering(Unit caster) => !StanceActive;
        internal override bool BypassesOrderBuffer => StanceActive;

        internal override bool BlocksOrder(Unit caster, Order order)
        {
            if (!StanceActive) return false;
            int myIndex = caster.abilities.IndexOf(this);
            int evadeIndex = Evade != null ? caster.abilities.IndexOf(Evade) : -1;
            return !(order.Kind == OrderKind.Cast && (order.AbilityIndex == myIndex || order.AbilityIndex == evadeIndex));
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) => !StanceActive;

        protected internal override Ability ActiveForm(Simulation sim, Unit caster) =>
            StanceRemaining > 0f && Evade != null ? Evade : this;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (StanceRemaining > 0f && StanceDuration > 0f)
            {
                remainingSeconds = StanceRemaining;
                return Math.Clamp(StanceRemaining / StanceDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override bool OnCastAim(Simulation sim, Unit caster, Vector2 point)
        {
            if (!Simulation.TryDirection(caster.Position, point, out var dir, out _)) return false;
            Simulation.Face(caster, dir, instant: false);
            caster.CastTarget = CastTarget.At(point);
            return true;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            caster.MoveTarget = null;
            caster.ClearBufferedOrders();

            StanceRemaining = StanceDuration;
            RefundedThisGuard = false;
            sim.ApplyDefense(caster, caster, EffectiveCombatLevel(caster), StanceDuration, DefenseAngle, ParryKind.Deflect, source: this);
        }

        internal void EndStance(Simulation sim, Unit caster)
        {
            StanceRemaining = 0f;
            RefundedThisGuard = false;
            if (caster != null)
                sim?.RemoveDefense(caster, this);
        }

        bool HasActiveDefense(Unit caster)
        {
            int idx = caster.abilities.IndexOf(this);
            if (idx < 0) return false;
            for (int i = 0; i < caster.modifiers.Count; i++)
                if (caster.modifiers[i] is DefenseModifier dm && !dm.Persistent && dm.SourceAbility == idx)
                    return true;
            return false;
        }

        void TriggerGuardReward(Simulation sim, Unit caster)
        {
            if (StanceRemaining <= 0f || caster == null || !caster.IsAlive)
                return;

            var d = LeiHengD.Of(caster);
            if (!RefundedThisGuard)
            {
                RefundedThisGuard = true;
                d?.RefundAmmo(caster, BlockAmmoRefund, upgradeToSavage: LeiHengTalents.HasSavageIgnition(caster));
                CooldownRemaining = Math.Max(0f, CooldownRemaining - BlockCooldownRefund);
            }
            d?.GainInnerStrength(sim, caster, BlockInnerStrength);
            sim.SyncAbilityDefense(caster, this, EffectiveCombatLevel(caster), DefenseAngle);
        }

        protected internal override void OnDefenseParried(Simulation sim, Unit caster, Vector2 travel) =>
            TriggerGuardReward(sim, caster);

        protected internal override void OnDefenseBlockedDamage(Simulation sim, Unit caster, float blockedDamage, bool parried)
        {
            if (!parried)
                TriggerGuardReward(sim, caster);
        }

        protected internal override void OnDefensePierced(Simulation sim, Unit caster) => EndStance(sim, caster);
        protected internal override void OnDefenseEnded(Simulation sim, Unit caster) => EndStance(sim, caster);

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (StanceRemaining <= 0f) return;
            if (!caster.IsAlive || caster.IsStunned || (sim.IsAuthority && !HasActiveDefense(caster)))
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
            sim.SyncAbilityDefense(caster, this, EffectiveCombatLevel(caster), DefenseAngle);
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) => EndStance(sim, caster);
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => EndStance(sim, caster);
        internal override void CancelActive(Simulation sim, Unit caster) => EndStance(sim, caster);

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            EndStance(sim, caster);
            ResetSnapshotState();
        }

        internal override bool HasSnapshotState => StanceRemaining > 0f || RefundedThisGuard;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(StanceRemaining);
            w.Write(RefundedThisGuard);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            StanceRemaining = r.ReadSingle();
            RefundedThisGuard = r.ReadBoolean();
            if (!float.IsFinite(StanceRemaining) || StanceRemaining < 0f || StanceRemaining > 60f)
                throw new InvalidDataException("Bad LeiHengW snapshot state.");
        }

        internal override void ResetSnapshotState()
        {
            StanceRemaining = 0f;
            RefundedThisGuard = false;
        }
    }

    /// <summary>
    /// Lei Heng W recast (lei_heng_w_evade — Winged Step):
    /// Instant evade dash from <see cref="LeiHengW"/> stance (420 u at 2200 u/s, wall-sliding, direct-only untargetability
    /// during the dash). On completion, sweeps a 240 u counter-slash around Lei Heng dealing magical damage
    /// (and triggering Tremor Burst with <see cref="LeiHengTalents.TremorScorchMastery"/>).
    /// </summary>
    public sealed class LeiHengWEvade : Ability
    {
        public const string Name = "lei_heng_w_evade";

        public int CombatLevel { get; set; } = 1;
        public float DashDistance { get; private set; } = 420f;
        public float DashSpeed { get; private set; } = 2200f;
        public float CounterSlashRadius { get; private set; } = 240f;
        public float CounterDamageMultiplier { get; private set; } = 1.6f;
        public LeiHengW Primary { get; internal set; }

        public bool EvadeDashActive { get; internal set; }

        public static LeiHengWEvade Of(Unit unit)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is LeiHengWEvade found) return found;
            return null;
        }

        public static LeiHengWEvade FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new LeiHengWEvade
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 1f)),
                CastTime = Kv1.Float(values, "custom_cast_time", 0f),
                Cooldown = Kv1.Float(values, "custom_cooldown", 0f),
                DashDistance = Kv1.Float(values, "dash_distance", 420f),
                DashSpeed = Kv1.Float(values, "dash_speed", 2200f),
                CounterSlashRadius = Kv1.Float(values, "counter_slash_radius", 240f),
                CounterDamageMultiplier = Kv1.Float(values, "counter_damage_multiplier", 1.6f),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => DashDistance;
        public override float AreaHint => CounterSlashRadius;
        public override bool AimOnHudClick => true;
        internal override bool BypassesOrderBuffer => true;
        internal override bool IsDirectOnlyActive(Unit caster) => EvadeDashActive;

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            Primary != null && Primary.StanceRemaining > 0f && caster.IsAlive && !caster.IsStunned;

        public override bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            Primary != null && Primary.StanceRemaining > 0f && caster.IsAlive && !caster.IsStunned && !caster.IsSilenced
            && !caster.HasModifierActionBlocker && caster.Casting == null && caster.Dash == null;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Primary != null)
                return Primary.ActiveWindowFraction(sim, caster, out remainingSeconds);
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            if (CanUseInCurrentState(sim, caster))
            {
                int idx = caster.abilities.IndexOf(this);
                sim.RecordCastStart(caster, idx);
                sim.TriggerBleedOnSkillCast(caster);
                if (!caster.IsAlive || caster.IsStunned || Primary == null || Primary.StanceRemaining <= 0f)
                {
                    handled = true;
                    return true;
                }
                sim.RecordCastExecute(caster, idx);
                Execute(sim, caster, target);
                handled = true;
                return true;
            }
            handled = false;
            return false;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            Primary?.EndStance(sim, caster);
            if (!caster.IsAlive || caster.IsStunned) return;

            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);

            float dist = Math.Max(1f, DashDistance);
            float speed = Math.Max(1f, DashSpeed);
            var dp = new DashParams
            {
                Duration = dist / speed,
                HitRadius = 0f,
                ForwardRadius = -1f,
                CollisionRadius = 0f,
                Level = 0,
                NoUnitHits = true,
                TerrainMode = DashTerrainMode.Slide,
            };
            caster.Knockback = null;
            EvadeDashActive = true;
            sim.StartDash(caster, this, caster.Position + dir * dist, speed, dp);
            if (caster.Dash == null)
                EvadeDashActive = false;
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            EvadeDashActive = false;
            if ((reason != DashEnd.Completed && reason != DashEnd.Duration) || !caster.IsAlive || caster.IsStunned)
                return;

            var d = LeiHengD.Of(caster);
            float rawDmg = LeiHengD.AttackPower(caster) * CounterDamageMultiplier;
            float maxReach = CounterSlashRadius + Simulation.HullRadius;
            float maxReachSq = maxReach * maxReach;
            int level = EffectiveCombatLevel(caster);
            bool masteryBurst = LeiHengTalents.HasTremorScorchMastery(caster);
            var forward = Simulation.SafeForward(caster);

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!sim.CanHitEnemy(caster, enemy)) continue;
                var seen = sim.SeenPosition(caster, enemy);
                if (Vector2.DistanceSquared(caster.Position, seen) > maxReachSq) continue;

                var hitDir = Simulation.SafeDirection(caster.Position, seen, forward, out _);
                var def = sim.ResolveDefense(enemy, level, hitDir, caster.Position, canParry: false, out _, seen,
                    blockedDamage: sim.EstimateHitDamage(caster, enemy, rawDmg, magical: true),
                    attackerAbility: this, attacker: caster);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                    continue;

                sim.ApplyMagicalDamage(caster, enemy, rawDmg);
                if (masteryBurst && enemy.IsAlive)
                    d?.TriggerTremorBurst(sim, caster, enemy, isScorch: false);
            }
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!EvadeDashActive) return;
            int myIdx = caster.abilities.IndexOf(this);
            if (caster.Dash == null || caster.Dash.AbilityIndex != myIdx)
                EvadeDashActive = false;
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) => EvadeDashActive = false;
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => EvadeDashActive = false;

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            EvadeDashActive = false;
            if (caster?.Dash is DashState dash && dash.AbilityIndex == caster.abilities.IndexOf(this))
                sim?.EndDash(caster, DashEnd.Interrupted);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            CancelActive(sim, caster);
            ResetSnapshotState();
        }

        internal override bool HasSnapshotState => EvadeDashActive;

        internal override void WriteState(BinaryWriter w) => w.Write(EvadeDashActive);

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            EvadeDashActive = r.ReadBoolean();
        }

        internal override void ResetSnapshotState() => EvadeDashActive = false;
    }
}
