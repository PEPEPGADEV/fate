using System;
using System.Numerics;

namespace Fbt.Core
{
    // Lag compensation. A player sees other units in the past (RemoteInterpolation), by the round trip plus the
    // interpolation delay. Their hits test targets where they saw them, up to MaxRewindTicks back; the attacker
    // itself, defenses and dash-dash clashes stay in the present.
    public sealed partial class Simulation
    {
        /// <summary>Furthest a hit looks back (0.2 s): covers a ~150 ms round trip; beyond it the shooter leads.</summary>
        public const int MaxRewindTicks = TickRate / 5;
        internal const int HistoryLength = MaxRewindTicks + 2;
        bool applyingInputFrame;
        /// <summary>Furthest back a timed press is judged (0.4 s): covers a ~300 ms round trip with its interpolation delay.</summary>
        public const int MaxPressLag = TickRate * 2 / 5;

        /// <summary>
        /// Player input for one tick. Under the unified server timeline, lag-compensation rewind is disabled
        /// (<see cref="Unit.ViewLag"/> stays 0) so all clients see identical authoritative hit geometry.
        /// Only <see cref="Unit.PressLag"/> remembers the frame the player pressed on, for skills that judge the moment of a press.
        /// </summary>
        public bool Apply(Unit unit, InputFrame frame)
        {
            int pressLag = frame.ViewTick >= 0 ? (int)Math.Clamp(Tick - frame.ViewTick, 0, MaxPressLag) : 0;
            unit.ViewLag = 0f;
            unit.PressLag = pressLag;
            Unit timingUnit = unit;
            if (Rounds.Duel.IsTriadFighting && unit.Kind == UnitKind.Hero
                && Rounds.Duel.GetTriadRole(unit) == TriadRole.Head
                && GetUnit(Rounds.Duel.DuelistOf(unit.Team)) is Unit triadDuelist)
            {
                triadDuelist.ViewLag = 0f;
                triadDuelist.PressLag = pressLag;
                timingUnit = triadDuelist;
            }
            if (pressLag > 0 && IsPressBeforeItsTime(timingUnit, frame.Order)) return false;
            if (GetMaster(unit) is Unit master)
            {
                master.ViewLag = 0f;
                for (int i = 0; i < units.Count; i++)
                    if (units[i].OwnerUnitId == master.Id) units[i].ViewLag = 0f;
            }
            if (Rounds.Duel.IsTriadFighting && GetTriadControlledMaster(unit) is Unit triadMaster)
            {
                triadMaster.ViewLag = 0f;
                for (int i = 0; i < units.Count; i++)
                    if (units[i].OwnerUnitId == triadMaster.Id) units[i].ViewLag = 0f;
            }
            try
            {
                applyingInputFrame = true;
                return Apply(unit, frame.Order);
            }
            finally
            {
                applyingInputFrame = false;
            }
        }

        static bool IsPressBeforeItsTime(Unit unit, Order order)
        {
            if (order.Kind != OrderKind.Cast || order.ForMaster || order.AbilityIndex < 0 || order.AbilityIndex >= unit.abilities.Count) return false;
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i] is IPressTiming timing && timing.IsPressBeforeItsTime(unit, unit.abilities[order.AbilityIndex])) return true;
            return false;
        }

        /// <summary>
        /// Where <paramref name="attacker"/>'s player saw <paramref name="target"/> at the current tick: its position
        /// <see cref="Unit.ViewLag"/> ticks ago, blended between ticks as RemoteInterpolation draws it.
        /// </summary>
        public Vector2 SeenPosition(Unit attacker, Unit target)
        {
            if (attacker == null || attacker == target || !(attacker.ViewLag > 0f)) return target.Position;
            double at = (applyingInputFrame ? Tick + 1 : Tick) - (double)attacker.ViewLag;
            long tick = (long)Math.Floor(at);
            return Vector2.Lerp(PositionAt(target, tick), PositionAt(target, tick + 1), (float)(at - tick));
        }

        // The current tick's slot is not written until the step ends: the live position stands for it.
        Vector2 PositionAt(Unit unit, long tick) => tick >= Tick ? unit.Position : unit.history[HistorySlot(tick)];

        static int HistorySlot(long tick) => (int)(((tick % HistoryLength) + HistoryLength) % HistoryLength);

        void RecordHistory()
        {
            bool anyRewindLag = false;
            for (int i = 0; i < units.Count; i++)
            {
                if (units[i].ViewLag > 0f) { anyRewindLag = true; break; }
            }
            if (!anyRewindLag) return;
            int slot = HistorySlot(Tick);
            for (int i = 0; i < units.Count; i++)
                units[i].history[slot] = units[i].Position;
        }
    }
}
