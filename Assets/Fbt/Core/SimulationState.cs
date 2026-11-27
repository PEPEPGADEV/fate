using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    // Full world state as bytes: the server sends it, a client mirror restores it.
    public sealed partial class Simulation
    {
        const byte EvCast = 1 << 0;
        const byte EvExecute = 1 << 1;
        const byte EvDashEnd = 1 << 2;
        const byte EvParry = 1 << 3;
        const byte EvBlink = 1 << 4;

        // Wire history modes: 0 = omitted (client fills from RemoteInterpolation), 1 = stationary (all == Position), 2 = full ring.
        const byte HistoryOmitted = 0;
        const byte HistoryStationary = 1;
        const byte HistoryFull = 2;

        /// <param name="includeHistory">False on network snapshots (saves 112 B/unit; client hydrates from RemoteInterpolation).</param>
        public void WriteState(BinaryWriter w, bool includeHistory = true)
        {
            w.Write(Tick);
            w.Write(wtf);
            // Created by ChatGPT/Codex: preserve moving-attack creation order across snapshots.
            w.Write(nextAttackId);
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

                byte evMask = 0;
                if (u.LastCastTick >= 0) evMask |= EvCast;
                if (u.LastExecuteTick >= 0) evMask |= EvExecute;
                if (u.LastDashEndTick >= 0) evMask |= EvDashEnd;
                if (u.LastParriedTick >= 0) evMask |= EvParry;
                if (u.LastBlinkTick >= 0) evMask |= EvBlink;
                w.Write(evMask);
                if ((evMask & EvCast) != 0) { w.Write((sbyte)u.LastCastAbility); w.Write(u.LastCastTick); }
                if ((evMask & EvExecute) != 0) { w.Write((sbyte)u.LastExecuteAbility); w.Write(u.LastExecuteTick); }
                if ((evMask & EvDashEnd) != 0) { w.Write((sbyte)u.LastDashAbility); w.Write((byte)u.LastDashEnd); w.Write(u.LastDashEndTick); }
                if ((evMask & EvParry) != 0) w.Write(u.LastParriedTick);
                if ((evMask & EvBlink) != 0) { w.Write(u.LastBlinkTick); Write(w, u.LastBlinkFrom); }

                w.Write(u.ViewLag);
                if (!includeHistory) w.Write(HistoryOmitted);
                else if (IsHistoryStationary(u)) w.Write(HistoryStationary);
                else
                {
                    w.Write(HistoryFull);
                    foreach (var p in u.history) Write(w, p);
                }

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
                if (u.MoveTarget is Vector2 goal)
                {
                    Write(w, goal);
                    w.Write((byte)u.moveWaypoints.Count);
                    for (int i = 0; i < u.moveWaypoints.Count; i++) Write(w, u.moveWaypoints[i]);
                }

                int casting = u.Casting == null ? -1 : u.abilities.IndexOf(u.Casting);
                w.Write((sbyte)casting);
                if (casting >= 0)
                {
                    w.Write(u.CastRemaining);
                    Write(w, u.CastTarget.Point);
                    w.Write(u.CastTarget.Unit?.Id ?? -1);
                    w.Write(u.CastTarget.Angle);
                }

                w.Write((byte)u.abilities.Count);
                uint cdMask = 0;
                uint stateMask = 0;
                for (int i = 0; i < u.abilities.Count; i++)
                {
                    if (u.abilities[i].CooldownRemaining > 0f) cdMask |= 1u << i;
                    if (u.abilities[i].HasSnapshotState) stateMask |= 1u << i;
                }
                w.Write(cdMask);
                for (int i = 0; i < u.abilities.Count; i++)
                    if ((cdMask & (1u << i)) != 0) w.Write(u.abilities[i].CooldownRemaining);
                w.Write(stateMask);
                for (int i = 0; i < u.abilities.Count; i++)
                    if ((stateMask & (1u << i)) != 0) u.abilities[i].WriteState(w);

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
                    w.Write(p.NoUnitHits);
                    w.Write(p.KeepFacing);
                    w.Write(p.HitPerPathSegment);
                    if (p.HitPerPathSegment) w.Write(d.HitSegmentIndex);
                    w.Write(p.AccelerationDuration);
                    w.Write(p.AccelerationStart);
                    w.Write(d.Elapsed);
                    d.Clock.Write(w);
                    w.Write(d.Parried);
                    w.Write(d.IgnoreId);
                    w.Write(u.Dash.hitIds.Count);
                    foreach (var id in u.Dash.hitIds) w.Write(id);
                    w.Write(d.Waypoints != null);
                    if (d.Waypoints != null)
                    {
                        w.Write(d.Waypoints.Length);
                        w.Write(d.WaypointIndex);
                        Write(w, d.RouteEndFacing);
                        foreach (var point in d.Waypoints) Write(w, point);
                    }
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

            w.Write(nextEventId);
            w.Write((byte)events.Count);
            for (int i = 0; i < events.Count; i++)
            {
                var ev = events[i];
                w.Write(ev.Id);
                w.Write((ushort)System.Math.Clamp(Tick - ev.Tick, 0, ushort.MaxValue));
                w.Write((ushort)ev.UnitId);
                w.Write((byte)ev.Kind);
                w.Write((sbyte)ev.AbilityIndex);
                if (ev.Kind == SimEventKind.DashEnd) w.Write((byte)ev.DashEnd);
                else if (ev.Kind == SimEventKind.Blink) Write(w, ev.Position);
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
                p.Clock.Write(w);
                w.Write(p.SlowAfter);
                w.Write(p.SlowSpeed);
            }
        }

        // Validates every count and index: the bytes come over the network.
        public void ReadState(BinaryReader r)
        {
            Tick = r.ReadInt64();
            if (Tick < 0) throw new InvalidDataException("Bad tick.");
            wtf = r.ReadBoolean();
            nextAttackId = r.ReadInt32();
            if (nextAttackId < 1) throw new InvalidDataException("Bad attack sequence.");
            int count = r.ReadInt32();
            if (count < units.Count || count > 4096) throw new InvalidDataException($"Bad unit count {count}.");
            for (int i = 0; i < count; i++)
            {
                int team = r.ReadInt32();
                string loadout = r.ReadString();
                float maxHealth = r.ReadSingle();
                if (!(maxHealth > 0f) || float.IsInfinity(maxHealth)) throw new InvalidDataException("Bad max health.");
                if (loadout.Length > 0 && Loadouts.HeroKey(loadout) == null && loadout != Loadouts.Proto)
                    throw new InvalidDataException($"Bad loadout {loadout}.");
                if (i >= units.Count) Spawn(team, default, maxHealth, 0f, loadout.Length == 0 ? null : loadout);
            }
            foreach (var u in units)
            {
                u.Position = ReadFiniteVector(r, "position");
                u.Health = ReadFiniteNonNegative(r, "health");
                u.MoveSpeed = ReadFiniteNonNegative(r, "move speed");
                float ts = r.ReadSingle();
                if (!(ts > 0f) || float.IsInfinity(ts)) throw new InvalidDataException("Bad time scale.");
                u.TimeScale = ts;
                u.Facing = ReadDirection(r);
                u.FacingGoal = ReadDirection(r);
                u.TurnRate = ReadFiniteNonNegative(r, "turn rate");
                u.BaseAgility = ReadFiniteNonNegative(r, "agility");
                u.LockRemaining = ReadFiniteNonNegative(r, "lock");

                byte evMask = r.ReadByte();
                if ((evMask & EvCast) != 0) { u.LastCastAbility = ReadAbilityIndexByte(r, u); u.LastCastTick = ReadEventTick(r); }
                else { u.LastCastAbility = -1; u.LastCastTick = -1; }
                if ((evMask & EvExecute) != 0) { u.LastExecuteAbility = ReadAbilityIndexByte(r, u); u.LastExecuteTick = ReadEventTick(r); }
                else { u.LastExecuteAbility = -1; u.LastExecuteTick = -1; }
                if ((evMask & EvDashEnd) != 0)
                {
                    u.LastDashAbility = ReadAbilityIndexByte(r, u);
                    byte dashEnd = r.ReadByte();
                    u.LastDashEnd = dashEnd <= (byte)DashEnd.Parried ? (DashEnd)dashEnd : throw new InvalidDataException("Bad dash end.");
                    u.LastDashEndTick = ReadEventTick(r);
                }
                else { u.LastDashAbility = -1; u.LastDashEnd = default; u.LastDashEndTick = -1; }
                u.LastParriedTick = (evMask & EvParry) != 0 ? ReadEventTick(r) : -1;
                if ((evMask & EvBlink) != 0) { u.LastBlinkTick = ReadEventTick(r); u.LastBlinkFrom = ReadFiniteVector(r, "blink origin"); }
                else { u.LastBlinkTick = -1; u.LastBlinkFrom = default; }

                float lag = r.ReadSingle();
                u.ViewLag = lag >= 0f && lag <= MaxRewindTicks ? lag : throw new InvalidDataException("Bad view lag.");
                byte historyMode = r.ReadByte();
                if (historyMode == HistoryFull)
                {
                    for (int i = 0; i < u.history.Length; i++) u.history[i] = ReadFiniteVector(r, "position history");
                }
                else if (historyMode == HistoryStationary)
                {
                    for (int i = 0; i < u.history.Length; i++) u.history[i] = u.Position;
                }
                else if (historyMode != HistoryOmitted)
                {
                    throw new InvalidDataException("Bad history mode.");
                }

                u.Knockback = null;
                if (r.ReadBoolean())
                {
                    var start = ReadFiniteVector(r, "knockback start");
                    var end = ReadFiniteVector(r, "knockback end");
                    float duration = r.ReadSingle();
                    int owner = r.ReadInt32();
                    float elapsed = ReadFiniteNonNegative(r, "knockback elapsed");
                    if (!(duration > 0f) || float.IsInfinity(duration) || GetUnit(owner) == null) throw new InvalidDataException("Bad knockback.");
                    u.Knockback = new KnockbackState(start, end, duration, owner, elapsed);
                }

                if (r.ReadBoolean())
                {
                    u.MoveTarget = ReadFiniteVector(r, "move target");
                    byte wpCount = r.ReadByte();
                    if (wpCount > MapNavGrid.MaxMoveWaypoints) throw new InvalidDataException("Bad move waypoint count.");
                    u.moveWaypoints.Clear();
                    for (int i = 0; i < wpCount; i++)
                        u.moveWaypoints.Add(ReadFiniteVector(r, "move waypoint"));
                }
                else
                {
                    u.MoveTarget = null;
                }

                int casting = r.ReadSByte();
                if (casting >= 0)
                {
                    u.Casting = u.abilities[CheckIndex(casting, u.abilities.Count)];
                    u.CastRemaining = ReadFiniteNonNegative(r, "cast remaining");
                    var castPoint = ReadFiniteVector(r, "cast point");
                    var castUnit = GetUnit(r.ReadInt32());
                    float castAngle = r.ReadSingle();
                    if (!float.IsFinite(castAngle)) throw new InvalidDataException("Bad cast angle.");
                    u.CastTarget = new CastTarget(castPoint, castUnit, castAngle);
                }
                else if (casting == -1)
                {
                    u.Casting = null;
                    u.CastRemaining = 0f;
                    u.CastTarget = default;
                }
                else throw new InvalidDataException("Bad casting index.");

                CheckCount(r.ReadByte(), u.abilities.Count);
                uint cdMask = r.ReadUInt32();
                for (int i = 0; i < u.abilities.Count; i++)
                    u.abilities[i].CooldownRemaining = (cdMask & (1u << i)) != 0 ? ReadFiniteNonNegative(r, "cooldown") : 0f;
                uint stateMask = r.ReadUInt32();
                for (int i = 0; i < u.abilities.Count; i++)
                {
                    if ((stateMask & (1u << i)) != 0) u.abilities[i].ReadState(r, this, u);
                    else u.abilities[i].ResetSnapshotState();
                }

                u.Dash = null;
                if (r.ReadBoolean())
                {
                    var destination = ReadFiniteVector(r, "dash destination");
                    float speed = r.ReadSingle();
                    int ability = ReadAbilityIndex(r, u);
                    var p = new DashParams
                    {
                        Duration = r.ReadSingle(), HitRadius = ReadFiniteNonNegative(r, "hit radius"),
                        ForwardRadius = r.ReadSingle(), FrontOnly = r.ReadBoolean(),
                        CollisionRadius = ReadFiniteNonNegative(r, "collision radius"), Level = r.ReadInt32(),
                        StopOnHit = r.ReadBoolean(), NoUnitHits = r.ReadBoolean(), KeepFacing = r.ReadBoolean(),
                    };
                    p.HitPerPathSegment = r.ReadBoolean();
                    int hitSegment = p.HitPerPathSegment ? r.ReadInt32() : -1;
                    p.AccelerationDuration = r.ReadSingle(); p.AccelerationStart = r.ReadSingle();
                    if (!(speed > 0f) || float.IsInfinity(speed) || float.IsNaN(p.Duration) || !(p.Duration >= 0f)
                        || !float.IsFinite(p.ForwardRadius) || p.Level < 0 || p.Level > 6
                        || !(p.AccelerationDuration >= 0f) || float.IsInfinity(p.AccelerationDuration)
                        || !(p.AccelerationStart >= 0f && p.AccelerationStart <= 1f))
                        throw new InvalidDataException("Bad dash.");
                    float elapsed = ReadFiniteNonNegative(r, "dash elapsed");
                    var dash = new DashState(destination, speed, ability, p) { Elapsed = elapsed, HitSegmentIndex = hitSegment };
                    dash.Clock = AttackClock.Read(r, this, nextAttackId);
                    dash.Parried = r.ReadBoolean();
                    int ignore = r.ReadInt32();
                    dash.IgnoreId = ignore == -1 || GetUnit(ignore) != null ? ignore : throw new InvalidDataException("Bad dash ignore.");
                    int hits = CheckCount(r.ReadInt32(), -1);
                    if (hits > units.Count) throw new InvalidDataException("Bad dash hit count.");
                    for (int i = 0; i < hits; i++)
                    {
                        int hitId = r.ReadInt32();
                        if (GetUnit(hitId) == null) throw new InvalidDataException("Bad dash hit target.");
                        dash.hitIds.Add(hitId);
                    }
                    if (r.ReadBoolean())
                    {
                        int pointCount = r.ReadInt32(), index = r.ReadInt32();
                        var facing = ReadFiniteVector(r, "route facing");
                        if (pointCount < 1 || pointCount > 64 || index < 0 || index >= pointCount)
                            throw new InvalidDataException("Bad dash route.");
                        if (p.HitPerPathSegment && (hitSegment < -1 || hitSegment > index))
                            throw new InvalidDataException("Bad dash hit segment.");
                        dash.Waypoints = new Vector2[pointCount];
                        dash.WaypointIndex = index;
                        dash.RouteEndFacing = facing;
                        dash.Segments = new List<DashSegment>();
                        for (int i = 0; i < pointCount; i++)
                            dash.Waypoints[i] = ReadFiniteVector(r, "dash waypoint");
                        if (dash.Waypoints[index] != destination) throw new InvalidDataException("Bad dash route destination.");
                    }
                    u.Dash = dash;
                }

                u.modifiers.Clear();
                int modifiers = CheckCount(r.ReadInt32(), -1);
                for (int i = 0; i < modifiers; i++)
                {
                    var m = ModifierTypes.Create(r.ReadInt32());
                    m.Parent = u;
                    m.Caster = GetUnit(r.ReadInt32());
                    m.Remaining = ReadFiniteNonNegative(r, "modifier remaining");
                    m.Read(r);
                    u.modifiers.Add(m);
                }
                for (int i = 0; i < u.abilities.Count; i++) u.abilities[i].ValidateSnapshotState(u);
            }

            nextEventId = r.ReadUInt32();
            if (nextEventId < 1) throw new InvalidDataException("Bad event sequence.");
            events.Clear();
            int eventCount = r.ReadByte();
            if (eventCount > MaxEvents) throw new InvalidDataException("Bad event count.");
            for (int i = 0; i < eventCount; i++)
            {
                uint id = r.ReadUInt32();
                long evTick = Tick - r.ReadUInt16();
                int unitId = r.ReadUInt16();
                byte kindByte = r.ReadByte();
                if (id < 1 || id >= nextEventId || evTick < 0 || unitId >= units.Count || kindByte > (byte)SimEventKind.Blink)
                    throw new InvalidDataException("Bad event.");
                var kind = (SimEventKind)kindByte;
                int ability = ReadAbilityIndexByte(r, units[unitId]);
                DashEnd dashEnd = default;
                Vector2 pos = default;
                if (kind == SimEventKind.DashEnd)
                {
                    byte de = r.ReadByte();
                    if (de > (byte)DashEnd.Parried) throw new InvalidDataException("Bad event dash end.");
                    dashEnd = (DashEnd)de;
                }
                else if (kind == SimEventKind.Blink) pos = ReadFiniteVector(r, "event blink");
                events.Add(new SimEvent(id, evTick, unitId, kind, ability, dashEnd, pos));
            }

            nextProjectileId = r.ReadInt32();
            if (nextProjectileId < 1) throw new InvalidDataException("Bad projectile sequence.");
            projectiles.Clear();
            int projectileCount = CheckCount(r.ReadInt32(), -1);
            for (int i = 0; i < projectileCount; i++)
            {
                var p = new Projectile { Id = r.ReadInt32() };
                var source = GetUnit(r.ReadInt32()) ?? throw new InvalidDataException("Bad projectile source.");
                p.SourceId = source.Id;
                p.AbilityIndex = ReadAbilityIndex(r, source);
                p.Position = ReadFiniteVector(r, "projectile position");
                p.Direction = ReadDirection(r);
                p.Speed = r.ReadSingle();
                p.Distance = r.ReadSingle();
                p.Duration = r.ReadSingle();
                p.Traveled = r.ReadSingle();
                p.Elapsed = r.ReadSingle();
                p.Clock = AttackClock.Read(r, this, nextAttackId);
                p.SlowAfter = r.ReadSingle();
                p.SlowSpeed = r.ReadSingle();
                if (!(p.Speed >= 0f) || float.IsInfinity(p.Speed) || !(p.Distance >= 0f) || float.IsInfinity(p.Distance)
                    || !(p.Duration >= 0f) || float.IsInfinity(p.Duration) || float.IsNaN(p.Traveled) || float.IsNaN(p.Elapsed)
                    || float.IsNaN(p.SlowAfter) || float.IsNaN(p.SlowSpeed) || p.Id >= nextProjectileId)
                    throw new InvalidDataException("Bad projectile.");
                projectiles.Add(p);
            }
        }

        /// <summary>Hydrates omitted unit position history on the client mirror from recorded server snapshots.</summary>
        internal void SyncHistoryFrom(RemoteInterpolation remote, int ownUnitId)
        {
            foreach (var u in units)
            {
                if (u.Id == ownUnitId)
                {
                    u.history[HistorySlot(Tick)] = u.Position;
                    continue;
                }
                for (int back = 0; back < HistoryLength; back++)
                {
                    long t = Tick - back;
                    u.history[HistorySlot(t)] = remote.SamplePositionAtTick(u.Id, t, out var p) ? p : u.Position;
                }
            }
        }

        static bool IsHistoryStationary(Unit u)
        {
            var pos = u.Position;
            for (int i = 0; i < u.history.Length; i++)
                if (u.history[i] != pos) return false;
            return true;
        }

        static void Write(BinaryWriter w, Vector2 v)
        {
            w.Write(v.X);
            w.Write(v.Y);
        }

        static Vector2 ReadVector(BinaryReader r) => new Vector2(r.ReadSingle(), r.ReadSingle());

        static Vector2 ReadFiniteVector(BinaryReader r, string name)
        {
            var v = ReadVector(r);
            return IsFinite(v) ? v : throw new InvalidDataException($"Bad {name}.");
        }

        static float ReadFiniteNonNegative(BinaryReader r, string name)
        {
            float v = r.ReadSingle();
            return v >= 0f && !float.IsInfinity(v) ? v : throw new InvalidDataException($"Bad {name}.");
        }

        long ReadEventTick(BinaryReader r)
        {
            long tick = r.ReadInt64();
            return tick >= -1 && tick <= Tick ? tick : throw new InvalidDataException("Bad event tick.");
        }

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

        static int ReadAbilityIndexByte(BinaryReader r, Unit u)
        {
            int index = r.ReadSByte();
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
