using System;
using System.Collections.Generic;
using System.IO;

namespace Fbt.Core
{
    public sealed partial class Simulation
    {
        public const int MaxPinnedWorldRewindCheckpoints = 8;

        struct PinnedRewindCheckpoint
        {
            public int OwnerUnitId;
            public int AbilityIndex;
            public long RecordedTick;
            public int UnitCount;
            public int RoundNumber;
            public bool DuelFighting;
            public byte[] Data;
            public int Length;
        }

        struct SavedHeroProgression
        {
            public ushort TalentMask;
            public int WhiteCurrency;
            public int YellowCurrency;
            public int RedCurrency;
            public byte LostRoundWhites;
            public bool GrailYellow;
        }

        PinnedRewindCheckpoint[] pinnedRewinds;
        int pinnedRewindCount;
        int lastRewindRoundNumber = -1;
        bool lastRewindDuelFighting;
        MemoryStream rewindWriteStream;
        BinaryWriter rewindWriter;

        bool hasPendingWorldRewind;
        int pendingRewindUnitId = -1;
        int pendingRewindAbilityIndex = -1;
        long pendingRewindReferenceTick = -1;

        /// <summary>Clears all captured authoritative world-rewind checkpoints (e.g. across round or event transitions).</summary>
        public void ClearWorldRewindBuffer()
        {
            pinnedRewindCount = 0;
            hasPendingWorldRewind = false;
            pendingRewindUnitId = -1;
            pendingRewindAbilityIndex = -1;
            pendingRewindReferenceTick = -1;
        }

        /// <summary>
        /// Captures a single on-demand authoritative world checkpoint for <paramref name="owner"/>'s
        /// <see cref="IWorldRewindProvider"/> ability with zero continuous per-tick recording overhead.
        /// </summary>
        public bool CaptureWorldRewindCheckpoint(Unit owner, int abilityIndex)
        {
            if (!IsAuthority || owner == null || abilityIndex < 0 || abilityIndex >= owner.abilities.Count)
                return false;
            if (!(owner.abilities[abilityIndex] is IWorldRewindProvider))
                return false;
            if (Rounds.Enabled && (!Rounds.Active || Rounds.MatchEnded || Rounds.InBuyPhase || Rounds.Duel.IsPreFight || Rounds.PepsimanRace.IsActive))
                return false;

            int curRound = Rounds.Enabled ? Rounds.RoundNumber : 0;
            bool curDuelFighting = Rounds.Enabled && Rounds.Duel.IsFighting;
            if (curRound != lastRewindRoundNumber || curDuelFighting != lastRewindDuelFighting)
            {
                ClearWorldRewindBuffer();
                lastRewindRoundNumber = curRound;
                lastRewindDuelFighting = curDuelFighting;
            }

            if (pinnedRewinds == null)
            {
                pinnedRewinds = new PinnedRewindCheckpoint[MaxPinnedWorldRewindCheckpoints];
                rewindWriteStream = new MemoryStream(4096);
                rewindWriter = new BinaryWriter(rewindWriteStream, System.Text.Encoding.UTF8, leaveOpen: true);
            }

            int slotIdx = FindPinnedRewindSlot(owner.Id, abilityIndex);
            if (slotIdx < 0)
            {
                if (pinnedRewindCount < MaxPinnedWorldRewindCheckpoints)
                {
                    slotIdx = pinnedRewindCount++;
                }
                else
                {
                    // Overwrite the oldest pinned slot if the cap is ever exceeded.
                    slotIdx = 0;
                    long oldestTick = pinnedRewinds[0].RecordedTick;
                    for (int i = 1; i < pinnedRewindCount; i++)
                    {
                        if (pinnedRewinds[i].RecordedTick < oldestTick)
                        {
                            oldestTick = pinnedRewinds[i].RecordedTick;
                            slotIdx = i;
                        }
                    }
                }
            }

            rewindWriteStream.SetLength(0);
            WriteState(rewindWriter, includeHistory: false, includeDeathRecap: true, includeInterpTrailer: false);
            rewindWriter.Flush();
            int len = (int)rewindWriteStream.Length;

            ref var slot = ref pinnedRewinds[slotIdx];
            if (slot.Data == null || slot.Data.Length < len)
                slot.Data = new byte[Math.Max(len + 512, 2048)];
            Buffer.BlockCopy(rewindWriteStream.GetBuffer(), 0, slot.Data, 0, len);
            slot.OwnerUnitId = owner.Id;
            slot.AbilityIndex = abilityIndex;
            slot.RecordedTick = Tick;
            slot.UnitCount = units.Count;
            slot.RoundNumber = curRound;
            slot.DuelFighting = curDuelFighting;
            slot.Length = len;
            return true;
        }

