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

        /// <summary>
        /// Player input for one tick: the view lag of the frame (<see cref="InputFrame.ViewTick"/>), then its order.
        /// The view tick is client data: anything outside 0..MaxRewindTicks back is clamped.
        /// </summary>
        public bool Apply(Unit unit, InputFrame frame)
        {
            // The order runs in the next step, so the lag is counted from that step's tick.
            double lag = Tick + 1 - frame.ViewTick;
            float viewLag = frame.ViewTick >= 0 && !double.IsInfinity(frame.ViewTick) ? (float)Math.Clamp(lag, 0, MaxRewindTicks) : 0f;
            unit.ViewLag = viewLag;
            if (GetMaster(unit) is Unit master)
            {
                master.ViewLag = viewLag;
                for (int i = 0; i < units.Count; i++)
                    if (units[i].OwnerUnitId == master.Id) units[i].ViewLag = viewLag;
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
            int slot = HistorySlot(Tick);
            for (int i = 0; i < units.Count; i++)
                units[i].history[slot] = units[i].Position;
        }
    }
}
