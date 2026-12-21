using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Normal dispellable stun hold applied while Sticky Fingers drags an enemy through a zipper portal (Bruno D → E).
    /// Respects all non-combo interrupt-safety rules: dispellable by basic debuff dispels, blocked by stun immunity /
    /// combos / Reaction Charm / equal-or-higher defenses, and settles cleanly on dispel or abort.
    /// </summary>
    public sealed class BrunoZipperGrabModifier : Modifier
    {
        public bool PullingDown { get; internal set; }
        public bool HiddenInZipper { get; internal set; }
        public float PullElapsed { get; internal set; }
        public float PullDuration { get; internal set; } = 0.36f;
        public Vector2 PortalSurface { get; internal set; }
        public Vector2 PortalNormal { get; internal set; } = Vector2.UnitX;
        public bool PortalIsWall { get; internal set; }

        public override bool Stuns => true;
        public override bool BlocksActions => true;
        public override bool DisablesTeleport => true;
        public override bool HidesFromMap => HiddenInZipper;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;
        internal override int DamageRecapAbilityIndex(Unit caster) =>
            caster != null && caster.FindAbility<BrunoD>() is Ability ab ? caster.abilities.IndexOf(ab) : -1;

        public static BrunoZipperGrabModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is BrunoZipperGrabModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }

        internal override void OnDispelled(Simulation sim, Unit target)
        {
            PullingDown = false;
            HiddenInZipper = false;
            BrunoD.SettleDispelledTarget(sim, target);
        }

        internal override void Write(BinaryWriter w)
        {
            byte flags = 0;
            if (PullingDown) flags |= 1 << 0;
            if (HiddenInZipper) flags |= 1 << 1;
            if (PortalIsWall) flags |= 1 << 2;
            w.Write(flags);
            w.Write(PullElapsed);
            w.Write(PullDuration);
            w.Write(PortalSurface.X); w.Write(PortalSurface.Y);
            w.Write(PortalNormal.X); w.Write(PortalNormal.Y);
        }

        internal override void Read(BinaryReader r)
        {
            byte flags = r.ReadByte();
            float elapsed = r.ReadSingle();
            float dur = r.ReadSingle();
            float sx = r.ReadSingle(), sy = r.ReadSingle();
            float nx = r.ReadSingle(), ny = r.ReadSingle();
            if ((flags & ~0x07) != 0
                || !(elapsed >= 0f) || float.IsInfinity(elapsed)
                || !(dur > 0f) || float.IsInfinity(dur)
                || !float.IsFinite(sx) || !float.IsFinite(sy)
                || !float.IsFinite(nx) || !float.IsFinite(ny))
                throw new InvalidDataException("Bad BrunoZipperGrabModifier.");
            PullingDown = (flags & (1 << 0)) != 0;
            HiddenInZipper = (flags & (1 << 1)) != 0;
            PortalIsWall = (flags & (1 << 2)) != 0;
            PullElapsed = elapsed;
            PullDuration = dur;
            PortalSurface = new Vector2(sx, sy);
            PortalNormal = Simulation.SafeForwardOr(new Vector2(nx, ny), Vector2.UnitX);
        }
    }

    /// <summary>Base class for Bruno's 3 zipper-exit sub-abilities (Q / W / E), visible on the HUD only while inside a zipper.</summary>
    public abstract class BrunoZipperExitAbility : Ability
    {
        public BrunoD Source { get; internal set; }
        public abstract BrunoZipperExitKind ExitKind { get; }
        protected virtual bool RequiresStand => false;

        bool IsStandReady(Simulation sim, Unit caster) =>
            !RequiresStand || BrunoStandController.Of(caster)?.CanUseStandSkill(sim, caster, Source ?? BrunoD.Of(caster)) != false;

        public override bool AimOnHudClick => false;
        public override bool CanBypassCooldown(Unit caster) => true;
        internal override bool IsHiddenSlot(Unit caster) => !BrunoD.IsHiddenInside(caster);
        internal override bool PreservesAirArcOnWallHit => true;
        public override bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            BrunoD.IsHiddenInside(caster) && (Source ?? BrunoD.Of(caster))?.PendingHiddenPlacement != true
            && IsStandReady(sim, caster);
        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            BrunoD.IsHiddenInside(caster) && (Source ?? BrunoD.Of(caster))?.PendingHiddenPlacement != true
            && IsStandReady(sim, caster);

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            var d = Source ?? BrunoD.Of(caster);
            if (d == null) { handled = false; return false; }
            bool intercepted = d.TryTriggerExitFromForm(sim, caster, ExitKind, target.Point, out handled);
            if (handled)
            {
                LastCastTick = sim.Tick;
                LastCastTargetId = -1;
            }
            return intercepted;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }
    }

    public sealed class BrunoZipperExitQ : BrunoZipperExitAbility
    {
        public override BrunoZipperExitKind ExitKind => BrunoZipperExitKind.Plain;
        public override int BaseCombatLevel => 0;
        public override DamageKind DamageKind => DamageKind.None;
    }

    public sealed class BrunoZipperExitW : BrunoZipperExitAbility
    {
        public override BrunoZipperExitKind ExitKind => BrunoZipperExitKind.Uppercut;
        protected override bool RequiresStand => true;
        public override bool AimOnHudClick => true;
        public override int BaseCombatLevel => Source != null ? Source.UppercutCombatLevel : 1;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, BaseCombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
    }

    public sealed class BrunoZipperExitE : BrunoZipperExitAbility
    {
        public override BrunoZipperExitKind ExitKind => BrunoZipperExitKind.Grab;
        protected override bool RequiresStand => true;
        public override bool AimOnHudClick => true;
        public override int BaseCombatLevel => Source != null ? Source.GrabCombatLevel : 1;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, BaseCombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
    }

    public sealed partial class BrunoD
    {
        public const float CenterSnapRadius = 55f;

        /// <summary>
        /// Computes the exact W uppercut / E grab impact center from a portal and the player's clicked/aimed point.
        /// Clicking near the center of the portal (&lt;= 55 u, or on a wall portal face) hits dead-center;
        /// clicking off-center aims Sticky Fingers directly toward the clicked point up to <paramref name="maxOffset"/>.
        /// </summary>
        public static Vector2 ComputeExitStrikeCenter(
            in BrunoZipperPortal portal,
            Vector2 aimPoint,
            bool hasAim,
            float maxOffset,
            out Vector2 strikeDir)
        {
            var anchor = portal.SurfacePosition;
            var defaultDir = Simulation.SafeForwardOr(portal.Normal, Vector2.UnitX);

            if (!hasAim || !Simulation.IsFinite(aimPoint))
            {
                strikeDir = defaultDir;
                return portal.IsWall ? anchor + defaultDir * 35f : anchor;
            }

            var delta = aimPoint - anchor;
            float dist = delta.Length();

            // Clicking right on the portal center (or on a vertical wall face where the top-down click ray lands slightly behind it) -> dead center!
            if (dist <= CenterSnapRadius
                || (portal.IsWall && dist <= 110f && Vector2.Dot(delta, defaultDir) <= 10f))
            {
                strikeDir = dist > 1e-3f ? delta / dist : defaultDir;
                if (portal.IsWall && Vector2.Dot(strikeDir, defaultDir) < 0.25f)
                    strikeDir = defaultDir;
                return portal.IsWall ? anchor + defaultDir * 35f : anchor;
            }

            var dir = delta / dist;
            float clampedDist = Math.Min(dist, Math.Max(0f, maxOffset));

            if (portal.IsWall)
            {
                float dot = Vector2.Dot(dir, defaultDir);
                if (dot < 0.20f)
                {
                    var tangent = dir - defaultDir * dot;
                    dir = tangent.LengthSquared() > 1e-4f
                        ? Vector2.Normalize(Vector2.Normalize(tangent) * 0.92f + defaultDir * 0.39f)
                        : defaultDir;
                }
                clampedDist = Math.Max(35f, clampedDist);
            }

            strikeDir = dir;
            return anchor + dir * clampedDist;
        }

        internal bool TryTriggerExitFromForm(Simulation sim, Unit caster, BrunoZipperExitKind kind, Vector2 aimPoint, out bool handled)
        {
            if (Phase != BrunoZipperPhase.Hidden)
            {
                handled = false;
                return false;
            }
            handled = true;
            if (PendingHiddenPlacement)
                return true;
            if (kind != BrunoZipperExitKind.Plain
                && BrunoStandController.Of(caster) is BrunoStandController standCtrl
                && !standCtrl.CanUseStandSkill(sim, caster, this))
            {
                handled = false;
                return true;
            }
            if (HideElapsed >= MinHideDuration)
            {
                bool hasPoint = Simulation.IsFinite(aimPoint);
                if (hasPoint)
                    UpdateAimSelection(aimPoint, caster);
                BeginExit(sim, caster, kind, hasPoint ? aimPoint : AimPoint, hasPoint || HasAimPoint);
            }
            return true;
        }

        BrunoZipperPortal ResolveSelectedExitPortal(out bool found, Unit owner = null)
        {
            if (CanTravelBetween(ActiveZipperId, SelectedExitZipperId, owner)
                && TryGetPortalById(SelectedExitZipperId, out var selected))
            {
                found = true;
                return selected;
            }
            if (TryGetPortalById(ActiveZipperId, out var entry))
            {
                found = true;
                return entry;
            }
            if (portalCount > 0)
            {
                found = true;
                return portals[portalCount - 1];
            }
            found = false;
            return new BrunoZipperPortal(EntryPortalId > 0 ? EntryPortalId : 1, EntryPosition, EntrySurfacePosition, EntryNormal, EntryIsWall);
        }

        BrunoZipperPortal ResolveEntryPortalFallback()
        {
            if (EntryPortalId > 0 && TryGetPortalById(EntryPortalId, out var liveEntry))
                return liveEntry;
            return new BrunoZipperPortal(EntryPortalId > 0 ? EntryPortalId : 1, EntryPosition, EntrySurfacePosition, EntryNormal, EntryIsWall);
        }

        Vector2 ResolveExitFacing(Unit owner, Vector2 dest, in BrunoZipperPortal exitPortal)
        {
            if (exitPortal.IsWall) return exitPortal.Normal;
            if (HasAimPoint && Simulation.TryDirection(dest, AimPoint, out var aimDir, out _)) return aimDir;
            return Simulation.SafeForwardOr(exitPortal.Normal, owner.Facing);
        }

        BrunoZipperPortal ResolveActiveExitPortal()
        {
            if (ActiveZipperId > 0 && TryGetPortalById(ActiveZipperId, out var live))
                return live;
            return new BrunoZipperPortal(ActiveZipperId > 0 ? ActiveZipperId : 1,
                ExitPortalPosition, ExitPortalSurface, ExitPortalNormal, ExitPortalIsWall);
        }

        void SaveActiveExitPortal(in BrunoZipperPortal portal)
        {
            ExitPortalPosition = portal.Position;
            ExitPortalSurface = portal.SurfacePosition;
            ExitPortalNormal = portal.Normal;
            ExitPortalIsWall = portal.IsWall;
        }

        void BeginExit(Simulation sim, Unit owner, BrunoZipperExitKind kind, Vector2 clickPoint, bool hasClick)
        {
            ClearPendingHiddenPlacement();

            var exitPortal = ResolveSelectedExitPortal(out bool found, owner);
            if (!found && portalCount == 0 && EntryPortalId <= 0)
            {
                ClearTransientPhase();
                return;
            }

            SaveActiveExitPortal(exitPortal);
            ActiveExitKind = kind;
            ActiveZipperId = exitPortal.Id;
            SelectedExitZipperId = exitPortal.Id;

            if (kind == BrunoZipperExitKind.Plain)
            {
                ExitStrikePoint = exitPortal.SurfacePosition;
                ExitStrikeDir = ResolveExitFacing(owner, exitPortal.Position, exitPortal);
                StartPlainEmerge(sim, owner, exitPortal, ExitDuration, CueExitStart);
                return;
            }

            if (kind == BrunoZipperExitKind.Uppercut)
            {
                var dest = sim.Nav != null && sim.Nav.IsLoaded
                    ? sim.FindClearSpace(owner, sim.SettleOnNav(exitPortal.Position))
                    : sim.FindClearSpace(owner, exitPortal.Position);
                owner.Position = dest;
                owner.LastTeleportTick = sim.Tick;
                owner.MoveTarget = null;

                var strikeCenter = ComputeExitStrikeCenter(exitPortal, clickPoint, hasClick, UppercutMaxAimOffset, out var strikeDir);
                ExitStrikePoint = strikeCenter;
                ExitStrikeDir = strikeDir;
                Simulation.Face(owner, strikeDir, instant: true);

                var standCtrl = BrunoStandController.Of(owner);
                if (standCtrl != null)
                {
                    var standSpot = Vector2.Lerp(exitPortal.SurfacePosition, strikeCenter, 0.58f);
                    if (exitPortal.IsWall && Vector2.DistanceSquared(standSpot, exitPortal.SurfacePosition) < 35f * 35f)
                        standSpot = exitPortal.SurfacePosition + exitPortal.Normal * 38f;
                    standCtrl.SummonOrCommandStand(sim, owner, standSpot, strikeDir,
                        BrunoStandAction.Uppercut,
                        actionDuration: UppercutExitDuration,
                        holdDuration: UppercutWindupDuration + 0.16f);
                    standCtrl.SeenOwnerTeleportTick = Math.Max(standCtrl.SeenOwnerTeleportTick, sim.Tick);
                }

                Phase = BrunoZipperPhase.UppercutWindup;
                PhaseRemaining = UppercutWindupDuration;
                PhaseTotalDuration = UppercutWindupDuration;
                EmitCue(sim, owner, CueUppercutStart, strikeCenter, exitPortal.Id);
                return;
            }

            // E — Aimed grab & pull back to entry portal.
            var grabDest = sim.Nav != null && sim.Nav.IsLoaded
                ? sim.SettleOnNav(exitPortal.Position)
                : exitPortal.Position;
            owner.Position = grabDest;
            owner.LastTeleportTick = sim.Tick;
            owner.MoveTarget = null;

            var grabCenter = ComputeExitStrikeCenter(exitPortal, clickPoint, hasClick, GrabMaxAimOffset, out var reachDir);
            ExitStrikePoint = grabCenter;
            ExitStrikeDir = reachDir;
            Simulation.Face(owner, reachDir, instant: true);

            Phase = BrunoZipperPhase.GrabWindup;
            PhaseRemaining = GrabWindupDuration;
            PhaseTotalDuration = GrabWindupDuration;
            GrabVictimId = -1;

            var sc = BrunoStandController.Of(owner);
            if (sc != null)
            {
                var standSpot = Vector2.Lerp(exitPortal.SurfacePosition, grabCenter, 0.52f);
                if (exitPortal.IsWall && Vector2.DistanceSquared(standSpot, exitPortal.SurfacePosition) < 38f * 38f)
                    standSpot = exitPortal.SurfacePosition + exitPortal.Normal * 42f;
                sc.SummonOrCommandStand(sim, owner, standSpot, reachDir,
                    BrunoStandAction.GrabReach,
                    actionDuration: GrabWindupDuration + 0.25f,
                    holdDuration: GrabWindupDuration + 0.12f);
                sc.SeenOwnerTeleportTick = Math.Max(sc.SeenOwnerTeleportTick, sim.Tick);
            }
            EmitCue(sim, owner, CueGrabReach, grabCenter, exitPortal.Id);
        }

        void StartPlainEmerge(Simulation sim, Unit owner, in BrunoZipperPortal exitPortal, float duration, int cue)
        {
            var dest = sim.Nav != null && sim.Nav.IsLoaded
                ? sim.FindClearSpace(owner, sim.SettleOnNav(exitPortal.Position))
                : sim.FindClearSpace(owner, exitPortal.Position);
            owner.Position = dest;
            owner.LastTeleportTick = sim.Tick;
            owner.MoveTarget = null;
            Simulation.Face(owner, ResolveExitFacing(owner, dest, exitPortal), instant: true);

            SaveActiveExitPortal(exitPortal);
            Phase = BrunoZipperPhase.Exiting;
            PhaseRemaining = duration;
            PhaseTotalDuration = duration;
            ActiveZipperId = exitPortal.Id;
            SelectedExitZipperId = exitPortal.Id;
            EmitCue(sim, owner, cue, exitPortal.SurfacePosition, exitPortal.Id);
        }

        void StepUppercutWindup(Simulation sim, Unit caster, float dt)
        {
            if (caster.Knockback != null || Simulation.IsEffectivelyStunned(caster))
            {
                ClearTransientPhase();
                return;
            }
            PhaseRemaining = Math.Max(0f, PhaseRemaining - dt);
            if (PhaseRemaining > 1e-4f) return;

            var exitPortal = ResolveActiveExitPortal();
            ResolveUppercutImpact(sim, caster, exitPortal);

            float emergeRem = Math.Max(0.24f, UppercutExitDuration - UppercutWindupDuration);
            Phase = BrunoZipperPhase.Exiting;
            PhaseRemaining = emergeRem;
            PhaseTotalDuration = emergeRem;
        }

        void ResolveUppercutImpact(Simulation sim, Unit caster, in BrunoZipperPortal portal)
        {
            var hitCenter = ExitStrikePoint;
            float hitRadius = UppercutRadius;
            int level = Simulation.BoostCombatLevel(caster, UppercutCombatLevel, out int clampDelta);
            float dmg = caster.Agility * EffectiveUppercutDamageMultiplier(caster);
            Ability strikeAbility = (Ability)ExitW ?? this;

            using (sim.Acting(caster, strikeAbility))
            {
                int prevStrikeLevel = strikeLevel;
                strikeLevel = level;
                try
                {
                    for (int i = 0; i < sim.Units.Count; i++)
                    {
                        var u = sim.Units[i];
                        if (!sim.CanHitEnemy(caster, u, isDirect: true)) continue;
                        if (!IsInsidePortalHitVolume(portal, hitCenter, hitRadius, u)) continue;

                        var attackDir = Simulation.SafeDirection(portal.SurfacePosition, u.Position, ExitStrikeDir, out _);
                        float estDmg = sim.EstimateHitDamage(caster, u, dmg, magical: true);
                        var def = sim.ResolveDefense(u, level, attackDir, hitCenter, canParry: true, out _,
                            blockedDamage: estDmg, attackerAbility: strikeAbility, attacker: caster, attackLevelClampDelta: clampDelta);
                        if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                        float dealt = sim.ApplyMagicalDamage(caster, u, dmg, isDirect: true);
                        if (sim.WasHitCountered(caster, u, dealt) || !u.IsAlive) continue;

                        BrunoZipperMarkModifier.ApplyMarks(sim, caster, u, 1);

                        bool castingCombo = u.Casting != null && u.Casting.IsCombo;
                        if (UppercutStunDuration > 0f && !u.IsComboProtected && !u.IsComboAnchored && !castingCombo
                            && !Simulation.IgnoresActiveStun(u) && !ReactionCharmModifier.IsStunGuarded(u))
                            sim.ApplyModifier<RootModifier>(u, caster, UppercutStunDuration, isDirect: true);

                        if (UppercutKnockupDuration > 0f && !sim.IsKnockbackBlocked(u, caster) && !u.IsComboProtected && !u.IsComboAnchored && !castingCombo)
                        {
                            float pushDist = portal.IsWall ? UppercutKnockupDistance : Math.Min(32f, UppercutKnockupDistance);
                            sim.ApplyKnockback(u, caster, attackDir, pushDist, UppercutKnockupDuration,
                                height: UppercutKnockupHeight, isDirect: true, source: strikeAbility);
                        }
                    }
                }
                finally { strikeLevel = prevStrikeLevel; }
            }

            EmitCue(sim, caster, CueUppercutHit, hitCenter, portal.Id);
        }

        void StepGrabWindup(Simulation sim, Unit caster, float dt)
        {
            var standCtrl = BrunoStandController.Of(caster);
            var exitPortal = ResolveActiveExitPortal();
            if (standCtrl != null && standCtrl.IsStandStunned(sim))
            {
                StartPlainEmerge(sim, caster, exitPortal, GrabWhiffDuration, CueGrabWhiff);
                return;
            }

            PhaseRemaining = Math.Max(0f, PhaseRemaining - dt);
            if (PhaseRemaining > 1e-4f) return;

            var candidate = FindBestGrabCandidate(sim, caster, exitPortal);
            if (candidate != null && TryLatchGrab(sim, caster, candidate, exitPortal))
                return;

            StartPlainEmerge(sim, caster, exitPortal, GrabWhiffDuration, CueGrabWhiff);
        }

        bool TryLatchGrab(Simulation sim, Unit caster, Unit target, in BrunoZipperPortal exitPortal)
        {
            var hitCenter = ExitStrikePoint;
            int level = Simulation.BoostCombatLevel(caster, GrabCombatLevel, out int clampDelta);
            var attackDir = Simulation.SafeDirection(exitPortal.SurfacePosition, target.Position, ExitStrikeDir, out _);

            if (!CanGrabTarget(sim, caster, target, level, clampDelta)) return false;

            float estGrabDmg = sim.EstimateHitDamage(caster, target, caster.Agility * EffectiveGrabDamageMultiplier(caster), magical: true);
            Ability strikeAbility = (Ability)ExitE ?? this;
            BrunoZipperGrabModifier hold;
            using (sim.Acting(caster, strikeAbility))
            {
                var def = sim.ResolveDefense(target, level, attackDir, hitCenter, canParry: true, out _,
                    blockedDamage: estGrabDmg, attackerAbility: strikeAbility, attacker: caster, attackLevelClampDelta: clampDelta);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) return false;

                float holdDur = GrabPullDuration
                    + (BrunoTalents.HasAreYouPrepared(caster) ? BrunoTalents.AreYouPreparedBeatdownDuration + 0.45f : GrabTransitDuration + 0.35f);
                int prevStrikeLevel = strikeLevel;
                strikeLevel = level;
                try { hold = sim.ApplyModifier<BrunoZipperGrabModifier>(target, caster, holdDur, isDirect: true); }
                finally { strikeLevel = prevStrikeLevel; }
            }
            if (hold == null && sim.IsAuthority) return false;
            if (hold != null)
            {
                hold.PullingDown = true;
                hold.HiddenInZipper = false;
                hold.PullElapsed = 0f;
                hold.PullDuration = GrabPullDuration;
                hold.PortalSurface = exitPortal.SurfacePosition;
                hold.PortalNormal = exitPortal.Normal;
                hold.PortalIsWall = exitPortal.IsWall;
            }

            target.MoveTarget = null;
            target.Knockback = null;
            GrabVictimId = target.Id;
            Phase = BrunoZipperPhase.GrabPulling;
            PhaseRemaining = GrabPullDuration;
            PhaseTotalDuration = GrabPullDuration;

            var sc = BrunoStandController.Of(caster);
            if (sc != null)
            {
                var standFace = Simulation.SafeDirection(exitPortal.SurfacePosition, target.Position, exitPortal.Normal, out _);
                var standSpot = exitPortal.IsWall
                    ? exitPortal.SurfacePosition + exitPortal.Normal * 42f
                    : exitPortal.SurfacePosition;
                sc.SummonOrCommandStand(sim, caster, standSpot, standFace,
                    BrunoStandAction.GrabPull,
                    actionDuration: GrabPullDuration + 0.08f,
                    holdDuration: GrabPullDuration + 0.08f);
            }

            EmitCue(sim, caster, CueGrabLatch, target.Position, exitPortal.Id);
            return true;
        }

        void StepGrabPulling(Simulation sim, Unit caster, float dt)
        {
            var victim = GrabVictimId >= 0 ? sim.GetUnit(GrabVictimId) : null;
            var hold = victim != null ? BrunoZipperGrabModifier.Of(victim, caster) : null;
            var standCtrl = BrunoStandController.Of(caster);
            bool broken = victim == null || !victim.IsAlive || victim.IsHiddenByItem
                || (sim.IsAuthority && hold == null)
                || (standCtrl != null && standCtrl.IsStandStunned(sim));
            if (broken)
            {
                AbortGrabAndEmerge(sim, caster);
                return;
            }

            var exitPortal = ResolveActiveExitPortal();
            var pullGoal = exitPortal.IsWall
                ? exitPortal.SurfacePosition + exitPortal.Normal * 24f
                : exitPortal.SurfacePosition;
            var toPortal = pullGoal - victim.Position;
            float frac = Math.Clamp(dt / Math.Max(0.05f, PhaseRemaining), 0f, 1f);
            victim.Position = toPortal.LengthSquared() > 1f ? victim.Position + toPortal * frac : pullGoal;
            victim.MoveTarget = null;
            victim.Knockback = null;
            if (hold != null)
                hold.PullElapsed = Math.Min(hold.PullDuration, hold.PullElapsed + dt);

            PhaseRemaining = Math.Max(0f, PhaseRemaining - dt);
            if (PhaseRemaining > 1e-4f) return;

            // Both victim and Sticky Fingers plunge inside the exit portal for transit (or off-screen beatdown with Are you prepared?).
            if (hold != null)
            {
                hold.PullingDown = false;
                hold.HiddenInZipper = true;
            }
            standCtrl?.NotifyOwnerHidInZipper(sim, caster);

            if (BrunoTalents.HasAreYouPrepared(caster))
            {
                var entryPortal = ResolveEntryPortalFallback();
                victim.Position = entryPortal.Position;
                victim.LastTeleportTick = sim.Tick;
                Phase = BrunoZipperPhase.GrabBeatdown;
                PhaseRemaining = BrunoTalents.AreYouPreparedBeatdownDuration;
                PhaseTotalDuration = BrunoTalents.AreYouPreparedBeatdownDuration;
                GrabBeatdownHitsDone = 0;
                EmitCue(sim, caster, CueGrabSubmerged, exitPortal.SurfacePosition, exitPortal.Id);
                EmitCue(sim, caster, CueGrabBeatdownStart, entryPortal.SurfacePosition, entryPortal.Id);
                return;
            }

            victim.Position = exitPortal.Position;
            victim.LastTeleportTick = sim.Tick;

            Phase = BrunoZipperPhase.GrabTransit;
            PhaseRemaining = GrabTransitDuration;
            PhaseTotalDuration = GrabTransitDuration;
            EmitCue(sim, caster, CueGrabSubmerged, exitPortal.SurfacePosition, exitPortal.Id);
        }

        void StepGrabBeatdown(Simulation sim, Unit caster, float dt)
        {
            var victim = GrabVictimId >= 0 ? sim.GetUnit(GrabVictimId) : null;
            var hold = victim != null ? BrunoZipperGrabModifier.Of(victim, caster) : null;
            if (victim == null || !victim.IsAlive || victim.IsHiddenByItem || (sim.IsAuthority && hold == null))
            {
                ReleaseGrabVictim(sim, caster, settleAtCurrent: true);
                var entryAbort = ResolveEntryPortalFallback();
                StartPlainEmerge(sim, caster, entryAbort, GrabEmergeDuration, CueExitStart);
                return;
            }

            var entryPortal = ResolveEntryPortalFallback();
            victim.Position = entryPortal.Position;
            victim.MoveTarget = null;
            victim.Knockback = null;

            float totalDur = Math.Max(0.2f, PhaseTotalDuration);
            PhaseRemaining = Math.Max(0f, PhaseRemaining - dt);
            float elapsed = totalDur - PhaseRemaining;

            int totalHits = BrunoTalents.AreYouPreparedBeatdownHits;
            float firstHit = 0.14f;
            float lastHit = Math.Max(firstHit + 0.1f, totalDur - 0.12f);
            while (GrabBeatdownHitsDone < totalHits)
            {
                float tHit = totalHits == 1
                    ? firstHit
                    : firstHit + (GrabBeatdownHitsDone / (float)(totalHits - 1)) * (lastHit - firstHit);
                if (elapsed < tHit) break;
                GrabBeatdownHitsDone++;

                if (sim.IsAuthority && victim.IsAlive && BrunoTalents.AreYouPreparedHitAgiMult > 0f)
                {
                    Ability strikeAbility = (Ability)ExitE ?? this;
                    int grabLvl = Simulation.BoostCombatLevel(caster, GrabCombatLevel);
                    using (sim.Acting(caster, strikeAbility))
                    {
                        int prevStrikeLevel = strikeLevel;
                        strikeLevel = grabLvl;
                        try { ApplyNonLethalBeatdownDamage(sim, caster, victim, hold, caster.Agility * BrunoTalents.AreYouPreparedHitAgiMult); }
                        finally { strikeLevel = prevStrikeLevel; }
                    }
                }

                EmitCue(sim, caster, CueGrabBeatdownHit, entryPortal.SurfacePosition, entryPortal.Id);
                if (!victim.IsAlive)
                {
                    ReleaseGrabVictim(sim, caster, settleAtCurrent: false);
                    StartPlainEmerge(sim, caster, entryPortal, Math.Min(GrabEmergeDuration, 0.30f), CueGrabEmerge);
                    return;
                }
            }

            if (PhaseRemaining <= 1e-4f)
                CompleteGrabEmerge(sim, caster, victim, fromBeatdown: true);
        }

        static void ApplyNonLethalBeatdownDamage(Simulation sim, Unit caster, Unit victim, BrunoZipperGrabModifier hold, float rawDmg)
        {
            if (rawDmg <= 0f || victim.Health <= 1.5f) return;
            bool wasHidden = hold != null && hold.HiddenInZipper;
            if (wasHidden) hold.HiddenInZipper = false;
            try
            {
                float est = sim.EstimateHitDamage(caster, victim, rawDmg, magical: true);
                float maxSafe = Math.Max(0f, victim.Health - 2f);
                if (est > maxSafe && est > 1e-4f)
                    rawDmg *= (maxSafe / est) * 0.95f;
                if (rawDmg > 1e-3f)
                    sim.ApplyMagicalDamage(caster, victim, rawDmg, isDirect: true);
            }
            finally
            {
                if (wasHidden && hold != null) hold.HiddenInZipper = true;
            }
        }

        void StepGrabTransit(Simulation sim, Unit caster, float dt)
        {
            var victim = GrabVictimId >= 0 ? sim.GetUnit(GrabVictimId) : null;
            var hold = victim != null ? BrunoZipperGrabModifier.Of(victim, caster) : null;
            if (victim == null || !victim.IsAlive || victim.IsHiddenByItem || (sim.IsAuthority && hold == null))
            {
                ReleaseGrabVictim(sim, caster, settleAtCurrent: true);
                var entryAbort = ResolveEntryPortalFallback();
                StartPlainEmerge(sim, caster, entryAbort, GrabEmergeDuration, CueExitStart);
                return;
            }

            PhaseRemaining = Math.Max(0f, PhaseRemaining - dt);
            if (PhaseRemaining > 1e-4f) return;

            CompleteGrabEmerge(sim, caster, victim, fromBeatdown: false);
        }

        void CompleteGrabEmerge(Simulation sim, Unit caster, Unit victim, bool fromBeatdown)
        {
            var entryPortal = ResolveEntryPortalFallback();
            ReleaseGrabVictim(sim, caster, settleAtCurrent: false);

            var entryOut = entryPortal.IsWall
                ? entryPortal.Normal
                : Simulation.SafeForwardOr(entryPortal.Normal, caster.Facing);
            var victimRaw = entryPortal.Position + entryOut * 74f;
            var victimDest = sim.Nav != null && sim.Nav.IsLoaded
                ? sim.FindClearSpace(victim, sim.SettleOnNav(victimRaw))
                : sim.FindClearSpace(victim, victimRaw);
            victim.Position = victimDest;
            victim.LastTeleportTick = sim.Tick;
            victim.MoveTarget = null;
            victim.Knockback = null;

            float dmg = caster.Agility * (fromBeatdown
                ? EffectiveAreYouPreparedFinisherMultiplier(caster)
                : EffectiveGrabDamageMultiplier(caster));
            Ability strikeAbility = (Ability)ExitE ?? this;
            int grabLvl = Simulation.BoostCombatLevel(caster, GrabCombatLevel);
            using (sim.Acting(caster, strikeAbility))
            {
                int prevStrikeLevel = strikeLevel;
                strikeLevel = grabLvl;
                try
                {
                    float dealt = sim.ApplyMagicalDamage(caster, victim, dmg, isDirect: true);
                    if (!sim.WasHitCountered(caster, victim, dealt) && victim.IsAlive)
                    {
                        BrunoZipperMarkModifier.ApplyMarks(sim, caster, victim, 1);

                        if (fromBeatdown)
                        {
                            if (!sim.IsKnockbackBlocked(victim, caster) && !victim.IsComboProtected && !victim.IsComboAnchored)
                            {
                                sim.ApplyKnockback(victim, caster, entryOut,
                                    BrunoTalents.AreYouPreparedSpitKnockupDistance,
                                    BrunoTalents.AreYouPreparedSpitKnockupDuration,
                                    height: BrunoTalents.AreYouPreparedSpitKnockupHeight,
                                    isDirect: true, source: strikeAbility);
                            }
                            if (BrunoTalents.AreYouPreparedSpitRootDuration > 0f
                                && !victim.IsComboProtected && !victim.IsComboAnchored
                                && !Simulation.IgnoresActiveStun(victim) && !ReactionCharmModifier.IsStunGuarded(victim))
                            {
                                sim.ApplyModifier<RootModifier>(victim, caster, BrunoTalents.AreYouPreparedSpitRootDuration, isDirect: true);
                            }
                        }
                        else
                        {
                            if (GrabPostStunDuration > 0f && !victim.IsComboProtected && !victim.IsComboAnchored
                                && !Simulation.IgnoresActiveStun(victim) && !ReactionCharmModifier.IsStunGuarded(victim))
                                sim.ApplyModifier<StunModifier>(victim, caster, GrabPostStunDuration, isDirect: true);
                            if (!sim.IsKnockbackBlocked(victim, caster) && !victim.IsComboProtected && !victim.IsComboAnchored)
                                sim.ApplyKnockback(victim, caster, entryOut, 78f, 0.28f, height: 85f, isDirect: true, source: strikeAbility);
                        }
                    }
                }
                finally { strikeLevel = prevStrikeLevel; }
            }

            GrabVictimId = -1;
            float emergeDur = fromBeatdown ? Math.Min(GrabEmergeDuration, 0.30f) : GrabEmergeDuration;
            StartPlainEmerge(sim, caster, entryPortal, emergeDur, CueGrabEmerge);

            var sc = BrunoStandController.Of(caster);
            if (sc != null)
            {
                var frontPos = BrunoStandController.FrontPositionOf(sim, caster);
                sc.SummonOrCommandStand(sim, caster, frontPos, entryOut,
                    BrunoStandAction.Summon, actionDuration: 0.42f, holdDuration: 0f);
            }
        }

        void AbortGrabAndEmerge(Simulation sim, Unit caster)
        {
            ReleaseGrabVictim(sim, caster, settleAtCurrent: true);
            var exitPortal = ResolveActiveExitPortal();
            StartPlainEmerge(sim, caster, exitPortal, GrabWhiffDuration, CueGrabWhiff);
        }

        void ReleaseGrabVictim(Simulation sim, Unit caster, bool settleAtCurrent)
        {
            if (sim == null || GrabVictimId < 0) return;
            var victim = sim.GetUnit(GrabVictimId);
            GrabVictimId = -1;
            if (victim == null) return;
            for (int i = victim.modifiers.Count - 1; i >= 0; i--)
            {
                if (victim.modifiers[i] is BrunoZipperGrabModifier m && (m.Caster == null || m.Caster == caster))
                {
                    m.PullingDown = false;
                    m.HiddenInZipper = false;
                    victim.modifiers.RemoveAt(i);
                }
            }
            if (settleAtCurrent && victim.IsAlive)
            {
                var settled = sim.Nav != null && sim.Nav.IsLoaded
                    ? sim.FindClearSpace(victim, sim.SettleOnNav(victim.Position))
                    : sim.FindClearSpace(victim, victim.Position);
                victim.Position = settled;
            }
        }

        Unit FindBestGrabCandidate(Simulation sim, Unit caster, in BrunoZipperPortal portal)
        {
            var hitCenter = ExitStrikePoint;
            float hitRadius = GrabRadius;
            int level = Simulation.BoostCombatLevel(caster, GrabCombatLevel, out int clampDelta);
            Unit best = null;
            bool bestIsHero = false;
            float bestDistSq = float.PositiveInfinity;

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.Kind != UnitKind.Hero && u.Kind != UnitKind.Master) continue;
                if (!sim.CanHitEnemy(caster, u, isDirect: true)) continue;
                if (!IsInsidePortalHitVolume(portal, hitCenter, hitRadius, u)) continue;
                if (!CanGrabTarget(sim, caster, u, level, clampDelta)) continue;

                bool isHero = u.Kind == UnitKind.Hero;
                float dSq = Vector2.DistanceSquared(u.Position, hitCenter);
                if (best == null || (isHero && !bestIsHero) || (isHero == bestIsHero && dSq < bestDistSq))
                {
                    best = u;
                    bestIsHero = isHero;
                    bestDistSq = dSq;
                }
            }
            return best;
        }

        static bool CanGrabTarget(Simulation sim, Unit caster, Unit target, int grabLevel, int clampDelta = 0) =>
            Simulation.CanGrabEnemy(sim, caster, target, grabLevel, clampDelta);

        static bool IsInsidePortalHitVolume(in BrunoZipperPortal portal, Vector2 hitCenter, float hitRadius, Unit target)
        {
            float effR = hitRadius + 16f;
            if (portal.IsWall)
            {
                // Keep wall attacks strictly on the front face of the wall.
                float side = Vector2.Dot(target.Position - portal.SurfacePosition, portal.Normal);
                if (side < -35f) return false;
            }
            return Vector2.DistanceSquared(target.Position, hitCenter) <= effR * effR;
        }
    }
}
