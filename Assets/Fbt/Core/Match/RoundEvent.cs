using System.IO;

namespace Fbt.Core
{
    /// <summary>Catalog IDs for special round events that open an illustrated briefing pause on start.</summary>
    public enum RoundEventId : byte
    {
        None = 0,
        Round8Duel = 1,
        Round12Pepsiman = 2,
        Round10TohnoMansion = 3,
        Round16TriadDuel = 4,
        AngraMainyu = 5,
    }

    /// <summary>Outcome produced when an event briefing pause finishes.</summary>
    public enum EventBriefingResolution : byte
    {
        Pending = 0,
        Play = 1,
        Skip = 2,
    }

    /// <summary>
    /// Authoritative start-of-event briefing pause state serialized inside <see cref="RoundState"/>.
    /// Pauses simulation cleanly until either a strict majority (&gt; 50%) of required connected human
    /// players votes to skip the event into a normal Fuyuki round, or every required player decides
    /// without a skip majority (starting the event).
    /// </summary>
    public sealed class EventBriefingState
    {
        public RoundEventId EventId { get; internal set; }
        public bool IsActive => EventId != RoundEventId.None;

        /// <summary>Bitmask of hero unit IDs (0..63) required to respond before simulation resumes.</summary>
        public ulong RequiredMask { get; internal set; }
        /// <summary>Bitmask of hero unit IDs (0..63) that chose "Ready / Play" for the current event briefing.</summary>
        public ulong AcknowledgedMask { get; internal set; }
        /// <summary>Bitmask of hero unit IDs (0..63) that voted to skip the current event into a normal round.</summary>
        public ulong SkipVoteMask { get; internal set; }
        /// <summary>Monotonic sequence incremented each time an event briefing opens.</summary>
        public byte OpenSeq { get; internal set; }
        /// <summary>Monotonic non-zero sequence incremented each time a briefing skip vote passes.</summary>
        public byte SkipSeq { get; internal set; }
        /// <summary>Event ID of the most recently vote-skipped event.</summary>
        public RoundEventId LastSkippedEventId { get; internal set; }
        /// <summary>For a vote-skipped Round 10 Mansion event: 1 = Satsujinki, 0 = Pure Nanaya, -1 = N/A.</summary>
        public sbyte LastSkipMansionOutcome { get; internal set; } = -1;

        public bool IsRequired(int unitId) => (uint)unitId < 64u && (RequiredMask & (1UL << unitId)) != 0UL;
        public bool HasAcknowledged(int unitId) => (uint)unitId < 64u && (AcknowledgedMask & (1UL << unitId)) != 0UL;
        public bool HasVotedSkip(int unitId) => (uint)unitId < 64u && (SkipVoteMask & (1UL << unitId)) != 0UL;
        public bool HasDecided(int unitId) => HasAcknowledged(unitId) || HasVotedSkip(unitId);

        public int RequiredCount => CountBits(RequiredMask);
        public int AcknowledgedCount => CountBits(AcknowledgedMask & RequiredMask);
        public int SkipVoteCount => CountBits(SkipVoteMask & RequiredMask);
        public int DecidedCount => CountBits((AcknowledgedMask | SkipVoteMask) & RequiredMask);
        /// <summary>Strict majority (&gt; 50%) required to skip the active event (1/1, 2/2, 2/3, 3/4, 4/6, ...).</summary>
        public int SkipVoteThreshold => RequiredCount > 0 ? (RequiredCount / 2) + 1 : 0;
        public bool HasSkipMajority => RequiredMask != 0UL && SkipVoteCount * 2 > RequiredCount;
        public bool AllAcknowledged => RequiredMask != 0UL && (AcknowledgedMask & RequiredMask) == RequiredMask;
        public bool AllDecided => RequiredMask != 0UL && (((AcknowledgedMask | SkipVoteMask) & RequiredMask) == RequiredMask);

        internal bool HasSnapshotState => IsActive || OpenSeq != 0 || SkipSeq != 0;

        internal void Begin(RoundEventId eventId, ulong requiredMask)
        {
            if (eventId == RoundEventId.None || requiredMask == 0UL)
            {
                ClearActive();
                return;
            }
            EventId = eventId;
            RequiredMask = requiredMask;
            AcknowledgedMask = 0UL;
            SkipVoteMask = 0UL;
            unchecked { OpenSeq++; }
        }

        internal bool Acknowledge(int unitId) => Acknowledge(unitId, out _);

