using System;
using System.Buffers.Binary;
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
        const byte EvCorpseDevoured = 1 << 7;

        // Header flags byte (byte 8):
        // bit 0 = wtf mode, bit 1 = per-unit ViewLag & rewind history,
        // bit 2 = inline DeathRecap per hero, bit 3 = compact interpolation pose trailer.
        internal const byte HeaderWtf = 1 << 0;
        internal const byte HeaderHistory = 1 << 1;
        internal const byte HeaderDeathRecap = 1 << 2;
        internal const byte HeaderInterpTrailer = 1 << 3;
        const byte HeaderValidMask = HeaderWtf | HeaderHistory | HeaderDeathRecap | HeaderInterpTrailer;

        const byte UnitKindMask = 0x07;
        const byte UnitCompactDeadFlag = 0x80;

        const byte ProjFlagCombat = 1 << 0;
        const byte ProjFlagSlowProfile = 1 << 1;
        const byte ProjFlagForwardRadius = 1 << 2;
        const byte ProjFlagCollisionRadius = 1 << 3;
        const byte ProjFlagRehitDelay = 1 << 4;
        const byte ProjFlagCustomSender = 1 << 5;
        const byte ProjFlagTarget = 1 << 6;
        const byte ProjFlagTurning = 1 << 7;

        internal const byte TrailerPausePaused = 1 << 0;
        internal const byte TrailerPauseBriefing = 1 << 1;
        internal const byte TrailerUnitAlive = 1 << 0;
        internal const byte TrailerUnitHeight = 1 << 1;
        internal const byte TrailerUnitBlink = 1 << 2;
        internal const byte TrailerUnitTeleport = 1 << 3;
        internal const byte TrailerUnitSnap = 1 << 4;
        internal const byte TrailerUnitPos = 1 << 5;
        const byte TrailerUnitValidMask = TrailerUnitAlive | TrailerUnitHeight | TrailerUnitBlink | TrailerUnitTeleport | TrailerUnitSnap | TrailerUnitPos;
        internal const byte TrailerProjPortal = 1 << 0;
        internal const byte TrailerProjStepEnd = 1 << 1;
        const byte TrailerProjValidMask = TrailerProjPortal | TrailerProjStepEnd;

        // Wire history modes when HeaderHistory is set: 1 = stationary (all == Position), 2 = full ring.
        const byte HistoryStationary = 1;
        const byte HistoryFull = 2;

        bool[] compactDeadFlags = Array.Empty<bool>();

        /// <summary>Monotonic counter incremented whenever any hero's <see cref="Unit.DeathRecap"/> changes (death or fresh-match clear).</summary>
        public uint DeathRecapVersion { get; private set; }

        internal void NotifyDeathRecapChanged()
        {
            if (++DeathRecapVersion == 0) DeathRecapVersion = 1;
        }

        /// <param name="includeHistory">False on network snapshots (omits per-unit ViewLag + rewind history, saving 5–117 B/unit, and compacts dead temporary summons).</param>
        /// <param name="includeDeathRecap">True by default for full round-trip snapshots; false on 60 Hz unreliable UDP snapshots when Death Recap syncs out-of-band.</param>
        /// <param name="includeInterpTrailer">True on 60 Hz network snapshots so remote clients extract interpolation poses in one pass without double <see cref="ReadState"/>.</param>
        public void WriteState(BinaryWriter w, bool includeHistory = true, bool includeDeathRecap = true, bool includeInterpTrailer = false)
        {
            w.Write(Tick);
            byte headerFlags = 0;
            if (wtf) headerFlags |= HeaderWtf;
            if (includeHistory) headerFlags |= HeaderHistory;
            if (includeDeathRecap) headerFlags |= HeaderDeathRecap;
            if (includeInterpTrailer) headerFlags |= HeaderInterpTrailer;
            w.Write(headerFlags);
            // Preserve moving-attack creation order across snapshots.
            WriteVarUInt(w, (uint)nextAttackId);
            Rounds.BlackMarket.CompactClosedLotsNextWrite = !includeHistory;
            try { Rounds.Write(w); }
            finally { Rounds.BlackMarket.CompactClosedLotsNextWrite = false; }
            w.Write(units.Count);
            if (compactDeadFlags.Length < units.Count)
                compactDeadFlags = new bool[Math.Max(units.Count, 32)];
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                bool compactDead = !includeHistory && CanUseCompactDeadTemporaryState(u);
                compactDeadFlags[i] = compactDead;
                w.Write(compactDead ? (byte)((byte)u.Kind | UnitCompactDeadFlag) : (byte)u.Kind);
                w.Write((short)u.OwnerUnitId);
                w.Write((sbyte)u.Team);
                byte loadoutWireId = Loadouts.WireIdOf(u.Loadout);
                w.Write(loadoutWireId);
                if (loadoutWireId == Loadouts.WireIdCustomString)
                    w.Write(u.Loadout ?? "");
                w.Write(u.BaseMaxHealth);
            }
            for (int i = 0; i < units.Count; i++)
                WriteUnitState(w, units[i], includeHistory, includeDeathRecap, compactDeadFlags[i]);

            WriteVarUInt(w, nextEventId);
            w.Write((byte)events.Count);
            for (int i = 0; i < events.Count; i++)
            {
                var ev = events[i];
                w.Write(ev.Id);
                w.Write((ushort)System.Math.Clamp(Tick - ev.Tick, 0, ushort.MaxValue));
                w.Write((ushort)(ev.UnitId < 0 ? ushort.MaxValue : ev.UnitId));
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
                if (ev.Kind == SimEventKind.DuelCue || ev.Kind == SimEventKind.PepsimanCue)
                {
                    w.Write((short)ev.SecondaryId);
                    Write(w, ev.Position);
                    continue;
                }
                if (ev.Kind == SimEventKind.MansionCue || ev.Kind == SimEventKind.AngraCue)
                {
                    w.Write((sbyte)ev.AbilityIndex);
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

            WriteVarUInt(w, (uint)nextProjectileId);
            WriteVarUInt(w, (uint)projectiles.Count);
            for (int i = 0; i < projectiles.Count; i++)
            {
                var p = projectiles[i];
                WriteVarUInt(w, (uint)p.Id);
                w.Write((short)p.SourceId);
                w.Write((sbyte)p.AbilityIndex);
                if (p.AbilityIndex >= 0) WriteNullableTick(w, p.Cast.Tick);
                Write(w, p.Position);
                WriteDirection(w, p.Direction, quantize: !includeHistory);
                w.Write(p.Speed);
                w.Write(p.Distance);
                w.Write(p.Duration);
                w.Write(p.Traveled);
                w.Write(p.Elapsed);
                var pr = p.Params;
                bool hasDamageScale = MathF.Abs(p.DamageScale - 1f) > 1e-5f;
                bool hasVariant = p.Variant != 0;
                bool hasExtra = pr.StopOnTerrain || pr.StopOnProps || pr.CanHitWards
                    || p.MapPropId >= 0 || p.BatBoostCount > 0 || p.HitEnemy || p.Ricocheted || p.PortalTeleported || hasDamageScale || hasVariant;
                bool hasForwardRadius = pr.ForwardRadius != -1f;
                bool hasCollisionRadius = pr.CollisionRadius != -1f;
                bool hasRehitDelay = pr.RehitDelay != -1f;
                bool hasCustomSender = p.SenderId != p.SourceId;
                bool hasTarget = p.TargetUnitId >= 0;
                bool turning = p.TurnRemaining > 0f;
                bool combat = pr.HitUnits || pr.CollideWithAttacks || pr.Level != 0 || pr.LevelLocked || !pr.DieWithSource
                    || pr.BypassInvulnerability || p.Parried || hasTarget || turning
                    || p.SourceItem != ItemId.None || hasExtra || pr.Radius != 0f
                    || hasForwardRadius || hasCollisionRadius || hasRehitDelay || hasCustomSender || p.hitTimes.Count > 0;
                bool hasSlowProfile = p.SlowAfter != -1f || p.SlowSpeed != 0f;
                byte pHeaderFlags = 0;
                if (combat) pHeaderFlags |= ProjFlagCombat;
                if (hasSlowProfile) pHeaderFlags |= ProjFlagSlowProfile;
                if (combat && hasForwardRadius) pHeaderFlags |= ProjFlagForwardRadius;
                if (combat && hasCollisionRadius) pHeaderFlags |= ProjFlagCollisionRadius;
                if (combat && hasRehitDelay) pHeaderFlags |= ProjFlagRehitDelay;
                if (combat && hasCustomSender) pHeaderFlags |= ProjFlagCustomSender;
                if (combat && hasTarget) pHeaderFlags |= ProjFlagTarget;
                if (combat && turning) pHeaderFlags |= ProjFlagTurning;
                w.Write(pHeaderFlags);
                p.Clock.Write(w);
                if (hasSlowProfile)
                {
                    w.Write(p.SlowAfter);
                    w.Write(p.SlowSpeed);
                }
                if (combat)
                {
                    w.Write((byte)p.SourceItem);
                    w.Write((sbyte)p.Team);
                    w.Write(pr.Radius);
                    if (hasForwardRadius) w.Write(pr.ForwardRadius);
                    if (hasCollisionRadius) w.Write(pr.CollisionRadius);
                    w.Write((byte)(pr.Level | (pr.LevelLocked ? 0x40 : 0) | (hasExtra ? 0x80 : 0)));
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
                    if (hasRehitDelay) w.Write(pr.RehitDelay);
                    if (hasCustomSender) w.Write((short)p.SenderId);
                    if (hasTarget) w.Write((short)p.TargetUnitId);
                    if (turning) { w.Write(p.TurnRateRad); w.Write(p.TurnRemaining); }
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
                        w.Write((short)p.MapPropId);
                        w.Write(p.BatBoostCount);
                        if (hasDamageScale) w.Write(p.DamageScale);
                        if (hasVariant) w.Write(p.Variant);
                    }
                    int hitCount = p.hitTimes.Count;
                    WriteVarUInt(w, (uint)hitCount);
                    for (int h = 0; h < hitCount; h++)
                    {
                        p.hitTimes.GetAt(h, out int hitId, out float hitTime);
                        w.Write((short)hitId);
                        w.Write(hitTime);
                    }
                }
            }
            if (includeInterpTrailer)
                WriteInterpTrailer(w);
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
            if ((headerFlags & ~HeaderValidMask) != 0) throw new InvalidDataException("Bad header flags.");
            wtf = (headerFlags & HeaderWtf) != 0;
            bool hasHistory = (headerFlags & HeaderHistory) != 0;
            bool hasDeathRecap = (headerFlags & HeaderDeathRecap) != 0;
            bool hasInterpTrailer = (headerFlags & HeaderInterpTrailer) != 0;
            nextAttackId = ReadVarInt32(r, "Bad attack sequence.");
            if (nextAttackId < 1) throw new InvalidDataException("Bad attack sequence.");
            Rounds.Read(r);
            int count = r.ReadInt32();
            if (count < units.Count || count > 4096) throw new InvalidDataException($"Bad unit count {count}.");
            if (compactDeadFlags.Length < count)
                compactDeadFlags = new bool[Math.Max(count, 32)];
            int oldCount = units.Count;
            for (int i = 0; i < count; i++)
            {
                byte rawKind = r.ReadByte();
                bool compactDead = (rawKind & UnitCompactDeadFlag) != 0;
                byte kindByte = (byte)(rawKind & UnitKindMask);
                int ownerId = r.ReadInt16();
                int team = r.ReadSByte();
                byte loadoutWireId = r.ReadByte();
                string normLoadout;
                if (loadoutWireId == Loadouts.WireIdCustomString)
                {
                    string hint = i < units.Count ? units[i].Loadout : null;
                    normLoadout = ReadLoadout(r, hint);
                }
                else
                {
                    string resolved = Loadouts.FromWireId(loadoutWireId);
                    if (resolved == null) throw new InvalidDataException($"Bad loadout id {loadoutWireId}.");
                    normLoadout = resolved.Length == 0 ? null : resolved;
                }
                float maxHealth = r.ReadSingle();
                if ((rawKind & ~(UnitKindMask | UnitCompactDeadFlag)) != 0 || kindByte > (byte)UnitKind.Objective)
                    throw new InvalidDataException("Bad unit kind.");
                if (ownerId < -1) throw new InvalidDataException("Bad unit owner.");
                if (team < -1) throw new InvalidDataException("Bad unit team.");
                if (compactDead && (hasHistory || kindByte == (byte)UnitKind.Hero || kindByte == (byte)UnitKind.Master))
                    throw new InvalidDataException("Bad compact dead unit.");
                if (!(maxHealth > 0f) || float.IsInfinity(maxHealth)) throw new InvalidDataException("Bad max health.");
                if (normLoadout != null && !Loadouts.IsKnownLoadout(normLoadout))
                    throw new InvalidDataException($"Bad loadout {normLoadout}.");
                compactDeadFlags[i] = compactDead;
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
                ReadUnitState(r, u, hasHistory, hasDeathRecap, compactDeadFlags[i]);
                if (i >= oldCount && float.IsNaN(u.history[0].X))
                    for (int h = 0; h < u.history.Length; h++) u.history[h] = u.Position;
            }

            nextEventId = ReadVarUInt32(r, "Bad event sequence.");
            if (nextEventId < 1) throw new InvalidDataException("Bad event sequence.");
            events.Clear();
            int eventCount = r.ReadByte();
            if (eventCount > MaxEvents) throw new InvalidDataException("Bad event count.");
            for (int i = 0; i < eventCount; i++)
            {
                uint id = r.ReadUInt32();
                long evTick = Tick - r.ReadUInt16();
                ushort unitRaw = r.ReadUInt16();
                int unitId = unitRaw == ushort.MaxValue ? -1 : unitRaw;
                byte kindByte = r.ReadByte();
                if (id < 1 || id >= nextEventId || evTick < 0 || kindByte > (byte)SimEventKind.AngraCue
                    || (unitId == -1 ? (kindByte != (byte)SimEventKind.MansionCue && kindByte != (byte)SimEventKind.AngraCue) : unitId >= units.Count))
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
                if (kind == SimEventKind.DuelCue || kind == SimEventKind.PepsimanCue)
                {
                    int cueId = r.ReadInt16();
                    var cuePos = ReadFiniteVector(r, "event cue position");
                    events.Add(new SimEvent(id, evTick, unitId, kind, -1, default, cuePos, cueId));
                    continue;
                }
                if (kind == SimEventKind.MansionCue || kind == SimEventKind.AngraCue)
                {
                    int mAbility = r.ReadSByte();
                    int mCueId = r.ReadInt16();
                    var mCuePos = ReadFiniteVector(r, "event cue position");
                    events.Add(new SimEvent(id, evTick, unitId, kind, mAbility, default, mCuePos, mCueId));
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
            ClearPendingClashOutcomes();
            sbyte pauseTeam = r.ReadSByte();
            if (pauseTeam < -1 || pauseTeam > 2) throw new InvalidDataException("Bad pause team.");
            PauseTeam = pauseTeam;
            Dummy.Read(r);
            ReadDynamicProps(r);
            ReadDustTrueSightZones(r);

            nextProjectileId = ReadVarInt32(r, "Bad projectile sequence.");
            if (nextProjectileId < 1) throw new InvalidDataException("Bad projectile sequence.");
            int projectileCount = CheckCount(ReadVarInt32(r, "Bad projectile count."), -1);
            for (int i = 0; i < projectileCount; i++)
            {
                int id = ReadVarInt32(r, "Bad projectile id.");
                var source = GetUnit(r.ReadInt16()) ?? throw new InvalidDataException("Bad projectile source.");
                int abilityIndex = ReadAbilityIndexByte(r, source);
                int castTick = -1;
                if (abilityIndex >= 0)
                {
                    long castTickLong = ReadNullableTick(r, "Bad projectile cast.");
                    if (castTickLong > int.MaxValue) throw new InvalidDataException("Bad projectile cast.");
                    castTick = (int)castTickLong;
                }
                if (castTick < -1 || castTick > Tick) throw new InvalidDataException("Bad projectile cast.");
                var position = ReadFiniteVector(r, "projectile position");
                var direction = ReadDirection(r, quantized: !hasHistory);
                float speed = r.ReadSingle();
                float distance = r.ReadSingle();
                float duration = r.ReadSingle();
                float traveled = r.ReadSingle();
                float elapsed = r.ReadSingle();
                byte pHeaderFlags = r.ReadByte();
                bool combat = (pHeaderFlags & ProjFlagCombat) != 0;
                if (!combat && (pHeaderFlags & ~(ProjFlagCombat | ProjFlagSlowProfile)) != 0)
                    throw new InvalidDataException("Bad projectile flags.");
                bool hasSlowProfile = (pHeaderFlags & ProjFlagSlowProfile) != 0;
                bool hasForwardRadius = (pHeaderFlags & ProjFlagForwardRadius) != 0;
                bool hasCollisionRadius = (pHeaderFlags & ProjFlagCollisionRadius) != 0;
                bool hasRehitDelay = (pHeaderFlags & ProjFlagRehitDelay) != 0;
                bool hasCustomSender = (pHeaderFlags & ProjFlagCustomSender) != 0;
                bool hasTarget = (pHeaderFlags & ProjFlagTarget) != 0;
                bool turning = (pHeaderFlags & ProjFlagTurning) != 0;
                AttackClock existingClock = i < projectiles.Count
                    ? projectiles[i].Clock
                    : (projectilePool.Count > 0 ? projectilePool[projectilePool.Count - 1].Clock : null);
                var clock = AttackClock.ReadInto(r, this, nextAttackId, existingClock);
                float slowAfter = hasSlowProfile ? r.ReadSingle() : -1f;
                float slowSpeed = hasSlowProfile ? r.ReadSingle() : 0f;
                if (!(speed >= 0f) || float.IsInfinity(speed) || !(distance >= 0f) || float.IsInfinity(distance)
                    || !(duration >= 0f) || float.IsInfinity(duration) || float.IsNaN(traveled) || float.IsNaN(elapsed)
                    || float.IsNaN(slowAfter) || float.IsNaN(slowSpeed) || id < 1 || id >= nextProjectileId)
                    throw new InvalidDataException("Bad projectile.");

                Projectile p;
                if (i < projectiles.Count)
                {
                    p = projectiles[i];
                    p.hitTimes.Clear();
                }
                else
                {
                    p = RentProjectile();
                    projectiles.Add(p);
                }
                p.IsActiveInList = true;
                p.Id = id;
                p.SourceId = source.Id;
                p.AbilityIndex = abilityIndex;
                p.Cast = castTick >= 0 ? new CastRef(source.Id, abilityIndex, castTick) : CastRef.None;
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

                if (combat)
                {
                    byte srcItemByte = r.ReadByte();
                    if (srcItemByte > (byte)ItemCatalog.MaxItemId) throw new InvalidDataException("Bad projectile item.");
                    p.SourceItem = (ItemId)srcItemByte;
                    int team = r.ReadSByte();
                    if (team < -1) throw new InvalidDataException("Bad projectile combat state.");
                    p.Team = team;
                    float radius = ReadFiniteNonNegative(r, "projectile radius");
                    float forwardRadius = hasForwardRadius ? r.ReadSingle() : -1f;
                    float collisionRadius = hasCollisionRadius ? r.ReadSingle() : -1f;
                    byte levelAndExtra = r.ReadByte();
                    bool hasExtra = (levelAndExtra & 0x80) != 0;
                    bool levelLocked = (levelAndExtra & 0x40) != 0;
                    int level = levelAndExtra & 0x3F;
                    var pr = new ProjectileParams
                    {
                        Radius = radius,
                        ForwardRadius = forwardRadius,
                        CollisionRadius = collisionRadius,
                        Level = level,
                        LevelLocked = levelLocked,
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
                    pr.RehitDelay = hasRehitDelay ? r.ReadSingle() : -1f;
                    p.SenderId = hasCustomSender ? r.ReadInt16() : source.Id;
                    p.TargetUnitId = hasTarget ? r.ReadInt16() : -1;
                    pr.TargetUnitId = p.TargetUnitId;
                    if (turning)
                    {
                        p.TurnRateRad = r.ReadSingle();
                        p.TurnRemaining = r.ReadSingle();
                        if (!float.IsFinite(p.TurnRateRad) || !(p.TurnRemaining >= 0f && p.TurnRemaining <= 60f))
                            throw new InvalidDataException("Bad projectile turn.");
                    }
                    if (hasExtra)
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
                        int propId = r.ReadInt16();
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
                        || (hasTarget && p.TargetUnitId < 0)
                        || (p.TargetUnitId != -1 && GetUnit(p.TargetUnitId) == null))
                        throw new InvalidDataException("Bad projectile combat state.");
                    p.Params = pr;
                    int hitCount = CheckCount(ReadVarInt32(r, "Bad projectile hit count."), -1);
                    if (hitCount > units.Count) throw new InvalidDataException("Bad projectile hit count.");
                    for (int h = 0; h < hitCount; h++)
                    {
                        int hitId = r.ReadInt16();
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
            {
                for (int i = projectileCount; i < projectiles.Count; i++)
                    ReturnProjectile(projectiles[i]);
                projectiles.RemoveRange(projectileCount, projectiles.Count - projectileCount);
            }
            if (hasInterpTrailer)
                SkipInterpTrailer(r, units.Count, projectiles.Count);
            SyncTimeScales();
            SyncSakuraCount();
        }

        /// <summary>Serializes all non-empty hero <see cref="Unit.DeathRecap"/> entries for low-frequency reliable out-of-band sync.</summary>
        public void WriteDeathRecaps(BinaryWriter w)
        {
            int count = 0;
            for (int i = 0; i < units.Count; i++)
                if (units[i].Kind == UnitKind.Hero && units[i].DeathRecap.DeathId > 0) count++;
            w.Write((ushort)count);
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind != UnitKind.Hero || u.DeathRecap.DeathId <= 0) continue;
                w.Write((ushort)u.Id);
                u.DeathRecap.Write(w);
            }
        }

        /// <summary>Restores hero <see cref="Unit.DeathRecap"/> entries from an out-of-band payload, clearing heroes omitted from the payload.</summary>
        public void ReadDeathRecaps(BinaryReader r)
        {
            try
            {
                int count = r.ReadUInt16();
                if (count > units.Count || count > 256)
                    throw new InvalidDataException("Bad death recap unit count.");
                for (int i = 0; i < units.Count; i++)
                    if (units[i].Kind == UnitKind.Hero) units[i].DeathRecap.Clear();
                int prevUid = -1;
                for (int i = 0; i < count; i++)
                {
                    int uid = r.ReadUInt16();
                    if (uid <= prevUid || uid >= units.Count || units[uid].Kind != UnitKind.Hero)
                        throw new InvalidDataException("Bad death recap unit id.");
                    prevUid = uid;
                    units[uid].DeathRecap.Read(r, units.Count);
                }
            }
            catch (EndOfStreamException ex)
            {
                throw new InvalidDataException("Truncated death recap payload.", ex);
            }
        }

        void WriteInterpTrailer(BinaryWriter w)
        {
            int written = 0;
            byte pauseFlags = 0;
            if (Paused) pauseFlags |= TrailerPausePaused;
            if (IsEventBriefingPaused) pauseFlags |= TrailerPauseBriefing;
            w.Write(pauseFlags);
            w.Write(Paused ? PauseTeam : (sbyte)-1);
            written += 2;

            w.Write((ushort)units.Count);
            written += 2;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                bool alive = u.IsAlive;
                if (!alive && u.Kind != UnitKind.Hero && u.Kind != UnitKind.Master)
                {
                    w.Write((byte)0);
                    written += 1;
                    continue;
                }
                float height = UnitHeight(u);
                int snap = u.VisualSnapCount;
                byte uFlags = TrailerUnitPos;
                if (alive) uFlags |= TrailerUnitAlive;
                if (height != 0f) uFlags |= TrailerUnitHeight;
                if (u.LastBlinkTick >= 0) uFlags |= TrailerUnitBlink;
                if (u.LastTeleportTick >= 0) uFlags |= TrailerUnitTeleport;
                if (snap != 0) uFlags |= TrailerUnitSnap;
                w.Write(uFlags);
                Write(w, u.Position);
                written += 9;
                if ((uFlags & TrailerUnitHeight) != 0) { w.Write(height); written += 4; }
                if ((uFlags & TrailerUnitBlink) != 0) { w.Write(u.LastBlinkTick); written += 8; }
                if ((uFlags & TrailerUnitTeleport) != 0) { w.Write(u.LastTeleportTick); written += 8; }
                if ((uFlags & TrailerUnitSnap) != 0) { w.Write(snap); written += 4; }
            }

            w.Write((ushort)projectiles.Count);
            written += 2;
            for (int i = 0; i < projectiles.Count; i++)
            {
                var p = projectiles[i];
                float scale = (GetUnit(p.SourceId)?.TimeScaleFor(TimeChannel.Projectile) ?? GlobalTimeScale) * p.Clock.Scale;
                float dt = Math.Min(TickDt * scale, Math.Max(0f, p.Duration - p.Elapsed));
                float stepDist = Math.Min(p.CurrentSpeed * dt, Math.Max(0f, p.Distance - p.Traveled));
                Vector2 stepEndPos = p.Position + p.Direction * stepDist;
                byte pFlags = 0;
                if (p.PortalTeleported) pFlags |= TrailerProjPortal;
                bool hasStepEnd = stepEndPos != p.Position;
                if (hasStepEnd) pFlags |= TrailerProjStepEnd;
                w.Write(pFlags);
                w.Write(p.Id);
                Write(w, p.Position);
                w.Write(p.CurrentSpeed);
                written += 17;
                if (hasStepEnd) { Write(w, stepEndPos); written += 8; }
            }
            w.Write(written);
        }

        static void SkipInterpTrailer(BinaryReader r, int expectedUnits, int expectedProjectiles)
        {
            int consumed = 0;
            byte pauseFlags = r.ReadByte();
            sbyte pauseTeam = r.ReadSByte();
            consumed += 2;
            if ((pauseFlags & ~(TrailerPausePaused | TrailerPauseBriefing)) != 0 || pauseTeam < -1 || pauseTeam > 2)
                throw new InvalidDataException("Bad interp trailer pause header.");

            int unitCount = r.ReadUInt16();
            consumed += 2;
            if (unitCount != expectedUnits)
                throw new InvalidDataException("Bad interp trailer unit count.");
            for (int i = 0; i < unitCount; i++)
            {
                byte uFlags = r.ReadByte();
                consumed += 1;
                if ((uFlags & ~TrailerUnitValidMask) != 0)
                    throw new InvalidDataException("Bad interp trailer unit flags.");
                if ((uFlags & TrailerUnitPos) != 0) { ReadFiniteVector(r, "trailer unit position"); consumed += 8; }
                if ((uFlags & TrailerUnitHeight) != 0)
                {
                    float h = r.ReadSingle();
                    if (!float.IsFinite(h)) throw new InvalidDataException("Bad trailer unit height.");
                    consumed += 4;
                }
                if ((uFlags & TrailerUnitBlink) != 0) { r.ReadInt64(); consumed += 8; }
                if ((uFlags & TrailerUnitTeleport) != 0) { r.ReadInt64(); consumed += 8; }
                if ((uFlags & TrailerUnitSnap) != 0) { r.ReadInt32(); consumed += 4; }
            }

            int projCount = r.ReadUInt16();
            consumed += 2;
            if (projCount != expectedProjectiles)
                throw new InvalidDataException("Bad interp trailer projectile count.");
            for (int i = 0; i < projCount; i++)
            {
                byte pFlags = r.ReadByte();
                int pid = r.ReadInt32();
                ReadFiniteVector(r, "trailer projectile position");
                float speed = r.ReadSingle();
                consumed += 17;
                if ((pFlags & ~TrailerProjValidMask) != 0 || pid < 1 || !(speed >= 0f) || float.IsInfinity(speed))
                    throw new InvalidDataException("Bad interp trailer projectile.");
                if ((pFlags & TrailerProjStepEnd) != 0)
                {
                    ReadFiniteVector(r, "trailer projectile step end");
                    consumed += 8;
                }
            }

            int declaredLen = r.ReadInt32();
            if (declaredLen != consumed)
                throw new InvalidDataException("Bad interp trailer length.");
        }

        internal ref struct InterpTrailerReader
        {
            readonly ReadOnlySpan<byte> span;
            int at;

            public InterpTrailerReader(ReadOnlySpan<byte> trailerSpan)
            {
                span = trailerSpan;
                at = 0;
            }

            public bool AtEnd => at == span.Length;

            public void ReadHeader(out bool paused, out sbyte pauseTeam, out bool briefingPaused)
            {
                if (at + 2 > span.Length) throw new InvalidDataException("Truncated snapshot trailer header.");
                byte pauseFlags = span[at++];
                sbyte pTeam = (sbyte)span[at++];
                if ((pauseFlags & ~(TrailerPausePaused | TrailerPauseBriefing)) != 0 || pTeam < -1 || pTeam > 2)
                    throw new InvalidDataException("Bad snapshot trailer pause header.");
                paused = (pauseFlags & TrailerPausePaused) != 0;
                pauseTeam = paused ? pTeam : (sbyte)-1;
                briefingPaused = (pauseFlags & TrailerPauseBriefing) != 0;
            }

            public int ReadCount(string label)
            {
                if (at + 2 > span.Length) throw new InvalidDataException($"Truncated snapshot trailer {label}.");
                int count = BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(at, 2));
                at += 2;
                if (count > 4096) throw new InvalidDataException($"Bad snapshot trailer {label} count.");
                return count;
            }

            public void ReadUnit(out bool alive, out bool hasPos, out Vector2 pos, out float height, out long blinkTick, out long teleportTick, out int snapCount)
            {
                if (at >= span.Length) throw new InvalidDataException("Truncated snapshot trailer unit.");
                byte uFlags = span[at++];
                if ((uFlags & ~TrailerUnitValidMask) != 0) throw new InvalidDataException("Bad snapshot trailer unit flags.");
                alive = (uFlags & TrailerUnitAlive) != 0;
                hasPos = (uFlags & TrailerUnitPos) != 0;
                pos = hasPos ? ReadFiniteVec2("unit pos") : default;
                height = (uFlags & TrailerUnitHeight) != 0 ? ReadFiniteFloat("unit height") : 0f;
                blinkTick = (uFlags & TrailerUnitBlink) != 0 ? ReadInt64("blink") : -1;
                teleportTick = (uFlags & TrailerUnitTeleport) != 0 ? ReadInt64("teleport") : -1;
                snapCount = (uFlags & TrailerUnitSnap) != 0 ? ReadInt32("snap") : 0;
            }

            public void ReadProjectile(out int id, out Vector2 pos, out Vector2 stepEndPos, out float speed, out bool portalTeleported)
            {
                if (at + 17 > span.Length) throw new InvalidDataException("Truncated snapshot trailer projectile.");
                byte pFlags = span[at++];
                id = BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4)); at += 4;
                float px = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4))); at += 4;
                float py = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4))); at += 4;
                speed = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4))); at += 4;
                if ((pFlags & ~TrailerProjValidMask) != 0 || id < 1 || !float.IsFinite(px) || !float.IsFinite(py)
                    || !(speed >= 0f) || float.IsInfinity(speed))
                    throw new InvalidDataException("Bad snapshot trailer projectile.");
                pos = new Vector2(px, py);
                portalTeleported = (pFlags & TrailerProjPortal) != 0;
                stepEndPos = (pFlags & TrailerProjStepEnd) != 0 ? ReadFiniteVec2("projectile step end") : pos;
            }

            Vector2 ReadFiniteVec2(string label)
            {
                if (at + 8 > span.Length) throw new InvalidDataException($"Truncated snapshot trailer {label}.");
                float x = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4)));
                float y = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at + 4, 4)));
                at += 8;
                if (!float.IsFinite(x) || !float.IsFinite(y)) throw new InvalidDataException($"Bad snapshot trailer {label}.");
                return new Vector2(x, y);
            }

            float ReadFiniteFloat(string label)
            {
                if (at + 4 > span.Length) throw new InvalidDataException($"Truncated snapshot trailer {label}.");
                float v = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4)));
                at += 4;
                if (!float.IsFinite(v)) throw new InvalidDataException($"Bad snapshot trailer {label}.");
                return v;
            }

            long ReadInt64(string label)
            {
                if (at + 8 > span.Length) throw new InvalidDataException($"Truncated snapshot trailer {label}.");
                long v = BinaryPrimitives.ReadInt64LittleEndian(span.Slice(at, 8));
                at += 8;
                return v;
            }

            int ReadInt32(string label)
            {
                if (at + 4 > span.Length) throw new InvalidDataException($"Truncated snapshot trailer {label}.");
                int v = BinaryPrimitives.ReadInt32LittleEndian(span.Slice(at, 4));
                at += 4;
                return v;
            }
        }

        internal static bool TryValidateInterpTrailer(
            ArraySegment<byte> state,
            out int trailerOffset,
            out int trailerLen,
            out bool paused,
            out sbyte pauseTeam,
            out bool briefingPaused)
        {
            trailerOffset = 0;
            trailerLen = 0;
            paused = false;
            pauseTeam = -1;
            briefingPaused = false;
            if (state.Array == null || state.Count < 14) return false;
            byte headerFlags = state.Array[state.Offset + 8];
            if ((headerFlags & HeaderInterpTrailer) == 0) return false;
            if (state.Count < 18) throw new InvalidDataException("Truncated snapshot trailer.");

            var span = state.Array.AsSpan(state.Offset, state.Count);
            int len = BinaryPrimitives.ReadInt32LittleEndian(span.Slice(span.Length - 4, 4));
            if (len < 6 || len > span.Length - 14) throw new InvalidDataException("Bad snapshot trailer length.");
            int start = span.Length - 4 - len;

            var reader = new InterpTrailerReader(span.Slice(start, len));
            reader.ReadHeader(out paused, out pauseTeam, out briefingPaused);
            int unitCount = reader.ReadCount("units");
            for (int i = 0; i < unitCount; i++)
                reader.ReadUnit(out _, out _, out _, out _, out _, out _, out _);
            int projCount = reader.ReadCount("projectiles");
            for (int i = 0; i < projCount; i++)
                reader.ReadProjectile(out _, out _, out _, out _, out _);
            if (!reader.AtEnd) throw new InvalidDataException("Bad snapshot trailer alignment.");

            trailerOffset = state.Offset + start;
            trailerLen = len;
            return true;
        }

        const int MaxDashClashedAttacks = 64;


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
