using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Vespa W (vespa_w — High Speed Movement): 0 castpoint, 0.5s cooldown, 3 charges (4 with Higher speed movement; 7.5s restore each).
    /// Dashes up to 375 units over 0.3s with a LVL 1 shield, then after 0.1s thrusts the closest enemy within 450
    /// for magical damage + Tremor (no root, no lock, no sequence 3).
    /// </summary>
    public sealed class VespaW : Ability, IChargeAbility
    {
        public const string Name = "vespa_w";

        public int CombatLevel { get; set; } = 0;
        public int MaxCharges { get; private set; } = 3;
        public float ChargeRestoreTime { get; private set; } = 7.5f;
        public float DashDistance { get; private set; } = 375f;
        public float DashDuration { get; private set; } = 0.3f;
        public int DefenseLevel { get; private set; } = 1;
        public float DefenseAngle { get; private set; } = 360f;
        public float StrikeSearchRadius { get; private set; } = 450f;
        public float StrikeDelay { get; private set; } = 0.1f;
        public float DamageMultiplier { get; private set; } = 1.15f;
        public int TremorStacks { get; private set; } = 1;
        public float HwandoSlashStartDelay { get; private set; } = VespaTalents.HwandoWSlashStartDelay;
        public float HwandoSlashInterval { get; private set; } = VespaTalents.HwandoWSlashInterval;
        public float HwandoSlashStun { get; private set; } = VespaTalents.HwandoWSlashStun;
        public float HwandoFollowMaxDistance { get; private set; } = VespaTalents.HwandoWFollowMaxDistance;
        public float HwandoFollowSpeed { get; private set; } = VespaTalents.HwandoWFollowSpeed;

        public int Charges => charges.Charges;
        public float ChargeRestoreRemaining => charges.RestoreRemaining;
        ChargePool charges = new ChargePool(3, 7.5f);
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
            float restore = Math.Max(0.5f, Kv1.Float(values, "charge_restore_time", 7.5f));
            return new VespaW
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 0f),
                CastTime = Kv1.Float(values, "custom_cast_time"),
                Cooldown = Kv1.Float(values, "custom_cooldown"),
                MaxCharges = maxCharges,
                ChargeRestoreTime = restore,
                charges = new ChargePool(maxCharges, restore),
                DashDistance = Kv1.Float(values, "dash_distance", 375f),
                DashDuration = Kv1.Float(values, "dash_duration", 0.3f),
                DefenseLevel = Math.Max(1, (int)Kv1.Float(values, "defense_level", 1f)),
                DefenseAngle = Kv1.Float(values, "defense_angle", 360f),
                StrikeSearchRadius = Kv1.Float(values, "strike_search_radius", 450f),
                StrikeDelay = Kv1.Float(values, "strike_delay", 0.1f),
                DamageMultiplier = Kv1.Float(values, "damage_multiplier", 1.15f),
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

        public float EffectiveChargeRestoreTime(Unit caster) =>
            Math.Max(0.5f, ChargeRestoreTime) * (caster?.CooldownMultiplier ?? 1f);

        public override int BaseCombatLevel => CombatLevel;
        public override bool HasCombatLevel => true;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostWeakCombatLevel(caster, CombatLevel);
        public int EffectiveDefenseLevel(Unit caster) =>
            Simulation.BoostDefenseLevel(caster, DefenseLevel + (ShinModifier.Of(caster)?.EffectiveShieldLevelBonus ?? 0));
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => DashDistance;
        public override bool AimOnHudClick => true;
        internal override bool BlocksActions(Unit caster) => FlurryActive;
        internal override bool BlocksOrder(Unit caster, Order order) => FlurryActive;
        public override (int current, int max) SlotCounter(Unit caster) =>
            charges.SlotCounter(EffectiveMaxCharges(caster));
        public override (float remaining, float total) ChargeCooldown =>
            charges.ChargeCooldown(MaxCharges);

        protected internal override bool CanCast(Simulation sim, Unit caster) => charges.Charges > 0 && !FlurryActive;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            int max = EffectiveMaxCharges(caster);
            float restoreTotal = EffectiveChargeRestoreTime(caster);
            bool hwando = VespaTalents.HasHwando(caster);
            if (hwando)
            {
                PendingStrikeTargetId = -1;
                PendingStrikeRemaining = 0f;
            }
            if (sim.Wtf)
            {
                FlurryChargesToSpend = hwando ? max : 0;
                charges.SpendCharge(max, restoreTotal, wtf: true);
            }
            else if (hwando)
            {
                FlurryChargesToSpend = Math.Max(1, charges.Charges);
                charges.LastRestoreTotal = restoreTotal;
                if (charges.Charges >= max || charges.RestoreRemaining <= 1e-4f)
                    charges.RestoreRemaining = restoreTotal;
                charges.Charges = 0;
            }
            else
            {
                FlurryChargesToSpend = 0;
                charges.SpendCharge(max, restoreTotal, wtf: false);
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
            if (caster.Dash == null) { sim.RemoveDefense(caster, this); FlurryChargesToSpend = 0; }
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
            if (caster.Dash != null)
                sim.SyncAbilityDefense(caster, this, EffectiveDefenseLevel(caster), DefenseAngle);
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

            float dist = Math.Min(
                Vector2.Distance(caster.Position, target.Position),
                Vector2.Distance(caster.Position, sim.SeenPosition(caster, target)));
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
                    int wLvl = Simulation.BoostWeakCombatLevel(caster, CombatLevel);
                    caster.Position = sim.SlideStep(caster, caster.Position, toTarget, moveStep, wLvl);
                }
            }
            Simulation.Face(caster, toTarget, instant: true);

            FlurryTimer -= dt;
            if (FlurryTimer > 1e-4f) return true;

            DeliverHwandoSlash(sim, caster, target);
            FlurryRemainingHits--;
            if (FlurryRemainingHits > 0 && caster.IsAlive && !caster.IsStunned && target.IsAlive && sim.CanHitEnemy(caster, target, isDirect: false))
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
                blockedDamage: sim.EstimateHitDamage(caster, victim, raw, magical: true), attacker: caster, zeroLevelBlocked: true);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried) return;

            float dealt = sim.ApplyMagicalDamage(caster, victim, raw);
            if (sim.WasHitCountered(caster, victim, dealt)) return;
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
            if (wasActive && caster != null && caster.IsAlive)
            {
                if (sim?.Nav != null && sim.Nav.IsLoaded)
                    caster.Position = sim.Nav.SettleDashPosition(caster.Position, caster.Position);
                sim?.SettleUnit(caster);
            }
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
            float maxRange = StrikeSearchRadius + victim.HullRadius;
            if (Vector2.DistanceSquared(caster.Position, victimPos) > maxRange * maxRange) return;

            var strikeDir = Simulation.SafeDirection(caster.Position, victimPos, caster.Facing, out _);
            float raw = caster.Agility * DamageMultiplier;
            var def = sim.ResolveDefense(victim, EffectiveCombatLevel(caster), strikeDir, caster.Position, canParry: false, out _, victimPos,
                blockedDamage: sim.EstimateHitDamage(caster, victim, raw, magical: true), attacker: caster, zeroLevelBlocked: true);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried) return;

            float dealt = sim.ApplyMagicalDamage(caster, victim, raw);
            if (sim.WasHitCountered(caster, victim, dealt)) return;
            if (VespaF.HitDealtSkillDamage(sim, caster, victim, dealt, raw))
                VespaF.OnSkillDamageDealt(caster);
            VespaD.ApplyTremor(sim, caster, victim, TremorStacks);
            LastPokeHitTick = sim.Tick;
            LastPokeHitTargetId = victim.Id;
        }

        public float RefillCharges(Unit caster = null) =>
            charges.Refill(EffectiveMaxCharges(caster), MaxCharges, EffectiveChargeRestoreTime(caster));

        internal void SyncMaxCharges(Unit caster, bool grantBonusCharge)
        {
            float unusedCd = 0f;
            charges.SyncTalents(EffectiveMaxCharges(caster), MaxCharges, EffectiveChargeRestoreTime(caster), ref unusedCd,
                grantBonusCharge ? VespaTalents.HigherSpeedBonusCharges : 0);
        }

        void StepCharges(Simulation sim, Unit caster, float cdDt) =>
            charges.Step(EffectiveMaxCharges(caster), MaxCharges, EffectiveChargeRestoreTime(caster), cdDt, sim.Wtf);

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
            charges.HasNonDefaultState(MaxCharges)
            || PendingStrikeTargetId >= 0 || PendingStrikeRemaining > 0f
            || FlurryChargesToSpend > 0 || FlurryTargetId >= 0 || FlurryRemainingHits > 0
            || FlurryTotalHits > 0 || FlurryTimer > 0f || flurryReducedF
            || LastPokeStartTick >= 0 || LastPokeHitTick >= 0 || LastPokeHitTargetId >= 0
            || LastSlashTick >= 0 || LastSlashTargetId >= 0 || LastSlashIndex >= 0;

        internal override void WriteState(BinaryWriter w)
        {
            charges.WriteState(w);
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
            int max = EffectiveMaxCharges(caster);
            var nextCharges = charges;
            nextCharges.ReadState(r, max, nameof(VespaW));
            int pendingTarget = r.ReadInt32();
            float pendingRem = r.ReadSingle();
            int flurrySpend = r.ReadInt32();
            int flurryTarget = r.ReadInt32();
            int flurryRem = r.ReadInt32();
            int flurryTotal = r.ReadInt32();
            float flurryTimer = r.ReadSingle();
            bool reducedF = r.ReadBoolean();
            long pokeStart = r.ReadInt64();
            long pokeHit = r.ReadInt64();
            int pokeHitTarget = r.ReadInt32();
            long slashTick = r.ReadInt64();
            int slashTarget = r.ReadInt32();
            int slashIdx = r.ReadInt32();
            if (nextCharges.RestoreRemaining > 60f
                || pendingTarget < -1 || (pendingTarget >= 0 && sim.GetUnit(pendingTarget) == null)
                || !(pendingRem >= 0f && pendingRem <= 10f)
                || flurrySpend < 0 || flurrySpend > max + 4
                || flurryTarget < -1 || (flurryTarget >= 0 && sim.GetUnit(flurryTarget) == null)
                || flurryRem < 0 || flurryRem > max + 4
                || flurryTotal < 0 || flurryTotal > max + 4
                || !(flurryTimer >= 0f && flurryTimer <= 10f)
                || pokeStart < -1 || pokeStart > sim.Tick
                || pokeHit < -1 || pokeHit > sim.Tick
                || pokeHitTarget < -1 || (pokeHitTarget >= 0 && sim.GetUnit(pokeHitTarget) == null)
                || slashTick < -1 || slashTick > sim.Tick
                || slashTarget < -1 || (slashTarget >= 0 && sim.GetUnit(slashTarget) == null)
                || slashIdx < -1 || slashIdx > max + 4)
                throw new InvalidDataException("Bad VespaW state.");
            nextCharges.LastRestoreTotal = EffectiveChargeRestoreTime(caster);
            charges = nextCharges;
            PendingStrikeTargetId = pendingTarget;
            PendingStrikeRemaining = pendingRem;
            FlurryChargesToSpend = flurrySpend;
            FlurryTargetId = flurryTarget;
            FlurryRemainingHits = flurryRem;
            FlurryTotalHits = flurryTotal;
            FlurryTimer = flurryTimer;
            flurryReducedF = reducedF;
            LastPokeStartTick = pokeStart;
            LastPokeHitTick = pokeHit;
            LastPokeHitTargetId = pokeHitTarget;
            LastSlashTick = slashTick;
            LastSlashTargetId = slashTarget;
            LastSlashIndex = slashIdx;
        }

        internal override void ResetSnapshotState()
        {
            charges.Reset(MaxCharges);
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
