// Created by ChatGPT/Codex.
using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>The active reserve refill and the passive follow-up for charged dash hits.</summary>
    public sealed class ZenitsuD : Ability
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
        // Created by ChatGPT/Codex: E bursts at landing instead of the ordinary Q/W delay.
        public float FinishDuration { get; private set; } = FinisherDelay;
        public long LastFinisherTick { get; private set; } = -1;
        public long LastBurstTick { get; private set; } = -1;
        public IReadOnlyList<int> MarkedTargets => marks;
        public IReadOnlyList<int> BurstTargets => burstTargets;

        float markChargeGain;
        bool oncePerRound;
        readonly List<int> marks = new List<int>();
        readonly List<int> burstTargets = new List<int>();
        Order buffered;

        public static ZenitsuD Of(Unit unit) =>
            unit?.Loadout == Loadouts.Zenitsu ? (ZenitsuD)unit.Abilities[1] : null;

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

        internal void RemoveMark(int targetId) => marks.Remove(targetId);

        internal void MarkTarget(Unit target, float charge)
        {
            if (charge >= MarkMinCharge - 1e-4f) marks.Add(target.Id);
        }

        internal void FinishDash(Simulation sim, Unit caster, DashEnd reason, float delay = FinisherDelay)
        {
            if (marks.Count == 0) return;
            if (reason != DashEnd.Completed || !caster.IsAlive || caster.IsStunned)
            {
                marks.Clear();
                return;
            }
            Finishing = true;
            LastFinisherTick = sim.Tick;
            // Created by ChatGPT/Codex.
            FinishDuration = delay;
            caster.LockRemaining = delay;
        }

        internal bool Buffer(Order order)
        {
            if (!Finishing) return false;
            buffered = order;
            return true;
        }

        internal bool StepFinisher(Simulation sim, Unit caster)
        {
            if (!Finishing || caster.LockRemaining > 0f) return false;
            Finishing = false;
            burstTargets.Clear();
            LastBurstTick = sim.Tick;
            foreach (int id in marks)
            {
                var target = sim.GetUnit(id);
                if (target == null || !target.IsTargetable || target.IsProtected) continue;
                burstTargets.Add(id);
                if (target.IsDirectOnly) continue;
                float rawDamage = caster.Agility * DamageMultiplier;
                float damage = rawDamage * (1f - target.MagicResistance);
                float gain = EffectiveMarkChargeGain(caster) * caster.ResourceGainMultiplier;
                // Created by ChatGPT/Codex: a proc refills the active combo before falling back to the reserve.
                if (sim.PredictDamageHit(caster, target, damage, preResistanceAmount: rawDamage) && ZenitsuCombo.Of(caster)?.AddFlightCharge(gain) != true) AddCharge(gain);
                sim.ApplyModifier<StunModifier>(target, caster, StunDuration);
            }
            marks.Clear();
            var order = buffered;
            buffered = Order.None;
            return sim.Apply(caster, order);
        }

        internal void CancelFinisher(Unit caster)
        {
            if (Finishing) caster.LockRemaining = 0f;
            Finishing = false;
            buffered = Order.None;
            marks.Clear();
        }

        internal override bool TryBufferOrder(Unit caster, Order order) => Buffer(order);
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => CancelFinisher(caster);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override bool IsExhausted(Simulation sim, Unit caster) => !IsAvailable(sim.Wtf);
        public override int QueuedOrderCount(Unit caster, int abilityIndex) =>
            Finishing && buffered.Kind == OrderKind.Cast && buffered.AbilityIndex == abilityIndex ? 1 : 0;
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
            || marks.Count != 0 || burstTargets.Count != 0 || buffered.Kind != OrderKind.None;
        internal override void WriteState(BinaryWriter w) => Write(w);
        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster) => Read(r, sim, caster);
        internal override void ResetSnapshotState()
        {
            StoredCharge = 0f; Used = false; Finishing = false; FinishDuration = FinisherDelay;
            LastFinisherTick = LastBurstTick = -1; marks.Clear(); burstTargets.Clear(); buffered = Order.None;
        }
        internal override void ValidateSnapshotState(Unit caster) => ValidateDash(caster);

        internal void Write(BinaryWriter w)
        {
            w.Write(StoredCharge); w.Write(Used); w.Write(Finishing);
            // Created by ChatGPT/Codex.
            w.Write(FinishDuration);
            w.Write(LastFinisherTick); w.Write(LastBurstTick);
            WriteIds(w, marks); WriteIds(w, burstTargets);
            w.Write((byte)buffered.Kind);
            if (buffered.Kind == OrderKind.None) return;
            w.Write(buffered.Point.X); w.Write(buffered.Point.Y);
            w.Write(buffered.AbilityIndex); w.Write(buffered.TargetUnitId);
            // Created by ChatGPT/Codex.
            w.Write(buffered.Angle);
        }

        internal void Read(BinaryReader r, Simulation sim, Unit caster)
        {
            StoredCharge = r.ReadSingle(); Used = r.ReadBoolean(); Finishing = r.ReadBoolean();
            // Created by ChatGPT/Codex.
            FinishDuration = r.ReadSingle();
            if (FinishDuration != FinisherDelay && FinishDuration != ZenitsuE.AirDuration)
                throw new InvalidDataException("Bad Zenitsu finisher duration.");
            LastFinisherTick = r.ReadInt64(); LastBurstTick = r.ReadInt64();
            if (!(StoredCharge >= 0f && StoredCharge <= MaxCharge)
                || LastFinisherTick < -1 || LastFinisherTick > sim.Tick
                || LastBurstTick < -1 || LastBurstTick > sim.Tick
                || (Finishing && (LastFinisherTick < 0 || !(caster.LockRemaining > 0f && caster.LockRemaining <= FinishDuration))))
                throw new InvalidDataException("Bad Zenitsu reserve or finisher.");
            ReadIds(r, sim, caster.Id, marks); ReadIds(r, sim, caster.Id, burstTargets);
            if ((Finishing && marks.Count == 0) || (burstTargets.Count > 0 && LastBurstTick < 0))
                throw new InvalidDataException("Bad Zenitsu mark state.");

            var kind = (OrderKind)r.ReadByte();
            buffered = Order.None;
            if (kind == OrderKind.None) return;
            var point = new Vector2(r.ReadSingle(), r.ReadSingle());
            int ability = r.ReadInt32(), target = r.ReadInt32();
            // Created by ChatGPT/Codex.
            float angle = r.ReadSingle();
            if (!Finishing || !Simulation.IsFinite(point) || !float.IsFinite(angle)
                || (kind != OrderKind.Move && kind != OrderKind.AttackMove && kind != OrderKind.Cast)
                || (kind == OrderKind.Cast && (ability < 0 || ability >= caster.Abilities.Count))
                || (target != -1 && sim.GetUnit(target) == null))
                throw new InvalidDataException("Bad Zenitsu buffered order.");
            buffered = new Order(kind, point, ability, target, angle);
        }

        internal void ValidateDash(Unit caster)
        {
            // Created by ChatGPT/Codex.
            bool markingDash = caster.Dash is DashState dash && dash.AbilityIndex >= 0
                && (caster.Abilities[dash.AbilityIndex] is ZenitsuChargedDash || caster.Abilities[dash.AbilityIndex] is ZenitsuF
                    || caster.Abilities[dash.AbilityIndex] is ZenitsuComboDash);
            if ((Finishing && (caster.Dash != null || caster.Casting != null || !caster.IsAlive))
                || (!Finishing && marks.Count > 0 && !markingDash))
                throw new InvalidDataException("Zenitsu marks without an active dash or finisher.");
        }

        static void WriteIds(BinaryWriter w, List<int> ids)
        {
            w.Write(ids.Count);
            foreach (int id in ids) w.Write(id);
        }

        static void ReadIds(BinaryReader r, Simulation sim, int casterId, List<int> ids)
        {
            ids.Clear();
            int count = r.ReadInt32();
            if (count < 0 || count >= sim.Units.Count) throw new InvalidDataException("Bad Zenitsu mark count.");
            for (int i = 0; i < count; i++)
            {
                int id = r.ReadInt32();
                if (sim.GetUnit(id) == null || id == casterId || ids.Contains(id))
                    throw new InvalidDataException("Bad Zenitsu mark target.");
                ids.Add(id);
            }
        }
    }
}
