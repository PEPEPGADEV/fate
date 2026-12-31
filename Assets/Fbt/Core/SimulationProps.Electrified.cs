using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Temporarily electrified interactive map prop that periodically shocks nearby opposing units
    /// and drives high-voltage View VFX independently of global blackout combos.
    /// </summary>
    public struct ElectrifiedMapProp
    {
        public int PropId;
        public int CasterId;
        public int Team;
        public float Remaining;
        public float ShockRange;
        public float ShockDamage;
        public float ShockStun;
        public float ShockSlowPercent;
        public float ShockSlowDuration;
        public float ShockCooldown;
        public float ShockIcd;
        public float TargetIcd;
        public short SourceAbilityIndex;
    }

    public sealed partial class Simulation
    {
        const int MaxElectrifiedProps = 48;
        const int MaxElectrifiedTargetCooldowns = 64;

        struct ElectrifiedTargetCooldown
        {
            public int UnitId;
            public float Remaining;
        }

        readonly List<ElectrifiedMapProp> electrifiedProps = new List<ElectrifiedMapProp>(8);
        readonly List<ElectrifiedTargetCooldown> electrifiedTargetCooldowns = new List<ElectrifiedTargetCooldown>(8);

        public IReadOnlyList<ElectrifiedMapProp> ElectrifiedProps => electrifiedProps;

        public bool IsPropElectrified(int propId)
        {
            for (int i = 0; i < electrifiedProps.Count; i++)
                if (electrifiedProps[i].PropId == propId && electrifiedProps[i].Remaining > 1e-4f)
                    return true;
            return false;
        }

        public bool TryGetElectrifiedProp(int propId, out ElectrifiedMapProp entry)
        {
            for (int i = 0; i < electrifiedProps.Count; i++)
            {
                if (electrifiedProps[i].PropId == propId && electrifiedProps[i].Remaining > 1e-4f)
                {
                    entry = electrifiedProps[i];
                    return true;
                }
            }
            entry = default;
            return false;
        }

        /// <summary>
        /// Electrifies map prop <paramref name="propId"/> for <paramref name="duration"/> seconds so it shocks
        /// nearby opposing units and renders live electrical arcs even outside round-wide blackouts.
        /// </summary>
        public void ElectrifyMapProp(
            int propId,
            Unit caster,
            float duration,
            float shockRange,
            float shockDamage,
            float shockStun,
            float shockIcd = 2.0f,
            float targetIcd = 1.4f,
            float shockSlowPercent = 0f,
            float shockSlowDuration = 0f)
        {
            if (propId < 0 || caster == null || duration <= 0f) return;
            if (FindDynamicProp(propId) is DynamicMapProp existingDp && existingDp.State == DynamicPropState.Broken) return;

            float clampedSlowPct = Math.Clamp(shockSlowPercent, 0f, 99f);
            float clampedSlowDur = MathF.Max(0f, shockSlowDuration);
            short sourceAbIdx = activeDamageAbilityCode >= 0 && activeDamageAbilityCode < caster.abilities.Count
                ? (short)activeDamageAbilityCode
                : (short)-1;

            for (int i = 0; i < electrifiedProps.Count; i++)
            {
                if (electrifiedProps[i].PropId != propId) continue;
                var existing = electrifiedProps[i];
                existing.CasterId = caster.Id;
                existing.Team = caster.Team;
                existing.Remaining = MathF.Max(existing.Remaining, duration);
                existing.ShockRange = MathF.Max(existing.ShockRange, shockRange);
                existing.ShockDamage = MathF.Max(existing.ShockDamage, shockDamage);
                existing.ShockStun = MathF.Max(existing.ShockStun, shockStun);
                existing.ShockSlowPercent = MathF.Max(existing.ShockSlowPercent, clampedSlowPct);
                existing.ShockSlowDuration = MathF.Max(existing.ShockSlowDuration, clampedSlowDur);
                existing.ShockIcd = MathF.Max(0.25f, shockIcd);
                existing.TargetIcd = MathF.Max(0.20f, targetIcd);
                if (sourceAbIdx >= 0) existing.SourceAbilityIndex = sourceAbIdx;
                electrifiedProps[i] = existing;
                return;
            }

            if (electrifiedProps.Count >= MaxElectrifiedProps)
                electrifiedProps.RemoveAt(0);

            electrifiedProps.Add(new ElectrifiedMapProp
            {
                PropId = propId,
                CasterId = caster.Id,
                Team = caster.Team,
                Remaining = duration,
                ShockRange = MathF.Max(0f, shockRange),
                ShockDamage = MathF.Max(0f, shockDamage),
                ShockStun = MathF.Max(0f, shockStun),
                ShockSlowPercent = clampedSlowPct,
                ShockSlowDuration = clampedSlowDur,
                ShockCooldown = 0f,
                ShockIcd = MathF.Max(0.25f, shockIcd),
                TargetIcd = MathF.Max(0.20f, targetIcd),
                SourceAbilityIndex = sourceAbIdx,
            });
        }

        void ResetElectrifiedProps()
        {
            electrifiedProps.Clear();
            electrifiedTargetCooldowns.Clear();
        }

        void StepElectrifiedProps()
        {
            if (electrifiedProps.Count == 0 && electrifiedTargetCooldowns.Count == 0) return;
            float dt = TickDt * GlobalTimeScale;

            for (int i = electrifiedTargetCooldowns.Count - 1; i >= 0; i--)
            {
                float rem = electrifiedTargetCooldowns[i].Remaining - dt;
                if (rem <= 1e-4f) electrifiedTargetCooldowns.RemoveAt(i);
                else electrifiedTargetCooldowns[i] = new ElectrifiedTargetCooldown { UnitId = electrifiedTargetCooldowns[i].UnitId, Remaining = rem };
            }

            bool? allowClutter = null;
            for (int i = electrifiedProps.Count - 1; i >= 0; i--)
            {
                var entry = electrifiedProps[i];
                entry.Remaining -= dt;
                if (entry.ShockCooldown > 0f) entry.ShockCooldown = MathF.Max(0f, entry.ShockCooldown - dt);

                var dp = FindDynamicProp(entry.PropId);
                bool broken = dp != null && dp.State == DynamicPropState.Broken;
                if (entry.Remaining <= 1e-4f || broken)
                {
                    electrifiedProps.RemoveAt(i);
                    continue;
                }

                bool propLive = IsAuthority && !Rounds.InBuyPhase
                    && entry.ShockRange > 0f && (dp == null || dp.State == DynamicPropState.Resting || dp.State == DynamicPropState.Airborne);

                bool hasPropPos = false;
                Vector2 propPos = default;
                float propRadius = 0f;
                if (propLive)
                {
                    if (dp != null)
                    {
                        propPos = dp.Position;
                        propRadius = dp.Radius;
                        hasPropPos = true;
                    }
                    else if (Nav != null && entry.PropId >= 0 && entry.PropId < Nav.PropCount)
                    {
                        var def = Nav.Props[entry.PropId];
                        if (!MapPropDef.IsProceduralClutterKind(def.Kind) || (allowClutter ??= HasInteractivePropBatter()))
                        {
                            propPos = def.Position;
                            propRadius = def.Radius;
                            hasPropPos = true;
                        }
                    }
                }

                if (hasPropPos)
                {
                    var caster = GetUnit(entry.CasterId);
                    if (caster != null)
                    {
                        float reach = propRadius + entry.ShockRange;
                        float reachSq = reach * reach;

                        if (entry.ShockCooldown <= 1e-4f)
                        {
                            Unit bestEnemy = null;
                            float bestDistSq = float.MaxValue;

                            for (int u = 0; u < units.Count; u++)
                            {
                                var enemy = units[u];
                                if (enemy == null || !enemy.IsAlive || !AreHostile(caster, enemy)) continue;
                                if (enemy.Kind != UnitKind.Hero && (enemy.Kind != UnitKind.Master || enemy.MasterState != MasterState.Active)) continue;
                                float dSq = Vector2.DistanceSquared(enemy.Position, propPos);
                                if (dSq > reachSq || dSq >= bestDistSq) continue;
                                if (enemy.IsHiddenFromMap || enemy.IsProtected || enemy.IsComboProtected || enemy.IgnoresGroundObjectTriggers) continue;
                                if (IsElectrifiedTargetOnCooldown(enemy.Id)) continue;
                                if (IsCamouflagedFrom(enemy, caster)) continue;
                                if (!CanAffect(caster, enemy)) continue;

                                bestDistSq = dSq;
                                bestEnemy = enemy;
                            }

                            if (bestEnemy != null)
                            {
                                entry.ShockCooldown = entry.ShockIcd;
                                SetElectrifiedTargetCooldown(bestEnemy.Id, entry.TargetIcd);
                                float dealt = 0f;
                                if (entry.ShockDamage > 0f)
                                {
                                    using (BeginDamageScope(ElectrifiedPropDamageCode, DamageSourceKind.Ability))
                                        dealt = ApplyMagicalDamage(caster, bestEnemy, entry.ShockDamage, isDirect: false);
                                }
                                bool countered = entry.ShockDamage > 0f
                                    ? WasHitCountered(caster, bestEnemy, dealt)
                                    : IsCounterBlocked(caster, bestEnemy);
                                if (!countered && bestEnemy.IsAlive && bestEnemy.IsTargetable)
                                {
                                    if (entry.ShockStun > 0f && !bestEnemy.IsAnchored)
                                    {
                                        var shockStun = ApplyModifier<StunModifier>(bestEnemy, caster, entry.ShockStun, isDirect: false);
                                        if (shockStun != null && entry.SourceAbilityIndex >= 0)
                                        {
                                            shockStun.SourceKind = ModifierSourceKind.HeroAbility;
                                            shockStun.SourceIndex = entry.SourceAbilityIndex;
                                        }
                                    }
                                    if (entry.ShockSlowPercent > 0f && entry.ShockSlowDuration > 0f)
                                    {
                                        var slow = ApplyModifier<ElectrifiedPropSlowModifier>(bestEnemy, caster, entry.ShockSlowDuration, isDirect: false);
                                        if (slow != null)
                                        {
                                            slow.TotalDuration = entry.ShockSlowDuration;
                                            slow.SlowPercent = entry.ShockSlowPercent;
                                            if (entry.SourceAbilityIndex >= 0)
                                            {
                                                slow.SourceKind = ModifierSourceKind.HeroAbility;
                                                slow.SourceIndex = entry.SourceAbilityIndex;
                                            }
                                        }
                                    }
                                }
                                EmitEvent(caster.Id, SimEventKind.PropShocked, abilityIndex: entry.PropId, position: propPos, secondaryId: bestEnemy.Id);
                            }
                        }

                        // Friendly/self electric absorbers (e.g. Hei surge haste) can also harvest arcs without consuming the enemy shock ICD.
                        for (int u = 0; u < units.Count; u++)
                        {
                            var unit = units[u];
                            if (unit == null || !unit.IsAlive || !AreAllies(unit, caster) || unit.Kind != UnitKind.Hero) continue;
                            if (Vector2.DistanceSquared(unit.Position, propPos) > reachSq) continue;
                            if (unit.IsHiddenFromMap || IsElectrifiedTargetOnCooldown(unit.Id)) continue;

                            Ability absorber = null;
                            for (int a = 0; a < unit.abilities.Count; a++)
                            {
                                if (unit.abilities[a].CanAbsorbElectrifiedPropShock(unit))
                                {
                                    absorber = unit.abilities[a];
                                    break;
                                }
                            }
                            if (absorber == null) continue;

                            SetElectrifiedTargetCooldown(unit.Id, 1.15f);
                            absorber.OnElectrifiedPropShock(this, unit, entry.PropId, propPos);
                            EmitEvent(caster.Id, SimEventKind.PropShocked, abilityIndex: entry.PropId, position: propPos, secondaryId: unit.Id);
                        }
                    }
                }

                electrifiedProps[i] = entry;
            }
        }

        bool IsElectrifiedTargetOnCooldown(int unitId)
        {
            for (int i = 0; i < electrifiedTargetCooldowns.Count; i++)
                if (electrifiedTargetCooldowns[i].UnitId == unitId && electrifiedTargetCooldowns[i].Remaining > 1e-4f)
                    return true;
            return false;
        }

        void SetElectrifiedTargetCooldown(int unitId, float duration)
        {
            for (int i = 0; i < electrifiedTargetCooldowns.Count; i++)
            {
                if (electrifiedTargetCooldowns[i].UnitId == unitId)
                {
                    electrifiedTargetCooldowns[i] = new ElectrifiedTargetCooldown { UnitId = unitId, Remaining = duration };
                    return;
                }
            }
            if (electrifiedTargetCooldowns.Count >= MaxElectrifiedTargetCooldowns)
                electrifiedTargetCooldowns.RemoveAt(0);
            electrifiedTargetCooldowns.Add(new ElectrifiedTargetCooldown { UnitId = unitId, Remaining = duration });
        }

        void WriteElectrifiedProps(BinaryWriter w)
        {
            w.Write((byte)electrifiedProps.Count);
            for (int i = 0; i < electrifiedProps.Count; i++)
            {
                var e = electrifiedProps[i];
                w.Write(e.PropId);
                w.Write(e.CasterId);
                w.Write((sbyte)e.Team);
                w.Write(e.Remaining);
                w.Write(e.ShockRange);
                w.Write(e.ShockDamage);
                w.Write(e.ShockStun);
                w.Write(e.ShockSlowPercent);
                w.Write(e.ShockSlowDuration);
                w.Write(e.ShockCooldown);
                w.Write(e.ShockIcd);
                w.Write(e.TargetIcd);
                w.Write(e.SourceAbilityIndex);
            }

            w.Write((byte)electrifiedTargetCooldowns.Count);
            for (int i = 0; i < electrifiedTargetCooldowns.Count; i++)
            {
                w.Write(electrifiedTargetCooldowns[i].UnitId);
                w.Write(electrifiedTargetCooldowns[i].Remaining);
            }
        }

        void ReadElectrifiedProps(BinaryReader r)
        {
            int count = r.ReadByte();
            if (count > MaxElectrifiedProps)
                throw new InvalidDataException("Bad electrified prop count.");
            electrifiedProps.Clear();
            for (int i = 0; i < count; i++)
            {
                int propId = r.ReadInt32();
                int casterId = r.ReadInt32();
                int team = r.ReadSByte();
                float remaining = ReadFiniteNonNegative(r, "electrified prop remaining");
                float shockRange = ReadFiniteNonNegative(r, "electrified prop range");
                float shockDamage = ReadFiniteNonNegative(r, "electrified prop damage");
                float shockStun = ReadFiniteNonNegative(r, "electrified prop stun");
                float shockSlowPct = ReadFiniteNonNegative(r, "electrified prop slow pct");
                float shockSlowDur = ReadFiniteNonNegative(r, "electrified prop slow dur");
                float shockCd = ReadFiniteNonNegative(r, "electrified prop cooldown");
                float shockIcd = ReadFiniteNonNegative(r, "electrified prop icd");
                float targetIcd = ReadFiniteNonNegative(r, "electrified prop target icd");
                short sourceAbIdx = r.ReadInt16();
                if (propId < 0 || remaining > 120f || shockRange > 2000f || shockStun > 10f
                    || shockSlowPct > 99f || shockSlowDur > 15f || sourceAbIdx < -1 || sourceAbIdx > 512)
                    throw new InvalidDataException("Bad electrified prop entry.");
                electrifiedProps.Add(new ElectrifiedMapProp
                {
                    PropId = propId,
                    CasterId = casterId,
                    Team = team,
                    Remaining = remaining,
                    ShockRange = shockRange,
                    ShockDamage = shockDamage,
                    ShockStun = shockStun,
                    ShockSlowPercent = shockSlowPct,
                    ShockSlowDuration = shockSlowDur,
                    ShockCooldown = shockCd,
                    ShockIcd = shockIcd,
                    TargetIcd = targetIcd,
                    SourceAbilityIndex = sourceAbIdx,
                });
            }

            int cdCount = r.ReadByte();
            if (cdCount > MaxElectrifiedTargetCooldowns)
                throw new InvalidDataException("Bad electrified target cooldown count.");
            electrifiedTargetCooldowns.Clear();
            for (int i = 0; i < cdCount; i++)
            {
                int unitId = r.ReadInt32();
                float rem = ReadFiniteNonNegative(r, "electrified target cd");
                if (rem > 30f) throw new InvalidDataException("Bad electrified target cooldown.");
                electrifiedTargetCooldowns.Add(new ElectrifiedTargetCooldown { UnitId = unitId, Remaining = rem });
            }
        }
    }
}