        /// <summary>Discards a previously captured checkpoint for <paramref name="owner"/> without rewinding.</summary>
        public void ClearWorldRewindCheckpoint(Unit owner, int abilityIndex)
        {
            if (owner == null || pinnedRewinds == null || pinnedRewindCount <= 0)
                return;
            int idx = FindPinnedRewindSlot(owner.Id, abilityIndex);
            if (idx < 0) return;

            int last = pinnedRewindCount - 1;
            if (idx != last)
            {
                var tmp = pinnedRewinds[idx];
                pinnedRewinds[idx] = pinnedRewinds[last];
                pinnedRewinds[last] = tmp;
            }
            pinnedRewindCount = last;

            if (hasPendingWorldRewind && pendingRewindUnitId == owner.Id && pendingRewindAbilityIndex == abilityIndex)
            {
                hasPendingWorldRewind = false;
                pendingRewindUnitId = -1;
                pendingRewindAbilityIndex = -1;
                pendingRewindReferenceTick = -1;
            }
        }

        /// <summary>
        /// Schedules an authoritative world rewind back to the requester's pinned checkpoint,
        /// executing safely at the end of the current <see cref="Step"/> after all unit, projectile,
        /// and clash iterators have finished.
        /// </summary>
        public bool RequestWorldRewind(Unit requester, int abilityIndex, long referenceTick = -1)
        {
            if (!IsAuthority || requester == null || abilityIndex < 0 || abilityIndex >= requester.abilities.Count)
                return false;
            if (!(requester.abilities[abilityIndex] is IWorldRewindProvider))
                return false;
            if (FindPinnedRewindSlot(requester.Id, abilityIndex) < 0)
                return false;
            hasPendingWorldRewind = true;
            pendingRewindUnitId = requester.Id;
            pendingRewindAbilityIndex = abilityIndex;
            pendingRewindReferenceTick = referenceTick;
            return true;
        }

        int FindPinnedRewindSlot(int ownerUnitId, int abilityIndex)
        {
            if (pinnedRewinds == null) return -1;
            for (int i = 0; i < pinnedRewindCount; i++)
            {
                if (pinnedRewinds[i].OwnerUnitId == ownerUnitId && pinnedRewinds[i].AbilityIndex == abilityIndex)
                    return i;
            }
            return -1;
        }

        void ValidateWorldRewindPhase()
        {
            if (pinnedRewindCount <= 0 && !hasPendingWorldRewind)
                return;

            int curRound = Rounds.Enabled ? Rounds.RoundNumber : 0;
            bool curDuelFighting = Rounds.Enabled && Rounds.Duel.IsFighting;
            if (curRound != lastRewindRoundNumber || curDuelFighting != lastRewindDuelFighting)
            {
                ClearWorldRewindBuffer();
                lastRewindRoundNumber = curRound;
                lastRewindDuelFighting = curDuelFighting;
                return;
            }

            if (Rounds.Enabled && (!Rounds.Active || Rounds.MatchEnded || Rounds.InBuyPhase || Rounds.Duel.IsPreFight || Rounds.PepsimanRace.IsActive))
                ClearWorldRewindBuffer();
        }

