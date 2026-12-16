using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum HeavySlashStage : byte { None, Preparing, Windup, Swing, Recovery, Tail }

    public sealed class IkkiT : Ability, IRightClickToggleAbility, IEnemyCastReactionAbility, IParryRedirectAbility
    {
        public const string Name = "ikki_t";
        public const float Windup = 0.5f, BoostedWindup = 0.2f, HitDelay = 0.16f;
        public const float Recovery = 1.34f, BoostedRecovery = 1.1f, Tail = 0.05f, SecondHitDelay = 1f;
        public const float MaxTeleportSearchRadius = 500f, TeleportBehindDistance = 275f;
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
        public float CapturedCharge { get; private set; }
        public int CastId { get; private set; }
        public int SwingEvent { get; private set; }
        public int StrikeEvent { get; private set; }
        public int SecondHitEvent { get; private set; }
        public IReadOnlyList<int> FirstHitIds => firstHitIds;
        public IReadOnlyList<int> SecondHitIds => secondHitIds;
        public bool Controls => Stage >= HeavySlashStage.Windup && Stage <= HeavySlashStage.Recovery;
        readonly List<int> firstHitIds = new List<int>(), secondHitIds = new List<int>();
        readonly List<PendingHit> pending = new List<PendingHit>();
        readonly List<PendingHit> pendingPool = new List<PendingHit>(4);
        sealed class PendingHit { public float Remaining; public readonly List<int> Targets = new List<int>(); }

        PendingHit RentPendingHit()
        {
            if (pendingPool.Count > 0)
            {
                int last = pendingPool.Count - 1;
                var h = pendingPool[last];
                pendingPool.RemoveAt(last);
                h.Targets.Clear();
                return h;
            }
            return new PendingHit();
        }

        void ReturnPendingHit(PendingHit h)
        {
            if (h == null) return;
            h.Remaining = 0f;
            h.Targets.Clear();
            if (pendingPool.Count < 8)
                pendingPool.Add(h);
        }

        void ClearPendingHits()
        {
            for (int i = 0; i < pending.Count; i++)
                ReturnPendingHit(pending[i]);
            pending.Clear();
        }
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

        public override float EffectiveCooldown(Unit caster) =>
            IkkiTalents.ScaleCooldown(caster, Cooldown, IkkiTalents.HasFirstLevelEye(caster) ? IkkiTalents.FirstLevelEyeTCooldownReduction : 0f);
        public override float CastTimeFor(Unit caster) => IkkiCommon.ApplyCastReduction(caster, CastTime);
        public override float CastAnimationRateScale(Unit caster) => IkkiCommon.CastAnimScale(caster, CastTime);
        public bool CursorAim { get; internal set; }
        public override bool IsToggleOn(Unit caster) => CursorAim;
        public override bool SupportsHoldChargeRelease(Unit caster) => IkkiTalents.HasPhantomStrike(caster);
        public override bool AimOnHudClickFor(Unit caster) => CursorAim;
        public bool CanRightClickToggle(Unit caster) => true;
        public bool ToggleRightClickMode(Simulation sim, Unit caster) { CursorAim = !CursorAim; return true; }

        public float ChargeProgress(Unit caster)
        {
            float total = CastTimeFor(caster);
            if (caster == null || total <= 1e-4f) return 1f;
            return caster.CastRemaining <= 1e-4f ? 1f : Math.Clamp(1f - caster.CastRemaining / total, 0f, 1f);
        }

        public float CurrentSearchRadius(Unit caster) =>
            IkkiTalents.HasPhantomStrike(caster)
                ? MaxTeleportSearchRadius * (caster?.Casting == this ? ChargeProgress(caster) : CapturedCharge)
                : 0f;

        public override bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            (caster.Casting == this && Stage == HeavySlashStage.Preparing && IkkiTalents.HasPhantomStrike(caster)
                && caster.IsAlive && !caster.IsStunned)
            || base.CanUseInCurrentState(sim, caster);

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            if (caster.Casting == this && Stage == HeavySlashStage.Preparing && IkkiTalents.HasPhantomStrike(caster)
                && caster.IsAlive && !caster.IsStunned)
            {
                sim.CompleteCast(caster, notifyReaction: true);
                handled = true;
                return true;
            }
            handled = false;
            return false;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            Cancel(sim, caster);
            if (CursorAim
                && Simulation.TryDirection(caster.Position, caster.CastTarget.Point, out var dir, out _))
                Simulation.Face(caster, dir, instant: true);
            CastId++;
            Stage = HeavySlashStage.Preparing;
            foreach (var target in IkkiCommon.StrikeTargets(sim, caster, HitRadius, HitAngle, false))
                sim.ApplyHeavySlashSlow(target, caster, this);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            CapturedRecovery = IkkiCommon.Boosted(caster) ? BoostedRecovery : Recovery;
            CapturedCharge = IkkiTalents.HasPhantomStrike(caster) ? ChargeProgress(caster) : 0f;
            Stage = HeavySlashStage.Windup;
            StageRemaining = IkkiCommon.Boosted(caster) ? BoostedWindup : Windup;
            if (reacting || IkkiTalents.HasPhantomStrike(caster)) { StartSwing(sim, caster); Strike(sim, caster); }
            SetLock(caster);
        }

        void IEnemyCastReactionAbility.OnEnemyCastStarted(Simulation sim, Unit owner, Unit enemy, bool isItem) =>
            React(sim, owner, enemy, isItem);

        internal void React(Simulation sim, Unit caster, Unit enemy, bool isItem = false)
        {
            if (isItem && !IkkiTalents.HasPhantomStrike(caster)) return;
            if ((Stage != HeavySlashStage.Preparing && Stage != HeavySlashStage.Windup)
                || !caster.IsAlive || caster.IsStunned || !sim.CanHitEnemy(caster, enemy, isDirect: true)
                || Vector2.DistanceSquared(caster.Position, sim.SeenPosition(caster, enemy)) > ReactionRadius * ReactionRadius) return;
            if (caster.Casting == this)
            {
                reacting = true;
                sim.CompleteCast(caster);
                reacting = false;
            }
            else { StartSwing(sim, caster); Strike(sim, caster); SetLock(caster); }
        }

        internal bool StepSequence(Simulation sim, Unit caster, float dt)
        {
            if (Stage >= HeavySlashStage.Windup)
            {
                bool wasControlled = Controls;
                StageRemaining -= dt;
                while (StageRemaining <= 0.0001f && Stage >= HeavySlashStage.Windup)
                {
                    float carry = StageRemaining;
                    switch (Stage)
                    {
                        case HeavySlashStage.Windup: StartSwing(sim, caster); break;
                        case HeavySlashStage.Swing: Strike(sim, caster); break;
                        case HeavySlashStage.Recovery: Stage = HeavySlashStage.Tail; StageRemaining = Tail; break;
                        case HeavySlashStage.Tail: Stage = HeavySlashStage.None; StageRemaining = 0f; break;
                    }
                    if (Stage != HeavySlashStage.None) StageRemaining += carry;
                }
                if (Controls) SetLock(caster);
                else if (wasControlled) caster.LockRemaining = 0f;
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

        void StartSwing(Simulation sim, Unit caster)
        {
            if (IkkiTalents.HasPhantomStrike(caster) && CapturedCharge > 1e-4f)
                TryTeleportBehindEnemy(sim, caster, MaxTeleportSearchRadius * CapturedCharge);
            CapturedCharge = 0f;
            Stage = HeavySlashStage.Swing;
            StageRemaining = HitDelay;
            SwingEvent++;
        }

        protected internal override void OnDefenseParried(Simulation sim, Unit caster, Vector2 travel) =>
            IkkiTalents.OnParry(caster);

        bool IParryRedirectAbility.TryChooseParryRedirectTarget(Simulation sim, Unit defender, Unit attacker, Vector2 attackPosition, out Unit redirectTarget) =>
            IkkiTalents.TryChooseParryRedirectTarget(sim, defender, attacker, attackPosition, out redirectTarget);

        void TryTeleportBehindEnemy(Simulation sim, Unit caster, float searchRadius)
        {
            float r2 = searchRadius * searchRadius;
            Unit best = null;
            float bestDistSq = float.PositiveInfinity;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!sim.CanHitEnemy(caster, u, isDirect: false) || !sim.IsVisibleTo(u, caster)) continue;
                float d2 = Vector2.DistanceSquared(caster.Position, sim.SeenPosition(caster, u));
                if (d2 <= r2 && d2 < bestDistSq)
                {
                    bestDistSq = d2;
                    best = u;
                }
            }
            if (best == null) return;
            var enemyPos = best.Position;
            var behindDir = -Simulation.SafeForward(best);
            var desired = enemyPos + behindDir * TeleportBehindDistance;
            caster.Knockback = null;
            sim.DisplaceUnit(caster, this);
            sim.RecordBlink(caster, caster.Position);
            caster.Position = sim.FindClearSpace(caster, sim.ClampBlink(caster.Position, desired));
            caster.LastTeleportTick = sim.Tick;
            if (Simulation.TryDirection(caster.Position, enemyPos, out var toEnemy, out _))
                Simulation.Face(caster, toEnemy, instant: true);
            else
                Simulation.Face(caster, -behindDir, instant: true);
        }

        void Strike(Simulation sim, Unit caster)
        {
            Stage = HeavySlashStage.Recovery; StageRemaining = CapturedRecovery; StrikeEvent++;
            firstHitIds.Clear();
            var parry = IkkiTalents.HasBladeParry(caster) ? ParryKind.Deflect : ParryKind.None;
            sim.ApplyDefense(caster, caster, IkkiCommon.DefenseLevel(caster, CombatLevel, parry), DefenseDuration, DefenseAngle, parry, this);
            var next = RentPendingHit();
            next.Remaining = SecondHitDelay;
            float raw = caster.Agility * DamageMultiplier + IkkiTalents.BonusLostHealthDamage(caster);
            foreach (var target in IkkiCommon.StrikeTargets(sim, caster, HitRadius, HitAngle, false))
            {
                float dealt = sim.ApplyMagicalDamage(caster, target, raw);
                if (sim.WasHitCountered(caster, target, dealt)) continue;
                firstHitIds.Add(target.Id);
                if (dealt > 0f || (!sim.IsAuthority && raw > 0f && caster.OutgoingDamageMultiplier > 0f))
                    IkkiTalents.OnSkillHit(caster, isQ: false);
                if (!target.IsAlive || target.IsProtected || target.IsComboProtected) continue;
                sim.ApplyModifier<StunModifier>(target, caster, StunDuration);
                next.Targets.Add(target.Id);
            }
            if (next.Targets.Count > 0) pending.Add(next);
            else ReturnPendingHit(next);
        }

        internal void StepSecondHits(Simulation sim, Unit caster)
        {
            bool hitThisTick = false;
            for (int i = 0; i < pending.Count;)
            {
                var hit = pending[i]; hit.Remaining -= Simulation.TickDt * caster.TimeScale;
                if (hit.Remaining > 0.0001f) { i++; continue; }
                if (!hitThisTick) { secondHitIds.Clear(); SecondHitEvent++; hitThisTick = true; }
                pending.RemoveAt(i);
                float raw = caster.Agility * SecondDamageMultiplier + IkkiTalents.BonusLostHealthDamage(caster);
                for (int t = 0; t < hit.Targets.Count; t++)
                {
                    int id = hit.Targets[t];
                    var target = sim.GetUnit(id);
                    if (target == null || !target.IsTargetable || target.IsProtected || sim.IsDirectOnlyFrom(target, caster.Team) || target.IsComboProtected) continue;
                    float dealt = sim.ApplyMagicalDamage(caster, target, raw);
                    if (sim.WasHitCountered(caster, target, dealt)) continue;
                    secondHitIds.Add(id);
                    if (dealt > 0f || (!sim.IsAuthority && raw > 0f && caster.OutgoingDamageMultiplier > 0f))
                        IkkiTalents.OnSkillHit(caster, isQ: false);
                    sim.ApplyModifier<StunModifier>(target, caster, SecondStunDuration);
                }
                ReturnPendingHit(hit);
            }
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster) => Cancel(sim, caster);
        internal void Cancel(Simulation sim, Unit caster)
        {
            if (Stage != HeavySlashStage.None && Stage <= HeavySlashStage.Swing) sim.RemoveHeavySlashSlows(caster, CastId);
            if (Controls) caster.LockRemaining = 0f;
            Stage = HeavySlashStage.None; StageRemaining = 0f; CapturedCharge = 0f;
            caster.ClearBufferedOrders();
        }

        internal override void StepAlways(Simulation sim, Unit caster) => StepSecondHits(sim, caster);
        internal override bool StepPostTurn(Simulation sim, Unit caster, float dt) => StepSequence(sim, caster, dt);
        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (!subTick) Cancel(sim, caster);
        }
        internal override void CancelActive(Simulation sim, Unit caster) => Cancel(sim, caster);
        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            Cancel(sim, caster);
            ClearPendingHits();
        }
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => Cancel(sim, caster);
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => IkkiCommon.Level(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => HitRadius;
        public override float RangeHintFor(Unit caster) =>
            IkkiTalents.HasPhantomStrike(caster) ? MaxTeleportSearchRadius : HitRadius;
        public override float AmbientRangeHintFor(Unit caster) =>
            caster != null && caster.IsAlive && caster.Casting == this && Stage == HeavySlashStage.Preparing
            && IkkiTalents.HasPhantomStrike(caster)
                ? CurrentSearchRadius(caster)
                : 0f;
        public override bool CastCountsUpFor(Unit caster) => IkkiTalents.HasPhantomStrike(caster);
        public override float CastDisplayValue(Unit caster) =>
            IkkiTalents.HasPhantomStrike(caster) ? ChargeProgress(caster) * CastTimeFor(caster) : caster.CastRemaining;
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

        internal override bool HasSnapshotState => CursorAim || Stage != HeavySlashStage.None || StageRemaining != 0f || CapturedRecovery != 0f
            || CapturedCharge != 0f || CastId != 0 || SwingEvent != 0 || StrikeEvent != 0 || SecondHitEvent != 0
            || firstHitIds.Count != 0 || secondHitIds.Count != 0 || pending.Count != 0;
        internal override void WriteState(BinaryWriter w) => Write(w);
        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster) => Read(r, sim, caster);
        internal override void ResetSnapshotState()
        {
            CursorAim = false;
            Stage = HeavySlashStage.None; StageRemaining = CapturedRecovery = CapturedCharge = 0f;
            CastId = SwingEvent = StrikeEvent = SecondHitEvent = 0;
            firstHitIds.Clear(); secondHitIds.Clear(); ClearPendingHits();
        }

        internal void Write(BinaryWriter w)
        {
            w.Write(CursorAim);
            w.Write((byte)Stage); w.Write(StageRemaining); w.Write(CapturedRecovery); w.Write(CapturedCharge); w.Write(CastId);
            w.Write(SwingEvent); w.Write(StrikeEvent); w.Write(SecondHitEvent);
            Simulation.WriteTargetIds(w, firstHitIds); Simulation.WriteTargetIds(w, secondHitIds);
            w.Write(pending.Count);
            foreach (var hit in pending) { w.Write(hit.Remaining); Simulation.WriteTargetIds(w, hit.Targets); }
        }

        internal void Read(BinaryReader r, Simulation sim, Unit caster)
        {
            CursorAim = r.ReadBoolean();
            Stage = (HeavySlashStage)r.ReadByte(); StageRemaining = ReadTime(r); CapturedRecovery = ReadTime(r); CapturedCharge = r.ReadSingle(); CastId = r.ReadInt32();
            SwingEvent = r.ReadInt32(); StrikeEvent = r.ReadInt32(); SecondHitEvent = r.ReadInt32();
            if (Stage > HeavySlashStage.Tail || !(CapturedCharge >= 0f && CapturedCharge <= 1f) || CastId < 0 || SwingEvent < 0 || StrikeEvent < 0 || SecondHitEvent < 0
                || SwingEvent > CastId || StrikeEvent > SwingEvent || SecondHitEvent > StrikeEvent
                || (Stage == HeavySlashStage.Preparing && caster.Casting != this)
                || (Stage >= HeavySlashStage.Windup && CapturedRecovery <= 0f)) throw new InvalidDataException("Bad heavy slash sequence.");
            Simulation.ReadTargetIds(r, sim, firstHitIds, errMsg: "Bad heavy slash targets.");
            Simulation.ReadTargetIds(r, sim, secondHitIds, errMsg: "Bad heavy slash targets.");
            int count = r.ReadInt32();
            if (count < 0 || count > 32) throw new InvalidDataException("Bad delayed slash count.");
            for (int i = 0; i < count; i++)
            {
                PendingHit hit;
                if (i < pending.Count)
                {
                    hit = pending[i];
                }
                else
                {
                    hit = RentPendingHit();
                    pending.Add(hit);
                }
                hit.Remaining = ReadTime(r);
                Simulation.ReadTargetIds(r, sim, hit.Targets, errMsg: "Bad heavy slash targets.");
            }
            if (pending.Count > count)
            {
                for (int i = count; i < pending.Count; i++)
                    ReturnPendingHit(pending[i]);
                pending.RemoveRange(count, pending.Count - count);
            }
        }

        static float ReadTime(BinaryReader r)
        {
            float value = r.ReadSingle();
            return value >= 0f && !float.IsInfinity(value) ? value : throw new InvalidDataException("Bad heavy slash timer.");
        }
    }

    public sealed class HeavySlashSlowModifier : Modifier
    {
        public int CastId { get; internal set; }
        public float MovePercent { get; internal set; }
        public float TurnPercent { get; internal set; }
        public override float MoveSpeedPercent => -MovePercent;
        public override float TurnRatePercent => -TurnPercent;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;
        internal override bool RemovedOnCasterLoadoutChange => true;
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
            if (!IsAuthority) return;
            for (int uIdx = 0; uIdx < units.Count; uIdx++)
            {
                var mods = units[uIdx].modifiers;
                for (int i = mods.Count - 1; i >= 0; i--)
                    if (mods[i] is HeavySlashSlowModifier slow && slow.Caster == caster && slow.CastId == castId)
                        mods.RemoveAt(i);
            }
        }
    }
}
