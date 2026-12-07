using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Vespa E (vespa_e — Flashburst Blade): 0.1s castpoint, 7s cooldown (reset whenever Vespa executes Q/Q2/W/R).
    /// Strikes a 220-degree wide frontal arc (360 radius, LVL 0, magical damage + Tremor), nudges Vespa slightly
    /// forward (90 units), and grants 1 Yellow Harpoon stack (3s, refreshed on stack gain). At 3 stacks, swaps to
    /// Yellow Apic Stinger.
    /// </summary>
    public sealed class VespaE : Ability
    {
        public const string Name = "vespa_e";

        public int CombatLevel { get; set; } = 0;
        public float HitRadius { get; private set; } = 360f;
        public float HitAngle { get; private set; } = 220f;
        public float ForwardStep { get; private set; } = 90f;
        public float ForwardStepDuration { get; private set; } = 0.08f;
        public float DamageMultiplier { get; private set; } = 1.35f;
        public float HarpoonStackDuration { get; private set; } = 3f;
        public int HarpoonMaxStacks { get; private set; } = 3;
        public int TremorStacks { get; private set; } = 1;
        public int HwandoCombatLevel { get; private set; } = VespaTalents.HwandoECombatLevel;
        public float HwandoCastTime { get; private set; } = VespaTalents.HwandoECastTime;
        public float HwandoCooldown { get; private set; } = VespaTalents.HwandoECooldown;
        public float HwandoDamageMultiplier { get; private set; } = VespaTalents.HwandoEDamageMultiplier;
        public float HwandoWaveRange { get; private set; } = VespaTalents.HwandoEWaveRange;
        public float HwandoWaveSpeed { get; private set; } = VespaTalents.HwandoEWaveSpeed;
        public float HwandoWaveRadius { get; private set; } = VespaTalents.HwandoEWaveRadius;
        public int HwandoTremorStacks { get; private set; } = VespaTalents.HwandoETremorStacks;
        public float HwandoMeleeStun { get; private set; } = VespaTalents.HwandoEMeleeStun;
        public float HwandoMeleeKnockback { get; private set; } = VespaTalents.HwandoEMeleeKnockback;
        public float HwandoMeleeKnockbackDuration { get; private set; } = VespaTalents.HwandoEMeleeKnockbackDuration;
        public VespaEStinger Stinger { get; internal set; }

        public int HarpoonStacks { get; private set; }
        public float HarpoonStacksRemaining { get; private set; }
        int lastWaveReducedProjId = -1;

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
            if (VespaTalents.HasHwando(caster)) return;
            if (Of(caster) is VespaE e)
                e.CooldownRemaining = 0f;
        }

        public static VespaE FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new VespaE
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 0f),
                CastTime = Kv1.Float(values, "custom_cast_time", 0.1f),
                Cooldown = Kv1.Float(values, "custom_cooldown"),
                HitRadius = Kv1.Float(values, "hit_radius", 360f),
                HitAngle = Kv1.Float(values, "hit_angle", 220f),
                ForwardStep = Kv1.Float(values, "forward_step", 90f),
                ForwardStepDuration = Kv1.Float(values, "forward_step_duration", 0.08f),
                DamageMultiplier = Kv1.Float(values, "damage_multiplier", 1.35f),
                HarpoonStackDuration = Kv1.Float(values, "harpoon_stack_duration", 3f),
                HarpoonMaxStacks = Math.Max(1, (int)Kv1.Float(values, "harpoon_max_stacks", 3f)),
                TremorStacks = (int)Kv1.Float(values, "tremor_stacks", 1f),
                HwandoCombatLevel = Math.Max(1, (int)Kv1.Float(values, "hwando_combat_level", VespaTalents.HwandoECombatLevel)),
                HwandoCastTime = Math.Max(0.05f, Kv1.Float(values, "hwando_cast_time", VespaTalents.HwandoECastTime)),
                HwandoCooldown = Math.Max(0f, Kv1.Float(values, "hwando_cooldown", VespaTalents.HwandoECooldown)),
                HwandoDamageMultiplier = Math.Max(0f, Kv1.Float(values, "hwando_damage_multiplier", VespaTalents.HwandoEDamageMultiplier)),
                HwandoWaveRange = Math.Max(100f, Kv1.Float(values, "hwando_wave_range", VespaTalents.HwandoEWaveRange)),
                HwandoWaveSpeed = Math.Max(100f, Kv1.Float(values, "hwando_wave_speed", VespaTalents.HwandoEWaveSpeed)),
                HwandoWaveRadius = Math.Max(20f, Kv1.Float(values, "hwando_wave_radius", VespaTalents.HwandoEWaveRadius)),
                HwandoTremorStacks = Math.Max(1, (int)Kv1.Float(values, "hwando_tremor_stacks", VespaTalents.HwandoETremorStacks)),
                HwandoMeleeStun = Math.Max(0f, Kv1.Float(values, "hwando_melee_stun", VespaTalents.HwandoEMeleeStun)),
                HwandoMeleeKnockback = Math.Max(0f, Kv1.Float(values, "hwando_melee_knockback", VespaTalents.HwandoEMeleeKnockback)),
                HwandoMeleeKnockbackDuration = Math.Max(0.01f, Kv1.Float(values, "hwando_melee_knockback_duration", VespaTalents.HwandoEMeleeKnockbackDuration)),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override bool HasCombatLevel => true;
        public override int EffectiveCombatLevel(Unit caster) =>
            VespaTalents.HasHwando(caster)
                ? Simulation.BoostCombatLevel(caster, HwandoCombatLevel)
                : Simulation.BoostWeakCombatLevel(caster, CombatLevel);
        public override float CastTimeFor(Unit caster) => VespaTalents.HasHwando(caster) ? HwandoCastTime : CastTime;
        protected override float MinCastTime => Math.Min(CastTime, HwandoCastTime);
        public override float EffectiveCooldown(Unit caster) => (VespaTalents.HasHwando(caster) ? HwandoCooldown : Cooldown) * (caster?.CooldownMultiplier ?? 1f);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => HitRadius;
        public override float RangeHintFor(Unit caster) => VespaTalents.HasHwando(caster) ? HwandoWaveRange : HitRadius;
        public override float AreaHint => HitRadius;
        public override float ConeAngleHintFor(Unit caster) => HitAngle;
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

            if (VespaTalents.HasHwando(caster))
            {
                // 1. Direct melee cleave slash (LVL 1) right in front of Vespa.
                float hwandoMinDot = MathF.Cos(HitAngle * MathF.PI / 360f);
                float meleeDamage = caster.Agility * DamageMultiplier;
                int hwandoLevel = EffectiveCombatLevel(caster);
                bool meleeDealtAny = false;
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var u = sim.Units[i];
                    if (!sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                    var seen = sim.SeenPosition(caster, u);
                    var offset = seen - caster.Position;
                    float dist = offset.Length();
                    if (dist > HitRadius) continue;
                    if (dist > 1e-4f && Vector2.Dot(dir, offset) < dist * hwandoMinDot - 1e-6f) continue;

                    var strikeDir = dist > 1e-4f ? offset / dist : dir;
                    var def = sim.ResolveDefense(u, hwandoLevel, strikeDir, caster.Position, canParry: false, out _, seen,
                        blockedDamage: sim.EstimateHitDamage(caster, u, meleeDamage, magical: true), attacker: caster);
                    if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                    float dealt = sim.ApplyMagicalDamage(caster, u, meleeDamage);
                    if (sim.WasHitCountered(caster, u, dealt))
                    {
                        if (!caster.IsAlive || Simulation.IsEffectivelyStunned(caster)) break;
                        continue;
                    }
                    if (!meleeDealtAny && VespaF.HitDealtSkillDamage(sim, caster, u, dealt, meleeDamage))
                        meleeDealtAny = true;
                    VespaD.ApplyTremor(sim, caster, u, TremorStacks);
                    if (u.IsAlive)
                    {
                        if (HwandoMeleeStun > 0f)
                            sim.ApplyModifier<StunModifier>(u, caster, HwandoMeleeStun, isDirect: false);
                        if (HwandoMeleeKnockback > 1e-3f && HwandoMeleeKnockbackDuration > 1e-4f)
                            sim.ApplyKnockback(u, caster, strikeDir, HwandoMeleeKnockback, HwandoMeleeKnockbackDuration, height: 0f, isDirect: false);
                    }
                }
                if (meleeDealtAny)
                    VespaF.OnSkillDamageDealt(caster);
                if (!caster.IsAlive || Simulation.IsEffectivelyStunned(caster))
                    return;

                // 2. Separate wide piercing slash wave projectile (LVL 1, 3.8x AGI, +3 Tremor) — can also hit enemies struck by the melee cleave.
                var pp = ProjectileParams.Linear(HwandoWaveRadius, hwandoLevel, destroyOnHit: false, dieWithSource: false);
                float duration = HwandoWaveSpeed > 0f ? HwandoWaveRange / HwandoWaveSpeed + 0.15f : 0.6f;
                var proj = sim.LaunchProjectile(caster, this, dir, HwandoWaveSpeed, HwandoWaveRange, duration, pp);
                if (meleeDealtAny && proj != null)
                    lastWaveReducedProjId = proj.Id;

                if (ForwardStep > 1e-3f && ForwardStepDuration > 1e-4f && caster.Knockback == null)
                    sim.ApplyKnockback(caster, caster, dir, ForwardStep, ForwardStepDuration, height: 0f, isDirect: false);

                HarpoonStacks = HarpoonMaxStacks;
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
                return;
            }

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
                    blockedDamage: sim.EstimateHitDamage(caster, u, damage, magical: true), attacker: caster, zeroLevelBlocked: true);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                float dealt = sim.ApplyMagicalDamage(caster, u, damage);
                if (sim.WasHitCountered(caster, u, dealt))
                {
                    if (!caster.IsAlive || Simulation.IsEffectivelyStunned(caster)) break;
                    continue;
                }
                if (!dealtAny && VespaF.HitDealtSkillDamage(sim, caster, u, dealt, damage))
                    dealtAny = true;
                VespaD.ApplyTremor(sim, caster, u, TremorStacks);
            }
            if (dealtAny)
                VespaF.OnSkillDamageDealt(caster);
            if (!caster.IsAlive || Simulation.IsEffectivelyStunned(caster))
                return;

            if (ForwardStep > 1e-3f && ForwardStepDuration > 1e-4f && caster.Knockback == null)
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

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            return sim.EstimateHitDamage(attacker, target, source.Agility * HwandoDamageMultiplier, magical: true);
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            float raw = source.Agility * HwandoDamageMultiplier;
            float dealt = sim.ApplyMagicalDamage(attacker, target, raw);
            if (!projectile.Parried && lastWaveReducedProjId != projectile.Id
                && VespaF.HitDealtSkillDamage(sim, attacker, target, dealt, raw))
            {
                lastWaveReducedProjId = projectile.Id;
                VespaF.OnSkillDamageDealt(attacker);
            }
            VespaD.ApplyTremor(sim, attacker, target, HwandoTremorStacks);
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
        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            ConsumeStacks(sim, caster);
            lastWaveReducedProjId = -1;
        }

        internal override bool HasSnapshotState => HarpoonStacks > 0 || HarpoonStacksRemaining > 0f || lastWaveReducedProjId >= 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(HarpoonStacks);
            w.Write(HarpoonStacksRemaining);
            w.Write(lastWaveReducedProjId);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            HarpoonStacks = r.ReadInt32();
            HarpoonStacksRemaining = r.ReadSingle();
            lastWaveReducedProjId = r.ReadInt32();
            if (HarpoonStacks < 0 || HarpoonStacks > HarpoonMaxStacks
                || !(HarpoonStacksRemaining >= 0f && HarpoonStacksRemaining <= 60f)
                || lastWaveReducedProjId < -1)
                throw new InvalidDataException("Bad VespaE state.");
        }

        internal override void ResetSnapshotState()
        {
            HarpoonStacks = 0;
            HarpoonStacksRemaining = 0f;
            lastWaveReducedProjId = -1;
        }
    }

    /// <summary>
    /// Vespa E2 (vespa_e_stinger — Yellow Apic Stinger): replaces E at 3 Yellow Harpoon stacks.
    /// 0.5s preparation grants a LVL 1 shield, then consumes stacks on dash launch and performs a 600-unit LVL 1
    /// piercing spear dash dealing magical damage, applying 5 Tremor, and triggering Tremor Burst.
    /// With Hwando talent, ignores normal stuns during cast and dash (remaining stun applies after dash).
    /// </summary>
    public sealed class VespaEStinger : Ability
    {
        public const string Name = "vespa_e_stinger";

        public int CombatLevel { get; set; } = 1;
        public int DefenseLevel { get; private set; } = 1;
        public float DefenseAngle { get; private set; } = 360f;
        public float DashDistance { get; private set; } = 600f;
        public float DashSpeed { get; private set; } = 3000f;
        public float HitRadius { get; private set; } = 120f;
        public float CollisionRadius { get; private set; } = 110f;
        public float DamageMultiplier { get; private set; } = 3.0f;
        public int TremorStacks { get; private set; } = 5;
        public VespaE Primary { get; internal set; }
        bool impaledThisDash;

        public static VespaEStinger FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new VespaEStinger
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 1f),
                CastTime = Kv1.Float(values, "custom_cast_time", 0.5f),
                Cooldown = Kv1.Float(values, "custom_cooldown"),
                DefenseLevel = Math.Max(1, (int)Kv1.Float(values, "defense_level", 1f)),
                DefenseAngle = Kv1.Float(values, "defense_angle", 360f),
                DashDistance = Kv1.Float(values, "dash_distance", 600f),
                DashSpeed = Kv1.Float(values, "dash_speed", 3000f),
                HitRadius = Kv1.Float(values, "hit_radius", 120f),
                CollisionRadius = Kv1.Float(values, "collision_radius", 110f),
                DamageMultiplier = Kv1.Float(values, "damage_multiplier", 3.0f),
                TremorStacks = (int)Kv1.Float(values, "tremor_stacks", 5f),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public int EffectiveDefenseLevel(Unit caster) =>
            Simulation.BoostDefenseLevel(caster, DefenseLevel + (ShinModifier.Of(caster)?.EffectiveShieldLevelBonus ?? 0));
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => DashDistance;
        public override bool AimOnHudClick => true;
        internal override bool IgnoresStunDuringCast(Unit caster) => VespaTalents.HasHwando(caster);
        internal override bool IgnoresStunDuringDash(Unit caster, DashState dash) => VespaTalents.HasHwando(caster);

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

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (caster.Casting == this)
                sim.SyncAbilityDefense(caster, this, EffectiveDefenseLevel(caster), DefenseAngle);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            sim.RemoveDefense(caster, this);
            Primary?.ConsumeStacks(sim, caster);
            impaledThisDash = false;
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
            if (sim.WasHitCountered(caster, target, dealt)) return;
            bool landed = VespaF.HitDealtSkillDamage(sim, caster, target, dealt, raw);
            if (landed)
                sim.EmitEvent(caster.Id, SimEventKind.DashHit, caster.Dash?.AbilityIndex ?? caster.abilities.IndexOf(this), secondaryId: target.Id);
            if (caster.Dash != null && !caster.Dash.Parried && !caster.Dash.DealtSkillDamage && landed)
            {
                caster.Dash.DealtSkillDamage = true;
                VespaF.OnSkillDamageDealt(caster);
            }
            VespaD.ApplyTremor(sim, caster, target, TremorStacks);
            VespaD.TriggerTremorBurst(sim, caster, target);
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

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            impaledThisDash = false;
            sim.RemoveDefense(caster, this);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => impaledThisDash = false;
        internal override void OnRoundReset(Simulation sim, Unit caster) => CancelActive(sim, caster);

        internal override bool HasSnapshotState => impaledThisDash;
        internal override void WriteState(BinaryWriter w) => w.Write(impaledThisDash);
        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster) => impaledThisDash = r.ReadBoolean();
        internal override void ResetSnapshotState() => impaledThisDash = false;
    }
}