        internal bool Acknowledge(int unitId, out EventBriefingResolution resolution)
        {
            resolution = EventBriefingResolution.Pending;
            if (!IsActive || (uint)unitId >= 64u) return false;
            ulong bit = 1UL << unitId;
            if ((RequiredMask & bit) == 0UL) return false;
            if ((AcknowledgedMask & bit) != 0UL && (SkipVoteMask & bit) == 0UL) return false;
            AcknowledgedMask |= bit;
            SkipVoteMask &= ~bit;
            resolution = EvaluateResolution();
            return true;
        }

        internal bool VoteSkip(int unitId, out EventBriefingResolution resolution)
        {
            resolution = EventBriefingResolution.Pending;
            if (!IsActive || (uint)unitId >= 64u) return false;
            ulong bit = 1UL << unitId;
            if ((RequiredMask & bit) == 0UL) return false;
            if ((SkipVoteMask & bit) != 0UL && (AcknowledgedMask & bit) == 0UL) return false;
            SkipVoteMask |= bit;
            AcknowledgedMask &= ~bit;
            resolution = EvaluateResolution();
            return true;
        }

        internal bool SyncRequiredMask(ulong newRequiredMask) => SyncRequiredMask(newRequiredMask, out _);

        internal bool SyncRequiredMask(ulong newRequiredMask, out EventBriefingResolution resolution)
        {
            resolution = EventBriefingResolution.Pending;
            if (!IsActive) return false;
            if (newRequiredMask == 0UL)
            {
                ClearActive();
                resolution = EventBriefingResolution.Play;
                return true;
            }
            if (RequiredMask == newRequiredMask) return false;
            RequiredMask = newRequiredMask;
            AcknowledgedMask &= RequiredMask;
            SkipVoteMask &= RequiredMask;
            resolution = EvaluateResolution();
            return true;
        }

        EventBriefingResolution EvaluateResolution()
        {
            if (HasSkipMajority)
            {
                ClearActive();
                return EventBriefingResolution.Skip;
            }
            if (AllDecided)
            {
                ClearActive();
                return EventBriefingResolution.Play;
            }
            return EventBriefingResolution.Pending;
        }

        internal void RecordSkipped(RoundEventId skippedEventId, sbyte mansionOutcome = -1)
        {
            LastSkippedEventId = skippedEventId;
            LastSkipMansionOutcome = mansionOutcome;
            unchecked { SkipSeq++; }
            if (SkipSeq == 0) SkipSeq = 1;
        }

        internal void ClearActive()
        {
            EventId = RoundEventId.None;
            RequiredMask = 0UL;
            AcknowledgedMask = 0UL;
            SkipVoteMask = 0UL;
        }

        internal void Reset()
        {
            ClearActive();
            OpenSeq = 0;
            SkipSeq = 0;
            LastSkippedEventId = RoundEventId.None;
            LastSkipMansionOutcome = -1;
        }

        internal void Write(BinaryWriter w)
        {
            w.Write((byte)EventId);
            w.Write(OpenSeq);
            w.Write(SkipSeq);
            if (SkipSeq != 0)
            {
                w.Write((byte)LastSkippedEventId);
                w.Write(LastSkipMansionOutcome);
            }
            if (EventId != RoundEventId.None)
            {
                w.Write(RequiredMask);
                w.Write(AcknowledgedMask);
                w.Write(SkipVoteMask);
            }
        }

        internal void Read(BinaryReader r)
        {
            byte idByte = r.ReadByte();
            byte seq = r.ReadByte();
            byte skipSeq = r.ReadByte();
            if (idByte > (byte)RoundEventId.AngraMainyu)
                throw new InvalidDataException("Bad event briefing id.");
            EventId = (RoundEventId)idByte;
            OpenSeq = seq;
            SkipSeq = skipSeq;
            if (skipSeq != 0)
            {
                byte lastSkipByte = r.ReadByte();
                sbyte mansionOutcome = r.ReadSByte();
                if (lastSkipByte > (byte)RoundEventId.AngraMainyu || mansionOutcome < -1 || mansionOutcome > 1)
                    throw new InvalidDataException("Bad event briefing skip result.");
                LastSkippedEventId = (RoundEventId)lastSkipByte;
                LastSkipMansionOutcome = mansionOutcome;
            }
            else
            {
                LastSkippedEventId = RoundEventId.None;
                LastSkipMansionOutcome = -1;
            }
            if (EventId != RoundEventId.None)
            {
                RequiredMask = r.ReadUInt64();
                AcknowledgedMask = r.ReadUInt64();
                SkipVoteMask = r.ReadUInt64();
            }
            else
            {
                RequiredMask = 0UL;
                AcknowledgedMask = 0UL;
                SkipVoteMask = 0UL;
            }
        }

        static int CountBits(ulong mask)
        {
            int count = 0;
            while (mask != 0UL)
            {
                mask &= mask - 1UL;
                count++;
            }
            return count;
        }
    }
}
