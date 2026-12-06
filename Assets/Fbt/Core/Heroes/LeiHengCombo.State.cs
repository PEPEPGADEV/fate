using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class LeiHengCombo
    {
        void ApplyComboDamage(Simulation sim, Unit caster, Unit target, float rawAmount, bool lethal)
        {
            if (!sim.IsAuthority || target == null || !target.IsAlive || !(rawAmount > 0f)) return;
            if (target.IsProtected || target.IsComboProtected) return;

            sim.activeDamageAbilityCode = caster.abilities.IndexOf(this);
            try
            {
                if (!lethal && !sim.Dummy.IsInfiniteHpTarget(sim, target))
                {
                    float effScale = (1f - target.MagicResistance) * caster.OutgoingDamageMultiplierFor(target)
                        * (1f - target.IncomingDamageReduction) * target.IncomingDamageMultiplier;
                    float maxFinal;
                    if (target.Kind == UnitKind.Master)
                    {
                        bool anyHitDowns = target.MasterState == MasterState.LenLastStand
                            && MasterCoreAbility.Of(target)?.KeepsHealth != true;
                        maxFinal = anyHitDowns ? 0f : Math.Max(0f, target.Health - 2f);
                    }
                    else
                    {
                        float totalPool = target.Health + target.Barrier;
                        if (totalPool <= 1.001f) return;
                        maxFinal = Math.Max(0f, totalPool - 1.01f);
                    }
                    rawAmount = effScale > 1e-5f ? Math.Min(rawAmount, maxFinal / effScale) : 0f;
                }
                if (rawAmount > 0f)
                {
                    sim.ApplyMagicalDamage(caster, target, rawAmount, isDirect: true);
                    if (!lethal && target.IsAlive && target.Health < 1f) target.Health = 1f;
                }
            }
            finally { sim.activeDamageAbilityCode = int.MinValue; }
        }

        static void ApplyPreyToVictim(Simulation sim, Unit caster, Unit target)
        {
            if (!sim.IsAuthority || target == null || !target.IsAlive) return;
            LeiHengF.ClearOwnPreyMarksExcept(sim, caster, target);
            float dur = DefaultPreyDuration;
            bool upgraded = LeiHengTalents.HasUnrelentingHunt(caster);
            float trap = upgraded && target.Kind == UnitKind.Master ? LeiHengTalents.PreyMasterTrapDuration : 0f;
            LeiHengPreyModifier existing = null;
            for (int i = 0; i < target.modifiers.Count; i++)
            {
                if (target.modifiers[i] is LeiHengPreyModifier p && p.Caster == caster)
                {
                    existing = p;
                    break;
                }
            }
            if (existing == null)
            {
                target.modifiers.Add(new LeiHengPreyModifier
                {
                    Parent = target, Caster = caster, DamageAmpPercent = 0f, TotalDuration = dur, Remaining = dur,
                    Undispellable = upgraded, MasterTrapRemaining = trap,
                });
            }
            else
            {
                existing.DamageAmpPercent = 0f;
                existing.TotalDuration = Math.Max(existing.TotalDuration, dur);
                existing.Remaining = Math.Max(existing.Remaining, dur);
                existing.Undispellable |= upgraded;
                existing.MasterTrapRemaining = Math.Max(existing.MasterTrapRemaining, trap);
            }
            if (LeiHengF.Of(caster) is LeiHengF f)
                f.MarkedPreyId = target.Id;
        }

        static void ApplyComboHold(Simulation sim, Unit caster, Unit target)
        {
            if (!sim.IsAuthority || target == null || !target.IsAlive) return;
            sim.ForceEndHeroCombos(target);
            if (target.Casting != null) sim.CancelCast(target, startCooldown: true);
            if (target.Dash != null) sim.EndDash(target, DashEnd.Stunned);
            target.Knockback = null;
            target.MoveTarget = null;
            for (int i = target.modifiers.Count - 1; i >= 0; i--)
                if (target.modifiers[i] is VanishStepModifier v && !v.Hidden) target.modifiers.RemoveAt(i);

            var existing = LeiHengComboHoldModifier.Of(target);
            if (existing != null) { existing.Caster = caster; existing.Remaining = 10f; }
            else
            {
                target.modifiers.Add(new LeiHengComboHoldModifier { Parent = target, Caster = caster, Remaining = 10f });
                for (int i = 0; i < target.abilities.Count; i++)
                    target.abilities[i].OnOwnerStunned(sim, target, subTick: true);
            }
        }

        static void KeepVictimHeld(Simulation sim, Unit target)
        {
            if (!sim.IsAuthority || target == null || !target.IsAlive) return;
            target.MoveTarget = null;
            target.Knockback = null;
            if (LeiHengComboHoldModifier.Of(target) is LeiHengComboHoldModifier hold)
                hold.Remaining = Math.Max(hold.Remaining, 2f);
        }

        static void ClearComboHold(Simulation sim, Unit caster, Unit target)
        {
            if (sim == null || !sim.IsAuthority || target == null) return;
            var mods = target.modifiers;
            for (int i = mods.Count - 1; i >= 0; i--)
                if (mods[i] is LeiHengComboHoldModifier h && (caster == null || h.Caster == null || h.Caster == caster))
                    mods.RemoveAt(i);
        }

        static void ClearAllComboHolds(Simulation sim, Unit caster)
        {
            if (sim == null || !sim.IsAuthority) return;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
                ClearComboHold(sim, caster, units[i]);
        }

        static void SyncComboMang(Simulation sim, Unit caster, bool active)
        {
            if (sim == null || !sim.IsAuthority || caster == null) return;
            var existing = MangModifier.Of(caster);
            if (active && caster.IsAlive)
            {
                if (existing == null) caster.modifiers.Add(new MangModifier { Parent = caster, Caster = caster, Remaining = 1f, Stacks = 1 });
                else existing.Stacks = Math.Max(1, existing.Stacks);
            }
            else if (existing != null) caster.modifiers.Remove(existing);
        }

        internal void EndCombo(Simulation sim, Unit caster)
        {
            int prevVictimId = VictimId;
            bool wasProtected = Protected;
            bool wasHoldingVictim = Protected && Stage < LeiHengComboStage.FinisherHold;
            byte settleZone = OriginZone;

            Stage = LeiHengComboStage.None;
            StageRemaining = StageDuration = 0f;
            VictimId = -1;
            PassIndex = 0;
            PassHitApplied = false;

            if (caster?.Dash is DashState d && d.AbilityIndex >= 0 && d.AbilityIndex < caster.Abilities.Count
                && caster.Abilities[d.AbilityIndex] == this)
                sim?.EndDash(caster, DashEnd.Interrupted);

            if (sim != null)
            {
                var units = sim.Units;
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (u.Id != prevVictimId && !HasComboHoldFrom(u, caster)) continue;
                    ClearComboHold(sim, caster, u);
                    if (wasHoldingVictim && u.IsAlive)
                    {
                        if (sim.Nav != null && sim.Nav.IsLoaded) u.Position = sim.Nav.NearestFree(u.Position, settleZone);
                        sim.SettleUnit(u);
                    }
                }
            }

            if (DeferredOverheatRounds > 0)
            {
                LeiHengD.Of(caster)?.AddOverheatStacks(sim, caster, DeferredOverheatRounds);
                DeferredOverheatRounds = 0;
            }

            SyncComboMang(sim, caster, active: false);
            if (caster != null)
            {
                if (caster.Casting == this) caster.Casting = null;
                if (wasProtected && sim != null && caster.IsAlive)
                {
                    if (sim.Nav != null && sim.Nav.IsLoaded) caster.Position = sim.Nav.NearestFree(caster.Position, settleZone);
                    sim.SettleUnit(caster);
                }
            }
        }

        internal override void ForceEndCombo(Simulation sim, Unit caster)
        {
            if (caster?.Casting == this) sim.CancelCast(caster, startCooldown: false);
            else EndCombo(sim, caster);
        }

        internal override void CancelActive(Simulation sim, Unit caster) => EndCombo(sim, caster);
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => EndCombo(sim, caster);

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            DeferredOverheatRounds = 0;
            ForceEndCombo(sim, caster);
            LastFinisherVictimId = -1;
            LastFinisherLethal = false;
            LastFinisherPos = default;
        }

        void EnterStage(LeiHengComboStage next, float duration)
        {
            Stage = next;
            StageDuration = Math.Max(0f, duration);
            StageRemaining = StageDuration;
        }

        static byte ResolveZone(Simulation sim, Vector2 pos)
        {
            if (sim?.Nav == null || !sim.Nav.IsLoaded) return MapNavGrid.ZoneArena;
            byte z = sim.Nav.ZoneId(pos.X, pos.Y);
            return z == MapNavGrid.ZoneOutside ? MapNavGrid.ZoneArena : z;
        }

        static Vector2 ClampOnRay(Simulation sim, Vector2 anchor, Vector2 dir, float maxDistance, byte zone)
        {
            var d = Simulation.SafeForwardOr(dir, Vector2.UnitX);
            var desired = anchor + d * maxDistance;
            if (sim?.Nav == null || !sim.Nav.IsLoaded || IsWalkableInZone(sim.Nav, desired, zone)) return desired;
            for (float dist = maxDistance - 24f; dist >= 64f; dist -= 24f)
            {
                var p = anchor + d * dist;
                if (IsWalkableInZone(sim.Nav, p, zone)) return p;
            }
            return !sim.Nav.TraceSegment(anchor, desired, out var safeEnd) ? safeEnd : anchor + d * Math.Min(maxDistance, 64f);
        }

        static bool IsWalkableInZone(MapNavGrid nav, Vector2 p, byte zone) =>
            nav.IsWalkablePoint(p.X, p.Y) && (zone == MapNavGrid.ZoneOutside || nav.ZoneId(p.X, p.Y) == zone);

        internal override bool HasSnapshotState =>
            Stage != LeiHengComboStage.None || StageRemaining != 0f || StageDuration != 0f
            || VictimId >= 0 || VictimAnchor != default || RushDirection != default
            || StageStartPos != default || StageEndPos != default
            || PassIndex != 0 || PassHitApplied || OriginZone != 0 || UsedThisRound
            || DeferredOverheatRounds != 0
            || LastFinisherVictimId >= 0 || LastFinisherLethal || LastFinisherPos != default;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage); w.Write(StageRemaining); w.Write(StageDuration);
            w.Write(VictimId);
            w.Write(VictimAnchor.X); w.Write(VictimAnchor.Y);
            w.Write(RushDirection.X); w.Write(RushDirection.Y);
            w.Write(StageStartPos.X); w.Write(StageStartPos.Y);
            w.Write(StageEndPos.X); w.Write(StageEndPos.Y);
            w.Write(PassIndex); w.Write(PassHitApplied); w.Write(OriginZone); w.Write(UsedThisRound);
            w.Write((byte)Math.Clamp(DeferredOverheatRounds, 0, 30));
            w.Write(LastFinisherVictimId); w.Write(LastFinisherLethal);
            w.Write(LastFinisherPos.X); w.Write(LastFinisherPos.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte stageByte = r.ReadByte();
            StageRemaining = r.ReadSingle(); StageDuration = r.ReadSingle();
            VictimId = r.ReadInt32();
            VictimAnchor = new Vector2(r.ReadSingle(), r.ReadSingle());
            RushDirection = new Vector2(r.ReadSingle(), r.ReadSingle());
            StageStartPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            StageEndPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            PassIndex = r.ReadInt32(); PassHitApplied = r.ReadBoolean();
            OriginZone = r.ReadByte(); UsedThisRound = r.ReadBoolean();
            byte deferredOverheat = r.ReadByte();
            LastFinisherVictimId = r.ReadInt32(); LastFinisherLethal = r.ReadBoolean();
            LastFinisherPos = new Vector2(r.ReadSingle(), r.ReadSingle());

            if (stageByte > (byte)LeiHengComboStage.FinisherHold
                || !(StageRemaining >= 0f && StageRemaining <= 30f) || !(StageDuration >= 0f && StageDuration <= 30f)
                || VictimId < -1 || (VictimId >= 0 && sim.GetUnit(VictimId) == null)
                || !Simulation.IsFinite(VictimAnchor) || !Simulation.IsFinite(RushDirection)
                || !Simulation.IsFinite(StageStartPos) || !Simulation.IsFinite(StageEndPos)
                || PassIndex < 0 || PassIndex > 16
                || OriginZone > MapNavGrid.ZoneUbw
                || deferredOverheat > 30
                || LastFinisherVictimId < -1 || (LastFinisherVictimId >= 0 && sim.GetUnit(LastFinisherVictimId) == null)
                || !Simulation.IsFinite(LastFinisherPos))
                throw new InvalidDataException("Bad LeiHengCombo snapshot state.");

            Stage = (LeiHengComboStage)stageByte;
            DeferredOverheatRounds = deferredOverheat;
            if (RushDirection.LengthSquared() > 1e-6f) RushDirection = Vector2.Normalize(RushDirection);
        }

        internal override void ResetSnapshotState()
        {
            Stage = LeiHengComboStage.None; StageRemaining = StageDuration = 0f;
            VictimId = -1; VictimAnchor = RushDirection = StageStartPos = StageEndPos = default;
            PassIndex = 0; PassHitApplied = false; OriginZone = 0; UsedThisRound = false;
            DeferredOverheatRounds = 0;
            LastFinisherVictimId = -1; LastFinisherLethal = false; LastFinisherPos = default;
        }

        internal override void ValidateSnapshotState(Unit caster)
        {
            if (Active && !caster.IsAlive) throw new InvalidDataException("Active LeiHengCombo on dead caster.");
        }
    }
}
