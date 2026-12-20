namespace Fbt.Core
{
    /// <summary>A running timing scale: a press while <see cref="Position"/> is inside the zone is judged as on the beat.</summary>
    public readonly struct RhythmScaleState
    {
        public readonly float Position, ZoneStart, ZoneEnd, Length;
        public readonly bool InZone;
        /// <summary>False when no round is left: a press in the zone still counts, but has no round to strengthen it.</summary>
        public readonly bool Loaded;
        /// <summary>Rounds left, for the picture; a press in the zone spends one.</summary>
        public readonly int Rounds;
        /// <summary>Presses on the beat in a row so far; picture only.</summary>
        public readonly int Streak;
        /// <summary>The picture is mirrored: the needle runs right to left. Position and zone stay in time.</summary>
        public readonly bool Reversed;

        /// <summary>Set while two chains wait on one scale: each press is judged by its own zone, and pressing one drops the other.</summary>
        public readonly Ability Slot, SecondSlot;
        public readonly float SecondStart, SecondEnd;
        public readonly bool InSecond;
        public bool HasSecond => SecondSlot != null;

        public RhythmScaleState(float position, float zoneStart, float zoneEnd, float length, bool inZone, bool loaded, int rounds = 0, int streak = 0, bool reversed = false)
        {
            Position = position;
            ZoneStart = zoneStart;
            ZoneEnd = zoneEnd;
            Length = length;
            InZone = inZone;
            Loaded = loaded;
            Rounds = rounds;
            Streak = streak;
            Reversed = reversed;
            Slot = SecondSlot = null;
            SecondStart = SecondEnd = 0f;
            InSecond = false;
        }

        RhythmScaleState(in RhythmScaleState first, Ability slot, Ability secondSlot, float secondStart, float secondEnd, bool inSecond)
        {
            this = first;
            Slot = slot;
            SecondSlot = secondSlot;
            SecondStart = secondStart;
            SecondEnd = secondEnd;
            InSecond = inSecond;
        }

        public RhythmScaleState WithSecond(Ability slot, Ability secondSlot, float start, float end, bool inSecond) =>
            new RhythmScaleState(this, slot, secondSlot, start, end, inSecond);

        /// <summary>For a mark that only says "a press counts now": touching zones as one, apart ones in turn.</summary>
        public RhythmScaleState AsOneZone()
        {
            if (!HasSecond) return this;
            bool secondFirst = SecondStart < ZoneStart;
            float from = secondFirst ? SecondStart : ZoneStart, fromEnd = secondFirst ? SecondEnd : ZoneEnd;
            float to = secondFirst ? ZoneStart : SecondStart, toEnd = secondFirst ? ZoneEnd : SecondEnd;
            if (to > fromEnd)
            {
                bool later = Position >= to;
                return new RhythmScaleState(Position, later ? to : from, later ? toEnd : fromEnd, Length, InZone || InSecond, Loaded, Rounds, Streak);
            }
            return new RhythmScaleState(Position, from, toEnd > fromEnd ? toEnd : fromEnd, Length, InZone || InSecond, Loaded, Rounds, Streak);
        }

        /// <summary>A scale with a needle on it.</summary>
        public static bool TryGet(Unit unit, out RhythmScaleState state) => TryFind(unit, out state, out bool running) && running;

        /// <summary>The scale of this hero, at rest too: then only the length, the rounds and the streak mean anything.</summary>
        public static bool TryFind(Unit unit, out RhythmScaleState state, out bool running)
        {
            if (unit != null)
                foreach (var ability in unit.abilities)
                    if (ability is IRhythmScale scale)
                    {
                        running = scale.TryGetRhythmScale(unit, out state);
                        return true;
                    }
            state = default;
            running = false;
            return false;
        }

        /// <summary>The slot whose press inside the zone is being struck now, or null: the scale itself stops on the press.</summary>
        public static Ability StrikingOnBeat(Unit unit)
        {
            if (unit != null)
                foreach (var ability in unit.abilities)
                    if (ability is IRhythmScale scale && scale.StrikingOnBeat(unit) is Ability slot) return slot;
            return null;
        }
    }

    /// <summary>Ability whose chain is pressed on a timing scale; the HUD draws it for the owner.</summary>
    internal interface IRhythmScale
    {
        /// <summary>False at rest; the length, the rounds and the streak are filled anyway.</summary>
        bool TryGetRhythmScale(Unit owner, out RhythmScaleState state);
        Ability StrikingOnBeat(Unit owner);
    }
}