        void ExecutePendingWorldRewind()
        {
            if (!hasPendingWorldRewind) return;
            int reqUnitId = pendingRewindUnitId;
            int reqAbilityIdx = pendingRewindAbilityIndex;
            long referenceTick = pendingRewindReferenceTick;
            hasPendingWorldRewind = false;
            pendingRewindUnitId = -1;
            pendingRewindAbilityIndex = -1;
            pendingRewindReferenceTick = -1;

            if (!IsAuthority || pinnedRewindCount <= 0 || pinnedRewinds == null) return;
            var reqBefore = GetUnit(reqUnitId);
            if (reqBefore == null || reqAbilityIdx < 0 || reqAbilityIdx >= reqBefore.abilities.Count) return;
            if (!(reqBefore.abilities[reqAbilityIdx] is IWorldRewindProvider)) return;

            int slotIdx = FindPinnedRewindSlot(reqUnitId, reqAbilityIdx);
            if (slotIdx < 0) return;

            var checkpoint = pinnedRewinds[slotIdx];
            int curRound = Rounds.Enabled ? Rounds.RoundNumber : 0;
            bool curDuelFighting = Rounds.Enabled && Rounds.Duel.IsFighting;
            if (checkpoint.RoundNumber != curRound || checkpoint.DuelFighting != curDuelFighting)
            {
                ClearWorldRewindBuffer();
                return;
            }

            long refTick = referenceTick >= 0 && referenceTick <= Tick ? referenceTick : Tick;
            long preRewindTick = Tick;
            float actualRewoundSeconds = Math.Max(TickDt, (refTick - checkpoint.RecordedTick) * TickDt);
            uint savedNextEventId = nextEventId;
            int savedNextAttackId = nextAttackId;
            float savedRoundRemaining = Rounds.Remaining;
            bool savedOvertimeActive = Rounds.OvertimeActive;
            float savedOvertimeElapsed = Rounds.OvertimeElapsed;
            float savedOvertimeGrace = Rounds.OvertimeGraceRemaining;

            int preUnitCount = units.Count;
            var savedTalents = new SavedHeroProgression[Math.Min(checkpoint.UnitCount, preUnitCount)];
            for (int i = 0; i < savedTalents.Length; i++)
            {
                var u = units[i];
                savedTalents[i] = new SavedHeroProgression
                {
                    TalentMask = u.TalentMask,
                    WhiteCurrency = u.WhiteTalentCurrency,
                    YellowCurrency = u.YellowTalentCurrency,
                    RedCurrency = u.RedTalentCurrency,
                    LostRoundWhites = u.LostRoundWhiteTalentsGranted,
                    GrailYellow = u.GrailYellowTalentGranted,
                };
            }

            List<Unit> extraTemporaryUnits = null;
            if (preUnitCount > checkpoint.UnitCount)
            {
                int extra = preUnitCount - checkpoint.UnitCount;
                extraTemporaryUnits = new List<Unit>(extra);
                for (int i = checkpoint.UnitCount; i < preUnitCount; i++)
                    extraTemporaryUnits.Add(units[i]);
                units.RemoveRange(checkpoint.UnitCount, extra);
            }

            using (var ms = new MemoryStream(checkpoint.Data, 0, checkpoint.Length, writable: false))
            using (var reader = new BinaryReader(ms, System.Text.Encoding.UTF8, leaveOpen: true))
            {
                ReadState(reader);
            }

            if (extraTemporaryUnits != null)
            {
                for (int i = 0; i < extraTemporaryUnits.Count; i++)
                {
                    var ext = extraTemporaryUnits[i];
                    ext.Health = 0f;
                    ext.modifiers.Clear();
                    ext.Dash = null;
                    ext.Knockback = null;
                    ext.MoveTarget = null;
                    ext.Casting = null;
                    ext.ClearPendingCast();
                    ext.bufferedOrders.Clear();
                    ext.LockRemaining = 0f;
                    for (int a = 0; a < ext.abilities.Count; a++)
                    {
                        ext.abilities[a].CooldownRemaining = 0f;
                        ext.abilities[a].ResetSnapshotState();
                    }
                    units.Add(ext);
                }
            }

            Tick = preRewindTick;
            nextEventId = savedNextEventId;
            if (savedNextAttackId > nextAttackId) nextAttackId = savedNextAttackId;
            if (Rounds.Enabled)
            {
                Rounds.Remaining = savedRoundRemaining;
                Rounds.OvertimeActive = savedOvertimeActive;
                Rounds.OvertimeElapsed = savedOvertimeElapsed;
                Rounds.OvertimeGraceRemaining = savedOvertimeGrace;
            }
            events.Clear();
            ClearPendingClashOutcomes();

            for (int i = 0; i < savedTalents.Length; i++)
            {
                var u = units[i];
                var t = savedTalents[i];
                if (t.TalentMask != u.TalentMask)
                {
                    u.TalentMask = t.TalentMask;
                    u.WhiteTalentCurrency = t.WhiteCurrency;
                    u.YellowTalentCurrency = t.YellowCurrency;
                    u.RedTalentCurrency = t.RedCurrency;
                    u.LostRoundWhiteTalentsGranted = t.LostRoundWhites;
                    u.GrailYellowTalentGranted = t.GrailYellow;
                }
            }

            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                u.bufferedOrders.Clear();
                u.LastTeleportTick = preRewindTick;
                if (u.LastBlinkTick > preRewindTick) u.LastBlinkTick = preRewindTick;
                if (u.LastDamagedTick > preRewindTick) u.LastDamagedTick = -1;
            }

            SyncDynamicPropNav();
            RefreshCachedFlags();
            SyncTimeScales();
            ClearWorldRewindBuffer();

            var requester = GetUnit(reqUnitId);
            if (requester != null && reqAbilityIdx >= 0 && reqAbilityIdx < requester.abilities.Count
                && requester.abilities[reqAbilityIdx] is IWorldRewindProvider rewoundProvider)
            {
                using (Acting(requester, reqAbilityIdx))
                    rewoundProvider.OnWorldRewound(this, requester, actualRewoundSeconds);
            }
        }
    }
}
