using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum BrunoStandAction : byte
    {
        Idle = 0,
        Summon = 1,
        PunchGround = 2,
        PunchWall = 3,
        Returning = 4,
        Uppercut = 5,
        GrabReach = 6,
        GrabPull = 7,
        HookWindup = 8,
        HookExtend = 9,
        HookPull = 10,
        SlamGround = 11,
        OverheadSlam = 12,
        ArrivederciBarrage = 13,
        ArrivederciFinish = 14,
        Guard = 15,
        RushDash = 16,
        RushBarrage = 17,
        RushFinisher = 18,
        ComboDash = 19,
        ComboRushBarrage = 20,
        ComboRushLaunch = 21,
    }

    /// <summary>Core ability carried by Sticky Fingers (<see cref="Loadouts.BrunoStand"/>): marks the Stand as a shared-health companion and replicates its active animation pose.</summary>
    public sealed class BrunoStandCore : Ability, ISameTickStunGuardAbility
    {
        public override bool IsPassive => true;
        internal override bool SharesOwnerHealth => true;
        internal override bool IgnoresSharedCompanionHit(Simulation sim, Unit caster) =>
            BrunoCombo.Of(sim?.HealthPoolUnit(caster))?.Stage == BrunoComboStage.StandDash;
        internal override bool AllowsDashWhileComboAnchored => true;
        internal override bool IsComboAnchoredActive(Unit caster) => IsComboAction;
        internal override bool IsComboProtectedActive(Unit caster) =>
            Action == BrunoStandAction.ComboRushBarrage || Action == BrunoStandAction.ComboRushLaunch;
        internal override bool IgnoresStunDuringActive(Unit caster) =>
            Action == BrunoStandAction.ArrivederciBarrage || Action == BrunoStandAction.ArrivederciFinish;

        bool ISameTickStunGuardAbility.BlocksSameTickStun(Simulation sim, Unit target, Modifier stun)
        {
            if (sim == null || sim.IsComboStun(stun?.Caster, stun)) return false;
            var owner = sim.HealthPoolUnit(target);
            var arr = BrunoTArrivederci.Of(owner);
            return arr != null && arr.Phase != BrunoArrivederciPhase.None;
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            var owner = sim?.HealthPoolUnit(caster);
            var arr = BrunoTArrivederci.Of(owner);
            if (arr != null && arr.Phase != BrunoArrivederciPhase.None)
                arr.Abort(sim, owner, settleVictim: true);
        }

        public BrunoStandAction Action { get; internal set; }
        public float ActionRemaining { get; internal set; }
        public Vector2 ActionTarget { get; internal set; }
        public bool IsComboAction =>
            Action == BrunoStandAction.ComboDash
            || Action == BrunoStandAction.ComboRushBarrage
            || Action == BrunoStandAction.ComboRushLaunch;

        public static BrunoStandCore Of(Unit stand) => stand?.FindAbility<BrunoStandCore>();

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target)
        {
            var owner = sim?.HealthPoolUnit(caster);
            if (BrunoCombo.Of(owner) is BrunoCombo combo && combo.Stage == BrunoComboStage.StandDash)
                return combo.EstimateStandDashHitDamage(sim, owner, caster, dash, target);
            return BrunoR.Of(owner)?.EstimateStandDashHitDamage(sim, owner, caster, dash, target) ?? 0f;
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            var owner = sim?.HealthPoolUnit(caster);
            if (BrunoCombo.Of(owner) is BrunoCombo combo && combo.Stage == BrunoComboStage.StandDash)
            {
                combo.OnStandDashHit(sim, owner, caster, target);
                return;
            }
            BrunoR.Of(owner)?.OnStandDashHit(sim, owner, caster, target);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            var owner = sim?.HealthPoolUnit(caster);
            if (BrunoCombo.Of(owner) is BrunoCombo combo && combo.Stage == BrunoComboStage.StandDash)
            {
                combo.OnStandDashFinish(sim, owner, caster, dash, reason);
                return;
            }
            BrunoR.Of(owner)?.OnStandDashFinish(sim, owner, caster, dash, reason);
        }

        internal override bool TryResolveDelegatedAttackAbility(Simulation sim, Unit unit, out Unit ownerHero, out Ability heroAbility)
        {
            ownerHero = sim?.HealthPoolUnit(unit);
            if (ownerHero == null) { heroAbility = null; return false; }
            if (BrunoCombo.Of(ownerHero) is BrunoCombo combo && combo.Stage == BrunoComboStage.StandDash)
            {
                heroAbility = combo;
                return true;
            }
            heroAbility = BrunoR.Of(ownerHero);
            return heroAbility != null;
        }

        internal void SetAction(BrunoStandAction action, float duration, Vector2 target)
        {
            Action = action;
            ActionRemaining = Math.Max(0f, duration);
            ActionTarget = Simulation.IsFinite(target) ? target : default;
        }

        internal override bool HasSnapshotState => Action != BrunoStandAction.Idle || ActionRemaining > 0f;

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
            if (act > (byte)BrunoStandAction.ComboRushLaunch) throw new InvalidDataException("Bad BrunoStandCore action.");
            float rem = r.ReadSingle();
            float tx = r.ReadSingle(), ty = r.ReadSingle();
            if (!(rem >= 0f) || float.IsInfinity(rem) || !float.IsFinite(tx) || !float.IsFinite(ty))
                throw new InvalidDataException("Bad BrunoStandCore state.");
            Action = (BrunoStandAction)act;
            ActionRemaining = rem;
            ActionTarget = new Vector2(tx, ty);
        }

        internal override void ResetSnapshotState()
        {
            Action = BrunoStandAction.Idle;
            ActionRemaining = 0f;
            ActionTarget = default;
        }
    }

    /// <summary>
    /// Hidden controller ability on Bruno Bucciarati managing Sticky Fingers:
    /// summoning in front of Bruno on skills, 30% MR sharing Bruno's HP pool, 500 u leash fly-back,
    /// stun-break recall &amp; resummon, and synced teleports.
    /// </summary>
    public sealed class BrunoStandController : StandControllerAbility, IPassiveStatsAbility
    {
        public const int CueSummon = 1;
        public const int CueDismiss = 2;
        public const int CuePunchGround = 3;
        public const int CuePunchWall = 4;
        public const int CueRecallAfterStun = 5;
        public const int CueTeleportSync = 6;
        public const int CueAttackHit = 7;

        public override bool IsPassive => true;
        internal override bool IsHiddenSlot(Unit caster) => true;

        protected override string StandLoadout => Loadouts.BrunoStand;
        protected override int StandSummonCue => CueSummon;
        protected override int StandDismissCue => CueDismiss;
        protected override int StandRecallAfterStunCue => CueRecallAfterStun;
        protected override int StandTeleportSyncCue => CueTeleportSync;
        protected override int StandAttackHitCue => CueAttackHit;

        public static BrunoStandController Of(Unit owner) => owner?.FindAbility<BrunoStandController>();

        public static BrunoStandController FromData()
        {
            var ctrl = new BrunoStandController();
            if (HeroData.HasAbility(BrunoD.Name))
            {
                var values = Kv1.Block(HeroData.Ability(BrunoD.Name), "AbilityValues");
                ctrl.LeashRange = Kv1.Float(values, "stand_leash_range", 500f);
                ctrl.StandMagicResist = Math.Clamp(Kv1.Float(values, "stand_magic_resist", 30f) / 100f, 0f, 0.95f);
                ctrl.LingerDuration = Kv1.Float(values, "stand_linger_duration", 6.0f);
                ctrl.ReturnSpeed = Kv1.Float(values, "stand_return_speed", 1800f);
                ctrl.ResummonDelay = Kv1.Float(values, "stand_resummon_delay", 0.22f);
                ctrl.MaxStunnedLeashHold = Math.Max(0.1f, Kv1.Float(values, "stand_stun_leash_max_delay", 1.5f));
            }
            return ctrl;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }

        public bool IsStandBusy(Unit owner, Ability except = null)
        {
            if (owner == null) return false;
            if (owner.Casting != null && owner.Casting != except && owner.Casting.AllowsMovementDuringCastFor(owner))
                return true;
            var q = BrunoQ.Of(owner);
            if (q != null && q != except && q.Phase != BrunoQPhase.None) return true;
            var r = BrunoR.Of(owner);
            if (r != null && r != except && r.Phase != BrunoRPhase.None) return true;
            var t = BrunoT.Of(owner);
            if (t != null && t != except && t.Phase != BrunoTPhase.None) return true;
            var arr = BrunoTArrivederci.Of(owner);
            if (arr != null && arr != except && arr.Phase != BrunoArrivederciPhase.None) return true;
            var d = BrunoD.Of(owner);
            if (d != null && d != except
                && (d.Phase == BrunoZipperPhase.UppercutWindup
                    || d.Phase == BrunoZipperPhase.GrabWindup
                    || d.Phase == BrunoZipperPhase.GrabPulling))
                return true;
            if (except is not BrunoStandBarrier && BrunoStandBarrier.IsHolding(owner)) return true;
            if (except is not BrunoCombo && BrunoCombo.Of(owner)?.IsControllingStand == true) return true;
            return false;
        }

        public bool CanUseStandSkill(Simulation sim, Unit owner, Ability except = null) =>
            !IsStandStunned(sim) && !IsStandBusy(owner, except);

        float IPassiveStatsAbility.AgilityBonus(Unit owner) =>
            BrunoTalents.HasCapoAgility(owner) ? BrunoTalents.CapoAgilityBonus : 0f;

        float IPassiveStatsAbility.MaxHealthBonus(Unit owner) =>
            BrunoTalents.HasLeaderResolve(owner) ? BrunoTalents.LeaderResolveMaxHealthBonus : 0f;

        float IPassiveStatsAbility.MoveSpeedBonus(Unit owner) =>
            BrunoTalents.HasLeaderResolve(owner) ? BrunoTalents.LeaderResolveMoveSpeedBonus : 0f;

        internal void OnTalentsChanged(Simulation sim, Unit owner)
        {
            if (sim == null || owner == null) return;
            var stand = GetActiveStand(sim);
            if (stand != null && owner.IsAlive)
            {
                stand.BaseMaxHealth = owner.MaxHealth;
                stand.Health = owner.Health;
            }
        }

        protected override bool AllowStandWhileOwnerHidden(Unit owner, bool standStunned) =>
            BrunoD.Of(owner)?.AllowStandWhileOwnerHidden == true
            || (!standStunned && IsStandBusy(owner));

        protected override bool IsStandComboControlling(Unit owner) =>
            BrunoCombo.Of(owner)?.IsControllingStand == true;

        protected override bool IsStandLeashBypassed(Unit owner) =>
            LeashGraceRemaining > 0f
            || (BrunoR.Of(owner)?.Phase ?? BrunoRPhase.None) != BrunoRPhase.None
            || (BrunoT.Of(owner)?.Phase ?? BrunoTPhase.None) != BrunoTPhase.None
            || (BrunoTArrivederci.Of(owner)?.Phase ?? BrunoArrivederciPhase.None) != BrunoArrivederciPhase.None;

        protected override bool ShouldKeepStandActive(Unit owner) =>
            BrunoStandBarrier.IsHolding(owner);

        protected override float ResolveAnchorGlideSpeed(Unit owner, Unit stand) =>
            (BrunoR.Of(owner)?.Phase ?? BrunoRPhase.None) == BrunoRPhase.Barrage
                ? 540f
                : AnchorGlideSpeed;

        protected override bool CanStandBasicAttackProxyAct(Simulation sim, Unit owner, Unit stand) =>
            !BrunoStandBarrier.IsHolding(owner)
            && (BrunoCombo.Of(owner)?.IsControllingStand != true)
            && (BrunoQ.Of(owner)?.Phase ?? BrunoQPhase.None) == BrunoQPhase.None
            && (BrunoR.Of(owner)?.Phase ?? BrunoRPhase.None) == BrunoRPhase.None
            && (BrunoT.Of(owner)?.Phase ?? BrunoTPhase.None) == BrunoTPhase.None
            && (BrunoTArrivederci.Of(owner)?.Phase ?? BrunoArrivederciPhase.None) == BrunoArrivederciPhase.None;

        protected override void OnStandResummonExpired(Simulation sim, Unit owner, Vector2 frontPos) =>
            SummonOrCommandStand(sim, owner, frontPos, Simulation.SafeForward(owner),
                BrunoStandAction.Summon, actionDuration: 0.45f, holdDuration: 0f);

        protected override void ResetStandCoreOnDismiss(Unit stand)
        {
            if (BrunoStandCore.Of(stand) is BrunoStandCore core)
                core.ResetSnapshotState();
        }

        protected override void ResetStandCoreOnStun(Unit stand)
        {
            if (BrunoStandCore.Of(stand) is BrunoStandCore core
                && core.Action != BrunoStandAction.Idle
                && !core.IsComboAction)
                core.SetAction(BrunoStandAction.Idle, 0f, default);
        }

        protected override void ResetStandCoreForBasicAttack(Unit stand)
        {
            if (BrunoStandCore.Of(stand) is BrunoStandCore core && core.Action != BrunoStandAction.Idle)
                core.SetAction(BrunoStandAction.Idle, 0f, default);
        }

        protected override void StepStandCoreAction(Unit owner, Unit stand, float standDt)
        {
            var core = BrunoStandCore.Of(stand);
            if (core != null && core.ActionRemaining > 0f)
            {
                core.ActionRemaining = Math.Max(0f, core.ActionRemaining - standDt);
                if (core.ActionRemaining <= 1e-4f)
                {
                    core.ActionRemaining = 0f;
                    if (core.Action != BrunoStandAction.Returning
                        && !(core.Action == BrunoStandAction.Guard && BrunoStandBarrier.IsHolding(owner)))
                        core.Action = BrunoStandAction.Idle;
                }
            }
        }

        protected override void SetStandCoreReturning(Unit stand, bool returning)
        {
            var core = BrunoStandCore.Of(stand);
            if (core == null) return;
            if (returning)
            {
                if (core.ActionRemaining <= 0f) core.Action = BrunoStandAction.Returning;
            }
            else if (core.Action == BrunoStandAction.Returning)
            {
                core.Action = BrunoStandAction.Idle;
            }
        }

        /// <summary>Summons Sticky Fingers (if recalled) or commands the active Stand to strike/hover at <paramref name="desiredPos"/>.</summary>
        public Unit SummonOrCommandStand(
            Simulation sim,
            Unit owner,
            Vector2 desiredPos,
            Vector2 faceDir,
            BrunoStandAction action,
            float actionDuration,
            float holdDuration,
            bool respectLeash = true)
        {
            var stand = SummonOrCommandStandCore(sim, owner, desiredPos, faceDir, holdDuration,
                respectLeash, spawnAtOwner: false, out var clampedPos);
            if (stand == null) return null;

            if (BrunoStandCore.Of(stand) is BrunoStandCore core)
                core.SetAction(action, actionDuration, clampedPos);

            if (action == BrunoStandAction.PunchGround)
                EmitStandCue(sim, owner, CuePunchGround, clampedPos);
            else if (action == BrunoStandAction.PunchWall)
                EmitStandCue(sim, owner, CuePunchWall, clampedPos);

            return stand;
        }

        public void NotifyOwnerHidInZipper(Simulation sim, Unit owner)
        {
            ResummonRemaining = 0f;
            var stand = GetActiveStand(sim);
            if (stand == null) return;
            bool stunned = Simulation.IsEffectivelyStunned(stand);
            if (stunned || IsStandBusy(owner))
            {
                PendingRecallOnHide = true;
                if (stunned) AnchorOverrideRemaining = 0f;
                return;
            }
            DismissStand(sim, owner, emitCue: true);
        }
    }
}
