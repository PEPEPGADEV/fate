using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class VespaT
    {
        internal void BeginDashTo(Simulation sim, Unit caster, VespaTDash dashAbility)
        {
            if (State == VespaHarpoonState.FlyingOut && FindActiveProjectile(sim) is Projectile proj && !proj.Parried)
            {
                var tracked = proj.TargetUnitId >= 0 ? sim.GetUnit(proj.TargetUnitId) : null;
                Vector2 initialDest;
                if (tracked != null && tracked.IsAlive)
                {
                    var passDir = Simulation.SafeDirection(caster.Position, tracked.Position, proj.Direction, out _);
                    initialDest = tracked.Position + passDir * dashAbility.ImpaledOvershoot;
                }
                else
                {
                    initialDest = proj.Position + proj.Direction * Math.Max(150f, proj.Distance - proj.Traveled);
                }
                var dir = Simulation.SafeDirection(caster.Position, initialDest, proj.Direction, out _);
                State = VespaHarpoonState.DashingTo;
                ImpaleRemaining = 0f;
                returnHitDealt = false;
                Simulation.Face(caster, dir, instant: true);
                float speed = Math.Max(100f, dashAbility.DashSpeed);
                var dp = new DashParams
                {
                    Duration = 2.5f,
                    HitRadius = dashAbility.HitRadius,
                    ForwardRadius = -1f,
                    CollisionRadius = dashAbility.CollisionRadius,
                    Level = dashAbility.EffectiveCombatLevel(caster),
                    StopOnHit = false,
                    TerrainMode = DashTerrainMode.PassThroughAndSettle,
                };
                caster.Knockback = null;
                sim.StartDash(caster, dashAbility, initialDest, speed, dp);
                return;
            }

            if (!TryGetAnchorPosition(sim, out var anchorPos, out var victim))
            {
                ResetToHand();
                return;
            }

            var anchorDir = Simulation.SafeDirection(caster.Position, anchorPos, Simulation.SafeForward(caster), out double dist);
            State = VespaHarpoonState.DashingTo;
            ActiveProjectileId = -1;
            ImpaleRemaining = 0f;
            returnHitDealt = false;

            if (victim == null && dist <= 48f)
            {
                int level = dashAbility.EffectiveCombatLevel(caster);
                float hitDist = dashAbility.HitRadius + Simulation.HullRadius;
                float hitDistSq = hitDist * hitDist;
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var u = sim.Units[i];
                    if (!sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                    if (Vector2.DistanceSquared(anchorPos, sim.SeenPosition(caster, u)) <= hitDistSq)
                        ApplyDirectReturnHit(sim, caster, u, level, recordCdReduction: true, ref returnHitDealt);
                }
                ResetToHand();
                return;
            }

            float overshoot = victim != null ? dashAbility.ImpaledOvershoot : 0f;
            var dest = victim != null ? anchorPos + anchorDir * overshoot : anchorPos;
            float totalDist = (float)dist + overshoot;

            Simulation.Face(caster, anchorDir, instant: true);
            float dashSpeed = Math.Max(100f, dashAbility.DashSpeed);
            var anchorDp = new DashParams
            {
                Duration = totalDist / dashSpeed + 0.35f,
                HitRadius = dashAbility.HitRadius,
                ForwardRadius = -1f,
                CollisionRadius = dashAbility.CollisionRadius,
                Level = dashAbility.EffectiveCombatLevel(caster),
                StopOnHit = false,
                TerrainMode = DashTerrainMode.PassThroughAndSettle,
            };
            caster.Knockback = null;
            sim.StartDash(caster, dashAbility, dest, dashSpeed, anchorDp);
        }

        internal void OnDashToFinished(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (State != VespaHarpoonState.DashingTo) return;
            if (ActiveProjectileId >= 0)
            {
                if (FindActiveProjectile(sim) != null)
                {
                    State = VespaHarpoonState.FlyingOut;
                    return;
                }
                ActiveProjectileId = -1;
            }
            if ((reason == DashEnd.Completed || reason == DashEnd.Duration) && caster.IsAlive && !caster.IsStunned)
            {
                if (ImpaledTargetId >= 0 && sim.GetUnit(ImpaledTargetId) is Unit victim)
                {
                    if (dash != null && !dash.Parried && !dash.hitIds.Contains(ImpaledTargetId)
                        && sim.CanHitEnemy(caster, victim, isDirect: false))
                    {
                        float reach = dash.Params.HitRadius + Simulation.HullRadius + 48f;
                        if (Vector2.DistanceSquared(caster.Position, sim.SeenPosition(caster, victim)) <= reach * reach)
                        {
                            bool fReduced = dash.DealtSkillDamage;
                            ApplyDirectReturnHit(sim, caster, victim, dash.Params.Level, recordCdReduction: true, ref fReduced);
                            dash.DealtSkillDamage = fReduced;
                        }
                    }
                    if (victim.IsAlive)
                        Simulation.Face(caster, victim.Position - caster.Position, instant: true);
                }
                ResetToHand();
                return;
            }
            TriggerReturn(sim, caster, withDamage: false);
        }

        internal void SyncGungnirTalent(Simulation sim, Unit caster, bool justUnlocked)
        {
            if (justUnlocked && CooldownRemaining > EffectiveCooldown(caster))
                CooldownRemaining = EffectiveCooldown(caster);
            if (!VespaTalents.HasGungnirMastery(caster))
            {
                gungnirCooldownReduced = 0f;
                if (State == VespaHarpoonState.Planted || State == VespaHarpoonState.DashingTo)
                    ClearHarpoon(sim);
            }
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (caster.Casting == this)
            {
                int castShieldLevel = EffectiveCastDefenseLevel(caster);
                if (castShieldLevel > 0)
                    sim.SyncAbilityDefense(caster, this, castShieldLevel, 360f);
            }
            if (CooldownRemaining <= 0f && gungnirCooldownReduced > 0f)
                gungnirCooldownReduced = 0f;

            if (State == VespaHarpoonState.Impaled)
            {
                ImpaleRemaining -= dt;
                var victim = sim.GetUnit(ImpaledTargetId);
                if (victim == null || !victim.IsAlive
                    || (victim.Kind == UnitKind.Master && victim.MasterState != MasterState.Active && victim.MasterState != MasterState.LenLastStand))
                {
                    ResetToHand();
                    return;
                }
                if (ImpaleRemaining <= 1e-4f)
                    TriggerReturn(sim, caster, withDamage: false);
                return;
            }

            if (State == VespaHarpoonState.Planted)
            {
                ImpaleRemaining -= dt;
                if (ImpaleRemaining <= 1e-4f)
                    TriggerReturn(sim, caster, withDamage: false);
                return;
            }

            if (State == VespaHarpoonState.DashingTo)
            {
                if (!IsOwnHarpoonDash(caster, caster.Dash))
                {
                    if (ActiveProjectileId >= 0 && FindActiveProjectile(sim) != null)
                        State = VespaHarpoonState.FlyingOut;
                    else
                        TriggerReturn(sim, caster, withDamage: false);
                    return;
                }
                if (ActiveProjectileId >= 0)
                {
                    var active = FindActiveProjectile(sim);
                    if (active == null || active.Parried)
                    {
                        ActiveProjectileId = -1;
                        if (DashAbility != null) caster.Dash.Speed = Math.Max(100f, DashAbility.DashSpeed);
                        return;
                    }
                    float maxSpeed = DashAbility != null ? Math.Max(100f, DashAbility.DashSpeed) : 5500f;
                    if (active.TargetUnitId >= 0 && sim.GetUnit(active.TargetUnitId) is Unit trackTarget && trackTarget.IsAlive)
                    {
                        float overshoot = DashAbility?.ImpaledOvershoot ?? 200f;
                        var passDir = Simulation.SafeDirection(caster.Position, trackTarget.Position, active.Direction, out _);
                        caster.Dash.TargetUnitId = -1;
                        caster.Dash.TargetStopDistance = 0f;
                        caster.Dash.Destination = trackTarget.Position + passDir * overshoot;
                    }
                    else
                    {
                        caster.Dash.Destination = active.Position + active.Direction * Math.Max(150f, active.Distance - active.Traveled);
                    }
                    float along = Vector2.Dot(active.Position - caster.Position, active.Direction);
                    float projEffSpeed = active.CurrentSpeed * active.Clock.Scale;
                    caster.Dash.Speed = along <= 140f
                        ? Math.Max(200f, Math.Min(maxSpeed, projEffSpeed * (along <= 70f ? 0.75f : 0.98f)))
                        : maxSpeed;
                    Simulation.Face(caster, caster.Dash.Destination - caster.Position, instant: true);
                }
                else if (ImpaledTargetId >= 0 && !caster.Dash.hitIds.Contains(ImpaledTargetId)
                    && sim.GetUnit(ImpaledTargetId) is Unit victim && victim.IsAlive)
                {
                    var curDir = Simulation.SafeDirection(caster.Position, caster.Dash.Destination, Simulation.SafeForward(caster), out _);
                    if (Vector2.Dot(victim.Position - caster.Position, curDir) > 0f)
                    {
                        float overshoot = DashAbility?.ImpaledOvershoot ?? 200f;
                        var passDir = Simulation.SafeDirection(caster.Position, victim.Position, curDir, out _);
                        caster.Dash.Destination = victim.Position + passDir * overshoot;
                        Simulation.Face(caster, passDir, instant: true);
                    }
                }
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

        internal override void CancelActive(Simulation sim, Unit caster) => sim.RemoveDefense(caster, this);

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            sim.RemoveDefense(caster, this);
            ClearHarpoon(sim);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            sim.RemoveDefense(caster, this);
            ClearHarpoon(sim);
            gungnirCooldownReduced = 0f;
        }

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

        internal void ResetToHand()
        {
            State = VespaHarpoonState.InHand;
            ActiveProjectileId = -1;
            ImpaledTargetId = -1;
            ImpaleRemaining = 0f;
            ImpaleDirection = default;
            PlantedPosition = default;
            returnHitDealt = false;
            throwHitDealt = false;
        }

        internal override bool HasSnapshotState =>
            State != VespaHarpoonState.InHand || ActiveProjectileId >= 0 || ImpaledTargetId >= 0
            || ImpaleRemaining > 0f || ImpaleDirection != default || PlantedPosition != default
            || returnHitDealt || throwHitDealt || gungnirCooldownReduced > 0f;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)State);
            w.Write(ActiveProjectileId);
            w.Write(ImpaledTargetId);
            w.Write(ImpaleRemaining);
            w.Write(ImpaleDirection.X);
            w.Write(ImpaleDirection.Y);
            w.Write(PlantedPosition.X);
            w.Write(PlantedPosition.Y);
            w.Write(returnHitDealt);
            w.Write(throwHitDealt);
            w.Write(gungnirCooldownReduced);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte stateByte = r.ReadByte();
            ActiveProjectileId = r.ReadInt32();
            ImpaledTargetId = r.ReadInt32();
            ImpaleRemaining = r.ReadSingle();
            float dx = r.ReadSingle();
            float dy = r.ReadSingle();
            float px = r.ReadSingle();
            float py = r.ReadSingle();
            returnHitDealt = r.ReadBoolean();
            throwHitDealt = r.ReadBoolean();
            gungnirCooldownReduced = r.ReadSingle();
            if (stateByte > (byte)VespaHarpoonState.DashingTo
                || ActiveProjectileId < -1
                || ImpaledTargetId < -1 || (ImpaledTargetId >= 0 && sim.GetUnit(ImpaledTargetId) == null)
                || !(ImpaleRemaining >= 0f && ImpaleRemaining <= 60f)
                || !float.IsFinite(dx) || !float.IsFinite(dy)
                || !float.IsFinite(px) || !float.IsFinite(py)
                || !(gungnirCooldownReduced >= 0f && gungnirCooldownReduced <= 60f))
                throw new InvalidDataException("Bad VespaT state.");
            State = (VespaHarpoonState)stateByte;
            var v = new Vector2(dx, dy);
            ImpaleDirection = v.LengthSquared() > 1e-6f ? Vector2.Normalize(v) : default;
            PlantedPosition = new Vector2(px, py);
        }

        internal override void ResetSnapshotState()
        {
            ResetToHand();
            gungnirCooldownReduced = 0f;
        }
    }

    /// <summary>
    /// Vespa R2 (vespa_t_return): instant recast while harpoon is impaled or planted within 2000 units.
    /// Rips/recalls the harpoon back to Vespa, damaging all enemies in line (and triggering Tremor Burst
    /// + R talent bonuses on every enemy hit when Gungnir mastery is learned).
    /// </summary>
    public sealed class VespaTReturn : Ability
    {
        public const string Name = "vespa_t_return";

        public int CombatLevel { get; set; } = 1;
        public VespaT Primary { get; internal set; }

        public static VespaTReturn FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new VespaTReturn
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 1f),
                CastTime = Kv1.Float(values, "custom_cast_time"),
                Cooldown = Kv1.Float(values, "custom_cooldown"),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => Primary?.ReturnMaxRange ?? 2000f;

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            Primary != null && Primary.CanActivateReturn(sim, caster);

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Primary != null) return Primary.ActiveWindowFraction(sim, caster, out remainingSeconds);
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) =>
            Primary?.TriggerReturn(sim, caster, withDamage: true);
    }

    /// <summary>
    /// Vespa Gungnir mastery D active cast (vespa_t_dash): replaces D while the harpoon is flying out,
    /// planted in the ground, or impaled in an enemy within 2000 units. Vespa dashes rapidly to the harpoon
    /// over terrain, slicing all enemies along the path for Return damage + all R talent bonuses + Tremor Burst
    /// and reclaiming the harpoon.
    /// </summary>
    public sealed class VespaTDash : Ability
    {
        public const string Name = "vespa_t_dash";

        public int CombatLevel { get; set; } = 1;
        public float DashSpeed { get; private set; } = 5500f;
        public float HitRadius { get; private set; } = 120f;
        public float CollisionRadius { get; private set; } = 100f;
        public float ImpaledOvershoot { get; private set; } = 200f;
        public VespaT Primary { get; internal set; }

        public static VespaTDash Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.Vespa && unit.Abilities.Count > 12 && unit.Abilities[12] is VespaTDash td)
                return td;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is VespaTDash found) return found;
            return null;
        }

        public static VespaTDash FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new VespaTDash
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 1f),
                CastTime = Kv1.Float(values, "custom_cast_time"),
                Cooldown = Kv1.Float(values, "custom_cooldown"),
                DashSpeed = Kv1.Float(values, "dash_speed", 5500f),
                HitRadius = Kv1.Float(values, "hit_radius", 120f),
                CollisionRadius = Kv1.Float(values, "collision_radius", 100f),
                ImpaledOvershoot = Kv1.Float(values, "impaled_overshoot", 200f),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => Primary?.ReturnMaxRange ?? 2000f;

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            Primary != null && VespaTalents.HasGungnirMastery(caster) && Primary.CanDashTo(sim, caster);

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Primary != null) return Primary.ActiveWindowFraction(sim, caster, out remainingSeconds);
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) =>
            Primary?.BeginDashTo(sim, caster, this);

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target)
        {
            if (Primary == null) return 0f;
            float mult = Primary.ResolveReturnHitMultiplier(sim, caster, target, out _);
            return sim.EstimateHitDamage(caster, target, caster.Agility * mult, magical: true);
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (Primary == null) return;
            float mult = Primary.ResolveReturnHitMultiplier(sim, caster, target, out int tremorToApply);
            float raw = caster.Agility * mult;
            float dealt = sim.ApplyMagicalDamage(caster, target, raw);
            if (sim.WasHitCountered(caster, target, dealt)) return;
            bool parried = caster.Dash != null && caster.Dash.Parried;
            if (!parried && caster.Dash != null && !caster.Dash.DealtSkillDamage
                && VespaF.HitDealtSkillDamage(sim, caster, target, dealt, raw))
            {
                caster.Dash.DealtSkillDamage = true;
                VespaF.OnSkillDamageDealt(caster);
            }
            VespaD.ApplyTremor(sim, caster, target, tremorToApply);
            VespaD.TriggerTremorBurst(sim, caster, target);
            if (!parried)
                Primary.OnGungnirHitCooldownReduction(sim, caster);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason) =>
            Primary?.OnDashToFinished(sim, caster, dash, reason);
    }
}
