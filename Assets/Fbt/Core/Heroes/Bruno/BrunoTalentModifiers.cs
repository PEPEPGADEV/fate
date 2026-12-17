using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum BrunoAllyPortalPhase : byte
    {
        None = 0,
        Approaching = 1,
        Entering = 2,
        Hidden = 3,
        Exiting = 4,
    }

    /// <summary>
    /// Yellow 3 — Unzip your ass: zipper slash marks stacked on enemies by Bruno &amp; Sticky Fingers' skill hits.
    /// Detonates all marks together when the marked target is ≥ 600 u away from Bruno AND no new marks have been
    /// applied for at least 0.5 s, dealing 0.50 × AGI magical damage per mark.
    /// </summary>
    public sealed class BrunoZipperMarkModifier : Modifier
    {
        public int Stacks { get; internal set; } = 1;
        public float TotalDuration { get; internal set; } = BrunoTalents.UnzipMarkDuration;
        public float DetonateGraceRemaining { get; internal set; } = BrunoTalents.UnzipMarkDetonateGrace;

        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;
        internal override bool RemovedOnCasterLoadoutChange => true;
        internal override int DamageRecapAbilityIndex(Unit caster) =>
            caster != null && BrunoD.Of(caster) is Ability d ? caster.abilities.IndexOf(d) : -1;

        public override bool TryGetOverheadBadge(out string prefix, out int count, out int max)
        {
            prefix = "МОЛН";
            count = Stacks;
            max = 0;
            return Stacks > 0;
        }

        public static BrunoZipperMarkModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is BrunoZipperMarkModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }

        public static int TotalStacks(Unit unit)
        {
            if (unit == null) return 0;
            int total = 0;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is BrunoZipperMarkModifier m) total += m.Stacks;
            return total;
        }

        public static void ApplyMarks(Simulation sim, Unit bruno, Unit target, int count)
        {
            if (sim == null || !sim.IsAuthority || count <= 0) return;
            if (bruno == null || !bruno.IsAlive || !BrunoTalents.HasUnzipYourAss(bruno)) return;
            if (target == null || !target.IsAlive) return;
            if (!sim.TryClaimSharedPairDebuff(target, bruno, Simulation.SharedDebuffTagMark, out var host)) return;
            if (host == null || !host.IsAlive || host.Team == bruno.Team) return;
            if (host.Kind != UnitKind.Hero && host.Kind != UnitKind.Master) return;

            var existing = Of(host, bruno);
            if (existing != null)
            {
                existing.Stacks = Math.Min(BrunoTalents.UnzipMarkMaxStacks, existing.Stacks + count);
                existing.Remaining = BrunoTalents.UnzipMarkDuration;
                existing.TotalDuration = BrunoTalents.UnzipMarkDuration;
                existing.DetonateGraceRemaining = BrunoTalents.UnzipMarkDetonateGrace;
            }
            else
            {
                var added = new BrunoZipperMarkModifier
                {
                    Parent = host,
                    Caster = bruno,
                    Stacks = Math.Min(BrunoTalents.UnzipMarkMaxStacks, count),
                    Remaining = BrunoTalents.UnzipMarkDuration,
                    TotalDuration = BrunoTalents.UnzipMarkDuration,
                    DetonateGraceRemaining = BrunoTalents.UnzipMarkDetonateGrace,
                };
                host.modifiers.Add(added);
            }
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            Remaining -= dt;
            if (DetonateGraceRemaining > 0f)
                DetonateGraceRemaining = Math.Max(0f, DetonateGraceRemaining - dt);
            if (Remaining <= 1e-4f || Stacks <= 0)
                return true;

            if (Caster == null || !Caster.IsAlive || Caster.Loadout != Loadouts.Bruno)
                return true;

            if (DetonateGraceRemaining <= 1e-4f
                && sim != null && sim.IsAuthority && unit != null && unit.IsAlive
                && !unit.IsHiddenFromMap && !unit.IsHiddenByItem && !unit.IsComboProtected && !unit.IsProtected
                && BrunoRushHoldModifier.Of(unit, Caster) == null
                && BrunoArrivederciHoldModifier.Of(unit, Caster) == null)
            {
                float detRange = BrunoTalents.UnzipMarkDetonateRange;
                if (Vector2.DistanceSquared(unit.Position, Caster.Position) >= detRange * detRange)
                {
                    int stacks = Stacks;
                    Stacks = 0;
                    float dmg = stacks * BrunoTalents.UnzipMarkDamagePerStackAgiMult * Caster.Agility;
                    if (dmg > 0f)
                        sim.ApplyMagicalDamage(Caster, unit, dmg, isDirect: false);
                    BrunoD.Of(Caster)?.EmitZipperMarksDetonateCue(sim, Caster, unit, stacks);
                    return true;
                }
            }
            return false;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write((byte)Math.Clamp(Stacks, 0, 255));
            w.Write(TotalDuration);
            w.Write(DetonateGraceRemaining);
        }

        internal override void Read(BinaryReader r)
        {
            byte stacks = r.ReadByte();
            float total = r.ReadSingle();
            float grace = r.ReadSingle();
            if (stacks > BrunoTalents.UnzipMarkMaxStacks
                || !(total > 0f && total <= 120f)
                || !(grace >= 0f && grace <= 10f))
                throw new InvalidDataException("Bad BrunoZipperMarkModifier.");
            Stacks = stacks;
            TotalDuration = total;
            DetonateGraceRemaining = grace;
        }
    }

    /// <summary>
    /// Yellow 4 — ZIPPER MINE: 1.5 s dispellable waist-deep zipper trap stun holding an enemy half-submerged in a snapped portal.
    /// </summary>
    public sealed class BrunoZipperMineModifier : Modifier
    {
        public int PortalId { get; internal set; } = -1;
        public Vector2 PortalPosition { get; internal set; }
        public float TotalDuration { get; internal set; } = BrunoTalents.ZipperMineStunDuration;

        public override bool Stuns => true;
        public override bool BlocksActions => true;
        public override bool DisablesTeleport => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        public static BrunoZipperMineModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is BrunoZipperMineModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }

        internal override void OnDispelled(Simulation sim, Unit target)
        {
            if (sim != null && target != null && target.IsAlive)
            {
                var settled = sim.Nav != null && sim.Nav.IsLoaded
                    ? sim.FindClearSpace(target, sim.SettleOnNav(target.Position))
                    : sim.FindClearSpace(target, target.Position);
                target.Position = settled;
            }
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(PortalId);
            w.Write(PortalPosition.X);
            w.Write(PortalPosition.Y);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            int pid = r.ReadInt32();
            float px = r.ReadSingle(), py = r.ReadSingle();
            float total = r.ReadSingle();
            if (pid < -1 || !float.IsFinite(px) || !float.IsFinite(py) || !(total > 0f && total <= 30f))
                throw new InvalidDataException("Bad BrunoZipperMineModifier.");
            PortalId = pid;
            PortalPosition = new Vector2(px, py);
            TotalDuration = total;
        }
    }

    /// <summary>
    /// Yellow 2 — Free taxi: personal 20 s cooldown preventing an ally from immediately re-entering Bruno's portals.
    /// </summary>
    public sealed class BrunoAllyPortalCooldownModifier : Modifier
    {
        public float TotalDuration { get; internal set; } = BrunoTalents.AllyPortalCooldown;

        public override bool SurvivesDeath => true;
        public override bool SurvivesRoundReset => false;

        public static BrunoAllyPortalCooldownModifier Of(Unit unit)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is BrunoAllyPortalCooldownModifier m) return m;
            return null;
        }

        internal override void Write(BinaryWriter w) => w.Write(TotalDuration);

        internal override void Read(BinaryReader r)
        {
            float total = r.ReadSingle();
            if (!(total > 0f && total <= 120f))
                throw new InvalidDataException("Bad BrunoAllyPortalCooldownModifier.");
            TotalDuration = total;
        }
    }

    /// <summary>
    /// Yellow 2 — Free taxi: active state on an allied hero riding Bruno's zipper portals (approach -> enter -> hidden -> plain exit).
    /// </summary>
    public sealed class BrunoAllyPortalModifier : Modifier
    {
        public BrunoAllyPortalPhase Phase { get; internal set; }
        public float PhaseRemaining { get; internal set; }
        public float PhaseTotalDuration { get; internal set; }
        public float HideElapsed { get; internal set; }
        public int ActivePortalId { get; internal set; } = -1;
        public int SelectedExitPortalId { get; internal set; } = -1;
        public Vector2 EntryPosition { get; internal set; }
        public Vector2 EntrySurfacePosition { get; internal set; }
        public Vector2 EntryNormal { get; internal set; } = Vector2.UnitX;
        public bool EntryIsWall { get; internal set; }
        public bool HasAimPoint { get; internal set; }
        public Vector2 AimPoint { get; internal set; }

        public override bool BlocksActions => Phase != BrunoAllyPortalPhase.None && Phase != BrunoAllyPortalPhase.Approaching;
        public override bool DisablesTeleport => Phase != BrunoAllyPortalPhase.None && Phase != BrunoAllyPortalPhase.Approaching;
        public override bool HidesFromMap => Phase == BrunoAllyPortalPhase.Hidden;
        internal override bool RemovedOnCasterLoadoutChange => true;

        public static BrunoAllyPortalModifier Of(Unit unit)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is BrunoAllyPortalModifier m) return m;
            return null;
        }

        public override bool CanSteerParentActive(Unit parent) => Phase == BrunoAllyPortalPhase.Hidden;
        public override bool InterceptsDirectSlotCast(Unit parent, int slotIndex) => Phase == BrunoAllyPortalPhase.Hidden && slotIndex == 0;

        internal override bool OnParentAim(Simulation sim, Unit parent, Vector2 point)
        {
            if (Phase != BrunoAllyPortalPhase.Hidden || !Simulation.IsFinite(point)) return false;
            AimPoint = point;
            HasAimPoint = true;
            var d = BrunoD.Of(Caster);
            if (d != null)
                SelectedExitPortalId = d.ResolveAllyExitPortalId(ActivePortalId, point, Caster);
            return true;
        }

        internal override bool OnParentOrder(Simulation sim, Unit parent, Order order)
        {
            if (Phase == BrunoAllyPortalPhase.Approaching)
            {
                if (order.Kind == OrderKind.AttackMove && order.TargetUnitId < 0
                    && BrunoD.Of(Caster) is BrunoD d && d.MatchesAllyPortalPoint(order.Point))
                    return false;
                if (order.Kind == OrderKind.Move || order.Kind == OrderKind.Stop
                    || order.Kind == OrderKind.Cast || order.Kind == OrderKind.AttackMove)
                {
                    parent.modifiers.Remove(this);
                }
            }
            return false;
        }

        static bool IsSlotQCast(Unit parent, Order order)
        {
            if (order.Kind != OrderKind.Cast || parent == null) return false;
            var slots = Loadouts.Slots(parent.Loadout);
            int qIdx = slots.Count > 0 ? slots[0] : 0;
            return order.AbilityIndex == qIdx;
        }

        internal override bool BlocksParentOrder(Unit parent, Order order)
        {
            if (order.Kind == OrderKind.Aim) return false;
            if (Phase == BrunoAllyPortalPhase.Entering)
                return order.Kind != OrderKind.Stop;
            if (Phase == BrunoAllyPortalPhase.Hidden)
            {
                if (order.Kind == OrderKind.Stop || order.Kind == OrderKind.Move
                    || order.Kind == OrderKind.Interact || order.Kind == OrderKind.AttackMove)
                    return false;
                if (IsSlotQCast(parent, order))
                    return false;
                return true;
            }
            if (Phase == BrunoAllyPortalPhase.Exiting)
                return true;
            return false;
        }

        internal override bool TryInterceptParentOrder(Simulation sim, Unit parent, Order order)
        {
            if (Phase == BrunoAllyPortalPhase.Entering)
            {
                if (order.Kind == OrderKind.Stop)
                {
                    parent.modifiers.Remove(this);
                    return true;
                }
                return false;
            }
            if (Phase == BrunoAllyPortalPhase.Hidden)
            {
                bool wantsExit = order.Kind == OrderKind.Stop
                    || order.Kind == OrderKind.Move
                    || order.Kind == OrderKind.Interact
                    || order.Kind == OrderKind.AttackMove
                    || IsSlotQCast(parent, order);
                if (!wantsExit) return false;
                if (HideElapsed >= BrunoTalents.AllyPortalMinHideDuration)
                {
                    if ((order.Kind == OrderKind.Move || order.Kind == OrderKind.Interact || order.Kind == OrderKind.AttackMove || order.Kind == OrderKind.Cast)
                        && Simulation.IsFinite(order.Point))
                    {
                        AimPoint = order.Point;
                        HasAimPoint = true;
                        var d = BrunoD.Of(Caster);
                        if (d != null)
                            SelectedExitPortalId = d.ResolveAllyExitPortalId(ActivePortalId, order.Point, Caster);
                    }
                    BeginExit(sim, parent);
                }
                return true;
            }
            return false;
        }

        internal override bool RemovedOnDisplace(Ability source) =>
            (Phase == BrunoAllyPortalPhase.Entering || Phase == BrunoAllyPortalPhase.Exiting)
            && source != BrunoD.Of(Caster);

        internal override void OnDisplaced(Simulation sim, Unit target)
        {
            if (Phase == BrunoAllyPortalPhase.Entering || Phase == BrunoAllyPortalPhase.Exiting)
            {
                if (Phase == BrunoAllyPortalPhase.Exiting)
                    ApplyTaxiCooldown(sim, target);
                target.modifiers.Remove(this);
            }
        }

        internal override bool StepModifier(Simulation sim, Unit ally, float dt, ref bool syncTime)
        {
            Remaining = 10f;
            if (sim == null || ally == null || !ally.IsAlive)
                return true;

            var bruno = Caster;
            var d = BrunoD.Of(bruno);
            if (bruno == null || !bruno.IsAlive || d == null)
            {
                if (Phase == BrunoAllyPortalPhase.Hidden)
                    EmergencyEject(sim, ally);
                return true;
            }

            switch (Phase)
            {
                case BrunoAllyPortalPhase.Approaching:
                    if (!d.TryGetPortalById(ActivePortalId, out var ap) || ap.IsMineSnapped
                        || ally.Knockback != null || Simulation.IsEffectivelyStunned(ally) || ally.IsAnchored || ally.IsComboProtected)
                        return true;
                    float distSq = Math.Min(
                        Vector2.DistanceSquared(ally.Position, ap.Position),
                        Vector2.DistanceSquared(ally.Position, ap.SurfacePosition));
                    if (distSq <= d.EnterRange * d.EnterRange && Simulation.CanAct(ally))
                        BeginEntering(sim, ally, d, ap);
                    else if (!ally.MoveTarget.HasValue && Simulation.CanAct(ally))
                        return true;
                    return false;

                case BrunoAllyPortalPhase.Entering:
                    if (!d.TryGetPortalById(ActivePortalId, out var ep) || ep.IsMineSnapped
                        || ally.Knockback != null || Simulation.IsEffectivelyStunned(ally))
                        return true;
                    var toCenter = ep.Position - ally.Position;
                    float remCenter = Math.Max(0.05f, PhaseRemaining - BrunoTalents.AllyPortalEnterDuration * 0.35f);
                    float frac = Math.Clamp(dt / remCenter, 0f, 1f);
                    if (toCenter.LengthSquared() > 1f) ally.Position += toCenter * frac;
                    else ally.Position = ep.Position;
                    PhaseRemaining = Math.Max(0f, PhaseRemaining - dt);
                    if (PhaseRemaining <= 1e-4f)
                        BeginHidden(sim, ally, d, ep);
                    return false;

                case BrunoAllyPortalPhase.Hidden:
                    HideElapsed += dt;
                    PhaseRemaining = Math.Max(0f, PhaseRemaining - dt);
                    if (PhaseRemaining <= 1e-4f || d.PortalCount == 0
                        || !d.TryGetPortalById(ActivePortalId, out var curPortal) || curPortal.IsMineSnapped)
                        BeginExit(sim, ally);
                    return false;

                case BrunoAllyPortalPhase.Exiting:
                    if (ally.Knockback != null || Simulation.IsEffectivelyStunned(ally))
                    {
                        ApplyTaxiCooldown(sim, ally);
                        return true;
                    }
                    PhaseRemaining = Math.Max(0f, PhaseRemaining - dt);
                    if (PhaseRemaining <= 1e-4f)
                    {
                        ApplyTaxiCooldown(sim, ally);
                        return true;
                    }
                    return false;

                default:
                    return true;
            }
        }

        internal void BeginEntering(Simulation sim, Unit ally, BrunoD d, in BrunoZipperPortal portal)
        {
            ally.MoveTarget = null;
            ally.AttackWardId = -1;
            ally.AttackSwingRemaining = 0f;
            ally.ClearPendingCast();
            ally.ClearPendingItem();
            ally.ClearBufferedOrders();

            var faceDir = portal.IsWall
                ? -portal.Normal
                : Simulation.SafeDirection(ally.Position, portal.SurfacePosition, ally.Facing, out _);
            Simulation.Face(ally, faceDir, instant: true);

            Phase = BrunoAllyPortalPhase.Entering;
            PhaseRemaining = BrunoTalents.AllyPortalEnterDuration;
            PhaseTotalDuration = BrunoTalents.AllyPortalEnterDuration;
            HideElapsed = 0f;
            ActivePortalId = portal.Id;
            SelectedExitPortalId = portal.Id;
            EntryPosition = portal.Position;
            EntrySurfacePosition = portal.SurfacePosition;
            EntryNormal = portal.Normal;
            EntryIsWall = portal.IsWall;
            HasAimPoint = false;
            d.EmitAllyPortalCue(sim, Caster, BrunoD.CueEnterStart, portal.SurfacePosition, portal.Id);
        }

        void BeginHidden(Simulation sim, Unit ally, BrunoD d, in BrunoZipperPortal portal)
        {
            ally.MoveTarget = null;
            ally.Knockback = null;
            ally.AttackWardId = -1;
            ally.AttackSwingRemaining = 0f;
            ally.ClearPendingCast();
            ally.ClearPendingItem();
            ally.ClearBufferedOrders();

            sim.DisplaceUnit(ally, d);
            ally.Position = portal.Position;
            ally.LastTeleportTick = sim.Tick;

            Phase = BrunoAllyPortalPhase.Hidden;
            PhaseRemaining = BrunoTalents.AllyPortalHideDuration;
            PhaseTotalDuration = BrunoTalents.AllyPortalHideDuration;
            HideElapsed = 0f;
            ActivePortalId = portal.Id;
            SelectedExitPortalId = portal.Id;
            EntryPosition = portal.Position;
            EntrySurfacePosition = portal.SurfacePosition;
            EntryNormal = portal.Normal;
            EntryIsWall = portal.IsWall;
            HasAimPoint = false;
            d.EmitAllyPortalCue(sim, Caster, BrunoD.CueHiddenStart, portal.SurfacePosition, portal.Id);
        }

        internal void BeginExit(Simulation sim, Unit ally)
        {
            var d = BrunoD.Of(Caster);
            BrunoZipperPortal exitPortal;
            if (d != null && d.CanTravelBetween(ActivePortalId, SelectedExitPortalId, Caster)
                && d.TryGetPortalById(SelectedExitPortalId, out var sel) && !sel.IsMineSnapped)
                exitPortal = sel;
            else if (d != null && d.TryGetPortalById(ActivePortalId, out var entry) && !entry.IsMineSnapped)
                exitPortal = entry;
            else
                exitPortal = new BrunoZipperPortal(ActivePortalId > 0 ? ActivePortalId : 1, EntryPosition, EntrySurfacePosition, EntryNormal, EntryIsWall);

            var dest = sim.Nav != null && sim.Nav.IsLoaded
                ? sim.FindClearSpace(ally, sim.SettleOnNav(exitPortal.Position))
                : sim.FindClearSpace(ally, exitPortal.Position);
            ally.Position = dest;
            ally.LastTeleportTick = sim.Tick;
            ally.MoveTarget = null;
            var face = exitPortal.IsWall
                ? exitPortal.Normal
                : (HasAimPoint && Simulation.TryDirection(dest, AimPoint, out var aimDir, out _) ? aimDir : Simulation.SafeForwardOr(exitPortal.Normal, ally.Facing));
            Simulation.Face(ally, face, instant: true);

            Phase = BrunoAllyPortalPhase.Exiting;
            PhaseRemaining = BrunoTalents.AllyPortalExitDuration;
            PhaseTotalDuration = BrunoTalents.AllyPortalExitDuration;
            ActivePortalId = exitPortal.Id;
            SelectedExitPortalId = exitPortal.Id;
            ApplyTaxiCooldown(sim, ally);
            d?.EmitAllyPortalCue(sim, Caster, BrunoD.CueExitStart, exitPortal.SurfacePosition, exitPortal.Id);
        }

        internal void EmergencyEject(Simulation sim, Unit ally, bool withHop = false, Vector2 hopDir = default)
        {
            if (sim == null || ally == null) return;
            var dest = sim.Nav != null && sim.Nav.IsLoaded
                ? sim.FindClearSpace(ally, sim.SettleOnNav(EntryPosition))
                : sim.FindClearSpace(ally, EntryPosition);
            ally.Position = dest;
            ally.LastTeleportTick = sim.Tick;
            ally.MoveTarget = null;
            ally.Knockback = null;
            if (withHop && ally.IsAlive && !ally.IsAnchored && !ally.IsComboProtected)
            {
                var dir = Simulation.SafeForwardOr(hopDir, Simulation.SafeForwardOr(EntryNormal, ally.Facing));
                sim.ApplyKnockback(ally, ally, dir, BrunoTalents.ZipperMineEjectDistance,
                    BrunoTalents.ZipperMineEjectDuration, height: BrunoTalents.ZipperMineEjectHeight, isDirect: false);
            }
            ApplyTaxiCooldown(sim, ally);
        }

        static void ApplyTaxiCooldown(Simulation sim, Unit ally)
        {
            if (sim == null || !sim.IsAuthority || ally == null) return;
            float cd = sim.Wtf ? 0f : BrunoTalents.AllyPortalCooldown;
            if (cd <= 0f) return;
            var existing = BrunoAllyPortalCooldownModifier.Of(ally);
            if (existing != null)
            {
                existing.Remaining = Math.Max(existing.Remaining, cd);
                existing.TotalDuration = Math.Max(existing.TotalDuration, cd);
            }
            else
            {
                ally.modifiers.Add(new BrunoAllyPortalCooldownModifier
                {
                    Parent = ally,
                    Caster = ally,
                    Remaining = cd,
                    TotalDuration = cd,
                });
            }
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write((byte)Phase);
            w.Write(PhaseRemaining);
            w.Write(PhaseTotalDuration);
            w.Write(HideElapsed);
            w.Write(ActivePortalId);
            w.Write(SelectedExitPortalId);
            byte flags = 0;
            if (EntryIsWall) flags |= 1 << 0;
            if (HasAimPoint) flags |= 1 << 1;
            w.Write(flags);
            w.Write(EntryPosition.X); w.Write(EntryPosition.Y);
            w.Write(EntrySurfacePosition.X); w.Write(EntrySurfacePosition.Y);
            w.Write(EntryNormal.X); w.Write(EntryNormal.Y);
            if (HasAimPoint) { w.Write(AimPoint.X); w.Write(AimPoint.Y); }
        }

        internal override void Read(BinaryReader r)
        {
            byte phase = r.ReadByte();
            float rem = r.ReadSingle();
            float total = r.ReadSingle();
            float hideEl = r.ReadSingle();
            int activeId = r.ReadInt32();
            int exitId = r.ReadInt32();
            byte flags = r.ReadByte();
            float epx = r.ReadSingle(), epy = r.ReadSingle();
            float esx = r.ReadSingle(), esy = r.ReadSingle();
            float enx = r.ReadSingle(), eny = r.ReadSingle();
            Vector2 aim = default;
            if ((flags & (1 << 1)) != 0)
            {
                float ax = r.ReadSingle(), ay = r.ReadSingle();
                if (!float.IsFinite(ax) || !float.IsFinite(ay))
                    throw new InvalidDataException("Bad BrunoAllyPortalModifier aim.");
                aim = new Vector2(ax, ay);
            }
            if (phase > (byte)BrunoAllyPortalPhase.Exiting || (flags & ~0x03) != 0
                || !(rem >= 0f && rem <= 30f) || !(total >= 0f && total <= 30f) || !(hideEl >= 0f && hideEl <= 30f)
                || !float.IsFinite(epx) || !float.IsFinite(epy)
                || !float.IsFinite(esx) || !float.IsFinite(esy)
                || !float.IsFinite(enx) || !float.IsFinite(eny))
                throw new InvalidDataException("Bad BrunoAllyPortalModifier.");

            Phase = (BrunoAllyPortalPhase)phase;
            PhaseRemaining = rem;
            PhaseTotalDuration = total;
            HideElapsed = hideEl;
            ActivePortalId = activeId;
            SelectedExitPortalId = exitId;
            EntryIsWall = (flags & (1 << 0)) != 0;
            HasAimPoint = (flags & (1 << 1)) != 0;
            EntryPosition = new Vector2(epx, epy);
            EntrySurfacePosition = new Vector2(esx, esy);
            EntryNormal = Simulation.SafeForwardOr(new Vector2(enx, eny), Vector2.UnitX);
            AimPoint = aim;
        }
    }
}
