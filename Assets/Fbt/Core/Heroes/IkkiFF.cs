// Created by ChatGPT/Codex.
using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum BoostDashStage : byte { None, Windup, Strike, Hold }

    // ikki_f.lua: one animation and control lock across two separate dash clocks.
    // shortcut: F-F is unlocked by F alone until the relic/item system exists.
    public sealed class IkkiFF : Ability
    {
        public const string Name = "ikki_f_f";
        public const float WindupDuration = 1.2f, WindupStartSpeed = 64f, WindupEndSpeed = 182f, HoldDuration = 0.2f;
        public const float WindupAnimationRate = 0.05f, StrikeAnimationRate = 0.7f;
        public float Distance { get; set; }
        public float Speed { get; set; }
        public float HitRadius { get; set; }
        public float ForwardRadius { get; set; }
        public int CombatLevel { get; set; }
        public float DamageMultiplier { get; set; }
        public float LostHealthPercent { get; set; }
        public float MissHealthPercent { get; set; }
        public float MissStunDuration { get; set; }
        public BoostDashStage Stage { get; private set; }
        public float HoldRemaining { get; private set; }
        // Created by ChatGPT/Codex: successful contacts survive dash completion for positional impact audio.
        readonly List<int> hitTargetIds = new List<int>();
        public IReadOnlyList<int> HitTargetIds => hitTargetIds;
        public bool Hit => hitTargetIds.Count > 0;
        public int SequenceId { get; private set; }
        public int StrikeEvent { get; private set; }
        public Vector2 Direction { get; private set; } = Vector2.UnitX;
        public Vector2 StrikeOrigin { get; private set; }
        public float StrikeClockScale { get; private set; } = 1f;
        readonly List<Order> buffered = new List<Order>();

        public static IkkiFF FromData() => new IkkiFF
        {
            Cooldown = HeroData.Value(Name, "custom_cooldown"),
            Distance = HeroData.Value(Name, "dash_distance"), Speed = HeroData.Value(Name, "dash_speed"),
            HitRadius = HeroData.Value(Name, "hit_radius"), ForwardRadius = HeroData.Value(Name, "hit_forward_radius"),
            CombatLevel = (int)Kv1.Float(HeroData.Ability(Name), "CombatLevel"),
            DamageMultiplier = HeroData.Value(Name, "damage_multiplier"), LostHealthPercent = HeroData.Value(Name, "lost_health_damage_pct"),
            MissHealthPercent = HeroData.Value(Name, "miss_health_loss_pct"), MissStunDuration = HeroData.Value(Name, "miss_stun_duration"),
        };

        public static IkkiFF Of(Unit unit)
        {
            if (unit == null) return null;
            var list = unit.Abilities;
            if (unit.Loadout == Loadouts.Ikki)
                return list.Count > 11 ? list[11] as IkkiFF : null;
            if (unit.Loadout != null) return null;
            for (int i = 0; i < list.Count; i++)
                if (list[i] is IkkiFF dash) return dash;
            return null;
        }
        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            IkkiCommon.Boosted(caster) && (!sim.Rounds.Enabled || caster.HasItem(ItemId.IkkiRelic));

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            // An instant cast can be countered by T before Execute; its new lock is then removed immediately.
            if (caster.IsStunned) return;
            // Use double here so a finite aim point cannot overflow while being normalized.
            double x = (double)target.Point.X - caster.Position.X;
            double y = (double)target.Point.Y - caster.Position.Y;
            double length = Math.Sqrt(x * x + y * y);
            Direction = length < 0.001 ? IkkiCommon.Forward(caster) : new Vector2((float)(x / length), (float)(y / length));
            Stage = BoostDashStage.Windup; HoldRemaining = 0f;
            caster.LockRemaining = WindupDuration;
            float distance = (WindupStartSpeed + WindupEndSpeed) * 0.5f * WindupDuration;
            sim.StartDash(caster, this, caster.Position + Direction * distance, WindupEndSpeed, new DashParams
            {
                Duration = WindupDuration, Level = 0, NoUnitHits = true,
                AccelerationDuration = WindupDuration, AccelerationStart = WindupStartSpeed / WindupEndSpeed,
            }, slowImmune: true);
            if (caster.Dash == null) { Cancel(caster); return; }
            hitTargetIds.Clear();
            SequenceId++;
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            hitTargetIds.Add(target.Id);
            sim.ApplyMagicalDamage(caster, target, caster.Agility * DamageMultiplier + (caster.MaxHealth - caster.Health) * LostHealthPercent / 100f);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (Stage == BoostDashStage.Windup)
            {
                if (!caster.IsAlive || caster.IsStunned || (reason != DashEnd.Completed && reason != DashEnd.Duration))
                { Cancel(caster); return; }
                Stage = BoostDashStage.Strike; StrikeOrigin = caster.Position;
                caster.LockRemaining = 0f; StrikeClockScale = 1f;
                sim.StartDash(caster, this, caster.Position + Direction * Distance, Speed, new DashParams
                {
                    Duration = Distance / Speed, HitRadius = HitRadius, ForwardRadius = ForwardRadius,
                    FrontOnly = true, CollisionRadius = HitRadius, Level = Simulation.BoostCombatLevel(caster, CombatLevel), StopOnHit = false,
                });
                if (caster.Dash == null) Cancel(caster);
                else StrikeEvent++;
                return;
            }
            if (Stage != BoostDashStage.Strike) return;
            // D releases its slow when the attack ends. The leftover rope keeps the underlying multiplier.
            StrikeClockScale = dash.Clock.Multiplier;
            bool hold = caster.IsAlive && !caster.IsStunned && reason != DashEnd.Stunned && reason != DashEnd.Interrupted;
            if (hold)
            {
                Stage = BoostDashStage.Hold; HoldRemaining = HoldDuration;
                caster.LockRemaining = Hit ? HoldDuration : 0f;
                if (!Hit)
                {
                    if (sim.IsAuthority)
                    {
                        // SetHealth in Lua: a cost, not damage; it neither kills nor breaks invisibility.
                        caster.Health = Math.Max(1f, caster.Health * (1f - MissHealthPercent / 100f));
                        sim.ApplyModifier<StunModifier>(caster, caster, MissStunDuration);
                    }
                    else caster.LockRemaining = MissStunDuration;
                }
            }
            else Cancel(caster);
            caster.modifiers.RemoveAll(m => m is CombatBoostModifier || m is IkkiComboTimeSlowModifier);
            sim.SyncTimeScales();
        }

        internal void StepHold(Unit caster, float dt)
        {
            if (Stage != BoostDashStage.Hold) return;
            HoldRemaining = Math.Max(0f, HoldRemaining - dt);
            if (HoldRemaining <= 0.0001f) Cancel(caster);
        }
        internal bool Buffer(Order order)
        {
            if (Stage == BoostDashStage.None || (Stage == BoostDashStage.Hold && !Hit)) return false;
            if (buffered.Count == 2) buffered.RemoveAt(0);
            buffered.Add(order); return true;
        }
        internal bool StepOrders(Simulation sim, Unit caster)
        {
            if (buffered.Count == 0 || !Simulation.CanAct(caster)) return false;
            var order = buffered[0]; buffered.RemoveAt(0);
            sim.Apply(caster, order); return true;
        }
        internal void Cancel(Unit caster, bool clearOrders = false)
        {
            if (Stage == BoostDashStage.Strike && caster.Dash != null) StrikeClockScale = caster.Dash.Clock.Multiplier;
            if (Stage != BoostDashStage.None) caster.LockRemaining = 0f;
            Stage = BoostDashStage.None; HoldRemaining = 0f;
            if (clearOrders) buffered.Clear();
        }

        internal override bool TryBufferOrder(Unit caster, Order order) => Buffer(order);
        internal override bool IsDirectOnlyActive(Unit caster) => Stage == BoostDashStage.Windup;
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => Cancel(caster, clearOrders: true);
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => Distance;
        public override float AreaHint => HitRadius;
        public override bool AimOnHudClick => true;
        public override int QueuedOrderCount(Unit caster, int abilityIndex)
        {
            int c = 0;
            for (int i = 0; i < buffered.Count; i++)
                if (buffered[i].Kind == OrderKind.Cast && buffered[i].AbilityIndex == abilityIndex) c++;
            return c;
        }

        internal override bool HasSnapshotState => Stage != BoostDashStage.None || HoldRemaining != 0f
            || SequenceId != 0 || StrikeEvent != 0 || Direction != Vector2.UnitX || StrikeOrigin != Vector2.Zero
            || StrikeClockScale != 1f || hitTargetIds.Count != 0 || buffered.Count != 0;
        internal override void WriteState(BinaryWriter w) => Write(w);
        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster) => Read(r, sim, caster);
        internal override void ResetSnapshotState()
        {
            Stage = BoostDashStage.None; HoldRemaining = 0f; SequenceId = StrikeEvent = 0;
            Direction = Vector2.UnitX; StrikeOrigin = Vector2.Zero; StrikeClockScale = 1f;
            hitTargetIds.Clear(); buffered.Clear();
        }
        internal override void ValidateSnapshotState(Unit caster) => ValidateState(caster);

        internal void Write(BinaryWriter w)
        {
            w.Write((byte)Stage); w.Write(HoldRemaining); w.Write(SequenceId); w.Write(StrikeEvent);
            w.Write(Direction.X); w.Write(Direction.Y); w.Write(StrikeOrigin.X); w.Write(StrikeOrigin.Y); w.Write(StrikeClockScale);
            // Created by ChatGPT/Codex: each contact carries its victim through snapshots, even after the dash ends.
            w.Write(hitTargetIds.Count);
            foreach (int id in hitTargetIds) w.Write(id);
            w.Write((byte)buffered.Count);
            foreach (var o in buffered) { w.Write((byte)o.Kind); w.Write(o.AbilityIndex); w.Write(o.Point.X); w.Write(o.Point.Y); w.Write(o.TargetUnitId); w.Write(o.Angle); }
        }
        internal void Read(BinaryReader r, Simulation sim, Unit caster)
        {
            Stage = (BoostDashStage)r.ReadByte(); HoldRemaining = r.ReadSingle();
            SequenceId = r.ReadInt32(); StrikeEvent = r.ReadInt32();
            Direction = new Vector2(r.ReadSingle(), r.ReadSingle()); StrikeOrigin = new Vector2(r.ReadSingle(), r.ReadSingle());
            StrikeClockScale = r.ReadSingle();
            if (Stage > BoostDashStage.Hold || !(HoldRemaining >= 0f && HoldRemaining <= HoldDuration)
                || (Stage != BoostDashStage.Hold && HoldRemaining != 0f) || SequenceId < 0 || StrikeEvent < 0 || StrikeEvent > SequenceId
                || !(Direction.LengthSquared() > 0.99f && Direction.LengthSquared() < 1.01f)
                || float.IsNaN(StrikeOrigin.X) || float.IsInfinity(StrikeOrigin.X) || float.IsNaN(StrikeOrigin.Y) || float.IsInfinity(StrikeOrigin.Y)
                || !(StrikeClockScale > 0f) || float.IsInfinity(StrikeClockScale)) throw new InvalidDataException("Bad boost dash sequence.");
            // Created by ChatGPT/Codex: blocks are not hits and a contact can only occur once per victim.
            hitTargetIds.Clear();
            int hitCount = r.ReadInt32();
            if (hitCount < 0 || hitCount >= sim.Units.Count || (StrikeEvent == 0 && hitCount != 0))
                throw new InvalidDataException("Bad boost dash hit count.");
            for (int i = 0; i < hitCount; i++)
            {
                int id = r.ReadInt32();
                if (id == caster.Id || sim.GetUnit(id) == null || hitTargetIds.Contains(id))
                    throw new InvalidDataException("Bad boost dash victim.");
                hitTargetIds.Add(id);
            }
            buffered.Clear(); int count = r.ReadByte();
            if (count > 2) throw new InvalidDataException("Bad boost dash order queue.");
            for (int i = 0; i < count; i++)
            {
                var kind = (OrderKind)r.ReadByte(); int ability = r.ReadInt32();
                var point = new Vector2(r.ReadSingle(), r.ReadSingle()); int target = r.ReadInt32();
                // Created by ChatGPT/Codex.
                float angle = r.ReadSingle();
                if ((kind != OrderKind.Move && kind != OrderKind.AttackMove && kind != OrderKind.Cast)
                    || float.IsNaN(point.X) || float.IsInfinity(point.X) || float.IsNaN(point.Y) || float.IsInfinity(point.Y)
                    || (kind == OrderKind.Cast && (ability < 0 || ability >= caster.Abilities.Count || caster.Abilities[ability].IsPassive))
                    || !float.IsFinite(angle) || (target != -1 && sim.GetUnit(target) == null)) throw new InvalidDataException("Bad buffered boost dash order.");
                buffered.Add(new Order(kind, point, ability, target, angle));
            }
        }
        internal void ValidateState(Unit caster)
        {
            bool moving = Stage == BoostDashStage.Windup || Stage == BoostDashStage.Strike;
            bool ownDash = caster.Dash != null && caster.Dash.AbilityIndex == caster.abilities.IndexOf(this);
            if (moving != ownDash || (!caster.IsAlive && (Stage != BoostDashStage.None || buffered.Count != 0))
                || (Stage != BoostDashStage.None && SequenceId == 0)
                || (Stage == BoostDashStage.Hold && HoldRemaining <= 0f)
                || (Stage == BoostDashStage.Windup && (Hit || !caster.Dash.Clock.SlowImmune || !caster.Dash.Params.NoUnitHits || caster.Dash.Params.Level != 0)))
                throw new InvalidDataException("Boost dash stage does not match its unit.");
        }
    }
}
