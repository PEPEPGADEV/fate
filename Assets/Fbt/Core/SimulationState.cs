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
        const byte EvTeleport = 1 << 5;
        const byte EvDamaged = 1 << 6;

        // Header flags byte (replaces standalone wtf bool): bit 0 = wtf mode, bit 1 = per-unit ViewLag & rewind history present.
        const byte HeaderWtf = 1 << 0;
        const byte HeaderHistory = 1 << 1;
        // Wire history modes when HeaderHistory is set: 1 = stationary (all == Position), 2 = full ring.
        const byte HistoryStationary = 1;
        const byte HistoryFull = 2;

        /// <param name="includeHistory">False on network snapshots (omits per-unit ViewLag + rewind history, saving 5–117 B/unit).</param>
        public void WriteState(BinaryWriter w, bool includeHistory = true)
        {
            w.Write(Tick);
            byte headerFlags = 0;
            if (wtf) headerFlags |= HeaderWtf;
            if (includeHistory) headerFlags |= HeaderHistory;
            w.Write(headerFlags);
            // Preserve moving-attack creation order across snapshots.
            w.Write(nextAttackId);
            Rounds.Write(w);
            w.Write(units.Count);
            foreach (var u in units)
            {
                w.Write((byte)u.Kind);
                w.Write(u.OwnerUnitId);
                w.Write(u.Team);
                w.Write(u.Loadout ?? "");
                w.Write(u.BaseMaxHealth);
            }
            foreach (var u in units)
                WriteUnitState(w, u, includeHistory);

            w.Write(nextEventId);
            w.Write((byte)events.Count);
            for (int i = 0; i < events.Count; i++)
            {
                var ev = events[i];
                w.Write(ev.Id);
                w.Write((ushort)System.Math.Clamp(Tick - ev.Tick, 0, ushort.MaxValue));
                w.Write((ushort)ev.UnitId);
                w.Write((byte)ev.Kind);
                if (ev.Kind == SimEventKind.PropShocked)
                {
                    w.Write(ev.AbilityIndex);
                    w.Write((short)ev.SecondaryId);
                    Write(w, ev.Position);
                    continue;
                }
                if (ev.Kind == SimEventKind.GoldTransferred || ev.Kind == SimEventKind.ItemTransferred)
                {
                    w.Write(ev.AbilityIndex);
                    w.Write((short)ev.SecondaryId);
                    continue;
                }
                if (ev.Kind == SimEventKind.DuelCue)
                {
                    w.Write((short)ev.SecondaryId);
                    Write(w, ev.Position);
                    continue;
                }
                w.Write((sbyte)ev.AbilityIndex);
                if (ev.Kind == SimEventKind.DashEnd) { w.Write((byte)ev.DashEnd); w.Write(ev.SecondaryId); }
                else if (ev.Kind == SimEventKind.Blink || ev.Kind == SimEventKind.Parry || ev.Kind == SimEventKind.ItemUse
                    || ev.Kind == SimEventKind.ItemBroken || ev.Kind == SimEventKind.ItemCombined
                    || ev.Kind == SimEventKind.DefensePierced || ev.Kind == SimEventKind.AttackClash) Write(w, ev.Position);
                else if (ev.Kind == SimEventKind.HeroKilled || ev.Kind == SimEventKind.FakeHeroKilled || ev.Kind == SimEventKind.DashHit) w.Write((short)ev.SecondaryId);
                else if (ev.Kind == SimEventKind.AbilityCue || ev.Kind == SimEventKind.ItemEffect) { w.Write((short)ev.SecondaryId); Write(w, ev.Position); }
                else if (ev.Kind == SimEventKind.CastStart || ev.Kind == SimEventKind.CastExecute) w.Write(ev.SecondaryId);
            }

            w.Write(Paused);
            w.Write((sbyte)PauseTeam);
            Dummy.Write(w);
            WriteDynamicProps(w);
            WriteDustTrueSightZones(w);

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
                var pr = p.Params;
                bool hasDamageScale = System.MathF.Abs(p.DamageScale - 1f) > 1e-5f;
                bool hasVariant = p.Variant != 0;
                bool hasExtra = pr.StopOnTerrain || pr.StopOnProps || pr.CanHitWards
                    || p.MapPropId >= 0 || p.BatBoostCount > 0 || p.HitEnemy || p.Ricocheted || p.PortalTeleported || hasDamageScale || hasVariant;
                bool combat = pr.HitUnits || pr.CollideWithAttacks || pr.Level != 0 || !pr.DieWithSource
                    || pr.BypassInvulnerability || p.Parried || p.TargetUnitId >= 0 || p.TurnRemaining > 0f
                    || p.SourceItem != ItemId.None || hasExtra;
                w.Write(combat);
                if (combat)
                {
                    w.Write((byte)p.SourceItem);
                    w.Write(p.Team);
                    w.Write(pr.Radius);
                    w.Write(pr.ForwardRadius);
                    w.Write(pr.CollisionRadius);
                    w.Write((byte)pr.Level);
                    byte flags = 0;
                    if (pr.FrontOnly) flags |= 1 << 0;
                    if (pr.CollideWithAttacks) flags |= 1 << 1;
                    if (pr.HitUnits) flags |= 1 << 2;
                    if (pr.DestroyOnHit) flags |= 1 << 3;
                    if (pr.DirectOnly) flags |= 1 << 4;
                    if (pr.DieWithSource) flags |= 1 << 5;
                    if (p.Parried) flags |= 1 << 6;
                    if (pr.BypassInvulnerability) flags |= 1 << 7;
                    w.Write(flags);
                    w.Write(pr.RehitDelay);
                    w.Write(p.SenderId);
                    w.Write(p.TargetUnitId);
                    bool turning = p.TurnRemaining > 0f;
                    w.Write(turning);
                    if (turning) { w.Write(p.TurnRateRad); w.Write(p.TurnRemaining); }
                    w.Write(hasExtra);
                    if (hasExtra)
                    {
                        byte exFlags = 0;
                        if (pr.StopOnTerrain) exFlags |= 1 << 0;
                        if (p.HitEnemy) exFlags |= 1 << 1;
                        if (p.Ricocheted) exFlags |= 1 << 2;
                        if (hasDamageScale) exFlags |= 1 << 3;
                        if (pr.CanHitWards) exFlags |= 1 << 4;
                        if (hasVariant) exFlags |= 1 << 5;
                        if (pr.StopOnProps) exFlags |= 1 << 6;
                        if (p.PortalTeleported) exFlags |= 1 << 7;
                        w.Write(exFlags);
                        w.Write(p.MapPropId);
                        w.Write(p.BatBoostCount);
                        if (hasDamageScale) w.Write(p.DamageScale);
                        if (hasVariant) w.Write(p.Variant);
                    }
                    w.Write(p.hitTimes.Count);
                    foreach (var kv in p.hitTimes) { w.Write(kv.Key); w.Write(kv.Value); }
                }
            }
        }

        // Validates every count and index: the bytes come over the network.
        public void ReadState(BinaryReader r)
        {
            try
            {
                ReadStateCore(r);
            }
            catch (EndOfStreamException ex)
            {
                throw new InvalidDataException("Truncated snapshot.", ex);
            }
        }

        void ReadStateCore(BinaryReader r)
        {
            Tick = r.ReadInt64();
            if (Tick < 0) throw new InvalidDataException("Bad tick.");
            byte headerFlags = r.ReadByte();
            if ((headerFlags & ~(HeaderWtf | HeaderHistory)) != 0) throw new InvalidDataException("Bad header flags.");
            wtf = (headerFlags & HeaderWtf) != 0;
            bool hasHistory = (headerFlags & HeaderHistory) != 0;
            nextAttackId = r.ReadInt32();
            if (nextAttackId < 1) throw new InvalidDataException("Bad attack sequence.");
            Rounds.Read(r);
            int count = r.ReadInt32();
            if (count < units.Count || count > 4096) throw new InvalidDataException($"Bad unit count {count}.");
            int oldCount = units.Count;
            for (int i = 0; i < count; i++)
            {
                byte kindByte = r.ReadByte();
                int ownerId = r.ReadInt32();
                int team = r.ReadInt32();
                string hint = i < units.Count ? units[i].Loadout : null;
                string normLoadout = ReadLoadout(r, hint);
                float maxHealth = r.ReadSingle();
                if (kindByte > (byte)UnitKind.Ward) throw new InvalidDataException("Bad unit kind.");
                if (!(maxHealth > 0f) || float.IsInfinity(maxHealth)) throw new InvalidDataException("Bad max health.");
                if (normLoadout != null && !Loadouts.IsKnownLoadout(normLoadout))
                    throw new InvalidDataException($"Bad loadout {normLoadout}.");
                var kind = (UnitKind)kindByte;
                if (i >= units.Count)
                {
                    var spawned = Spawn(team, default, maxHealth, 0f, normLoadout);
                    spawned.Kind = kind;
                    spawned.OwnerUnitId = ownerId;
                }
                else
                {
                    var existing = units[i];
                    if (existing.Team != team) throw new InvalidDataException("Bad unit team.");
                    existing.Kind = kind;
                    existing.OwnerUnitId = ownerId;
                    existing.BaseMaxHealth = maxHealth;
                    if (existing.Loadout != normLoadout)
                    {
                        existing.ClearAbilities();
                        existing.SetLoadout(normLoadout);
                        Loadouts.Apply(existing);
                    }
                }
            }
            RefreshCachedFlags();
            for (int i = 0; i < units.Count; i++)
            {
                int owner = units[i].OwnerUnitId;
                if (owner < -1 || owner >= units.Count || owner == i)
                    throw new InvalidDataException("Bad unit owner.");
            }
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (i >= oldCount) u.history[0] = new Vector2(float.NaN, float.NaN);
                ReadUnitState(r, u, hasHistory);
                if (i >= oldCount && float.IsNaN(u.history[0].X))
                    for (int h = 0; h < u.history.Length; h++) u.history[h] = u.Position;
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
                if (id < 1 || id >= nextEventId || evTick < 0 || unitId >= units.Count || kindByte > (byte)SimEventKind.DuelCue)
                    throw new InvalidDataException("Bad event.");
                var kind = (SimEventKind)kindByte;
                if (kind == SimEventKind.PropShocked)
                {
                    int propId = r.ReadInt32();
                    if (propId < -1 || propId > 65535)
                        throw new InvalidDataException("Bad event prop id.");
                    int victimId = r.ReadInt16();
                    if (victimId != -1 && (victimId < 0 || victimId >= units.Count))
                        throw new InvalidDataException("Bad event prop shock target.");
                    var propPos = ReadFiniteVector(r, "event prop shock position");
                    events.Add(new SimEvent(id, evTick, unitId, kind, propId, default, propPos, victimId));
                    continue;
                }
                if (kind == SimEventKind.GoldTransferred || kind == SimEventKind.ItemTransferred)
                {
                    int payload = r.ReadInt32();
                    int recipientId = r.ReadInt16();
                    if (recipientId < 0 || recipientId >= units.Count)
                        throw new InvalidDataException("Bad transfer event recipient.");
                    if (kind == SimEventKind.GoldTransferred)
                    {
                        if (payload <= 0 || payload > 10_000_000)
                            throw new InvalidDataException("Bad gold transfer amount.");
                    }
                    else
                    {
                        int itemVal = payload & 0xFF;
                        int charges = (payload >> 8) & 0xFFFF;
                        if (itemVal < 1 || itemVal > (int)ItemCatalog.MaxItemId || (payload & ~0xFFFFFF) != 0 || charges < 0)
                            throw new InvalidDataException("Bad item transfer payload.");
                    }
                    events.Add(new SimEvent(id, evTick, unitId, kind, payload, default, default, recipientId));
                    continue;
                }
                if (kind == SimEventKind.DuelCue)
                {
                    int cueId = r.ReadInt16();
                    var cuePos = ReadFiniteVector(r, "duel cue position");
                    events.Add(new SimEvent(id, evTick, unitId, kind, -1, default, cuePos, cueId));
                    continue;
                }
                int ability;
                if (kind == SimEventKind.ItemUse || kind == SimEventKind.RelicAcquired || kind == SimEventKind.ItemEffect
                    || kind == SimEventKind.ItemBroken || kind == SimEventKind.ItemCombined)
                {
                    sbyte itemVal = r.ReadSByte();
                    if (itemVal < 1 || itemVal > (int)ItemCatalog.MaxItemId) throw new InvalidDataException("Bad item event.");
                    ability = itemVal;
                }
                else if (kind == SimEventKind.HeroKilled || kind == SimEventKind.FakeHeroKilled)
                {
                    ability = r.ReadSByte();
                }
                else
                {
                    ability = ReadAbilityIndexByte(r, units[unitId]);
                }
                DashEnd dashEnd = default;
                Vector2 pos = default;
                int secondaryId = -1;
                if (kind == SimEventKind.DashEnd)
                {
                    byte de = r.ReadByte();
                    if (de > (byte)DashEnd.Parried) throw new InvalidDataException("Bad event dash end.");
                    dashEnd = (DashEnd)de;
                    secondaryId = r.ReadInt32();
                    if (secondaryId < 0) throw new InvalidDataException("Bad event dash seq.");
                }
                else if (kind == SimEventKind.Blink || kind == SimEventKind.Parry || kind == SimEventKind.ItemUse
                    || kind == SimEventKind.ItemBroken || kind == SimEventKind.ItemCombined
                    || kind == SimEventKind.DefensePierced || kind == SimEventKind.AttackClash)
                {
                    pos = ReadFiniteVector(r, "event position");
                }
                else if (kind == SimEventKind.HeroKilled || kind == SimEventKind.FakeHeroKilled)
                {
                    secondaryId = r.ReadInt16();
                    if (secondaryId != -1 && (secondaryId < 0 || secondaryId >= units.Count))
                        throw new InvalidDataException("Bad event secondary unit.");
                }
                else if (kind == SimEventKind.DashHit)
                {
                    secondaryId = r.ReadInt16();
                    if (secondaryId < 0 || secondaryId >= units.Count)
                        throw new InvalidDataException("Bad event dash hit target.");
                }
                else if (kind == SimEventKind.AbilityCue || kind == SimEventKind.ItemEffect)
                {
                    secondaryId = r.ReadInt16();
                    pos = ReadFiniteVector(r, "event cue position");
                }
                else if (kind == SimEventKind.CastStart || kind == SimEventKind.CastExecute)
                {
                    secondaryId = r.ReadInt32();
                    if (secondaryId < 0) throw new InvalidDataException("Bad event cast seq.");
                }
                events.Add(new SimEvent(id, evTick, unitId, kind, ability, dashEnd, pos, secondaryId));
            }

            Paused = r.ReadBoolean();
            sbyte pauseTeam = r.ReadSByte();
            if (pauseTeam < -1 || pauseTeam > 2) throw new InvalidDataException("Bad pause team.");
            PauseTeam = pauseTeam;
            Dummy.Read(r);
            ReadDynamicProps(r);
            ReadDustTrueSightZones(r);

            nextProjectileId = r.ReadInt32();
            if (nextProjectileId < 1) throw new InvalidDataException("Bad projectile sequence.");
            int projectileCount = CheckCount(r.ReadInt32(), -1);
            for (int i = 0; i < projectileCount; i++)
            {
                int id = r.ReadInt32();
                var source = GetUnit(r.ReadInt32()) ?? throw new InvalidDataException("Bad projectile source.");
                int abilityIndex = ReadAbilityIndex(r, source);
                var position = ReadFiniteVector(r, "projectile position");
                var direction = ReadDirection(r);
                float speed = r.ReadSingle();
                float distance = r.ReadSingle();
                float duration = r.ReadSingle();
                float traveled = r.ReadSingle();
                float elapsed = r.ReadSingle();
                AttackClock existingClock = i < projectiles.Count ? projectiles[i].Clock : null;
                var clock = AttackClock.ReadInto(r, this, nextAttackId, existingClock);
                float slowAfter = r.ReadSingle();
                float slowSpeed = r.ReadSingle();
                if (!(speed >= 0f) || float.IsInfinity(speed) || !(distance >= 0f) || float.IsInfinity(distance)
                    || !(duration >= 0f) || float.IsInfinity(duration) || float.IsNaN(traveled) || float.IsNaN(elapsed)
                    || float.IsNaN(slowAfter) || float.IsNaN(slowSpeed) || id >= nextProjectileId)
                    throw new InvalidDataException("Bad projectile.");

                Projectile p;
                if (i < projectiles.Count)
                {
                    p = projectiles[i];
                    p.hitTimes.Clear();
                }
                else
                {
                    p = new Projectile();
                    projectiles.Add(p);
                }
                p.Id = id;
                p.SourceId = source.Id;
                p.AbilityIndex = abilityIndex;
                p.Position = position;
                p.From = position;
                p.Direction = direction;
                p.Speed = speed;
                p.Distance = distance;
                p.Duration = duration;
                p.Traveled = traveled;
                p.Elapsed = elapsed;
                p.Clock = clock;
                p.SlowAfter = slowAfter;
                p.SlowSpeed = slowSpeed;
                p.PendingEnd = null;
                p.Parried = false;
                p.TurnRateRad = 0f;
                p.TurnRemaining = 0f;
                p.MapPropId = -1;
                p.BatBoostCount = 0;
                p.LastBattedTick = -1;
                p.HitEnemy = false;
                p.Ricocheted = false;
                p.DamageScale = 1f;
                p.Variant = 0;
                p.PortalTeleported = false;

                if (r.ReadBoolean())
                {
                    byte srcItemByte = r.ReadByte();
                    if (srcItemByte > (byte)ItemCatalog.MaxItemId) throw new InvalidDataException("Bad projectile item.");
                    p.SourceItem = (ItemId)srcItemByte;
                    p.Team = r.ReadInt32();
                    var pr = new ProjectileParams
                    {
                        Radius = ReadFiniteNonNegative(r, "projectile radius"),
                        ForwardRadius = r.ReadSingle(),
                        CollisionRadius = r.ReadSingle(),
                        Level = r.ReadByte(),
                    };
                    byte flags = r.ReadByte();
                    pr.FrontOnly = (flags & (1 << 0)) != 0;
                    pr.CollideWithAttacks = (flags & (1 << 1)) != 0;
                    pr.HitUnits = (flags & (1 << 2)) != 0;
                    pr.DestroyOnHit = (flags & (1 << 3)) != 0;
                    pr.DirectOnly = (flags & (1 << 4)) != 0;
                    pr.DieWithSource = (flags & (1 << 5)) != 0;
                    p.Parried = (flags & (1 << 6)) != 0;
                    pr.BypassInvulnerability = (flags & (1 << 7)) != 0;
                    pr.RehitDelay = r.ReadSingle();
                    p.SenderId = r.ReadInt32();
                    p.TargetUnitId = r.ReadInt32();
                    pr.TargetUnitId = p.TargetUnitId;
                    if (r.ReadBoolean())
                    {
                        p.TurnRateRad = r.ReadSingle();
                        p.TurnRemaining = r.ReadSingle();
                        if (!float.IsFinite(p.TurnRateRad) || !(p.TurnRemaining >= 0f && p.TurnRemaining <= 60f))
                            throw new InvalidDataException("Bad projectile turn.");
                    }
                    if (r.ReadBoolean())
                    {
                        byte exFlags = r.ReadByte();
                        pr.StopOnTerrain = (exFlags & (1 << 0)) != 0;
                        p.HitEnemy = (exFlags & (1 << 1)) != 0;
                        p.Ricocheted = (exFlags & (1 << 2)) != 0;
                        bool hasDamageScale = (exFlags & (1 << 3)) != 0;
                        pr.CanHitWards = (exFlags & (1 << 4)) != 0;
                        bool hasVariant = (exFlags & (1 << 5)) != 0;
                        pr.StopOnProps = (exFlags & (1 << 6)) != 0;
                        p.PortalTeleported = (exFlags & (1 << 7)) != 0;
                        int propId = r.ReadInt32();
                        byte batBoost = r.ReadByte();
                        if (propId < -1) throw new InvalidDataException("Bad projectile prop id.");
                        p.MapPropId = propId;
                        p.BatBoostCount = batBoost;
                        if (hasDamageScale)
                        {
                            float dmgScale = r.ReadSingle();
                            if (!(dmgScale >= 0f && dmgScale <= 10f)) throw new InvalidDataException("Bad projectile damage scale.");
                            p.DamageScale = dmgScale;
                        }
                        if (hasVariant)
                            p.Variant = r.ReadByte();
                    }
                    if (!float.IsFinite(pr.ForwardRadius) || !float.IsFinite(pr.CollisionRadius) || pr.Level > 6
                        || !float.IsFinite(pr.RehitDelay)
                        || (p.SenderId != -1 && GetUnit(p.SenderId) == null)
                        || (p.TargetUnitId != -1 && GetUnit(p.TargetUnitId) == null))
                        throw new InvalidDataException("Bad projectile combat state.");
                    p.Params = pr;
                    int hitCount = CheckCount(r.ReadInt32(), -1);
                    if (hitCount > units.Count) throw new InvalidDataException("Bad projectile hit count.");
                    for (int h = 0; h < hitCount; h++)
                    {
                        int hitId = r.ReadInt32();
                        float hitTime = ReadFiniteNonNegative(r, "projectile hit time");
                        if (GetUnit(hitId) == null) throw new InvalidDataException("Bad projectile hit unit.");
                        p.hitTimes[hitId] = hitTime;
                    }
                }
                else
                {
                    p.SourceItem = ItemId.None;
                    p.Team = source.Team;
                    p.SenderId = source.Id;
                    p.TargetUnitId = -1;
                    p.Params = ProjectileParams.Marker;
                }
            }
            if (projectiles.Count > projectileCount)
                projectiles.RemoveRange(projectileCount, projectiles.Count - projectileCount);
            SyncTimeScales();
        }

        /// <summary>Hydrates omitted unit position history on the client mirror from recorded server snapshots.</summary>
        internal void SyncHistoryFrom(RemoteInterpolation remote, int ownUnitId)
        {
            int headSlot = HistorySlot(Tick);
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Id == ownUnitId || (ownUnitId >= 0 && GetHero(u)?.Id == ownUnitId))
                {
                    u.history[headSlot] = u.Position;
                    continue;
                }
                remote.FillUnitHistory(u.Id, Tick, u.history, headSlot, u.Position);
            }
        }

        static string ReadLoadout(BinaryReader r, string hint)
        {
            int byteLen = 0, shift = 0;
            while (true)
            {
                if (shift >= 35) throw new InvalidDataException("Bad loadout length.");
                byte b = r.ReadByte();
                byteLen |= (b & 0x7F) << shift;
                if ((b & 0x80) == 0) break;
                shift += 7;
            }
            if (byteLen == 0) return null;
            if (byteLen < 0 || byteLen > 64) throw new InvalidDataException($"Bad loadout length {byteLen}.");
            System.Span<byte> buf = stackalloc byte[64];
            var slice = buf.Slice(0, byteLen);
            int read = 0;
            while (read < byteLen)
            {
                int n = r.Read(slice.Slice(read));
                if (n <= 0) throw new EndOfStreamException();
                read += n;
            }
            if (hint != null && hint.Length == byteLen)
            {
                bool same = true;
                for (int k = 0; k < byteLen; k++)
                {
                    if (slice[k] != hint[k]) { same = false; break; }
                }
                if (same) return hint;
            }
            return System.Text.Encoding.UTF8.GetString(slice);
        }
    }
}
