using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class Simulation
    {
        static bool CanUseCompactDeadTemporaryState(Unit u)
        {
            if (u.IsAlive || u.Kind == UnitKind.Hero || u.Kind == UnitKind.Master) return false;
            if (u.modifiers.Count != 0 || u.Dash != null || u.Knockback != null || u.MoveTarget.HasValue
                || u.Casting != null || u.PendingCastAbilityIndex >= 0 || u.bufferedOrders.Count != 0
                || u.LockRemaining != 0f || u.MasterUnitId != -1)
                return false;
            for (int i = 0; i < u.abilities.Count; i++)
            {
                var ab = u.abilities[i];
                if (ab.CooldownRemaining > 0f || ab.HasSnapshotState) return false;
            }
            return true;
        }

        void WriteUnitState(BinaryWriter w, Unit u, bool includeHistory, bool includeDeathRecap, bool compactDead)
        {
            if (compactDead)
            {
                Write(w, u.Position);
                return;
            }
            Write(w, u.Position);
            w.Write(u.Health);
            w.Write(u.MoveSpeed);
            w.Write(u.BaseTimeScale);
            byte channelMask = 0;
            for (int c = 0; c < Unit.TimeChannelCount; c++)
                if (u.channelScales[c] != 1f) channelMask |= (byte)(1 << c);
            w.Write(channelMask);
            if (channelMask != 0)
                for (int c = 0; c < Unit.TimeChannelCount; c++)
                    if ((channelMask & (1 << c)) != 0) w.Write(u.channelScales[c]);
            Write(w, u.Facing);
            Write(w, u.FacingGoal);
            w.Write(u.TurnRate);
            w.Write(u.BaseStrength);
            w.Write(u.BaseAgility);
            w.Write(u.BaseIntelligence);
            w.Write(u.BaseMagicResistance);
            w.Write(u.MasterUnitId);
            if (u.Kind == UnitKind.Hero)
            {
                ushort itemMask = 0;
                ushort refundMask = 0;
                for (int s = 0; s < u.inventory.Length; s++)
                {
                    if (!u.inventory[s].IsEmpty)
                    {
                        itemMask |= (ushort)(1 << s);
                        if (u.inventory[s].RefundRemaining > 0f) refundMask |= (ushort)(1 << s);
                    }
                }
                bool hasStats = u.Kills != 0 || u.Deaths != 0 || u.Assists != 0
                    || u.RoundDamageDealt != 0f || u.TotalDamageDealt != 0f || u.ZoneContestSeconds != 0f;
                byte ecoFlags = 0;
                if (u.Gold != 0) ecoFlags |= 1 << 0;
                if (u.GrailShards != 0) ecoFlags |= 1 << 1;
                if (u.GrailBoonsMask != 0) ecoFlags |= 1 << 2;
                if (u.RoundRevivePending) ecoFlags |= 1 << 3;
                if (itemMask != 0) ecoFlags |= 1 << 4;
                if (u.AttackWardId >= 0 || u.WardAttackCooldown > 0f || u.AttackSwingRemaining > 0f || u.LastAttackTick >= 0) ecoFlags |= 1 << 5;
                if (hasStats) ecoFlags |= 1 << 6;
                if (refundMask != 0) ecoFlags |= 1 << 7;
                w.Write(ecoFlags);
                if (u.Gold != 0) w.Write(u.Gold);
                if (u.GrailShards != 0) w.Write((ushort)Math.Clamp(u.GrailShards, 0, ushort.MaxValue));
                if (u.GrailBoonsMask != 0) w.Write(u.GrailBoonsMask);
                if (itemMask != 0)
                {
                    w.Write(itemMask);
                    for (int s = 0; s < u.inventory.Length; s++)
                    {
                        if ((itemMask & (1 << s)) == 0) continue;
                        var slot = u.inventory[s];
                        w.Write((byte)((byte)slot.Id | (slot.Projected ? 0x80 : 0)));
                        w.Write(slot.Charges);
                        w.Write(slot.CooldownRemaining);
                    }
                }
                if (refundMask != 0)
                {
                    w.Write(refundMask);
                    for (int s = 0; s < u.inventory.Length; s++)
                        if ((refundMask & (1 << s)) != 0)
                        {
                            w.Write(u.inventory[s].RefundRemaining);
                            w.Write(u.inventory[s].RefundCharges);
                            w.Write(u.inventory[s].RefundUnitCost);
                        }
                }
                if ((ecoFlags & (1 << 5)) != 0)
                {
                    w.Write(u.AttackWardId);
                    w.Write(u.WardAttackCooldown);
                    w.Write(u.AttackSwingRemaining);
                    w.Write(u.LastAttackTick);
                }
                if ((ecoFlags & (1 << 6)) != 0)
                {
                    w.Write(u.Kills);
                    w.Write(u.Deaths);
                    w.Write(u.Assists);
                    w.Write(u.RoundDamageDealt);
                    w.Write(u.TotalDamageDealt);
                    w.Write(u.ZoneContestSeconds);
                }
                w.Write((sbyte)u.PendingItemSlot);
                if (u.PendingItemSlot >= 0)
                {
                    w.Write((byte)u.PendingItemId);
                    Write(w, u.PendingItemPoint);
                    w.Write(u.PendingItemTargetId);
                }
                byte itemCdCount = 0;
                for (int id = 1; id < u.itemCooldowns.Length; id++)
                    if (u.itemCooldowns[id] > 0f) itemCdCount++;
                byte talentFlags = 0;
                if (u.TalentMask != 0) talentFlags |= 1 << 0;
                if (u.WhiteTalentCurrency != 0) talentFlags |= 1 << 1;
                if (u.YellowTalentCurrency != 0) talentFlags |= 1 << 2;
                if (u.RedTalentCurrency != 0) talentFlags |= 1 << 3;
                if (u.GrailYellowTalentGranted) talentFlags |= 1 << 4;
                if (u.LostRoundWhiteTalentsGranted != 0) talentFlags |= 1 << 5;
                if (u.TrainingLevelMode != TrainingLevelMode.Auto) talentFlags |= 1 << 6;
                if (itemCdCount > 0) talentFlags |= 1 << 7;
                w.Write(talentFlags);
                if ((talentFlags & (1 << 0)) != 0) w.Write(u.TalentMask);
                if ((talentFlags & (1 << 1)) != 0) w.Write((ushort)Math.Clamp(u.WhiteTalentCurrency, 0, TalentCatalog.MaxCurrency));
                if ((talentFlags & (1 << 2)) != 0) w.Write((ushort)Math.Clamp(u.YellowTalentCurrency, 0, TalentCatalog.MaxCurrency));
                if ((talentFlags & (1 << 3)) != 0) w.Write((ushort)Math.Clamp(u.RedTalentCurrency, 0, TalentCatalog.MaxCurrency));
                if ((talentFlags & (1 << 5)) != 0) w.Write(u.LostRoundWhiteTalentsGranted);
                if ((talentFlags & (1 << 6)) != 0) w.Write((byte)u.TrainingLevelMode);
                if (itemCdCount > 0)
                {
                    w.Write(itemCdCount);
                    for (int id = 1; id < u.itemCooldowns.Length; id++)
                    {
                        if (u.itemCooldowns[id] <= 0f) continue;
                        w.Write((byte)id);
                        w.Write(u.itemCooldowns[id]);
                    }
                }
                if (includeDeathRecap) u.DeathRecap.Write(w);
            }
            else if (u.Kind == UnitKind.Master)
            {
                byte mFlags = (byte)u.MasterState;
                if (u.MasterUpgraded) mFlags |= 1 << 2;
                if (u.MasterEmpowered) mFlags |= 1 << 3;
                if (u.MasterIsLenCat) mFlags |= 1 << 4;
                if (u.MasterCastFacingLocked) mFlags |= 1 << 5;
                if (u.MasterDirectFacingMove) mFlags |= 1 << 6;
                w.Write(mFlags);
                w.Write((short)u.MasterMana);
                w.Write((short)u.MasterMaxMana);
            }
            else if (u.Kind == UnitKind.Decoy)
            {
                bool hasAttack = u.AttackSwingRemaining > 0f || u.LastAttackTick >= 0;
                w.Write(hasAttack);
                if (hasAttack)
                {
                    w.Write(u.AttackSwingRemaining);
                    w.Write(u.LastAttackTick);
                }
            }
            w.Write(u.LockRemaining);

            byte evMask = 0;
            if (u.LastCastTick >= 0) evMask |= EvCast;
            if (u.LastExecuteTick >= 0) evMask |= EvExecute;
            if (u.LastDashEndTick >= 0) evMask |= EvDashEnd;
            if (u.LastParriedTick >= 0) evMask |= EvParry;
            if (u.LastBlinkTick >= 0) evMask |= EvBlink;
            if (u.LastTeleportTick >= 0) evMask |= EvTeleport;
            if (u.LastDamagedTick >= 0) evMask |= EvDamaged;
            w.Write(evMask);
            if ((evMask & EvCast) != 0) { w.Write((sbyte)u.LastCastAbility); w.Write(u.LastCastTick); w.Write(u.CastSeq); }
            if ((evMask & EvExecute) != 0) { w.Write((sbyte)u.LastExecuteAbility); w.Write(u.LastExecuteTick); w.Write(u.ExecuteSeq); }
            if ((evMask & EvDashEnd) != 0) { w.Write((sbyte)u.LastDashAbility); w.Write((byte)u.LastDashEnd); w.Write(u.LastDashEndTick); w.Write(u.DashEndSeq); }
            if ((evMask & EvParry) != 0) w.Write(u.LastParriedTick);
            if ((evMask & EvBlink) != 0) { w.Write(u.LastBlinkTick); Write(w, u.LastBlinkFrom); }
            if ((evMask & EvTeleport) != 0) w.Write(u.LastTeleportTick);
            if ((evMask & EvDamaged) != 0) w.Write(u.LastDamagedTick);

            if (includeHistory)
            {
                w.Write(u.ViewLag);
                if (IsHistoryStationary(u)) w.Write(HistoryStationary);
                else
                {
                    w.Write(HistoryFull);
                    foreach (var p in u.history) Write(w, p);
                }
            }

            w.Write(u.Knockback != null);
            if (u.Knockback is KnockbackState k)
            {
                Write(w, k.Start);
                Write(w, k.End);
                w.Write(k.Duration);
                w.Write(k.ClockOwnerId);
                w.Write(k.Elapsed);
                w.Write(k.Height);
                w.Write(k.SourceAbilityIndex);
                byte kbFlags = 0;
                if (k.PassThroughTerrain) kbFlags |= 1 << 0;
                if (k.SweepEnemies) kbFlags |= 1 << 1;
                if (k.SuppressImpactCallback) kbFlags |= 1 << 2;
                w.Write(kbFlags);
                if (k.PassThroughTerrain)
                {
                    w.Write(k.StartZone);
                    w.Write(k.StartComponent);
                }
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
                w.Write(u.CastTarget.IsVector);
            }
            w.Write((sbyte)u.PendingCastAbilityIndex);
            if (u.PendingCastAbilityIndex >= 0)
            {
                w.Write(u.PendingCastTargetId);
                w.Write(u.PendingCastIsVector);
                if (u.PendingCastIsVector)
                {
                    Write(w, u.PendingCastVectorOffset);
                    w.Write(u.PendingCastAngle);
                }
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

            w.Write((byte)u.bufferedOrders.Count);
            for (int i = 0; i < u.bufferedOrders.Count; i++)
                WriteBufferedOrder(w, u.bufferedOrders[i]);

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
                w.Write(p.LevelClampDelta);
                w.Write(p.ClashesAtZeroLevel);
                w.Write(p.StopOnHit);
                w.Write(p.NoUnitHits);
                w.Write(p.KeepFacing);
                w.Write(p.HitPerPathSegment);
                if (p.HitPerPathSegment) w.Write(d.HitSegmentIndex);
                w.Write(p.AccelerationDuration);
                w.Write(p.AccelerationStart);
                w.Write((byte)p.TerrainMode);
                w.Write(d.StartZone);
                w.Write(d.StartComponent);
                w.Write(d.Elapsed);
                d.Clock.Write(w);
                w.Write(d.Parried);
                w.Write(d.DealtSkillDamage);
                w.Write(d.IgnoreId);
                w.Write(d.TargetUnitId);
                if (d.TargetUnitId >= 0)
                {
                    w.Write(d.TargetStopDistance);
                    w.Write(d.TargetBehind);
                    w.Write(d.MaxTrackDistance);
                }
                w.Write(u.Dash.hitIds.Count);
                foreach (var id in u.Dash.hitIds) w.Write(id);
                w.Write(d.Waypoints != null);
                if (d.Waypoints != null)
                {
                    w.Write(d.Waypoints.Length);
                    w.Write(d.WaypointIndex);
                    if (!p.HitPerPathSegment) w.Write(d.HitSegmentIndex);
                    Write(w, d.RouteEndFacing);
                    foreach (var point in d.Waypoints) Write(w, point);
                }
                WriteDashHookState(w, d);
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

        void ReadUnitState(BinaryReader r, Unit u, bool hasHistory, bool hasDeathRecap, bool compactDead)
        {
            if (compactDead)
            {
                u.Position = ReadFiniteVector(r, "position");
                u.Health = 0f;
                u.MoveSpeed = 0f;
                u.BaseTimeScale = 1f;
                u.ClearAllChannelMultipliers();
                u.Facing = Vector2.UnitX;
                u.FacingGoal = Vector2.UnitX;
                u.TurnRate = 0.6f;
                u.BaseStrength = 0f;
                u.BaseAgility = 0f;
                u.BaseIntelligence = 0f;
                u.MagicResistance = 0f;
                u.MasterUnitId = -1;
                u.AttackSwingRemaining = 0f;
                u.LastAttackTick = -1;
                u.LockRemaining = 0f;
                u.LastCastAbility = -1;
                u.LastCastTick = -1;
                u.CastSeq = 0;
                u.LastExecuteAbility = -1;
                u.LastExecuteTick = -1;
                u.ExecuteSeq = 0;
                u.LastDashAbility = -1;
                u.LastDashEnd = default;
                u.LastDashEndTick = -1;
                u.DashEndSeq = 0;
                u.LastParriedTick = -1;
                u.LastBlinkTick = -1;
                u.LastBlinkFrom = default;
                u.LastTeleportTick = -1;
                u.LastDamagedTick = -1;
                u.ViewLag = 0f;
                u.Knockback = null;
                u.MoveTarget = null;
                u.Casting = null;
                u.CastRemaining = 0f;
                u.CastTarget = default;
                u.ClearPendingCast();
                for (int i = 0; i < u.abilities.Count; i++)
                {
                    u.abilities[i].CooldownRemaining = 0f;
                    u.abilities[i].ResetSnapshotState();
                }
                u.bufferedOrders.Clear();
                u.Dash = null;
                if (u.modifiers.Count > 0)
                {
                    for (int i = 0; i < u.modifiers.Count; i++)
                        u.ReturnPooledModifier(u.modifiers[i]);
                    u.modifiers.Clear();
                }
                for (int i = 0; i < u.abilities.Count; i++) u.abilities[i].ValidateSnapshotState(u);
                return;
            }
            u.Position = ReadFiniteVector(r, "position");
            u.Health = ReadFiniteNonNegative(r, "health");
            u.MoveSpeed = ReadFiniteNonNegative(r, "move speed");
            float ts = r.ReadSingle();
            if (!(ts > 0f) || float.IsInfinity(ts)) throw new InvalidDataException("Bad time scale.");
            u.BaseTimeScale = ts;
            byte channelMask = r.ReadByte();
            if ((channelMask & ~((1 << Unit.TimeChannelCount) - 1)) != 0) throw new InvalidDataException("Bad channel mask.");
            for (int c = 0; c < Unit.TimeChannelCount; c++)
            {
                if ((channelMask & (1 << c)) == 0) { u.channelScales[c] = 1f; continue; }
                float cs = r.ReadSingle();
                if (!(cs > 0f) || float.IsInfinity(cs)) throw new InvalidDataException("Bad channel time scale.");
                u.channelScales[c] = Math.Max(cs, 0.0001f);
            }
            u.Facing = ReadDirection(r);
            u.FacingGoal = ReadDirection(r);
            u.TurnRate = ReadFiniteNonNegative(r, "turn rate");
            u.BaseStrength = ReadFiniteNonNegative(r, "strength");
            u.BaseAgility = ReadFiniteNonNegative(r, "agility");
            u.BaseIntelligence = ReadFiniteNonNegative(r, "intelligence");
            float mr = r.ReadSingle();
            if (!float.IsFinite(mr) || mr < -1f || mr > 1f) throw new InvalidDataException("Bad magic resistance.");
            u.MagicResistance = mr;
            int masterId = r.ReadInt32();
            if (masterId < -1 || masterId >= units.Count) throw new InvalidDataException("Bad master id.");
            u.MasterUnitId = masterId;
            if (u.Kind == UnitKind.Hero)
            {
                byte ecoFlags = r.ReadByte();
                u.Gold = (ecoFlags & (1 << 0)) != 0 ? r.ReadInt32() : 0;
                if (u.Gold < 0 || u.Gold > 10_000_000) throw new InvalidDataException("Bad hero gold.");
                u.GrailShards = (ecoFlags & (1 << 1)) != 0 ? r.ReadUInt16() : 0;
                u.GrailBoonsMask = (ecoFlags & (1 << 2)) != 0 ? r.ReadByte() : (byte)0;
                if (u.GrailBoonsMask > 0x0F) throw new InvalidDataException("Bad grail boon mask.");
                u.RoundRevivePending = (ecoFlags & (1 << 3)) != 0;
                ushort itemMask = (ecoFlags & (1 << 4)) != 0 ? r.ReadUInt16() : (ushort)0;
                if ((itemMask & ~((1 << ItemCatalog.TotalSlotCount) - 1)) != 0)
                    throw new InvalidDataException("Bad inventory mask.");
                for (int s = 0; s < u.inventory.Length; s++)
                {
                    if ((itemMask & (1 << s)) == 0) { u.inventory[s].Clear(); continue; }
                    byte rawId = r.ReadByte();
                    bool projected = (rawId & 0x80) != 0;
                    byte idByte = (byte)(rawId & 0x7F);
                    ushort charges = r.ReadUInt16();
                    float cd = ReadFiniteNonNegative(r, "item cooldown");
                    if (idByte == 0 || idByte > (byte)ItemCatalog.MaxItemId)
                        throw new InvalidDataException("Bad item id.");
                    u.inventory[s] = new ItemSlot { Id = (ItemId)idByte, Charges = charges, CooldownRemaining = cd, Projected = projected };
                }
                if ((ecoFlags & (1 << 7)) != 0)
                {
                    ushort refundMask = r.ReadUInt16();
                    if ((refundMask & ~itemMask) != 0) throw new InvalidDataException("Bad item refund mask.");
                    for (int s = 0; s < u.inventory.Length; s++)
                        if ((refundMask & (1 << s)) != 0)
                        {
                            u.inventory[s].RefundRemaining = ReadFiniteNonNegative(r, "item refund");
                            ushort refundCharges = r.ReadUInt16();
                            int refundUnitCost = r.ReadInt32();
                            if (ItemCatalog.IsStackable(u.inventory[s].Id) && refundCharges > u.inventory[s].Charges)
                                throw new InvalidDataException("Bad item refund charges.");
                            if (refundUnitCost < 0 || refundUnitCost > 10_000_000)
                                throw new InvalidDataException("Bad item refund cost.");
                            u.inventory[s].RefundCharges = refundCharges;
                            u.inventory[s].RefundUnitCost = refundUnitCost;
                        }
                }
                if ((ecoFlags & (1 << 5)) != 0)
                {
                    int wardId = r.ReadInt32();
                    float wardCd = ReadFiniteNonNegative(r, "ward attack cooldown");
                    float swingRem = ReadFiniteNonNegative(r, "attack swing remaining");
                    long attackTick = r.ReadInt64();
                    if (wardId < -1 || wardId >= units.Count) throw new InvalidDataException("Bad attack target.");
                    if (attackTick < -1 || attackTick > Tick) throw new InvalidDataException("Bad attack tick.");
                    u.AttackWardId = wardId;
                    u.WardAttackCooldown = wardCd;
                    u.AttackSwingRemaining = swingRem;
                    u.LastAttackTick = attackTick;
                }
                else
                {
                    u.AttackWardId = -1;
                    u.WardAttackCooldown = 0f;
                    u.AttackSwingRemaining = 0f;
                    u.LastAttackTick = -1;
                }
                if ((ecoFlags & (1 << 6)) != 0)
                {
                    u.Kills = r.ReadUInt16();
                    u.Deaths = r.ReadUInt16();
                    u.Assists = r.ReadUInt16();
                    u.RoundDamageDealt = ReadFiniteNonNegative(r, "round damage");
                    u.TotalDamageDealt = ReadFiniteNonNegative(r, "total damage");
                    u.ZoneContestSeconds = ReadFiniteNonNegative(r, "zone contest seconds");
                }
                else
                {
                    u.Kills = 0;
                    u.Deaths = 0;
                    u.Assists = 0;
                    u.RoundDamageDealt = 0f;
                    u.TotalDamageDealt = 0f;
                    u.ZoneContestSeconds = 0f;
                }
                sbyte pendingSlot = r.ReadSByte();
                if (pendingSlot == -1)
                {
                    u.ClearPendingItem();
                }
                else
                {
                    if (pendingSlot < 0 || pendingSlot >= ItemCatalog.MainSlotCount)
                        throw new InvalidDataException("Bad pending item slot.");
                    byte pId = r.ReadByte();
                    if (pId == 0 || pId > (byte)ItemCatalog.MaxItemId)
                        throw new InvalidDataException("Bad pending item id.");
                    var pPoint = ReadFiniteVector(r, "pending item point");
                    int pTarget = r.ReadInt32();
                    if (pTarget < -1 || pTarget >= units.Count)
                        throw new InvalidDataException("Bad pending item target.");
                    u.PendingItemSlot = pendingSlot;
                    u.PendingItemId = (ItemId)pId;
                    u.PendingItemPoint = pPoint;
                    u.PendingItemTargetId = pTarget;
                }
                byte talentFlags = r.ReadByte();
                ushort talentMask = (talentFlags & (1 << 0)) != 0 ? r.ReadUInt16() : (ushort)0;
                if ((talentMask & ~TalentCatalog.ValidMask) != 0) throw new InvalidDataException("Bad talent mask.");
                ushort whiteCur = (talentFlags & (1 << 1)) != 0 ? r.ReadUInt16() : (ushort)0;
                ushort yellowCur = (talentFlags & (1 << 2)) != 0 ? r.ReadUInt16() : (ushort)0;
                ushort redCur = (talentFlags & (1 << 3)) != 0 ? r.ReadUInt16() : (ushort)0;
                byte lostRoundWhite = (talentFlags & (1 << 5)) != 0 ? r.ReadByte() : (byte)0;
                byte trainLvl = (talentFlags & (1 << 6)) != 0 ? r.ReadByte() : (byte)0;
                if (whiteCur > TalentCatalog.MaxCurrency || yellowCur > TalentCatalog.MaxCurrency || redCur > TalentCatalog.MaxCurrency)
                    throw new InvalidDataException("Bad talent currency.");
                if (lostRoundWhite > TalentCatalog.MaxLostRoundWhiteTalents)
                    throw new InvalidDataException("Bad lost-round white talent count.");
                if (trainLvl > (byte)TrainingLevelMode.Bonus4)
                    throw new InvalidDataException("Bad training level mode.");
                u.TalentMask = talentMask;
                u.WhiteTalentCurrency = whiteCur;
                u.YellowTalentCurrency = yellowCur;
                u.RedTalentCurrency = redCur;
                u.GrailYellowTalentGranted = (talentFlags & (1 << 4)) != 0;
                u.LostRoundWhiteTalentsGranted = lostRoundWhite;
                u.TrainingLevelMode = (TrainingLevelMode)trainLvl;
                u.ClearItemCooldowns();
                if ((talentFlags & (1 << 7)) != 0)
                {
                    byte itemCdCount = r.ReadByte();
                    if (itemCdCount > (byte)ItemCatalog.MaxItemId)
                        throw new InvalidDataException("Bad item cooldown count.");
                    for (int k = 0; k < itemCdCount; k++)
                    {
                        byte cdId = r.ReadByte();
                        float cdRem = ReadFiniteNonNegative(r, "persistent item cooldown");
                        if (cdId == 0 || cdId > (byte)ItemCatalog.MaxItemId || cdRem <= 0f)
                            throw new InvalidDataException("Bad persistent item cooldown.");
                        u.itemCooldowns[cdId] = cdRem;
                    }
                }
                if (hasDeathRecap) u.DeathRecap.Read(r, units.Count);
            }
            else if (u.Kind == UnitKind.Master)
            {
                byte mFlags = r.ReadByte();
                byte mState = (byte)(mFlags & 0x3);
                if (mState > (byte)MasterState.LenLastStand) throw new InvalidDataException("Bad master state.");
                u.MasterState = (MasterState)mState;
                u.MasterUpgraded = (mFlags & (1 << 2)) != 0;
                u.MasterEmpowered = (mFlags & (1 << 3)) != 0;
                u.MasterIsLenCat = (mFlags & (1 << 4)) != 0;
                u.MasterCastFacingLocked = (mFlags & (1 << 5)) != 0;
                u.MasterDirectFacingMove = (mFlags & (1 << 6)) != 0;
                int mana = r.ReadInt16(), maxMana = r.ReadInt16();
                if (maxMana < 0 || maxMana > 100 || mana < 0 || mana > maxMana)
                    throw new InvalidDataException("Bad master mana.");
                u.MasterMana = mana;
                u.MasterMaxMana = maxMana;
            }
            else if (u.Kind == UnitKind.Decoy)
            {
                if (r.ReadBoolean())
                {
                    float swingRem = ReadFiniteNonNegative(r, "decoy attack swing remaining");
                    long attackTick = r.ReadInt64();
                    if (attackTick < -1 || attackTick > Tick) throw new InvalidDataException("Bad decoy attack tick.");
                    u.AttackSwingRemaining = swingRem;
                    u.LastAttackTick = attackTick;
                }
                else
                {
                    u.AttackSwingRemaining = 0f;
                    u.LastAttackTick = -1;
                }
            }
            u.LockRemaining = ReadFiniteNonNegative(r, "lock");

            byte evMask = r.ReadByte();
            if ((evMask & EvCast) != 0)
            {
                u.LastCastAbility = ReadAbilityIndexByte(r, u);
                u.LastCastTick = ReadEventTick(r);
                u.CastSeq = r.ReadInt32();
                if (u.CastSeq < 0) throw new InvalidDataException("Bad cast seq.");
            }
            else { u.LastCastAbility = -1; u.LastCastTick = -1; u.CastSeq = 0; }
            if ((evMask & EvExecute) != 0)
            {
                u.LastExecuteAbility = ReadAbilityIndexByte(r, u);
                u.LastExecuteTick = ReadEventTick(r);
                u.ExecuteSeq = r.ReadInt32();
                if (u.ExecuteSeq < 0) throw new InvalidDataException("Bad execute seq.");
            }
            else { u.LastExecuteAbility = -1; u.LastExecuteTick = -1; u.ExecuteSeq = 0; }
            if ((evMask & EvDashEnd) != 0)
            {
                u.LastDashAbility = ReadAbilityIndexByte(r, u);
                byte dashEnd = r.ReadByte();
                u.LastDashEnd = dashEnd <= (byte)DashEnd.Parried ? (DashEnd)dashEnd : throw new InvalidDataException("Bad dash end.");
                u.LastDashEndTick = ReadEventTick(r);
                u.DashEndSeq = r.ReadInt32();
                if (u.DashEndSeq < 0) throw new InvalidDataException("Bad dash end seq.");
            }
            else { u.LastDashAbility = -1; u.LastDashEnd = default; u.LastDashEndTick = -1; u.DashEndSeq = 0; }
            u.LastParriedTick = (evMask & EvParry) != 0 ? ReadEventTick(r) : -1;
            if ((evMask & EvBlink) != 0) { u.LastBlinkTick = ReadEventTick(r); u.LastBlinkFrom = ReadFiniteVector(r, "blink origin"); }
            else { u.LastBlinkTick = -1; u.LastBlinkFrom = default; }
            u.LastTeleportTick = (evMask & EvTeleport) != 0 ? ReadEventTick(r) : -1;
            u.LastDamagedTick = (evMask & EvDamaged) != 0 ? ReadEventTick(r) : -1;

            if (hasHistory)
            {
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
                else
                {
                    throw new InvalidDataException("Bad history mode.");
                }
            }
            else
            {
                u.ViewLag = 0f;
            }

            if (r.ReadBoolean())
            {
                var start = ReadFiniteVector(r, "knockback start");
                var end = ReadFiniteVector(r, "knockback end");
                float duration = r.ReadSingle();
                int owner = r.ReadInt32();
                float elapsed = ReadFiniteNonNegative(r, "knockback elapsed");
                float height = ReadFiniteNonNegative(r, "knockback height");
                int sourceAbility = r.ReadInt32();
                byte kbFlags = r.ReadByte();
                if ((kbFlags & ~0x07) != 0) { u.Knockback = null; throw new InvalidDataException("Bad knockback flags."); }
                bool passThrough = (kbFlags & (1 << 0)) != 0;
                bool sweepEnemies = (kbFlags & (1 << 1)) != 0;
                bool suppressImpact = (kbFlags & (1 << 2)) != 0;
                byte kbZone = passThrough ? r.ReadByte() : (byte)0;
                ushort kbComp = passThrough ? r.ReadUInt16() : (ushort)0;
                var kbOwner = GetUnit(owner);
                if (!(duration > 0f) || float.IsInfinity(duration) || height > 5000f
                    || kbOwner == null || sourceAbility < -1 || sourceAbility >= kbOwner.abilities.Count
                    || (passThrough && kbZone > MapNavGrid.MaxZoneId))
                {
                    u.Knockback = null;
                    throw new InvalidDataException("Bad knockback.");
                }
                if (u.Knockback is KnockbackState kb && kb.Start == start && kb.End == end
                    && kb.Duration == duration && kb.ClockOwnerId == owner && kb.Height == height
                    && kb.SourceAbilityIndex == sourceAbility && kb.PassThroughTerrain == passThrough
                    && kb.StartZone == kbZone && kb.StartComponent == kbComp && kb.SweepEnemies == sweepEnemies)
                {
                    kb.Elapsed = elapsed;
                    kb.SuppressImpactCallback = suppressImpact;
                }
                else
                    u.Knockback = new KnockbackState(start, end, duration, owner, elapsed, height, sourceAbility, passThrough, kbZone, kbComp, sweepEnemies, suppressImpact);
            }
            else
            {
                u.Knockback = null;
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
                bool castVector = r.ReadBoolean();
                if (!float.IsFinite(castAngle)) throw new InvalidDataException("Bad cast angle.");
                u.CastTarget = new CastTarget(castPoint, castUnit, castAngle, castVector);
            }
            else if (casting == -1)
            {
                u.Casting = null;
                u.CastRemaining = 0f;
                u.CastTarget = default;
            }
            else throw new InvalidDataException("Bad casting index.");

            sbyte pendingCast = r.ReadSByte();
            if (pendingCast == -1)
            {
                u.ClearPendingCast();
            }
            else
            {
                int pendingIdx = CheckIndex(pendingCast, u.abilities.Count);
                int pendingTarget = r.ReadInt32();
                if (pendingTarget < 0 || pendingTarget >= units.Count)
                    throw new InvalidDataException("Bad pending cast target.");
                bool pendingVec = r.ReadBoolean();
                Vector2 pendingOff = default;
                float pendingAng = 0f;
                if (pendingVec)
                {
                    pendingOff = ReadFiniteVector(r, "pending cast offset");
                    pendingAng = r.ReadSingle();
                    if (!float.IsFinite(pendingAng)) throw new InvalidDataException("Bad pending cast angle.");
                }
                u.PendingCastAbilityIndex = pendingIdx;
                u.PendingCastTargetId = pendingTarget;
                u.PendingCastIsVector = pendingVec;
                u.PendingCastVectorOffset = pendingOff;
                u.PendingCastAngle = pendingAng;
            }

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

            int bufferedCount = r.ReadByte();
            if (bufferedCount > Unit.MaxBufferedOrders || (!u.IsAlive && bufferedCount != 0))
                throw new InvalidDataException("Bad buffered order count.");
            u.bufferedOrders.Clear();
            for (int i = 0; i < bufferedCount; i++)
                u.bufferedOrders.Add(ReadBufferedOrder(r, this, u, allowNone: false, allowPassiveCast: false, errMsg: "Bad buffered unit order."));

            if (r.ReadBoolean())
            {
                try
                {
                    var destination = ReadFiniteVector(r, "dash destination");
                    float speed = r.ReadSingle();
                    int ability = ReadAbilityIndex(r, u);
                    var p = new DashParams
                    {
                        Duration = r.ReadSingle(), HitRadius = ReadFiniteNonNegative(r, "hit radius"),
                        ForwardRadius = r.ReadSingle(), FrontOnly = r.ReadBoolean(),
                        CollisionRadius = ReadFiniteNonNegative(r, "collision radius"), Level = r.ReadInt32(),
                        LevelClampDelta = r.ReadSByte(), ClashesAtZeroLevel = r.ReadBoolean(),
                        StopOnHit = r.ReadBoolean(), NoUnitHits = r.ReadBoolean(), KeepFacing = r.ReadBoolean(),
                    };
                    p.HitPerPathSegment = r.ReadBoolean();
                    int hitSegment = p.HitPerPathSegment ? r.ReadInt32() : -1;
                    p.AccelerationDuration = r.ReadSingle(); p.AccelerationStart = r.ReadSingle();
                    byte terrainByte = r.ReadByte();
                    if (!(speed > 0f) || float.IsInfinity(speed) || float.IsNaN(p.Duration) || !(p.Duration >= 0f)
                        || !float.IsFinite(p.ForwardRadius) || p.Level < 0 || p.Level > 6
                        || p.LevelClampDelta < -5 || p.LevelClampDelta > 5
                        || !(p.AccelerationDuration >= 0f) || float.IsInfinity(p.AccelerationDuration)
                        || !(p.AccelerationStart >= 0f && p.AccelerationStart <= 1f)
                        || terrainByte > (byte)DashTerrainMode.PassThroughAndSettle)
                        throw new InvalidDataException("Bad dash.");
                    p.TerrainMode = (DashTerrainMode)terrainByte;
                    byte startZone = r.ReadByte();
                    ushort startComp = r.ReadUInt16();
                    if (startZone > MapNavGrid.MaxZoneId) throw new InvalidDataException("Bad dash start zone.");
                    float elapsed = ReadFiniteNonNegative(r, "dash elapsed");
                    var clock = AttackClock.ReadInto(r, this, nextAttackId, u.Dash?.Clock);
                    bool parried = r.ReadBoolean();
                    bool dealtSkillDamage = r.ReadBoolean();
                    int ignore = r.ReadInt32();
                    if (ignore != -1 && GetUnit(ignore) == null) throw new InvalidDataException("Bad dash ignore.");
                    int targetId = r.ReadInt32();
                    if (targetId != -1 && GetUnit(targetId) == null) throw new InvalidDataException("Bad dash target.");
                    float targetStopDistance = targetId >= 0 ? ReadFiniteNonNegative(r, "dash target stop distance") : 0f;
                    bool targetBehind = targetId >= 0 && r.ReadBoolean();
                    float maxTrackDistance = targetId >= 0 ? ReadFiniteNonNegative(r, "dash max track distance") : 0f;

                    var dash = u.Dash;
                    if (dash == null) dash = new DashState(destination, speed, ability, p) { Elapsed = elapsed, HitSegmentIndex = hitSegment };
                    else dash.ResetFromSnapshot(destination, speed, ability, p, elapsed, hitSegment);
                    dash.StartZone = startZone;
                    dash.StartComponent = startComp;
                    dash.Clock = clock;
                    dash.Parried = parried;
                    dash.DealtSkillDamage = dealtSkillDamage;
                    dash.IgnoreId = ignore;
                    dash.TargetUnitId = targetId;
                    dash.TargetStopDistance = targetStopDistance;
                    dash.TargetBehind = targetBehind;
                    dash.MaxTrackDistance = maxTrackDistance;
                    ReadTargetIds(r, this, dash.hitIds, strictLessThanUnitCount: false, errMsg: "Bad dash hit target.");
                    if (r.ReadBoolean())
                    {
                        int pointCount = r.ReadInt32(), index = r.ReadInt32();
                        if (!p.HitPerPathSegment) hitSegment = r.ReadInt32();
                        var facing = ReadFiniteVector(r, "route facing");
                        if (pointCount < 1 || pointCount > 64 || index < 0 || index >= pointCount)
                            throw new InvalidDataException("Bad dash route.");
                        if (hitSegment < -1 || hitSegment > index)
                            throw new InvalidDataException("Bad dash hit segment.");
                        dash.HitSegmentIndex = hitSegment;
                        if (dash.Waypoints == null || dash.Waypoints.Length != pointCount)
                            dash.Waypoints = new Vector2[pointCount];
                        dash.WaypointIndex = index;
                        dash.RouteEndFacing = facing;
                        dash.Segments ??= new List<DashSegment>();
                        for (int i = 0; i < pointCount; i++)
                            dash.Waypoints[i] = ReadFiniteVector(r, "dash waypoint");
                        if (dash.Waypoints[index] != destination) throw new InvalidDataException("Bad dash route destination.");
                    }
                    else
                    {
                        dash.Waypoints = null;
                        dash.Segments = null;
                    }
                    ReadDashHookState(r, u, dash);
                    u.Dash = dash;
                }
                catch
                {
                    u.Dash = null;
                    throw;
                }
            }
            else
            {
                u.Dash = null;
            }

            int modifiers = CheckCount(r.ReadInt32(), -1);
            for (int i = 0; i < modifiers; i++)
            {
                int modTypeId = r.ReadInt32();
                Modifier m = null;
                if (i < u.modifiers.Count)
                {
                    if (ModifierTypes.IdOf(u.modifiers[i]) == modTypeId)
                    {
                        m = u.modifiers[i];
                    }
                    else
                    {
                        for (int j = i + 1; j < u.modifiers.Count; j++)
                        {
                            if (ModifierTypes.IdOf(u.modifiers[j]) == modTypeId)
                            {
                                m = u.modifiers[j];
                                u.modifiers[j] = u.modifiers[i];
                                u.modifiers[i] = m;
                                break;
                            }
                        }
                        if (m == null)
                        {
                            m = u.RentPooledModifier(modTypeId) ?? ModifierTypes.Create(modTypeId);
                            var displaced = u.modifiers[i];
                            u.modifiers[i] = m;
                            u.modifiers.Add(displaced);
                        }
                    }
                }
                else
                {
                    m = u.RentPooledModifier(modTypeId) ?? ModifierTypes.Create(modTypeId);
                    u.modifiers.Add(m);
                }
                m.Parent = u;
                m.Caster = GetUnit(r.ReadInt32());
                m.Remaining = ReadFiniteNonNegative(r, "modifier remaining");
                m.Read(r);
            }
            if (u.modifiers.Count > modifiers)
            {
                for (int i = modifiers; i < u.modifiers.Count; i++)
                    u.ReturnPooledModifier(u.modifiers[i]);
                u.modifiers.RemoveRange(modifiers, u.modifiers.Count - modifiers);
            }
            for (int i = 0; i < u.abilities.Count; i++) u.abilities[i].ValidateSnapshotState(u);
        }

        static bool IsHistoryStationary(Unit u)
        {
            var pos = u.Position;
            for (int i = 0; i < u.history.Length; i++)
                if (u.history[i] != pos) return false;
            return true;
        }

        static void Write(BinaryWriter w, Vector2 v) { w.Write(v.X); w.Write(v.Y); }
        static Vector2 ReadVector(BinaryReader r) => new Vector2(r.ReadSingle(), r.ReadSingle());
        static Vector2 ReadFiniteVector(BinaryReader r, string name) { var v = ReadVector(r); return IsFinite(v) ? v : throw new InvalidDataException($"Bad {name}."); }
        static float ReadFiniteNonNegative(BinaryReader r, string name) { float v = r.ReadSingle(); return v >= 0f && !float.IsInfinity(v) ? v : throw new InvalidDataException($"Bad {name}."); }
        long ReadEventTick(BinaryReader r) { long tick = r.ReadInt64(); return tick >= -1 && tick <= Tick ? tick : throw new InvalidDataException("Bad event tick."); }

        static Vector2 ReadDirection(BinaryReader r)
        {
            var v = ReadVector(r);
            float lenSq = v.LengthSquared();
            if (!IsFinite(v) || lenSq <= 1e-6f) throw new InvalidDataException("Bad direction.");
            return MathF.Abs(lenSq - 1f) <= 1e-5f ? v : v / MathF.Sqrt(lenSq);
        }

        static int ReadAbilityIndex(BinaryReader r, Unit u) { int index = r.ReadInt32(); return index == -1 ? -1 : CheckIndex(index, u.abilities.Count); }
        static int ReadAbilityIndexByte(BinaryReader r, Unit u) { int index = r.ReadSByte(); return index == -1 ? -1 : CheckIndex(index, u.abilities.Count); }
        static int CheckIndex(int index, int count) => index >= 0 && index < count ? index : throw new InvalidDataException($"Bad index {index}.");
        // expected < 0: any count up to a sane limit.
        static int CheckCount(int count, int expected) => count >= 0 && count <= 4096 && (expected < 0 || count == expected) ? count : throw new InvalidDataException($"Bad count {count}.");
        internal static void WriteTargetIds(BinaryWriter w, IReadOnlyList<int> ids) { w.Write(ids.Count); for (int i = 0; i < ids.Count; i++) w.Write(ids[i]); }

        internal static void ReadTargetIds(BinaryReader r, Simulation sim, List<int> ids,
            int forbidId = -1, bool unique = false, bool strictLessThanUnitCount = false, string errMsg = "Bad target id.")
        {
            ids.Clear();
            int count = r.ReadInt32();
            int max = strictLessThanUnitCount ? sim.units.Count - 1 : sim.units.Count;
            if (count < 0 || count > max) throw new InvalidDataException(errMsg);
            for (int i = 0; i < count; i++)
            {
                int id = r.ReadInt32();
                if (id == forbidId || sim.GetUnit(id) == null || (unique && ids.Contains(id)))
                    throw new InvalidDataException(errMsg);
                ids.Add(id);
            }
        }

        internal static void WriteBufferedOrder(BinaryWriter w, Order o)
        {
            byte kindByte = (byte)o.Kind;
            if (o.Kind == OrderKind.Cast && o.IsVector) kindByte |= 0x20;
            w.Write(kindByte);
            if (o.Kind == OrderKind.None) return;
            w.Write(o.AbilityIndex);
            w.Write(o.Point.X);
            w.Write(o.Point.Y);
            w.Write(o.TargetUnitId);
            w.Write(o.Angle);
        }

        internal static Order ReadBufferedOrder(BinaryReader r, Simulation sim, Unit caster, bool allowNone = false,
            bool allowPassiveCast = false, string errMsg = "Bad buffered order.")
        {
            byte rawKind = r.ReadByte();
            bool isVector = (rawKind & 0x20) != 0;
            var kind = (OrderKind)(rawKind & 0x1F);
            if ((rawKind & 0xC0) != 0 || (isVector && kind != OrderKind.Cast))
                throw new InvalidDataException(errMsg);
            if (allowNone && kind == OrderKind.None) return Order.None;
            int ability = r.ReadInt32();
            var point = new Vector2(r.ReadSingle(), r.ReadSingle());
            int target = r.ReadInt32();
            float angle = r.ReadSingle();
            if ((kind != OrderKind.Move && kind != OrderKind.AttackMove && kind != OrderKind.Cast && kind != OrderKind.Interact)
                || !IsFinite(point) || !float.IsFinite(angle)
                || (kind == OrderKind.Cast && (ability < 0 || ability >= caster.Abilities.Count || (!allowPassiveCast && caster.Abilities[ability].IsPassiveFor(caster) && !caster.Abilities[ability].HasActiveForm)))
                || (target != -1 && sim.GetUnit(target) == null))
                throw new InvalidDataException(errMsg);
            return new Order(kind, point, ability, target, angle, isVector: isVector);
        }
    }
}
