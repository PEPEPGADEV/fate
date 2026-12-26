using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Optional contract implemented by Kira abilities (<see cref="KiraQ"/>, <see cref="KiraR"/>) that launch
    /// Killer Queen (<see cref="Loadouts.KiraStand"/>) in a Stand dash while Kira himself stays free or guarded.
    /// </summary>
    public interface IKiraStandDashOwner
    {
        bool OwnsActiveStandDash(Unit owner, Unit stand);
        float EstimateStandDashDamage(Simulation sim, Unit owner, Unit stand, DashState dash, Unit target);
        void OnStandDashStep(Simulation sim, Unit owner, Unit stand, DashState dash, Vector2 fromPos, Vector2 toPos);
        void OnStandDashHit(Simulation sim, Unit owner, Unit stand, Unit target);
        void OnStandDashFinish(Simulation sim, Unit owner, Unit stand, DashState dash, DashEnd reason);
    }

    /// <summary>
    /// Core ability carried by Killer Queen (<see cref="Loadouts.KiraStand"/>): marks the Stand as a
    /// shared-health companion, forwards Stand-dash callbacks to the active <see cref="IKiraStandDashOwner"/>,
    /// and replicates its active animation pose.
    /// </summary>
    public sealed class KiraStandCore : Ability
    {
        public override bool IsPassive => true;
        internal override bool SharesOwnerHealth => true;

        public KiraStandAction Action { get; internal set; }
        public float ActionRemaining { get; internal set; }
        public Vector2 ActionTarget { get; internal set; }

        public static KiraStandCore Of(Unit stand) => stand?.FindAbility<KiraStandCore>();

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }

        public void SetAction(KiraStandAction action, float duration, Vector2 target)
        {
            Action = action;
            ActionRemaining = Math.Max(0f, duration);
            ActionTarget = Simulation.IsFinite(target) ? target : default;
        }

        static IKiraStandDashOwner ResolveDashOwner(Simulation sim, Unit stand)
        {
            var owner = sim?.HealthPoolUnit(stand);
            if (owner == null) return null;
            for (int i = 0; i < owner.abilities.Count; i++)
            {
                if (owner.abilities[i] is IKiraStandDashOwner d && d.OwnsActiveStandDash(owner, stand))
                    return d;
            }
            return null;
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            ResolveDashOwner(sim, caster)?.EstimateStandDashDamage(sim, sim?.HealthPoolUnit(caster), caster, dash, target) ?? 0f;

        protected internal override void OnDashStep(Simulation sim, Unit caster, DashState dash, Vector2 fromPos, Vector2 toPos) =>
            ResolveDashOwner(sim, caster)?.OnStandDashStep(sim, sim?.HealthPoolUnit(caster), caster, dash, fromPos, toPos);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target) =>
            ResolveDashOwner(sim, caster)?.OnStandDashHit(sim, sim?.HealthPoolUnit(caster), caster, target);

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason) =>
            ResolveDashOwner(sim, caster)?.OnStandDashFinish(sim, sim?.HealthPoolUnit(caster), caster, dash, reason);

        internal override bool TryResolveDelegatedAttackAbility(Simulation sim, Unit unit, out Unit ownerHero, out Ability heroAbility)
        {
            ownerHero = sim?.HealthPoolUnit(unit);
            heroAbility = ResolveDashOwner(sim, unit) as Ability;
            return ownerHero != null && heroAbility != null;
        }

        internal override bool HasSnapshotState => Action != KiraStandAction.Idle || ActionRemaining > 0f;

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
            if (act > (byte)KiraStandAction.RushDash)
                throw new InvalidDataException("Bad KiraStandCore action.");
            float rem = r.ReadSingle();
            float tx = r.ReadSingle();
            float ty = r.ReadSingle();
            if (!(rem >= 0f) || float.IsInfinity(rem) || !float.IsFinite(tx) || !float.IsFinite(ty))
                throw new InvalidDataException("Bad KiraStandCore state.");
            Action = (KiraStandAction)act;
            ActionRemaining = rem;
            ActionTarget = new Vector2(tx, ty);
        }

        internal override void ResetSnapshotState()
        {
            Action = KiraStandAction.Idle;
            ActionRemaining = 0f;
            ActionTarget = default;
        }
    }

    /// <summary>
    /// Hidden controller ability on Yoshikage Kira managing Killer Queen:
    /// shared-health Stand summoning, 460 u leash return, stun-recall resummon, basic-attack proxy,
    /// Bites the Dust Stand lockout (<see cref="IsStandLockedByBtd"/>), and Quiet Life Stride passive bonuses.
    /// </summary>
    public sealed class KiraStandController : StandControllerAbility, IPassiveStatsAbility
    {
        public const string Name = "kira_stand";

        public override bool IsPassive => true;
        internal override bool IsHiddenSlot(Unit caster) => true;

        protected override string StandLoadout => Loadouts.KiraStand;
        protected override int StandSummonCue => KiraCue.StandSummon;
        protected override int StandDismissCue => KiraCue.StandDismiss;
        protected override int StandRecallAfterStunCue => KiraCue.StandRecallAfterStun;
        protected override int StandTeleportSyncCue => KiraCue.StandTeleportSync;
        protected override int StandAttackHitCue => KiraCue.StandBasicHit;

        public static KiraStandController Of(Unit owner) => owner?.FindAbility<KiraStandController>();

        public static KiraStandController FromData()
        {
            var ctrl = new KiraStandController
            {
                LeashRange = 460f,
                StandMagicResist = 0.30f,
                LingerDuration = 6.0f,
                ReturnSpeed = 1900f,
                ResummonDelay = 0.22f,
            };
            if (HeroData.HasAbility(Name))
            {
                var values = Kv1.Block(HeroData.Ability(Name), "AbilityValues");
                ctrl.LeashRange = Kv1.Float(values, "leash_range", 460f);
                ctrl.StandMagicResist = Math.Clamp(Kv1.Float(values, "stand_magic_resist", 30f) / 100f, 0f, 0.95f);
                ctrl.LingerDuration = Kv1.Float(values, "linger_duration", 6.0f);
                ctrl.ReturnSpeed = Kv1.Float(values, "return_speed", 1900f);
                ctrl.ResummonDelay = Kv1.Float(values, "resummon_delay", 0.22f);
            }
            return ctrl;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }

        public override float EffectiveLeashRange(Unit owner) =>
            LeashRange + (owner != null && owner.HasTalent(KiraTalents.RelentlessRush) ? KiraTalents.RelentlessRushBonusLeash : 0f);

        public bool IsStandLockedByBtd(Unit owner) => KiraCombo.Of(owner)?.LocksStand == true;

        float IPassiveStatsAbility.IntelligenceBonus(Unit owner) =>
            owner != null && !owner.ArePassivesDisabled && owner.HasTalent(KiraTalents.ColdCalculation)
                ? KiraTalents.ColdCalculationBonusInt
                : 0f;

        float IPassiveStatsAbility.MaxHealthBonus(Unit owner)
        {
            if (owner == null) return 0f;
            float bonus = !owner.ArePassivesDisabled && owner.HasTalent(KiraTalents.QuietLifeStride)
                ? KiraTalents.QuietLifeBonusHealth
                : 0f;
            if (KiraSeveredHand.Of(owner)?.UsedThisRound == true)
            {
                float fullMax = Math.Max(1f, owner.BaseMaxHealth + bonus);
                bonus -= fullMax * KiraTalents.SeveredHandMaxHpLossFraction;
            }
            return bonus;
        }

        float IPassiveStatsAbility.MoveSpeedBonus(Unit owner) =>
            owner != null && !owner.ArePassivesDisabled && owner.HasTalent(KiraTalents.QuietLifeStride)
                ? KiraTalents.QuietLifeBonusMoveSpeed
                : 0f;

        protected override bool CanStandBasicAttackProxyAct(Simulation sim, Unit owner, Unit stand) =>
            !IsStandLockedByBtd(owner) && stand?.Dash == null;

        internal override void StepAlways(Simulation sim, Unit owner)
        {
            if (owner != null && IsStandLockedByBtd(owner))
            {
                PendingRecallResummon = false;
                ResummonRemaining = 0f;
                if (GetActiveStand(sim) != null)
                    DismissStand(sim, owner, emitCue: false);
                return;
            }
            base.StepAlways(sim, owner);
        }

        internal override void StepAbility(Simulation sim, Unit owner, float dt, float cdDt)
        {
            if (owner != null && IsStandLockedByBtd(owner))
            {
                PendingRecallResummon = false;
                ResummonRemaining = 0f;
                if (GetActiveStand(sim) != null)
                    DismissStand(sim, owner, emitCue: false);
                return;
            }
            base.StepAbility(sim, owner, dt, cdDt);
        }

        protected override void OnStandResummonExpired(Simulation sim, Unit owner, Vector2 frontPos)
        {
            if (IsStandLockedByBtd(owner)) return;
            CommandStand(sim, owner, frontPos, Simulation.SafeForward(owner), KiraStandAction.Summon, holdDuration: 0.35f);
        }

        protected override void ResetStandCoreOnDismiss(Unit stand) =>
            KiraStandCore.Of(stand)?.ResetSnapshotState();

        protected override void ResetStandCoreOnStun(Unit stand)
        {
            if (KiraStandCore.Of(stand) is KiraStandCore core && core.Action != KiraStandAction.Idle)
                core.SetAction(KiraStandAction.Idle, 0f, default);
        }

        protected override void ResetStandCoreForBasicAttack(Unit stand)
        {
            if (KiraStandCore.Of(stand) is KiraStandCore core && core.Action != KiraStandAction.Idle)
                core.SetAction(KiraStandAction.Idle, 0f, default);
        }

        protected override void StepStandCoreAction(Unit owner, Unit stand, float standDt)
        {
            var core = KiraStandCore.Of(stand);
            if (core != null && core.ActionRemaining > 0f)
            {
                core.ActionRemaining = Math.Max(0f, core.ActionRemaining - standDt);
                if (core.ActionRemaining <= 1e-4f)
                {
                    core.ActionRemaining = 0f;
                    if (core.Action != KiraStandAction.Returning)
                        core.Action = KiraStandAction.Idle;
                }
            }
        }

        protected override void SetStandCoreReturning(Unit stand, bool returning)
        {
            var core = KiraStandCore.Of(stand);
            if (core == null) return;
            if (returning)
            {
                if (core.ActionRemaining <= 0f) core.Action = KiraStandAction.Returning;
            }
            else if (core.Action == KiraStandAction.Returning)
            {
                core.Action = KiraStandAction.Idle;
            }
        }

        /// <summary>Summons Killer Queen (if recalled) or commands the active Stand to strike/pose at <paramref name="desiredPos"/>.</summary>
        public Unit CommandStand(
            Simulation sim,
            Unit owner,
            Vector2 desiredPos,
            Vector2 faceDir,
            KiraStandAction action,
            float holdDuration,
            bool respectLeash = true)
        {
            if (owner == null || IsStandLockedByBtd(owner)) return null;
            var stand = SummonOrCommandStandCore(
                sim,
                owner,
                desiredPos,
                faceDir,
                holdDuration,
                respectLeash,
                spawnAtOwner: false,
                out var clampedPos);
            if (stand == null) return null;

            KiraStandCore.Of(stand)?.SetAction(action, Math.Max(0.24f, holdDuration), clampedPos);
            return stand;
        }
    }
}
