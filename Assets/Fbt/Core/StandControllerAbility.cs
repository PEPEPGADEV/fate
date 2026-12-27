using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Shared base controller for Stand-style companion abilities (e.g. Sticky Fingers, Heaven's Door):
    /// manages companion summoning, shared-health sync, leash return / stunned-leash recall cap,
    /// basic-attack proxy orchestration, teleport sync, and binary snapshot serialization.
    /// </summary>
    public abstract class StandControllerAbility : Ability, IBasicAttackProxyAbility
    {
        public const float DefaultFrontOffset = 112f;
        public const float DefaultShoulderOffset = 28f;
        public const float StandAutoAttackRange = 340f;
        protected const float StandAttackOffsetFromTarget = 88f;
        protected const float ArriveEps = 24f;
        protected const float AnchorGlideSpeed = 2400f;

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

        protected abstract string StandLoadout { get; }
        protected abstract int StandSummonCue { get; }
        protected abstract int StandDismissCue { get; }
        protected abstract int StandRecallAfterStunCue { get; }
        protected abstract int StandTeleportSyncCue { get; }
        protected abstract int StandAttackHitCue { get; }

        public virtual float EffectiveLeashRange(Unit owner) => LeashRange;
        protected virtual bool AllowStandWhileOwnerHidden(Unit owner, bool standStunned) => false;
        protected virtual bool IsStandComboControlling(Unit owner) => false;
        protected virtual bool IsStandLeashBypassed(Unit owner) => LeashGraceRemaining > 0f;
        protected virtual bool ShouldKeepStandActive(Unit owner) => false;
        protected virtual float ResolveAnchorGlideSpeed(Unit owner, Unit stand) => AnchorGlideSpeed;
        protected virtual bool CanStandBasicAttackProxyAct(Simulation sim, Unit owner, Unit stand) => true;

        protected abstract void OnStandResummonExpired(Simulation sim, Unit owner, Vector2 frontPos);
        protected abstract void ResetStandCoreOnDismiss(Unit stand);
        protected abstract void ResetStandCoreOnStun(Unit stand);
        protected abstract void ResetStandCoreForBasicAttack(Unit stand);
        protected abstract void StepStandCoreAction(Unit owner, Unit stand, float standDt);
        protected abstract void SetStandCoreReturning(Unit stand, bool returning);

        public Unit GetActiveStand(Simulation sim)
        {
            if (sim == null || StandUnitId < 0) return null;
            var u = sim.GetUnit(StandUnitId);
            return u != null && u.IsAlive && u.Kind == UnitKind.Decoy && u.Loadout == StandLoadout ? u : null;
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

        protected Unit SummonOrCommandStandCore(
            Simulation sim,
            Unit owner,
            Vector2 desiredPos,
            Vector2 faceDir,
            float holdDuration,
            bool respectLeash,
            bool spawnAtOwner,
            out Vector2 clampedPos)
        {
            clampedPos = desiredPos;
            if (sim == null || owner == null || !owner.IsAlive) return null;
            var existing = GetActiveStand(sim);
            if (existing != null && Simulation.IsEffectivelyStunned(existing))
                return null;

            clampedPos = respectLeash ? ClampToLeash(owner, desiredPos) : desiredPos;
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
            StunnedLeashElapsed = 0f;
            AnchorOverrideRemaining = Math.Max(0f, holdDuration);
            AnchorPosition = clampedPos;
            AnchorFacing = safeFace;

            if (freshlySummoned)
            {
                stand.SnapPosition(initialSpawnPos, sim.Tick);
                Simulation.Face(stand, safeFace, instant: true);
                EmitStandCue(sim, owner, StandSummonCue, initialSpawnPos);
            }
            else
            {
                Simulation.Face(stand, safeFace, instant: true);
            }

            return stand;
        }

        Unit SpawnStandUnit(Simulation sim, Unit owner, Vector2 pos, Vector2 face)
        {
            var stand = sim.SpawnOrReuseCompanion(owner, UnitKind.Decoy, StandLoadout, owner.MaxHealth, 0f);
            if (stand == null)
            {
                if (StandUnitId >= 0 && sim.GetUnit(StandUnitId) is Unit replicated && replicated.Loadout == StandLoadout)
                    stand = replicated;
                else
                    return null;
            }
            stand.BaseMagicResistance = StandMagicResist;
            stand.BaseMaxHealth = owner.MaxHealth;
            stand.Health = owner.Health;
            stand.SnapPosition(pos, sim.Tick);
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
                stand.ClearBufferedOrders();
                stand.ClearPendingCast();
                stand.modifiers.Clear();
                ResetStandCoreOnDismiss(stand);
                if (emitCue) EmitStandCue(sim, owner, StandDismissCue, pos);
            }
            ActiveRemaining = 0f;
            Returning = false;
            AnchorOverrideRemaining = 0f;
            LeashGraceRemaining = 0f;
            StunnedLeashElapsed = 0f;
            PendingRecallOnHide = false;
        }

        protected void EmitStandCue(Simulation sim, Unit owner, int cue, Vector2 pos) =>
            EmitCue(sim, owner, cue, position: pos);

        bool IBasicAttackProxyAbility.IsBasicAttackProxyActive(Simulation sim, Unit owner) =>
            GetActiveStand(sim) != null;

        bool IBasicAttackProxyAbility.CanBasicAttackProxyAct(Simulation sim, Unit owner) =>
            GetActiveStand(sim) is Unit stand
            && !Simulation.IsEffectivelyStunned(stand)
            && stand.Knockback == null
            && CanStandBasicAttackProxyAct(sim, owner, stand);

        Unit IBasicAttackProxyAbility.GetBasicAttackProxyUnit(Simulation sim, Unit owner) =>
            GetActiveStand(sim);

        float IBasicAttackProxyAbility.BasicAttackProxyRange(Simulation sim, Unit owner) =>
            Math.Min(Math.Max(Simulation.WardAttackRange, EffectiveLeashRange(owner) - 20f), StandAutoAttackRange);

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
            ResetStandCoreForBasicAttack(stand);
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
            EmitStandCue(sim, owner, StandAttackHitCue, target != null ? target.Position : stand.Position);
        }

        protected void StepStandAlways(Simulation sim, Unit owner)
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

        internal override void StepAlways(Simulation sim, Unit owner) => StepStandAlways(sim, owner);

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
                        OnStandResummonExpired(sim, owner, FrontPositionOf(sim, owner));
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

            float leash = EffectiveLeashRange(owner);
            float distSq = Vector2.DistanceSquared(owner.Position, stand.Position);
            bool allowWhileHidden = AllowStandWhileOwnerHidden(owner, standStunned);
            if (owner.IsHiddenFromMap && !allowWhileHidden)
            {
                if (!standStunned)
                {
                    DismissStand(sim, owner, emitCue: true);
                    PendingRecallResummon = false;
                }
                else
                {
                    PendingRecallOnHide = true;
                    if (distSq > leash * leash && !stand.IsComboProtected && !stand.IsComboAnchored)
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

            bool comboControlling = IsStandComboControlling(owner);
            bool leashBypassed = comboControlling || (!standStunned && IsStandLeashBypassed(owner));
            bool leashBroken = !leashBypassed && distSq > leash * leash;
            if (leashBroken)
            {
                if (standStunned)
                {
                    PendingRecallResummon = true;
                    AnchorOverrideRemaining = 0f;
                    Returning = false;
                    ResetStandCoreOnStun(stand);
                    if (!stand.IsComboProtected && !stand.IsComboAnchored)
                    {
                        StunnedLeashElapsed += dt;
                        if (StunnedLeashElapsed >= MaxStunnedLeashHold - 1e-4f)
                        {
                            PendingRecallResummon = false;
                            var recallPos = stand.Position;
                            DismissStand(sim, owner, emitCue: false);
                            EmitStandCue(sim, owner, StandRecallAfterStunCue, recallPos);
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
                ResetStandCoreOnStun(stand);
                return;
            }

            if (PendingRecallOnHide && !allowWhileHidden)
            {
                PendingRecallOnHide = false;
                if (owner.IsHiddenFromMap)
                {
                    DismissStand(sim, owner, emitCue: true);
                    return;
                }
            }

            if (PendingRecallResummon)
            {
                PendingRecallResummon = false;
                var recallPos = stand.Position;
                DismissStand(sim, owner, emitCue: false);
                EmitStandCue(sim, owner, StandRecallAfterStunCue, recallPos);
                ResummonRemaining = ResummonDelay;
                return;
            }

            float standDt = Simulation.TickDt * stand.TimeScale;
            StepStandCoreAction(owner, stand, standDt);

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
                StepStandGlide(stand, goal, ResolveAnchorGlideSpeed(owner, stand), standDt);
                Simulation.Face(stand, AnchorFacing, instant: true);
                return;
            }

            var frontGoal = FrontPositionOf(sim, owner);
            if (Returning)
            {
                SetStandCoreReturning(stand, returning: true);
                if (StepStandGlide(stand, frontGoal, ReturnSpeed, standDt))
                {
                    Returning = false;
                    SetStandCoreReturning(stand, returning: false);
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

            if (ShouldKeepStandActive(owner))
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

        protected static bool StepStandGlide(Unit stand, Vector2 goal, float speed, float dt)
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

            var dest = FrontPositionOf(sim, owner);
            sim.DisplaceUnit(stand);
            stand.SnapPosition(dest, sim.Tick);
            stand.Knockback = null;
            stand.MoveTarget = null;
            Simulation.Face(stand, Simulation.SafeForward(owner), instant: true);
            Returning = false;
            PendingRecallResummon = false;
            StunnedLeashElapsed = 0f;
            AnchorOverrideRemaining = 0f;
            EmitStandCue(sim, owner, StandTeleportSyncCue, dest);
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            DismissStand(sim, caster, emitCue: false);
            PendingRecallResummon = false;
            PendingRecallOnHide = false;
            ResummonRemaining = 0f;
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => CancelActive(sim, caster);

        protected bool HasStandSnapshotState =>
            StandUnitId >= 0 || ActiveRemaining > 0f || Returning || PendingRecallResummon
            || ResummonRemaining > 0f || PendingRecallOnHide || AnchorOverrideRemaining > 0f
            || LeashGraceRemaining > 0f || StunnedLeashElapsed > 0f
            || SeenOwnerTeleportTick >= 0 || SeenOwnerBlinkTick >= 0;

        internal override bool HasSnapshotState => HasStandSnapshotState;

        protected void WriteStandState(BinaryWriter w, bool extraFlag = false)
        {
            w.Write(StandUnitId);
            w.Write(ActiveRemaining);
            byte flags = 0;
            if (Returning) flags |= 1 << 0;
            if (PendingRecallResummon) flags |= 1 << 1;
            if (PendingRecallOnHide) flags |= 1 << 2;
            if (LeashGraceRemaining > 0f) flags |= 1 << 3;
            if (StunnedLeashElapsed > 0f) flags |= 1 << 4;
            if (extraFlag) flags |= 1 << 5;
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

        protected bool ReadStandState(BinaryReader r, Simulation sim, string label)
        {
            int standId = r.ReadInt32();
            float activeRem = r.ReadSingle();
            byte flags = r.ReadByte();
            float resummonRem = r.ReadSingle();
            float anchorRem = r.ReadSingle();
            if (standId < -1 || standId >= sim.Units.Count || (flags & ~0x3F) != 0
                || !(activeRem >= 0f) || float.IsInfinity(activeRem)
                || !(resummonRem >= 0f) || float.IsInfinity(resummonRem)
                || !(anchorRem >= 0f) || float.IsInfinity(anchorRem))
                throw new InvalidDataException($"Bad {label} state.");

            Vector2 anchorPos = default;
            Vector2 anchorFace = Vector2.UnitX;
            if (anchorRem > 0f)
            {
                float ax = r.ReadSingle(), ay = r.ReadSingle(), fx = r.ReadSingle(), fy = r.ReadSingle();
                if (!float.IsFinite(ax) || !float.IsFinite(ay) || !float.IsFinite(fx) || !float.IsFinite(fy))
                    throw new InvalidDataException($"Bad {label} anchor.");
                anchorPos = new Vector2(ax, ay);
                anchorFace = Simulation.SafeForwardOr(new Vector2(fx, fy), Vector2.UnitX);
            }
            long seenTp = r.ReadInt64();
            long seenBlink = r.ReadInt64();
            if (seenTp < -1 || seenTp > sim.Tick || seenBlink < -1 || seenBlink > sim.Tick)
                throw new InvalidDataException($"Bad {label} teleport ticks.");
            float leashGrace = (flags & (1 << 3)) != 0 ? r.ReadSingle() : 0f;
            if (!(leashGrace >= 0f && leashGrace <= 15f))
                throw new InvalidDataException($"Bad {label} leash grace.");
            float stunnedLeash = (flags & (1 << 4)) != 0 ? r.ReadSingle() : 0f;
            if (!(stunnedLeash >= 0f && stunnedLeash <= 15f))
                throw new InvalidDataException($"Bad {label} stunned leash.");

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
            return (flags & (1 << 5)) != 0;
        }

        protected void ResetStandSnapshotState()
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

        internal override void WriteState(BinaryWriter w) => WriteStandState(w);
        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster) => ReadStandState(r, sim, GetType().Name);
        internal override void ResetSnapshotState() => ResetStandSnapshotState();
    }
}
