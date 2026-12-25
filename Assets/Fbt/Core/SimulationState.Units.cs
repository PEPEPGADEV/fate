using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class Simulation
    {
        const float DefaultUnitTurnRate = 0.6f;
        const byte UnitFlagTimeScale = 1 << 0;
        const byte UnitFlagTurnRate = 1 << 1;
        const byte UnitFlagMasterId = 1 << 2;
        const byte UnitFlagLock = 1 << 3;
        const byte UnitFlagChannels = 1 << 4;
        const byte UnitFlagBaseStats = 1 << 5;
        const byte UnitFlagBaseMagicRes = 1 << 6;
        const byte UnitFlagFacingGoalDiffers = 1 << 7;

        const byte Dash1KeepFacing = 1 << 0;
        const byte Dash1ClashesAtZero = 1 << 1;
        const byte Dash1HitPerSegment = 1 << 2;
        const byte Dash1ClampDelta = 1 << 3;
        const byte Dash1Parried = 1 << 4;
        const byte Dash1DealtSkillDamage = 1 << 5;
        const byte Dash1ClashScale = 1 << 6;
        const byte Dash1IsRouted = 1 << 7;

        const byte Dash2ForwardRadius = 1 << 0;
        const byte Dash2NonDefaultCollision = 1 << 1;
        const byte Dash2Accel = 1 << 2;
        const byte Dash2IgnoreId = 1 << 3;
        const byte Dash2Target = 1 << 4;
        const byte Dash2HitIds = 1 << 5;
        const byte Dash2Cast = 1 << 6;
        const byte Dash2ClashedIds = 1 << 7;

        const float TwoPi = MathF.PI * 2f;
        const float AngleToUShort = 65536f / TwoPi;
        const float UShortToAngle = TwoPi / 65536f;

        static bool CanUseCompactDeadTemporaryState(Unit u)
        {
            if (u.IsAlive || u.Kind == UnitKind.Hero || u.Kind == UnitKind.Master) return false;
            if (u.modifiers.Count != 0 || u.Dash != null || u.Knockback != null || u.MoveTarget.HasValue
                || u.Casting != null || u.PendingCastAbilityIndex >= 0 || u.bufferedOrders.Count != 0
                || u.LockRemaining != 0f || u.MasterUnitId != -1
                || u.AttackWardId != -1 || u.WardAttackCooldown != 0f)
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
            if (compactDead) return;
            byte channelMask = 0;
            for (int c = 0; c < Unit.TimeChannelCount; c++)
                if (u.channelScales[c] != 1f) channelMask |= (byte)(1 << c);
            bool quantizeDir = !includeHistory;
            ushort facingQ = quantizeDir ? QuantizeDirection(u.Facing) : (ushort)0;
            ushort facingGoalQ = quantizeDir ? QuantizeDirection(u.FacingGoal) : (ushort)0;
            bool goalDiffers = quantizeDir ? (facingGoalQ != facingQ) : (u.FacingGoal != u.Facing);
            bool hasBaseStats = u.BaseStrength != 0f || u.BaseAgility != 0f || u.BaseIntelligence != 0f;
            bool hasBaseMr = u.BaseMagicResistance != 0f;
            byte unitFlags = 0;
            if (u.BaseTimeScale != 1f) unitFlags |= UnitFlagTimeScale;
            if (u.TurnRate != DefaultUnitTurnRate) unitFlags |= UnitFlagTurnRate;
            if (u.MasterUnitId >= 0) unitFlags |= UnitFlagMasterId;
            if (u.LockRemaining > 0f) unitFlags |= UnitFlagLock;
            if (channelMask != 0) unitFlags |= UnitFlagChannels;
            if (hasBaseStats) unitFlags |= UnitFlagBaseStats;
            if (hasBaseMr) unitFlags |= UnitFlagBaseMagicRes;
            if (goalDiffers) unitFlags |= UnitFlagFacingGoalDiffers;
            w.Write(unitFlags);
            Write(w, u.Position);
            w.Write(u.Health);
            w.Write(u.MoveSpeed);
            if ((unitFlags & UnitFlagTimeScale) != 0) w.Write(u.BaseTimeScale);
            if ((unitFlags & UnitFlagChannels) != 0)
            {
                w.Write(channelMask);
                for (int c = 0; c < Unit.TimeChannelCount; c++)
                    if ((channelMask & (1 << c)) != 0) w.Write(u.channelScales[c]);
            }
            if (quantizeDir) w.Write(facingQ);
            else Write(w, u.Facing);
            if (goalDiffers)
            {
                if (quantizeDir) w.Write(facingGoalQ);
                else Write(w, u.FacingGoal);
            }
            if ((unitFlags & UnitFlagTurnRate) != 0) w.Write(u.TurnRate);
            if (hasBaseStats)
            {
                w.Write(u.BaseStrength);
                w.Write(u.BaseAgility);
                w.Write(u.BaseIntelligence);
            }
            if (hasBaseMr) w.Write(u.BaseMagicResistance);
            if ((unitFlags & UnitFlagMasterId) != 0) w.Write((short)u.MasterUnitId);
            if ((unitFlags & UnitFlagLock) != 0) w.Write(u.LockRemaining);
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
                if (u.Gold != 0) WriteVarUInt(w, (uint)Math.Max(0, u.Gold));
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
                    w.Write((short)u.AttackWardId);
                    w.Write(u.WardAttackCooldown);
                    w.Write(u.AttackSwingRemaining);
                    WriteNullableTick(w, u.LastAttackTick);
                }
                if ((ecoFlags & (1 << 6)) != 0)
                {
                    WriteVarUInt(w, u.Kills);
                    WriteVarUInt(w, u.Deaths);
                    WriteVarUInt(w, u.Assists);
                    w.Write(u.RoundDamageDealt);
                    w.Write(u.TotalDamageDealt);
                    w.Write(u.ZoneContestSeconds);
                }
                w.Write((sbyte)u.PendingItemSlot);
                if (u.PendingItemSlot >= 0)
                {
                    w.Write((byte)u.PendingItemId);
                    Write(w, u.PendingItemPoint);
                    w.Write((short)u.PendingItemTargetId);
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
                byte decoyFlags = 0;
                if (u.AttackSwingRemaining > 0f || u.LastAttackTick >= 0) decoyFlags |= 1 << 0;
                if (u.AttackWardId >= 0 || u.WardAttackCooldown > 0f) decoyFlags |= 1 << 1;
                w.Write(decoyFlags);
                if ((decoyFlags & (1 << 0)) != 0)
                {
                    w.Write(u.AttackSwingRemaining);
                    WriteNullableTick(w, u.LastAttackTick);
                }
                if ((decoyFlags & (1 << 1)) != 0)
                {
                    w.Write((short)u.AttackWardId);
                    w.Write(u.WardAttackCooldown);
                }
            }

            byte evMask = 0;
            if (u.LastCastTick >= 0) evMask |= EvCast;
            if (u.LastExecuteTick >= 0) evMask |= EvExecute;
            if (u.LastDashEndTick >= 0) evMask |= EvDashEnd;
            if (u.LastParriedTick >= 0) evMask |= EvParry;
            if (u.LastBlinkTick >= 0) evMask |= EvBlink;
            if (u.LastTeleportTick >= 0) evMask |= EvTeleport;
            if (u.LastDamagedTick >= 0) evMask |= EvDamaged;
            w.Write(evMask);
            if ((evMask & EvCast) != 0) { w.Write((sbyte)u.LastCastAbility); WriteEventTick(w, u.LastCastTick); WriteVarUInt(w, (uint)u.CastSeq); }
            if ((evMask & EvExecute) != 0) { w.Write((sbyte)u.LastExecuteAbility); WriteEventTick(w, u.LastExecuteTick); WriteVarUInt(w, (uint)u.ExecuteSeq); }
            if ((evMask & EvDashEnd) != 0) { w.Write((sbyte)u.LastDashAbility); w.Write((byte)u.LastDashEnd); WriteEventTick(w, u.LastDashEndTick); WriteVarUInt(w, (uint)u.DashEndSeq); }
            if ((evMask & EvParry) != 0) WriteEventTick(w, u.LastParriedTick);
            if ((evMask & EvBlink) != 0) { WriteEventTick(w, u.LastBlinkTick); Write(w, u.LastBlinkFrom); }
            if ((evMask & EvTeleport) != 0) WriteEventTick(w, u.LastTeleportTick);
            if ((evMask & EvDamaged) != 0) WriteEventTick(w, u.LastDamagedTick);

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
                w.Write((short)k.ClockOwnerId);
                w.Write(k.Elapsed);
                w.Write(k.Height);
                w.Write((sbyte)k.SourceAbilityIndex);
                byte kbFlags = 0;
                if (k.PassThroughTerrain) kbFlags |= 1 << 0;
                if (k.SweepEnemies) kbFlags |= 1 << 1;
                if (k.SuppressImpactCallback) kbFlags |= 1 << 2;
                if (k.StartHeight > 0f) kbFlags |= 1 << 3;
                w.Write(kbFlags);
                if (k.StartHeight > 0f)
                    w.Write(k.StartHeight);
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
                w.Write((short)(u.CastTarget.Unit?.Id ?? -1));
                w.Write(u.CastTarget.Angle);
                w.Write(u.CastTarget.IsVector);
            }
            w.Write((sbyte)u.PendingCastAbilityIndex);
            if (u.PendingCastAbilityIndex >= 0)
            {
                w.Write((short)u.PendingCastTargetId);
                w.Write(u.PendingCastIsVector);
                if (u.PendingCastIsVector)
                {
                    Write(w, u.PendingCastVectorOffset);
                    w.Write(u.PendingCastAngle);
                }
            }

            w.Write((byte)u.abilities.Count);
            if (u.abilities.Count > 64) throw new InvalidOperationException("Too many abilities for the snapshot masks.");
            ulong cdMask = 0;
            ulong stateMask = 0;
            for (int i = 0; i < u.abilities.Count; i++)
            {
                if (u.abilities[i].CooldownRemaining > 0f) cdMask |= 1ul << i;
                if (u.abilities[i].HasSnapshotState) stateMask |= 1ul << i;
            }
            WriteVarUInt(w, cdMask);
            for (int i = 0; i < u.abilities.Count; i++)
                if ((cdMask & (1ul << i)) != 0) w.Write(u.abilities[i].CooldownRemaining);
            WriteVarUInt(w, stateMask);
            for (int i = 0; i < u.abilities.Count; i++)
                if ((stateMask & (1ul << i)) != 0) u.abilities[i].WriteState(w);

            w.Write((byte)u.bufferedOrders.Count);
            for (int i = 0; i < u.bufferedOrders.Count; i++)
                WriteBufferedOrder(w, u.bufferedOrders[i]);

            w.Write(u.Dash != null);
            if (u.Dash != null)
            {
                var d = u.Dash;
                var p = d.Params;
                bool hasForwardRadius = p.ForwardRadius != -1f;
                bool hasNonDefaultCollision = p.CollisionRadius != p.HitRadius;
                bool hasAccel = p.AccelerationDuration != 0f || p.AccelerationStart != 0f;
                bool hasIgnoreId = d.IgnoreId != -1;
                bool hasTarget = d.TargetUnitId >= 0;
                bool hasHitIds = d.hitIds.Count > 0;
                bool hasCast = d.Cast.IsValid;
                bool hasClashScale = d.ClashDamageScale != 1f;
                bool hasClashedIds = d.clashedAttackIds.Count > 0;
                bool isRouted = d.Waypoints != null;

                byte dashFlags0 = (byte)((p.Level & 0x07) | (((byte)p.TerrainMode & 0x03) << 3));
                if (p.FrontOnly) dashFlags0 |= 1 << 5;
                if (p.StopOnHit) dashFlags0 |= 1 << 6;
                if (p.NoUnitHits) dashFlags0 |= 1 << 7;

                byte dashFlags1 = 0;
                if (p.KeepFacing) dashFlags1 |= Dash1KeepFacing;
                if (p.ClashesAtZeroLevel) dashFlags1 |= Dash1ClashesAtZero;
                if (p.HitPerPathSegment) dashFlags1 |= Dash1HitPerSegment;
                if (p.LevelClampDelta != 0) dashFlags1 |= Dash1ClampDelta;
                if (d.Parried) dashFlags1 |= Dash1Parried;
                if (d.DealtSkillDamage) dashFlags1 |= Dash1DealtSkillDamage;
                if (hasClashScale) dashFlags1 |= Dash1ClashScale;
                if (isRouted) dashFlags1 |= Dash1IsRouted;

                byte dashFlags2 = 0;
                if (hasForwardRadius) dashFlags2 |= Dash2ForwardRadius;
                if (hasNonDefaultCollision) dashFlags2 |= Dash2NonDefaultCollision;
                if (hasAccel) dashFlags2 |= Dash2Accel;
                if (hasIgnoreId) dashFlags2 |= Dash2IgnoreId;
                if (hasTarget) dashFlags2 |= Dash2Target;
                if (hasHitIds) dashFlags2 |= Dash2HitIds;
                if (hasCast) dashFlags2 |= Dash2Cast;
                if (hasClashedIds) dashFlags2 |= Dash2ClashedIds;

                Write(w, d.Destination);
                w.Write(d.Speed);
                w.Write((sbyte)d.AbilityIndex);
                w.Write(dashFlags0);
                w.Write(dashFlags1);
                w.Write(dashFlags2);
                w.Write(p.Duration);
                w.Write(p.HitRadius);
                if (hasForwardRadius) w.Write(p.ForwardRadius);
                if (hasNonDefaultCollision) w.Write(p.CollisionRadius);
                if (p.LevelClampDelta != 0) w.Write(p.LevelClampDelta);
                if (p.HitPerPathSegment) w.Write((short)d.HitSegmentIndex);
                if (hasAccel) { w.Write(p.AccelerationDuration); w.Write(p.AccelerationStart); }
                w.Write(d.StartZone);
                w.Write(d.StartComponent);
                w.Write(d.Elapsed);
                d.Clock.Write(w);
                if (hasIgnoreId) w.Write((short)d.IgnoreId);
                if (hasTarget)
                {
                    w.Write((short)d.TargetUnitId);
                    w.Write(d.TargetStopDistance);
                    w.Write(d.TargetBehind);
                    w.Write(d.MaxTrackDistance);
                }
                if (hasHitIds)
                {
                    WriteVarUInt(w, (uint)d.hitIds.Count);
                    for (int i = 0; i < d.hitIds.Count; i++) w.Write((short)d.hitIds[i]);
                }
                if (isRouted)
                {
                    w.Write((byte)d.Waypoints.Length);
                    w.Write((short)d.WaypointIndex);
                    if (!p.HitPerPathSegment) w.Write((short)d.HitSegmentIndex);
                    Write(w, d.RouteEndFacing);
                    for (int i = 0; i < d.Waypoints.Length; i++) Write(w, d.Waypoints[i]);
                }
                if (hasCast) WriteVarUInt(w, (uint)d.Cast.Tick);
                if (hasClashScale) w.Write(d.ClashDamageScale);
                if (hasClashedIds)
                {
                    w.Write((byte)d.clashedAttackIds.Count);
                    for (int i = 0; i < d.clashedAttackIds.Count; i++) WriteVarUInt(w, (uint)d.clashedAttackIds[i]);
                }
            }

            w.Write((ushort)u.modifiers.Count);
            for (int i = 0; i < u.modifiers.Count; i++)
            {
                var m = u.modifiers[i];
                w.Write((ushort)ModifierTypes.IdOf(m));
                w.Write((short)(m.Caster?.Id ?? -1));
                w.Write(m.Remaining);
                m.Write(w);
            }
        }

        void ReadUnitState(BinaryReader r, Unit u, bool hasHistory, bool hasDeathRecap, bool compactDead)
        {
            if (compactDead)
            {
                u.Health = 0f;
                u.MoveSpeed = 0f;
                u.BaseTimeScale = 1f;
                u.ClearAllChannelMultipliers();
                u.Facing = Vector2.UnitX;
                u.FacingGoal = Vector2.UnitX;
                u.TurnRate = DefaultUnitTurnRate;
                u.BaseStrength = 0f;
                u.BaseAgility = 0f;
                u.BaseIntelligence = 0f;
                u.MagicResistance = 0f;
                u.MasterUnitId = -1;
                u.AttackWardId = -1;
                u.WardAttackCooldown = 0f;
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
                        ReturnPooledModifier(u.modifiers[i]);
                    u.modifiers.Clear();
                }
                u.RebuildModifierCaches();
                u.RebuildActiveItemCooldownMask();
                for (int i = 0; i < u.abilities.Count; i++) u.abilities[i].ValidateSnapshotState(u);
                return;
            }
            byte unitFlags = r.ReadByte();
            u.Position = ReadFiniteVector(r, "position");
            u.Health = ReadFiniteNonNegative(r, "health");
            u.MoveSpeed = ReadFiniteNonNegative(r, "move speed");
            if ((unitFlags & UnitFlagTimeScale) != 0)
            {
                float ts = r.ReadSingle();
                if (!(ts > 0f) || float.IsInfinity(ts)) throw new InvalidDataException("Bad time scale.");
                u.BaseTimeScale = ts;
            }
            else
            {
                u.BaseTimeScale = 1f;
            }
            if ((unitFlags & UnitFlagChannels) != 0)
            {
                byte channelMask = r.ReadByte();
                if (channelMask == 0 || (channelMask & ~((1 << Unit.TimeChannelCount) - 1)) != 0)
                    throw new InvalidDataException("Bad channel mask.");
                for (int c = 0; c < Unit.TimeChannelCount; c++)
                {
                    if ((channelMask & (1 << c)) == 0) { u.channelScales[c] = 1f; continue; }
                    float cs = r.ReadSingle();
                    if (!(cs > 0f) || float.IsInfinity(cs)) throw new InvalidDataException("Bad channel time scale.");
                    u.channelScales[c] = Math.Max(cs, 0.0001f);
                }
            }
            else
            {
                u.ClearAllChannelMultipliers();
            }
            bool quantizedDir = !hasHistory;
            u.Facing = ReadDirection(r, quantizedDir);
            u.FacingGoal = (unitFlags & UnitFlagFacingGoalDiffers) != 0 ? ReadDirection(r, quantizedDir) : u.Facing;
            u.TurnRate = (unitFlags & UnitFlagTurnRate) != 0 ? ReadFiniteNonNegative(r, "turn rate") : DefaultUnitTurnRate;
            if ((unitFlags & UnitFlagBaseStats) != 0)
            {
                u.BaseStrength = ReadFiniteNonNegative(r, "strength");
                u.BaseAgility = ReadFiniteNonNegative(r, "agility");
                u.BaseIntelligence = ReadFiniteNonNegative(r, "intelligence");
            }
            else
            {
                u.BaseStrength = 0f;
                u.BaseAgility = 0f;
                u.BaseIntelligence = 0f;
            }
            if ((unitFlags & UnitFlagBaseMagicRes) != 0)
            {
                float mr = r.ReadSingle();
                if (!float.IsFinite(mr) || mr < -1f || mr > 1f) throw new InvalidDataException("Bad magic resistance.");
                u.MagicResistance = mr;
            }
            else
            {
                u.MagicResistance = 0f;
            }
            if ((unitFlags & UnitFlagMasterId) != 0)
            {
                int masterId = r.ReadInt16();
                if (masterId < 0 || masterId >= units.Count) throw new InvalidDataException("Bad master id.");
                u.MasterUnitId = masterId;
            }
            else
            {
                u.MasterUnitId = -1;
            }
            u.LockRemaining = (unitFlags & UnitFlagLock) != 0 ? ReadFiniteNonNegative(r, "lock") : 0f;
            if (u.Kind == UnitKind.Hero)
            {
                byte ecoFlags = r.ReadByte();
                u.Gold = (ecoFlags & (1 << 0)) != 0 ? ReadVarInt32(r, "Bad hero gold.") : 0;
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
                    int wardId = r.ReadInt16();
                    float wardCd = ReadFiniteNonNegative(r, "ward attack cooldown");
                    float swingRem = ReadFiniteNonNegative(r, "attack swing remaining");
                    long attackTick = ReadNullableTick(r, "Bad attack tick.");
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
                    uint kills = ReadVarUInt32(r, "Bad hero kills.");
                    uint deaths = ReadVarUInt32(r, "Bad hero deaths.");
                    uint assists = ReadVarUInt32(r, "Bad hero assists.");
                    if (kills > ushort.MaxValue || deaths > ushort.MaxValue || assists > ushort.MaxValue)
                        throw new InvalidDataException("Bad hero stats.");
                    u.Kills = (ushort)kills;
                    u.Deaths = (ushort)deaths;
                    u.Assists = (ushort)assists;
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
                    int pTarget = r.ReadInt16();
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
                byte decoyFlags = r.ReadByte();
                if ((decoyFlags & ~0x03) != 0) throw new InvalidDataException("Bad decoy flags.");
                if ((decoyFlags & (1 << 0)) != 0)
                {
                    float swingRem = ReadFiniteNonNegative(r, "decoy attack swing remaining");
                    long attackTick = ReadNullableTick(r, "Bad decoy attack tick.");
                    if (attackTick < -1 || attackTick > Tick) throw new InvalidDataException("Bad decoy attack tick.");
                    u.AttackSwingRemaining = swingRem;
                    u.LastAttackTick = attackTick;
                }
                else
                {
                    u.AttackSwingRemaining = 0f;
                    u.LastAttackTick = -1;
                }
                if ((decoyFlags & (1 << 1)) != 0)
                {
                    int wardId = r.ReadInt16();
                    float wardCd = ReadFiniteNonNegative(r, "decoy ward attack cooldown");
                    if (wardId < -1 || wardId >= units.Count) throw new InvalidDataException("Bad decoy attack target.");
                    u.AttackWardId = wardId;
                    u.WardAttackCooldown = wardCd;
                }
                else
                {
                    u.AttackWardId = -1;
                    u.WardAttackCooldown = 0f;
                }
            }

            byte evMask = r.ReadByte();
            if ((evMask & 0x80) != 0) throw new InvalidDataException("Bad unit event mask.");
            if ((evMask & EvCast) != 0)
            {
                u.LastCastAbility = ReadAbilityIndexByte(r, u);
                u.LastCastTick = ReadEventTick(r);
                u.CastSeq = ReadVarInt32(r, "Bad cast seq.");
            }
            else { u.LastCastAbility = -1; u.LastCastTick = -1; u.CastSeq = 0; }
            if ((evMask & EvExecute) != 0)
            {
                u.LastExecuteAbility = ReadAbilityIndexByte(r, u);
                u.LastExecuteTick = ReadEventTick(r);
                u.ExecuteSeq = ReadVarInt32(r, "Bad execute seq.");
            }
            else { u.LastExecuteAbility = -1; u.LastExecuteTick = -1; u.ExecuteSeq = 0; }
            if ((evMask & EvDashEnd) != 0)
            {
                u.LastDashAbility = ReadAbilityIndexByte(r, u);
                byte dashEnd = r.ReadByte();
                u.LastDashEnd = dashEnd <= (byte)DashEnd.Parried ? (DashEnd)dashEnd : throw new InvalidDataException("Bad dash end.");
                u.LastDashEndTick = ReadEventTick(r);
                u.DashEndSeq = ReadVarInt32(r, "Bad dash end seq.");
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
                int owner = r.ReadInt16();
                float elapsed = ReadFiniteNonNegative(r, "knockback elapsed");
                float height = ReadFiniteNonNegative(r, "knockback height");
                int sourceAbility = r.ReadSByte();
                byte kbFlags = r.ReadByte();
                if ((kbFlags & ~0x0F) != 0) { u.Knockback = null; throw new InvalidDataException("Bad knockback flags."); }
                bool passThrough = (kbFlags & (1 << 0)) != 0;
                bool sweepEnemies = (kbFlags & (1 << 1)) != 0;
                bool suppressImpact = (kbFlags & (1 << 2)) != 0;
                float startHeight = (kbFlags & (1 << 3)) != 0 ? ReadFiniteNonNegative(r, "knockback start height") : 0f;
                byte kbZone = passThrough ? r.ReadByte() : (byte)0;
                ushort kbComp = passThrough ? r.ReadUInt16() : (ushort)0;
                var kbOwner = GetUnit(owner);
                if (!(duration > 0f) || float.IsInfinity(duration) || height > 5000f || startHeight > 5000f
                    || kbOwner == null || sourceAbility < -1 || sourceAbility >= kbOwner.abilities.Count
                    || (passThrough && kbZone > MapNavGrid.MaxZoneId))
                {
                    u.Knockback = null;
                    throw new InvalidDataException("Bad knockback.");
                }
                u.Knockback = u.ObtainKnockbackForSnapshot(start, end, duration, owner, elapsed, height, sourceAbility, passThrough, kbZone, kbComp, sweepEnemies, suppressImpact, startHeight);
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
                var castUnit = GetUnit(r.ReadInt16());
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
                int pendingTarget = r.ReadInt16();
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
            ulong cdMask = ReadVarUInt64(r, "Bad cooldown mask.");
            for (int i = 0; i < u.abilities.Count; i++)
                u.abilities[i].CooldownRemaining = (cdMask & (1ul << i)) != 0 ? ReadFiniteNonNegative(r, "cooldown") : 0f;
            ulong stateMask = ReadVarUInt64(r, "Bad state mask.");
            for (int i = 0; i < u.abilities.Count; i++)
            {
                if ((stateMask & (1ul << i)) != 0) u.abilities[i].ReadState(r, this, u);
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
                    int ability = ReadAbilityIndexByte(r, u);
                    byte dashFlags0 = r.ReadByte();
                    byte dashFlags1 = r.ReadByte();
                    byte dashFlags2 = r.ReadByte();

                    int level = dashFlags0 & 0x07;
                    byte terrainByte = (byte)((dashFlags0 >> 3) & 0x03);
                    bool frontOnly = (dashFlags0 & (1 << 5)) != 0;
                    bool stopOnHit = (dashFlags0 & (1 << 6)) != 0;
                    bool noUnitHits = (dashFlags0 & (1 << 7)) != 0;

                    bool keepFacing = (dashFlags1 & Dash1KeepFacing) != 0;
                    bool clashesAtZero = (dashFlags1 & Dash1ClashesAtZero) != 0;
                    bool hitPerSegment = (dashFlags1 & Dash1HitPerSegment) != 0;
                    bool hasClampDelta = (dashFlags1 & Dash1ClampDelta) != 0;
                    bool parried = (dashFlags1 & Dash1Parried) != 0;
                    bool dealtSkillDamage = (dashFlags1 & Dash1DealtSkillDamage) != 0;
                    bool hasClashScale = (dashFlags1 & Dash1ClashScale) != 0;
                    bool isRouted = (dashFlags1 & Dash1IsRouted) != 0;

                    bool hasForwardRadius = (dashFlags2 & Dash2ForwardRadius) != 0;
                    bool hasNonDefaultCollision = (dashFlags2 & Dash2NonDefaultCollision) != 0;
                    bool hasAccel = (dashFlags2 & Dash2Accel) != 0;
                    bool hasIgnoreId = (dashFlags2 & Dash2IgnoreId) != 0;
                    bool hasTarget = (dashFlags2 & Dash2Target) != 0;
                    bool hasHitIds = (dashFlags2 & Dash2HitIds) != 0;
                    bool hasCast = (dashFlags2 & Dash2Cast) != 0;
                    bool hasClashedIds = (dashFlags2 & Dash2ClashedIds) != 0;

                    float duration = r.ReadSingle();
                    float hitRadius = ReadFiniteNonNegative(r, "hit radius");
                    float forwardRadius = hasForwardRadius ? r.ReadSingle() : -1f;
                    float collisionRadius = hasNonDefaultCollision ? ReadFiniteNonNegative(r, "collision radius") : hitRadius;
                    sbyte clampDelta = hasClampDelta ? r.ReadSByte() : (sbyte)0;
                    int hitSegment = hitPerSegment ? r.ReadInt16() : -1;
                    float accelDur = hasAccel ? r.ReadSingle() : 0f;
                    float accelStart = hasAccel ? r.ReadSingle() : 0f;
                    byte startZone = r.ReadByte();
                    ushort startComp = r.ReadUInt16();
                    float elapsed = ReadFiniteNonNegative(r, "dash elapsed");

                    if (!(speed > 0f) || float.IsInfinity(speed) || float.IsNaN(duration) || !(duration >= 0f)
                        || !float.IsFinite(forwardRadius) || level > 6
                        || clampDelta < -5 || clampDelta > 5
                        || !(accelDur >= 0f) || float.IsInfinity(accelDur)
                        || !(accelStart >= 0f && accelStart <= 1f)
                        || terrainByte > (byte)DashTerrainMode.PassThroughAndSettle
                        || startZone > MapNavGrid.MaxZoneId)
                        throw new InvalidDataException("Bad dash.");

                    var p = new DashParams
                    {
                        Duration = duration,
                        HitRadius = hitRadius,
                        ForwardRadius = forwardRadius,
                        FrontOnly = frontOnly,
                        CollisionRadius = collisionRadius,
                        Level = level,
                        LevelClampDelta = clampDelta,
                        ClashesAtZeroLevel = clashesAtZero,
                        StopOnHit = stopOnHit,
                        NoUnitHits = noUnitHits,
                        KeepFacing = keepFacing,
                        HitPerPathSegment = hitPerSegment,
                        AccelerationDuration = accelDur,
                        AccelerationStart = accelStart,
                        TerrainMode = (DashTerrainMode)terrainByte,
                    };

                    var dash = u.ObtainDashForSnapshot(destination, speed, ability, p, elapsed, hitSegment);
                    dash.StartZone = startZone;
                    dash.StartComponent = startComp;
                    dash.Clock = AttackClock.ReadInto(r, this, nextAttackId, dash.Clock);
                    dash.Parried = parried;
                    dash.DealtSkillDamage = dealtSkillDamage;
                    if (hasIgnoreId)
                    {
                        int ignore = r.ReadInt16();
                        if (ignore < 0 || GetUnit(ignore) == null) throw new InvalidDataException("Bad dash ignore.");
                        dash.IgnoreId = ignore;
                    }
                    if (hasTarget)
                    {
                        int targetId = r.ReadInt16();
                        if (targetId < 0 || GetUnit(targetId) == null) throw new InvalidDataException("Bad dash target.");
                        dash.TargetUnitId = targetId;
                        dash.TargetStopDistance = ReadFiniteNonNegative(r, "dash target stop distance");
                        dash.TargetBehind = r.ReadBoolean();
                        dash.MaxTrackDistance = ReadFiniteNonNegative(r, "dash max track distance");
                    }
                    if (hasHitIds)
                    {
                        int hitCount = ReadVarInt32(r, "Bad dash hit target.");
                        if (hitCount <= 0 || hitCount > units.Count) throw new InvalidDataException("Bad dash hit target.");
                        for (int i = 0; i < hitCount; i++)
                        {
                            int hitId = r.ReadInt16();
                            if (GetUnit(hitId) == null) throw new InvalidDataException("Bad dash hit target.");
                            dash.hitIds.Add(hitId);
                        }
                    }
                    if (isRouted)
                    {
                        int pointCount = r.ReadByte();
                        int index = r.ReadInt16();
                        if (!p.HitPerPathSegment) hitSegment = r.ReadInt16();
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
                    if (hasCast)
                    {
                        int castTick = ReadVarInt32(r, "Bad dash cast.");
                        if (castTick > Tick || dash.AbilityIndex < 0) throw new InvalidDataException("Bad dash cast.");
                        dash.Cast = new CastRef(u.Id, dash.AbilityIndex, castTick);
                    }
                    if (hasClashScale)
                    {
                        float clashScale = r.ReadSingle();
                        if (!(clashScale >= 0f && clashScale <= 1f)) throw new InvalidDataException("Bad dash clash scale.");
                        dash.ClashDamageScale = clashScale;
                    }
                    if (hasClashedIds)
                    {
                        int clashedCount = r.ReadByte();
                        if (clashedCount == 0 || clashedCount > MaxDashClashedAttacks) throw new InvalidDataException("Bad dash clash count.");
                        for (int i = 0; i < clashedCount; i++)
                        {
                            int clashId = ReadVarInt32(r, "Bad dash clash id.");
                            if (clashId <= 0 || clashId >= nextAttackId || dash.clashedAttackIds.Contains(clashId))
                                throw new InvalidDataException("Bad dash clash id.");
                            dash.clashedAttackIds.Add(clashId);
                        }
                    }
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

            int modifiers = CheckCount(r.ReadUInt16(), -1);
            for (int i = 0; i < modifiers; i++)
            {
                int modTypeId = r.ReadUInt16();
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
                            m = RentPooledModifier(modTypeId) ?? ModifierTypes.Create(modTypeId);
                            var displaced = u.modifiers[i];
                            u.modifiers[i] = m;
                            u.modifiers.Add(displaced);
                        }
                    }
                }
                else
                {
                    m = RentPooledModifier(modTypeId) ?? ModifierTypes.Create(modTypeId);
                    u.modifiers.Add(m);
                }
                m.Parent = u;
                int casterId = r.ReadInt16();
                if (casterId < -1 || casterId >= units.Count) throw new InvalidDataException("Bad modifier caster.");
                m.Caster = casterId >= 0 ? GetUnit(casterId) : null;
                m.Remaining = ReadFiniteNonNegative(r, "modifier remaining");
                m.Read(r);
            }
            if (u.modifiers.Count > modifiers)
            {
                for (int i = modifiers; i < u.modifiers.Count; i++)
                    ReturnPooledModifier(u.modifiers[i]);
                u.modifiers.RemoveRange(modifiers, u.modifiers.Count - modifiers);
            }
            u.RebuildModifierCaches();
            u.RebuildActiveItemCooldownMask();
            for (int i = 0; i < u.abilities.Count; i++) u.abilities[i].ValidateSnapshotState(u);
        }

        static bool IsHistoryStationary(Unit u)
        {
            var pos = u.Position;
            for (int i = 0; i < u.history.Length; i++)
                if (u.history[i] != pos) return false;
            return true;
        }

        internal static void Write(BinaryWriter w, Vector2 v) { w.Write(v.X); w.Write(v.Y); }
        static Vector2 ReadVector(BinaryReader r) => new Vector2(r.ReadSingle(), r.ReadSingle());
        internal static Vector2 ReadFiniteVector(BinaryReader r, string name) { var v = ReadVector(r); return IsFinite(v) ? v : throw new InvalidDataException($"Bad {name}."); }
        static float ReadFiniteNonNegative(BinaryReader r, string name) { float v = r.ReadSingle(); return v >= 0f && !float.IsInfinity(v) ? v : throw new InvalidDataException($"Bad {name}."); }

        static ushort QuantizeDirection(Vector2 dir)
        {
            float ang = MathF.Atan2(dir.Y, dir.X);
            if (ang < 0f) ang += TwoPi;
            return (ushort)((int)MathF.Round(ang * AngleToUShort) & 0xFFFF);
        }

        static Vector2 UnquantizeDirection(ushort q)
        {
            float ang = q * UShortToAngle;
            return new Vector2(MathF.Cos(ang), MathF.Sin(ang));
        }

        static void WriteDirection(BinaryWriter w, Vector2 dir, bool quantize)
        {
            if (quantize) w.Write(QuantizeDirection(dir));
            else Write(w, dir);
        }

        static Vector2 ReadDirection(BinaryReader r, bool quantized) =>
            quantized ? UnquantizeDirection(r.ReadUInt16()) : ReadDirection(r);

        static void WriteVarUInt(BinaryWriter w, uint value)
        {
            while (value >= 0x80u)
            {
                w.Write((byte)(value | 0x80u));
                value >>= 7;
            }
            w.Write((byte)value);
        }

        static void WriteVarUInt(BinaryWriter w, ulong value)
        {
            while (value >= 0x80UL)
            {
                w.Write((byte)(value | 0x80UL));
                value >>= 7;
            }
            w.Write((byte)value);
        }

        static uint ReadVarUInt32(BinaryReader r, string errMsg)
        {
            uint result = 0;
            int shift = 0;
            while (true)
            {
                if (shift >= 35) throw new InvalidDataException(errMsg);
                byte b = r.ReadByte();
                if (shift == 28 && (b & 0xF0) != 0) throw new InvalidDataException(errMsg);
                result |= (uint)(b & 0x7F) << shift;
                if ((b & 0x80) == 0) break;
                shift += 7;
            }
            return result;
        }

        static int ReadVarInt32(BinaryReader r, string errMsg)
        {
            uint result = 0;
            int shift = 0;
            while (true)
            {
                if (shift >= 35) throw new InvalidDataException(errMsg);
                byte b = r.ReadByte();
                if (shift == 28 && (b & 0xF8) != 0) throw new InvalidDataException(errMsg);
                result |= (uint)(b & 0x7F) << shift;
                if ((b & 0x80) == 0) break;
                shift += 7;
            }
            return (int)result;
        }

        static ulong ReadVarUInt64(BinaryReader r, string errMsg)
        {
            ulong result = 0;
            int shift = 0;
            while (true)
            {
                if (shift >= 70) throw new InvalidDataException(errMsg);
                byte b = r.ReadByte();
                if (shift == 63 && (b & 0xFE) != 0) throw new InvalidDataException(errMsg);
                result |= (ulong)(b & 0x7F) << shift;
                if ((b & 0x80) == 0) break;
                shift += 7;
            }
            return result;
        }

        // Encodes non-negative event ticks as (Tick - lastTick) + 1 (0 escapes to raw int64 if out-of-range).
        void WriteEventTick(BinaryWriter w, long lastTick)
        {
            if (lastTick >= 0 && lastTick <= Tick)
            {
                WriteVarUInt(w, (ulong)(Tick - lastTick) + 1UL);
                return;
            }
            w.Write((byte)0);
            w.Write(lastTick);
        }

        long ReadEventTick(BinaryReader r)
        {
            ulong enc = ReadVarUInt64(r, "Bad event tick.");
            long tick;
            if (enc == 0)
            {
                tick = r.ReadInt64();
            }
            else
            {
                ulong delta = enc - 1UL;
                if (delta > (ulong)Tick) throw new InvalidDataException("Bad event tick.");
                tick = Tick - (long)delta;
            }
            return tick >= -1 && tick <= Tick ? tick : throw new InvalidDataException("Bad event tick.");
        }

        // Encodes nullable ticks (-1 -> 0, escape -> 1 + int64, 0..Tick -> (Tick - t) + 2).
        void WriteNullableTick(BinaryWriter w, long tick)
        {
            if (tick == -1)
            {
                w.Write((byte)0);
                return;
            }
            if (tick >= 0 && tick <= Tick)
            {
                WriteVarUInt(w, (ulong)(Tick - tick) + 2UL);
                return;
            }
            w.Write((byte)1);
            w.Write(tick);
        }

        long ReadNullableTick(BinaryReader r, string errMsg)
        {
            ulong enc = ReadVarUInt64(r, errMsg);
            if (enc == 0) return -1;
            long tick;
            if (enc == 1)
            {
                tick = r.ReadInt64();
            }
            else
            {
                ulong delta = enc - 2UL;
                if (delta > (ulong)Tick) throw new InvalidDataException(errMsg);
                tick = Tick - (long)delta;
            }
            return tick >= -1 && tick <= Tick ? tick : throw new InvalidDataException(errMsg);
        }

        static Vector2 ReadDirection(BinaryReader r)
        {
            var v = ReadVector(r);
            float lenSq = v.LengthSquared();
            if (!IsFinite(v) || lenSq <= 1e-6f) throw new InvalidDataException("Bad direction.");
            return MathF.Abs(lenSq - 1f) <= 1e-5f ? v : v / MathF.Sqrt(lenSq);
        }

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
                || (kind == OrderKind.Interact && (ability < Order.InteractAllyAbilityIndex || ability >= caster.Abilities.Count))
                || (target != -1 && sim.GetUnit(target) == null))
                throw new InvalidDataException(errMsg);
            return new Order(kind, point, ability, target, angle, isVector: isVector);
        }
    }
}
