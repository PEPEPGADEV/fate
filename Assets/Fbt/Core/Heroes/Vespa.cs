using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Vespa Q (vespa_q — Chaincleave): 0.1s cast, 10s cooldown, LVL 0 piercing dash up to 800 units
    /// (stops at walls), dealing magical damage and applying Tremor; opens a 3s Double Chaincleave recast.
    /// </summary>
    public sealed class VespaQ : Ability
    {
        public const string Name = "vespa_q";

        public int CombatLevel { get; set; } = 0;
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
        bool impaledThisDash;

        public static VespaQ Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.Vespa && unit.Abilities.Count > 0 && unit.Abilities[0] is VespaQ q)
                return q;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is VespaQ found) return found;
            return null;
        }

        public static VespaQ FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new VespaQ
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 0f),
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
        public override bool HasCombatLevel => true;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostWeakCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => DashDistance;
        public override bool AimOnHudClick => true;

        protected internal override Ability ActiveForm(Simulation sim, Unit caster) =>
            RecastOpen && Recast != null && !VespaTalents.HasGungnirMastery(caster) ? Recast : this;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (RecastOpen && RecastWindow > 0f && !VespaTalents.HasGungnirMastery(caster))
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
            impaledThisDash = false;
            if (VespaTalents.HasGungnirMastery(caster))
            {
                ConsumeRecast();
            }
            else
            {
                SavedDirection = dir;
                RecastRemaining = RecastWindow;
            }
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
                ClashesAtZeroLevel = true,
                StopOnHit = false,
                TerrainMode = DashTerrainMode.Stop,
            };
            caster.Knockback = null;
            sim.StartDash(caster, source, caster.Position + dir * distance, speed, dp);
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, caster.Agility * DamageMultiplier, magical: true);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            float raw = caster.Agility * DamageMultiplier;
            float dealt = sim.ApplyMagicalDamage(caster, target, raw);
            if (sim.WasHitCountered(caster, target, dealt)) return;
            if (caster.Dash != null && !caster.Dash.Parried && !caster.Dash.DealtSkillDamage && VespaF.HitDealtSkillDamage(sim, caster, target, dealt, raw))
            {
                caster.Dash.DealtSkillDamage = true;
                VespaF.OnSkillDamageDealt(caster);
            }
            VespaD.ApplyTremor(sim, caster, target, TremorStacks);
            if (!impaledThisDash && (caster.Dash == null || !caster.Dash.Parried)
                && target.IsTargetable && VespaTalents.HasGungnirMastery(caster)
                && VespaT.Of(caster) is VespaT harpoon)
            {
                impaledThisDash = true;
                harpoon.ImpaleFromExternal(sim, caster, target, Simulation.SafeForward(caster));
            }
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason) =>
            impaledThisDash = false;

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

        internal override void CancelActive(Simulation sim, Unit caster) => impaledThisDash = false;

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            impaledThisDash = false;
            ConsumeRecast();
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            impaledThisDash = false;
            ConsumeRecast();
        }

        internal override bool HasSnapshotState => RecastRemaining > 0f || SavedDirection != default || impaledThisDash;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(RecastRemaining);
            w.Write(SavedDirection.X);
            w.Write(SavedDirection.Y);
            w.Write(impaledThisDash);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            RecastRemaining = r.ReadSingle();
            float dx = r.ReadSingle();
            float dy = r.ReadSingle();
            impaledThisDash = r.ReadBoolean();
            if (!(RecastRemaining >= 0f && RecastRemaining <= 60f) || !float.IsFinite(dx) || !float.IsFinite(dy))
                throw new InvalidDataException("Bad VespaQ state.");
            var v = new Vector2(dx, dy);
            SavedDirection = v.LengthSquared() > 1e-6f ? Vector2.Normalize(v) : default;
        }

        internal override void ResetSnapshotState()
        {
            impaledThisDash = false;
            ConsumeRecast();
        }
    }

    /// <summary>
    /// Vespa Q recast (vespa_q_recast — Double Chaincleave): instant dash in the exact opposite
    /// direction of Chaincleave, dealing magical damage and applying Tremor along the line.
    /// </summary>
    public sealed class VespaQRecast : Ability
    {
        public const string Name = "vespa_q_recast";

        public int CombatLevel { get; set; } = 0;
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
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 0f),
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
        public override bool HasCombatLevel => true;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostWeakCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => DashDistance;

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            Primary != null && Primary.RecastOpen && !VespaTalents.HasGungnirMastery(caster);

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

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, caster.Agility * DamageMultiplier, magical: true);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            float raw = caster.Agility * DamageMultiplier;
            float dealt = sim.ApplyMagicalDamage(caster, target, raw);
            if (sim.WasHitCountered(caster, target, dealt)) return;
            if (caster.Dash != null && !caster.Dash.Parried && !caster.Dash.DealtSkillDamage && VespaF.HitDealtSkillDamage(sim, caster, target, dealt, raw))
            {
                caster.Dash.DealtSkillDamage = true;
                VespaF.OnSkillDamageDealt(caster);
            }
            VespaD.ApplyTremor(sim, caster, target, TremorStacks);
        }
    }
}
