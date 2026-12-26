using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Dispellable debuff applied by Rohan's E («Rip Page»): disables up to 4 individual QWER ability slots
    /// with independent per-slot countdowns.
    /// </summary>
    public sealed class RohanRippedPageModifier : Modifier
    {
        public const int MaxSlots = 4;

        struct RippedSlot
        {
            public int AbilityIndex;
            public int HudSlot;
            public float Remaining;
            public float TotalDuration;
        }

        readonly List<RippedSlot> slots = new List<RippedSlot>(MaxSlots);

        public int Count => slots.Count;

        public static RohanRippedPageModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is RohanRippedPageModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }

        public bool TryGetSlot(int index, out int abilityIndex, out int hudSlot, out float remaining, out float totalDuration)
        {
            if (index >= 0 && index < slots.Count)
            {
                var s = slots[index];
                abilityIndex = s.AbilityIndex;
                hudSlot = s.HudSlot;
                remaining = s.Remaining;
                totalDuration = s.TotalDuration;
                return true;
            }
            abilityIndex = -1;
            hudSlot = -1;
            remaining = 0f;
            totalDuration = 0f;
            return false;
        }

        public bool AddOrRefreshSlot(int abilityIndex, int hudSlot, float duration)
        {
            if (abilityIndex < 0 || !(duration > 0f) || float.IsInfinity(duration))
                return false;

            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i].AbilityIndex == abilityIndex)
                {
                    var s = slots[i];
                    s.HudSlot = hudSlot >= 0 ? hudSlot : s.HudSlot;
                    s.Remaining = Math.Max(s.Remaining, duration);
                    s.TotalDuration = Math.Max(s.TotalDuration, duration);
                    slots[i] = s;
                    SyncRemaining();
                    return true;
                }
            }

            if (slots.Count >= MaxSlots)
                return false;

            slots.Add(new RippedSlot
            {
                AbilityIndex = abilityIndex,
                HudSlot = Math.Clamp(hudSlot, 0, 15),
                Remaining = duration,
                TotalDuration = duration,
            });
            SyncRemaining();
            return true;
        }

        public bool HasAbilityDisabled(int abilityIndex)
        {
            if (abilityIndex < 0) return false;
            for (int i = 0; i < slots.Count; i++)
                if (slots[i].AbilityIndex == abilityIndex && slots[i].Remaining > 1e-4f)
                    return true;
            return false;
        }

        void SyncRemaining()
        {
            float maxRem = 0f;
            for (int i = 0; i < slots.Count; i++)
                if (slots[i].Remaining > maxRem) maxRem = slots[i].Remaining;
            Remaining = maxRem;
        }

        int FindSlotIndex(Unit parent, int abilityIndex, Ability activeAbility)
        {
            for (int i = 0; i < slots.Count; i++)
                if (slots[i].AbilityIndex == abilityIndex && slots[i].Remaining > 1e-4f)
                    return i;

            if (parent != null && activeAbility?.CastFrom != null)
            {
                int baseIdx = parent.abilities.IndexOf(activeAbility.CastFrom);
                if (baseIdx >= 0)
                {
                    for (int i = 0; i < slots.Count; i++)
                        if (slots[i].AbilityIndex == baseIdx && slots[i].Remaining > 1e-4f)
                            return i;
                }
            }
            return -1;
        }

        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        public override float MoveSpeedPercent =>
            Caster != null && RohanTalents.HasRippedPageSlow(Caster)
                ? -RohanTalents.RippedPageSlowPerPage * slots.Count
                : 0f;

        public override bool DisablesAbilitySlot(Unit parent, int abilityIndex, Ability activeAbility) =>
            FindSlotIndex(parent, abilityIndex, activeAbility) >= 0;

        public override float DisabledSlotRemaining(Unit parent, int abilityIndex, Ability activeAbility)
        {
            int idx = FindSlotIndex(parent, abilityIndex, activeAbility);
            return idx >= 0 ? slots[idx].Remaining : 0f;
        }

        public override string CastBlockReason(Simulation sim, Unit parent, Ability ability, CastTarget target) =>
            "СТРАНИЦА ВЫРВАНА";

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            float maxRem = 0f;
            for (int i = slots.Count - 1; i >= 0; i--)
            {
                var s = slots[i];
                s.Remaining -= dt;
                if (s.Remaining <= 1e-4f)
                {
                    slots.RemoveAt(i);
                }
                else
                {
                    slots[i] = s;
                    if (s.Remaining > maxRem) maxRem = s.Remaining;
                }
            }
            Remaining = maxRem;
            return slots.Count == 0;
        }

        internal override void Write(BinaryWriter w)
        {
            int count = Math.Min(slots.Count, MaxSlots);
            w.Write((byte)count);
            for (int i = 0; i < count; i++)
            {
                var s = slots[i];
                w.Write((short)s.AbilityIndex);
                w.Write((byte)Math.Clamp(s.HudSlot, 0, 15));
                w.Write(s.Remaining);
                w.Write(s.TotalDuration);
            }
        }

        internal override void Read(BinaryReader r)
        {
            slots.Clear();
            byte count = r.ReadByte();
            if (count > MaxSlots)
                throw new InvalidDataException("Bad RohanRippedPageModifier slot count.");
            int maxAbilities = Parent != null ? Parent.Abilities.Count : short.MaxValue;
            for (int i = 0; i < count; i++)
            {
                short abIdx = r.ReadInt16();
                byte hudSlot = r.ReadByte();
                float rem = r.ReadSingle();
                float total = r.ReadSingle();
                if (abIdx < 0 || abIdx >= maxAbilities || hudSlot > 15
                    || !(rem >= 0f) || float.IsInfinity(rem) || rem > 120f
                    || !(total > 0f) || float.IsInfinity(total) || total > 120f)
                    throw new InvalidDataException("Bad RohanRippedPageModifier slot entry.");
                slots.Add(new RippedSlot
                {
                    AbilityIndex = abIdx,
                    HudSlot = hudSlot,
                    Remaining = rem,
                    TotalDuration = total,
                });
            }
        }
    }

    /// <summary>
    /// Dispellable debuff applied by Rohan's R («Safety Lock»): forbids the victim from targeting,
    /// attacking, or harming Kishibe Rohan (or Heaven's Door).
    /// </summary>
    public sealed class RohanSafetyLockModifier : Modifier
    {
        public int ProtectedUnitId { get; internal set; } = -1;
        public float TotalDuration { get; internal set; }

        public static RohanSafetyLockModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is RohanSafetyLockModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }

        public static RohanSafetyLockModifier Of(Unit unit, Unit caster, int protectedUnitId)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is RohanSafetyLockModifier m
                    && (caster == null || m.Caster == caster)
                    && m.ProtectedUnitId == protectedUnitId)
                    return m;
            return null;
        }

        internal static RohanSafetyLockModifier Apply(
            Simulation sim, Unit target, Unit caster, int protectedUnitId, float duration, bool isDirect = true)
        {
            if (sim == null || !sim.IsAuthority || target == null || !target.IsAlive
                || caster == null || !(duration > 0f) || protectedUnitId < 0)
                return null;
            if (!sim.CanAffect(caster, target, isDirect))
                return null;
            var existing = Of(target, caster, protectedUnitId);
            if (existing != null)
            {
                existing.Remaining = Math.Max(existing.Remaining, duration);
                existing.TotalDuration = Math.Max(existing.TotalDuration, duration);
                return existing;
            }
            var mod = new RohanSafetyLockModifier
            {
                Parent = target,
                Caster = caster,
                Remaining = duration,
                ProtectedUnitId = protectedUnitId,
                TotalDuration = duration,
            };
            target.modifiers.Add(mod);
            return mod;
        }

        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        public override float OutgoingDamageFactor =>
            Caster != null && RohanTalents.HasBeneficialArt(Caster) && Of(Parent, Caster) == this
                ? 1f - RohanTalents.BeneficialArtSafetyLockDamageReductionPercent * 0.01f
                : 1f;

        bool IsProtectedTarget(Simulation sim, Unit target) =>
            target != null
            && ProtectedUnitId >= 0
            && (target.Id == ProtectedUnitId
                || (target.SharesOwnerHealth && sim?.HealthPoolUnit(target)?.Id == ProtectedUnitId));

        public override bool PreventsHarmingUnit(Simulation sim, Unit parent, Unit target) =>
            IsProtectedTarget(sim, target);

        public override bool BlocksAbilityCast(Simulation sim, Unit parent, Ability ability, CastTarget target)
        {
            if (sim == null || parent == null || ability == null || ProtectedUnitId < 0)
                return false;
            var protectedHero = sim.GetUnit(ProtectedUnitId);
            if (protectedHero != null && protectedHero.IsAlive
                && ability.WouldThreatenProtectedUnit(sim, parent, target, protectedHero))
                return true;
            var partner = protectedHero != null ? sim.GetSharedHealthPartner(protectedHero) : null;
            if (partner != null && partner.IsAlive
                && ability.WouldThreatenProtectedUnit(sim, parent, target, partner))
                return true;
            return false;
        }

        public override string CastBlockReason(Simulation sim, Unit parent, Ability ability, CastTarget target) =>
            "ПРЕДОХРАНИТЕЛЬ";

        internal override void Write(BinaryWriter w)
        {
            w.Write(ProtectedUnitId);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            int protId = r.ReadInt32();
            float total = r.ReadSingle();
            if (protId < -1 || !(total >= 0f) || float.IsInfinity(total) || total > 120f)
                throw new InvalidDataException("Bad RohanSafetyLockModifier state.");
            ProtectedUnitId = protId;
            TotalDuration = total;
        }
    }

    /// <summary>
    /// Dispellable buff applied by Rohan's F («Inspiration»): grants flat movement speed and all-stats bonuses.
    /// </summary>
    public sealed class RohanInspirationModifier : Modifier
    {
        public float MoveSpeedBonusValue { get; internal set; } = 50f;
        public float AllStatsBonusValue { get; internal set; } = 15f;
        public float TotalDuration { get; internal set; } = 12f;

        public static RohanInspirationModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is RohanInspirationModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }

        public override float MoveSpeedBonus => MoveSpeedBonusValue;
        public override float StrengthBonus => AllStatsBonusValue;
        public override float AgilityBonus => AllStatsBonusValue;
        public override float IntelligenceBonus => AllStatsBonusValue;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs;

        internal override void Write(BinaryWriter w)
        {
            w.Write(MoveSpeedBonusValue);
            w.Write(AllStatsBonusValue);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            float ms = r.ReadSingle();
            float stats = r.ReadSingle();
            float total = r.ReadSingle();
            if (!(ms >= 0f && ms <= 2000f)
                || !(stats >= 0f && stats <= 1000f)
                || !(total >= 0f && total <= 120f))
                throw new InvalidDataException("Bad RohanInspirationModifier state.");
            MoveSpeedBonusValue = ms;
            AllStatsBonusValue = stats;
            TotalDuration = total;
        }
    }

    /// <summary>
    /// Dispellable debuff applied by Rohan's T («Behold my beautiful art!»): turns the victim's face into a book,
    /// applying Silence (blocks skills) and Mute (blocks items) for 2.0 s. Dispellable by Master seals and basic dispels.
    /// </summary>
    public sealed class RohanArtBookModifier : Modifier
    {
        public float TotalDuration { get; internal set; } = 2.0f;

        public static RohanArtBookModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is RohanArtBookModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }

        public override bool Silences => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        internal override void Write(BinaryWriter w) => w.Write(TotalDuration);

        internal override void Read(BinaryReader r)
        {
            float total = r.ReadSingle();
            if (!(total >= 0f && total <= 120f))
                throw new InvalidDataException("Bad RohanArtBookModifier state.");
            TotalDuration = total;
        }
    }

    /// <summary>
    /// Aura slow debuff applied to enemies inside Kishibe Rohan's T cone when Yellow talent
    /// «Бессмертное искусство» (<see cref="RohanTalents.ImmortalArt"/>) is learned: slows both movement
    /// and dashes by 50%, even when the enemy is facing away.
    /// </summary>
    public sealed class RohanArtSlowModifier : Modifier
    {
        public float SlowPercent { get; internal set; } = RohanTalents.ImmortalArtSlowPercent;

        public static RohanArtSlowModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is RohanArtSlowModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }

        public override float MoveSpeedPercent => -SlowPercent;
        public override float DashSpeedPercent => -SlowPercent;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;
        internal override bool RemovedOnCasterLoadoutChange => true;

        internal override void Write(BinaryWriter w) => w.Write(SlowPercent);

        internal override void Read(BinaryReader r)
        {
            float slow = r.ReadSingle();
            if (!(slow >= 0f && slow <= 95f))
                throw new InvalidDataException("Bad RohanArtSlowModifier state.");
            SlowPercent = slow;
        }
    }

    /// <summary>
    /// Dispellable 50% movement speed slow applied to all enemies hit by Rohan's W landing shockwave.
    /// </summary>
    public sealed class RohanThrowSlowModifier : Modifier
    {
        public float SlowPercent { get; internal set; } = 50f;
        public float TotalDuration { get; internal set; } = 1.5f;

        public static RohanThrowSlowModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is RohanThrowSlowModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }

        public override float MoveSpeedPercent => -SlowPercent;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        internal override void Write(BinaryWriter w)
        {
            w.Write(SlowPercent);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            float slow = r.ReadSingle();
            float total = r.ReadSingle();
            if (!(slow >= 0f && slow <= 100f) || !(total >= 0f && total <= 60f))
                throw new InvalidDataException("Bad RohanThrowSlowModifier state.");
            SlowPercent = slow;
            TotalDuration = total;
        }
    }

    /// <summary>
    /// Tracks a unit currently hoisted by the scruff and flung along a parabolic arc by Heaven's Door (Rohan W).
    /// Enemy grabs are dispellable and abort if the Stand is stunned or the enemy's stun is cleansed before release;
    /// once hurled into flight, the target completes the arc and triggers the landing AoE damage + slow.
    /// </summary>
    public sealed class RohanThrowCarryModifier : Modifier
    {
        public enum ThrowPhase : byte
        {
            GrabHold = 0,
            Flight = 1,
        }

        public ThrowPhase Phase { get; internal set; }
        public bool IsEnemyGrab { get; internal set; }
        public int SourceAbilityIndex { get; internal set; } = -1;
        public Vector2 StartPos { get; internal set; }
        public Vector2 EndPos { get; internal set; }
        public Vector2 ThrowDir { get; internal set; } = Vector2.UnitX;
        public float PhaseElapsed { get; internal set; }
        public float GrabDuration { get; internal set; } = 0.16f;
        public float FlightDuration { get; internal set; } = 0.34f;
        public float GrabLiftHeight { get; internal set; } = 46f;
        public float ArcPeakHeight { get; internal set; } = 135f;
        public long StartTeleportTick { get; internal set; } = -1;
        public long StartBlinkTick { get; internal set; } = -1;

        public static RohanThrowCarryModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is RohanThrowCarryModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }

        // ApplyModifier checks stun guards before the caller can initialize the carry.
        public override bool Stuns => Parent != null && Caster != null && Caster.IsHostile(Parent);
        public override bool BlocksActions => true;
        public override bool DisablesTeleport => IsEnemyGrab;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => Stuns && debuffs;
        internal override bool RemovedOnDisplace(Ability source) => source == null || source != RohanW.Of(Caster);
        internal override int DamageRecapAbilityIndex(Unit caster) =>
            SourceAbilityIndex >= 0 ? SourceAbilityIndex
            : caster != null && RohanW.Of(caster) is Ability w ? caster.abilities.IndexOf(w) : -1;

        public override float VerticalOffset
        {
            get
            {
                if (Phase == ThrowPhase.GrabHold)
                {
                    float u = GrabDuration > 1e-4f ? Math.Clamp(PhaseElapsed / GrabDuration, 0f, 1f) : 1f;
                    float eased = 1f - (1f - u) * (1f - u);
                    return GrabLiftHeight * eased;
                }
                else
                {
                    float u = FlightDuration > 1e-4f ? Math.Clamp(PhaseElapsed / FlightDuration, 0f, 1f) : 1f;
                    float h0 = GrabLiftHeight;
                    float peak = Math.Max(ArcPeakHeight, h0 + 20f);
                    return Math.Max(0f, h0 * (1f - u) + (peak - h0 * 0.5f) * 4f * u * (1f - u));
                }
            }
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (sim == null || unit == null || !unit.IsAlive || unit.IsHiddenFromMap)
                return true;

            if (unit.LastTeleportTick > StartTeleportTick || unit.LastBlinkTick > StartBlinkTick)
            {
                if (Phase == ThrowPhase.GrabHold)
                    RohanW.EmitCueFromModifier(sim, Caster, SourceAbilityIndex, unit.Id, unit.Position, RohanW.CueAbort);
                return true;
            }

            if (Phase == ThrowPhase.GrabHold)
            {
                if (IsEnemyGrab && ((sim.IsAuthority && !Simulation.IsEffectivelyStunned(unit)) || unit.IsProtected || unit.IsComboProtected))
                {
                    RohanW.EmitCueFromModifier(sim, Caster, SourceAbilityIndex, unit.Id, unit.Position, RohanW.CueAbort);
                    return true;
                }

                var standCtrl = RohanStandController.Of(Caster);
                var stand = standCtrl?.GetActiveStand(sim);
                if (Caster == null || !Caster.IsAlive
                    || (sim.IsAuthority && stand == null)
                    || (stand != null && Simulation.IsEffectivelyStunned(stand)))
                {
                    RohanW.EmitCueFromModifier(sim, Caster, SourceAbilityIndex, unit.Id, unit.Position, RohanW.CueAbort);
                    return true;
                }

                unit.Position = StartPos;
                unit.MoveTarget = null;
                unit.AttackWardId = -1;
                Simulation.Face(unit, ThrowDir, instant: true);

                if (standCtrl != null)
                {
                    var collarPos = StartPos - ThrowDir * 34f;
                    standCtrl.AnchorPosition = standCtrl.ClampToLeash(Caster, collarPos);
                    standCtrl.AnchorFacing = ThrowDir;
                    standCtrl.AnchorOverrideRemaining = Math.Max(standCtrl.AnchorOverrideRemaining, 0.10f);
                    standCtrl.ActiveRemaining = Math.Max(standCtrl.ActiveRemaining, 1.0f);
                }

                PhaseElapsed += dt;
                if (PhaseElapsed >= GrabDuration - Simulation.Epsilon)
                {
                    Phase = ThrowPhase.Flight;
                    PhaseElapsed = 0f;
                    if (standCtrl != null)
                    {
                        var releasePos = StartPos + ThrowDir * 16f;
                        standCtrl.SummonOrCommandStand(
                            sim, Caster, releasePos, ThrowDir,
                            RohanStandAction.ThrowRelease, actionDuration: 0.28f, holdDuration: 0.20f,
                            respectLeash: true);
                    }
                    RohanW.EmitCueFromModifier(sim, Caster, SourceAbilityIndex, unit.Id, StartPos, RohanW.CueLaunch);
                }
            }
            else
            {
                if (IsEnemyGrab)
                    unit.LastHostileForcedMoveTick = sim.Tick;
                PhaseElapsed += dt;
                float u = FlightDuration > 1e-4f ? Math.Clamp(PhaseElapsed / FlightDuration, 0f, 1f) : 1f;
                unit.Position = StartPos + (EndPos - StartPos) * u;
                unit.MoveTarget = null;
                unit.AttackWardId = -1;

                if (u >= 1f - Simulation.Epsilon)
                {
                    unit.Position = sim.SettleOnNav(EndPos);
                    RohanW.ResolveLandingImpact(sim, Caster, SourceAbilityIndex, unit, unit.Position, ThrowDir);
                    return true;
                }
            }

            float remEstimate = Phase == ThrowPhase.GrabHold
                ? Math.Max(0f, GrabDuration - PhaseElapsed) + FlightDuration
                : Math.Max(0f, FlightDuration - PhaseElapsed);
            Remaining = Math.Max(0.05f, remEstimate + 0.05f);
            return false;
        }

        internal override void OnDispelled(Simulation sim, Unit target)
        {
            SettleTarget(sim, target);
            if (Phase == ThrowPhase.GrabHold)
                RohanW.EmitCueFromModifier(sim, Caster, SourceAbilityIndex, target?.Id ?? -1, target?.Position ?? StartPos, RohanW.CueAbort);
        }

        internal override void OnDisplaced(Simulation sim, Unit target)
        {
            SettleTarget(sim, target);
            if (Phase == ThrowPhase.GrabHold)
                RohanW.EmitCueFromModifier(sim, Caster, SourceAbilityIndex, target?.Id ?? -1, target?.Position ?? StartPos, RohanW.CueAbort);
        }

        static void SettleTarget(Simulation sim, Unit target)
        {
            if (sim != null && target != null && target.IsAlive)
                target.Position = sim.SettleOnNav(target.Position);
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write((byte)Phase);
            w.Write(IsEnemyGrab);
            w.Write((sbyte)Math.Clamp(SourceAbilityIndex, -1, 127));
            w.Write(StartPos.X);
            w.Write(StartPos.Y);
            w.Write(EndPos.X);
            w.Write(EndPos.Y);
            w.Write(ThrowDir.X);
            w.Write(ThrowDir.Y);
            w.Write(PhaseElapsed);
            w.Write(GrabDuration);
            w.Write(FlightDuration);
            w.Write(GrabLiftHeight);
            w.Write(ArcPeakHeight);
            w.Write(StartTeleportTick);
            w.Write(StartBlinkTick);
        }

        internal override void Read(BinaryReader r)
        {
            byte phase = r.ReadByte();
            bool enemyGrab = r.ReadBoolean();
            sbyte abIdx = r.ReadSByte();
            float sx = r.ReadSingle(), sy = r.ReadSingle();
            float ex = r.ReadSingle(), ey = r.ReadSingle();
            float dx = r.ReadSingle(), dy = r.ReadSingle();
            float elapsed = r.ReadSingle();
            float grabDur = r.ReadSingle();
            float flightDur = r.ReadSingle();
            float liftH = r.ReadSingle();
            float peakH = r.ReadSingle();
            long tpTick = r.ReadInt64();
            long blinkTick = r.ReadInt64();

            if (phase > (byte)ThrowPhase.Flight
                || abIdx < -1
                || !float.IsFinite(sx) || !float.IsFinite(sy)
                || !float.IsFinite(ex) || !float.IsFinite(ey)
                || !float.IsFinite(dx) || !float.IsFinite(dy)
                || !(elapsed >= 0f && elapsed <= 30f)
                || !(grabDur >= 0f && grabDur <= 10f)
                || !(flightDur > 0f && flightDur <= 10f)
                || !(liftH >= 0f && liftH <= 1000f)
                || !(peakH >= 0f && peakH <= 1500f)
                || tpTick < -1 || blinkTick < -1)
                throw new InvalidDataException("Bad RohanThrowCarryModifier state.");

            Phase = (ThrowPhase)phase;
            IsEnemyGrab = enemyGrab;
            SourceAbilityIndex = abIdx;
            StartPos = new Vector2(sx, sy);
            EndPos = new Vector2(ex, ey);
            ThrowDir = Simulation.SafeForwardOr(new Vector2(dx, dy), Vector2.UnitX);
            PhaseElapsed = elapsed;
            GrabDuration = grabDur;
            FlightDuration = flightDur;
            GrabLiftHeight = liftH;
            ArcPeakHeight = peakH;
            StartTeleportTick = tpTick;
            StartBlinkTick = blinkTick;
        }
    }

    /// <summary>
    /// Persistent conditional command inscribed onto an enemy hero by Kishibe Rohan's D («Heaven's Door»).
    /// Each enemy hero tracks its own rule independently; remains until triggered, replaced by a new rule
    /// on the same enemy, target or caster death, or round reset.
    /// </summary>
    public sealed class RohanWrittenRuleModifier : Modifier
    {
        public RohanBookCondition Condition { get; internal set; }
        public RohanBookEffect Effect { get; internal set; }
        public RohanBookPower Power { get; internal set; }
        /// <summary>1-based book slot number (1..3 -> I..III) from which this rule was inscribed; 0 if unset.</summary>
        public byte RuleSlot { get; internal set; }
        public float ArmRemaining { get; internal set; }
        public float FacingSeconds { get; internal set; }
        /// <summary>For <see cref="RohanBookCondition.FleeFromRohan"/>: armed once target enters within <see cref="RohanBookData.FleeArmDistance"/>.</summary>
        public bool FleeArmed { get; internal set; }
        /// <summary>True once the target has appeared in Rohan's vision at least once this round (prevents round-start global rules from firing in fog).</summary>
        public bool SeenByCaster { get; internal set; }

        public static RohanWrittenRuleModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is RohanWrittenRuleModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }

        // InfiniteDuration skips StepModifier entirely. This rule has no countdown, but must
        // still tick until it fires or is removed by replacement, death or a round reset.
        public override bool SurvivesDeath => false;
        public override bool SurvivesRoundReset => false;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;
        internal override bool RemovedOnCasterLoadoutChange => true;

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (sim == null || !sim.IsAuthority) return false;
            if (Caster == null || !Caster.IsAlive || unit == null || !unit.IsAlive) return true;

            var book = RohanStandController.Of(Caster);
            if (book == null) return true;
            if (!SeenByCaster && book.RefreshEnemySeen(sim, Caster, unit))
                SeenByCaster = true;

            if (SeenByCaster && Condition == RohanBookCondition.FleeFromRohan && !FleeArmed
                && !Caster.IsHiddenFromMap && !unit.IsHiddenFromMap
                && Vector2.DistanceSquared(Caster.Position, unit.Position) <= RohanBookData.FleeArmDistance * RohanBookData.FleeArmDistance)
                FleeArmed = true;

            if (ArmRemaining > 0f)
            {
                ArmRemaining = ArmRemaining - dt <= 1e-4f ? 0f : ArmRemaining - dt;
                if (ArmRemaining > 0f) return false;
                // Check distances at the boundary, but never count grace time toward a sustained look.
                dt = 0f;
            }
            if (!SeenByCaster)
            {
                FacingSeconds = 0f;
                return false;
            }
            if (Condition is RohanBookCondition.UsePig or RohanBookCondition.UseCounter) return false;
            if (unit.IsHiddenFromMap || unit.IsComboProtected || unit.IsProtected)
            {
                FacingSeconds = 0f;
                return false;
            }

            var throwCarry = RohanThrowCarryModifier.Of(unit);
            bool hostileForcedMove = unit.LastHostileForcedMoveTick == sim.Tick
                || (throwCarry != null && throwCarry.IsEnemyGrab)
                || (unit.Knockback != null && sim.GetUnit(unit.Knockback.ClockOwnerId) is Unit kbSrc && sim.AreHostile(kbSrc, unit));
            if (Condition == RohanBookCondition.FleeFromRohan)
            {
                if (!LenSnowstorm.AreInSameArena(sim, Caster, unit))
                {
                    FleeArmed = false;
                    return false;
                }
                if (unit.LastTeleportTick == sim.Tick || Caster.LastTeleportTick == sim.Tick)
                {
                    if (FleeArmed && !Caster.IsHiddenFromMap
                        && Vector2.DistanceSquared(Caster.Position, unit.Position) > RohanBookData.FleeArmDistance * RohanBookData.FleeArmDistance)
                        FleeArmed = false;
                    return false;
                }
            }
            if (Condition == RohanBookCondition.FleeFromRohan && hostileForcedMove)
            {
                if (FleeArmed && !Caster.IsHiddenFromMap
                    && Vector2.DistanceSquared(Caster.Position, unit.Position) > RohanBookData.FleeArmDistance * RohanBookData.FleeArmDistance)
                    FleeArmed = false;
                return false;
            }
            bool paused = Simulation.IsEffectivelyStunned(unit) || unit.Knockback != null || throwCarry != null;
            if (paused)
                return false;

            bool violation = Condition switch
            {
                RohanBookCondition.FleeFromRohan => CheckFlee(Caster, unit),
                RohanBookCondition.ApproachAlly => NearAlly(sim, unit),
                RohanBookCondition.ShowBack => Sustained(IsRohanNearForShowBack(sim, unit) && ShowsBack(sim, unit), dt, RohanBookData.BackSeconds),
                RohanBookCondition.WatchRohan => Sustained(Facing(sim, unit, Caster, false)
                    || Facing(sim, unit, book.GetActiveStand(sim), false), dt, RohanBookData.WatchSeconds),
                _ => false
            };
            if (violation) book.TriggerWrittenRule(sim, Caster, unit, this);
            return violation;
        }

        bool CheckFlee(Unit caster, Unit unit)
        {
            if (caster == null || !caster.IsAlive || caster.IsHiddenFromMap) return false;
            float distSq = Vector2.DistanceSquared(caster.Position, unit.Position);
            if (!FleeArmed)
            {
                if (distSq <= RohanBookData.FleeArmDistance * RohanBookData.FleeArmDistance)
                    FleeArmed = true;
                return false;
            }
            return distSq > RohanBookData.FleeDistance * RohanBookData.FleeDistance;
        }

        bool Sustained(bool facing, float dt, float limit)
        {
            FacingSeconds = facing ? FacingSeconds + dt : 0f;
            return FacingSeconds > limit + 1e-4f;
        }

        static bool NearAlly(Simulation sim, Unit unit)
        {
            var units = sim.Units;
            float approachDistSq = RohanBookData.ApproachDistance * RohanBookData.ApproachDistance;
            for (int i = 0; i < units.Count; i++)
            {
                var other = units[i];
                if (other != unit && other.Kind == UnitKind.Hero && sim.AreAllies(other, unit)
                    && other.IsAlive && !other.IsHiddenFromMap
                    && Vector2.DistanceSquared(unit.Position, other.Position) < approachDistSq)
                    return true;
            }
            return false;
        }

        bool IsRohanNearForShowBack(Simulation sim, Unit unit) =>
            Caster != null && Caster.IsAlive && !Caster.IsHiddenFromMap
            && LenSnowstorm.AreInSameArena(sim, Caster, unit)
            && Vector2.DistanceSquared(Caster.Position, unit.Position)
                <= RohanBookData.ShowBackRohanMaxDistance * RohanBookData.ShowBackRohanMaxDistance;

        static bool ShowsBack(Simulation sim, Unit unit)
        {
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var other = units[i];
                if (other.Kind == UnitKind.Hero && sim.AreHostile(other, unit) && Facing(sim, unit, other, true))
                    return true;
            }
            return false;
        }

        static bool Facing(Simulation sim, Unit unit, Unit other, bool back)
        {
            if (other == null || !other.IsAlive || other.IsHiddenFromMap) return false;
            var direction = Simulation.SafeDirection(unit.Position, other.Position, default, out double distance);
            if (distance < 1e-3 || distance > RohanBookData.FacingMaxDistance) return false;
            float dot = Vector2.Dot(Simulation.SafeForward(unit), direction);
            return (back ? -dot : dot) >= RohanBookData.FacingDot && sim.IsVisibleTo(other, unit);
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write((byte)Condition);
            w.Write((byte)Effect);
            w.Write((byte)Power);
            w.Write(RuleSlot);
            w.Write(ArmRemaining);
            w.Write(FacingSeconds);
            w.Write(FleeArmed);
            w.Write(SeenByCaster);
        }

        internal override void Read(BinaryReader r)
        {
            byte cond = r.ReadByte();
            byte eff = r.ReadByte();
            byte pow = r.ReadByte();
            byte ruleSlot = r.ReadByte();
            float arm = r.ReadSingle();
            float facing = r.ReadSingle();
            bool fleeArmed = r.ReadBoolean();
            bool seenByCaster = r.ReadBoolean();
            if (!RohanBookData.IsValidCondition(cond)
                || !RohanBookData.IsValidEffect(eff)
                || !RohanBookData.IsValidPower(pow)
                || ruleSlot > RohanBookData.HandSize
                || !(arm >= 0f && arm <= RohanBookData.ArmGraceSeconds)
                || !(facing >= 0f && facing <= RohanBookData.WatchSeconds + 1e-4f))
                throw new InvalidDataException("Bad RohanWrittenRuleModifier state.");
            Condition = (RohanBookCondition)cond;
            Effect = (RohanBookEffect)eff;
            Power = (RohanBookPower)pow;
            RuleSlot = ruleSlot;
            ArmRemaining = arm;
            FacingSeconds = facing;
            FleeArmed = fleeArmed;
            SeenByCaster = seenByCaster;
        }
    }

    /// <summary>Concrete types let independent commands refresh without overwriting each other.</summary>
    public abstract class RohanCommandDebuffModifier : Modifier, IPerceptionModifier
    {
        public abstract PerceptionEffect Effect { get; }
        public float TotalDuration { get; internal set; }
        public int Seed { get; internal set; }
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        internal override void Write(BinaryWriter w)
        {
            w.Write(TotalDuration);
            w.Write(Seed);
        }

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            Seed = r.ReadInt32();
            if (!(TotalDuration > 0f && TotalDuration <= 30f)
                || Seed == 0)
                throw new InvalidDataException("Bad book effect state.");
        }
    }

    internal sealed class RohanCursorModifier : RohanCommandDebuffModifier
    {
        public override PerceptionEffect Effect => PerceptionEffect.Cursors;
    }

    internal sealed class RohanHealthModifier : RohanCommandDebuffModifier
    {
        public override PerceptionEffect Effect => PerceptionEffect.Health;
    }

    internal sealed class RohanFriendlyFireModifier : RohanCommandDebuffModifier
    {
        public override PerceptionEffect Effect => PerceptionEffect.FriendlyFire;
    }

    internal sealed class RohanDoublesModifier : RohanCommandDebuffModifier
    {
        public override PerceptionEffect Effect => PerceptionEffect.Doubles;
    }

    internal sealed class RohanCooldownModifier : RohanCommandDebuffModifier
    {
        public override PerceptionEffect Effect => PerceptionEffect.Cooldowns;
    }

    internal sealed class RohanCirclesModifier : RohanCommandDebuffModifier
    {
        public override PerceptionEffect Effect => PerceptionEffect.Circles;
    }

    internal sealed class RohanSoundModifier : RohanCommandDebuffModifier
    {
        public override PerceptionEffect Effect => PerceptionEffect.Sounds;
    }

    internal sealed class RohanInventoryModifier : RohanCommandDebuffModifier, ITemporaryInventoryOrder
    {
        public override PerceptionEffect Effect => PerceptionEffect.Inventory;

        // Sattolo's cycle moves every slot. Undo the same swaps on the current contents
        // so used charges, new purchases and cooldowns cannot be rolled back.
        internal void Shuffle(Unit unit) => Permute(unit, false);
        public void Restore(Unit unit) => Permute(unit, true);

        void Permute(Unit unit, bool inverse)
        {
            Span<int> swaps = stackalloc int[ItemCatalog.MainSlotCount];
            uint state = unchecked((uint)Seed);
            for (int i = swaps.Length - 1; i > 0; i--)
            {
                state = unchecked(state * 1664525u + 1013904223u);
                swaps[i] = (int)(((ulong)state * (uint)i) >> 32);
            }
            for (int k = 1; k < swaps.Length; k++)
            {
                int i = inverse ? k : swaps.Length - k;
                int j = swaps[i];
                (unit.inventory[i], unit.inventory[j]) = (unit.inventory[j], unit.inventory[i]);
                if (unit.PendingItemSlot == i) unit.PendingItemSlot = j;
                else if (unit.PendingItemSlot == j) unit.PendingItemSlot = i;
            }
        }

        void End(Unit unit)
        {
            foreach (var m in unit.modifiers)
                if (m != this && m is RohanInventoryModifier) return;
            Restore(unit);
        }

        internal override void OnDispelled(Simulation sim, Unit target) => End(target);

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (!base.StepModifier(sim, unit, dt, ref syncTime)) return false;
            End(unit);
            return true;
        }
    }

    /// <summary>
    /// Round-long cumulative undispellable debuff applied by Kishibe Rohan's Red talent «Искусство во вред»
    /// (<see cref="RohanTalents.HarmfulArt"/>) each time a page is ripped from an enemy hero:
    /// 3: -200 vision; 4: +20% cooldowns &amp; -20% all outgoing damage; 5: healing disabled &amp; -20% magic resist;
    /// 6: -30% cast-point speed &amp; -1 to all combat/defense/item levels; 7: move speed locked at 100; 8: guaranteed execution.
    /// </summary>
    public sealed class RohanHarmfulArtModifier : Modifier
    {
        public int Stacks { get; internal set; }

        public static RohanHarmfulArtModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is RohanHarmfulArtModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }

        public override bool SurvivesDeath => true;
        public override bool SurvivesRoundReset => false;
        public override bool InfiniteDuration => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;
        internal override bool RemovedOnCasterLoadoutChange => true;

        public override float VisionRadiusBonus =>
            Stacks >= 3 ? -RohanTalents.HarmfulArtVisionReduction : 0f;

        public override float CooldownPercent =>
            Stacks >= 4 ? RohanTalents.HarmfulArtCooldownIncreasePercent : 0f;

        public override float OutgoingDamageFactor =>
            Stacks >= 4 ? 1f - RohanTalents.HarmfulArtDamageReductionPercent * 0.01f : 1f;

        public override bool DisablesHealing => Stacks >= 5;

        public override float MagicResistanceBonus =>
            Stacks >= 5 ? -RohanTalents.HarmfulArtMagicResistReduction : 0f;

        public override float CastSpeedPercent =>
            Stacks >= 6 ? -RohanTalents.HarmfulArtCastSlowPercent : 0f;

        public override int CombatLevelBonus =>
            Stacks >= 6 ? -RohanTalents.HarmfulArtLevelReduction : 0;

        public override bool CanLowerLevelToZero => Stacks >= 6;

        public override float MoveSpeedHardCap =>
            Stacks >= 7 ? RohanTalents.HarmfulArtLockedMoveSpeed : -1f;

        internal override void Write(BinaryWriter w) =>
            w.Write((byte)Math.Clamp(Stacks, 0, RohanTalents.HarmfulArtKillStacks));

        internal override void Read(BinaryReader r)
        {
            byte stacks = r.ReadByte();
            if (stacks > RohanTalents.HarmfulArtKillStacks)
                throw new InvalidDataException("Bad RohanHarmfulArtModifier stacks.");
            Stacks = stacks;
        }
    }
}
