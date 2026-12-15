using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum VespaHarpoonState : byte
    {
        InHand = 0,
        FlyingOut = 1,
        Impaled = 2,
        ReturningWithDamage = 3,
        ReturningHarmless = 4,
        Planted = 5,
        DashingTo = 6,
    }

    /// <summary>
    /// Vespa R (vespa_t — Harpoon Impalement): 0.3s cast, 26s cooldown (16s with Gungnir mastery, -1s per target hit
    /// down to 12s total), LVL 1 fast projectile up to 1500. Without Gungnir mastery, hitting an enemy impales them
    /// for up to 5s (R2 rips it back). With Gungnir mastery, ground casts pierce all enemies and plant into the ground
    /// while unit-targeted casts home onto and impale the chosen enemy; both unlock R2 (piercing Tremor Burst return)
    /// and D (high-speed Tremor Burst dash to the harpoon, including mid-flight chase).
    /// </summary>
    public sealed partial class VespaT : Ability
    {
        public const string Name = "vespa_t";

        public int CombatLevel { get; set; } = 1;
        public float ProjectileRange { get; private set; } = 1500f;
        public float ProjectileSpeed { get; private set; } = 4200f;
        public float ProjectileRadius { get; private set; } = 90f;
        public float ImpaleDuration { get; private set; } = 5f;
        public float ReturnMaxRange { get; private set; } = 2000f;
        public float ReturnSpeed { get; private set; } = 6000f;
        public float ReturnRadius { get; private set; } = 100f;
        public float ThrowDamageMultiplier { get; private set; } = 2f;
        public float ReturnDamageMultiplier { get; private set; } = 2.3f;
        public int TremorStacks { get; private set; } = 1;
        public float GungnirCooldown { get; private set; } = VespaTalents.GungnirBaseCooldown;
        public float GungnirHitCooldownReduction { get; private set; } = VespaTalents.GungnirHitCooldownReduction;
        public float GungnirMinCooldown { get; private set; } = VespaTalents.GungnirMinCooldown;
        public VespaTReturn ReturnAbility { get; internal set; }
        public VespaTDash DashAbility { get; internal set; }

        public VespaHarpoonState State { get; private set; } = VespaHarpoonState.InHand;
        public int ActiveProjectileId { get; private set; } = -1;
        public int ImpaledTargetId { get; private set; } = -1;
        public float ImpaleRemaining { get; private set; }
        public Vector2 ImpaleDirection { get; private set; }
        public Vector2 PlantedPosition { get; private set; }
        public bool IsAnchoredOut => State == VespaHarpoonState.Impaled || State == VespaHarpoonState.Planted;
        public float GungnirCooldownReduced => gungnirCooldownReduced;
        bool returnHitDealt;
        bool throwHitDealt;
        float gungnirCooldownReduced;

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
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 1f),
                CastTime = Kv1.Float(values, "custom_cast_time", 0.3f),
                Cooldown = Kv1.Float(values, "custom_cooldown", 26f),
                ProjectileRange = Kv1.Float(values, "projectile_range", 1500f),
                ProjectileSpeed = Kv1.Float(values, "projectile_speed", 4200f),
                ProjectileRadius = Kv1.Float(values, "projectile_radius", 90f),
                ImpaleDuration = Kv1.Float(values, "impale_duration", 5f),
                ReturnMaxRange = Kv1.Float(values, "return_max_range", 2000f),
                ReturnSpeed = Kv1.Float(values, "return_speed", 6000f),
                ReturnRadius = Kv1.Float(values, "return_radius", 100f),
                ThrowDamageMultiplier = Kv1.Float(values, "throw_damage_multiplier", 2f),
                ReturnDamageMultiplier = Kv1.Float(values, "return_damage_multiplier", 2.3f),
                TremorStacks = (int)Kv1.Float(values, "tremor_stacks", 1f),
                GungnirCooldown = Kv1.Float(values, "gungnir_cooldown", VespaTalents.GungnirBaseCooldown),
                GungnirHitCooldownReduction = Kv1.Float(values, "gungnir_hit_cd_reduction", VespaTalents.GungnirHitCooldownReduction),
                GungnirMinCooldown = Kv1.Float(values, "gungnir_min_cooldown", VespaTalents.GungnirMinCooldown),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public int EffectiveCastDefenseLevel(Unit caster) =>
            VespaTalents.HasInstinct(caster)
                ? Simulation.BoostDefenseLevel(caster, VespaTalents.InstinctR1ShieldLevel + (ShinModifier.Of(caster)?.EffectiveShieldLevelBonus ?? 0))
                : 0;
        public override float EffectiveCooldown(Unit caster) => (VespaTalents.HasGungnirMastery(caster) ? GungnirCooldown : Cooldown) * (caster?.CooldownMultiplier ?? 1f);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => ProjectileRange;
        public override bool AimOnHudClick => true;
        public override bool AllowsOptionalUnitTarget(Unit caster) => VespaTalents.HasGungnirMastery(caster);
        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
            target.Unit == null || (sim != null && caster != null && VespaTalents.HasGungnirMastery(caster)
                && target.Unit.Team != caster.Team && sim.CanHitEnemy(caster, target.Unit, isDirect: true));

        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster)
        {
            gungnirCooldownReduced = 0f;
            CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
        }

        protected internal override void ApplyInterruptCooldown(Simulation sim, Unit caster, bool startCooldown, bool beforeCastStart = false)
        {
            if (startCooldown)
            {
                gungnirCooldownReduced = 0f;
                CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
            }
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) => State == VespaHarpoonState.InHand;

        protected internal override Ability ActiveForm(Simulation sim, Unit caster) =>
            IsAnchoredOut && ReturnAbility != null ? ReturnAbility : this;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (IsAnchoredOut && ImpaleDuration > 0f)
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

        internal void OnGungnirHitCooldownReduction(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null || !VespaTalents.HasGungnirMastery(caster)) return;
            if (CooldownRemaining <= 0f || GungnirHitCooldownReduction <= 0f) return;
            float maxReduction = Math.Max(0f, EffectiveCooldown(caster) - GungnirMinCooldown);
            float room = maxReduction - gungnirCooldownReduced;
            if (room <= 1e-4f) return;
            float delta = Math.Min(GungnirHitCooldownReduction, room);
            gungnirCooldownReduced += delta;
            CooldownRemaining = Math.Max(0f, CooldownRemaining - delta);
        }

        internal float ResolveReturnHitMultiplier(Simulation sim, Unit attacker, Unit target, out int tremorToApply)
        {
            tremorToApply = TremorStacks + (VespaTalents.HasHarpoonOfReverberation(attacker) ? VespaTalents.HarpoonReverbBonusTremor : 0);
            float totalMult = ReturnDamageMultiplier;
            if (VespaTalents.HasRelic(attacker))
            {
                var tremorHost = sim != null ? sim.HealthPoolUnit(target) : target;
                int preStacks = TremorModifier.Of(tremorHost)?.Stacks ?? 0;
                int addedStacks = attacker != null && attacker.ArePassivesDisabled ? 0 : tremorToApply;
                int maxStacks = VespaD.Of(attacker)?.MaxTremorStacks ?? 10;
                int burstStacks = Math.Min(maxStacks, preStacks + addedStacks);
                if (burstStacks > 0)
                    totalMult += burstStacks * VespaTalents.RelicAgiPerTremor;
            }
            return totalMult;
        }

        internal void ImpaleFromExternal(Simulation sim, Unit caster, Unit target, Vector2 direction)
        {
            if (sim == null || caster == null || target == null || !target.IsTargetable) return;
            if (FindActiveProjectile(sim) is Projectile active)
                sim.DestroyProjectile(active, silent: true);
            State = VespaHarpoonState.Impaled;
            ActiveProjectileId = -1;
            ImpaledTargetId = target.Id;
            ImpaleRemaining = ImpaleDuration;
            ImpaleDirection = direction.LengthSquared() > 1e-6f ? Vector2.Normalize(direction) : Simulation.SafeForward(caster);
            PlantedPosition = default;
            returnHitDealt = false;
            throwHitDealt = false;
        }

        public bool TryGetAnchorPosition(Simulation sim, out Vector2 position, out Unit victim)
        {
            if (State == VespaHarpoonState.Impaled)
            {
                victim = sim.GetUnit(ImpaledTargetId);
                if (victim != null && victim.IsAlive
                    && (victim.Kind != UnitKind.Master || victim.MasterState == MasterState.Active || victim.MasterState == MasterState.LenLastStand))
                {
                    position = victim.Position;
                    return true;
                }
            }
            else if (State == VespaHarpoonState.Planted)
            {
                victim = null;
                position = PlantedPosition;
                return true;
            }
            victim = null;
            position = default;
            return false;
        }

        internal bool CanActivateReturn(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null || !TryGetAnchorPosition(sim, out var pos, out var victim))
                return false;
            if (State == VespaHarpoonState.Impaled && !sim.CanHitEnemy(caster, victim, isDirect: false))
                return false;
            return Vector2.Distance(caster.Position, pos) <= ReturnMaxRange;
        }

        internal bool CanOfferDash(Simulation sim) =>
            IsAnchoredOut
            || (State == VespaHarpoonState.FlyingOut && FindActiveProjectile(sim) is Projectile proj && !proj.Parried);

        internal bool CanDashTo(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null) return false;
            if (State == VespaHarpoonState.FlyingOut)
                return FindActiveProjectile(sim) is Projectile proj && !proj.Parried
                    && Vector2.Distance(caster.Position, proj.Position) <= ReturnMaxRange;
            return CanActivateReturn(sim, caster);
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var aim = caster.CastTarget.Unit is Unit u && u.IsAlive ? u.Position : caster.CastTarget.Point;
            var dir = Simulation.SafeDirection(caster.Position, aim, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            int shieldLevel = EffectiveCastDefenseLevel(caster);
            if (shieldLevel > 0)
                sim.ApplyDefense(caster, caster, shieldLevel, CastTimeFor(caster), 360f, ParryKind.None, source: this);
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster) => sim.RemoveDefense(caster, this);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            sim.RemoveDefense(caster, this);
            VespaE.ResetCooldown(caster);
            bool gungnir = VespaTalents.HasGungnirMastery(caster);
            Unit trackedTarget = gungnir && target.Unit != null && sim.CanHitEnemy(caster, target.Unit, isDirect: true)
                && Vector2.Distance(caster.Position, target.Unit.Position) <= ReturnMaxRange
                ? target.Unit : null;
            var aimPoint = trackedTarget != null ? trackedTarget.Position : target.Point;
            var dir = Simulation.SafeDirection(caster.Position, aimPoint, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);

            Projectile proj;
            if (trackedTarget != null)
            {
                var pp = ProjectileParams.Tracking(trackedTarget.Id, ProjectileRadius, EffectiveCombatLevel(caster), dieWithSource: false);
                proj = sim.LaunchTrackingProjectile(caster, this, trackedTarget, ProjectileSpeed, duration: 2.5f, pp, distance: ReturnMaxRange * 2f);
            }
            else
            {
                var pp = ProjectileParams.Linear(ProjectileRadius, EffectiveCombatLevel(caster), destroyOnHit: !gungnir, dieWithSource: false);
                float duration = ProjectileSpeed > 0f ? ProjectileRange / ProjectileSpeed + 0.2f : 1f;
                proj = sim.LaunchProjectile(caster, this, dir, ProjectileSpeed, ProjectileRange, duration, pp);
            }
            if (proj == null)
            {
                ResetToHand();
                return;
            }
            State = VespaHarpoonState.FlyingOut;
            ActiveProjectileId = proj.Id;
            ImpaledTargetId = -1;
            ImpaleRemaining = 0f;
            ImpaleDirection = dir;
            PlantedPosition = default;
            returnHitDealt = false;
            throwHitDealt = false;
        }

        bool IsOutgoingProjectile(Projectile projectile) =>
            projectile != null && projectile.Id == ActiveProjectileId
            && (State == VespaHarpoonState.FlyingOut || State == VespaHarpoonState.DashingTo);

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (projectile == null || projectile.Id != ActiveProjectileId) return 0f;
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            if (IsOutgoingProjectile(projectile))
                return sim.EstimateHitDamage(attacker, target, source.Agility * ThrowDamageMultiplier, magical: true);
            if (State == VespaHarpoonState.ReturningWithDamage)
            {
                float mult = !projectile.Parried && VespaTalents.HasGungnirMastery(attacker)
                    ? ResolveReturnHitMultiplier(sim, attacker, target, out _)
                    : ReturnDamageMultiplier;
                return sim.EstimateHitDamage(attacker, target, source.Agility * mult, magical: true);
            }
            return 0f;
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (projectile.Id != ActiveProjectileId) return;

            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            if (IsOutgoingProjectile(projectile))
            {
                float raw = source.Agility * ThrowDamageMultiplier;
                float dealt = sim.ApplyMagicalDamage(attacker, target, raw);
                if (sim.WasHitCountered(attacker, target, dealt)) return;
                if (!throwHitDealt && !projectile.Parried && VespaF.HitDealtSkillDamage(sim, attacker, target, dealt, raw))
                {
                    throwHitDealt = true;
                    VespaF.OnSkillDamageDealt(attacker);
                }
                int tremorToApply = TremorStacks + (VespaTalents.HasHarpoonOfReverberation(attacker) ? VespaTalents.HarpoonReverbBonusTremor : 0);
                VespaD.ApplyTremor(sim, attacker, target, tremorToApply);
                VespaD.TriggerTremorBurst(sim, attacker, target);
                bool gungnir = !projectile.Parried && VespaTalents.HasGungnirMastery(source);
                if (gungnir)
                    OnGungnirHitCooldownReduction(sim, source);

                bool isTrackingThrow = projectile.TargetUnitId >= 0;
                if (gungnir && !isTrackingThrow)
                    return;

                if (!projectile.Parried && target.IsTargetable)
                {
                    if (State == VespaHarpoonState.DashingTo)
                    {
                        ImpaledTargetId = target.Id;
                        ImpaleDirection = projectile.Direction;
                        ActiveProjectileId = -1;
                        if (source?.Dash is DashState dash && IsOwnHarpoonDash(source, dash))
                        {
                            float overshoot = DashAbility?.ImpaledOvershoot ?? 200f;
                            var passDir = Simulation.SafeDirection(source.Position, target.Position, projectile.Direction, out _);
                            dash.TargetUnitId = -1;
                            dash.TargetStopDistance = 0f;
                            dash.Destination = target.Position + passDir * overshoot;
                            if (DashAbility != null) dash.Speed = Math.Max(100f, DashAbility.DashSpeed);
                        }
                        return;
                    }
                    State = VespaHarpoonState.Impaled;
                    ImpaledTargetId = target.Id;
                    ImpaleRemaining = ImpaleDuration;
                    ImpaleDirection = projectile.Direction;
                    ActiveProjectileId = -1;
                    return;
                }

                if (State == VespaHarpoonState.DashingTo)
                {
                    ActiveProjectileId = -1;
                    PlantedPosition = SettlePlantPosition(sim, source, projectile.Position);
                    if (source?.Dash is DashState dash && IsOwnHarpoonDash(source, dash))
                    {
                        dash.TargetUnitId = -1;
                        dash.Destination = PlantedPosition;
                        if (DashAbility != null) dash.Speed = Math.Max(100f, DashAbility.DashSpeed);
                    }
                    return;
                }
                ResetToHand();
            }
            else if (State == VespaHarpoonState.ReturningWithDamage)
            {
                bool gungnir = !projectile.Parried && VespaTalents.HasGungnirMastery(attacker);
                int tremorToApply = TremorStacks;
                float mult = gungnir ? ResolveReturnHitMultiplier(sim, attacker, target, out tremorToApply) : ReturnDamageMultiplier;
                float raw = source.Agility * mult;
                float dealt = sim.ApplyMagicalDamage(attacker, target, raw);
                if (sim.WasHitCountered(attacker, target, dealt)) return;
                if (!returnHitDealt && !projectile.Parried && VespaF.HitDealtSkillDamage(sim, attacker, target, dealt, raw))
                {
                    returnHitDealt = true;
                    VespaF.OnSkillDamageDealt(attacker);
                }
                VespaD.ApplyTremor(sim, attacker, target, tremorToApply);
                if (gungnir)
                {
                    VespaD.TriggerTremorBurst(sim, attacker, target);
                    OnGungnirHitCooldownReduction(sim, source);
                }
            }
        }

        static Vector2 SettlePlantPosition(Simulation sim, Unit source, Vector2 rawPos)
        {
            if (sim?.Nav != null && sim.Nav.IsLoaded && source != null)
            {
                sim.Nav.ResolveZoneAndComponent(source.Position, out byte zone, out _);
                return sim.SettleOnNav(rawPos, zone);
            }
            return rawPos;
        }

        bool IsOwnHarpoonDash(Unit caster, DashState dash) =>
            dash != null && DashAbility != null
            && dash.AbilityIndex >= 0 && dash.AbilityIndex < caster.Abilities.Count
            && caster.Abilities[dash.AbilityIndex] == DashAbility;

        protected internal override void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason)
        {
            if (projectile.Id != ActiveProjectileId) return;
            if (State == VespaHarpoonState.DashingTo)
            {
                var endPos = SettlePlantPosition(sim, source, projectile.Position);
                ActiveProjectileId = -1;
                ImpaledTargetId = -1;
                PlantedPosition = endPos;
                ImpaleDirection = projectile.Direction;
                if (source?.Dash is DashState dash && IsOwnHarpoonDash(source, dash))
                {
                    dash.TargetUnitId = -1;
                    dash.Destination = endPos;
                    if (DashAbility != null) dash.Speed = Math.Max(100f, DashAbility.DashSpeed);
                }
                return;
            }
            if (State == VespaHarpoonState.FlyingOut && !projectile.Parried
                && (reason == ProjectileEnd.Distance || reason == ProjectileEnd.Duration)
                && source != null && source.IsAlive && VespaTalents.HasGungnirMastery(source))
            {
                State = VespaHarpoonState.Planted;
                ActiveProjectileId = -1;
                ImpaledTargetId = -1;
                PlantedPosition = SettlePlantPosition(sim, source, projectile.Position);
                ImpaleRemaining = ImpaleDuration;
                ImpaleDirection = projectile.Direction;
                return;
            }
            ResetToHand();
        }

        internal void ApplyDirectReturnHit(Simulation sim, Unit caster, Unit victim, int attackLevel, bool recordCdReduction, ref bool fReducedFlag)
        {
            if (victim == null || !sim.CanHitEnemy(caster, victim, isDirect: false)) return;
            var seen = sim.SeenPosition(caster, victim);
            var strikeDir = Simulation.SafeDirection(caster.Position, seen, Simulation.SafeForward(caster), out _);
            float totalMult = ResolveReturnHitMultiplier(sim, caster, victim, out int tremorToApply);
            float raw = caster.Agility * totalMult;
            var def = sim.ResolveDefense(victim, attackLevel, strikeDir, caster.Position, canParry: false, out _, seen,
                blockedDamage: sim.EstimateHitDamage(caster, victim, raw, magical: true), attacker: caster);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried) return;

            float dealt = sim.ApplyMagicalDamage(caster, victim, raw);
            if (sim.WasHitCountered(caster, victim, dealt)) return;
            if (!fReducedFlag && VespaF.HitDealtSkillDamage(sim, caster, victim, dealt, raw))
            {
                fReducedFlag = true;
                VespaF.OnSkillDamageDealt(caster);
            }
            VespaD.ApplyTremor(sim, caster, victim, tremorToApply);
            VespaD.TriggerTremorBurst(sim, caster, victim);
            if (recordCdReduction)
                OnGungnirHitCooldownReduction(sim, caster);
        }

        internal void TriggerReturn(Simulation sim, Unit caster, bool withDamage)
        {
            Unit victim = null;
            Vector2 origin;
            if (ImpaledTargetId >= 0)
            {
                victim = sim.GetUnit(ImpaledTargetId);
                if (victim == null)
                {
                    ResetToHand();
                    return;
                }
                origin = victim.Position;
            }
            else if (State == VespaHarpoonState.Planted || State == VespaHarpoonState.DashingTo)
            {
                origin = PlantedPosition;
            }
            else
            {
                ResetToHand();
                return;
            }

            returnHitDealt = false;
            bool gungnir = VespaTalents.HasGungnirMastery(caster);
            int level = EffectiveCombatLevel(caster);
            if (withDamage && victim != null)
                ApplyDirectReturnHit(sim, caster, victim, level, recordCdReduction: gungnir, ref returnHitDealt);

            var dir = Simulation.SafeDirection(origin, caster.Position, -ImpaleDirection, out double dist);
            if (dist <= 48f)
            {
                if (withDamage && victim == null && gungnir)
                {
                    float hitDist = ReturnRadius + Simulation.HullRadius;
                    float hitDistSq = hitDist * hitDist;
                    for (int i = 0; i < sim.Units.Count; i++)
                    {
                        var u = sim.Units[i];
                        if (!sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                        if (Vector2.DistanceSquared(origin, sim.SeenPosition(caster, u)) <= hitDistSq)
                            ApplyDirectReturnHit(sim, caster, u, level, recordCdReduction: true, ref returnHitDealt);
                    }
                }
                ResetToHand();
                return;
            }

            var pp = withDamage
                ? ProjectileParams.Linear(ReturnRadius, level, destroyOnHit: false, dieWithSource: false)
                : ProjectileParams.Marker;
            var proj = sim.LaunchProjectile(caster, this, dir, ReturnSpeed, Math.Max(ReturnMaxRange * 2.5f, (float)dist + 100f), 4.0f, pp, origin: origin);
            if (withDamage && victim != null)
            {
                proj.hitTimes[victim.Id] = 0f;
                if (sim.GetSharedHealthPartner(victim) is Unit sharedPartner)
                    proj.hitTimes[sharedPartner.Id] = 0f;
            }

            State = withDamage ? VespaHarpoonState.ReturningWithDamage : VespaHarpoonState.ReturningHarmless;
            ActiveProjectileId = proj.Id;
            ImpaledTargetId = -1;
            PlantedPosition = default;
            ImpaleRemaining = 0f;
        }
    }
}
