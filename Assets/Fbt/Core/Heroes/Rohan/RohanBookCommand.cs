using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Heaven's Door D 3-slot command-book state machine owned by <see cref="RohanStandController"/>:
    ///   - deals 3 distinct conditions and effects, optionally also 3 distinct powers;
    ///   - lets Rohan compose Slot 1 and Slot 2 manually while Slot 3 auto-assembles from the remaining words;
    ///   - allows manual slot selection/cycling or automatic sequential casting across repeated D presses;
    ///   - tracks per-target 3 s individual cooldowns and supports simultaneous secret rules on different enemies;
    ///   - refills a fresh hand only after all 3 commands are spent.
    /// </summary>
    internal sealed class RohanBookCommand
    {
        const int MaxTrackedTargetCooldowns = 12;
        const int MaxTrackedSeenEnemies = 16;

        struct RuleSlotData
        {
            public CommandBookSlotStatus Status;
            public sbyte CondSlot;
            public sbyte EffSlot;
            public sbyte PowSlot;
            public bool IsAuto;

            public CommandBookRuleSlot ToView() =>
                new CommandBookRuleSlot(Status, CondSlot, EffSlot, PowSlot, IsAuto);

            public void Clear()
            {
                Status = CommandBookSlotStatus.Empty;
                CondSlot = EffSlot = PowSlot = -1;
                IsAuto = false;
            }
        }

        bool handDealt;
        bool isAllyHand;
        uint rngState = 0x51A7F3C9u;
        ushort condHeat;
        ushort effHeat;
        float roundCombatElapsed;

        byte cond0, cond1, cond2;
        byte eff0, eff1, eff2;
        byte pow0, pow1, pow2;
        byte usedCondMask;
        byte usedEffMask;
        byte usedPowMask;

        struct TargetCooldownEntry
        {
            public int UnitId;
            public float Remaining;
            public byte RemainingCasts;
        }

        readonly RuleSlotData[] slots = new RuleSlotData[RohanBookData.HandSize];
        sbyte activeSlot;

        readonly List<TargetCooldownEntry> targetCooldowns = new List<TargetCooldownEntry>(8);
        readonly List<int> seenEnemyIds = new List<int>(8);

        int lastInscribedTargetId = -1;

        int lastTrigTargetId = -1;
        byte lastTrigCond;
        byte lastTrigEff;
        byte lastTrigPow;
        float triggerBannerRemaining;
        int triggerSeq;

        public RohanBookCommand()
        {
            for (int i = 0; i < slots.Length; i++) slots[i].Clear();
        }

        public bool HasPrepared => ResolveActiveReadySlot() >= 0;

        public int ReadySlotCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < slots.Length; i++)
                    if (slots[i].Status == CommandBookSlotStatus.Ready) n++;
                return n;
            }
        }

        public int RemainingWords
        {
            get
            {
                int rem = 0;
                for (int i = 0; i < RohanBookData.HandSize; i++)
                    if ((usedCondMask & (1 << i)) == 0) rem++;
                return rem;
            }
        }

        public sbyte ActiveSlot => activeSlot;
        public float RoundCombatElapsed => roundCombatElapsed;

        public bool HasSnapshotState =>
            handDealt || isAllyHand
            || condHeat != 0 || effHeat != 0 || roundCombatElapsed > 0f
            || usedCondMask != 0 || usedEffMask != 0 || usedPowMask != 0
            || HasAnyNonEmptySlot()
            || targetCooldowns.Count > 0
            || seenEnemyIds.Count > 0
            || lastInscribedTargetId >= 0
            || triggerBannerRemaining > 0f
            || triggerSeq != 0;

        bool HasAnyNonEmptySlot()
        {
            for (int i = 0; i < slots.Length; i++)
                if (slots[i].Status != CommandBookSlotStatus.Empty) return true;
            return false;
        }

        int ResolveActiveReadySlot()
        {
            if (activeSlot >= 0 && activeSlot < slots.Length && slots[activeSlot].Status == CommandBookSlotStatus.Ready)
                return activeSlot;
            for (int i = 0; i < slots.Length; i++)
                if (slots[i].Status == CommandBookSlotStatus.Ready)
                    return i;
            return -1;
        }

        static bool IsWordUnspent(sbyte wordSlot, byte usedMask) =>
            wordSlot >= 0 && wordSlot < RohanBookData.HandSize && (usedMask & (1 << wordSlot)) == 0;

        byte GetCond(int slot) => slot == 0 ? cond0 : (slot == 1 ? cond1 : cond2);
        byte GetEff(int slot) => slot == 0 ? eff0 : (slot == 1 ? eff1 : eff2);
        byte GetPow(int slot) => slot == 0 ? pow0 : (slot == 1 ? pow1 : pow2);

        uint NextRand()
        {
            uint x = rngState != 0u ? rngState : 0x51A7F3C9u;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            rngState = x != 0u ? x : 0x9E3779B9u;
            return rngState;
        }

        public void EnsureHandDealt(Simulation sim, Unit owner)
        {
            if (handDealt) return;
            if (sim != null && !sim.IsAuthority) return;
            uint seed = unchecked(
                0x51A7F3C9u
                ^ (uint)((sim?.Tick ?? 0L) * 2654435761L)
                ^ (uint)((owner?.Id ?? 1) * 40503)
                ^ (uint)((sim?.Rounds?.RoundNumber ?? 0) * 12289)
                ^ (uint)((sim?.Rounds?.FreshMatchSeq ?? 0) * 7919));
            rngState = seed != 0u ? seed : 0x51A7F3C9u;
            DealFreshHand(sim, owner);
        }

        void DealFreshHand(Simulation sim, Unit owner)
        {
            handDealt = true;
            isAllyHand = RohanTalents.HasBeneficialArt(owner);
            if (isAllyHand)
            {
                byte excludeAllyCond = sim != null && sim.IsFreeForAll ? (byte)RohanAllyCondition.SideBySide : (byte)0;
                DealDistinct3Weighted(RohanBookData.AllyConditionCount, ref condHeat, out cond0, out cond1, out cond2, excludeAllyCond);
                DealDistinct3Weighted(RohanBookData.AllyEffectCount, ref effHeat, out eff0, out eff1, out eff2);
            }
            else
            {
                // Use the roster, so death and fog do not reroll the hand mid-round.
                int opponents = 0;
                if (sim != null && owner != null)
                {
                    var units = sim.Units;
                    for (int i = 0; i < units.Count; i++)
                    {
                        var u = units[i];
                        if (Simulation.IsRoundHero(u) && sim.AreHostile(owner, u) && ++opponents == 2) break;
                    }
                }
                bool multiOpponents = opponents > 1;
                bool opponentTeams = multiOpponents && (sim == null || !sim.IsFreeForAll);
                DealDistinct3Weighted(RohanBookData.ConditionCount, ref condHeat, out cond0, out cond1, out cond2,
                    opponentTeams ? (byte)0 : (byte)RohanBookCondition.ApproachAlly);
                DealDistinct3Weighted(RohanBookData.EffectCount, ref effHeat, out eff0, out eff1, out eff2,
                    opponentTeams ? (byte)0 : (byte)RohanBookEffect.FriendlyFire,
                    multiOpponents ? (byte)0 : (byte)RohanBookEffect.Circles);
            }
            if (RohanBookData.PowerChoiceEnabled)
                DealDistinct3Uniform(RohanBookData.PowerCount, out pow0, out pow1, out pow2);
            else
                pow0 = pow1 = pow2 = (byte)RohanBookPower.Ink;
            usedCondMask = 0;
            usedEffMask = 0;
            usedPowMask = 0;
            for (int i = 0; i < slots.Length; i++) slots[i].Clear();
            activeSlot = 0;
        }

        public void OnBeneficialModeChanged(Simulation sim, Unit owner)
        {
            bool wantAlly = RohanTalents.HasBeneficialArt(owner);
            if (handDealt && isAllyHand == wantAlly) return;
            condHeat = 0;
            effHeat = 0;
            if (sim != null)
            {
                for (int i = 0; i < sim.Units.Count; i++)
                    RemoveRuleModifiers(sim.Units[i], owner);
            }
            targetCooldowns.Clear();
            seenEnemyIds.Clear();
            lastInscribedTargetId = -1;
            lastTrigTargetId = -1;
            lastTrigCond = lastTrigEff = lastTrigPow = 0;
            triggerBannerRemaining = 0f;
            if (sim == null || sim.IsAuthority)
            {
                if (!handDealt) EnsureHandDealt(sim, owner);
                else DealFreshHand(sim, owner);
            }
        }

        internal void SetHandForTest(
            RohanBookCondition c0, RohanBookCondition c1, RohanBookCondition c2,
            RohanBookEffect e0, RohanBookEffect e1, RohanBookEffect e2,
            RohanBookPower p0, RohanBookPower p1, RohanBookPower p2)
        {
            handDealt = true;
            isAllyHand = false;
            condHeat = 0;
            effHeat = 0;
            cond0 = (byte)c0; cond1 = (byte)c1; cond2 = (byte)c2;
            eff0 = (byte)e0; eff1 = (byte)e1; eff2 = (byte)e2;
            pow0 = (byte)p0; pow1 = (byte)p1; pow2 = (byte)p2;
            usedCondMask = usedEffMask = usedPowMask = 0;
            for (int i = 0; i < slots.Length; i++) slots[i].Clear();
            activeSlot = 0;
        }

        internal void SetAllyHandForTest(
            RohanAllyCondition c0, RohanAllyCondition c1, RohanAllyCondition c2,
            RohanAllyEffect e0, RohanAllyEffect e1, RohanAllyEffect e2,
            RohanBookPower p0, RohanBookPower p1, RohanBookPower p2)
        {
            handDealt = true;
            isAllyHand = true;
            condHeat = 0;
            effHeat = 0;
            cond0 = (byte)c0; cond1 = (byte)c1; cond2 = (byte)c2;
            eff0 = (byte)e0; eff1 = (byte)e1; eff2 = (byte)e2;
            pow0 = (byte)p0; pow1 = (byte)p1; pow2 = (byte)p2;
            usedCondMask = usedEffMask = usedPowMask = 0;
            for (int i = 0; i < slots.Length; i++) slots[i].Clear();
            activeSlot = 0;
        }

        /// <summary>
        /// Weighted pseudo-random sampling without replacement: words not dealt in the previous hand have weight 8,
        /// words dealt in the previous hand have weight 2 (4x less likely), and 2+ consecutive repeats have weight 1 (8x less likely).
        /// </summary>
        void DealDistinct3Weighted(int poolSize, ref ushort heatPacked, out byte a, out byte b, out byte c,
            byte exclude = 0, byte excludeSecond = 0)
        {
            Span<byte> pool = stackalloc byte[poolSize];
            Span<uint> weights = stackalloc uint[poolSize];
            int count = 0;
            for (int i = 1; i <= poolSize; i++)
            {
                if (i == exclude || i == excludeSecond) continue;
                int heat = (heatPacked >> ((i - 1) * 2)) & 0x3;
                pool[count] = (byte)i;
                weights[count] = heat == 0 ? 8u : (heat == 1 ? 2u : 1u);
                count++;
            }
            for (int i = 0; i < RohanBookData.HandSize; i++)
            {
                uint totalWeight = 0u;
                for (int j = i; j < count; j++) totalWeight += weights[j];
                uint roll = NextRand() % totalWeight;
                int pick = i;
                for (int j = i; j < count; j++)
                {
                    if (roll < weights[j]) { pick = j; break; }
                    roll -= weights[j];
                }
                (pool[i], pool[pick]) = (pool[pick], pool[i]);
                (weights[i], weights[pick]) = (weights[pick], weights[i]);
            }
            a = pool[0];
            b = pool[1];
            c = pool[2];

            ushort nextHeat = 0;
            for (int i = 1; i <= poolSize; i++)
            {
                if (i == a || i == b || i == c)
                {
                    int prev = (heatPacked >> ((i - 1) * 2)) & 0x3;
                    int next = prev < 3 ? prev + 1 : 3;
                    nextHeat |= (ushort)(next << ((i - 1) * 2));
                }
            }
            heatPacked = nextHeat;
        }

        void DealDistinct3Uniform(int poolSize, out byte a, out byte b, out byte c,
            byte exclude = 0, byte excludeSecond = 0)
        {
            Span<byte> pool = stackalloc byte[poolSize];
            int count = 0;
            for (int i = 1; i <= poolSize; i++)
                if (i != exclude && i != excludeSecond) pool[count++] = (byte)i;
            for (int i = 0; i < RohanBookData.HandSize; i++)
            {
                int remaining = count - i;
                int pick = i + (int)(NextRand() % (uint)remaining);
                byte tmp = pool[i];
                pool[i] = pool[pick];
                pool[pick] = tmp;
            }
            a = pool[0];
            b = pool[1];
            c = pool[2];
        }

        public float TargetCooldownRemaining(int targetUnitId)
        {
            if (targetUnitId < 0) return 0f;
            for (int i = 0; i < targetCooldowns.Count; i++)
            {
                var entry = targetCooldowns[i];
                if (entry.UnitId == targetUnitId)
                    return entry.RemainingCasts == 0 ? Math.Max(0f, entry.Remaining) : 0f;
            }
            return 0f;
        }

        public bool IsTargetOnCooldown(int targetUnitId) => TargetCooldownRemaining(targetUnitId) > 1e-4f;

        public void ClearTargetCooldowns() => targetCooldowns.Clear();

        static bool IsRoundCombatVisionActive(Simulation sim)
        {
            if (sim == null) return false;
            if (!sim.Rounds.Enabled) return true;
            if (!sim.Rounds.Active || sim.Rounds.InBuyPhase) return false;
            if (sim.Rounds.Duel.IsActive && !sim.Rounds.Duel.IsFighting) return false;
            return true;
        }

        static bool IsEnemyCurrentlyVisible(Simulation sim, Unit owner, Unit target)
        {
            if (sim == null || owner == null || !owner.IsAlive) return false;
            if (target == null || !target.IsAlive || target.IsHiddenFromMap || target.Kind != UnitKind.Hero) return false;
            if (!sim.AreHostile(owner, target)) return false;
            if (!IsRoundCombatVisionActive(sim)) return false;
            if (sim.IsBenchedInDuel(target) || !LenSnowstorm.AreInSameArena(sim, owner, target)) return false;
            return sim.IsVisibleTo(target, owner) && !sim.IsCamouflagedFrom(target, owner);
        }

        bool HasSeenEnemyThisRound(int targetUnitId)
        {
            if (targetUnitId < 0) return false;
            for (int i = 0; i < seenEnemyIds.Count; i++)
                if (seenEnemyIds[i] == targetUnitId) return true;
            return false;
        }

        void RecordSeenEnemy(int targetUnitId)
        {
            if (targetUnitId < 0 || HasSeenEnemyThisRound(targetUnitId)) return;
            if (seenEnemyIds.Count >= MaxTrackedSeenEnemies)
                seenEnemyIds.RemoveAt(0);
            seenEnemyIds.Add(targetUnitId);
        }

        public bool RefreshEnemySeen(Simulation sim, Unit owner, Unit target)
        {
            if (target == null) return false;
            if (HasSeenEnemyThisRound(target.Id)) return true;
            if (!IsEnemyCurrentlyVisible(sim, owner, target)) return false;
            RecordSeenEnemy(target.Id);
            return true;
        }

        void RecordTargetCast(int targetUnitId, int maxCasts, float duration)
        {
            if (targetUnitId < 0 || !(duration > 0f)) return;
            int clampedMax = Math.Clamp(maxCasts, 1, 4);
            for (int i = 0; i < targetCooldowns.Count; i++)
            {
                var entry = targetCooldowns[i];
                if (entry.UnitId == targetUnitId)
                {
                    byte nextCasts = entry.RemainingCasts > 0 ? (byte)(entry.RemainingCasts - 1) : (byte)0;
                    targetCooldowns[i] = new TargetCooldownEntry
                    {
                        UnitId = targetUnitId,
                        Remaining = duration,
                        RemainingCasts = nextCasts,
                    };
                    return;
                }
            }
            if (targetCooldowns.Count >= MaxTrackedTargetCooldowns)
                targetCooldowns.RemoveAt(0);
            targetCooldowns.Add(new TargetCooldownEntry
            {
                UnitId = targetUnitId,
                Remaining = duration,
                RemainingCasts = (byte)(clampedMax - 1),
            });
        }

        public void OnRoundReset(Simulation sim, Unit owner)
        {
            if (sim != null)
            {
                for (int i = 0; i < sim.Units.Count; i++)
                    RemoveRuleModifiers(sim.Units[i], owner);
            }
            targetCooldowns.Clear();
            seenEnemyIds.Clear();
            lastInscribedTargetId = -1;
            triggerBannerRemaining = 0f;
            roundCombatElapsed = 0f;
            if (sim == null || sim.IsAuthority)
            {
                if (!handDealt) EnsureHandDealt(sim, owner);
                else DealFreshHand(sim, owner);
            }
        }

        static void RemoveRuleModifiers(Unit target, Unit owner)
        {
            if (target == null) return;
            for (int i = target.modifiers.Count - 1; i >= 0; i--)
            {
                if ((target.modifiers[i] is RohanWrittenRuleModifier wm && (owner == null || wm.Caster == owner))
                    || (target.modifiers[i] is RohanAllyRuleModifier am && (owner == null || am.Caster == owner)))
                    target.modifiers.RemoveAt(i);
            }
        }

        static void TrimRuleModifiersToCapacity<TMod>(Unit target, Unit owner, int maxRules) where TMod : Modifier
        {
            if (target == null) return;
            if (maxRules <= 1)
            {
                RemoveRuleModifiers(target, owner);
                return;
            }
            int count = 0;
            for (int i = 0; i < target.modifiers.Count; i++)
                if (target.modifiers[i] is TMod m && (owner == null || m.Caster == owner))
                    count++;
            while (count >= maxRules)
            {
                int oldest = -1;
                for (int i = 0; i < target.modifiers.Count; i++)
                {
                    if (target.modifiers[i] is TMod m && (owner == null || m.Caster == owner))
                    {
                        oldest = i;
                        break;
                    }
                }
                if (oldest < 0) break;
                target.modifiers.RemoveAt(oldest);
                count--;
            }
        }

        /// <summary>
        /// Sets or clears manual rule slot <paramref name="slotIndex"/> (0 or 1; pass -1 to auto-pick the first
        /// non-spent manual slot). Once both Slot 0 and Slot 1 are non-empty, Slot 2 automatically assembles
        /// from the final leftover Condition, Effect, and Power.
        /// </summary>
        public bool TryPrepareSlot(Simulation sim, Unit owner, int slotIndex, int condSlot, int effSlot, int powSlot)
        {
            if (sim == null || !sim.IsAuthority || owner == null) return false;
            EnsureHandDealt(sim, owner);

            if (slotIndex < 0)
            {
                // Default slot resolution: first Empty manual slot (0 or 1), else first Ready manual slot.
                slotIndex = -1;
                for (int s = 0; s < 2; s++)
                    if (slots[s].Status == CommandBookSlotStatus.Empty) { slotIndex = s; break; }
                if (slotIndex < 0)
                {
                    for (int s = 0; s < 2; s++)
                        if (slots[s].Status == CommandBookSlotStatus.Ready) { slotIndex = s; break; }
                }
                if (slotIndex < 0) return false;
            }

            // Manual composition applies to slots 0 and 1; slot 2 is auto-assembled from the remaining words.
            if (slotIndex < 0 || slotIndex > 1) return false;
            if (slots[slotIndex].Status == CommandBookSlotStatus.Spent) return false;

            if (!RohanBookData.PowerChoiceEnabled) powSlot = condSlot;
            if (condSlot < 0 || effSlot < 0 || powSlot < 0)
            {
                slots[slotIndex].Clear();
                RecomputeAutoThirdSlot();
                EnsureValidActiveSlot();
                return true;
            }

            if (condSlot >= RohanBookData.HandSize || effSlot >= RohanBookData.HandSize || powSlot >= RohanBookData.HandSize)
                return false;
            if (!IsWordUnspent((sbyte)condSlot, usedCondMask)
                || !IsWordUnspent((sbyte)effSlot, usedEffMask)
                || !IsWordUnspent((sbyte)powSlot, usedPowMask))
                return false;

            // Reject words already assigned to the other manual Ready slot.
            int otherManual = 1 - slotIndex;
            if (slots[otherManual].Status == CommandBookSlotStatus.Ready)
            {
                if (slots[otherManual].CondSlot == condSlot
                    || slots[otherManual].EffSlot == effSlot
                    || slots[otherManual].PowSlot == powSlot)
                    return false;
            }

            slots[slotIndex] = new RuleSlotData
            {
                Status = CommandBookSlotStatus.Ready,
                CondSlot = (sbyte)condSlot,
                EffSlot = (sbyte)effSlot,
                PowSlot = (sbyte)powSlot,
                IsAuto = false,
            };

            RecomputeAutoThirdSlot();

            // Keep current activeSlot if it's already a Ready slot; otherwise focus the newly prepared slot.
            if (activeSlot < 0 || activeSlot >= slots.Length || slots[activeSlot].Status != CommandBookSlotStatus.Ready)
                activeSlot = (sbyte)slotIndex;

            return true;
        }

        void RecomputeAutoThirdSlot()
        {
            if (slots[2].Status == CommandBookSlotStatus.Spent) return;

            bool bothManualFilled = slots[0].Status != CommandBookSlotStatus.Empty
                && slots[1].Status != CommandBookSlotStatus.Empty;
            if (!bothManualFilled)
            {
                slots[2].Clear();
                return;
            }

            byte takenC = usedCondMask;
            byte takenE = usedEffMask;
            byte takenP = usedPowMask;
            for (int s = 0; s < 2; s++)
            {
                if (slots[s].Status == CommandBookSlotStatus.Ready)
                {
                    if (slots[s].CondSlot >= 0) takenC |= (byte)(1 << slots[s].CondSlot);
                    if (slots[s].EffSlot >= 0) takenE |= (byte)(1 << slots[s].EffSlot);
                    if (slots[s].PowSlot >= 0) takenP |= (byte)(1 << slots[s].PowSlot);
                }
            }

            sbyte remC = FindSingleRemaining(takenC);
            sbyte remE = FindSingleRemaining(takenE);
            sbyte remP = FindSingleRemaining(takenP);
            if (remC >= 0 && remE >= 0 && remP >= 0)
            {
                slots[2] = new RuleSlotData
                {
                    Status = CommandBookSlotStatus.Ready,
                    CondSlot = remC,
                    EffSlot = remE,
                    PowSlot = remP,
                    IsAuto = true,
                };
            }
            else
            {
                slots[2].Clear();
            }
        }

        static sbyte FindSingleRemaining(byte mask)
        {
            sbyte found = -1;
            for (sbyte i = 0; i < RohanBookData.HandSize; i++)
            {
                if ((mask & (1 << i)) == 0)
                {
                    if (found >= 0) return -1;
                    found = i;
                }
            }
            return found;
        }

        void EnsureValidActiveSlot()
        {
            if (activeSlot >= 0 && activeSlot < slots.Length && slots[activeSlot].Status == CommandBookSlotStatus.Ready)
                return;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i].Status == CommandBookSlotStatus.Ready)
                {
                    activeSlot = (sbyte)i;
                    return;
                }
            }
            activeSlot = 0;
        }

        /// <summary>
        /// Selects a specific Ready slot (0..2), or cycles to the next Ready slot in order when <paramref name="slotIndex"/> &lt; 0.
        /// </summary>
        public bool TrySelectSlot(Simulation sim, Unit owner, int slotIndex)
        {
            if (sim == null || !sim.IsAuthority || owner == null) return false;
            EnsureHandDealt(sim, owner);

            if (slotIndex < 0)
            {
                int start = activeSlot >= 0 && activeSlot < slots.Length ? activeSlot : -1;
                for (int step = 1; step <= slots.Length; step++)
                {
                    int idx = (start + step) % slots.Length;
                    if (slots[idx].Status == CommandBookSlotStatus.Ready)
                    {
                        activeSlot = (sbyte)idx;
                        return true;
                    }
                }
                return false;
            }

            if (slotIndex >= slots.Length || slots[slotIndex].Status != CommandBookSlotStatus.Ready)
                return false;
            activeSlot = (sbyte)slotIndex;
            return true;
        }

        public bool TryGetViewState(Simulation sim, Unit owner, RohanStandController ctrl, out CommandBookViewState state)
        {
            if (owner == null || ctrl == null)
            {
                state = default;
                return false;
            }
            if (sim != null && sim.IsAuthority) EnsureHandDealt(sim, owner);

            int abIdx = owner.abilities.IndexOf(ctrl);
            sbyte curActive = (sbyte)(ResolveActiveReadySlot() is int r && r >= 0 ? r : activeSlot);

            // Resolve representative active inscribed rule (prefer most recently inscribed target if still active)
            int actTgtId = -1;
            byte actC = 0, actE = 0, actP = 0;
            bool allyMode = isAllyHand || RohanTalents.HasBeneficialArt(owner);
            if (sim != null)
            {
                if (lastInscribedTargetId >= 0 && sim.GetUnit(lastInscribedTargetId) is Unit lastU && lastU.IsAlive)
                {
                    if (allyMode && RohanAllyRuleModifier.Of(lastU, owner) is RohanAllyRuleModifier lastAllyMod)
                    {
                        actTgtId = lastU.Id;
                        actC = (byte)lastAllyMod.Condition;
                        actE = (byte)lastAllyMod.Effect;
                        actP = (byte)lastAllyMod.Power;
                    }
                    else if (!allyMode && RohanWrittenRuleModifier.Of(lastU, owner) is RohanWrittenRuleModifier lastMod)
                    {
                        actTgtId = lastU.Id;
                        actC = (byte)lastMod.Condition;
                        actE = (byte)lastMod.Effect;
                        actP = (byte)lastMod.Power;
                    }
                }
                if (actTgtId < 0)
                {
                    for (int i = 0; i < sim.Units.Count; i++)
                    {
                        var u = sim.Units[i];
                        if (!u.IsAlive) continue;
                        if (allyMode && RohanAllyRuleModifier.Of(u, owner) is RohanAllyRuleModifier am)
                        {
                            actTgtId = u.Id;
                            actC = (byte)am.Condition;
                            actE = (byte)am.Effect;
                            actP = (byte)am.Power;
                            break;
                        }
                        if (!allyMode && RohanWrittenRuleModifier.Of(u, owner) is RohanWrittenRuleModifier m)
                        {
                            actTgtId = u.Id;
                            actC = (byte)m.Condition;
                            actE = (byte)m.Effect;
                            actP = (byte)m.Power;
                            break;
                        }
                    }
                }
            }

            state = new CommandBookViewState(
                owner.Id, owner.Team, abIdx,
                cond0, cond1, cond2,
                eff0, eff1, eff2,
                pow0, pow1, pow2,
                usedCondMask, usedEffMask, usedPowMask,
                slots[0].ToView(), slots[1].ToView(), slots[2].ToView(),
                curActive,
                actTgtId, actC, actE, actP,
                lastTrigTargetId, lastTrigCond, lastTrigEff, lastTrigPow,
                triggerBannerRemaining, triggerSeq,
                ctrl.CooldownRemaining, ctrl.EffectiveCastRange(owner), ctrl.PerTargetCooldown,
                targetsAllies: allyMode);
            return handDealt || triggerBannerRemaining > 0f;
        }

        /// <summary>
        /// Inscribes the currently active Ready slot onto <paramref name="target"/>, applies the 3 s individual
        /// per-target cooldown, marks the slot &amp; its 3 words spent, and auto-advances to the next Ready slot
        /// (or deals a fresh hand once all 3 sets are spent).
        /// </summary>
        public bool InscribeOnTarget(Simulation sim, Unit owner, Unit target, RohanStandController ctrl)
        {
            if (sim == null || owner == null || target == null || !target.IsAlive) return false;
            int slotIdx = ResolveActiveReadySlot();
            if (slotIdx < 0) return false;
            if (!sim.Wtf && IsTargetOnCooldown(target.Id)) return false;

            var slot = slots[slotIdx];
            byte cond = GetCond(slot.CondSlot);
            byte eff = GetEff(slot.EffSlot);
            byte pow = RohanBookData.PowerChoiceEnabled ? GetPow(slot.PowSlot) : (byte)RohanBookPower.Ink;
            bool allyMode = isAllyHand || RohanTalents.HasBeneficialArt(owner);

            if (allyMode)
            {
                if (!RohanBookData.IsValidAllyCondition(cond)
                    || !RohanBookData.IsValidAllyEffect(eff)
                    || !RohanBookData.IsValidPower(pow))
                    return false;

                if (sim.IsAuthority)
                {
                    int maxRules = RohanCombo.IsAwakened(owner) ? 2 : 1;
                    TrimRuleModifiersToCapacity<RohanAllyRuleModifier>(target, owner, maxRules);

                    SpendSlotAndAdvance(sim, owner, slotIdx, slot);

                    if (!sim.Wtf && ctrl.PerTargetCooldown > 0f)
                        RecordTargetCast(target.Id, maxRules, ctrl.PerTargetCooldown);

                    lastInscribedTargetId = target.Id;
                    var allyCond = (RohanAllyCondition)cond;
                    target.modifiers.Add(new RohanAllyRuleModifier
                    {
                        Parent = target,
                        Caster = owner,
                        Remaining = 0f,
                        Condition = allyCond,
                        Effect = (RohanAllyEffect)eff,
                        Power = (RohanBookPower)pow,
                        RuleSlot = (byte)(slotIdx + 1),
                        ArmRemaining = allyCond == RohanAllyCondition.SideBySide
                            ? RohanTalents.BeneficialArtRegroupGrace
                            : 0f,
                    });
                }

                ctrl.EmitBookCue(sim, owner, RohanStandController.EncodeInscribeCue(target.Id), target.Position);
                return true;
            }

            if (!RohanBookData.IsValidCondition(cond)
                || !RohanBookData.IsValidEffect(eff)
                || !RohanBookData.IsValidPower(pow))
                return false;

            if (sim.IsAuthority)
            {
                int maxRules = RohanCombo.IsAwakened(owner) ? 2 : 1;
                TrimRuleModifiersToCapacity<RohanWrittenRuleModifier>(target, owner, maxRules);

                SpendSlotAndAdvance(sim, owner, slotIdx, slot);

                if (!sim.Wtf && ctrl.PerTargetCooldown > 0f)
                    RecordTargetCast(target.Id, maxRules, ctrl.PerTargetCooldown);

                lastInscribedTargetId = target.Id;
                target.modifiers.Add(new RohanWrittenRuleModifier
                {
                    Parent = target,
                    Caster = owner,
                    Remaining = 0f,
                    Condition = (RohanBookCondition)cond,
                    Effect = (RohanBookEffect)eff,
                    Power = (RohanBookPower)pow,
                    RuleSlot = (byte)(slotIdx + 1),
                    ArmRemaining = RohanBookData.ArmGraceSeconds,
                    SeenByCaster = RefreshEnemySeen(sim, owner, target),
                });
            }

            ctrl.EmitBookCue(sim, owner, RohanStandController.EncodeInscribeCue(target.Id), target.Position);
            return true;
        }

        /// <summary>
        /// Awakened AoE inscription: spends the active Ready slot once and inscribes its rule onto every
        /// matched enemy in <paramref name="targets"/> (allowing up to 2 simultaneous rules per enemy).
        /// </summary>
        public bool InscribeOnTargets(Simulation sim, Unit owner, List<Unit> targets, RohanStandController ctrl)
        {
            if (sim == null || owner == null || targets == null || targets.Count == 0) return false;
            int slotIdx = ResolveActiveReadySlot();
            if (slotIdx < 0) return false;

            var slot = slots[slotIdx];
            byte cond = GetCond(slot.CondSlot);
            byte eff = GetEff(slot.EffSlot);
            byte pow = RohanBookData.PowerChoiceEnabled ? GetPow(slot.PowSlot) : (byte)RohanBookPower.Ink;
            if (!RohanBookData.IsValidCondition(cond)
                || !RohanBookData.IsValidEffect(eff)
                || !RohanBookData.IsValidPower(pow))
                return false;

            int maxRules = RohanCombo.IsAwakened(owner) ? 2 : 1;
            if (sim.IsAuthority)
            {
                SpendSlotAndAdvance(sim, owner, slotIdx, slot);
                for (int i = 0; i < targets.Count; i++)
                {
                    var target = targets[i];
                    if (target == null || !target.IsAlive) continue;
                    TrimRuleModifiersToCapacity<RohanWrittenRuleModifier>(target, owner, maxRules);
                    if (!sim.Wtf && ctrl.PerTargetCooldown > 0f)
                        RecordTargetCast(target.Id, maxRules, ctrl.PerTargetCooldown);
                    lastInscribedTargetId = target.Id;
                    target.modifiers.Add(new RohanWrittenRuleModifier
                    {
                        Parent = target,
                        Caster = owner,
                        Remaining = 0f,
                        Condition = (RohanBookCondition)cond,
                        Effect = (RohanBookEffect)eff,
                        Power = (RohanBookPower)pow,
                        RuleSlot = (byte)(slotIdx + 1),
                        ArmRemaining = RohanBookData.ArmGraceSeconds,
                        SeenByCaster = RefreshEnemySeen(sim, owner, target),
                    });
                }
            }

            for (int i = 0; i < targets.Count; i++)
            {
                var target = targets[i];
                if (target != null && target.IsAlive)
                    ctrl.EmitBookCue(sim, owner, RohanStandController.EncodeInscribeCue(target.Id), target.Position);
            }
            return true;
        }

        void SpendSlotAndAdvance(Simulation sim, Unit owner, int slotIdx, RuleSlotData slot)
        {
            usedCondMask |= (byte)(1 << slot.CondSlot);
            usedEffMask |= (byte)(1 << slot.EffSlot);
            usedPowMask |= (byte)(1 << slot.PowSlot);
            slots[slotIdx].Status = CommandBookSlotStatus.Spent;

            if ((usedCondMask & 0x7) == 0x7 && (usedEffMask & 0x7) == 0x7 && (usedPowMask & 0x7) == 0x7)
            {
                DealFreshHand(sim, owner);
            }
            else
            {
                int nextReady = -1;
                for (int step = 1; step <= slots.Length; step++)
                {
                    int cand = (slotIdx + step) % slots.Length;
                    if (slots[cand].Status == CommandBookSlotStatus.Ready)
                    {
                        nextReady = cand;
                        break;
                    }
                }
                activeSlot = (sbyte)(nextReady >= 0 ? nextReady : 0);
            }
        }

        public void StepAlways(Simulation sim, Unit owner, RohanStandController ctrl)
        {
            if (sim == null || owner == null) return;
            EnsureHandDealt(sim, owner);
            if (sim.IsAuthority && sim.IsFreeForAll && handDealt
                && !HasAnyNonEmptySlot() && usedCondMask == 0 && usedEffMask == 0
                && HasFfaInapplicableWord())
            {
                DealFreshHand(sim, owner);
            }

            float dt = Simulation.TickDt * sim.GlobalTimeScale;
            if (sim.Rounds.Enabled && sim.Rounds.Active && !sim.Rounds.InBuyPhase)
                roundCombatElapsed = Math.Min(3600f, roundCombatElapsed + dt);
            if (sim.IsAuthority && owner.IsAlive && IsRoundCombatVisionActive(sim))
            {
                var units = sim.Units;
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (u.Kind != UnitKind.Hero || !u.IsAlive || !sim.AreHostile(owner, u)) continue;
                    if (!IsEnemyCurrentlyVisible(sim, owner, u)) continue;
                    RecordSeenEnemy(u.Id);
                    for (int m = 0; m < u.modifiers.Count; m++)
                        if (u.modifiers[m] is RohanWrittenRuleModifier rule && rule.Caster == owner && !rule.SeenByCaster)
                            rule.SeenByCaster = true;
                }
            }
            if (triggerBannerRemaining > 0f)
                triggerBannerRemaining = Math.Max(0f, triggerBannerRemaining - dt);

            float cdDt = Simulation.TickDt * owner.TimeScaleFor(TimeChannel.Cooldown);
            for (int i = targetCooldowns.Count - 1; i >= 0; i--)
            {
                var entry = targetCooldowns[i];
                float rem = entry.Remaining - cdDt;
                if (rem <= 1e-4f) targetCooldowns.RemoveAt(i);
                else
                {
                    entry.Remaining = rem;
                    targetCooldowns[i] = entry;
                }
            }
        }

        public void OnAnyAbilityCastStarted(Simulation sim, Unit owner, Unit caster, Ability ability, RohanStandController ctrl)
        {
            if (ability != null && caster != null && ability.IsDefensiveAbility(caster))
                CheckUse(sim, owner, caster, ctrl, RohanBookCondition.UseCounter);
        }

        public void OnAnyItemUsed(Simulation sim, Unit owner, Unit user, ItemId itemId, RohanStandController ctrl)
        {
            if (RohanTalents.HasBeneficialArt(owner))
            {
                CheckAllyItemUse(sim, owner, user, itemId, ctrl);
                return;
            }
            if (itemId is ItemId.PigBrick or ItemId.PigBrickPoint or ItemId.FatePig or ItemId.MegaPigShroom)
                CheckUse(sim, owner, user, ctrl, RohanBookCondition.UsePig);
            else if (ItemCatalog.IsCounterOrDefensiveItem(itemId))
                CheckUse(sim, owner, user, ctrl, RohanBookCondition.UseCounter);
        }

        bool HasFfaInapplicableWord()
        {
            if (isAllyHand)
                return cond0 == (byte)RohanAllyCondition.SideBySide
                    || cond1 == (byte)RohanAllyCondition.SideBySide
                    || cond2 == (byte)RohanAllyCondition.SideBySide;
            return cond0 == (byte)RohanBookCondition.ApproachAlly
                || cond1 == (byte)RohanBookCondition.ApproachAlly
                || cond2 == (byte)RohanBookCondition.ApproachAlly
                || eff0 == (byte)RohanBookEffect.FriendlyFire
                || eff1 == (byte)RohanBookEffect.FriendlyFire
                || eff2 == (byte)RohanBookEffect.FriendlyFire;
        }

        void CheckAllyItemUse(Simulation sim, Unit owner, Unit user, ItemId itemId, RohanStandController ctrl)
        {
            if (sim == null || !sim.IsAuthority || owner == null || !owner.IsAlive || user == null) return;
            var ally = sim.GetHero(user);
            if (ally == null || !ally.IsAlive || ally.IsHiddenFromMap || !sim.AreAllies(ally, owner)) return;
            bool isPig = itemId is ItemId.PigBrick or ItemId.PigBrickPoint or ItemId.FatePig or ItemId.MegaPigShroom;
            for (int i = ally.modifiers.Count - 1; i >= 0; i--)
            {
                if (i >= ally.modifiers.Count) continue;
                if (ally.modifiers[i] is RohanAllyRuleModifier rule
                    && rule.Caster == owner
                    && rule.Condition == RohanAllyCondition.TrumpCard
                    && rule.ArmRemaining <= 0f)
                {
                    TriggerAllyRule(sim, owner, ally, rule, ctrl, rule.LastAttackerId, pigBonusHeal: isPig);
                    if (!owner.IsAlive || !ally.IsAlive) break;
                }
            }
        }

        void CheckUse(Simulation sim, Unit owner, Unit caster, RohanStandController ctrl, RohanBookCondition condition)
        {
            if (sim == null || !sim.IsAuthority || owner == null || !owner.IsAlive) return;
            var target = caster != null && caster.Kind == UnitKind.Master ? sim.GetMasterTargetHero(caster) : sim.GetHero(caster);
            if (target == null || !target.IsAlive || target.IsHiddenFromMap || target.IsComboProtected || target.IsProtected) return;
            for (int i = target.modifiers.Count - 1; i >= 0; i--)
            {
                if (i >= target.modifiers.Count) continue;
                if (target.modifiers[i] is RohanWrittenRuleModifier rule
                    && rule.Caster == owner
                    && rule.Condition == condition)
                {
                    if (!rule.SeenByCaster && RefreshEnemySeen(sim, owner, target))
                        rule.SeenByCaster = true;
                    if (rule.SeenByCaster && rule.ArmRemaining <= 0f)
                    {
                        TriggerRule(sim, owner, target, rule, ctrl);
                        if (!owner.IsAlive || !target.IsAlive) break;
                    }
                }
            }
        }

        public void TriggerRule(Simulation sim, Unit owner, Unit target, RohanWrittenRuleModifier mod, RohanStandController ctrl)
        {
            // Consume before dealing damage. Reactions can synchronously cast, use items or kill the victim.
            if (sim == null || !sim.IsAuthority || owner == null || !owner.IsAlive || target == null || !target.IsAlive
                || mod == null || !mod.SeenByCaster || mod.ArmRemaining > 0f || !target.modifiers.Remove(mod)) return;

            var cond = mod.Condition;
            var eff = mod.Effect;
            var pow = mod.Power;
            triggerSeq = (triggerSeq + 1) & 0xFFFF;
            lastTrigTargetId = target.Id;
            lastTrigCond = (byte)cond;
            lastTrigEff = (byte)eff;
            lastTrigPow = (byte)pow;
            triggerBannerRemaining = RohanBookData.TriggerBannerDuration;

            float duration = ctrl.GetPowerDuration((byte)pow, owner);
            var active = eff == RohanBookEffect.Inventory
                ? Perception.Find(target, PerceptionEffect.Inventory)
                : eff == RohanBookEffect.Doubles
                    ? Perception.Find(target, PerceptionEffect.Doubles)
                    : null;
            RohanCommandDebuffModifier applied = eff switch
            {
                RohanBookEffect.Cursors => sim.ApplyModifier<RohanCursorModifier>(target, owner, duration),
                RohanBookEffect.Health => sim.ApplyModifier<RohanHealthModifier>(target, owner, duration),
                RohanBookEffect.FriendlyFire => sim.ApplyModifier<RohanFriendlyFireModifier>(target, owner, duration),
                RohanBookEffect.Inventory => sim.ApplyModifier<RohanInventoryModifier>(target, owner, duration),
                RohanBookEffect.Doubles => sim.ApplyModifier<RohanDoublesModifier>(target, owner, duration),
                RohanBookEffect.Cooldowns => sim.ApplyModifier<RohanCooldownModifier>(target, owner, duration),
                RohanBookEffect.Circles => sim.ApplyModifier<RohanCirclesModifier>(target, owner, duration),
                RohanBookEffect.Sounds => sim.ApplyModifier<RohanSoundModifier>(target, owner, duration),
                _ => null
            };
            if (applied != null)
            {
                applied.TotalDuration = applied.Remaining;
                if ((applied is RohanInventoryModifier || applied is RohanDoublesModifier) && active != null)
                    applied.Seed = active.Seed;
                else
                {
                    applied.Seed = unchecked((int)NextRand());
                    if (applied is RohanInventoryModifier shuffle) shuffle.Shuffle(target);
                }
            }

            ctrl.EmitBookCue(sim, owner, RohanStandController.EncodeTriggerCue(target.Id, (byte)eff), target.Position);
            var page = RohanE.Of(owner);
            if (page != null)
            {
                using (sim.BeginAbilityDamageScope(owner, ctrl))
                    RohanCombo.ApplyRohanDamage(sim, owner, target, page.PageDamage(owner, target), isDirect: true, triggerReactions: false);
            }
            RohanTalents.RecordRippedPage(sim, owner, target, ctrl);
        }

        public void TriggerAllyRule(
            Simulation sim, Unit owner, Unit ally, RohanAllyRuleModifier mod, RohanStandController ctrl,
            int triggerAttackerId = -1, bool pigBonusHeal = false)
        {
            if (sim == null || !sim.IsAuthority || owner == null || !owner.IsAlive || ally == null || !ally.IsAlive
                || mod == null || mod.ArmRemaining > 0f || !ally.modifiers.Remove(mod))
                return;

            var cond = mod.Condition;
            var eff = mod.Effect;
            var pow = mod.Power;
            triggerSeq = (triggerSeq + 1) & 0xFFFF;
            lastTrigTargetId = ally.Id;
            lastTrigCond = (byte)cond;
            lastTrigEff = (byte)eff;
            lastTrigPow = (byte)pow;
            triggerBannerRemaining = RohanBookData.TriggerBannerDuration;

            if (pigBonusHeal && owner.Intelligence > 0f)
                sim.Heal(ally, owner.Intelligence * RohanTalents.BeneficialArtPigBonusHealIntMult);

            float duration = RohanTalents.BeneficialArtDuration;
            switch (eff)
            {
                case RohanAllyEffect.PlotArmor:
                {
                    sim.Dispel(ally, strong: true, buffs: false, debuffs: true);
                    float barrier = Math.Max(0f, owner.Intelligence * RohanTalents.PlotArmorBarrierIntMult);
                    if (barrier > 0f && sim.ApplyModifier<RohanPlotArmorModifier>(ally, owner, duration, isDirect: false, bypassInvulnerability: true) is RohanPlotArmorModifier pa)
                    {
                        pa.Barrier = barrier;
                        pa.MaxBarrier = barrier;
                        pa.TotalDuration = duration;
                    }
                    ApplyPlotArmorPush(sim, owner, ally, ctrl);
                    break;
                }
                case RohanAllyEffect.Protagonist:
                {
                    if (sim.ApplyModifier<RohanProtagonistModifier>(ally, owner, duration, isDirect: false, bypassInvulnerability: true) is RohanProtagonistModifier pr)
                    {
                        pr.AllStatsBonusValue = RohanTalents.ProtagonistAllStatsBonus;
                        pr.LevelBonusValue = RohanTalents.ProtagonistLevelBonus;
                        pr.LevelChargeAvailable = true;
                        pr.TotalDuration = duration;
                    }
                    break;
                }
                case RohanAllyEffect.Montage:
                {
                    if (sim.ApplyModifier<RohanMontageModifier>(ally, owner, duration, isDirect: false, bypassInvulnerability: true) is RohanMontageModifier mt)
                    {
                        mt.CooldownRate = RohanTalents.MontageCooldownRate;
                        mt.MoveSpeedBonusValue = RohanTalents.MontageMoveSpeedBonus;
                        mt.TotalDuration = duration;
                    }
                    break;
                }
                case RohanAllyEffect.SecondWind:
                {
                    if (owner.Intelligence > 0f)
                        sim.Heal(ally, owner.Intelligence * RohanTalents.SecondWindHealIntMult);
                    if (sim.ApplyModifier<RohanSecondWindModifier>(ally, owner, duration, isDirect: false, bypassInvulnerability: true) is RohanSecondWindModifier sw)
                    {
                        sw.LifestealFraction = RohanTalents.SecondWindLifestealFraction;
                        sw.TotalDuration = duration;
                    }
                    break;
                }
                case RohanAllyEffect.AuthorImmunity:
                {
                    var attacker = FindAuthorImmunityTarget(sim, owner, ally, triggerAttackerId);
                    if (attacker != null
                        && RohanSafetyLockModifier.Apply(sim, attacker, owner, ally.Id, RohanTalents.AuthorImmunityLockDuration, isDirect: false) != null)
                    {
                        // Safety Lock inscribed on the offending enemy hero protecting this ally.
                    }
                    else
                    {
                        sim.ApplyDefense(ally, owner, RohanTalents.AuthorImmunityFallbackShieldLevel, duration, 360f, ParryKind.None, source: ctrl);
                    }
                    break;
                }
                case RohanAllyEffect.Offscreen:
                {
                    int ctrlIdx = owner != null ? owner.abilities.IndexOf(ctrl) : -1;
                    ally.modifiers.RemoveAll(m => m is InvisibleModifier);
                    ally.modifiers.Add(new InvisibleModifier
                    {
                        Parent = ally,
                        Caster = owner,
                        Remaining = RohanTalents.OffscreenStealthDuration,
                        SourceKind = ctrlIdx >= 0 ? ModifierSourceKind.HeroAbility : ModifierSourceKind.None,
                        SourceIndex = (short)ctrlIdx,
                    });

                    var decoy = sim.SpawnOrReuseCompanion(ally, UnitKind.Decoy, Loadouts.HeroDecoy, ally.MaxHealth, ally.CurrentMoveSpeed);
                    if (decoy != null)
                    {
                        decoy.MaxHealth = ally.MaxHealth;
                        decoy.Health = ally.Health;
                        decoy.MoveSpeed = ally.CurrentMoveSpeed;
                        decoy.Position = ally.Position;
                        var dir = ally.MoveTarget.HasValue
                            ? Simulation.SafeDirection(ally.Position, ally.MoveTarget.Value, Simulation.SafeForward(ally), out _)
                            : Simulation.SafeForward(ally);
                        Simulation.Face(decoy, dir, instant: true);
                        var rawDest = ally.Position + dir * RohanTalents.OffscreenDecoyMoveDistance;
                        var dest = sim.Nav != null && sim.Nav.IsLoaded ? sim.ClampBlink(ally.Position, rawDest) : rawDest;
                        sim.IssueMove(decoy, dest);
                    }

                    if (sim.ApplyModifier<RohanOffscreenModifier>(ally, owner, duration, isDirect: false, bypassInvulnerability: true) is RohanOffscreenModifier os)
                    {
                        os.MoveSpeedBonusPercent = RohanTalents.OffscreenMoveSpeedPercent;
                        os.DecoyUnitId = decoy != null ? decoy.Id : -1;
                        os.DecoyRemaining = decoy != null ? RohanTalents.OffscreenStealthDuration : 0f;
                        os.TotalDuration = duration;
                    }
                    break;
                }
                case RohanAllyEffect.OmniscientScript:
                {
                    if (sim.ApplyModifier<RohanOmniscientModifier>(ally, owner, duration, isDirect: false, bypassInvulnerability: true) is RohanOmniscientModifier om)
                    {
                        om.TrueSightRadius = RohanTalents.OmniscientTrueSightRadius;
                        om.VisibleDamagePercent = RohanTalents.OmniscientVisibleDamagePercent;
                        om.TotalDuration = duration;
                    }
                    break;
                }
            }

            ctrl.EmitBookCue(sim, owner, RohanStandController.EncodeTriggerCue(ally.Id, (byte)eff), ally.Position);
        }

        static void ApplyPlotArmorPush(Simulation sim, Unit owner, Unit ally, RohanStandController ctrl)
        {
            float r2 = RohanTalents.PlotArmorPushRadius * RohanTalents.PlotArmorPushRadius;
            var fallbackDir = Simulation.SafeForward(ally);
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var enemy = units[i];
                if (enemy == null || !sim.AreHostile(ally, enemy)) continue;
                if (!sim.CanHitEnemy(owner, enemy, isDirect: false)
                    || sim.IsCounterBlocked(owner, enemy)
                    || !RohanT.CanPushEnemy(sim, owner, enemy))
                    continue;
                var delta = sim.SeenPosition(ally, enemy) - ally.Position;
                float d2 = delta.LengthSquared();
                if (d2 > r2) continue;
                var dir = d2 > 1e-4f ? delta : fallbackDir;
                if (RohanT.HasShieldCovering(enemy, dir)) continue;
                using (sim.BeginDamageSourceScope(DamageSourceKind.Proc))
                    sim.ApplyKnockback(enemy, owner, dir,
                        RohanTalents.PlotArmorPushDistance, RohanTalents.PlotArmorPushDuration,
                        height: 0f, isDirect: false, source: ctrl);
            }
        }

        static Unit FindAuthorImmunityTarget(Simulation sim, Unit owner, Unit ally, int triggerAttackerId)
        {
            float maxR2 = RohanTalents.AuthorImmunitySearchRadius * RohanTalents.AuthorImmunitySearchRadius;

            bool IsEligible(Unit u, out float distSq)
            {
                distSq = float.MaxValue;
                if (u == null || !u.IsAlive || u.IsHiddenFromMap || u.Kind != UnitKind.Hero || !sim.AreHostile(ally, u))
                    return false;
                if (!sim.CanAffect(owner, u, isDirect: false)
                    || !sim.IsVisibleTo(u, ally) || sim.IsCamouflagedFrom(u, ally))
                    return false;
                distSq = Vector2.DistanceSquared(ally.Position, u.Position);
                return distSq <= maxR2;
            }

            if (triggerAttackerId >= 0 && sim.GetUnit(triggerAttackerId) is Unit trig && IsEligible(trig, out _))
                return trig;

            Unit best = null;
            float bestD2 = float.MaxValue;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (IsEligible(u, out float d2) && d2 < bestD2)
                {
                    best = u;
                    bestD2 = d2;
                }
            }
            return best;
        }

        public void WriteState(BinaryWriter w)
        {
            byte flags = 0;
            if (handDealt) flags |= 1 << 0;
            if (HasAnyNonEmptySlot()) flags |= 1 << 1;
            if (targetCooldowns.Count > 0) flags |= 1 << 2;
            if (lastInscribedTargetId >= 0) flags |= 1 << 3;
            if (triggerBannerRemaining > 0f || triggerSeq != 0) flags |= 1 << 4;
            if (isAllyHand) flags |= 1 << 5;
            if (roundCombatElapsed > 0f) flags |= 1 << 6;
            if (seenEnemyIds.Count > 0) flags |= 1 << 7;
            w.Write(flags);
            w.Write(rngState);

            if (handDealt)
            {
                w.Write(cond0); w.Write(cond1); w.Write(cond2);
                w.Write(eff0); w.Write(eff1); w.Write(eff2);
                w.Write(pow0); w.Write(pow1); w.Write(pow2);
                w.Write(usedCondMask);
                w.Write(usedEffMask);
                w.Write(usedPowMask);
                w.Write(condHeat);
                w.Write(effHeat);
            }

            if ((flags & (1 << 1)) != 0)
            {
                w.Write(activeSlot);
                for (int i = 0; i < slots.Length; i++)
                {
                    byte meta = (byte)((byte)slots[i].Status | (slots[i].IsAuto ? 0x10 : 0));
                    w.Write(meta);
                    if (slots[i].Status != CommandBookSlotStatus.Empty)
                    {
                        w.Write(slots[i].CondSlot);
                        w.Write(slots[i].EffSlot);
                        w.Write(slots[i].PowSlot);
                    }
                }
            }

            if ((flags & (1 << 2)) != 0)
            {
                int count = Math.Min(targetCooldowns.Count, MaxTrackedTargetCooldowns);
                w.Write((byte)count);
                for (int i = 0; i < count; i++)
                {
                    w.Write(targetCooldowns[i].UnitId);
                    w.Write(targetCooldowns[i].Remaining);
                    w.Write(targetCooldowns[i].RemainingCasts);
                }
            }

            if ((flags & (1 << 3)) != 0)
                w.Write(lastInscribedTargetId);

            if ((flags & (1 << 4)) != 0)
            {
                w.Write(lastTrigTargetId);
                w.Write(lastTrigCond);
                w.Write(lastTrigEff);
                w.Write(lastTrigPow);
                w.Write(triggerBannerRemaining);
                w.Write(triggerSeq);
            }

            if ((flags & (1 << 6)) != 0)
                w.Write(roundCombatElapsed);

            if ((flags & (1 << 7)) != 0)
            {
                int count = Math.Min(seenEnemyIds.Count, MaxTrackedSeenEnemies);
                w.Write((byte)count);
                for (int i = 0; i < count; i++)
                    w.Write(seenEnemyIds[i]);
            }
        }

        public void ReadState(BinaryReader r, Simulation sim)
        {
            byte flags = r.ReadByte();
            uint rng = r.ReadUInt32();

            bool dealt = (flags & (1 << 0)) != 0;
            bool hasSlots = (flags & (1 << 1)) != 0;
            bool hasCds = (flags & (1 << 2)) != 0;
            bool hasLastTgt = (flags & (1 << 3)) != 0;
            bool hasTrig = (flags & (1 << 4)) != 0;
            bool allyHand = (flags & (1 << 5)) != 0;
            bool hasRoundElapsed = (flags & (1 << 6)) != 0;
            bool hasSeenEnemies = (flags & (1 << 7)) != 0;

            byte c0 = 0, c1 = 0, c2 = 0, e0 = 0, e1 = 0, e2 = 0, p0 = 0, p1 = 0, p2 = 0;
            byte uc = 0, ue = 0, up = 0;
            ushort readCondHeat = 0, readEffHeat = 0;
            if (dealt)
            {
                c0 = r.ReadByte(); c1 = r.ReadByte(); c2 = r.ReadByte();
                e0 = r.ReadByte(); e1 = r.ReadByte(); e2 = r.ReadByte();
                p0 = r.ReadByte(); p1 = r.ReadByte(); p2 = r.ReadByte();
                uc = r.ReadByte(); ue = r.ReadByte(); up = r.ReadByte();
                readCondHeat = r.ReadUInt16();
                readEffHeat = r.ReadUInt16();
                bool validHand = allyHand
                    ? (RohanBookData.IsValidAllyCondition(c0) && RohanBookData.IsValidAllyCondition(c1) && RohanBookData.IsValidAllyCondition(c2)
                        && RohanBookData.IsValidAllyEffect(e0) && RohanBookData.IsValidAllyEffect(e1) && RohanBookData.IsValidAllyEffect(e2))
                    : (RohanBookData.IsValidCondition(c0) && RohanBookData.IsValidCondition(c1) && RohanBookData.IsValidCondition(c2)
                        && RohanBookData.IsValidEffect(e0) && RohanBookData.IsValidEffect(e1) && RohanBookData.IsValidEffect(e2));
                if (!validHand
                    || !RohanBookData.IsValidPower(p0) || !RohanBookData.IsValidPower(p1) || !RohanBookData.IsValidPower(p2)
                    || (uc & ~0x7) != 0 || (ue & ~0x7) != 0 || (up & ~0x7) != 0)
                    throw new InvalidDataException("Bad RohanBookCommand hand.");
            }

            sbyte readActive = 0;
            Span<RuleSlotData> readSlots = stackalloc RuleSlotData[RohanBookData.HandSize];
            for (int i = 0; i < readSlots.Length; i++) readSlots[i].Clear();
            if (hasSlots)
            {
                readActive = r.ReadSByte();
                if (readActive < 0 || readActive >= RohanBookData.HandSize)
                    throw new InvalidDataException("Bad RohanBookCommand active slot.");
                for (int i = 0; i < readSlots.Length; i++)
                {
                    byte meta = r.ReadByte();
                    if ((meta & ~0x13) != 0)
                        throw new InvalidDataException("Bad RohanBookCommand slot meta.");
                    byte st = (byte)(meta & 0x03);
                    if (st > (byte)CommandBookSlotStatus.Spent)
                        throw new InvalidDataException("Bad RohanBookCommand slot status.");
                    bool isAuto = (meta & 0x10) != 0;
                    if (st != (byte)CommandBookSlotStatus.Empty)
                    {
                        sbyte sc = r.ReadSByte(), se = r.ReadSByte(), sp = r.ReadSByte();
                        if (sc < 0 || sc >= RohanBookData.HandSize
                            || se < 0 || se >= RohanBookData.HandSize
                            || sp < 0 || sp >= RohanBookData.HandSize)
                            throw new InvalidDataException("Bad RohanBookCommand slot words.");
                        readSlots[i] = new RuleSlotData
                        {
                            Status = (CommandBookSlotStatus)st,
                            CondSlot = sc,
                            EffSlot = se,
                            PowSlot = sp,
                            IsAuto = isAuto,
                        };
                    }
                }
            }

            targetCooldowns.Clear();
            if (hasCds)
            {
                byte count = r.ReadByte();
                if (count > MaxTrackedTargetCooldowns)
                    throw new InvalidDataException("Bad RohanBookCommand targetCooldowns count.");
                for (int i = 0; i < count; i++)
                {
                    int uid = r.ReadInt32();
                    float rem = r.ReadSingle();
                    byte remCasts = r.ReadByte();
                    if (uid < 0 || uid >= sim.Units.Count || !(rem >= 0f && rem <= 30f) || remCasts > 4)
                        throw new InvalidDataException("Bad RohanBookCommand targetCooldown entry.");
                    targetCooldowns.Add(new TargetCooldownEntry { UnitId = uid, Remaining = rem, RemainingCasts = remCasts });
                }
            }

            int lastTgt = -1;
            if (hasLastTgt)
            {
                lastTgt = r.ReadInt32();
                if (lastTgt < -1 || lastTgt >= sim.Units.Count)
                    throw new InvalidDataException("Bad RohanBookCommand lastInscribedTargetId.");
            }

            int trigTgt = -1;
            byte trigC = 0, trigE = 0, trigP = 0;
            float trigRem = 0f;
            int trigSeq = 0;
            if (hasTrig)
            {
                trigTgt = r.ReadInt32();
                trigC = r.ReadByte();
                trigE = r.ReadByte();
                trigP = r.ReadByte();
                trigRem = r.ReadSingle();
                trigSeq = r.ReadInt32();
                if (trigTgt < -1 || trigTgt >= sim.Units.Count
                    || trigC > RohanBookData.ConditionCount
                    || trigE > RohanBookData.EffectCount
                    || trigP > RohanBookData.PowerCount
                    || !(trigRem >= 0f && trigRem <= 30f)
                    || trigSeq < 0 || trigSeq > 0xFFFF)
                    throw new InvalidDataException("Bad RohanBookCommand trigger banner.");
            }

            float readRoundElapsed = 0f;
            if (hasRoundElapsed)
            {
                readRoundElapsed = r.ReadSingle();
                if (!(readRoundElapsed >= 0f && readRoundElapsed <= 7200f))
                    throw new InvalidDataException("Bad RohanBookCommand roundCombatElapsed.");
            }

            Span<int> readSeenIds = stackalloc int[MaxTrackedSeenEnemies];
            int readSeenCount = 0;
            if (hasSeenEnemies)
            {
                byte count = r.ReadByte();
                if (count > MaxTrackedSeenEnemies)
                    throw new InvalidDataException("Bad RohanBookCommand seenEnemyIds count.");
                for (int i = 0; i < count; i++)
                {
                    int uid = r.ReadInt32();
                    if (uid < 0 || uid >= sim.Units.Count)
                        throw new InvalidDataException("Bad RohanBookCommand seenEnemyIds entry.");
                    readSeenIds[readSeenCount++] = uid;
                }
            }

            handDealt = dealt;
            isAllyHand = allyHand;
            rngState = rng;
            condHeat = readCondHeat;
            effHeat = readEffHeat;
            roundCombatElapsed = readRoundElapsed;
            seenEnemyIds.Clear();
            for (int i = 0; i < readSeenCount; i++) seenEnemyIds.Add(readSeenIds[i]);
            cond0 = c0; cond1 = c1; cond2 = c2;
            eff0 = e0; eff1 = e1; eff2 = e2;
            pow0 = p0; pow1 = p1; pow2 = p2;
            usedCondMask = uc; usedEffMask = ue; usedPowMask = up;
            activeSlot = readActive;
            for (int i = 0; i < slots.Length; i++) slots[i] = readSlots[i];
            lastInscribedTargetId = lastTgt;
            lastTrigTargetId = trigTgt;
            lastTrigCond = trigC; lastTrigEff = trigE; lastTrigPow = trigP;
            triggerBannerRemaining = trigRem;
            triggerSeq = trigSeq;
        }

        public void ResetSnapshotState()
        {
            handDealt = false;
            isAllyHand = false;
            rngState = 0x51A7F3C9u;
            condHeat = 0;
            effHeat = 0;
            roundCombatElapsed = 0f;
            cond0 = cond1 = cond2 = 0;
            eff0 = eff1 = eff2 = 0;
            pow0 = pow1 = pow2 = 0;
            usedCondMask = usedEffMask = usedPowMask = 0;
            for (int i = 0; i < slots.Length; i++) slots[i].Clear();
            activeSlot = 0;
            targetCooldowns.Clear();
            seenEnemyIds.Clear();
            lastInscribedTargetId = -1;
            lastTrigTargetId = -1;
            lastTrigCond = lastTrigEff = lastTrigPow = 0;
            triggerBannerRemaining = 0f;
            triggerSeq = 0;
        }
    }
}
