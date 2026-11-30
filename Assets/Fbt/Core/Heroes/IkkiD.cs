using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    public sealed class IkkiD : Ability
    {
        public const string Name = "ikki_d_passive";
        public float Radius { get; set; }
        public float SlowPercent { get; set; }
        public float SlowDuration { get; set; }
        public long LastProcTick { get; internal set; } = -1;
        public override bool IsPassive => true;
        internal override bool TicksCooldownWhileDead => true;
        internal override bool TicksOrdinaryCooldown => false;
        public override float RangeHint => Radius;
        public override bool CanUseInCurrentState(Simulation sim, Unit caster) => IsReady;

        public static IkkiD FromData() => new IkkiD
        {
            Radius = HeroData.Value(Name, "radius"), SlowPercent = HeroData.Value(Name, "slow_pct"),
            SlowDuration = HeroData.Value(Name, "slow_duration"), Cooldown = HeroData.Value(Name, "custom_cooldown"),
        };

        public static IkkiD Of(Unit unit)
        {
            if (unit == null) return null;
            var list = unit.Abilities;
            if (unit.Loadout == Loadouts.Ikki)
                return list.Count > 9 ? list[9] as IkkiD : null;
            if (unit.Loadout != null) return null;
            for (int i = 0; i < list.Count; i++)
                if (list[i] is IkkiD d) return d;
            return null;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }

        internal override bool HasSnapshotState => LastProcTick != -1;
        internal override void WriteState(System.IO.BinaryWriter w) => w.Write(LastProcTick);
        internal override void ReadState(System.IO.BinaryReader r, Simulation sim, Unit caster)
        {
            LastProcTick = r.ReadInt64();
            if (LastProcTick < -1 || LastProcTick > sim.Tick) throw new System.IO.InvalidDataException("Bad passive proc tick.");
        }
        internal override void ResetSnapshotState() => LastProcTick = -1;
    }

    public sealed partial class Simulation
    {
        int nextAttackId = 1;

        bool HasSlowedAttack(int owner)
        {
            foreach (var u in units) if (u.Dash?.Clock.SlowOwnerId == owner) return true;
            foreach (var p in projectiles) if (p.Clock.SlowOwnerId == owner) return true;
            return false;
        }

        void TrySlowAttack(AttackClock clock, int team, Vector2 position)
        {
            if (clock.SlowImmune || clock.SlowOwnerId >= 0) return;
            foreach (var u in units)
            {
                var d = IkkiD.Of(u);
                if (d == null || !u.IsAlive || u.ArePassivesDisabled || u.Team == team || !d.IsReady || clock.capturedBy.Contains(u.Id)
                    || Vector2.DistanceSquared(u.Position, position) > d.Radius * d.Radius || HasSlowedAttack(u.Id)) continue;
                clock.SlowOwnerId = u.Id;
                clock.capturedBy.Add(u.Id);
                clock.SlowRemaining = d.SlowDuration;
                clock.SlowFactor = 1f - d.SlowPercent / 100f;
                d.CooldownRemaining = Wtf ? 0f : d.Cooldown;
                d.LastProcTick = Tick;
                return;
            }
        }

        // Intrinsic passives survive death; their cooldowns and captured attack timers keep running.
        void StepPassiveCooldowns()
        {
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                float dt = TickDt * u.TimeScaleFor(TimeChannel.Cooldown);
                for (int a = 0; a < u.abilities.Count; a++)
                {
                    var ab = u.abilities[a];
                    if (ab.TicksCooldownWhileDead && ab.CooldownRemaining > 0f)
                        ab.CooldownRemaining = ab.CooldownRemaining - dt <= Epsilon ? 0f : ab.CooldownRemaining - dt;
                }
            }
        }

        // Lua's watched list is in creation order, including non-colliding utility attacks.
        readonly List<(AttackClock clock, int team, Vector2 position)> movingAttacks = new List<(AttackClock, int, Vector2)>();

        void CheckMovingAttacks()
        {
            movingAttacks.Clear();
            foreach (var u in units) if (u.Dash is DashState dash) movingAttacks.Add((dash.Clock, u.Team, u.Position));
            foreach (var p in projectiles) movingAttacks.Add((p.Clock, p.Team, p.Position));
            movingAttacks.Sort((a, b) => a.clock.Id.CompareTo(b.clock.Id));
            foreach (var attack in movingAttacks) TrySlowAttack(attack.clock, attack.team, attack.position);
        }
    }
}
