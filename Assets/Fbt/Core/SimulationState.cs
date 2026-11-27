using System.Collections.Generic;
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
                // Created by ChatGPT/Codex.
                w.Write(u.CastTarget.Angle);

                w.Write(u.abilities.Count);
                foreach (var a in u.abilities) w.Write(a.CooldownRemaining);
                // Created by ChatGPT/Codex: replay book swaps and queued toggles with the same state.
                if (IkkiR.Of(u) is IkkiR book) { w.Write(book.Open); w.Write(book.QueuedToggles); }
                // Created by ChatGPT/Codex: passive proc events do not replace cast events.
                if (IkkiD.Of(u) is IkkiD passive) w.Write(passive.LastProcTick);
                // Created by ChatGPT/Codex: sequence stages, cast slows, buffered orders and surviving delayed hits.
                IkkiT.Of(u)?.Write(w);
                // Created by ChatGPT/Codex: F-F phases and effect events survive prediction replay.
                IkkiFF.Of(u)?.Write(w);
                // Created by ChatGPT/Codex: Zenitsu's reserve and pending marks travel with the loadout.
                ZenitsuD.Of(u)?.Write(w);
                // Created by ChatGPT/Codex: E's drag, paired flight and presentation events.
                ZenitsuE.Of(u)?.Write(w);
                // Created by ChatGPT/Codex: F's recorded route, release timer and presentation events.
                ZenitsuF.Of(u)?.Write(w);
                // Created by ChatGPT/Codex: R's launch, circle, windup and vertical ownership.
                ZenitsuR.Of(u)?.Write(w);
                // Created by ChatGPT/Codex: T retains the target, charge, phases and events.
                ZenitsuT.Of(u)?.Write(w);
                // Created by ChatGPT/Codex: combo clocks, route, random stream and view events.
                ZenitsuCombo.Of(u)?.Write(w);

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
                    // Created by ChatGPT/Codex: repeated route hits resume at the same leg after correction.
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
                    // Created by ChatGPT/Codex: resume W at its current waypoint after reconciliation.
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
            wtf = r.ReadBoolean();
            // Created by ChatGPT/Codex: network ids and attack clocks are validated before use.
            nextAttackId = r.ReadInt32();
            if (nextAttackId < 1) throw new InvalidDataException("Bad attack sequence.");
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
                u.LastDashEnd = dashEnd <= (byte)DashEnd.Parried ? (DashEnd)dashEnd : throw new InvalidDataException("Bad dash end.");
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
                var castUnit = GetUnit(r.ReadInt32());
                // Created by ChatGPT/Codex: snapshots cross the same finite-angle boundary as orders.
                float castAngle = r.ReadSingle();
                if (!float.IsFinite(castAngle)) throw new InvalidDataException("Bad cast angle.");
                u.CastTarget = new CastTarget(castPoint, castUnit, castAngle);
                u.Casting = casting < 0 ? null : u.abilities[CheckIndex(casting, u.abilities.Count)];

                CheckCount(r.ReadInt32(), u.abilities.Count);
                foreach (var a in u.abilities) a.CooldownRemaining = r.ReadSingle();
                // Created by ChatGPT/Codex: reject invalid queued counts from a snapshot.
                if (IkkiR.Of(u) is IkkiR book)
                {
                    book.Open = r.ReadBoolean();
                    book.QueuedToggles = r.ReadByte();
                    if (book.QueuedToggles > 2) throw new InvalidDataException("Bad book toggle queue.");
                }
                // Created by ChatGPT/Codex.
                if (IkkiD.Of(u) is IkkiD passive)
                {
                    passive.LastProcTick = r.ReadInt64();
                    if (passive.LastProcTick < -1 || passive.LastProcTick > Tick) throw new InvalidDataException("Bad passive proc tick.");
                }
                // Created by ChatGPT/Codex.
                IkkiT.Of(u)?.Read(r, this, u);
                // Created by ChatGPT/Codex.
                IkkiFF.Of(u)?.Read(r, this, u);
                // Created by ChatGPT/Codex.
                ZenitsuD.Of(u)?.Read(r, this, u);
                // Created by ChatGPT/Codex.
                ZenitsuE.Of(u)?.Read(r, this, u);
                // Created by ChatGPT/Codex.
                ZenitsuF.Of(u)?.Read(r, this, u);
                // Created by ChatGPT/Codex.
                ZenitsuR.Of(u)?.Read(r, this, u);
                // Created by ChatGPT/Codex.
                ZenitsuT.Of(u)?.Read(r, this, u);
                // Created by ChatGPT/Codex.
                ZenitsuCombo.Of(u)?.Read(r, this);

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
                        NoUnitHits = r.ReadBoolean(), KeepFacing = r.ReadBoolean(),
                    };
                    // Created by ChatGPT/Codex.
                    p.HitPerPathSegment = r.ReadBoolean();
                    int hitSegment = p.HitPerPathSegment ? r.ReadInt32() : -1;
                    if (p.HitPerPathSegment && (ability < 0 || !(u.abilities[ability] is ZenitsuT tRoute) || tRoute.Stage != ThunderDanceStage.Passes))
                        throw new InvalidDataException("Repeated hits without a T route.");
                    p.AccelerationDuration = r.ReadSingle(); p.AccelerationStart = r.ReadSingle();
                    if (!IsFinite(destination) || !(speed > 0f) || float.IsNaN(p.Duration) || p.Level < 0 || p.Level > 6
                        || !(p.AccelerationDuration >= 0f) || float.IsInfinity(p.AccelerationDuration)
                        || !(p.AccelerationStart >= 0f && p.AccelerationStart <= 1f))
                        throw new InvalidDataException("Bad dash.");
                    var dash = new DashState(destination, speed, ability, p) { Elapsed = r.ReadSingle(), HitSegmentIndex = hitSegment };
                    dash.Clock = AttackClock.Read(r, this, nextAttackId);
                    dash.Parried = r.ReadBoolean();
                    int ignore = r.ReadInt32();
                    dash.IgnoreId = ignore == -1 || GetUnit(ignore) != null ? ignore : throw new InvalidDataException("Bad dash ignore.");
                    int hits = CheckCount(r.ReadInt32(), -1);
                    for (int i = 0; i < hits; i++) dash.hitIds.Add(r.ReadInt32());
                    // Created by ChatGPT/Codex.
                    if (ability >= 0 && (u.abilities[ability] is ZenitsuW || u.abilities[ability] is ZenitsuF
                        || u.abilities[ability] is ZenitsuR launch && launch.Stage == ThunderLaunchStage.Circle
                        || u.abilities[ability] is ZenitsuT dance && dance.Routed))
                    {
                        int pointCount = r.ReadInt32(), index = r.ReadInt32();
                        var facing = ReadVector(r);
                        int maxPoints = u.abilities[ability] is ZenitsuW zigzag ? zigzag.MaxJumps
                            : u.abilities[ability] is ZenitsuF route ? route.MaxSegments
                            : u.abilities[ability] is ZenitsuT t ? t.MaxRoutePoints : ZenitsuR.CirclePoints;
                        if (pointCount < 1 || pointCount > maxPoints || index < 0 || index >= pointCount || !IsFinite(facing))
                            throw new InvalidDataException("Bad W route.");
                        dash.Waypoints = new Vector2[pointCount];
                        // Created by ChatGPT/Codex: a contact history cannot refer to a future route leg.
                        if (p.HitPerPathSegment && (hitSegment < -1 || hitSegment > index))
                            throw new InvalidDataException("Bad dash hit segment.");
                        dash.WaypointIndex = index;
                        dash.RouteEndFacing = facing;
                        dash.Segments = new List<DashSegment>();
                        for (int i = 0; i < pointCount; i++)
                        {
                            var point = ReadVector(r);
                            dash.Waypoints[i] = IsFinite(point) ? point : throw new InvalidDataException("Bad W waypoint.");
                        }
                        if (dash.Waypoints[index] != destination) throw new InvalidDataException("Bad W destination.");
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
                    m.Remaining = r.ReadSingle();
                    m.Read(r);
                    u.modifiers.Add(m);
                }
                // Created by ChatGPT/Codex: reject phantom F-F windups/protection without the matching dash.
                IkkiFF.Of(u)?.ValidateState(u);
                // Created by ChatGPT/Codex.
                ZenitsuD.Of(u)?.ValidateDash(u);
                // Created by ChatGPT/Codex.
                ZenitsuE.Of(u)?.ValidateState(u);
                // Created by ChatGPT/Codex.
                ZenitsuF.Of(u)?.ValidateState(u);
                // Created by ChatGPT/Codex.
                ZenitsuR.Of(u)?.ValidateState(u);
                // Created by ChatGPT/Codex.
                ZenitsuT.Of(u)?.ValidateState(u);
                // Created by ChatGPT/Codex.
                ZenitsuCombo.Of(u)?.ValidateState(u);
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
                p.Clock = AttackClock.Read(r, this, nextAttackId);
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
