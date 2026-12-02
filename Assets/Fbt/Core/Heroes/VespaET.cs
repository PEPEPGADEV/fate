using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Vespa E (vespa_e — Flashburst Blade): 0.1s castpoint, 4s cooldown (reset whenever Vespa executes Q/Q2/W/R).
    /// Strikes a 220-degree wide frontal arc (360 radius, LVL 1, magical damage + Tremor), nudges Vespa slightly
    /// forward (90 units), and grants 1 Yellow Harpoon stack (3s, refreshed on stack gain). At 3 stacks, swaps to
    /// Yellow Apic Stinger.
    /// </summary>
    public sealed class VespaE : Ability
    {
        public const string Name = "vespa_e";

        public int CombatLevel { get; set; } = 1;
        public float HitRadius { get; private set; } = 360f;
        public float HitAngle { get; private set; } = 220f;
        public float ForwardStep { get; private set; } = 90f;
        public float ForwardStepDuration { get; private set; } = 0.08f;
        public float DamageMultiplier { get; private set; } = 2.2f;
        public float HarpoonStackDuration { get; private set; } = 3f;
        public int HarpoonMaxStacks { get; private set; } = 3;
        public int TremorStacks { get; private set; } = 1;
        public VespaEStinger Stinger { get; internal set; }

        public int HarpoonStacks { get; private set; }
        public float HarpoonStacksRemaining { get; private set; }

        public static VespaE Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.Vespa && unit.Abilities.Count > 3 && unit.Abilities[3] is VespaE e)
                return e;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is VespaE found) return found;
            return null;
        }

        public static void ResetCooldown(Unit caster)
        {
            if (Of(caster) is VespaE e)
                e.CooldownRemaining = 0f;
        }

        public static VespaE FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new VespaE
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 1f),
                CastTime = Kv1.Float(values, "custom_cast_time", 0.1f),
                Cooldown = Kv1.Float(values, "custom_cooldown"),
                HitRadius = Kv1.Float(values, "hit_radius", 360f),
                HitAngle = Kv1.Float(values, "hit_angle", 220f),
                ForwardStep = Kv1.Float(values, "forward_step", 90f),
                ForwardStepDuration = Kv1.Float(values, "forward_step_duration", 0.08f),
                DamageMultiplier = Kv1.Float(values, "damage_multiplier", 2.2f),
                HarpoonStackDuration = Kv1.Float(values, "harpoon_stack_duration", 3f),
                HarpoonMaxStacks = Math.Max(1, (int)Kv1.Float(values, "harpoon_max_stacks", 3f)),
                TremorStacks = (int)Kv1.Float(values, "tremor_stacks", 1f),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => HitRadius;
        public override float AreaHint => HitRadius;
        public override bool AimOnHudClick => true;

        protected internal override Ability ActiveForm(Simulation sim, Unit caster) =>
            HarpoonStacks >= HarpoonMaxStacks && Stinger != null ? Stinger : this;

        public override (int current, int max) SlotCounter(Unit caster) =>
            HarpoonStacks > 0 ? (HarpoonStacks, HarpoonMaxStacks) : (0, 0);

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (HarpoonStacks > 0 && HarpoonStackDuration > 0f)
            {
                remainingSeconds = HarpoonStacksRemaining;
                return Math.Clamp(HarpoonStacksRemaining / HarpoonStackDuration, 0f, 1f);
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

            float minDot = MathF.Cos(HitAngle * MathF.PI / 360f);
            float damage = caster.Agility * DamageMultiplier;
            int level = EffectiveCombatLevel(caster);
            bool dealtAny = false;

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                var seen = sim.SeenPosition(caster, u);
                var offset = seen - caster.Position;
                float dist = offset.Length();
                if (dist > HitRadius) continue;
                if (dist > 1e-4f && Vector2.Dot(dir, offset) < dist * minDot - 1e-6f) continue;

                var strikeDir = dist > 1e-4f ? offset / dist : dir;
                var def = sim.ResolveDefense(u, level, strikeDir, caster.Position, canParry: false, out _, seen,
                    blockedDamage: sim.EstimateHitDamage(caster, u, damage, magical: true));
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                float dealt = sim.ApplyMagicalDamage(caster, u, damage);
                if (!dealtAny && VespaF.HitDealtSkillDamage(sim, caster, u, dealt, damage))
                    dealtAny = true;
                VespaD.ApplyTremor(sim, caster, u, TremorStacks);
            }
            if (dealtAny)
                VespaF.OnSkillDamageDealt(caster);

            if (ForwardStep > 1e-3f && ForwardStepDuration > 1e-4f)
                sim.ApplyKnockback(caster, caster, dir, ForwardStep, ForwardStepDuration, height: 0f, isDirect: false);

            HarpoonStacks = Math.Min(HarpoonMaxStacks, HarpoonStacks + 1);
            HarpoonStacksRemaining = HarpoonStackDuration;
            if (sim.IsAuthority)
            {
                var mod = sim.ApplyModifier<YellowHarpoonModifier>(caster, caster, HarpoonStackDuration, isDirect: true);
                if (mod != null)
                {
                    mod.Stacks = HarpoonStacks;
                    mod.MaxStacks = HarpoonMaxStacks;
                    mod.TotalDuration = HarpoonStackDuration;
                    mod.Remaining = HarpoonStackDuration;
                }
            }
        }

        internal void ConsumeStacks(Simulation sim, Unit caster)
        {
            HarpoonStacks = 0;
            HarpoonStacksRemaining = 0f;
            if (sim.IsAuthority && caster != null)
                caster.modifiers.RemoveAll(m => m is YellowHarpoonModifier);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (HarpoonStacks <= 0) return;
            HarpoonStacksRemaining -= dt;
            if (HarpoonStacksRemaining <= 1e-4f)
                ConsumeStacks(sim, caster);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ConsumeStacks(sim, caster);
        internal override void OnRoundReset(Simulation sim, Unit caster) => ConsumeStacks(sim, caster);

        internal override bool HasSnapshotState => HarpoonStacks > 0 || HarpoonStacksRemaining > 0f;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(HarpoonStacks);
            w.Write(HarpoonStacksRemaining);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            HarpoonStacks = r.ReadInt32();
            HarpoonStacksRemaining = r.ReadSingle();
            if (HarpoonStacks < 0 || HarpoonStacks > HarpoonMaxStacks
                || !(HarpoonStacksRemaining >= 0f && HarpoonStacksRemaining <= 60f))
                throw new InvalidDataException("Bad VespaE state.");
        }

        internal override void ResetSnapshotState()
        {
            HarpoonStacks = 0;
            HarpoonStacksRemaining = 0f;
        }
    }

    /// <summary>
    /// Vespa E2 (vespa_e_stinger — Yellow Apic Stinger): replaces E at 3 Yellow Harpoon stacks.
    /// 0.5s preparation grants a LVL 2 shield, then consumes stacks on dash launch and performs a 600-unit LVL 3
    /// piercing spear dash dealing magical damage, applying 5 Tremor, and triggering Tremor Burst.
    /// </summary>
    public sealed class VespaEStinger : Ability
    {
        public const string Name = "vespa_e_stinger";

        public int CombatLevel { get; set; } = 3;
        public int DefenseLevel { get; private set; } = 2;
        public float DefenseAngle { get; private set; } = 360f;
        public float DashDistance { get; private set; } = 600f;
        public float DashSpeed { get; private set; } = 3000f;
        public float HitRadius { get; private set; } = 120f;
        public float CollisionRadius { get; private set; } = 110f;
        public float DamageMultiplier { get; private set; } = 4.5f;
        public int TremorStacks { get; private set; } = 5;
        public VespaE Primary { get; internal set; }

        public static VespaEStinger FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new VespaEStinger
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 3f),
                CastTime = Kv1.Float(values, "custom_cast_time", 0.5f),
                Cooldown = Kv1.Float(values, "custom_cooldown"),
                DefenseLevel = Math.Max(1, (int)Kv1.Float(values, "defense_level", 2f)),
                DefenseAngle = Kv1.Float(values, "defense_angle", 360f),
                DashDistance = Kv1.Float(values, "dash_distance", 600f),
                DashSpeed = Kv1.Float(values, "dash_speed", 3000f),
                HitRadius = Kv1.Float(values, "hit_radius", 120f),
                CollisionRadius = Kv1.Float(values, "collision_radius", 110f),
                DamageMultiplier = Kv1.Float(values, "damage_multiplier", 4.5f),
                TremorStacks = (int)Kv1.Float(values, "tremor_stacks", 5f),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public int EffectiveDefenseLevel(Unit caster) =>
            Simulation.BoostDefenseLevel(caster, DefenseLevel + (ShinModifier.Of(caster)?.ShieldLevelBonus ?? 0));
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => DashDistance;
        public override bool AimOnHudClick => true;

        public override (int current, int max) SlotCounter(Unit caster) =>
            caster?.Casting != this && Primary != null ? Primary.SlotCounter(caster) : (0, 0);

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (caster?.Casting != this && Primary != null)
                return Primary.ActiveWindowFraction(sim, caster, out remainingSeconds);
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            Primary != null && Primary.HarpoonStacks >= Primary.HarpoonMaxStacks;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            int shieldLevel = EffectiveDefenseLevel(caster);
            sim.ApplyDefense(caster, caster, shieldLevel, CastTimeFor(caster), DefenseAngle, ParryKind.None, source: this);
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster) => sim.RemoveDefense(caster, this);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            sim.RemoveDefense(caster, this);
            Primary?.ConsumeStacks(sim, caster);
            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            var dp = new DashParams
            {
                Duration = DashSpeed > 0f ? DashDistance / DashSpeed + 0.1f : 0.35f,
                HitRadius = HitRadius,
                ForwardRadius = -1f,
                FrontOnly = true,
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
            float raw = caster.Agility * DamageMultiplier;
            float dealt = sim.ApplyMagicalDamage(caster, target, raw);
            if (caster.Dash != null && !caster.Dash.DealtSkillDamage && VespaF.HitDealtSkillDamage(sim, caster, target, dealt, raw))
            {
                caster.Dash.DealtSkillDamage = true;
                VespaF.OnSkillDamageDealt(caster);
            }
            VespaD.ApplyTremor(sim, caster, target, TremorStacks);
            VespaD.TriggerTremorBurst(sim, caster, target);
        }

        internal override void CancelActive(Simulation sim, Unit caster) => sim.RemoveDefense(caster, this);
    }

    public enum VespaHarpoonState : byte
    {
        InHand = 0,
        FlyingOut = 1,
        Impaled = 2,
        ReturningWithDamage = 3,
        ReturningHarmless = 4,
    }

    /// <summary>
    /// Vespa R (vespa_t — Harpoon Impalement): 0.3s cast, 20s cooldown, LVL 2 fast projectile up to 1500.
    /// Hit deals magical damage, applies Tremor, triggers Tremor Burst, and impales target for up to 5s
    /// (swapping R to Harpoon Return). Missing destroys the harpoon; expiring returns harmlessly.
    /// </summary>
    public sealed class VespaT : Ability
    {
        public const string Name = "vespa_t";

        public int CombatLevel { get; set; } = 2;
        public float ProjectileRange { get; private set; } = 1500f;
        public float ProjectileSpeed { get; private set; } = 4200f;
        public float ProjectileRadius { get; private set; } = 90f;
        public float ImpaleDuration { get; private set; } = 5f;
        public float ReturnMaxRange { get; private set; } = 2000f;
        public float ReturnSpeed { get; private set; } = 6000f;
        public float ReturnRadius { get; private set; } = 100f;
        public float ThrowDamageMultiplier { get; private set; } = 3f;
        public float ReturnDamageMultiplier { get; private set; } = 3.5f;
        public int TremorStacks { get; private set; } = 1;
        public VespaTReturn ReturnAbility { get; internal set; }

        public VespaHarpoonState State { get; private set; } = VespaHarpoonState.InHand;
        public int ActiveProjectileId { get; private set; } = -1;
        public int ImpaledTargetId { get; private set; } = -1;
        public float ImpaleRemaining { get; private set; }
        public Vector2 ImpaleDirection { get; private set; }
        bool returnHitDealt;

        public static VespaT Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.Vespa && unit.Abilities.Count > 6 && unit.Abilities[6] is VespaT t)
                return t;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is VespaT found) return found;
            return null;
        }

        public static VespaT FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new VespaT
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 2f),
                CastTime = Kv1.Float(values, "custom_cast_time", 0.3f),
                Cooldown = Kv1.Float(values, "custom_cooldown", 20f),
                ProjectileRange = Kv1.Float(values, "projectile_range", 1500f),
                ProjectileSpeed = Kv1.Float(values, "projectile_speed", 4200f),
                ProjectileRadius = Kv1.Float(values, "projectile_radius", 90f),
                ImpaleDuration = Kv1.Float(values, "impale_duration", 5f),
                ReturnMaxRange = Kv1.Float(values, "return_max_range", 2000f),
                ReturnSpeed = Kv1.Float(values, "return_speed", 6000f),
                ReturnRadius = Kv1.Float(values, "return_radius", 100f),
                ThrowDamageMultiplier = Kv1.Float(values, "throw_damage_multiplier", 3f),
                ReturnDamageMultiplier = Kv1.Float(values, "return_damage_multiplier", 3.5f),
                TremorStacks = (int)Kv1.Float(values, "tremor_stacks", 1f),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => ProjectileRange;
        public override bool AimOnHudClick => true;

        protected internal override bool CanCast(Simulation sim, Unit caster) => State == VespaHarpoonState.InHand;

        protected internal override Ability ActiveForm(Simulation sim, Unit caster) =>
            State == VespaHarpoonState.Impaled && ReturnAbility != null ? ReturnAbility : this;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (State == VespaHarpoonState.Impaled && ImpaleDuration > 0f)
            {
                remainingSeconds = ImpaleRemaining;
                return Math.Clamp(ImpaleRemaining / ImpaleDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        public override bool HasTargetMark(Unit owner, int targetId, out float remainingSeconds)
        {
            if (State == VespaHarpoonState.Impaled && ImpaledTargetId == targetId)
            {
                remainingSeconds = ImpaleRemaining;
                return true;
            }
            remainingSeconds = 0f;
            return false;
        }

        internal override bool RevealsTargetWithTrueSight(Unit owner, Unit target) =>
            State == VespaHarpoonState.Impaled
            && target != null && ImpaledTargetId == target.Id
            && VespaTalents.HasPerfectAttunement(owner);

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            VespaE.ResetCooldown(caster);
            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);

            var pp = ProjectileParams.Linear(ProjectileRadius, EffectiveCombatLevel(caster), destroyOnHit: true, dieWithSource: false);
            float duration = ProjectileSpeed > 0f ? ProjectileRange / ProjectileSpeed + 0.2f : 1f;
            var proj = sim.LaunchProjectile(caster, this, dir, ProjectileSpeed, ProjectileRange, duration, pp);
            State = VespaHarpoonState.FlyingOut;
            ActiveProjectileId = proj.Id;
            ImpaledTargetId = -1;
            ImpaleRemaining = 0f;
            ImpaleDirection = dir;
            returnHitDealt = false;
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (projectile == null || projectile.Id != ActiveProjectileId) return 0f;
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            if (State == VespaHarpoonState.FlyingOut)
                return sim.EstimateHitDamage(attacker, target, source.Agility * ThrowDamageMultiplier, magical: true);
            if (State == VespaHarpoonState.ReturningWithDamage)
                return sim.EstimateHitDamage(attacker, target, source.Agility * ReturnDamageMultiplier, magical: true);
            return 0f;
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (projectile.Id != ActiveProjectileId) return;

            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            if (State == VespaHarpoonState.FlyingOut)
            {
                float raw = source.Agility * ThrowDamageMultiplier;
                float dealt = sim.ApplyMagicalDamage(attacker, target, raw);
                if (!projectile.Parried && VespaF.HitDealtSkillDamage(sim, attacker, target, dealt, raw))
                    VespaF.OnSkillDamageDealt(attacker);
                int tremorToApply = TremorStacks + (VespaTalents.HasHarpoonOfReverberation(attacker) ? VespaTalents.HarpoonReverbBonusTremor : 0);
                VespaD.ApplyTremor(sim, attacker, target, tremorToApply);
                VespaD.TriggerTremorBurst(sim, attacker, target);
                if (!projectile.Parried && target.IsAlive)
                {
                    State = VespaHarpoonState.Impaled;
                    ImpaledTargetId = target.Id;
                    ImpaleRemaining = ImpaleDuration;
                    ImpaleDirection = projectile.Direction;
                    ActiveProjectileId = -1;
                    return;
                }
                ResetToHand();
            }
            else if (State == VespaHarpoonState.ReturningWithDamage)
            {
                float raw = source.Agility * ReturnDamageMultiplier;
                float dealt = sim.ApplyMagicalDamage(attacker, target, raw);
                if (!returnHitDealt && !projectile.Parried && VespaF.HitDealtSkillDamage(sim, attacker, target, dealt, raw))
                {
                    returnHitDealt = true;
                    VespaF.OnSkillDamageDealt(attacker);
                }
                VespaD.ApplyTremor(sim, attacker, target, TremorStacks);
            }
        }

        protected internal override void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason)
        {
            if (projectile.Id != ActiveProjectileId) return;
            ResetToHand();
        }

        internal void TriggerReturn(Simulation sim, Unit caster, bool withDamage)
        {
            var victim = sim.GetUnit(ImpaledTargetId);
            if (victim == null)
            {
                ResetToHand();
                return;
            }

            returnHitDealt = false;
            var origin = victim.Position;
            if (withDamage && sim.CanHitEnemy(caster, victim, isDirect: false))
            {
                var seen = sim.SeenPosition(caster, victim);
                var strikeDir = Simulation.SafeDirection(caster.Position, seen, Simulation.SafeForward(caster), out _);
                int tremorToApply = TremorStacks + (VespaTalents.HasHarpoonOfReverberation(caster) ? VespaTalents.HarpoonReverbBonusTremor : 0);
                float totalMult = ReturnDamageMultiplier;
                if (VespaTalents.HasRelic(caster))
                {
                    int preStacks = TremorModifier.Of(victim)?.Stacks ?? 0;
                    int addedStacks = caster.ArePassivesDisabled ? 0 : tremorToApply;
                    int maxStacks = VespaD.Of(caster)?.MaxTremorStacks ?? 10;
                    int burstStacks = Math.Min(maxStacks, preStacks + addedStacks);
                    if (burstStacks > 0)
                        totalMult += burstStacks * VespaTalents.RelicAgiPerTremor;
                }
                float raw = caster.Agility * totalMult;
                var def = sim.ResolveDefense(victim, EffectiveCombatLevel(caster), strikeDir, caster.Position, canParry: false, out _, seen,
                    blockedDamage: sim.EstimateHitDamage(caster, victim, raw, magical: true));
                if (def != DefenseResult.Blocked && def != DefenseResult.Parried)
                {
                    float dealt = sim.ApplyMagicalDamage(caster, victim, raw);
                    if (VespaF.HitDealtSkillDamage(sim, caster, victim, dealt, raw))
                    {
                        returnHitDealt = true;
                        VespaF.OnSkillDamageDealt(caster);
                    }
                    VespaD.ApplyTremor(sim, caster, victim, tremorToApply);
                    VespaD.TriggerTremorBurst(sim, caster, victim);
                }
            }

            var dir = Simulation.SafeDirection(origin, caster.Position, -ImpaleDirection, out double dist);
            if (dist <= 48f)
            {
                ResetToHand();
                return;
            }

            var pp = withDamage
                ? ProjectileParams.Linear(ReturnRadius, EffectiveCombatLevel(caster), destroyOnHit: false, dieWithSource: false)
                : ProjectileParams.Marker;
            var proj = sim.LaunchProjectile(caster, this, dir, ReturnSpeed, Math.Max(ReturnMaxRange * 2.5f, (float)dist + 100f), 4.0f, pp, origin: origin);
            if (withDamage) proj.hitTimes[victim.Id] = 0f;

            State = withDamage ? VespaHarpoonState.ReturningWithDamage : VespaHarpoonState.ReturningHarmless;
            ActiveProjectileId = proj.Id;
            ImpaledTargetId = -1;
            ImpaleRemaining = 0f;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (State == VespaHarpoonState.Impaled)
            {
                ImpaleRemaining -= dt;
                var victim = sim.GetUnit(ImpaledTargetId);
                if (victim == null || !victim.IsAlive)
                {
                    ResetToHand();
                    return;
                }
                if (ImpaleRemaining <= 1e-4f)
                    TriggerReturn(sim, caster, withDamage: false);
                return;
            }

            if (State == VespaHarpoonState.FlyingOut)
            {
                if (FindActiveProjectile(sim) == null)
                    ResetToHand();
                return;
            }

            if (State == VespaHarpoonState.ReturningWithDamage || State == VespaHarpoonState.ReturningHarmless)
            {
                var active = FindActiveProjectile(sim);
                if (active == null)
                {
                    ResetToHand();
                    return;
                }
                if (!active.Parried)
                {
                    var toCaster = caster.Position - active.Position;
                    float dist = toCaster.Length();
                    if (dist <= 24f)
                    {
                        sim.DestroyProjectile(active, silent: false, ProjectileEnd.Distance);
                    }
                    else
                    {
                        active.Direction = toCaster / dist;
                        active.Distance = active.Traveled + dist;
                    }
                }
            }
        }

        internal override void OnEnemyStrongDispelled(Unit dispelledTarget)
        {
            if (State == VespaHarpoonState.Impaled && dispelledTarget != null && ImpaledTargetId == dispelledTarget.Id)
                ResetToHand();
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ClearHarpoon(sim);

        internal override void OnRoundReset(Simulation sim, Unit caster) => ClearHarpoon(sim);

        Projectile FindActiveProjectile(Simulation sim)
        {
            if (ActiveProjectileId < 0) return null;
            for (int i = 0; i < sim.Projectiles.Count; i++)
                if (sim.Projectiles[i].Id == ActiveProjectileId) return sim.Projectiles[i];
            return null;
        }

        internal void ClearHarpoon(Simulation sim)
        {
            if (FindActiveProjectile(sim) is Projectile active)
                sim.DestroyProjectile(active, silent: true);
            ResetToHand();
        }

        void ResetToHand()
        {
            State = VespaHarpoonState.InHand;
            ActiveProjectileId = -1;
            ImpaledTargetId = -1;
            ImpaleRemaining = 0f;
            ImpaleDirection = default;
            returnHitDealt = false;
        }

        internal override bool HasSnapshotState =>
            State != VespaHarpoonState.InHand || ActiveProjectileId >= 0 || ImpaledTargetId >= 0
            || ImpaleRemaining > 0f || ImpaleDirection != default || returnHitDealt;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)State);
            w.Write(ActiveProjectileId);
            w.Write(ImpaledTargetId);
            w.Write(ImpaleRemaining);
            w.Write(ImpaleDirection.X);
            w.Write(ImpaleDirection.Y);
            w.Write(returnHitDealt);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte stateByte = r.ReadByte();
            ActiveProjectileId = r.ReadInt32();
            ImpaledTargetId = r.ReadInt32();
            ImpaleRemaining = r.ReadSingle();
            float dx = r.ReadSingle();
            float dy = r.ReadSingle();
            returnHitDealt = r.ReadBoolean();
            if (stateByte > (byte)VespaHarpoonState.ReturningHarmless
                || ActiveProjectileId < -1
                || ImpaledTargetId < -1 || (ImpaledTargetId >= 0 && sim.GetUnit(ImpaledTargetId) == null)
                || !(ImpaleRemaining >= 0f && ImpaleRemaining <= 60f)
                || !float.IsFinite(dx) || !float.IsFinite(dy))
                throw new InvalidDataException("Bad VespaT state.");
            State = (VespaHarpoonState)stateByte;
            var v = new Vector2(dx, dy);
            ImpaleDirection = v.LengthSquared() > 1e-6f ? Vector2.Normalize(v) : default;
        }

        internal override void ResetSnapshotState() => ResetToHand();
    }

    /// <summary>
    /// Vespa R2 (vespa_t_return): instant recast while harpoon is impaled within 2000 units.
    /// Rips the harpoon back to Vespa, triggering Tremor Burst on the impaled target and damaging all enemies in line.
    /// </summary>
    public sealed class VespaTReturn : Ability
    {
        public const string Name = "vespa_t_return";

        public int CombatLevel { get; set; } = 2;
        public VespaT Primary { get; internal set; }

        public static VespaTReturn FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new VespaTReturn
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 2f),
                CastTime = Kv1.Float(values, "custom_cast_time"),
                Cooldown = Kv1.Float(values, "custom_cooldown"),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => Primary?.ReturnMaxRange ?? 2000f;

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            Primary != null
            && Primary.State == VespaHarpoonState.Impaled
            && sim.GetUnit(Primary.ImpaledTargetId) is Unit victim
            && sim.CanHitEnemy(caster, victim, isDirect: false)
            && Vector2.Distance(caster.Position, victim.Position) <= Primary.ReturnMaxRange;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Primary != null) return Primary.ActiveWindowFraction(sim, caster, out remainingSeconds);
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) =>
            Primary?.TriggerReturn(sim, caster, withDamage: true);
    }
}
