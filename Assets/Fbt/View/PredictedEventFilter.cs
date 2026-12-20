using System;
using System.Collections.Generic;
using Fbt.Core;

namespace Fbt.View
{
    /// <summary>
    /// Per-unit deduplicator for predicted non-sequence <see cref="SimEvent"/>s across the 0.5 s
    /// <see cref="Simulation.EventRetentionTicks"/> window and client/server reconciliation shifts.
    /// </summary>
    internal sealed class PredictedEventFilter
    {
        struct Seen
        {
            public uint Id;
            public long Tick;
            public SimEventKind Kind;
            public int Key;
        }

        const int MaxTracked = Simulation.MaxEvents;
        const int ShiftWindowTicks = 12;
        const int ParryShiftWindowTicks = 18; // 0.3 s at 60 Hz
        const int MaxRetentionAge = Simulation.EventRetentionTicks + ParryShiftWindowTicks;

        readonly List<Seen> tracked = new List<Seen>(16);
        ulong exactMask, matchedMask;
        long lastWorldTick = -1;

        internal static bool IsTracked(SimEventKind kind) => kind switch
        {
            SimEventKind.Parry or SimEventKind.Blink
            or SimEventKind.DefenseBlocked or SimEventKind.DefenseParried or SimEventKind.DefensePierced or SimEventKind.AttackClash
            or SimEventKind.ItemUse or SimEventKind.RelicAcquired or SimEventKind.ItemEffect or SimEventKind.ItemBroken
            or SimEventKind.DashHit or SimEventKind.AbilityCue or SimEventKind.PropShocked or SimEventKind.DuelCue or SimEventKind.PepsimanCue or SimEventKind.CastCancel => true,
            _ => false,
        };

        static int KeyOf(in SimEvent ev) => ev.Kind switch
        {
            SimEventKind.ItemUse or SimEventKind.RelicAcquired or SimEventKind.ItemBroken or SimEventKind.CastCancel => ev.AbilityIndex,
            SimEventKind.ItemEffect or SimEventKind.DashHit or SimEventKind.AbilityCue or SimEventKind.PropShocked or SimEventKind.DuelCue or SimEventKind.PepsimanCue => (ev.AbilityIndex << 16) ^ (ev.SecondaryId & 0xFFFF),
            _ => -1,
        };

        static int ShiftWindow(SimEventKind kind) =>
            kind == SimEventKind.Parry ? ParryShiftWindowTicks : ShiftWindowTicks;

        public void MarkSeen(IReadOnlyList<SimEvent> events, long worldTick, int unitId)
        {
            tracked.Clear();
            exactMask = matchedMask = 0;
            lastWorldTick = worldTick;
            for (int i = 0; i < events.Count; i++)
            {
                var ev = events[i];
                if (ev.UnitId != unitId || !IsTracked(ev.Kind)) continue;
                if (tracked.Count >= MaxTracked) tracked.RemoveAt(0);
                tracked.Add(new Seen { Id = ev.Id, Tick = ev.Tick, Kind = ev.Kind, Key = KeyOf(in ev) });
            }
        }

        public void BeginFrame(IReadOnlyList<SimEvent> events, long worldTick, int unitId)
        {
            if (lastWorldTick >= 0 && worldTick + Simulation.EventRetentionTicks < lastWorldTick)
                tracked.Clear();
            else
                for (int i = tracked.Count - 1; i >= 0; i--)
                    if (worldTick - tracked[i].Tick > MaxRetentionAge || tracked[i].Tick > worldTick + Simulation.EventRetentionTicks)
                        tracked.RemoveAt(i);
            lastWorldTick = worldTick;
            exactMask = matchedMask = 0;

            // Reserve exact (Id, Tick, Kind, Key) slots first so a reconciled sibling cannot steal them.
            for (int i = 0; i < events.Count; i++)
            {
                var ev = events[i];
                if (ev.UnitId != unitId || !IsTracked(ev.Kind)) continue;
                int key = KeyOf(in ev);
                for (int j = 0; j < tracked.Count; j++)
                {
                    ulong bit = 1UL << j;
                    if ((exactMask & bit) != 0) continue;
                    var s = tracked[j];
                    if (s.Id == ev.Id && s.Tick == ev.Tick && s.Kind == ev.Kind && s.Key == key)
                    {
                        exactMask |= bit;
                        break;
                    }
                }
            }
        }

        public bool TryConsume(in SimEvent ev)
        {
            int key = KeyOf(in ev);
            for (int j = 0; j < tracked.Count; j++)
            {
                ulong bit = 1UL << j;
                if ((matchedMask & bit) != 0) continue;
                var s = tracked[j];
                if (s.Id == ev.Id && s.Tick == ev.Tick && s.Kind == ev.Kind && s.Key == key)
                {
                    matchedMask |= bit;
                    return false;
                }
            }

            int window = ShiftWindow(ev.Kind);
            int bestIndex = -1;
            long bestDist = long.MaxValue;
            for (int j = 0; j < tracked.Count; j++)
            {
                ulong bit = 1UL << j;
                if ((matchedMask & bit) != 0 || (exactMask & bit) != 0) continue;
                var s = tracked[j];
                if (s.Kind != ev.Kind || s.Key != key) continue;
                long dist = Math.Abs(ev.Tick - s.Tick);
                if (dist <= window && dist < bestDist) { bestDist = dist; bestIndex = j; }
            }
            if (bestIndex >= 0)
            {
                matchedMask |= 1UL << bestIndex;
                var s = tracked[bestIndex];
                s.Id = ev.Id;
                s.Tick = ev.Tick;
                tracked[bestIndex] = s;
                return false;
            }

            if (tracked.Count >= MaxTracked) { tracked.RemoveAt(0); matchedMask >>= 1; exactMask >>= 1; }
            int idx = tracked.Count;
            tracked.Add(new Seen { Id = ev.Id, Tick = ev.Tick, Kind = ev.Kind, Key = key });
            matchedMask |= 1UL << idx;
            return true;
        }
    }
}
