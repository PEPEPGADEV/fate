using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum RohanStandAction : byte
    {
        Idle = 0,
        Summon = 1,
        RipPage = 2,
        OpenBook = 3,
        Returning = 4,
        RushToTarget = 5,
        GrabScruff = 6,
        ThrowRelease = 7,
    }

    /// <summary>Core ability carried by Heaven's Door (<see cref="Loadouts.RohanStand"/>): marks the Stand as a shared-health companion and replicates its active animation pose.</summary>
    public sealed class RohanStandCore : Ability
    {
        public override bool IsPassive => true;
        internal override bool SharesOwnerHealth => true;

        public RohanStandAction Action { get; internal set; }
        public float ActionRemaining { get; internal set; }
        public Vector2 ActionTarget { get; internal set; }

        public static RohanStandCore Of(Unit stand) => stand?.FindAbility<RohanStandCore>();

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target)
        {
            var owner = sim?.HealthPoolUnit(caster);
            return RohanR.Of(owner)?.EstimateStandDashHitDamage(sim, owner, caster, dash, target) ?? 0f;
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            var owner = sim?.HealthPoolUnit(caster);
            RohanR.Of(owner)?.OnStandDashHit(sim, owner, caster, target);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            var owner = sim?.HealthPoolUnit(caster);
            RohanR.Of(owner)?.OnStandDashFinish(sim, owner, caster, dash, reason);
        }

        internal override bool TryResolveDelegatedAttackAbility(Simulation sim, Unit unit, out Unit ownerHero, out Ability heroAbility)
        {
            ownerHero = sim?.HealthPoolUnit(unit);
            if (ownerHero == null) { heroAbility = null; return false; }
            heroAbility = RohanR.Of(ownerHero);
            return heroAbility != null;
        }

        internal void SetAction(RohanStandAction action, float duration, Vector2 target)
        {
            Action = action;
            ActionRemaining = Math.Max(0f, duration);
            ActionTarget = Simulation.IsFinite(target) ? target : default;
        }

        internal override bool HasSnapshotState => Action != RohanStandAction.Idle || ActionRemaining > 0f;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Action);
            w.Write(ActionRemaining);
            w.Write(ActionTarget.X);
            w.Write(ActionTarget.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte act = r.ReadByte();
            if (act > (byte)RohanStandAction.ThrowRelease)
                throw new InvalidDataException("Bad RohanStandCore action.");
            float rem = r.ReadSingle();
            float tx = r.ReadSingle(), ty = r.ReadSingle();
            if (!(rem >= 0f) || float.IsInfinity(rem) || !float.IsFinite(tx) || !float.IsFinite(ty))
                throw new InvalidDataException("Bad RohanStandCore state.");
            Action = (RohanStandAction)act;
            ActionRemaining = rem;
            ActionTarget = new Vector2(tx, ty);
        }

        internal override void ResetSnapshotState()
        {
            Action = RohanStandAction.Idle;
            ActionRemaining = 0f;
            ActionTarget = default;
        }
    }

    /// <summary>
    /// D-slot controller on Kishibe Rohan managing both Heaven's Door (<see cref="Loadouts.RohanStand"/>)
    /// (summoning on skills, 30% MR sharing Rohan's HP pool, 500 u leash, Stand auto-attacks, synced teleports)
    /// and the active Heaven's Door Command Book (word drafting, 1000 u hidden rule inscription, and secret triggers).
    /// </summary>
    public sealed class RohanStandController : StandControllerAbility, ICommandBookAbility, ICastAndItemObserver,
        IEnemyInspectionPassive, IPassiveStatsAbility, IMansionMasterExemptionAbility
    {
        public const string Name = "rohan_d";

        public const int CueSummon = 1;
        public const int CueDismiss = 2;
        public const int CueRecallAfterStun = 3;
        public const int CueTeleportSync = 4;
        public const int CueAttackHit = 5;
        public const int CueRuleInscribed = 6;
        public const int CueRuleTriggered = 7;

        public static int EncodeInscribeCue(int targetId) => (targetId << 4) | CueRuleInscribed;
        public static int EncodeTriggerCue(int targetId, byte effectId) =>
            (targetId << 10) | ((effectId & 0xF) << 4) | CueRuleTriggered;

        public static void DecodeCue(int secondaryId, out int cueKind, out int targetId, out byte effectId)
        {
            cueKind = secondaryId & 0xF;
            if (cueKind == CueRuleInscribed)
            {
                targetId = secondaryId >> 4;
                effectId = 0;
            }
            else if (cueKind == CueRuleTriggered)
            {
                targetId = secondaryId >> 10;
                effectId = (byte)((secondaryId >> 4) & 0xF);
            }
            else
            {
                targetId = -1;
                effectId = 0;
            }
        }

        public const float TopBarGlobalWindowSeconds = 15.0f;
        public const float ForgivingTargetRadius = 150f;

        const float RushGlideSpeed = 2150f;

        readonly RohanBookCommand book = new RohanBookCommand();
        readonly List<Unit> areaTargets = new List<Unit>(8);

        protected override string StandLoadout => Loadouts.RohanStand;
        protected override int StandSummonCue => CueSummon;
        protected override int StandDismissCue => CueDismiss;
        protected override int StandRecallAfterStunCue => CueRecallAfterStun;
        protected override int StandTeleportSyncCue => CueTeleportSync;
        protected override int StandAttackHitCue => CueAttackHit;

        public bool IsEnemyAreaAwakened(Unit caster) =>
            RohanCombo.IsAwakened(caster) && !RohanTalents.HasBeneficialArt(caster);

        public float EffectiveCastRange(Unit caster) =>
            RohanCombo.IsBeneficialAwakened(caster) ? RohanCombo.BeneficialBookCastRange : CastRange;

        public float EffectiveCastLeashRange(Unit caster) =>
            RohanCombo.IsBeneficialAwakened(caster) ? RohanCombo.BeneficialBookLeashRange : CastLeashRange;

        public override bool IsPassive => false;
        public override bool RequiresUnitTarget => true;
        public override bool RequiresUnitTargetFor(Unit caster) => !IsEnemyAreaAwakened(caster);
        public override bool PrefersAllyTarget(Unit caster) => RohanTalents.HasBeneficialArt(caster);
        public override bool AllowsSelfTarget(Unit caster) => RohanTalents.HasBeneficialArt(caster);
        public override float UnitCastRange => CastRange;
        public override float UnitCastRangeFor(Unit caster) => EffectiveCastRange(caster);
        public override float UnitCastRangeFor(Simulation sim, Unit caster, Unit target) =>
            IsGlobalTopBarCastActive(sim, caster) ? 0f : EffectiveCastRange(caster);
        public override float RangeHint => CastRange;
        public override float RangeHintFor(Unit caster) => EffectiveCastRange(caster);
        public override float AreaHintFor(Unit caster) => IsEnemyAreaAwakened(caster) ? CastRange : 0f;
        public override Vector2 ClampAreaCenter(Simulation sim, Unit caster, Vector2 point) =>
            IsEnemyAreaAwakened(caster) && caster != null ? caster.Position : point;
        public override bool AimOnHudClick => false;
        public override DamageKind DamageKind => DamageKind.None;
        public override bool IsToggleOn(Unit caster) => book.HasPrepared;

        public float CastRange { get; set; } = 1000f;
        public float CastLeashRange { get; set; } = 1250f;
        public float PerTargetCooldown { get; set; } = 8.0f;

        public bool HasPreparedCommand => book.HasPrepared;
        public int ReadyRuleCount => book.ReadySlotCount;
        public int ActiveRuleSlotIndex => book.ActiveSlot;

        public static RohanStandController Of(Unit owner) => owner?.FindAbility<RohanStandController>();

        public static RohanStandController FromData()
        {
            var ctrl = new RohanStandController
            {
                CastTime = 0.22f,
                Cooldown = 0.40f,
                CastRange = 1000f,
                CastLeashRange = 1250f,
                PerTargetCooldown = 8.0f,
            };
            if (HeroData.HasAbility(Name))
            {
                var values = Kv1.Block(HeroData.Ability(Name), "AbilityValues");
                ctrl.CastTime = Kv1.Float(values, "custom_cast_time", 0.22f);
                ctrl.Cooldown = Kv1.Float(values, "custom_cooldown", 0.40f);
                ctrl.CastRange = Kv1.Float(values, "cast_range", 1000f);
                ctrl.CastLeashRange = Kv1.Float(values, "leash_range", 1250f);
                ctrl.PerTargetCooldown = Kv1.Float(values, "per_target_cooldown", 8.0f);
                ctrl.LeashRange = Kv1.Float(values, "stand_leash_range", 500f);
                ctrl.StandMagicResist = Math.Clamp(Kv1.Float(values, "stand_magic_resist", 30f) / 100f, 0f, 0.95f);
                ctrl.LingerDuration = Kv1.Float(values, "stand_linger_duration", 6.0f);
                ctrl.ReturnSpeed = Kv1.Float(values, "stand_return_speed", 1800f);
                ctrl.ResummonDelay = Kv1.Float(values, "stand_resummon_delay", 0.22f);
                ctrl.MaxStunnedLeashHold = Math.Max(0.1f, Kv1.Float(values, "stand_stun_leash_max_delay", 1.5f));
            }
            return ctrl;
        }

        public bool ShouldOpenCommandBookOnPress(Simulation sim, Unit caster) => !book.HasPrepared;

        public bool TryGetCommandBookState(Simulation sim, Unit owner, out CommandBookViewState state) =>
            book.TryGetViewState(sim, owner, this, out state);

        public bool TryPrepareBookCommand(Simulation sim, Unit owner, int slotIndex, int condSlot, int effSlot, int powSlot) =>
            book.TryPrepareSlot(sim, owner, slotIndex, condSlot, effSlot, powSlot);

        public bool TrySelectBookSlot(Simulation sim, Unit owner, int slotIndex) =>
            book.TrySelectSlot(sim, owner, slotIndex);

        public float TargetCooldownRemaining(int targetUnitId) =>
            book.TargetCooldownRemaining(targetUnitId);

        public void ClearTargetCooldowns() => book.ClearTargetCooldowns();

        public bool TargetsAllies(Unit caster) => RohanTalents.HasBeneficialArt(caster);
        public bool CastsAroundOwner(Unit caster) => IsEnemyAreaAwakened(caster);
        public int MaxRulesPerTarget(Unit caster) => RohanCombo.IsAwakened(caster) ? 2 : 1;

        public float CursorSnapRadius => ForgivingTargetRadius;

        public bool IsGlobalTopBarCastActive(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null || !caster.IsAlive) return false;
            if (RohanTalents.HasBeneficialArt(caster) || IsEnemyAreaAwakened(caster)) return false;
            if (!sim.Rounds.Enabled || !sim.Rounds.Active || sim.Rounds.InBuyPhase) return false;
            if (sim.Rounds.Duel.IsActive && !sim.Rounds.Duel.IsFighting) return false;
            return book.RoundCombatElapsed <= TopBarGlobalWindowSeconds + 1e-4f;
        }

        public bool CanCastGloballyViaTopBar(Simulation sim, Unit caster) =>
            book.HasPrepared && IsGlobalTopBarCastActive(sim, caster);

        public bool CanCastViaTopBar(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null || !caster.IsAlive) return false;
            if (!book.HasPrepared || IsEnemyAreaAwakened(caster)) return false;
            if (sim.Rounds.Enabled)
            {
                if (!sim.Rounds.Active || sim.Rounds.InBuyPhase) return false;
                if (sim.Rounds.Duel.IsActive && !sim.Rounds.Duel.IsFighting) return false;
            }
            return true;
        }

        public bool IsTopBarTargetInRange(Simulation sim, Unit caster, Unit target)
        {
            if (sim == null || caster == null || target == null) return false;
            if (target == caster || IsGlobalTopBarCastActive(sim, caster)) return true;
            float range = EffectiveCastRange(caster);
            if (range <= 0f) return true;
            var seen = sim.AreAllies(caster, target) ? target.Position : sim.SeenPosition(caster, target);
            return Vector2.DistanceSquared(caster.Position, seen) <= range * range;
        }

        public bool CanCastViaTopBarOn(Simulation sim, Unit caster, Unit target)
        {
            if (!CanCastViaTopBar(sim, caster) || target == null || target.Kind != UnitKind.Hero)
                return false;
            if (TargetsAllies(caster))
            {
                if (!sim.AreAllies(caster, target)) return false;
                if (target == caster && !AllowsSelfTarget(caster)) return false;
            }
            else
            {
                if (!sim.AreHostile(caster, target)) return false;
            }
            if (!IsValidTarget(sim, caster, CastTarget.On(target)))
                return false;
            return IsTopBarTargetInRange(sim, caster, target);
        }

        public float TopBarWindowRemaining(Simulation sim, Unit caster)
        {
            if (!IsGlobalTopBarCastActive(sim, caster)) return 0f;
            return Math.Max(0f, TopBarGlobalWindowSeconds - book.RoundCombatElapsed);
        }

        bool IsValidAreaEnemy(Simulation sim, Unit caster, Unit u, bool checkCooldown)
        {
            if (sim == null || caster == null || u == null || !u.IsAlive
                || u.Kind != UnitKind.Hero || !sim.AreHostile(caster, u))
                return false;
            if (!sim.CanHitEnemy(caster, u, isDirect: false) || !sim.IsVisibleTo(u, caster) || sim.IsCamouflagedFrom(u, caster))
                return false;
            if (Vector2.DistanceSquared(caster.Position, sim.SeenPosition(caster, u)) > CastRange * CastRange)
                return false;
            if (checkCooldown && !sim.Wtf && book.IsTargetOnCooldown(u.Id))
                return false;
            return true;
        }

        public bool HasAnyAreaTargetInRange(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null) return false;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
                if (IsValidAreaEnemy(sim, caster, units[i], checkCooldown: true))
                    return true;
            return false;
        }

        public bool HasAnyAreaEnemyOnCooldownInRange(Simulation sim, Unit caster, out float minRemaining)
        {
            minRemaining = 0f;
            if (sim == null || caster == null || sim.Wtf) return false;
            bool found = false;
            float best = float.MaxValue;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsValidAreaEnemy(sim, caster, u, checkCooldown: false)) continue;
                float rem = book.TargetCooldownRemaining(u.Id);
                if (rem > 1e-4f && rem < best)
                {
                    best = rem;
                    found = true;
                }
            }
            if (found) minRemaining = best;
            return found;
        }

        public float GetPowerDuration(byte powerId) => GetPowerDuration(powerId, null);

        public float GetPowerDuration(byte powerId, Unit owner) =>
            RohanTalents.HasBeneficialArt(owner)
                ? RohanTalents.BeneficialArtDuration
                : (RohanBookData.PowerChoiceEnabled ? RohanBookData.DurationFor((RohanBookPower)powerId) : RohanBookData.FixedDuration)
                    + (RohanTalents.HasHarmfulArt(owner) ? RohanTalents.HarmfulArtBookDurationBonus : 0f);

        bool IEnemyInspectionPassive.RevealsEnemyGold(Unit owner) =>
            RohanTalents.HasSeeEnemyGold(owner);

        bool IEnemyInspectionPassive.SharesInspectionWithTeam(Unit owner) =>
            RohanTalents.HasBeneficialArt(owner) && !owner.InFreeForAll;

        float IPassiveStatsAbility.MaxHealthBonus(Unit owner) =>
            RohanTalents.HasVitalityAndSpeed(owner) ? RohanTalents.BonusHealth : 0f;

        float IPassiveStatsAbility.MoveSpeedBonus(Unit owner) =>
            RohanTalents.HasVitalityAndSpeed(owner) ? RohanTalents.BonusMoveSpeed : 0f;

        float IPassiveStatsAbility.IntelligenceBonus(Unit owner) =>
            RohanTalents.HasIntelligence(owner) ? RohanTalents.BonusIntelligence : 0f;

        public override float EffectiveLeashRange(Unit owner) =>
            LeashRange + RohanTalents.RangeBonusRW(owner);

        public int GetInscribedRuleSlot(Unit owner, Unit target) =>
            TryGetInscribedRule(owner, target, out int slotIndex, out _, out _) ? slotIndex : -1;

        public bool TryGetInscribedRule(Unit owner, Unit target, out int slotIndex, out byte condId, out byte effId)
        {
            slotIndex = -1;
            condId = 0;
            effId = 0;
            if (target == null) return false;
            int ownerId = owner != null ? owner.Id : -1;
            var mods = target.Modifiers;
            for (int i = 0; i < mods.Count; i++)
            {
                if (mods[i] is RohanWrittenRuleModifier m
                    && (ownerId < 0 || m.Caster?.Id == ownerId)
                    && RohanBookData.IsValidCondition((byte)m.Condition)
                    && RohanBookData.IsValidEffect((byte)m.Effect))
                {
                    slotIndex = m.RuleSlot >= 1 && m.RuleSlot <= RohanBookData.HandSize ? m.RuleSlot - 1 : -1;
                    condId = (byte)m.Condition;
                    effId = (byte)m.Effect;
                    return true;
                }
                if (mods[i] is RohanAllyRuleModifier am
                    && (ownerId < 0 || am.Caster?.Id == ownerId)
                    && RohanBookData.IsValidAllyCondition((byte)am.Condition)
                    && RohanBookData.IsValidAllyEffect((byte)am.Effect))
                {
                    slotIndex = am.RuleSlot >= 1 && am.RuleSlot <= RohanBookData.HandSize ? am.RuleSlot - 1 : -1;
                    condId = (byte)am.Condition;
                    effId = (byte)am.Effect;
                    return true;
                }
            }
            return false;
        }

        public int GetInscribedRules(Unit owner, Unit target, out byte cond1, out byte eff1, out byte cond2, out byte eff2)
        {
            cond1 = eff1 = cond2 = eff2 = 0;
            if (target == null) return 0;
            int ownerId = owner != null ? owner.Id : -1;
            int count = 0;
            var mods = target.Modifiers;
            for (int i = 0; i < mods.Count; i++)
            {
                byte c = 0, e = 0;
                if (mods[i] is RohanWrittenRuleModifier m
                    && (ownerId < 0 || m.Caster?.Id == ownerId)
                    && RohanBookData.IsValidCondition((byte)m.Condition)
                    && RohanBookData.IsValidEffect((byte)m.Effect))
                {
                    c = (byte)m.Condition;
                    e = (byte)m.Effect;
                }
                else if (mods[i] is RohanAllyRuleModifier am
                    && (ownerId < 0 || am.Caster?.Id == ownerId)
                    && RohanBookData.IsValidAllyCondition((byte)am.Condition)
                    && RohanBookData.IsValidAllyEffect((byte)am.Effect))
                {
                    c = (byte)am.Condition;
                    e = (byte)am.Effect;
                }
                if (c != 0 && e != 0)
                {
                    if (count == 0)
                    {
                        cond1 = c;
                        eff1 = e;
                        count = 1;
                    }
                    else
                    {
                        cond2 = c;
                        eff2 = e;
                        return 2;
                    }
                }
            }
            return count;
        }

        internal void SetBookHandForTest(
            RohanBookCondition c0, RohanBookCondition c1, RohanBookCondition c2,
            RohanBookEffect e0, RohanBookEffect e1, RohanBookEffect e2,
            RohanBookPower p0, RohanBookPower p1, RohanBookPower p2) =>
            book.SetHandForTest(c0, c1, c2, e0, e1, e2, p0, p1, p2);

        internal void SetAllyBookHandForTest(
            RohanAllyCondition c0, RohanAllyCondition c1, RohanAllyCondition c2,
            RohanAllyEffect e0, RohanAllyEffect e1, RohanAllyEffect e2,
            RohanBookPower p0 = RohanBookPower.Ink, RohanBookPower p1 = RohanBookPower.Ink, RohanBookPower p2 = RohanBookPower.Ink) =>
            book.SetAllyHandForTest(c0, c1, c2, e0, e1, e2, p0, p1, p2);

        public override (int current, int max) SlotCounter(Unit caster)
        {
            int ready = book.ReadySlotCount;
            if (ready > 0) return (ready, RohanBookData.HandSize);
            return book.TryGetViewState(null, caster, this, out var st) ? (st.RemainingCommands, RohanBookData.HandSize) : (0, 0);
        }

        public override bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            !book.HasPrepared ? (caster != null && caster.IsAlive) : base.CanUseInCurrentState(sim, caster);

        protected internal override bool CanCast(Simulation sim, Unit caster) => book.HasPrepared;

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target)
        {
            if (RohanTalents.HasBeneficialArt(caster))
            {
                return target.Unit != null
                    && target.Unit.IsAlive
                    && !target.Unit.IsHiddenFromMap
                    && target.Unit.Kind == UnitKind.Hero
                    && sim.AreAllies(caster, target.Unit)
                    && LenSnowstorm.AreInSameArena(sim, caster, target.Unit)
                    && (sim.Wtf || !book.IsTargetOnCooldown(target.Unit.Id));
            }
            if (IsEnemyAreaAwakened(caster))
                return HasAnyAreaTargetInRange(sim, caster);
            if (target.Unit == null || target.Unit.Kind != UnitKind.Hero || !sim.AreHostile(caster, target.Unit))
                return false;
            if (!sim.CanHitEnemy(caster, target.Unit, isDirect: true))
                return false;
            if (!sim.Wtf && book.IsTargetOnCooldown(target.Unit.Id))
                return false;
            if (IsGlobalTopBarCastActive(sim, caster))
                return !sim.IsBenchedInDuel(target.Unit) && LenSnowstorm.AreInSameArena(sim, caster, target.Unit);
            return sim.IsVisibleTo(target.Unit, caster)
                && !sim.IsCamouflagedFrom(target.Unit, caster);
        }

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target)
        {
            if (!book.HasPrepared) return false;
            if (IsEnemyAreaAwakened(caster)) return true;
            if (!CanTarget(sim, caster, target)) return false;
            if (target.Unit == caster) return true;
            if (IsGlobalTopBarCastActive(sim, caster)) return true;
            float leash = EffectiveCastLeashRange(caster);
            return Vector2.DistanceSquared(caster.Position, sim.SeenPosition(caster, target.Unit)) <= leash * leash;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            if (IsEnemyAreaAwakened(caster))
            {
                var dir = Simulation.SafeForward(caster);
                var target = caster.CastTarget.Unit;
                if (target != null && target.IsAlive && target != caster)
                {
                    dir = Simulation.SafeDirection(caster.Position, sim.SeenPosition(caster, target), dir, out _);
                    Simulation.Face(caster, dir, instant: true);
                }
                if (!IsStandStunned(sim))
                {
                    var standPos = FrontPositionOf(sim, caster, 102f);
                    SummonOrCommandStand(sim, caster, standPos, dir, RohanStandAction.OpenBook,
                        actionDuration: CastTime + 0.34f, holdDuration: CastTime + 0.26f, respectLeash: true);
                }
                return;
            }

            var unitTarget = caster.CastTarget.Unit;
            if (unitTarget == null) return;
            var faceDir = Simulation.SafeForward(caster);
            if (unitTarget != caster && (sim.AreAllies(caster, unitTarget) || sim.IsVisibleTo(unitTarget, caster)))
            {
                var seen = sim.SeenPosition(caster, unitTarget);
                faceDir = Simulation.SafeDirection(caster.Position, seen, faceDir, out _);
                Simulation.Face(caster, faceDir, instant: true);
            }

            if (!IsStandStunned(sim))
            {
                var standPos = FrontPositionOf(sim, caster, 102f);
                SummonOrCommandStand(sim, caster, standPos, faceDir, RohanStandAction.OpenBook,
                    actionDuration: CastTime + 0.34f, holdDuration: CastTime + 0.26f, respectLeash: true);
            }
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (IsEnemyAreaAwakened(caster))
            {
                areaTargets.Clear();
                var units = sim.Units;
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (IsValidAreaEnemy(sim, caster, u, checkCooldown: true))
                        areaTargets.Add(u);
                }
                if (areaTargets.Count == 0) return;
                book.InscribeOnTargets(sim, caster, areaTargets, this);
                areaTargets.Clear();
                return;
            }

            var victim = target.Unit;
            if (victim == null || !CanTarget(sim, caster, target)) return;
            bool globalTopBar = IsGlobalTopBarCastActive(sim, caster);
            float leash = EffectiveCastLeashRange(caster);
            var seen = victim == caster ? caster.Position : sim.SeenPosition(caster, victim);
            if (!globalTopBar && victim != caster && Vector2.DistanceSquared(caster.Position, seen) > leash * leash) return;

            if (victim != caster && (sim.AreAllies(caster, victim) || sim.IsVisibleTo(victim, caster)))
            {
                var dir = Simulation.SafeDirection(caster.Position, seen, caster.Facing, out _);
                Simulation.Face(caster, dir, instant: true);
            }

            book.InscribeOnTarget(sim, caster, victim, this);
        }

        internal void EmitBookCue(Simulation sim, Unit owner, int encodedCue, Vector2 pos) =>
            EmitCue(sim, owner, encodedCue, position: pos);

        internal void TriggerWrittenRule(Simulation sim, Unit owner, Unit target, RohanWrittenRuleModifier mod) =>
            book.TriggerRule(sim, owner, target, mod, this);

        internal bool RefreshEnemySeen(Simulation sim, Unit owner, Unit target) =>
            book.RefreshEnemySeen(sim, owner, target);

        internal void TriggerAllyRule(Simulation sim, Unit owner, Unit ally, RohanAllyRuleModifier mod, int triggerAttackerId) =>
            book.TriggerAllyRule(sim, owner, ally, mod, this, triggerAttackerId);

        internal void OnBeneficialModeChanged(Simulation sim, Unit owner) =>
            book.OnBeneficialModeChanged(sim, owner);

        void ICastAndItemObserver.OnAnyAbilityCastStarted(Simulation sim, Unit owner, Unit caster, Ability ability) =>
            book.OnAnyAbilityCastStarted(sim, owner, caster, ability, this);

        void ICastAndItemObserver.OnAnyItemUsed(Simulation sim, Unit owner, Unit user, ItemId itemId) =>
            book.OnAnyItemUsed(sim, owner, user, itemId, this);

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            base.OnRoundReset(sim, caster);
            book.OnRoundReset(sim, caster);
        }

        protected override float ResolveAnchorGlideSpeed(Unit owner, Unit stand) =>
            RohanStandCore.Of(stand)?.Action == RohanStandAction.RushToTarget
                ? RushGlideSpeed
                : AnchorGlideSpeed;

        protected override bool CanStandBasicAttackProxyAct(Simulation sim, Unit owner, Unit stand) =>
            owner != null && !owner.IsHiddenFromMap
            && (RohanStandCore.Of(stand)?.Action ?? RohanStandAction.Idle) is not (RohanStandAction.OpenBook or RohanStandAction.GrabScruff or RohanStandAction.ThrowRelease);

        protected override void OnStandResummonExpired(Simulation sim, Unit owner, Vector2 frontPos) =>
            SummonOrCommandStand(sim, owner, frontPos, Simulation.SafeForward(owner),
                RohanStandAction.Summon, actionDuration: 0.45f, holdDuration: 0f);

        protected override void ResetStandCoreOnDismiss(Unit stand)
        {
            if (RohanStandCore.Of(stand) is RohanStandCore core)
                core.ResetSnapshotState();
        }

        protected override void ResetStandCoreOnStun(Unit stand)
        {
            if (RohanStandCore.Of(stand) is RohanStandCore core && core.Action != RohanStandAction.Idle)
                core.SetAction(RohanStandAction.Idle, 0f, default);
        }

        protected override void ResetStandCoreForBasicAttack(Unit stand)
        {
            if (RohanStandCore.Of(stand) is RohanStandCore core && core.Action != RohanStandAction.Idle)
                core.SetAction(RohanStandAction.Idle, 0f, default);
        }

        protected override void StepStandCoreAction(Unit owner, Unit stand, float standDt)
        {
            var core = RohanStandCore.Of(stand);
            if (core != null && core.ActionRemaining > 0f)
            {
                core.ActionRemaining = Math.Max(0f, core.ActionRemaining - standDt);
                if (core.ActionRemaining <= 1e-4f)
                {
                    core.ActionRemaining = 0f;
                    if (core.Action != RohanStandAction.Returning)
                        core.Action = RohanStandAction.Idle;
                }
            }
        }

        protected override void SetStandCoreReturning(Unit stand, bool returning)
        {
            var core = RohanStandCore.Of(stand);
            if (core == null) return;
            if (returning)
            {
                if (core.ActionRemaining <= 0f) core.Action = RohanStandAction.Returning;
            }
            else if (core.Action == RohanStandAction.Returning)
            {
                core.Action = RohanStandAction.Idle;
            }
        }

        /// <summary>Summons Heaven's Door (if recalled) or commands the active Stand to act/hover at <paramref name="desiredPos"/>.</summary>
        public Unit SummonOrCommandStand(
            Simulation sim,
            Unit owner,
            Vector2 desiredPos,
            Vector2 faceDir,
            RohanStandAction action,
            float actionDuration,
            float holdDuration,
            bool respectLeash = true,
            bool spawnAtOwner = false)
        {
            var stand = SummonOrCommandStandCore(sim, owner, desiredPos, faceDir, holdDuration,
                respectLeash, spawnAtOwner, out var clampedPos);
            if (stand == null) return null;

            if (RohanStandCore.Of(stand) is RohanStandCore core)
                core.SetAction(action, actionDuration, clampedPos);

            return stand;
        }

        internal override void StepAlways(Simulation sim, Unit owner)
        {
            if (owner == null) return;
            book.StepAlways(sim, owner, this);
            StepStandAlways(sim, owner);
        }

        internal override bool HasSnapshotState => HasStandSnapshotState || book.HasSnapshotState;

        internal override void WriteState(BinaryWriter w)
        {
            WriteStandState(w, extraFlag: book.HasSnapshotState);
            if (book.HasSnapshotState) book.WriteState(w);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            bool hasBook = ReadStandState(r, sim, nameof(RohanStandController));
            if (hasBook) book.ReadState(r, sim);
            else book.ResetSnapshotState();
        }

        internal override void ResetSnapshotState()
        {
            ResetStandSnapshotState();
            book.ResetSnapshotState();
        }
    }
}
