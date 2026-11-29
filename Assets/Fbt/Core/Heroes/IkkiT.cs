// Created by ChatGPT/Codex.
using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum HeavySlashStage : byte { None, Preparing, Windup, Swing, Recovery, Tail }

    public sealed class IkkiT : Ability
    {
        public const string Name = "ikki_t";
        public const float Windup = 0.5f, BoostedWindup = 0.2f, HitDelay = 0.16f;
        public const float Recovery = 1.34f, BoostedRecovery = 1.1f, Tail = 0.05f, SecondHitDelay = 1f;
        public int CombatLevel { get; set; }
        public float ReactionRadius { get; set; }
        public float HitRadius { get; set; }
        public float HitAngle { get; set; }
        public float SlowDuration { get; set; }
        public float MoveSlowPercent { get; set; }
        public float TurnSlowPercent { get; set; }
        public float DamageMultiplier { get; set; }
        public float SecondDamageMultiplier { get; set; }
        public float StunDuration { get; set; }
        public float SecondStunDuration { get; set; }
        public float DefenseDuration { get; set; }
        public float DefenseAngle { get; set; }
        public HeavySlashStage Stage { get; private set; }
        public float StageRemaining { get; private set; }
        public float CapturedRecovery { get; private set; }
        public int CastId { get; private set; }
        public int SwingEvent { get; private set; }
        public int StrikeEvent { get; private set; }
        public int SecondHitEvent { get; private set; }
        public IReadOnlyList<int> FirstHitIds => firstHitIds;
        public IReadOnlyList<int> SecondHitIds => secondHitIds;
        public bool Controls => Stage >= HeavySlashStage.Windup && Stage <= HeavySlashStage.Recovery;
        readonly List<int> firstHitIds = new List<int>(), secondHitIds = new List<int>();
        readonly List<Order> buffered = new List<Order>();
        readonly List<PendingHit> pending = new List<PendingHit>();
        sealed class PendingHit { public float Remaining; public readonly List<int> Targets = new List<int>(); }
        // Transient only inside the reaction's synchronous CompleteCast callback.
        bool reacting;
        // A reaction can complete preparation immediately, so recast-event deduplication cannot assume its full duration.
        protected override float MinCastTime => 0f;

        public static IkkiT FromData() => new IkkiT
        {
            CombatLevel = (int)Kv1.Float(HeroData.Ability(Name), "CombatLevel", 1f),
            CastTime = HeroData.Value(Name, "custom_cast_time"), Cooldown = HeroData.Value(Name, "custom_cooldown"),
            ReactionRadius = HeroData.Value(Name, "reaction_radius"), HitRadius = HeroData.Value(Name, "hit_radius"),
            HitAngle = HeroData.Value(Name, "hit_angle"), SlowDuration = HeroData.Value(Name, "slow_duration"),
            MoveSlowPercent = HeroData.Value(Name, "move_slow_pct"), TurnSlowPercent = HeroData.Value(Name, "turn_slow_pct"),
            DamageMultiplier = HeroData.Value(Name, "damage_multiplier"), SecondDamageMultiplier = HeroData.Value(Name, "second_hit_damage_multiplier"),
            StunDuration = HeroData.Value(Name, "stun_duration"), SecondStunDuration = HeroData.Value(Name, "second_hit_stun_duration"),
            DefenseDuration = HeroData.Value(Name, "duration"), DefenseAngle = HeroData.Value(Name, "defense_angle"),
        };

        public static IkkiT Of(Unit unit)
        {
            if (unit == null) return null;
            var list = unit.Abilities;
            if (unit.Loadout == Loadouts.Ikki)
                return list.Count > 10 ? list[10] as IkkiT : null;
            if (unit.Loadout != null) return null;
            for (int i = 0; i < list.Count; i++)
                if (list[i] is IkkiT t) return t;
            return null;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            Cancel(sim, caster);
            CastId++;
            Stage = HeavySlashStage.Preparing;
            foreach (var target in IkkiCommon.StrikeTargets(sim, caster, HitRadius, HitAngle, false))
                sim.ApplyHeavySlashSlow(target, caster, this);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            CapturedRecovery = IkkiCommon.Boosted(caster) ? BoostedRecovery : Recovery;
            Stage = HeavySlashStage.Windup;
            StageRemaining = IkkiCommon.Boosted(caster) ? BoostedWindup : Windup;
            if (reacting) { StartSwing(); Strike(sim, caster); }
            SetLock(caster);
        }

        internal void React(Simulation sim, Unit caster, Unit enemy)
        {
            if ((Stage != HeavySlashStage.Preparing && Stage != HeavySlashStage.Windup)
                || !caster.IsAlive || caster.IsStunned || !enemy.IsTargetable || enemy.IsProtected || enemy.Team == caster.Team
                || Vector2.DistanceSquared(caster.Position, enemy.Position) > ReactionRadius * ReactionRadius) return;
            if (caster.Casting == this)
            {
                reacting = true;
                sim.CompleteCast(caster);
                reacting = false;
            }
            else { StartSwing(); Strike(sim, caster); SetLock(caster); }
        }

        internal bool Buffer(Order order)
        {
            if (!Controls) return false;
            if (buffered.Count == 2) buffered.RemoveAt(0);
            buffered.Add(order);
            return true;
        }

        internal bool StepSequence(Simulation sim, Unit caster, float dt)
        {
            if (Stage >= HeavySlashStage.Windup)
            {
                StageRemaining -= dt;
                while (StageRemaining <= 0.0001f && Stage >= HeavySlashStage.Windup)
                {
                    float carry = StageRemaining;
                    switch (Stage)
                    {
                        case HeavySlashStage.Windup: StartSwing(); break;
                        case HeavySlashStage.Swing: Strike(sim, caster); break;
                        case HeavySlashStage.Recovery: Stage = HeavySlashStage.Tail; StageRemaining = Tail; break;
                        case HeavySlashStage.Tail: Stage = HeavySlashStage.None; StageRemaining = 0f; break;
                    }
                    if (Stage != HeavySlashStage.None) StageRemaining += carry;
                }
                SetLock(caster);
            }
            if (buffered.Count > 0 && Simulation.CanAct(caster))
            {
                var order = buffered[0]; buffered.RemoveAt(0);
                sim.Apply(caster, order);
                return true;
            }
            return false;
        }

        void SetLock(Unit caster)
        {
            caster.LockRemaining = Stage switch
            {
                HeavySlashStage.Windup => StageRemaining + HitDelay + CapturedRecovery,
                HeavySlashStage.Swing => StageRemaining + CapturedRecovery,
                HeavySlashStage.Recovery => StageRemaining,
                _ => 0f,
            };
        }

        void StartSwing() { Stage = HeavySlashStage.Swing; StageRemaining = HitDelay; SwingEvent++; }

        void Strike(Simulation sim, Unit caster)
        {
            Stage = HeavySlashStage.Recovery; StageRemaining = CapturedRecovery; StrikeEvent++;
            firstHitIds.Clear();
            sim.ApplyDefense(caster, caster, IkkiCommon.Level(caster, CombatLevel), DefenseDuration, DefenseAngle, ParryKind.Deflect, this);
            var next = new PendingHit { Remaining = SecondHitDelay };
            foreach (var target in IkkiCommon.StrikeTargets(sim, caster, HitRadius, HitAngle, false))
            {
                firstHitIds.Add(target.Id);
                sim.ApplyMagicalDamage(caster, target, caster.Agility * DamageMultiplier);
                if (!target.IsAlive) continue;
                sim.ApplyModifier<StunModifier>(target, caster, StunDuration);
                next.Targets.Add(target.Id);
            }
            if (next.Targets.Count > 0) pending.Add(next);
        }

        internal void StepSecondHits(Simulation sim, Unit caster)
        {
            bool hitThisTick = false;
            for (int i = 0; i < pending.Count;)
            {
                var hit = pending[i]; hit.Remaining -= Simulation.TickDt * caster.TimeScale;
                if (hit.Remaining > 0.0001f) { i++; continue; }
                if (!hitThisTick) { secondHitIds.Clear(); SecondHitEvent++; hitThisTick = true; }
                foreach (int id in hit.Targets)
                {
                    var target = sim.GetUnit(id);
                    if (target == null || !target.IsTargetable || target.IsProtected || target.IsDirectOnly) continue;
                    secondHitIds.Add(id);
                    sim.ApplyMagicalDamage(caster, target, caster.Agility * SecondDamageMultiplier);
                    sim.ApplyModifier<StunModifier>(target, caster, SecondStunDuration);
                }
                pending.RemoveAt(i);
            }
        }

        internal void ClearBufferedOrders() => buffered.Clear();

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster) => Cancel(sim, caster);
        internal void Cancel(Simulation sim, Unit caster)
        {
            if (Stage != HeavySlashStage.None && Stage <= HeavySlashStage.Swing) sim.RemoveHeavySlashSlows(caster, CastId);
            if (Controls) caster.LockRemaining = 0f;
            Stage = HeavySlashStage.None; StageRemaining = 0f;
            buffered.Clear();
        }

        internal override bool TryBufferOrder(Unit caster, Order order) => Buffer(order);
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => Cancel(sim, caster);
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => IkkiCommon.Level(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => HitRadius;
        public override int QueuedOrderCount(Unit caster, int abilityIndex)
        {
            int c = 0;
            for (int i = 0; i < buffered.Count; i++)
                if (buffered[i].Kind == OrderKind.Cast && buffered[i].AbilityIndex == abilityIndex) c++;
            return c;
        }
        public override bool HasTargetMark(Unit owner, int targetId, out float remainingSeconds)
        {
            for (int i = 0; i < pending.Count; i++)
                if (pending[i].Targets.Contains(targetId))
                {
                    remainingSeconds = pending[i].Remaining;
                    return true;
                }
            remainingSeconds = 0f;
            return false;
        }

        internal override bool HasSnapshotState => Stage != HeavySlashStage.None || StageRemaining != 0f || CapturedRecovery != 0f
            || CastId != 0 || SwingEvent != 0 || StrikeEvent != 0 || SecondHitEvent != 0
            || firstHitIds.Count != 0 || secondHitIds.Count != 0 || pending.Count != 0 || buffered.Count != 0;
        internal override void WriteState(BinaryWriter w) => Write(w);
        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster) => Read(r, sim, caster);
        internal override void ResetSnapshotState()
        {
            Stage = HeavySlashStage.None; StageRemaining = CapturedRecovery = 0f;
            CastId = SwingEvent = StrikeEvent = SecondHitEvent = 0;
            firstHitIds.Clear(); secondHitIds.Clear(); pending.Clear(); buffered.Clear();
        }

        internal void Write(BinaryWriter w)
        {
            w.Write((byte)Stage); w.Write(StageRemaining); w.Write(CapturedRecovery); w.Write(CastId);
            w.Write(SwingEvent); w.Write(StrikeEvent); w.Write(SecondHitEvent);
            WriteIds(w, firstHitIds); WriteIds(w, secondHitIds);
            w.Write(pending.Count);
            foreach (var hit in pending) { w.Write(hit.Remaining); WriteIds(w, hit.Targets); }
            w.Write((byte)buffered.Count);
            foreach (var order in buffered)
            {
                w.Write((byte)order.Kind); w.Write(order.AbilityIndex); w.Write(order.Point.X); w.Write(order.Point.Y); w.Write(order.TargetUnitId); w.Write(order.Angle);
            }
        }

        internal void Read(BinaryReader r, Simulation sim, Unit caster)
        {
            Stage = (HeavySlashStage)r.ReadByte(); StageRemaining = ReadTime(r); CapturedRecovery = ReadTime(r); CastId = r.ReadInt32();
            SwingEvent = r.ReadInt32(); StrikeEvent = r.ReadInt32(); SecondHitEvent = r.ReadInt32();
            if (Stage > HeavySlashStage.Tail || CastId < 0 || SwingEvent < 0 || StrikeEvent < 0 || SecondHitEvent < 0
                || SwingEvent > CastId || StrikeEvent > SwingEvent || SecondHitEvent > StrikeEvent
                || (Stage == HeavySlashStage.Preparing && caster.Casting != this)
                || (Stage >= HeavySlashStage.Windup && CapturedRecovery <= 0f)) throw new InvalidDataException("Bad heavy slash sequence.");
            ReadIds(r, sim, firstHitIds); ReadIds(r, sim, secondHitIds);
            pending.Clear(); int count = r.ReadInt32();
            if (count < 0 || count > 32) throw new InvalidDataException("Bad delayed slash count.");
            for (int i = 0; i < count; i++)
            {
                var hit = new PendingHit { Remaining = ReadTime(r) };
                ReadIds(r, sim, hit.Targets); pending.Add(hit);
            }
            buffered.Clear(); count = r.ReadByte();
            if (count > 2) throw new InvalidDataException("Bad heavy slash order queue.");
            for (int i = 0; i < count; i++)
            {
                var kind = (OrderKind)r.ReadByte(); int ability = r.ReadInt32();
                var point = new Vector2(r.ReadSingle(), r.ReadSingle()); int target = r.ReadInt32();
                // Created by ChatGPT/Codex.
                float angle = r.ReadSingle();
                if ((kind != OrderKind.Move && kind != OrderKind.AttackMove && kind != OrderKind.Cast)
                    || float.IsNaN(point.X) || float.IsInfinity(point.X) || float.IsNaN(point.Y) || float.IsInfinity(point.Y)
                    || (kind == OrderKind.Cast && (ability < 0 || ability >= caster.Abilities.Count || caster.Abilities[ability].IsPassive))
                    || !float.IsFinite(angle) || (target != -1 && sim.GetUnit(target) == null)) throw new InvalidDataException("Bad buffered slash order.");
                buffered.Add(new Order(kind, point, ability, target, angle));
            }
        }

        static float ReadTime(BinaryReader r)
        {
            float value = r.ReadSingle();
            return value >= 0f && !float.IsInfinity(value) ? value : throw new InvalidDataException("Bad heavy slash timer.");
        }
        static void WriteIds(BinaryWriter w, List<int> ids) { w.Write(ids.Count); foreach (int id in ids) w.Write(id); }
        static void ReadIds(BinaryReader r, Simulation sim, List<int> ids)
        {
            ids.Clear(); int count = r.ReadInt32();
            if (count < 0 || count > sim.Units.Count) throw new InvalidDataException("Bad heavy slash targets.");
            for (int i = 0; i < count; i++)
            {
                int id = r.ReadInt32();
                if (sim.GetUnit(id) == null) throw new InvalidDataException("Bad heavy slash target.");
                ids.Add(id);
            }
        }
    }

    public sealed class HeavySlashSlowModifier : Modifier
    {
        public int CastId { get; internal set; }
        public float MovePercent { get; internal set; }
        public float TurnPercent { get; internal set; }
        public override float MoveSpeedPercent => -MovePercent;
        public override float TurnRatePercent => -TurnPercent;
        internal override void Write(BinaryWriter w) { w.Write(CastId); w.Write(MovePercent); w.Write(TurnPercent); }
        internal override void Read(BinaryReader r)
        {
            CastId = r.ReadInt32(); MovePercent = r.ReadSingle(); TurnPercent = r.ReadSingle();
            if (CastId < 1 || IkkiT.Of(Caster) == null || !(MovePercent >= 0f && MovePercent <= 100f) || !(TurnPercent >= 0f && TurnPercent <= 100f))
                throw new InvalidDataException("Bad heavy slash slow.");
        }
    }

    public sealed partial class Simulation
    {
        internal void ApplyHeavySlashSlow(Unit target, Unit caster, IkkiT ability)
        {
            if (!IsAuthority || target.IsComboProtected && target.Team != caster.Team) return;
            target.modifiers.Add(new HeavySlashSlowModifier { Parent = target, Caster = caster, Remaining = ability.SlowDuration,
                CastId = ability.CastId, MovePercent = ability.MoveSlowPercent, TurnPercent = ability.TurnSlowPercent });
        }
        internal void RemoveHeavySlashSlows(Unit caster, int castId)
        {
            if (IsAuthority) foreach (var u in units)
                u.modifiers.RemoveAll(m => m is HeavySlashSlowModifier slow && slow.Caster == caster && slow.CastId == castId);
        }
        internal void NotifyCastStarted(Unit caster)
        {
            foreach (var u in units) if (u != caster) IkkiT.Of(u)?.React(this, u, caster);
        }
    }
}
