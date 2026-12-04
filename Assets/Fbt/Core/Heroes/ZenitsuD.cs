using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>The active reserve refill and the passive follow-up for charged dash hits.</summary>
    public sealed class ZenitsuD : Ability, IRewindableResourceAbility
    {
        public const float FinisherDelay = 0.6f;
        public const float FinisherRate = 0.75f;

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
        public IReadOnlyList<int> MarkedTargets => marks;
        public IReadOnlyList<int> BurstTargets => burstTargets;

        internal float markChargeGain;
        bool oncePerRound;
        readonly List<int> marks = new List<int>();
        readonly List<int> burstTargets = new List<int>();
        readonly List<int> finisherScratch = new List<int>();

        public static ZenitsuD Of(Unit unit) => unit?.FindAbility<ZenitsuD>();

        float IRewindableResourceAbility.CaptureClockResource() => StoredCharge;
        void IRewindableResourceAbility.RestoreClockResource(float saved) => StoredCharge = Math.Clamp(saved, 0f, MaxCharge);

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

        public float EffectiveMarkChargeGain(Unit caster) =>
            caster != null && caster.HasItem(ItemId.ZenitsuRelic) ? ItemCatalog.ZenitsuRelicMarkChargeGain : markChargeGain;

        public bool IsAvailable(bool wtf) => !Used || wtf;
        protected internal override bool CanCast(Simulation sim, Unit caster) => IsAvailable(sim.Wtf);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (oncePerRound && !sim.Wtf) Used = true;
            if (!caster.IsStunned) AddCharge(ChargeGain * caster.ResourceGainMultiplier);
        }

        internal void AddCharge(float charge) => StoredCharge = Math.Min(MaxCharge, StoredCharge + charge);

        internal float TakeCharge(float maximum)
        {
            float spent = Math.Min(StoredCharge, maximum);
            StoredCharge -= spent;
            return spent;
        }

        public bool HasMark(int targetId) => marks.Contains(targetId);

        internal void RemoveMark(int targetId)
        {
            if (marks.Remove(targetId) && marks.Count == 0)
                Finishing = false;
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
                if (target == null || !target.IsTargetable || target.IsProtected || target.IsComboProtected || target.IsDirectOnly) continue;
                burstTargets.Add(id);
                float rawDamage = caster.Agility * DamageMultiplier;
                float damage = rawDamage * (1f - target.MagicResistance);
                float gain = EffectiveMarkChargeGain(caster) * caster.ResourceGainMultiplier;
                if (sim.PredictDamageHit(caster, target, damage, preResistanceAmount: rawDamage) && ZenitsuCombo.Of(caster)?.AddFlightCharge(gain) != true) AddCharge(gain);
                sim.ApplyModifier<StunModifier>(target, caster, StunDuration);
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

        internal override bool StepPostTurn(Simulation sim, Unit caster, float dt) => StepFinisher(sim, caster);
        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (Finishing) CancelFinisher(caster);
        }
        internal override void CancelActive(Simulation sim, Unit caster) => CancelFinisher(caster);
        internal override void ResetRoundUsage() => Used = false;
        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            StoredCharge = 0f;
            Used = false;
            CancelFinisher(caster);
        }
        internal override void OnEnemyStrongDispelled(Unit dispelledTarget) => RemoveMark(dispelledTarget.Id);
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => CancelFinisher(caster);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override bool IsExhausted(Simulation sim, Unit caster) => !IsAvailable(sim.Wtf);
        public override bool HasTargetMark(Unit owner, int targetId, out float remainingSeconds)
        {
            if (!HasMark(targetId)) { remainingSeconds = 0f; return false; }
            remainingSeconds = Finishing && owner != null ? owner.LockRemaining : -1f;
            return true;
        }
        public override bool TryGetResourceBar(Unit caster, out ResourceBarState state)
        {
            float value = StoredCharge;
            float t1 = 0f, t2 = 3f, t3 = 6f;
            if (caster.Casting is ZenitsuChargedDash cd)
            {
                value += cd.CastTime - caster.CastRemaining;
                t1 = MarkMinCharge;
                t2 = cd.CastTime * 0.5f;
                t3 = cd.CastTime;
            }
            else if (caster.Casting is ZenitsuF f)
            {
                value += f.GatheredCharge(caster);
                t2 = 0f;
                t3 = f.MaxCharge;
            }
            state = new ResourceBarState(ResourceBarStyle.Charge, Math.Min(MaxCharge, value), StoredCharge, MaxCharge, t1, t2, t3, 1f);
            return true;
        }

        internal override bool HasSnapshotState => StoredCharge != 0f || Used || Finishing
            || FinishDuration != FinisherDelay || LastFinisherTick != -1 || LastBurstTick != -1
            || marks.Count != 0 || burstTargets.Count != 0;
        internal override void WriteState(BinaryWriter w) => Write(w);
        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster) => Read(r, sim, caster);
        internal override void ResetSnapshotState()
        {
            StoredCharge = 0f; Used = false; Finishing = false; FinishDuration = FinisherDelay;
            LastFinisherTick = LastBurstTick = -1; marks.Clear(); burstTargets.Clear();
        }
        internal override void ValidateSnapshotState(Unit caster) => ValidateDash(caster);

        internal void Write(BinaryWriter w)
        {
            w.Write(StoredCharge); w.Write(Used); w.Write(Finishing);
            w.Write(FinishDuration);
            w.Write(LastFinisherTick); w.Write(LastBurstTick);
            Simulation.WriteTargetIds(w, marks); Simulation.WriteTargetIds(w, burstTargets);
        }

        internal void Read(BinaryReader r, Simulation sim, Unit caster)
        {
            StoredCharge = r.ReadSingle(); Used = r.ReadBoolean(); Finishing = r.ReadBoolean();
            FinishDuration = r.ReadSingle();
            if (FinishDuration != FinisherDelay && FinishDuration != ZenitsuE.AirDuration)
                throw new InvalidDataException("Bad Zenitsu finisher duration.");
            LastFinisherTick = r.ReadInt64(); LastBurstTick = r.ReadInt64();
            if (!(StoredCharge >= 0f && StoredCharge <= MaxCharge)
                || LastFinisherTick < -1 || LastFinisherTick > sim.Tick
                || LastBurstTick < -1 || LastBurstTick > sim.Tick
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
                || (!Finishing && marks.Count > 0 && !markingDash))
                throw new InvalidDataException("Zenitsu marks without an active dash or finisher.");
        }
    }
}
