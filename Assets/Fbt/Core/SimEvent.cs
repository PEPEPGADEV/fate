using System.Numerics;

namespace Fbt.Core
{
    public enum SimEventKind : byte
    {
        CastStart,
        CastExecute,
        DashEnd,
        Parry,
        Blink,
        DefenseBlocked,
        DefenseParried,
        DefensePierced,
        ItemUse,
        RelicAcquired,
        ItemEffect,
        HeroKilled,
        CastCancel,
        AttackClash,
        DashHit,
        AbilityCue,
        FakeHeroKilled,
        PropShocked,
        ItemBroken,
        GoldTransferred,
        ItemTransferred,
        ItemCombined,
        DuelCue,
        PepsimanCue,
        MansionCue,
        AngraCue,
    }

    /// <summary>
    /// Recent gameplay event retained in snapshots for <see cref="Simulation.EventRetentionTicks"/> ticks so
    /// 30 Hz snapshot cadence, skipped frames and packet loss bursts never drop rapid casts, parries or blinks.
    /// </summary>
    public readonly struct SimEvent
    {
        public readonly uint Id;
        public readonly long Tick;
        public readonly int UnitId;
        public readonly SimEventKind Kind;
        public readonly int AbilityIndex;
        public readonly DashEnd DashEnd;
        public readonly Vector2 Position;
        public readonly int SecondaryId;

        internal SimEvent(uint id, long tick, int unitId, SimEventKind kind, int abilityIndex = -1, DashEnd dashEnd = default, Vector2 position = default, int secondaryId = -1)
        {
            Id = id;
            Tick = tick;
            UnitId = unitId;
            Kind = kind;
            AbilityIndex = abilityIndex;
            DashEnd = dashEnd;
            Position = position;
            SecondaryId = secondaryId;
        }
    }
}
