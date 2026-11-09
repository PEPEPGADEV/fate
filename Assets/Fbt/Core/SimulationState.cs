using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    // Full world state as bytes: the server sends it, a client mirror restores it.
    public sealed partial class Simulation
    {
        public void WriteState(BinaryWriter w)
        {
            w.Write(Tick);
            w.Write(wtf);
            w.Write(units.Count);
            foreach (var u in units)
            {
                w.Write(u.Team);
                w.Write(u.Loadout ?? "");
                w.Write(u.MaxHealth);
            }
            foreach (var u in units)
            {
                Write(w, u.Position);
                w.Write(u.Health);
                w.Write(u.MoveSpeed);
                w.Write(u.TimeScale);
                Write(w, u.Facing);
                Write(w, u.FacingGoal);
                w.Write(u.TurnRate);
                w.Write(u.BaseAgility);
                w.Write(u.LockRemaining);
                w.Write(u.LastCastAbility);
                w.Write(u.LastCastTick);
                w.Write(u.LastExecuteAbility);
                w.Write(u.LastExecuteTick);
                w.Write(u.LastDashAbility);
                w.Write((byte)u.LastDashEnd);
                w.Write(u.LastDashEndTick);
                w.Write(u.LastParriedTick);
                w.Write(u.LastBlinkTick);
                Write(w, u.LastBlinkFrom);
                // The mirror predicts the own unit's hits with the same rewind, so it needs the same history.
                w.Write(u.ViewLag);
                foreach (var p in u.history) Write(w, p);

                w.Write(u.Knockback != null);
                if (u.Knockback is KnockbackState k)
                {
                    Write(w, k.Start);
                    Write(w, k.End);
                    w.Write(k.Duration);
                    w.Write(k.ClockOwnerId);
                    w.Write(k.Elapsed);
                }

                w.Write(u.MoveTarget.HasValue);
                if (u.MoveTarget is Vector2 goal) Write(w, goal);

                w.Write(u.Casting == null ? -1 : u.abilities.IndexOf(u.Casting));
                w.Write(u.CastRemaining);
                Write(w, u.CastTarget.Point);
                w.Write(u.CastTarget.Unit?.Id ?? -1);

                w.Write(u.abilities.Count);
                foreach (var a in u.abilities) w.Write(a.CooldownRemaining);

                w.Write(u.Dash != null);
                if (u.Dash != null)
                {
                    var d = u.Dash;
                    Write(w, d.Destination);
                    w.Write(d.Speed);
                    w.Write(d.AbilityIndex);
                    var p = d.Params;
                    w.Write(p.Duration);
                    w.Write(p.HitRadius);
                    w.Write(p.ForwardRadius);
                    w.Write(p.FrontOnly);
                    w.Write(p.CollisionRadius);
                    w.Write(p.Level);
                    w.Write(p.StopOnHit);
                    w.Write(d.Elapsed);
                    w.Write(d.Parried);
                    w.Write(d.IgnoreId);
                    w.Write(u.Dash.hitIds.Count);
                    foreach (var id in u.Dash.hitIds) w.Write(id);
                }

                w.Write(u.modifiers.Count);
                foreach (var m in u.modifiers)
                {
                    w.Write(ModifierTypes.IdOf(m));
                    w.Write(m.Caster?.Id ?? -1);
                    w.Write(m.Remaining);
                    m.Write(w);
                }
            }

            w.Write(nextProjectileId);
            w.Write(projectiles.Count);
            foreach (var p in projectiles)
            {
                w.Write(p.Id);
                w.Write(p.SourceId);
                w.Write(p.AbilityIndex);
                Write(w, p.Position);
                Write(w, p.Direction);
                w.Write(p.Speed);
                w.Write(p.Distance);
                w.Write(p.Duration);
                w.Write(p.Traveled);
                w.Write(p.Elapsed);
                w.Write(p.SlowAfter);
                w.Write(p.SlowSpeed);
            }
        }

        // Validates every count and index: the bytes come over the network.
        public void ReadState(BinaryReader r)
        {
            Tick = r.ReadInt64();
            wtf = r.ReadBoolean();
            int count = r.ReadInt32();
            if (count < units.Count || count > 4096) throw new InvalidDataException($"Bad unit count {count}.");
            for (int i = 0; i < count; i++)
            {
                int team = r.ReadInt32();
                string loadout = r.ReadString();
                float maxHealth = r.ReadSingle();
                if (i >= units.Count) Spawn(team, default, maxHealth, 0f, loadout.Length == 0 ? null : loadout);
            }
            foreach (var u in units)
            {
                u.Position = ReadVector(r);
                u.Health = r.ReadSingle();
                u.MoveSpeed = r.ReadSingle();
                u.TimeScale = r.ReadSingle();
                u.Facing = ReadDirection(r);
                u.FacingGoal = ReadDirection(r);
                u.TurnRate = r.ReadSingle();
                u.BaseAgility = r.ReadSingle();
                u.LockRemaining = r.ReadSingle();
                u.LastCastAbility = ReadAbilityIndex(r, u);
                u.LastCastTick = r.ReadInt64();
                u.LastExecuteAbility = ReadAbilityIndex(r, u);
                u.LastExecuteTick = r.ReadInt64();
                u.LastDashAbility = ReadAbilityIndex(r, u);
                byte dashEnd = r.ReadByte();
                u.LastDashEnd = dashEnd <= (byte)DashEnd.Interrupted ? (DashEnd)dashEnd : throw new InvalidDataException("Bad dash end.");
                u.LastDashEndTick = r.ReadInt64();
                u.LastParriedTick = r.ReadInt64();
                u.LastBlinkTick = r.ReadInt64();
                u.LastBlinkFrom = ReadVector(r);
                float lag = r.ReadSingle();
                u.ViewLag = lag >= 0f && lag <= MaxRewindTicks ? lag : throw new InvalidDataException("Bad view lag.");
                for (int i = 0; i < u.history.Length; i++)
                    u.history[i] = ReadVector(r) is var p && IsFinite(p) ? p : throw new InvalidDataException("Bad position history.");

                u.Knockback = null;
                if (r.ReadBoolean())
                {
                    var start = ReadVector(r);
                    var end = ReadVector(r);
                    float duration = r.ReadSingle();
                    int owner = r.ReadInt32();
                    float elapsed = r.ReadSingle();
                    if (!(duration > 0f) || float.IsInfinity(duration) || GetUnit(owner) == null) throw new InvalidDataException("Bad knockback.");
                    u.Knockback = new KnockbackState(start, end, duration, owner, elapsed);
                }

                u.MoveTarget = r.ReadBoolean() ? ReadVector(r) : (Vector2?)null;

                int casting = r.ReadInt32();
                u.CastRemaining = r.ReadSingle();
                var castPoint = ReadVector(r);
                u.CastTarget = new CastTarget(castPoint, GetUnit(r.ReadInt32()));
                u.Casting = casting < 0 ? null : u.abilities[CheckIndex(casting, u.abilities.Count)];

                CheckCount(r.ReadInt32(), u.abilities.Count);
                foreach (var a in u.abilities) a.CooldownRemaining = r.ReadSingle();

                u.Dash = null;
                if (r.ReadBoolean())
                {
                    var destination = ReadVector(r);
                    float speed = r.ReadSingle();
                    int ability = ReadAbilityIndex(r, u);
                    var p = new DashParams
                    {
                        Duration = r.ReadSingle(), HitRadius = r.ReadSingle(), ForwardRadius = r.ReadSingle(), FrontOnly = r.ReadBoolean(),
                        CollisionRadius = r.ReadSingle(), Level = r.ReadInt32(), StopOnHit = r.ReadBoolean(),
                    };
                    if (!IsFinite(destination) || !(speed > 0f) || float.IsNaN(p.Duration) || p.Level < 0 || p.Level > 6)
                        throw new InvalidDataException("Bad dash.");
                    var dash = new DashState(destination, speed, ability, p) { Elapsed = r.ReadSingle(), Parried = r.ReadBoolean() };
                    int ignore = r.ReadInt32();
                    dash.IgnoreId = ignore == -1 || GetUnit(ignore) != null ? ignore : throw new InvalidDataException("Bad dash ignore.");
                    int hits = CheckCount(r.ReadInt32(), -1);
                    for (int i = 0; i < hits; i++) dash.hitIds.Add(r.ReadInt32());
                    u.Dash = dash;
                }

                u.modifiers.Clear();
                int modifiers = CheckCount(r.ReadInt32(), -1);
                for (int i = 0; i < modifiers; i++)
                {
                    var m = ModifierTypes.Create(r.ReadInt32());
                    m.Parent = u;
                    m.Caster = GetUnit(r.ReadInt32());
                    m.Remaining = r.ReadSingle();
                    m.Read(r);
                    u.modifiers.Add(m);
                }
            }

            nextProjectileId = r.ReadInt32();
            projectiles.Clear();
            int projectileCount = CheckCount(r.ReadInt32(), -1);
            for (int i = 0; i < projectileCount; i++)
            {
                var p = new Projectile { Id = r.ReadInt32() };
                var source = GetUnit(r.ReadInt32()) ?? throw new InvalidDataException("Bad projectile source.");
                p.SourceId = source.Id;
                p.AbilityIndex = ReadAbilityIndex(r, source);
                p.Position = ReadVector(r);
                p.Direction = ReadDirection(r);
                p.Speed = r.ReadSingle();
                p.Distance = r.ReadSingle();
                p.Duration = r.ReadSingle();
                p.Traveled = r.ReadSingle();
                p.Elapsed = r.ReadSingle();
                p.SlowAfter = r.ReadSingle();
                p.SlowSpeed = r.ReadSingle();
                if (!IsFinite(p.Position) || !(p.Speed >= 0f) || !(p.Distance >= 0f) || !(p.Duration >= 0f) || float.IsNaN(p.Traveled)
                    || float.IsNaN(p.Elapsed) || float.IsNaN(p.SlowAfter) || float.IsNaN(p.SlowSpeed) || p.Id >= nextProjectileId)
                    throw new InvalidDataException("Bad projectile.");
                projectiles.Add(p);
            }
        }

        static void Write(BinaryWriter w, Vector2 v)
        {
            w.Write(v.X);
            w.Write(v.Y);
        }

        static Vector2 ReadVector(BinaryReader r) => new Vector2(r.ReadSingle(), r.ReadSingle());

        static Vector2 ReadDirection(BinaryReader r)
        {
            var v = ReadVector(r);
            return IsFinite(v) && v.LengthSquared() > 1e-6f ? Vector2.Normalize(v) : throw new InvalidDataException("Bad direction.");
        }

        static int ReadAbilityIndex(BinaryReader r, Unit u)
        {
            int index = r.ReadInt32();
            return index == -1 ? -1 : CheckIndex(index, u.abilities.Count);
        }

        static int CheckIndex(int index, int count) =>
            index >= 0 && index < count ? index : throw new InvalidDataException($"Bad index {index}.");

        // expected < 0: any count up to a sane limit.
        static int CheckCount(int count, int expected)
        {
            if (count < 0 || count > 4096 || (expected >= 0 && count != expected))
                throw new InvalidDataException($"Bad count {count}.");
            return count;
        }
    }
}
