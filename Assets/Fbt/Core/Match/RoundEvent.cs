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
    }

    /// <summary>
    /// Authoritative start-of-event briefing pause state serialized inside <see cref="RoundState"/>.
    /// Pauses simulation cleanly until every required human player acknowledges they read the event rules.
    /// </summary>
    public sealed class EventBriefingState
    {
        public RoundEventId EventId { get; internal set; }
        public bool IsActive => EventId != RoundEventId.None;

        /// <summary>Bitmask of hero unit IDs (0..63) required to click "Ready / Read" before simulation resumes.</summary>
        public ulong RequiredMask { get; internal set; }
        /// <summary>Bitmask of hero unit IDs (0..63) that have acknowledged the current event briefing.</summary>
        public ulong AcknowledgedMask { get; internal set; }
        /// <summary>Monotonic sequence incremented each time an event briefing opens.</summary>
        public byte OpenSeq { get; internal set; }

        public bool IsRequired(int unitId) => (uint)unitId < 64u && (RequiredMask & (1UL << unitId)) != 0UL;
        public bool HasAcknowledged(int unitId) => (uint)unitId < 64u && (AcknowledgedMask & (1UL << unitId)) != 0UL;

        public int RequiredCount => CountBits(RequiredMask);
        public int AcknowledgedCount => CountBits(AcknowledgedMask & RequiredMask);
        public bool AllAcknowledged => RequiredMask != 0UL && (AcknowledgedMask & RequiredMask) == RequiredMask;

        internal bool HasSnapshotState => IsActive || OpenSeq != 0;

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
            unchecked { OpenSeq++; }
        }

        internal bool Acknowledge(int unitId)
        {
            if (!IsActive || (uint)unitId >= 64u) return false;
            ulong bit = 1UL << unitId;
            if ((RequiredMask & bit) == 0UL) return false;
            if ((AcknowledgedMask & bit) != 0UL) return false;
            AcknowledgedMask |= bit;
            if (AllAcknowledged)
                ClearActive();
            return true;
        }

        internal bool SyncRequiredMask(ulong newRequiredMask)
        {
            if (!IsActive) return false;
            if (newRequiredMask == 0UL)
            {
                ClearActive();
                return true;
            }
            if (RequiredMask == newRequiredMask) return false;
            RequiredMask = newRequiredMask;
            AcknowledgedMask &= RequiredMask;
            if (AllAcknowledged)
                ClearActive();
            return true;
        }

        internal void ClearActive()
        {
            EventId = RoundEventId.None;
            RequiredMask = 0UL;
            AcknowledgedMask = 0UL;
        }

        internal void Reset()
        {
            ClearActive();
            OpenSeq = 0;
        }

        internal void Write(BinaryWriter w)
        {
            w.Write((byte)EventId);
            w.Write(OpenSeq);
            if (EventId != RoundEventId.None)
            {
                w.Write(RequiredMask);
                w.Write(AcknowledgedMask);
            }
        }

        internal void Read(BinaryReader r)
        {
            byte idByte = r.ReadByte();
            byte seq = r.ReadByte();
            if (idByte > (byte)RoundEventId.Round10TohnoMansion)
                throw new InvalidDataException("Bad event briefing id.");
            EventId = (RoundEventId)idByte;
            OpenSeq = seq;
            if (EventId != RoundEventId.None)
            {
                RequiredMask = r.ReadUInt64();
                AcknowledgedMask = r.ReadUInt64();
            }
            else
            {
                RequiredMask = 0UL;
                AcknowledgedMask = 0UL;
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
