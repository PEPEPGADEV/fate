namespace Fbt.Core
{
    /// <summary>A running timing scale: a press while <see cref="Position"/> is inside the zone is judged as on the beat.</summary>
    public readonly struct RhythmScaleState
    {
        const float TimeEps = 1e-4f;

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
        /// <summary>Scale seconds advanced per simulation tick (0 when paused or frozen during a dash).</summary>
        public readonly float RatePerTick;

        /// <summary>Set while two chains wait on one scale: each press is judged by its own zone, and pressing one drops the other.</summary>
        public readonly Ability Slot, SecondSlot;
        public readonly float SecondStart, SecondEnd;
        public readonly bool InSecond;
        public bool HasSecond => SecondSlot != null;

        public RhythmScaleState(float position, float zoneStart, float zoneEnd, float length, bool inZone, bool loaded, int rounds = 0, int streak = 0, bool reversed = false, float ratePerTick = 0f)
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
            RatePerTick = ratePerTick;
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

        /// <summary>Projects a running scale forward by <paramref name="subTicks"/> between 30 Hz remote snapshots so the needle, glint, and audio stay smooth at display FPS.</summary>
        public RhythmScaleState Advance(float subTicks, out bool running)
        {
            if (!(Length > 0f))
            {
                running = false;
                return this;
            }
            float delta = subTicks > 0f && RatePerTick > 0f ? subTicks * RatePerTick : 0f;
            float pos = Position + delta;
            running = pos < Length - TimeEps;
            if (delta == 0f) return this;
            bool inFirst = pos >= ZoneStart - TimeEps && pos <= ZoneEnd + TimeEps;
            var advanced = new RhythmScaleState(pos, ZoneStart, ZoneEnd, Length, inFirst, Loaded, Rounds, Streak, Reversed, RatePerTick);
            if (!HasSecond) return advanced;
            bool inSecond = pos >= SecondStart - TimeEps && pos <= SecondEnd + TimeEps;
            return advanced.WithSecond(Slot, SecondSlot, SecondStart, SecondEnd, inSecond);
        }

        /// <summary>For a mark that only says "a press counts now": touching zones as one, apart ones in turn.</summary>
        public RhythmScaleState AsOneZone()
        {
            if (!HasSecond) return this;
            bool secondFirst = SecondStart < ZoneStart;
            float from = secondFirst ? SecondStart : ZoneStart, fromEnd = secondFirst ? SecondEnd : ZoneEnd;
            float to = secondFirst ? ZoneStart : SecondStart, toEnd = secondFirst ? ZoneEnd : SecondEnd;
            if (to > fromEnd)
            {
                bool later = Position > fromEnd;
                return new RhythmScaleState(Position, later ? to : from, later ? toEnd : fromEnd, Length, InZone || InSecond, Loaded, Rounds, Streak, Reversed, RatePerTick);
            }
            return new RhythmScaleState(Position, from, toEnd > fromEnd ? toEnd : fromEnd, Length, InZone || InSecond, Loaded, Rounds, Streak, Reversed, RatePerTick);
        }

        /// <summary>A scale with a needle on it.</summary>
        public static bool TryGet(Unit unit, out RhythmScaleState state, float subTicks = 0f) => TryFind(unit, out state, out bool running, subTicks) && running;

        /// <summary>The scale of this hero, at rest too: then only the length, the rounds and the streak mean anything.</summary>
        public static bool TryFind(Unit unit, out RhythmScaleState state, out bool running, float subTicks = 0f)
        {
            if (unit != null)
                foreach (var ability in unit.abilities)
                    if (ability is IRhythmScale scale)
                    {
                        running = scale.TryGetRhythmScale(unit, out state);
                        if (running && subTicks > 0f)
                            state = state.Advance(subTicks, out running);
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

        /// <summary>Checks whether pressing <paramref name="pressed"/> consumes the running rhythm scale at <paramref name="subTicks"/>.</summary>
        public static bool TryMatchPress(Unit unit, Ability pressed, float subTicks, out RhythmScaleState state, out Ability matchedSlot, out bool inZone)
        {
            if (unit != null && pressed != null)
            {
                foreach (var ability in unit.abilities)
                {
                    if (ability is IRhythmScale scale)
                    {
                        bool running = scale.TryGetRhythmScale(unit, out state);
                        if (!running) break;
                        if (subTicks > 0f)
                        {
                            state = state.Advance(subTicks, out running);
                            if (!running) break;
                        }
                        if (scale.TryMatchScalePress(unit, pressed, in state, out matchedSlot, out inZone))
                            return true;
                        break;
                    }
                }
            }
            state = default;
            matchedSlot = null;
            inZone = false;
            return false;
        }
    }
}
