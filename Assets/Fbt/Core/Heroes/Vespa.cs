using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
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
            if (caster.Dash != null && !caster.Dash.DealtSkillDamage && VespaF.HitDealtSkillDamage(sim, caster, target, dealt, raw))
            {
                caster.Dash.DealtSkillDamage = true;
                VespaF.OnSkillDamageDealt(caster);
            }
            VespaD.ApplyTremor(sim, caster, target, TremorStacks);
            if (!impaledThisDash && (caster.Dash == null || !caster.Dash.Parried)
                && target.IsAlive && VespaTalents.HasGungnirMastery(caster)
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
            if (caster.Dash != null && !caster.Dash.DealtSkillDamage && VespaF.HitDealtSkillDamage(sim, caster, target, dealt, raw))
            {
                caster.Dash.DealtSkillDamage = true;
                VespaF.OnSkillDamageDealt(caster);
            }
            VespaD.ApplyTremor(sim, caster, target, TremorStacks);
        }
    }

    /// <summary>
    /// Vespa W (vespa_w — High Speed Movement): 0 castpoint, 0.5s cooldown, 4 charges (4s restore each).
    /// Dashes up to 375 units over 0.3s with a LVL 1 shield, then after 0.1s thrusts the closest enemy within 450
    /// for magical damage + Tremor (no root, no lock, no sequence 3).
    /// </summary>
    public sealed class VespaW : Ability, IChargeAbility
    {
        public const string Name = "vespa_w";

        public int CombatLevel { get; set; } = 1;
        public int MaxCharges { get; private set; } = 3;
        public float ChargeRestoreTime { get; private set; } = 4f;
        public float DashDistance { get; private set; } = 375f;
        public float DashDuration { get; private set; } = 0.3f;
        public int DefenseLevel { get; private set; } = 1;
        public float DefenseAngle { get; private set; } = 360f;
        public float StrikeSearchRadius { get; private set; } = 450f;
        public float StrikeDelay { get; private set; } = 0.1f;
        public float DamageMultiplier { get; private set; } = 2f;
        public int TremorStacks { get; private set; } = 1;
        public float HwandoSlashStartDelay { get; private set; } = VespaTalents.HwandoWSlashStartDelay;
        public float HwandoSlashInterval { get; private set; } = VespaTalents.HwandoWSlashInterval;
        public float HwandoSlashStun { get; private set; } = VespaTalents.HwandoWSlashStun;
        public float HwandoFollowMaxDistance { get; private set; } = VespaTalents.HwandoWFollowMaxDistance;
        public float HwandoFollowSpeed { get; private set; } = VespaTalents.HwandoWFollowSpeed;

        public int Charges { get; private set; } = 3;
        public float ChargeRestoreRemaining { get; private set; }
        public int PendingStrikeTargetId { get; private set; } = -1;
        public float PendingStrikeRemaining { get; private set; }
        public int FlurryChargesToSpend { get; private set; }
        public int FlurryTargetId { get; private set; } = -1;
        public int FlurryRemainingHits { get; private set; }
        public int FlurryTotalHits { get; private set; }
        public float FlurryTimer { get; private set; }
        bool flurryReducedF;
        public bool FlurryActive => FlurryRemainingHits > 0 && FlurryTargetId >= 0;
        public long LastPokeStartTick { get; private set; } = -1;
        public long LastPokeHitTick { get; private set; } = -1;
        public int LastPokeHitTargetId { get; private set; } = -1;
        public long LastSlashTick { get; private set; } = -1;
        public int LastSlashTargetId { get; private set; } = -1;
        public int LastSlashIndex { get; private set; } = -1;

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
            int maxCharges = Math.Max(1, (int)Kv1.Float(values, "max_charges", 3f));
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
                HwandoSlashStartDelay = Math.Max(0.01f, Kv1.Float(values, "hwando_slash_start_delay", VespaTalents.HwandoWSlashStartDelay)),
                HwandoSlashInterval = Math.Max(0.02f, Kv1.Float(values, "hwando_slash_interval", VespaTalents.HwandoWSlashInterval)),
                HwandoSlashStun = Math.Max(0f, Kv1.Float(values, "hwando_slash_stun", VespaTalents.HwandoWSlashStun)),
                HwandoFollowMaxDistance = Math.Max(100f, Kv1.Float(values, "hwando_follow_max_distance", VespaTalents.HwandoWFollowMaxDistance)),
                HwandoFollowSpeed = Math.Max(200f, Kv1.Float(values, "hwando_follow_speed", VespaTalents.HwandoWFollowSpeed)),
            };
        }

        public int EffectiveMaxCharges(Unit caster) =>
            MaxCharges + (VespaTalents.HasHigherSpeedMovement(caster) ? VespaTalents.HigherSpeedBonusCharges : 0);

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public int EffectiveDefenseLevel(Unit caster) =>
            Simulation.BoostDefenseLevel(caster, DefenseLevel + (ShinModifier.Of(caster)?.ShieldLevelBonus ?? 0));
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => DashDistance;
        public override bool AimOnHudClick => true;
        internal override bool BlocksActions(Unit caster) => FlurryActive;
        internal override bool BlocksOrder(Unit caster, Order order) => FlurryActive;
        public override (int current, int max) SlotCounter(Unit caster) => (Charges, EffectiveMaxCharges(caster));
        public override (float remaining, float total) ChargeCooldown => ChargeRestoreRemaining > 0f ? (ChargeRestoreRemaining, ChargeRestoreTime) : (0f, 0f);

        protected internal override bool CanCast(Simulation sim, Unit caster) => Charges > 0 && !FlurryActive;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            int max = EffectiveMaxCharges(caster);
            bool hwando = VespaTalents.HasHwando(caster);
            if (sim.Wtf)
            {
                FlurryChargesToSpend = hwando ? max : 0;
                Charges = max;
                ChargeRestoreRemaining = 0f;
            }
            else if (hwando)
            {
                FlurryChargesToSpend = Math.Max(1, Charges);
                if (Charges >= max) ChargeRestoreRemaining = ChargeRestoreTime;
                Charges = 0;
            }
            else
            {
                FlurryChargesToSpend = 0;
                if (Charges >= max) ChargeRestoreRemaining = ChargeRestoreTime;
                Charges = Math.Max(0, Charges - 1);
            }

            VespaE.ResetCooldown(caster);

            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out double dist);
            Simulation.Face(caster, dir, instant: true);

            float travelDist = Math.Clamp((float)dist, 1f, DashDistance);
            float speed = travelDist / Math.Max(0.01f, DashDuration);
            int shieldLevel = EffectiveDefenseLevel(caster);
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
            {
                FlurryChargesToSpend = 0;
                return;
            }

            int spend = FlurryChargesToSpend;
            FlurryChargesToSpend = 0;

            if (VespaTalents.HasHwando(caster) && spend > 0)
            {
                var flurryTarget = FindClosestEnemy(sim, caster, StrikeSearchRadius);
                if (flurryTarget == null) return;

                var fDir = Simulation.SafeDirection(caster.Position, sim.SeenPosition(caster, flurryTarget), caster.Facing, out _);
                Simulation.Face(caster, fDir, instant: true);
                caster.MoveTarget = null;
                caster.ClearPendingItem();
                caster.ClearPendingCast();
                FlurryTargetId = flurryTarget.Id;
                FlurryRemainingHits = spend;
                FlurryTotalHits = spend;
                FlurryTimer = HwandoSlashStartDelay;
                flurryReducedF = false;
                return;
            }

            // If a rapid recast finished another W dash before the previous 0.1s strike landed (e.g. wall stop in WTF),
            // deliver the pending strike immediately so unstunned W never drops damage.
            if (PendingStrikeTargetId >= 0)
                ResolvePendingStrike(sim, caster);

            var closest = FindClosestEnemy(sim, caster, StrikeSearchRadius);
            if (closest == null) return;

            var dir = Simulation.SafeDirection(caster.Position, sim.SeenPosition(caster, closest), caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            PendingStrikeTargetId = closest.Id;
            PendingStrikeRemaining = StrikeDelay;
            LastPokeStartTick = sim.Tick;
        }

        static Unit FindClosestEnemy(Simulation sim, Unit caster, float searchRadius)
        {
            Unit closest = null;
            float bestDistSq = searchRadius * searchRadius;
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
            return closest;
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt)
        {
            PendingStrikeTargetId = -1;
            PendingStrikeRemaining = 0f;
            ClearFlurryState();
            StepCharges(sim, caster, Simulation.TickDt * caster.TimeScaleFor(TimeChannel.Cooldown));
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            StepCharges(sim, caster, cdDt);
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

        internal override bool StepPostTurn(Simulation sim, Unit caster, float dt)
        {
            if (!FlurryActive) return false;
            if (!caster.IsAlive || caster.IsStunned || !VespaTalents.HasHwando(caster))
            {
                CancelHwandoFlurry(sim, caster);
                return false;
            }

            var target = sim.GetUnit(FlurryTargetId);
            if (target == null || !sim.CanHitEnemy(caster, target, isDirect: false))
            {
                CancelHwandoFlurry(sim, caster);
                return false;
            }

            float dist = Vector2.Distance(caster.Position, target.Position);
            if (dist > HwandoFollowMaxDistance)
            {
                CancelHwandoFlurry(sim, caster);
                return false;
            }

            const float meleeStandOff = 130f;
            var toTarget = Simulation.SafeDirection(caster.Position, target.Position, caster.Facing, out _);
            if (dist > meleeStandOff)
            {
                float moveStep = Math.Min(dist - meleeStandOff, HwandoFollowSpeed * dt);
                if (moveStep > 1e-3f)
                {
                    caster.Position = sim.Nav != null && sim.Nav.IsLoaded
                        ? Simulation.SlideStep(sim.Nav, caster.Position, toTarget, moveStep)
                        : caster.Position + toTarget * moveStep;
                }
            }
            Simulation.Face(caster, toTarget, instant: true);

            FlurryTimer -= dt;
            if (FlurryTimer > 1e-4f) return true;

            DeliverHwandoSlash(sim, caster, target);
            FlurryRemainingHits--;
            if (FlurryRemainingHits > 0 && target.IsAlive && sim.CanHitEnemy(caster, target, isDirect: false))
                FlurryTimer = HwandoSlashInterval;
            else
                CancelHwandoFlurry(sim, caster);
            return true;
        }

        void DeliverHwandoSlash(Simulation sim, Unit caster, Unit victim)
        {
            var victimPos = sim.SeenPosition(caster, victim);
            var strikeDir = Simulation.SafeDirection(caster.Position, victimPos, caster.Facing, out _);
            Simulation.Face(caster, strikeDir, instant: true);

            LastSlashIndex = Math.Max(0, FlurryTotalHits - FlurryRemainingHits);
            LastSlashTick = sim.Tick;
            LastSlashTargetId = victim.Id;

            float raw = caster.Agility * DamageMultiplier;
            var def = sim.ResolveDefense(victim, EffectiveCombatLevel(caster), strikeDir, caster.Position, canParry: false, out _, victimPos,
                blockedDamage: sim.EstimateHitDamage(caster, victim, raw, magical: true));
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried) return;

            float dealt = sim.ApplyMagicalDamage(caster, victim, raw);
            if (!flurryReducedF && VespaF.HitDealtSkillDamage(sim, caster, victim, dealt, raw))
            {
                flurryReducedF = true;
                VespaF.OnSkillDamageDealt(caster);
            }
            VespaD.ApplyTremor(sim, caster, victim, TremorStacks);
            if (victim.IsAlive && HwandoSlashStun > 0f)
                sim.ApplyModifier<StunModifier>(victim, caster, HwandoSlashStun, isDirect: true);
        }

        void ClearFlurryState()
        {
            FlurryChargesToSpend = 0;
            FlurryTargetId = -1;
            FlurryRemainingHits = 0;
            FlurryTotalHits = 0;
            FlurryTimer = 0f;
            flurryReducedF = false;
        }

        internal void CancelHwandoFlurry(Simulation sim, Unit caster)
        {
            bool wasActive = FlurryActive;
            ClearFlurryState();
            if (wasActive && sim?.Nav != null && sim.Nav.IsLoaded && caster != null && caster.IsAlive)
                caster.Position = sim.Nav.SettleDashPosition(caster.Position, caster.Position);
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
            float raw = caster.Agility * DamageMultiplier;
            var def = sim.ResolveDefense(victim, EffectiveCombatLevel(caster), strikeDir, victimPos, canParry: false, out _, victimPos,
                blockedDamage: sim.EstimateHitDamage(caster, victim, raw, magical: true));
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried) return;

            float dealt = sim.ApplyMagicalDamage(caster, victim, raw);
            if (VespaF.HitDealtSkillDamage(sim, caster, victim, dealt, raw))
                VespaF.OnSkillDamageDealt(caster);
            VespaD.ApplyTremor(sim, caster, victim, TremorStacks);
            LastPokeHitTick = sim.Tick;
            LastPokeHitTargetId = victim.Id;
        }

        public float RefillCharges(Unit caster = null)
        {
            float restored = ChargeRestoreRemaining > 0f ? ChargeRestoreRemaining : 0f;
            Charges = EffectiveMaxCharges(caster);
            ChargeRestoreRemaining = 0f;
            return restored;
        }

        internal void SyncMaxCharges(Unit caster, bool grantBonusCharge)
        {
            int max = EffectiveMaxCharges(caster);
            if (grantBonusCharge)
                Charges = Math.Min(max, Charges + VespaTalents.HigherSpeedBonusCharges);
            else if (Charges > max)
                Charges = max;

            if (Charges >= max)
                ChargeRestoreRemaining = 0f;
            else if (ChargeRestoreRemaining <= 0f)
                ChargeRestoreRemaining = ChargeRestoreTime;
        }

        void StepCharges(Simulation sim, Unit caster, float cdDt)
        {
            int max = EffectiveMaxCharges(caster);
            if (sim.Wtf)
            {
                Charges = max;
                ChargeRestoreRemaining = 0f;
                return;
            }
            if (Charges >= max)
            {
                Charges = max;
                ChargeRestoreRemaining = 0f;
                return;
            }
            if (ChargeRestoreRemaining <= 0f)
                ChargeRestoreRemaining = ChargeRestoreTime;
            ChargeRestoreRemaining -= cdDt;
            while (Charges < max && ChargeRestoreRemaining <= 1e-4f)
            {
                Charges++;
                if (Charges < max) ChargeRestoreRemaining += ChargeRestoreTime;
                else ChargeRestoreRemaining = 0f;
            }
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            PendingStrikeTargetId = -1;
            PendingStrikeRemaining = 0f;
            CancelHwandoFlurry(sim, caster);
            sim.RemoveDefense(caster, this);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            PendingStrikeTargetId = -1;
            PendingStrikeRemaining = 0f;
            ClearFlurryState();
            sim.RemoveDefense(caster, this);
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            PendingStrikeTargetId = -1;
            PendingStrikeRemaining = 0f;
            CancelHwandoFlurry(sim, caster);
            sim.RemoveDefense(caster, this);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            CancelActive(sim, caster);
            ResetSnapshotState();
            RefillCharges(caster);
        }

        internal override bool HasSnapshotState =>
            Charges != MaxCharges || ChargeRestoreRemaining > 0f || PendingStrikeTargetId >= 0
            || FlurryChargesToSpend > 0 || FlurryActive || flurryReducedF
            || LastPokeStartTick >= 0 || LastPokeHitTick >= 0 || LastSlashTick >= 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(Charges);
            w.Write(ChargeRestoreRemaining);
            w.Write(PendingStrikeTargetId);
            w.Write(PendingStrikeRemaining);
            w.Write(FlurryChargesToSpend);
            w.Write(FlurryTargetId);
            w.Write(FlurryRemainingHits);
            w.Write(FlurryTotalHits);
            w.Write(FlurryTimer);
            w.Write(flurryReducedF);
            w.Write(LastPokeStartTick);
            w.Write(LastPokeHitTick);
            w.Write(LastPokeHitTargetId);
            w.Write(LastSlashTick);
            w.Write(LastSlashTargetId);
            w.Write(LastSlashIndex);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            Charges = r.ReadInt32();
            ChargeRestoreRemaining = r.ReadSingle();
            PendingStrikeTargetId = r.ReadInt32();
            PendingStrikeRemaining = r.ReadSingle();
            FlurryChargesToSpend = r.ReadInt32();
            FlurryTargetId = r.ReadInt32();
            FlurryRemainingHits = r.ReadInt32();
            FlurryTotalHits = r.ReadInt32();
            FlurryTimer = r.ReadSingle();
            flurryReducedF = r.ReadBoolean();
            LastPokeStartTick = r.ReadInt64();
            LastPokeHitTick = r.ReadInt64();
            LastPokeHitTargetId = r.ReadInt32();
            LastSlashTick = r.ReadInt64();
            LastSlashTargetId = r.ReadInt32();
            LastSlashIndex = r.ReadInt32();
            int max = EffectiveMaxCharges(caster);
            if (Charges < 0 || Charges > max
                || !(ChargeRestoreRemaining >= 0f && ChargeRestoreRemaining <= 60f)
                || PendingStrikeTargetId < -1 || (PendingStrikeTargetId >= 0 && sim.GetUnit(PendingStrikeTargetId) == null)
                || !(PendingStrikeRemaining >= 0f && PendingStrikeRemaining <= 10f)
                || FlurryChargesToSpend < 0 || FlurryChargesToSpend > max + 4
                || FlurryTargetId < -1 || (FlurryTargetId >= 0 && sim.GetUnit(FlurryTargetId) == null)
                || FlurryRemainingHits < 0 || FlurryRemainingHits > max + 4
                || FlurryTotalHits < 0 || FlurryTotalHits > max + 4
                || !(FlurryTimer >= 0f && FlurryTimer <= 10f)
                || LastPokeStartTick < -1 || LastPokeStartTick > sim.Tick
                || LastPokeHitTick < -1 || LastPokeHitTick > sim.Tick
                || LastPokeHitTargetId < -1 || (LastPokeHitTargetId >= 0 && sim.GetUnit(LastPokeHitTargetId) == null)
                || LastSlashTick < -1 || LastSlashTick > sim.Tick
                || LastSlashTargetId < -1 || (LastSlashTargetId >= 0 && sim.GetUnit(LastSlashTargetId) == null)
                || LastSlashIndex < -1 || LastSlashIndex > max + 4)
                throw new InvalidDataException("Bad VespaW state.");
        }

        internal override void ResetSnapshotState()
        {
            Charges = MaxCharges;
            ChargeRestoreRemaining = 0f;
            PendingStrikeTargetId = -1;
            PendingStrikeRemaining = 0f;
            ClearFlurryState();
            LastPokeStartTick = -1;
            LastPokeHitTick = -1;
            LastPokeHitTargetId = -1;
            LastSlashTick = -1;
            LastSlashTargetId = -1;
            LastSlashIndex = -1;
        }
    }
}
