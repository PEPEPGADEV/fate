using System;
using System.Collections.Generic;
using System.IO;

namespace Fbt.Core
{
    public sealed partial class Simulation
    {
        public const int RewindCheckpointIntervalTicks = TickRate / 4; // 0.25 s
        public const int MaxRewindCheckpoints = 17; // 0.0 s .. 4.0 s window

        struct RewindCheckpoint
        {
            public long RecordedTick;
            public int UnitCount;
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

        RewindCheckpoint[] rewindRing;
        int rewindHead;
        int rewindCount;
        int lastRewindRoundNumber = -1;
        bool lastRewindDuelFighting;
        MemoryStream rewindWriteStream;
        BinaryWriter rewindWriter;

        bool hasPendingWorldRewind;
        int pendingRewindUnitId = -1;
        int pendingRewindAbilityIndex = -1;
        float pendingRewindSecondsBack;
        long pendingRewindReferenceTick = -1;

        /// <summary>Clears all buffered authoritative world-rewind checkpoints (e.g. across round or event transitions).</summary>
        public void ClearWorldRewindBuffer()
        {
            rewindHead = 0;
            rewindCount = 0;
            hasPendingWorldRewind = false;
            pendingRewindUnitId = -1;
            pendingRewindAbilityIndex = -1;
            pendingRewindSecondsBack = 0f;
            pendingRewindReferenceTick = -1;
        }

        /// <summary>
        /// Schedules an authoritative world rewind to execute safely at the end of the current <see cref="Step"/>
        /// after all unit, projectile, and clash iterators have finished.
        /// </summary>
        public bool RequestWorldRewind(Unit requester, int abilityIndex, float secondsBack, long referenceTick = -1)
        {
            if (!IsAuthority || requester == null || abilityIndex < 0 || abilityIndex >= requester.abilities.Count)
                return false;
            if (!(requester.abilities[abilityIndex] is IWorldRewindProvider) || !(secondsBack > 0f))
                return false;
            if (rewindCount == 0)
                return false;
            hasPendingWorldRewind = true;
            pendingRewindUnitId = requester.Id;
            pendingRewindAbilityIndex = abilityIndex;
            pendingRewindSecondsBack = secondsBack;
            pendingRewindReferenceTick = referenceTick;
            return true;
        }

        bool IsWorldRewindRecordingAllowed()
        {
            if (!IsAuthority) return false;
            if (GlobalTimeScale < 0.01f) return false;
            EnsureAbilityCapabilities();
            if (!anyWorldRewind) return false;
            if (Rounds.Enabled)
            {
                if (!Rounds.Active || Rounds.MatchEnded || Rounds.InBuyPhase || Rounds.Duel.IsPreFight || Rounds.PepsimanRace.IsActive)
                    return false;
            }
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!u.hasWorldRewind) continue;
                for (int a = 0; a < u.abilities.Count; a++)
                    if (u.abilities[a] is IWorldRewindProvider provider && provider.ShouldRecordWorldRewind(this, u))
                        return true;
            }
            return false;
        }

        void RecordWorldRewindCheckpointIfNeeded()
        {
            int curRound = Rounds.Enabled ? Rounds.RoundNumber : 0;
            bool curDuelFighting = Rounds.Enabled && Rounds.Duel.IsFighting;
            if (curRound != lastRewindRoundNumber || curDuelFighting != lastRewindDuelFighting)
            {
                ClearWorldRewindBuffer();
                lastRewindRoundNumber = curRound;
                lastRewindDuelFighting = curDuelFighting;
            }

            if (!IsWorldRewindRecordingAllowed())
            {
                if (Rounds.Enabled && (Rounds.InBuyPhase || Rounds.Duel.IsPreFight || Rounds.PepsimanRace.IsActive || !Rounds.Active))
                    ClearWorldRewindBuffer();
                return;
            }

            if (rewindCount > 0)
            {
                int latestSlot = (rewindHead - 1 + MaxRewindCheckpoints) % MaxRewindCheckpoints;
                if (Tick - rewindRing[latestSlot].RecordedTick < RewindCheckpointIntervalTicks)
                    return;
            }

            if (rewindRing == null)
            {
                rewindRing = new RewindCheckpoint[MaxRewindCheckpoints];
                rewindWriteStream = new MemoryStream(4096);
                rewindWriter = new BinaryWriter(rewindWriteStream, System.Text.Encoding.UTF8, leaveOpen: true);
            }

            rewindWriteStream.SetLength(0);
            WriteState(rewindWriter, includeHistory: false, includeDeathRecap: true, includeInterpTrailer: false);
            rewindWriter.Flush();
            int len = (int)rewindWriteStream.Length;

            ref var slot = ref rewindRing[rewindHead];
            if (slot.Data == null || slot.Data.Length < len)
                slot.Data = new byte[Math.Max(len + 512, 2048)];
            Buffer.BlockCopy(rewindWriteStream.GetBuffer(), 0, slot.Data, 0, len);
            slot.RecordedTick = Tick;
            slot.UnitCount = units.Count;
            slot.Length = len;

            rewindHead = (rewindHead + 1) % MaxRewindCheckpoints;
            if (rewindCount < MaxRewindCheckpoints) rewindCount++;
        }

        void ExecutePendingWorldRewind()
        {
            if (!hasPendingWorldRewind) return;
            int reqUnitId = pendingRewindUnitId;
            int reqAbilityIdx = pendingRewindAbilityIndex;
            float targetSeconds = pendingRewindSecondsBack;
            long referenceTick = pendingRewindReferenceTick;
            hasPendingWorldRewind = false;
            pendingRewindUnitId = -1;
            pendingRewindAbilityIndex = -1;
            pendingRewindSecondsBack = 0f;
            pendingRewindReferenceTick = -1;

            if (!IsAuthority || rewindCount <= 0 || rewindRing == null) return;
            var reqBefore = GetUnit(reqUnitId);
            if (reqBefore == null || reqAbilityIdx < 0 || reqAbilityIdx >= reqBefore.abilities.Count) return;
            if (!(reqBefore.abilities[reqAbilityIdx] is IWorldRewindProvider)) return;

            long refTick = referenceTick >= 0 && referenceTick <= Tick ? referenceTick : Tick;
            long targetTicksBack = Math.Max(1L, (long)MathF.Round(targetSeconds * TickRate));
            long desiredTick = refTick - targetTicksBack;

            int chosenSlot = -1;
            long bestDiff = long.MaxValue;
            int oldestSlot = (rewindHead - rewindCount + MaxRewindCheckpoints) % MaxRewindCheckpoints;
            for (int k = 0; k < rewindCount; k++)
            {
                int idx = (oldestSlot + k) % MaxRewindCheckpoints;
                long recTick = rewindRing[idx].RecordedTick;
                if (recTick >= Tick) continue;
                long diff = Math.Abs(recTick - desiredTick);
                if (diff <= bestDiff)
                {
                    bestDiff = diff;
                    chosenSlot = idx;
                }
            }
            if (chosenSlot < 0) return;

            var checkpoint = rewindRing[chosenSlot];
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
