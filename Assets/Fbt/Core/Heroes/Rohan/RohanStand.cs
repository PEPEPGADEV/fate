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
            var owner = sim?.GetHero(caster);
            return RohanR.Of(owner)?.EstimateStandDashHitDamage(sim, owner, caster, dash, target) ?? 0f;
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            var owner = sim?.GetHero(caster);
            RohanR.Of(owner)?.OnStandDashHit(sim, owner, caster, target);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            var owner = sim?.GetHero(caster);
            RohanR.Of(owner)?.OnStandDashFinish(sim, owner, caster, dash, reason);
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
    public sealed class RohanStandController : Ability, IBasicAttackProxyAbility, ICommandBookAbility, ICastAndItemObserver,
        IEnemyInspectionPassive, IPassiveStatsAbility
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

        public const float DefaultFrontOffset = 112f;
        public const float DefaultShoulderOffset = 28f;
        public const float StandAutoAttackRange = 340f;
        const float StandAttackOffsetFromTarget = 88f;
        const float ArriveEps = 24f;
        const float AnchorGlideSpeed = 2400f;
        const float RushGlideSpeed = 2150f;

        readonly RohanBookCommand book = new RohanBookCommand();
        readonly List<Unit> areaTargets = new List<Unit>(8);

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
            IsHarmfulTopBarCastActive(sim, caster) && !IsEnemyAreaAwakened(caster) ? 0f : EffectiveCastRange(caster);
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
        public float LeashRange { get; set; } = 500f;
        public float StandMagicResist { get; set; } = 0.30f;
        public float LingerDuration { get; set; } = 6.0f;
        public float ReturnSpeed { get; set; } = 1800f;
        public float ResummonDelay { get; set; } = 0.22f;

        public bool HasPreparedCommand => book.HasPrepared;
        public int ReadyRuleCount => book.ReadySlotCount;
        public int ActiveRuleSlotIndex => book.ActiveSlot;

        public int StandUnitId { get; internal set; } = -1;
        public float ActiveRemaining { get; internal set; }
        public bool Returning { get; internal set; }
        public bool PendingRecallResummon { get; internal set; }
        public float ResummonRemaining { get; internal set; }
        public bool PendingRecallOnHide { get; internal set; }
        public float AnchorOverrideRemaining { get; internal set; }
        public Vector2 AnchorPosition { get; internal set; }
        public Vector2 AnchorFacing { get; internal set; } = Vector2.UnitX;
        public long SeenOwnerTeleportTick { get; internal set; } = -1;
        public long SeenOwnerBlinkTick { get; internal set; } = -1;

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

        public bool IsHarmfulTopBarCastActive(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null || !caster.IsAlive) return false;
            if (!RohanTalents.HasHarmfulArt(caster) || RohanTalents.HasBeneficialArt(caster)) return false;
            if (!sim.Rounds.Enabled) return true;
            if (!sim.Rounds.Active || sim.Rounds.InBuyPhase) return false;
            if (sim.Rounds.Duel.IsActive && !sim.Rounds.Duel.IsFighting) return false;
            return book.RoundCombatElapsed <= RohanTalents.HarmfulArtTopBarWindowSeconds + 1e-4f;
        }

        public bool CanCastViaTopBar(Simulation sim, Unit caster) =>
            book.HasPrepared && IsHarmfulTopBarCastActive(sim, caster) && !IsEnemyAreaAwakened(caster);

        public float TopBarWindowRemaining(Simulation sim, Unit caster)
        {
            if (!IsHarmfulTopBarCastActive(sim, caster) || IsEnemyAreaAwakened(caster)) return 0f;
            if (!sim.Rounds.Enabled) return -1f;
            return Math.Max(0f, RohanTalents.HarmfulArtTopBarWindowSeconds - book.RoundCombatElapsed);
        }

        bool IsValidAreaEnemy(Simulation sim, Unit caster, Unit u, bool checkCooldown)
        {
            if (sim == null || caster == null || u == null || !u.IsAlive
                || u.Kind != UnitKind.Hero || u.Team == caster.Team)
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
            RohanTalents.HasBeneficialArt(owner);

        float IPassiveStatsAbility.MaxHealthBonus(Unit owner) =>
            RohanTalents.HasVitalityAndSpeed(owner) ? RohanTalents.BonusHealth : 0f;

        float IPassiveStatsAbility.MoveSpeedBonus(Unit owner) =>
            RohanTalents.HasVitalityAndSpeed(owner) ? RohanTalents.BonusMoveSpeed : 0f;

        float IPassiveStatsAbility.IntelligenceBonus(Unit owner) =>
            RohanTalents.HasIntelligence(owner) ? RohanTalents.BonusIntelligence : 0f;

        public float EffectiveLeashRange(Unit owner) =>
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
                    && target.Unit.Team == caster.Team
                    && LenSnowstorm.AreInSameArena(sim, caster, target.Unit)
                    && (sim.Wtf || !book.IsTargetOnCooldown(target.Unit.Id));
            }
            if (IsEnemyAreaAwakened(caster))
                return HasAnyAreaTargetInRange(sim, caster);
            if (target.Unit == null || target.Unit.Kind != UnitKind.Hero || target.Unit.Team == caster.Team)
                return false;
            if (!sim.CanHitEnemy(caster, target.Unit, isDirect: true))
                return false;
            if (!sim.Wtf && book.IsTargetOnCooldown(target.Unit.Id))
                return false;
            if (IsHarmfulTopBarCastActive(sim, caster))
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
            if (IsHarmfulTopBarCastActive(sim, caster)) return true;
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
            if (unitTarget != caster && (unitTarget.Team == caster.Team || sim.IsVisibleTo(unitTarget, caster)))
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
            bool globalTopBar = IsHarmfulTopBarCastActive(sim, caster);
            float leash = EffectiveCastLeashRange(caster);
            var seen = victim == caster ? caster.Position : sim.SeenPosition(caster, victim);
            if (!globalTopBar && victim != caster && Vector2.DistanceSquared(caster.Position, seen) > leash * leash) return;

            if (victim != caster && (victim.Team == caster.Team || sim.IsVisibleTo(victim, caster)))
            {
                var dir = Simulation.SafeDirection(caster.Position, seen, caster.Facing, out _);
                Simulation.Face(caster, dir, instant: true);
            }

            book.InscribeOnTarget(sim, caster, victim, this);
        }

        internal void EmitBookCue(Simulation sim, Unit owner, int encodedCue, Vector2 pos)
        {
            int idx = owner.abilities.IndexOf(this);
            if (idx >= 0)
                sim.EmitEvent(owner.Id, SimEventKind.AbilityCue, idx, position: pos, secondaryId: encodedCue);
        }

        internal void TriggerWrittenRule(Simulation sim, Unit owner, Unit target, RohanWrittenRuleModifier mod) =>
            book.TriggerRule(sim, owner, target, mod, this);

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

        public Unit GetActiveStand(Simulation sim)
        {
            if (sim == null || StandUnitId < 0) return null;
            var u = sim.GetUnit(StandUnitId);
            return u != null && u.IsAlive && u.Kind == UnitKind.Decoy && u.Loadout == Loadouts.RohanStand ? u : null;
        }

        public bool IsStandStunned(Simulation sim) =>
            GetActiveStand(sim) is Unit stand && Simulation.IsEffectivelyStunned(stand);

        public static Vector2 FrontPositionOf(Simulation sim, Unit owner, float forwardDist = DefaultFrontOffset)
        {
            var fwd = Simulation.SafeForward(owner);
            var right = new Vector2(fwd.Y, -fwd.X);
            var desired = owner.Position + fwd * forwardDist + right * DefaultShoulderOffset;
            return sim != null && sim.Nav != null && sim.Nav.IsLoaded ? sim.ClampBlink(owner.Position, desired) : desired;
        }

        public Vector2 ClampToLeash(Unit owner, Vector2 desired)
        {
            if (owner == null || !Simulation.IsFinite(desired)) return owner?.Position ?? default;
            var delta = desired - owner.Position;
            float distSq = delta.LengthSquared();
            float max = Math.Max(40f, EffectiveLeashRange(owner) - 4f);
            if (distSq <= max * max) return desired;
            return owner.Position + delta / MathF.Sqrt(distSq) * max;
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
            if (sim == null || owner == null || !owner.IsAlive) return null;
            var existing = GetActiveStand(sim);
            if (existing != null && Simulation.IsEffectivelyStunned(existing))
                return null;

            var clampedPos = respectLeash ? ClampToLeash(owner, desiredPos) : desiredPos;
            if (sim.Nav != null && sim.Nav.IsLoaded)
            {
                var clampRef = respectLeash || existing == null ? owner.Position : existing.Position;
                clampedPos = sim.ClampBlink(clampRef, clampedPos);
            }
            var safeFace = Simulation.SafeForwardOr(faceDir, owner.Facing);

            Unit stand = existing;
            bool freshlySummoned = false;
            Vector2 initialSpawnPos = spawnAtOwner ? FrontPositionOf(sim, owner, 65f) : clampedPos;
            if (stand == null)
            {
                stand = SpawnStandUnit(sim, owner, initialSpawnPos, safeFace);
                freshlySummoned = stand != null;
            }
            if (stand == null) return null;

            StandUnitId = stand.Id;
            stand.BaseMagicResistance = StandMagicResist;
            stand.BaseMaxHealth = owner.MaxHealth;
            stand.Health = owner.Health;
            ActiveRemaining = Math.Max(ActiveRemaining, LingerDuration);
            Returning = false;
            PendingRecallResummon = false;
            PendingRecallOnHide = false;
            ResummonRemaining = 0f;
            AnchorOverrideRemaining = Math.Max(0f, holdDuration);
            AnchorPosition = clampedPos;
            AnchorFacing = safeFace;

            if (freshlySummoned)
            {
                stand.Position = initialSpawnPos;
                for (int h = 0; h < stand.history.Length; h++) stand.history[h] = initialSpawnPos;
                stand.LastTeleportTick = sim.Tick;
                Simulation.Face(stand, safeFace, instant: true);
                EmitStandCue(sim, owner, CueSummon, initialSpawnPos);
            }
            else
            {
                Simulation.Face(stand, safeFace, instant: true);
            }

            if (RohanStandCore.Of(stand) is RohanStandCore core)
                core.SetAction(action, actionDuration, clampedPos);

            return stand;
        }

        Unit SpawnStandUnit(Simulation sim, Unit owner, Vector2 pos, Vector2 face)
        {
            var stand = sim.SpawnOrReuseCompanion(owner, UnitKind.Decoy, Loadouts.RohanStand, owner.MaxHealth, 0f);
            if (stand == null)
            {
                // Client mirror fallback: reuse known unit slot if already replicated.
                if (StandUnitId >= 0 && sim.GetUnit(StandUnitId) is Unit replicated && replicated.Loadout == Loadouts.RohanStand)
                    stand = replicated;
                else
                    return null;
            }
            stand.BaseMagicResistance = StandMagicResist;
            stand.BaseMaxHealth = owner.MaxHealth;
            stand.Health = owner.Health;
            stand.Position = pos;
            for (int h = 0; h < stand.history.Length; h++) stand.history[h] = pos;
            stand.LastTeleportTick = sim.Tick;
            Simulation.Face(stand, face, instant: true);
            return stand;
        }

        public void DismissStand(Simulation sim, Unit owner, bool emitCue)
        {
            var stand = GetActiveStand(sim);
            if (stand != null)
            {
                var pos = stand.Position;
                stand.Health = 0f;
                stand.MoveTarget = null;
                stand.Dash = null;
                stand.Knockback = null;
                stand.AttackSwingRemaining = 0f;
                stand.modifiers.Clear();
                if (RohanStandCore.Of(stand) is RohanStandCore core) core.ResetSnapshotState();
                if (emitCue) EmitStandCue(sim, owner, CueDismiss, pos);
            }
            ActiveRemaining = 0f;
            Returning = false;
            AnchorOverrideRemaining = 0f;
            PendingRecallOnHide = false;
        }

        // ── IBasicAttackProxyAbility (active Heaven's Door auto-attacks instead of Rohan) ──

        bool IBasicAttackProxyAbility.IsBasicAttackProxyActive(Simulation sim, Unit owner) =>
            GetActiveStand(sim) != null;

        bool IBasicAttackProxyAbility.CanBasicAttackProxyAct(Simulation sim, Unit owner) =>
            owner != null && !owner.IsHiddenFromMap
            && GetActiveStand(sim) is Unit stand
            && !Simulation.IsEffectivelyStunned(stand)
            && stand.Knockback == null
            && (RohanStandCore.Of(stand)?.Action ?? RohanStandAction.Idle) is not (RohanStandAction.OpenBook or RohanStandAction.GrabScruff or RohanStandAction.ThrowRelease);

        Unit IBasicAttackProxyAbility.GetBasicAttackProxyUnit(Simulation sim, Unit owner) =>
            GetActiveStand(sim);

        float IBasicAttackProxyAbility.BasicAttackProxyRange(Simulation sim, Unit owner) =>
            Math.Min(Math.Max(Simulation.WardAttackRange, LeashRange - 20f), StandAutoAttackRange);

        void ComputeStandAttackPose(Simulation sim, Unit owner, Unit target, out Vector2 spot, out Vector2 face)
        {
            var seen = sim.SeenPosition(owner, target);
            var toOwner = Simulation.SafeDirection(seen, owner.Position, -Simulation.SafeForward(owner), out double dist);
            float standOff = (float)Math.Min(StandAttackOffsetFromTarget, Math.Max(42.0, dist * 0.55));
            var desired = seen + toOwner * standOff;
            spot = ClampToLeash(owner, desired);
            if (sim.Nav != null && sim.Nav.IsLoaded)
                spot = sim.ClampBlink(owner.Position, spot);
            face = Simulation.SafeDirection(spot, seen, Simulation.SafeForward(owner), out _);
        }

        void IBasicAttackProxyAbility.PrepareBasicAttackProxy(Simulation sim, Unit owner, Unit target, float swingDuration)
        {
            var stand = GetActiveStand(sim);
            if (stand == null || target == null) return;

            ComputeStandAttackPose(sim, owner, target, out var spot, out var face);
            Returning = false;
            AnchorPosition = spot;
            AnchorFacing = face;
            AnchorOverrideRemaining = Math.Max(AnchorOverrideRemaining, swingDuration + 0.34f);
            ActiveRemaining = Math.Max(ActiveRemaining, swingDuration + 0.36f);
            if (RohanStandCore.Of(stand) is RohanStandCore core && core.Action != RohanStandAction.Idle)
                core.SetAction(RohanStandAction.Idle, 0f, default);
            Simulation.Face(stand, face, instant: true);
            stand.LastAttackTick = sim.Tick;
        }

        void IBasicAttackProxyAbility.KeepBasicAttackProxyAimed(Simulation sim, Unit owner, Unit target)
        {
            var stand = GetActiveStand(sim);
            if (stand == null || target == null) return;
            ComputeStandAttackPose(sim, owner, target, out var spot, out var face);
            AnchorPosition = spot;
            AnchorFacing = face;
            AnchorOverrideRemaining = Math.Max(AnchorOverrideRemaining, 0.22f);
        }

        void IBasicAttackProxyAbility.OnBasicAttackProxyLanded(Simulation sim, Unit owner, Unit target)
        {
            var stand = GetActiveStand(sim);
            if (stand == null) return;
            AnchorOverrideRemaining = Math.Max(AnchorOverrideRemaining, 0.26f);
            EmitStandCue(sim, owner, CueAttackHit, target != null ? target.Position : stand.Position);
        }

        void EmitStandCue(Simulation sim, Unit owner, int cue, Vector2 pos)
        {
            int idx = owner.abilities.IndexOf(this);
            sim.EmitEvent(owner.Id, SimEventKind.AbilityCue, idx, position: pos, secondaryId: cue);
        }

        internal override void StepAlways(Simulation sim, Unit owner)
        {
            if (owner == null) return;
            book.StepAlways(sim, owner, this);
            if (owner.LastTeleportTick < SeenOwnerTeleportTick) SeenOwnerTeleportTick = owner.LastTeleportTick;
            if (owner.LastBlinkTick < SeenOwnerBlinkTick) SeenOwnerBlinkTick = owner.LastBlinkTick;

            var stand = GetActiveStand(sim);
            if (stand == null) return;

            if (!owner.IsAlive)
            {
                DismissStand(sim, owner, emitCue: false);
                PendingRecallResummon = false;
                ResummonRemaining = 0f;
                return;
            }

            stand.BaseMagicResistance = StandMagicResist;
            stand.BaseMaxHealth = owner.MaxHealth;
            stand.Health = owner.Health;
        }

        internal override void StepAbility(Simulation sim, Unit owner, float dt, float cdDt)
        {
            if (owner == null || !owner.IsAlive) return;

            if (ResummonRemaining > 0f)
            {
                ResummonRemaining = Math.Max(0f, ResummonRemaining - dt);
                if (ResummonRemaining <= 1e-4f)
                {
                    ResummonRemaining = 0f;
                    if (!owner.IsHiddenFromMap)
                    {
                        var frontPos = FrontPositionOf(sim, owner);
                        SummonOrCommandStand(sim, owner, frontPos, Simulation.SafeForward(owner),
                            RohanStandAction.Summon, actionDuration: 0.45f, holdDuration: 0f);
                    }
                }
                return;
            }

            var stand = GetActiveStand(sim);
            if (stand == null) return;

            bool standStunned = Simulation.IsEffectivelyStunned(stand);
            if (owner.IsHiddenFromMap)
            {
                if (!standStunned)
                {
                    DismissStand(sim, owner, emitCue: true);
                    PendingRecallResummon = false;
                }
                else
                {
                    PendingRecallOnHide = true;
                }
                return;
            }

            float leash = EffectiveLeashRange(owner);
            float distSq = Vector2.DistanceSquared(owner.Position, stand.Position);
            bool leashBroken = distSq > leash * leash;
            if (leashBroken)
            {
                if (standStunned)
                {
                    // Stunned beyond 500 u: stays stunned until stun expires, then recalls and resummons in front of Rohan.
                    PendingRecallResummon = true;
                    AnchorOverrideRemaining = 0f;
                    Returning = false;
                    return;
                }
                if (stand.Knockback == null && stand.Dash == null)
                {
                    Returning = true;
                    AnchorOverrideRemaining = 0f;
                }
            }

            if (standStunned)
            {
                AnchorOverrideRemaining = 0f;
                Returning = false;
                if (RohanStandCore.Of(stand) is RohanStandCore stunnedCore
                    && stunnedCore.Action != RohanStandAction.Idle)
                    stunnedCore.SetAction(RohanStandAction.Idle, 0f, default);
                return;
            }

            if (PendingRecallOnHide)
            {
                PendingRecallOnHide = false;
                if (owner.IsHiddenFromMap)
                {
                    DismissStand(sim, owner, emitCue: true);
                    return;
                }
            }

            // Stun just ended after leash was broken: recall and resummon in front of Rohan.
            if (PendingRecallResummon)
            {
                PendingRecallResummon = false;
                var recallPos = stand.Position;
                DismissStand(sim, owner, emitCue: false);
                EmitStandCue(sim, owner, CueRecallAfterStun, recallPos);
                ResummonRemaining = ResummonDelay;
                return;
            }

            var core = RohanStandCore.Of(stand);
            float standDt = Simulation.TickDt * stand.TimeScale;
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

            if (stand.Knockback != null || stand.Dash != null)
            {
                if (stand.Dash != null)
                    ActiveRemaining = Math.Max(ActiveRemaining, 1.5f);
                return;
            }

            if (AnchorOverrideRemaining > 0f)
            {
                AnchorOverrideRemaining = Math.Max(0f, AnchorOverrideRemaining - dt);
                var goal = ClampToLeash(owner, AnchorPosition);
                float glideSpeed = core != null && core.Action == RohanStandAction.RushToTarget
                    ? RushGlideSpeed
                    : AnchorGlideSpeed;
                StepStandGlide(stand, goal, glideSpeed, standDt);
                Simulation.Face(stand, AnchorFacing, instant: true);
                return;
            }

            var frontGoal = FrontPositionOf(sim, owner);
            if (Returning)
            {
                if (core != null && core.ActionRemaining <= 0f)
                    core.Action = RohanStandAction.Returning;
                if (StepStandGlide(stand, frontGoal, ReturnSpeed, standDt))
                {
                    Returning = false;
                    if (core != null && core.Action == RohanStandAction.Returning)
                        core.Action = RohanStandAction.Idle;
                    Simulation.Face(stand, Simulation.SafeForward(owner), instant: true);
                }
                else if (Simulation.TryDirection(stand.Position, frontGoal, out var retDir, out _))
                {
                    Simulation.Face(stand, retDir, instant: true);
                }
                return;
            }

            float followSpeed = Math.Max(owner.CurrentMoveSpeed * 1.55f, 560f);
            StepStandGlide(stand, frontGoal, followSpeed, standDt);
            Simulation.Face(stand, Simulation.SafeForward(owner), instant: false);

            if (ActiveRemaining > 0f)
            {
                ActiveRemaining = Math.Max(0f, ActiveRemaining - dt);
                if (ActiveRemaining <= 1e-4f)
                    DismissStand(sim, owner, emitCue: true);
            }
        }

        static bool StepStandGlide(Unit stand, Vector2 goal, float speed, float dt)
        {
            var delta = goal - stand.Position;
            float distSq = delta.LengthSquared();
            float step = speed * dt;
            if (distSq <= Math.Max(ArriveEps * ArriveEps, step * step))
            {
                stand.Position = goal;
                return true;
            }
            stand.Position += delta / MathF.Sqrt(distSq) * step;
            return false;
        }

        internal override void FollowAfterDashes(Simulation sim, Unit owner)
        {
            if (owner == null) return;
            bool tp = owner.LastTeleportTick >= 0 && owner.LastTeleportTick > SeenOwnerTeleportTick;
            bool blink = owner.LastBlinkTick >= 0 && owner.LastBlinkTick > SeenOwnerBlinkTick;
            if (!tp && !blink) return;

            SeenOwnerTeleportTick = Math.Max(SeenOwnerTeleportTick, owner.LastTeleportTick);
            SeenOwnerBlinkTick = Math.Max(SeenOwnerBlinkTick, owner.LastBlinkTick);

            if (!owner.IsAlive || owner.IsHiddenFromMap) return;
            var stand = GetActiveStand(sim);
            if (stand == null) return;

            // Every hero teleport/blink moves Rohan and Heaven's Door together (preserving Stand modifiers/stun state).
            var dest = FrontPositionOf(sim, owner);
            sim.DisplaceUnit(stand);
            stand.Position = dest;
            for (int h = 0; h < stand.history.Length; h++) stand.history[h] = dest;
            stand.Knockback = null;
            stand.MoveTarget = null;
            stand.LastTeleportTick = sim.Tick;
            Simulation.Face(stand, Simulation.SafeForward(owner), instant: true);
            Returning = false;
            PendingRecallResummon = false;
            AnchorOverrideRemaining = 0f;
            EmitStandCue(sim, owner, CueTeleportSync, dest);
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            DismissStand(sim, caster, emitCue: false);
            PendingRecallResummon = false;
            PendingRecallOnHide = false;
            ResummonRemaining = 0f;
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            CancelActive(sim, caster);
        }

        internal override bool HasSnapshotState =>
            StandUnitId >= 0 || ActiveRemaining > 0f || Returning || PendingRecallResummon
            || ResummonRemaining > 0f || PendingRecallOnHide || AnchorOverrideRemaining > 0f
            || SeenOwnerTeleportTick >= 0 || SeenOwnerBlinkTick >= 0
            || book.HasSnapshotState;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(StandUnitId);
            w.Write(ActiveRemaining);
            byte flags = 0;
            if (Returning) flags |= 1 << 0;
            if (PendingRecallResummon) flags |= 1 << 1;
            if (PendingRecallOnHide) flags |= 1 << 2;
            if (book.HasSnapshotState) flags |= 1 << 3;
            w.Write(flags);
            w.Write(ResummonRemaining);
            w.Write(AnchorOverrideRemaining);
            if (AnchorOverrideRemaining > 0f)
            {
                w.Write(AnchorPosition.X);
                w.Write(AnchorPosition.Y);
                w.Write(AnchorFacing.X);
                w.Write(AnchorFacing.Y);
            }
            w.Write(SeenOwnerTeleportTick);
            w.Write(SeenOwnerBlinkTick);
            if (book.HasSnapshotState)
                book.WriteState(w);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            int standId = r.ReadInt32();
            float activeRem = r.ReadSingle();
            byte flags = r.ReadByte();
            float resummonRem = r.ReadSingle();
            float anchorRem = r.ReadSingle();
            if (standId < -1 || standId >= sim.Units.Count || (flags & ~0x0F) != 0
                || !(activeRem >= 0f) || float.IsInfinity(activeRem)
                || !(resummonRem >= 0f) || float.IsInfinity(resummonRem)
                || !(anchorRem >= 0f) || float.IsInfinity(anchorRem))
                throw new InvalidDataException("Bad RohanStandController state.");

            Vector2 anchorPos = default;
            Vector2 anchorFace = Vector2.UnitX;
            if (anchorRem > 0f)
            {
                float ax = r.ReadSingle(), ay = r.ReadSingle(), fx = r.ReadSingle(), fy = r.ReadSingle();
                if (!float.IsFinite(ax) || !float.IsFinite(ay) || !float.IsFinite(fx) || !float.IsFinite(fy))
                    throw new InvalidDataException("Bad RohanStandController anchor.");
                anchorPos = new Vector2(ax, ay);
                anchorFace = Simulation.SafeForwardOr(new Vector2(fx, fy), Vector2.UnitX);
            }
            long seenTp = r.ReadInt64();
            long seenBlink = r.ReadInt64();
            if (seenTp < -1 || seenTp > sim.Tick || seenBlink < -1 || seenBlink > sim.Tick)
                throw new InvalidDataException("Bad RohanStandController teleport ticks.");

            if ((flags & (1 << 3)) != 0)
                book.ReadState(r, sim);
            else
                book.ResetSnapshotState();

            StandUnitId = standId;
            ActiveRemaining = activeRem;
            Returning = (flags & (1 << 0)) != 0;
            PendingRecallResummon = (flags & (1 << 1)) != 0;
            PendingRecallOnHide = (flags & (1 << 2)) != 0;
            ResummonRemaining = resummonRem;
            AnchorOverrideRemaining = anchorRem;
            AnchorPosition = anchorPos;
            AnchorFacing = anchorFace;
            SeenOwnerTeleportTick = seenTp;
            SeenOwnerBlinkTick = seenBlink;
        }

        internal override void ResetSnapshotState()
        {
            StandUnitId = -1;
            ActiveRemaining = 0f;
            Returning = false;
            PendingRecallResummon = false;
            PendingRecallOnHide = false;
            ResummonRemaining = 0f;
            AnchorOverrideRemaining = 0f;
            AnchorPosition = default;
            AnchorFacing = Vector2.UnitX;
            SeenOwnerTeleportTick = -1;
            SeenOwnerBlinkTick = -1;
            book.ResetSnapshotState();
        }
    }
}
