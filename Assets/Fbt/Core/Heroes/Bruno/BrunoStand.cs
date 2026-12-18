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
            BrunoCombo.Of(sim?.GetHero(caster))?.Stage == BrunoComboStage.StandDash;
        internal override bool AllowsDashWhileComboAnchored => true;
        internal override bool IsComboAnchoredActive(Unit caster) => IsComboAction;
        internal override bool IsComboProtectedActive(Unit caster) =>
            Action == BrunoStandAction.ComboRushBarrage || Action == BrunoStandAction.ComboRushLaunch;
        internal override bool IgnoresStunDuringActive(Unit caster) =>
            Action == BrunoStandAction.ArrivederciBarrage || Action == BrunoStandAction.ArrivederciFinish;

        bool ISameTickStunGuardAbility.BlocksSameTickStun(Simulation sim, Unit target, Modifier stun)
        {
            if (sim == null || sim.IsComboStun(stun?.Caster, stun)) return false;
            var owner = sim.GetHero(target);
            var arr = BrunoTArrivederci.Of(owner);
            return arr != null && arr.Phase != BrunoArrivederciPhase.None;
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            var owner = sim?.GetHero(caster);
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
            var owner = sim?.GetHero(caster);
            if (BrunoCombo.Of(owner) is BrunoCombo combo && combo.Stage == BrunoComboStage.StandDash)
                return combo.EstimateStandDashHitDamage(sim, owner, caster, dash, target);
            return BrunoR.Of(owner)?.EstimateStandDashHitDamage(sim, owner, caster, dash, target) ?? 0f;
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            var owner = sim?.GetHero(caster);
            if (BrunoCombo.Of(owner) is BrunoCombo combo && combo.Stage == BrunoComboStage.StandDash)
            {
                combo.OnStandDashHit(sim, owner, caster, target);
                return;
            }
            BrunoR.Of(owner)?.OnStandDashHit(sim, owner, caster, target);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            var owner = sim?.GetHero(caster);
            if (BrunoCombo.Of(owner) is BrunoCombo combo && combo.Stage == BrunoComboStage.StandDash)
            {
                combo.OnStandDashFinish(sim, owner, caster, dash, reason);
                return;
            }
            BrunoR.Of(owner)?.OnStandDashFinish(sim, owner, caster, dash, reason);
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
    public sealed class BrunoStandController : Ability, IBasicAttackProxyAbility, IPassiveStatsAbility
    {
        public const int CueSummon = 1;
        public const int CueDismiss = 2;
        public const int CuePunchGround = 3;
        public const int CuePunchWall = 4;
        public const int CueRecallAfterStun = 5;
        public const int CueTeleportSync = 6;
        public const int CueAttackHit = 7;

        public const float DefaultFrontOffset = 112f;
        public const float DefaultShoulderOffset = 28f;
        public const float StandAutoAttackRange = 340f;
        const float StandAttackOffsetFromTarget = 88f;
        const float ArriveEps = 24f;
        const float AnchorGlideSpeed = 2400f;

        public override bool IsPassive => true;
        internal override bool IsHiddenSlot(Unit caster) => true;

        public float LeashRange { get; set; } = 500f;
        public float StandMagicResist { get; set; } = 0.30f;
        public float LingerDuration { get; set; } = 6.0f;
        public float ReturnSpeed { get; set; } = 1800f;
        public float ResummonDelay { get; set; } = 0.22f;
        public float MaxStunnedLeashHold { get; set; } = 1.5f;

        public int StandUnitId { get; internal set; } = -1;
        public float ActiveRemaining { get; internal set; }
        public bool Returning { get; internal set; }
        public bool PendingRecallResummon { get; internal set; }
        public float ResummonRemaining { get; internal set; }
        public bool PendingRecallOnHide { get; internal set; }
        public float AnchorOverrideRemaining { get; internal set; }
        public float LeashGraceRemaining { get; internal set; }
        public float StunnedLeashElapsed { get; internal set; }
        public Vector2 AnchorPosition { get; internal set; }
        public Vector2 AnchorFacing { get; internal set; } = Vector2.UnitX;
        public long SeenOwnerTeleportTick { get; internal set; } = -1;
        public long SeenOwnerBlinkTick { get; internal set; } = -1;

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

        public Unit GetActiveStand(Simulation sim)
        {
            if (sim == null || StandUnitId < 0) return null;
            var u = sim.GetUnit(StandUnitId);
            return u != null && u.IsAlive && u.Kind == UnitKind.Decoy && u.Loadout == Loadouts.BrunoStand ? u : null;
        }

        public bool IsStandStunned(Simulation sim) =>
            GetActiveStand(sim) is Unit stand && Simulation.IsEffectivelyStunned(stand);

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

        public static Vector2 FrontPositionOf(Simulation sim, Unit owner, float forwardDist = DefaultFrontOffset)
        {
            var fwd = Simulation.SafeForward(owner);
            var right = new Vector2(fwd.Y, -fwd.X);
            var desired = owner.Position + fwd * forwardDist + right * DefaultShoulderOffset;
            return sim.Nav != null && sim.Nav.IsLoaded ? sim.ClampBlink(owner.Position, desired) : desired;
        }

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

        public Vector2 ClampToLeash(Unit owner, Vector2 desired)
        {
            if (owner == null || !Simulation.IsFinite(desired)) return owner?.Position ?? default;
            var delta = desired - owner.Position;
            float distSq = delta.LengthSquared();
            float max = Math.Max(40f, LeashRange - 4f);
            if (distSq <= max * max) return desired;
            return owner.Position + delta / MathF.Sqrt(distSq) * max;
        }

        internal bool IsLeashBypassed(Unit owner) =>
            LeashGraceRemaining > 0f
            || (BrunoR.Of(owner)?.Phase ?? BrunoRPhase.None) != BrunoRPhase.None
            || (BrunoT.Of(owner)?.Phase ?? BrunoTPhase.None) != BrunoTPhase.None
            || (BrunoTArrivederci.Of(owner)?.Phase ?? BrunoArrivederciPhase.None) != BrunoArrivederciPhase.None;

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
            if (stand == null)
            {
                stand = SpawnStandUnit(sim, owner, clampedPos, safeFace);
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
            StunnedLeashElapsed = 0f;
            AnchorOverrideRemaining = Math.Max(0f, holdDuration);
            AnchorPosition = clampedPos;
            AnchorFacing = safeFace;

            if (freshlySummoned)
            {
                stand.Position = clampedPos;
                for (int h = 0; h < stand.history.Length; h++) stand.history[h] = clampedPos;
                stand.LastTeleportTick = sim.Tick;
                Simulation.Face(stand, safeFace, instant: true);
                EmitStandCue(sim, owner, CueSummon, clampedPos);
            }
            else
            {
                Simulation.Face(stand, safeFace, instant: true);
            }

            if (BrunoStandCore.Of(stand) is BrunoStandCore core)
                core.SetAction(action, actionDuration, clampedPos);

            if (action == BrunoStandAction.PunchGround)
                EmitStandCue(sim, owner, CuePunchGround, clampedPos);
            else if (action == BrunoStandAction.PunchWall)
                EmitStandCue(sim, owner, CuePunchWall, clampedPos);

            return stand;
        }

        Unit SpawnStandUnit(Simulation sim, Unit owner, Vector2 pos, Vector2 face)
        {
            var stand = sim.SpawnOrReuseCompanion(owner, UnitKind.Decoy, Loadouts.BrunoStand, owner.MaxHealth, 0f);
            if (stand == null)
            {
                // Client mirror fallback: reuse known unit slot if already replicated.
                if (StandUnitId >= 0 && sim.GetUnit(StandUnitId) is Unit replicated && replicated.Loadout == Loadouts.BrunoStand)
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

        internal void DismissStand(Simulation sim, Unit owner, bool emitCue)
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
                if (BrunoStandCore.Of(stand) is BrunoStandCore core) core.ResetSnapshotState();
                if (emitCue) EmitStandCue(sim, owner, CueDismiss, pos);
            }
            ActiveRemaining = 0f;
            Returning = false;
            AnchorOverrideRemaining = 0f;
            LeashGraceRemaining = 0f;
            StunnedLeashElapsed = 0f;
            PendingRecallOnHide = false;
        }

        // ── IBasicAttackProxyAbility (active Sticky Fingers auto-attacks instead of Bruno) ──

        bool IBasicAttackProxyAbility.IsBasicAttackProxyActive(Simulation sim, Unit owner) =>
            GetActiveStand(sim) != null;

        bool IBasicAttackProxyAbility.CanBasicAttackProxyAct(Simulation sim, Unit owner) =>
            GetActiveStand(sim) is Unit stand
            && !Simulation.IsEffectivelyStunned(stand)
            && stand.Knockback == null
            && !BrunoStandBarrier.IsHolding(owner)
            && (BrunoCombo.Of(owner)?.IsControllingStand != true)
            && (BrunoQ.Of(owner)?.Phase ?? BrunoQPhase.None) == BrunoQPhase.None
            && (BrunoR.Of(owner)?.Phase ?? BrunoRPhase.None) == BrunoRPhase.None
            && (BrunoT.Of(owner)?.Phase ?? BrunoTPhase.None) == BrunoTPhase.None
            && (BrunoTArrivederci.Of(owner)?.Phase ?? BrunoArrivederciPhase.None) == BrunoArrivederciPhase.None;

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
            if (BrunoStandCore.Of(stand) is BrunoStandCore core && core.Action != BrunoStandAction.Idle)
                core.SetAction(BrunoStandAction.Idle, 0f, default);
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
                            BrunoStandAction.Summon, actionDuration: 0.45f, holdDuration: 0f);
                    }
                }
                return;
            }

            var stand = GetActiveStand(sim);
            if (stand == null)
            {
                StunnedLeashElapsed = 0f;
                return;
            }

            if (LeashGraceRemaining > 0f)
                LeashGraceRemaining = Math.Max(0f, LeashGraceRemaining - dt);

            bool standStunned = Simulation.IsEffectivelyStunned(stand);
            if (standStunned)
                LeashGraceRemaining = 0f;

            float distSq = Vector2.DistanceSquared(owner.Position, stand.Position);
            bool allowStandWhileHidden = BrunoD.Of(owner)?.AllowStandWhileOwnerHidden == true
                || (!standStunned && IsStandBusy(owner));
            if (owner.IsHiddenFromMap && !allowStandWhileHidden)
            {
                if (!standStunned)
                {
                    DismissStand(sim, owner, emitCue: true);
                    PendingRecallResummon = false;
                }
                else
                {
                    PendingRecallOnHide = true;
                    if (distSq > LeashRange * LeashRange && !stand.IsComboProtected && !stand.IsComboAnchored)
                    {
                        StunnedLeashElapsed += dt;
                        if (StunnedLeashElapsed >= MaxStunnedLeashHold - 1e-4f)
                        {
                            PendingRecallResummon = false;
                            DismissStand(sim, owner, emitCue: true);
                        }
                    }
                    else
                    {
                        StunnedLeashElapsed = 0f;
                    }
                }
                return;
            }

            bool comboControlling = BrunoCombo.Of(owner)?.IsControllingStand == true;
            bool leashBypassed = comboControlling || (!standStunned && IsLeashBypassed(owner));
            bool leashBroken = !leashBypassed && distSq > LeashRange * LeashRange;
            if (leashBroken)
            {
                if (standStunned)
                {
                    // Stunned beyond 500 u: stays stunned until stun expires or max 1.5 s leash cap, then recalls and resummons in front of Bruno.
                    PendingRecallResummon = true;
                    AnchorOverrideRemaining = 0f;
                    Returning = false;
                    if (BrunoStandCore.Of(stand) is BrunoStandCore leashStunnedCore
                        && leashStunnedCore.Action != BrunoStandAction.Idle
                        && !leashStunnedCore.IsComboAction)
                        leashStunnedCore.SetAction(BrunoStandAction.Idle, 0f, default);
                    if (!stand.IsComboProtected && !stand.IsComboAnchored)
                    {
                        StunnedLeashElapsed += dt;
                        if (StunnedLeashElapsed >= MaxStunnedLeashHold - 1e-4f)
                        {
                            PendingRecallResummon = false;
                            var recallPos = stand.Position;
                            DismissStand(sim, owner, emitCue: false);
                            EmitStandCue(sim, owner, CueRecallAfterStun, recallPos);
                            ResummonRemaining = ResummonDelay;
                        }
                    }
                    return;
                }
                StunnedLeashElapsed = 0f;
                if (stand.Knockback == null && stand.Dash == null)
                {
                    Returning = true;
                    AnchorOverrideRemaining = 0f;
                }
            }
            else
            {
                StunnedLeashElapsed = 0f;
            }

            if (standStunned)
            {
                AnchorOverrideRemaining = 0f;
                Returning = false;
                if (BrunoStandCore.Of(stand) is BrunoStandCore stunnedCore
                    && stunnedCore.Action != BrunoStandAction.Idle
                    && !stunnedCore.IsComboAction)
                    stunnedCore.SetAction(BrunoStandAction.Idle, 0f, default);
                return;
            }

            if (PendingRecallOnHide && !allowStandWhileHidden)
            {
                PendingRecallOnHide = false;
                if (owner.IsHiddenFromMap)
                {
                    DismissStand(sim, owner, emitCue: true);
                    return;
                }
            }

            // Stun just ended after leash was broken: recall and immediately resummon in front of Bruno!
            if (PendingRecallResummon)
            {
                PendingRecallResummon = false;
                var recallPos = stand.Position;
                DismissStand(sim, owner, emitCue: false);
                EmitStandCue(sim, owner, CueRecallAfterStun, recallPos);
                ResummonRemaining = ResummonDelay;
                return;
            }

            var core = BrunoStandCore.Of(stand);
            float standDt = Simulation.TickDt * stand.TimeScale;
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

            if (stand.Knockback != null || stand.Dash != null)
            {
                if (stand.Dash != null)
                    ActiveRemaining = Math.Max(ActiveRemaining, 1.5f);
                return;
            }

            if (AnchorOverrideRemaining > 0f)
            {
                AnchorOverrideRemaining = Math.Max(0f, AnchorOverrideRemaining - dt);
                var goal = leashBypassed ? AnchorPosition : ClampToLeash(owner, AnchorPosition);
                float glideSpeed = (BrunoR.Of(owner)?.Phase ?? BrunoRPhase.None) == BrunoRPhase.Barrage
                    ? 540f
                    : AnchorGlideSpeed;
                StepStandGlide(stand, goal, glideSpeed, standDt);
                Simulation.Face(stand, AnchorFacing, instant: true);
                return;
            }

            var frontGoal = FrontPositionOf(sim, owner);
            if (Returning)
            {
                if (core != null && core.ActionRemaining <= 0f)
                    core.Action = BrunoStandAction.Returning;
                if (StepStandGlide(stand, frontGoal, ReturnSpeed, standDt))
                {
                    Returning = false;
                    if (core != null && core.Action == BrunoStandAction.Returning)
                        core.Action = BrunoStandAction.Idle;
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

            if (BrunoStandBarrier.IsHolding(owner))
            {
                ActiveRemaining = Math.Max(ActiveRemaining, 1.0f);
            }
            else if (ActiveRemaining > 0f)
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

            // Every hero teleport teleports Bruno and Sticky Fingers together (preserving Stand's modifiers/stun state).
            var dest = FrontPositionOf(sim, owner);
            stand.Position = dest;
            for (int h = 0; h < stand.history.Length; h++) stand.history[h] = dest;
            stand.Knockback = null;
            stand.MoveTarget = null;
            stand.LastTeleportTick = sim.Tick;
            Simulation.Face(stand, Simulation.SafeForward(owner), instant: true);
            Returning = false;
            PendingRecallResummon = false;
            StunnedLeashElapsed = 0f;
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
            || LeashGraceRemaining > 0f || StunnedLeashElapsed > 0f
            || SeenOwnerTeleportTick >= 0 || SeenOwnerBlinkTick >= 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(StandUnitId);
            w.Write(ActiveRemaining);
            byte flags = 0;
            if (Returning) flags |= 1 << 0;
            if (PendingRecallResummon) flags |= 1 << 1;
            if (PendingRecallOnHide) flags |= 1 << 2;
            if (LeashGraceRemaining > 0f) flags |= 1 << 3;
            if (StunnedLeashElapsed > 0f) flags |= 1 << 4;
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
            if (LeashGraceRemaining > 0f)
                w.Write(LeashGraceRemaining);
            if (StunnedLeashElapsed > 0f)
                w.Write(StunnedLeashElapsed);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            int standId = r.ReadInt32();
            float activeRem = r.ReadSingle();
            byte flags = r.ReadByte();
            float resummonRem = r.ReadSingle();
            float anchorRem = r.ReadSingle();
            if (standId < -1 || standId >= sim.Units.Count || (flags & ~0x1F) != 0
                || !(activeRem >= 0f) || float.IsInfinity(activeRem)
                || !(resummonRem >= 0f) || float.IsInfinity(resummonRem)
                || !(anchorRem >= 0f) || float.IsInfinity(anchorRem))
                throw new InvalidDataException("Bad BrunoStandController state.");

            Vector2 anchorPos = default;
            Vector2 anchorFace = Vector2.UnitX;
            if (anchorRem > 0f)
            {
                float ax = r.ReadSingle(), ay = r.ReadSingle(), fx = r.ReadSingle(), fy = r.ReadSingle();
                if (!float.IsFinite(ax) || !float.IsFinite(ay) || !float.IsFinite(fx) || !float.IsFinite(fy))
                    throw new InvalidDataException("Bad BrunoStandController anchor.");
                anchorPos = new Vector2(ax, ay);
                anchorFace = Simulation.SafeForwardOr(new Vector2(fx, fy), Vector2.UnitX);
            }
            long seenTp = r.ReadInt64();
            long seenBlink = r.ReadInt64();
            if (seenTp < -1 || seenTp > sim.Tick || seenBlink < -1 || seenBlink > sim.Tick)
                throw new InvalidDataException("Bad BrunoStandController teleport ticks.");
            float leashGrace = (flags & (1 << 3)) != 0 ? r.ReadSingle() : 0f;
            if (!(leashGrace >= 0f && leashGrace <= 15f))
                throw new InvalidDataException("Bad BrunoStandController leash grace.");
            float stunnedLeash = (flags & (1 << 4)) != 0 ? r.ReadSingle() : 0f;
            if (!(stunnedLeash >= 0f && stunnedLeash <= 15f))
                throw new InvalidDataException("Bad BrunoStandController stunned leash.");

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
            LeashGraceRemaining = leashGrace;
            StunnedLeashElapsed = stunnedLeash;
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
            LeashGraceRemaining = 0f;
            StunnedLeashElapsed = 0f;
            AnchorPosition = default;
            AnchorFacing = Vector2.UnitX;
            SeenOwnerTeleportTick = -1;
            SeenOwnerBlinkTick = -1;
        }
    }
}
