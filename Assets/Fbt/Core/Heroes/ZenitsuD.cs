using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>The active reserve refill and the passive follow-up for charged dash hits.</summary>
    public sealed class ZenitsuD : Ability, IRewindableResourceAbility, IPassiveStatsAbility, ISameTickStunGuardAbility
    {
        public const float FinisherDelay = 0.6f;
        public const float FinisherRate = 0.75f;
        public const short CueRetaliationLightningBase = 10;

        public float ChargeGain { get; private set; }
        public float MaxCharge { get; private set; }
        public float MarkMinCharge { get; private set; }
        public float DamageMultiplier { get; private set; }
        public float StunDuration { get; private set; }
        public float StoredCharge { get; internal set; }
        public bool Used { get; internal set; }
        public bool Finishing { get; private set; }
        public float FinishDuration { get; private set; } = FinisherDelay;
        public long LastFinisherTick { get; private set; } = -1;
        public long LastBurstTick { get; private set; } = -1;
        public long LastRetaliationTick { get; private set; } = -1;
        public long LastChargePulseTick { get; private set; } = -1;
        public float RetaliationCooldownRemaining => retaliationCooldown;
        public IReadOnlyList<int> MarkedTargets => marks;
        public IReadOnlyList<int> BurstTargets => burstTargets;

        internal float markChargeGain;
        bool oncePerRound;
        float activeBreathCastTime;
        float activeBreathHealRemaining;
        float activeBreathChargeGranted;
        float retaliationCooldown;
        float talentPulseNext;
        readonly List<int> marks = new List<int>();
        readonly List<int> burstTargets = new List<int>();
        readonly List<int> finisherScratch = new List<int>();
        readonly Vector2[] retaliationBolts = new Vector2[ZenitsuTalents.RetaliationLightningCount];

        public static ZenitsuD Of(Unit unit) => unit?.FindAbility<ZenitsuD>();

        float IRewindableResourceAbility.CaptureClockResource() => StoredCharge;
        void IRewindableResourceAbility.RestoreClockResource(float saved) =>
            StoredCharge = Math.Clamp(saved, 0f, MaxCharge + ZenitsuTalents.CapacityMaxChargeBonus);

        float IPassiveStatsAbility.AgilityBonus(Unit owner) =>
            ZenitsuTalents.HasLightningAgility(owner) ? ZenitsuTalents.LightningAgilityBonus : 0f;
        float IPassiveStatsAbility.MaxHealthBonus(Unit owner) =>
            ZenitsuTalents.HasStormFortitude(owner) ? ZenitsuTalents.StormFortitudeMaxHealthBonus : 0f;
        float IPassiveStatsAbility.MoveSpeedBonus(Unit owner) =>
            ZenitsuTalents.HasGaleStep(owner) ? ZenitsuTalents.GaleStepMoveSpeedBonus : 0f;

        public static ZenitsuD FromData()
        {
            var values = Kv1.Block(HeroData.Ability("zenitsu_d_passive"), "AbilityValues");
            return new ZenitsuD
            {
                CastTime = Kv1.Float(values, "custom_cast_time"),
                ChargeGain = Kv1.Float(values, "charge_gain"),
                MaxCharge = Kv1.Float(values, "max_stored_charge"),
                MarkMinCharge = Kv1.Float(values, "mark_min_start_charge"),
                DamageMultiplier = Kv1.Float(values, "finisher_damage_multiplier"),
                StunDuration = Kv1.Float(values, "finisher_stun_duration"),
                markChargeGain = Kv1.Float(values, "mark_charge_gain"),
                oncePerRound = Kv1.Float(values, "once_per_round") > 0f,
            };
        }

        public float EffectiveMaxCharge(Unit caster) =>
            MaxCharge + (ZenitsuTalents.HasThunderCapacity(caster) ? ZenitsuTalents.CapacityMaxChargeBonus : 0f);

        public float EffectiveChargeGain(Unit caster) =>
            ChargeGain + (ZenitsuTalents.HasThunderCapacity(caster) ? ZenitsuTalents.CapacityGainBonus : 0f);

        public float EffectiveDamageMultiplier(Unit caster) =>
            DamageMultiplier + (ZenitsuTalents.HasThunderclapFinisher(caster) ? ZenitsuTalents.FinisherDamageBonus : 0f);

        public float EffectiveStunDuration(Unit caster) =>
            StunDuration + (ZenitsuTalents.HasThunderclapFinisher(caster) ? ZenitsuTalents.FinisherStunBonus : 0f);

        public float EffectiveMarkChargeGain(Unit caster) =>
            ZenitsuTalents.HasOverchargedMarks(caster) ? ZenitsuTalents.MarkBurstChargeGain : markChargeGain;

        public float BreathMissingHp(Unit caster) =>
            caster == null || !ZenitsuTalents.HasThunderBreathing(caster)
                ? 0f
                : Math.Clamp(caster.MaxHealth - caster.Health, 0f, MaxCharge * ZenitsuTalents.BreathHpPerCharge);

        public override float CastTimeFor(Unit caster)
        {
            if (caster?.Casting == this && activeBreathCastTime > 0f)
                return activeBreathCastTime;
            if (!ZenitsuTalents.HasThunderBreathing(caster))
                return CastTime;
            float missing = BreathMissingHp(caster);
            return Math.Max(CastTime, missing / ZenitsuTalents.BreathHealPerSecond);
        }

        public override float CastAnimationRateScale(Unit caster)
        {
            float eff = CastTimeFor(caster);
            return eff > CastTime + 1e-4f ? CastTime / eff : 1f;
        }

        public override float EffectiveCooldown(Unit caster) =>
            ZenitsuTalents.HasThunderBreathing(caster)
                ? ZenitsuTalents.BreathCooldown * (caster?.CooldownMultiplier ?? 1f)
                : base.EffectiveCooldown(caster);

        bool ISameTickStunGuardAbility.BlocksSameTickStun(Simulation sim, Unit target, Modifier stun) =>
            stun != null && stun.CanDispel(strong: true, buffs: false, debuffs: true)
            && sim != null && LastRetaliationTick == sim.Tick;

        public bool IsAvailable(bool wtf) => !Used || wtf;
        public bool IsAvailable(Unit caster, bool wtf) => wtf || ZenitsuTalents.HasThunderBreathing(caster) || !Used;
        protected internal override bool CanCast(Simulation sim, Unit caster) => IsAvailable(caster, sim.Wtf);
        internal override bool CancelsOnMoveOrOtherCastFor(Unit caster) => ZenitsuTalents.HasThunderBreathing(caster);

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            if (caster.Casting != this || !ZenitsuTalents.HasThunderBreathing(caster)) { handled = false; return false; }
            sim.CancelCast(caster, startCooldown: true);
            handled = true;
            return true;
        }

        protected internal override void ApplyInterruptCooldown(Simulation sim, Unit caster, bool startCooldown, bool beforeCastStart = false)
        {
            if (ZenitsuTalents.HasThunderBreathing(caster))
            {
                if (startCooldown || activeBreathChargeGranted > 0f)
                    CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
            }
            else
            {
                base.ApplyInterruptCooldown(sim, caster, startCooldown, beforeCastStart);
            }
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            activeBreathChargeGranted = 0f;
            if (ZenitsuTalents.HasThunderBreathing(caster))
            {
                activeBreathHealRemaining = BreathMissingHp(caster);
                activeBreathCastTime = Math.Max(CastTime, activeBreathHealRemaining / ZenitsuTalents.BreathHealPerSecond);
            }
            else
            {
                activeBreathHealRemaining = 0f;
                activeBreathCastTime = 0f;
            }
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            activeBreathHealRemaining = 0f;
            activeBreathCastTime = 0f;
            activeBreathChargeGranted = 0f;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            float remHeal = activeBreathHealRemaining;
            activeBreathHealRemaining = 0f;
            activeBreathCastTime = 0f;
            activeBreathChargeGranted = 0f;
            bool breathTalent = ZenitsuTalents.HasThunderBreathing(caster);
            if (!breathTalent && oncePerRound && !sim.Wtf) Used = true;
            if (caster.IsStunned) return;
            if (breathTalent && remHeal > 0f)
            {
                sim.Heal(caster, remHeal);
                float rawCharge = remHeal / ZenitsuTalents.BreathHpPerCharge;
                AddChargeFor(caster, rawCharge * caster.ResourceGainMultiplier);
            }
            AddChargeFor(caster, EffectiveChargeGain(caster) * caster.ResourceGainMultiplier);
        }

        internal void ClearRetaliationCooldown() => retaliationCooldown = 0f;

        internal void BeginTalentChargePulse(Unit caster, float currentCharge, float halfCharge)
        {
            LastChargePulseTick = -1;
            talentPulseNext = ZenitsuTalents.HasRicochetFlash(caster) ? Math.Max(halfCharge, currentCharge) : 0f;
        }

        internal void ClearTalentChargePulse()
        {
            talentPulseNext = 0f;
            LastChargePulseTick = -1;
        }

        internal override void OnOwnerTookDamage(Simulation sim, Unit owner, Unit source, float amount)
        {
            if (owner == null || !owner.IsAlive || owner.ArePassivesDisabled || owner.IsComboProtected
                || amount <= 0f || !ZenitsuTalents.HasThunderRetaliation(owner))
                return;
            float maxCharge = EffectiveMaxCharge(owner);
            AddChargeFor(owner, (amount / ZenitsuTalents.RetaliationDamagePerCharge) * owner.ResourceGainMultiplier);
            if (StoredCharge >= maxCharge - 1e-4f && (sim.Wtf || retaliationCooldown <= 1e-4f))
                TriggerRetaliation(sim, owner);
        }

        void TriggerRetaliation(Simulation sim, Unit owner)
        {
            retaliationCooldown = sim.Wtf ? 0f : ZenitsuTalents.RetaliationCooldown;
            LastRetaliationTick = sim.Tick;
            sim.Dispel(owner, strong: true, buffs: false, debuffs: true);

            var combo = ZenitsuCombo.Of(owner);
            float radius = combo?.LightningRadius ?? 172f;
            float dmgMult = combo?.LightningDamage ?? 5f;
            float stunDur = combo?.LightningStun ?? 0.7f;
            float baseAngle = MathF.Atan2(owner.Facing.Y, owner.Facing.X);
            int myIdx = owner.abilities.IndexOf(this);

            for (int i = 0; i < ZenitsuTalents.RetaliationLightningCount; i++)
            {
                float a = baseAngle + i * (MathF.PI * 2f / ZenitsuTalents.RetaliationLightningCount);
                var pos = owner.Position + new Vector2(MathF.Cos(a), MathF.Sin(a)) * ZenitsuTalents.RetaliationRingRadius;
                retaliationBolts[i] = pos;
                if (myIdx >= 0)
                    sim.EmitEvent(owner.Id, SimEventKind.AbilityCue, myIdx, position: pos, secondaryId: (short)(CueRetaliationLightningBase + i));
            }

            float radiusSq = radius * radius;
            float ringSq = ZenitsuTalents.RetaliationRingRadius * ZenitsuTalents.RetaliationRingRadius;
            var units = sim.Units;
            for (int u = 0; u < units.Count; u++)
            {
                var enemy = units[u];
                if (!sim.CanHitEnemy(owner, enemy, isDirect: false)) continue;
                bool hit = Vector2.DistanceSquared(enemy.Position, owner.Position) <= ringSq;
                if (!hit)
                {
                    for (int i = 0; i < ZenitsuTalents.RetaliationLightningCount; i++)
                    {
                        if (Vector2.DistanceSquared(enemy.Position, retaliationBolts[i]) <= radiusSq)
                        {
                            hit = true;
                            break;
                        }
                    }
                }
                if (!hit) continue;
                sim.ApplyMagicalDamage(owner, enemy, owner.Agility * dmgMult);
                sim.ApplyModifier<StunModifier>(enemy, owner, stunDur);
            }
        }

        internal void AddCharge(float charge) => StoredCharge = Math.Min(MaxCharge, StoredCharge + charge);
        internal void AddChargeFor(Unit caster, float charge) => StoredCharge = Math.Min(EffectiveMaxCharge(caster), StoredCharge + charge);

        internal float TakeCharge(float maximum)
        {
            float spent = Math.Min(StoredCharge, maximum);
            StoredCharge -= spent;
            return spent;
        }

        public bool HasMark(int targetId) => marks.Contains(targetId);

        internal void RemoveMark(Unit caster, int targetId)
        {
            if (marks.Remove(targetId) && marks.Count == 0 && Finishing)
            {
                Finishing = false;
                if (caster != null && ZenitsuE.Of(caster)?.Airborne != true)
                    caster.LockRemaining = 0f;
            }
        }

        internal void MarkTarget(Unit caster, Unit target, float charge)
        {
            if (caster != null && caster.ArePassivesDisabled) return;
            if (target == null || target.IsProtected || target.IsComboProtected) return;
            if (charge >= MarkMinCharge - 1e-4f && !marks.Contains(target.Id)) marks.Add(target.Id);
        }

        internal void FinishDash(Simulation sim, Unit caster, DashEnd reason, float delay = FinisherDelay)
        {
            if (marks.Count == 0) return;
            if (reason != DashEnd.Completed || !caster.IsAlive || caster.IsStunned || caster.ArePassivesDisabled)
            {
                marks.Clear();
                return;
            }
            Finishing = true;
            LastFinisherTick = sim.Tick;
            FinishDuration = delay;
            caster.LockRemaining = delay;
        }

        internal bool StepFinisher(Simulation sim, Unit caster)
        {
            if (!Finishing || caster.LockRemaining > 0f) return false;
            Finishing = false;
            if (caster.ArePassivesDisabled) { marks.Clear(); return false; }
            burstTargets.Clear();
            finisherScratch.Clear();
            finisherScratch.AddRange(marks);
            marks.Clear();
            LastBurstTick = sim.Tick;
            for (int i = 0; i < finisherScratch.Count; i++)
            {
                int id = finisherScratch[i];
                var target = sim.GetUnit(id);
                if (target == null || !target.IsTargetable || target.IsProtected || target.IsComboProtected || sim.IsDirectOnlyFrom(target, caster.Team)) continue;
                burstTargets.Add(id);
                float rawDamage = caster.Agility * EffectiveDamageMultiplier(caster);
                float damage = rawDamage * (1f - target.MagicResistance);
                float gain = EffectiveMarkChargeGain(caster) * caster.ResourceGainMultiplier;
                if (sim.PredictDamageHit(caster, target, damage, preResistanceAmount: rawDamage) && ZenitsuCombo.Of(caster)?.AddFlightCharge(gain) != true) AddChargeFor(caster, gain);
                sim.ApplyModifier<StunModifier>(target, caster, EffectiveStunDuration(caster));
            }
            finisherScratch.Clear();
            return false;
        }

        internal void CancelFinisher(Unit caster)
        {
            if (Finishing) caster.LockRemaining = 0f;
            Finishing = false;
            caster.ClearBufferedOrders();
            marks.Clear();
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt)
        {
            if (retaliationCooldown > 0f)
                retaliationCooldown = sim.Wtf || retaliationCooldown - dt <= 1e-4f
                    ? 0f : retaliationCooldown - dt;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (retaliationCooldown > 0f)
                retaliationCooldown = sim.Wtf || retaliationCooldown - cdDt <= 1e-4f
                    ? 0f : retaliationCooldown - cdDt;
            if (caster.Casting == this && caster.IsAlive && !Simulation.IsEffectivelyStunned(caster) && activeBreathHealRemaining > 0f)
            {
                float castDt = Simulation.TickDt * caster.TimeScaleFor(TimeChannel.Cast);
                float stepHeal = Math.Min(activeBreathHealRemaining, ZenitsuTalents.BreathHealPerSecond * castDt);
                if (stepHeal > 0f)
                {
                    sim.Heal(caster, stepHeal);
                    activeBreathHealRemaining = Math.Max(0f, activeBreathHealRemaining - stepHeal);
                    float rawCharge = stepHeal / ZenitsuTalents.BreathHpPerCharge;
                    activeBreathChargeGranted += rawCharge;
                    AddChargeFor(caster, rawCharge * caster.ResourceGainMultiplier);
                }
            }
            if (caster.IsAlive && !caster.ArePassivesDisabled && ZenitsuTalents.HasEndlessThunder(caster))
                AddChargeFor(caster, ZenitsuTalents.PassiveChargePerSecond * dt * caster.ResourceGainMultiplier);
            StepTalentChargePulse(sim, caster);
        }

        void StepTalentChargePulse(Simulation sim, Unit caster)
        {
            if (!ZenitsuTalents.HasRicochetFlash(caster) || !caster.IsAlive || Simulation.IsEffectivelyStunned(caster))
            {
                if (talentPulseNext != 0f || LastChargePulseTick >= 0) ClearTalentChargePulse();
                return;
            }
            float max, charge, half;
            if (caster.Casting is ZenitsuChargedDash cd && !(cd is ZenitsuT))
            {
                max = cd.CastTimeFor(caster);
                half = max * 0.5f;
                charge = max - caster.CastRemaining + Simulation.TickDt * caster.TimeScaleFor(TimeChannel.Cast) * cd.CastRateMultiplier(caster);
            }
            else if (caster.Casting is ZenitsuF f)
            {
                max = f.CastTimeFor(caster);
                half = f.EffectiveMaxCharge(caster) * 0.5f;
                charge = max - caster.CastRemaining + Simulation.TickDt * caster.TimeScaleFor(TimeChannel.Cast) * f.CastRateMultiplier(caster);
            }
            else
            {
                if (talentPulseNext != 0f || LastChargePulseTick >= 0) ClearTalentChargePulse();
                return;
            }
            if (talentPulseNext <= 0f)
                talentPulseNext = Math.Max(half, charge);
            var dance = ZenitsuT.Of(caster);
            float interval = dance?.PulseInterval ?? 0.25f;
            float radius = dance?.PulseRadius ?? 256f;
            float dmgMult = dance?.PulseDamage ?? 0.5f;
            float stunDur = dance?.PulseStun ?? 0.3f;
            float radiusSq = radius * radius;
            while (charge + 1e-4f >= talentPulseNext && talentPulseNext < max - 1e-4f)
            {
                talentPulseNext += interval;
                LastChargePulseTick = sim.Tick;
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var victim = sim.Units[i];
                    if (!sim.CanHitEnemy(caster, victim, isDirect: false)
                        || Vector2.DistanceSquared(caster.Position, sim.SeenPosition(caster, victim)) > radiusSq)
                        continue;
                    sim.ApplyMagicalDamage(caster, victim, caster.Agility * dmgMult);
                    sim.ApplyModifier<StunModifier>(victim, caster, stunDur);
                }
            }
        }

        internal override void OnRoundStarted(Simulation sim, Unit caster)
        {
            if (ZenitsuTalents.HasEndlessThunder(caster))
                StoredCharge = EffectiveMaxCharge(caster);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            StoredCharge = 0f;
            Used = false;
            CancelFinisher(caster);
            activeBreathCastTime = activeBreathHealRemaining = activeBreathChargeGranted = retaliationCooldown = 0f;
            LastRetaliationTick = -1;
            ClearTalentChargePulse();
        }

        internal override bool StepPostTurn(Simulation sim, Unit caster, float dt) => StepFinisher(sim, caster);
        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (Finishing) CancelFinisher(caster);
        }
        internal override void CancelActive(Simulation sim, Unit caster) => CancelFinisher(caster);
        internal override void ResetRoundUsage()
        {
            Used = false;
            retaliationCooldown = 0f;
        }
        internal override float ResetRoundUsageCooldown()
        {
            float rem = retaliationCooldown;
            ResetRoundUsage();
            return rem;
        }
        internal override void OnEnemyDispelled(Unit owner, Unit dispelledTarget, bool strong)
        {
            if (strong) RemoveMark(owner, dispelledTarget.Id);
        }
        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            CancelFinisher(caster);
            activeBreathCastTime = activeBreathHealRemaining = activeBreathChargeGranted = 0f;
            ClearTalentChargePulse();
        }
        public override DamageKind DamageKind => DamageKind.Magical;
        public override bool IsExhausted(Simulation sim, Unit caster) => !IsAvailable(caster, sim.Wtf);
        public override (float remaining, float total) ChargeCooldown =>
            retaliationCooldown > 0f
                ? (retaliationCooldown, ZenitsuTalents.RetaliationCooldown)
                : (0f, 0f);
        public override bool HasTargetMark(Unit owner, int targetId, out float remainingSeconds)
        {
            if (!HasMark(targetId)) { remainingSeconds = 0f; return false; }
            remainingSeconds = Finishing && owner != null ? owner.LockRemaining : -1f;
            return true;
        }
        public override bool TryGetResourceBar(Unit caster, out ResourceBarState state)
        {
            float maxCharge = EffectiveMaxCharge(caster);
            float value = StoredCharge;
            float scale = ZenitsuTalents.ChargeScale(caster);
            float t1 = 0f, t2 = 3f * scale, t3 = 6f * scale;
            if (caster.Casting is ZenitsuChargedDash cd)
            {
                float maxCast = cd.CastTimeFor(caster);
                value += maxCast - caster.CastRemaining;
                t1 = MarkMinCharge * scale;
                t2 = maxCast * 0.5f;
                t3 = maxCast;
            }
            else if (caster.Casting is ZenitsuF f)
            {
                value += f.GatheredCharge(caster);
                t2 = 0f;
                t3 = f.EffectiveMaxCharge(caster);
            }
            state = new ResourceBarState(ResourceBarStyle.Charge, Math.Min(maxCharge, value), StoredCharge, maxCharge, t1, t2, t3, 1f);
            return true;
        }

        internal override bool HasSnapshotState => StoredCharge != 0f || Used || Finishing
            || FinishDuration != FinisherDelay || LastFinisherTick != -1 || LastBurstTick != -1
            || LastRetaliationTick != -1 || LastChargePulseTick != -1 || talentPulseNext != 0f
            || activeBreathCastTime != 0f || activeBreathHealRemaining != 0f || activeBreathChargeGranted != 0f
            || retaliationCooldown != 0f
            || marks.Count != 0 || burstTargets.Count != 0;
        internal override void WriteState(BinaryWriter w) => Write(w);
        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster) => Read(r, sim, caster);
        internal override void ResetSnapshotState()
        {
            StoredCharge = 0f; Used = false; Finishing = false; FinishDuration = FinisherDelay;
            LastFinisherTick = LastBurstTick = LastRetaliationTick = LastChargePulseTick = -1;
            activeBreathCastTime = activeBreathHealRemaining = activeBreathChargeGranted = retaliationCooldown = talentPulseNext = 0f;
            marks.Clear(); burstTargets.Clear();
        }
        internal override void ValidateSnapshotState(Unit caster) => ValidateDash(caster);

        internal void Write(BinaryWriter w)
        {
            w.Write(StoredCharge); w.Write(Used); w.Write(Finishing);
            w.Write(FinishDuration);
            w.Write(LastFinisherTick); w.Write(LastBurstTick);
            w.Write(LastRetaliationTick); w.Write(LastChargePulseTick); w.Write(talentPulseNext);
            w.Write(activeBreathCastTime); w.Write(activeBreathHealRemaining); w.Write(activeBreathChargeGranted);
            w.Write(retaliationCooldown);
            Simulation.WriteTargetIds(w, marks); Simulation.WriteTargetIds(w, burstTargets);
        }

        internal void Read(BinaryReader r, Simulation sim, Unit caster)
        {
            StoredCharge = r.ReadSingle(); Used = r.ReadBoolean(); Finishing = r.ReadBoolean();
            FinishDuration = r.ReadSingle();
            if (FinishDuration != FinisherDelay && FinishDuration != ZenitsuE.AirDuration)
                throw new InvalidDataException("Bad Zenitsu finisher duration.");
            LastFinisherTick = r.ReadInt64(); LastBurstTick = r.ReadInt64();
            LastRetaliationTick = r.ReadInt64(); LastChargePulseTick = r.ReadInt64(); talentPulseNext = r.ReadSingle();
            activeBreathCastTime = r.ReadSingle();
            activeBreathHealRemaining = r.ReadSingle();
            activeBreathChargeGranted = r.ReadSingle();
            retaliationCooldown = r.ReadSingle();
            float maxStored = MaxCharge + ZenitsuTalents.CapacityMaxChargeBonus;
            float maxBreathCast = Math.Max(CastTime, (MaxCharge * ZenitsuTalents.BreathHpPerCharge) / ZenitsuTalents.BreathHealPerSecond) + 0.01f;
            float maxBreathHeal = MaxCharge * ZenitsuTalents.BreathHpPerCharge + 0.1f;
            if (!(StoredCharge >= 0f && StoredCharge <= maxStored)
                || LastFinisherTick < -1 || LastFinisherTick > sim.Tick
                || LastBurstTick < -1 || LastBurstTick > sim.Tick
                || LastRetaliationTick < -1 || LastRetaliationTick > sim.Tick
                || LastChargePulseTick < -1 || LastChargePulseTick > sim.Tick
                || !(talentPulseNext >= 0f && talentPulseNext <= 20f)
                || !(activeBreathCastTime == 0f || (activeBreathCastTime >= CastTime - 1e-4f && activeBreathCastTime <= maxBreathCast))
                || !(activeBreathHealRemaining >= 0f && activeBreathHealRemaining <= maxBreathHeal)
                || !(activeBreathChargeGranted >= 0f && activeBreathChargeGranted <= MaxCharge + 0.01f)
                || !(retaliationCooldown >= 0f && retaliationCooldown <= ZenitsuTalents.RetaliationCooldown + 0.01f)
                || (Finishing && (LastFinisherTick < 0 || !(caster.LockRemaining > 0f && caster.LockRemaining <= FinishDuration))))
                throw new InvalidDataException("Bad Zenitsu reserve or finisher.");
            Simulation.ReadTargetIds(r, sim, marks, forbidId: caster.Id, unique: true, strictLessThanUnitCount: true, errMsg: "Bad Zenitsu mark target.");
            Simulation.ReadTargetIds(r, sim, burstTargets, forbidId: caster.Id, unique: true, strictLessThanUnitCount: true, errMsg: "Bad Zenitsu mark target.");
            if ((Finishing && marks.Count == 0) || (burstTargets.Count > 0 && LastBurstTick < 0))
                throw new InvalidDataException("Bad Zenitsu mark state.");
        }

        internal void ValidateDash(Unit caster)
        {
            bool markingDash = caster.Dash is DashState dash && dash.AbilityIndex >= 0
                && (caster.Abilities[dash.AbilityIndex] is ZenitsuChargedDash || caster.Abilities[dash.AbilityIndex] is ZenitsuF
                    || caster.Abilities[dash.AbilityIndex] is ZenitsuComboDash);
            if ((Finishing && (caster.Dash != null || caster.Casting != null || !caster.IsAlive))
                || (!Finishing && marks.Count > 0 && !markingDash)
                || (caster.Casting != this && (activeBreathCastTime != 0f || activeBreathHealRemaining != 0f || activeBreathChargeGranted != 0f)))
                throw new InvalidDataException("Zenitsu marks without an active dash or finisher.");
        }
    }
}
