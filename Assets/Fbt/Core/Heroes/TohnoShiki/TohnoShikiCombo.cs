using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Tohno Shiki G combo (<c>tohno_shiki_combo</c>, Mystic Eyes of Death Perception):
    /// removes his Mystic Eye Killer glasses after a short combo-anchored cast, revealing Lines of Death
    /// across the world. While glasses are off, Tohno gains bonus outgoing damage and movement speed,
    /// automatically slices incoming enemy LVL 1 projectiles in a frontal arc before they hit him, and
    /// permanently erodes his vision radius every second for the rest of the match. Pressing G again puts his
    /// glasses back on, ending the buffs and vision isolation while keeping the accumulated vision loss.
    /// </summary>
    public sealed class TohnoShikiCombo : Ability, ISpatialBarrierAbility, IBarrierBreakerAbility, IEnemyHealInterceptorAbility, IDynamicTerrainAbility, IBuildingRiftAbility
    {
        public const string Name = "tohno_shiki_combo";
        public const int CueGlassesOff = 1;
        public const int CueGlassesOn = 2;
        public const int CueSliceProjectile = 3;
        public const int CueBarrierKill = 4;
        public const int CueHealKilled = 5;
        public const int CueBuildingRift = 6;
        public const float VoidGlassesCooldown = 5.0f;
        public const int UnlimitedProjectileSliceLevel = int.MaxValue;

        readonly List<(int UnitId, float Remaining)> barrierKillCooldowns = new List<(int, float)>(4);
        readonly Dictionary<int, (long LastCueTick, float PendingAmount)> healKillCueState = new Dictionary<int, (long, float)>(4);
        readonly List<BuildingRiftViewEntry> buildingRifts = new List<BuildingRiftViewEntry>(6);
        int nextBuildingRiftId = 1;

        public float RecastCooldown { get; private set; } = 1.0f;
        public float TrueTohnoToggleCooldown { get; private set; } = 5.0f;
        public float StartVisionRadius { get; private set; } = TohnoShikiD.DefaultBaseVisionRadius;
        public float VisionDecayPerSecond { get; private set; } = 20f;
        public float SchizoVisionDecayPerSecond { get; private set; } = 12f;
        public float TrueTohnoVisionDecayPerSecond { get; private set; } = 12f;
        public float SatsujinkiVisionDecayPerSecond { get; private set; } = 6f;
        public float MinVisionRadius { get; private set; } = 180f;
        public float RoundVisionRestore { get; private set; } = 0f;
        public float TrueTohnoRoundVisionRestore { get; private set; } = 75f;
        public float SatsujinkiRoundVisionRestore { get; private set; } = 25f;
        public float OutgoingDamagePercent { get; private set; } = 25f;
        public float TrueTohnoOutgoingDamagePercent { get; private set; } = 0f;
        public float MoveSpeedPercent { get; private set; } = 12f;
        public float TrueTohnoMoveSpeedPercent { get; private set; } = 25f;
        public float ProjectileSliceRange { get; private set; } = 240f;
        public float ProjectileSliceAngle { get; private set; } = 150f;
        public float TohnoDomSliceAngleBonus { get; private set; } = 30f;
        public int ProjectileSliceMaxLevel { get; private set; } = 1;
        public int TrueTohnoSliceMaxLevel { get; private set; } = 2;
        public float SatsujinkiBarrierKillCooldown { get; private set; } = 5.0f;
        public float BuildingRiftCooldown { get; private set; } = 8.0f;
        public float BuildingRiftDuration { get; private set; } = 5.0f;
        public float BuildingRiftHalfWidth { get; private set; } = 115f;
        public int BuildingRiftMaxCount { get; private set; } = 6;

        /// <summary>Remaining internal cooldown before True Tohno / Satsujinki can slice open another building.</summary>
        public float BuildingRiftCooldownRemaining { get; internal set; }

        /// <summary>Active temporary building rifts sliced by this hero (visible and traversable only while Eyes are open).</summary>
        public IReadOnlyList<BuildingRiftViewEntry> BuildingRifts => buildingRifts;

        /// <summary>Accumulated permanent vision cap for the entire match (persists across rounds; resets on fresh match / rematch / training reset).</summary>
        public float PermanentVisionRadius { get; internal set; } = TohnoShikiD.DefaultBaseVisionRadius;

        public static TohnoShikiCombo Of(Unit unit) => unit?.FindAbility<TohnoShikiCombo>();

        public static bool IsActive(Unit unit) =>
            TohnoMysticEyesModifier.Of(unit) is TohnoMysticEyesModifier mod && mod.Active;

        public static bool IsLockedOn(Unit unit) =>
            TohnoMysticEyesModifier.Of(unit) is TohnoMysticEyesModifier mod && mod.Active && mod.LockedOn;

        public static TohnoShikiCombo FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            float startVis = Math.Max(200f, Kv1.Float(values, "start_vision_radius", TohnoShikiD.DefaultBaseVisionRadius));
            float minVis = Math.Clamp(Kv1.Float(values, "min_vision_radius", 180f), 80f, startVis);
            return new TohnoShikiCombo
            {
                CastTime = Math.Max(0.05f, Kv1.Float(values, "custom_cast_time", 0.72f)),
                Cooldown = Math.Max(1.0f, Kv1.Float(values, "custom_cooldown", 5.0f)),
                RecastCooldown = Math.Max(0.1f, Kv1.Float(values, "recast_cooldown", 1.0f)),
                TrueTohnoToggleCooldown = Math.Max(0.1f, Kv1.Float(values, "true_tohno_toggle_cooldown", 5.0f)),
                StartVisionRadius = startVis,
                VisionDecayPerSecond = Math.Max(1f, Kv1.Float(values, "vision_decay_per_second", 20f)),
                SchizoVisionDecayPerSecond = Math.Max(1f, Kv1.Float(values, "schizo_vision_decay_per_second", 12f)),
                TrueTohnoVisionDecayPerSecond = Math.Max(1f, Kv1.Float(values, "true_tohno_vision_decay_per_second", 12f)),
                SatsujinkiVisionDecayPerSecond = Math.Max(1f, Kv1.Float(values, "satsujinki_vision_decay_per_second", 6f)),
                MinVisionRadius = minVis,
                RoundVisionRestore = Math.Max(0f, Kv1.Float(values, "round_vision_restore", 0f)),
                TrueTohnoRoundVisionRestore = Math.Max(0f, Kv1.Float(values, "true_tohno_round_vision_restore", 75f)),
                SatsujinkiRoundVisionRestore = Math.Max(0f, Kv1.Float(values, "satsujinki_round_vision_restore", 25f)),
                OutgoingDamagePercent = Math.Max(0f, Kv1.Float(values, "outgoing_damage_percent", 25f)),
                TrueTohnoOutgoingDamagePercent = Math.Max(0f, Kv1.Float(values, "true_tohno_outgoing_damage_percent", 0f)),
                MoveSpeedPercent = Math.Max(0f, Kv1.Float(values, "move_speed_percent", 12f)),
                TrueTohnoMoveSpeedPercent = Math.Max(0f, Kv1.Float(values, "true_tohno_move_speed_percent", 25f)),
                ProjectileSliceRange = Math.Max(60f, Kv1.Float(values, "projectile_slice_range", 240f)),
                ProjectileSliceAngle = Math.Clamp(Kv1.Float(values, "projectile_slice_angle", 150f), 30f, 360f),
                TohnoDomSliceAngleBonus = Math.Clamp(Kv1.Float(values, "tohno_dom_slice_angle_bonus", 30f), 0f, 180f),
                ProjectileSliceMaxLevel = Math.Max(1, (int)MathF.Round(Kv1.Float(values, "projectile_slice_max_level", 1f))),
                TrueTohnoSliceMaxLevel = Math.Max(1, (int)MathF.Round(Kv1.Float(values, "true_tohno_slice_max_level", Kv1.Float(values, "tohno_dom_slice_max_level", 2f)))),
                SatsujinkiBarrierKillCooldown = Math.Max(0.25f, Kv1.Float(values, "satsujinki_barrier_kill_cd", 5.0f)),
                BuildingRiftCooldown = Math.Max(0.25f, Kv1.Float(values, "building_rift_cooldown", 8.0f)),
                BuildingRiftDuration = Math.Clamp(Kv1.Float(values, "building_rift_duration", 5.0f), 0.5f, 120f),
                BuildingRiftHalfWidth = Math.Clamp(Kv1.Float(values, "building_rift_half_width", 115f), 55f, 220f),
                BuildingRiftMaxCount = Math.Clamp((int)MathF.Round(Kv1.Float(values, "building_rift_max_count", 6f)), 1, 16),
                PermanentVisionRadius = startVis,
            };
        }

        public override bool IsCombo => false;
        public override float EffectiveCooldown(Unit caster)
        {
            float baseCd = TohnoShikiD.HasTrueTohnoPowers(caster) ? TrueTohnoToggleCooldown : Cooldown;
            return caster != null ? baseCd * caster.CooldownMultiplier : baseCd;
        }
        public float EffectiveRecastCooldown(Unit caster) => RecastCooldown;
        public float EffectiveOutgoingDamagePercent(Unit caster) =>
            TohnoShikiD.HasTrueTohnoPowers(caster) ? TrueTohnoOutgoingDamagePercent : OutgoingDamagePercent;
        public float EffectiveMoveSpeedPercent(Unit caster) =>
            TohnoShikiD.HasTrueTohnoPowers(caster) ? TrueTohnoMoveSpeedPercent : MoveSpeedPercent;
        public float EffectiveVisionDecayPerSecond(Unit caster)
        {
            if (TohnoShikiD.IsSatsujinki(caster)) return SatsujinkiVisionDecayPerSecond;
            if (TohnoShikiD.IsTrueTohno(caster)) return TrueTohnoVisionDecayPerSecond;
            if (TohnoShikiD.IsSchizoRoute(caster)) return SchizoVisionDecayPerSecond;
            return VisionDecayPerSecond;
        }
        public float EffectiveRoundVisionRestore(Unit caster)
        {
            if (TohnoShikiD.IsTrueTohno(caster)) return TrueTohnoRoundVisionRestore;
            if (TohnoShikiD.IsSatsujinki(caster)) return SatsujinkiRoundVisionRestore;
            return RoundVisionRestore;
        }
        public int EffectiveProjectileSliceMaxLevel(Unit caster)
        {
            if (TohnoShikiD.IsSatsujinki(caster))
                return UnlimitedProjectileSliceLevel;
            if (TohnoShikiD.IsTrueTohno(caster))
                return Math.Max(ProjectileSliceMaxLevel, TrueTohnoSliceMaxLevel);
            return ProjectileSliceMaxLevel;
        }
        public bool HasUnlimitedProjectileSlice(Unit caster) =>
            EffectiveProjectileSliceMaxLevel(caster) >= UnlimitedProjectileSliceLevel;
        public float EffectiveProjectileSliceAngle(Unit caster)
        {
            bool boosted = TohnoShikiD.HasTrueTohnoPowers(caster);
            return Math.Clamp(ProjectileSliceAngle + (boosted ? TohnoDomSliceAngleBonus : 0f), 30f, 360f);
        }
        protected internal override bool CanCast(Simulation sim, Unit caster)
        {
            if (IsLockedOn(caster)) return false;
            if (TohnoShikiD.IsVoidTrialActive(caster)) return true;
            if (TohnoShikiD.IsPureNanaya(caster)) return false;
            if (TohnoShikiD.IsSatsujinki(caster) && !TohnoShikiD.IsNanayaStance(caster)) return false;
            return true;
        }
        public override Ability AltSlotAbility(Simulation sim, Unit caster) =>
            TohnoShikiD.IsSatsujinki(caster) ? SatsujinkiF.Of(caster) : null;
        public override bool IsToggleOn(Unit caster) => IsActive(caster);
        internal override bool GrantsTrueSightInVision(Unit owner) => IsActive(owner);
        internal override bool TryModifyVision(Unit owner, float baseRadius, out VisionProfile profile)
        {
            if (IsActive(owner) && TohnoShikiD.HasTrueTohnoPowers(owner))
            {
                profile = VisionProfile.Circle(baseRadius, unobstructed: true);
                return true;
            }
            profile = default;
            return false;
        }
        internal override bool HasSnapshotState => true;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(PermanentVisionRadius);
            int bkCount = Math.Min(32, barrierKillCooldowns.Count);
            w.Write((byte)bkCount);
            for (int i = 0; i < bkCount; i++)
            {
                w.Write(barrierKillCooldowns[i].UnitId);
                w.Write(barrierKillCooldowns[i].Remaining);
            }
            w.Write(BuildingRiftCooldownRemaining);
            w.Write(nextBuildingRiftId);
            int rCount = Math.Min(16, buildingRifts.Count);
            w.Write((byte)rCount);
            for (int i = 0; i < rCount; i++)
            {
                var r = buildingRifts[i];
                w.Write(r.Id);
                w.Write(r.BuildingId);
                w.Write(r.Style);
                w.Write(r.EntryA.X); w.Write(r.EntryA.Y);
                w.Write(r.ExitB.X); w.Write(r.ExitB.Y);
                w.Write(r.CutOrigin.X); w.Write(r.CutOrigin.Y);
                w.Write(r.CutDir.X); w.Write(r.CutDir.Y);
                w.Write(r.HalfWidth);
                w.Write(r.Duration);
                w.Write(r.Age);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            float permVis = r.ReadSingle();
            if (!float.IsFinite(permVis) || permVis < 0f || permVis > 10000f)
                throw new InvalidDataException("Bad TohnoShikiCombo state.");
            PermanentVisionRadius = Math.Clamp(permVis, MinVisionRadius, StartVisionRadius);

            byte bkCount = r.ReadByte();
            if (bkCount > 32)
                throw new InvalidDataException("Bad TohnoShikiCombo barrier kill count.");
            barrierKillCooldowns.Clear();
            for (int i = 0; i < bkCount; i++)
            {
                int uid = r.ReadInt32();
                float rem = r.ReadSingle();
                if (uid < 0 || !float.IsFinite(rem) || rem < 0f || rem > 60f)
                    throw new InvalidDataException("Bad TohnoShikiCombo barrier kill entry.");
                if (rem > 1e-4f)
                    barrierKillCooldowns.Add((uid, rem));
            }

            float riftCd = r.ReadSingle();
            int nextId = r.ReadInt32();
            byte rCount = r.ReadByte();
            if (!float.IsFinite(riftCd) || riftCd < 0f || riftCd > 120f || nextId < 1 || rCount > 16)
                throw new InvalidDataException("Bad TohnoShikiCombo building rift header.");
            BuildingRiftCooldownRemaining = riftCd;
            nextBuildingRiftId = nextId;
            buildingRifts.Clear();
            for (int i = 0; i < rCount; i++)
            {
                int id = r.ReadInt32();
                int bId = r.ReadInt32();
                byte style = r.ReadByte();
                var entryA = new Vector2(r.ReadSingle(), r.ReadSingle());
                var exitB = new Vector2(r.ReadSingle(), r.ReadSingle());
                var cutOrigin = new Vector2(r.ReadSingle(), r.ReadSingle());
                var cutDir = new Vector2(r.ReadSingle(), r.ReadSingle());
                float halfW = r.ReadSingle();
                float dur = r.ReadSingle();
                float age = r.ReadSingle();
                if (id < 1 || bId < 0 || style > 1
                    || !Simulation.IsFinite(entryA) || !Simulation.IsFinite(exitB)
                    || !Simulation.IsFinite(cutOrigin) || !Simulation.IsFinite(cutDir)
                    || cutDir.LengthSquared() <= 1e-6f
                    || !float.IsFinite(halfW) || halfW < 10f || halfW > 400f
                    || !float.IsFinite(dur) || dur < 0.5f || dur > 120f
                    || !float.IsFinite(age) || age < 0f || age > 10000f)
                    throw new InvalidDataException("Bad TohnoShikiCombo building rift entry.");
                buildingRifts.Add(new BuildingRiftViewEntry(
                    id, bId, style, entryA, exitB, cutOrigin, Vector2.Normalize(cutDir), halfW, dur, age));
            }
        }

        internal override void ResetSnapshotState()
        {
            PermanentVisionRadius = StartVisionRadius;
            barrierKillCooldowns.Clear();
            healKillCueState.Clear();
            buildingRifts.Clear();
            BuildingRiftCooldownRemaining = 0f;
            nextBuildingRiftId = 1;
        }

        public float BarrierKillCooldownFor(int targetUnitId)
        {
            for (int i = 0; i < barrierKillCooldowns.Count; i++)
                if (barrierKillCooldowns[i].UnitId == targetUnitId)
                    return barrierKillCooldowns[i].Remaining;
            return 0f;
        }

        void SetBarrierKillCooldown(int targetUnitId, float duration)
        {
            if (targetUnitId < 0 || !(duration > 1e-4f)) return;
            for (int i = 0; i < barrierKillCooldowns.Count; i++)
            {
                if (barrierKillCooldowns[i].UnitId == targetUnitId)
                {
                    barrierKillCooldowns[i] = (targetUnitId, duration);
                    return;
                }
            }
            if (barrierKillCooldowns.Count < 32)
                barrierKillCooldowns.Add((targetUnitId, duration));
        }

        internal override void StepAlways(Simulation sim, Unit caster)
        {
            for (int i = barrierKillCooldowns.Count - 1; i >= 0; i--)
            {
                float rem = barrierKillCooldowns[i].Remaining - Simulation.TickDt;
                if (rem <= 1e-4f)
                    barrierKillCooldowns.RemoveAt(i);
                else
                    barrierKillCooldowns[i] = (barrierKillCooldowns[i].UnitId, rem);
            }

            if (BuildingRiftCooldownRemaining > 0f)
                BuildingRiftCooldownRemaining = Math.Max(0f, BuildingRiftCooldownRemaining - Simulation.TickDt);

            bool anyRiftExpired = false;
            for (int i = buildingRifts.Count - 1; i >= 0; i--)
            {
                var r = buildingRifts[i];
                float nextAge = r.Age + Simulation.TickDt;
                if (nextAge >= r.Duration - 1e-4f)
                {
                    buildingRifts.RemoveAt(i);
                    anyRiftExpired = true;
                }
                else
                {
                    buildingRifts[i] = new BuildingRiftViewEntry(
                        r.Id, r.BuildingId, r.Style, r.EntryA, r.ExitB, r.CutOrigin, r.CutDir, r.HalfWidth, r.Duration, nextAge);
                }
            }

            // Safety ejection: if a rift closes or Eyes end while standing inside unwalkable terrain, settle outside cleanly.
            if (sim != null && caster != null && caster.IsAlive
                && (anyRiftExpired || (buildingRifts.Count > 0 && !IsActive(caster)))
                && caster.Dash == null && caster.Knockback == null
                && !caster.HasFreePathing && !caster.IsHiddenFromMap
                && sim.Nav != null && sim.Nav.IsLoaded
                && !IsPointInBuildingRiftInternal(caster, caster, caster.Position)
                && !sim.Nav.IsWalkablePoint(caster.Position.X, caster.Position.Y))
            {
                sim.SettleAfterFreePathing(caster);
                caster.MoveTarget = null;
                caster.moveWaypoints.Clear();
            }
        }

        public bool HasBuildingRift(int buildingId)
        {
            for (int i = 0; i < buildingRifts.Count; i++)
                if (buildingRifts[i].BuildingId == buildingId) return true;
            return false;
        }

        internal bool TrySliceBuilding(Simulation sim, Unit caster, Vector2 probePoint, Vector2 dir)
        {
            if (sim == null || caster == null || !caster.IsAlive || caster.ArePassivesDisabled)
                return false;
            if (!TohnoShikiD.IsSatsujinki(caster) || !IsActive(caster))
                return false;
            if (sim.Nav == null || !sim.Nav.IsLoaded || sim.Nav.BuildingCount == 0)
                return false;
            if ((sim.Rounds.Enabled && sim.Rounds.InBuyPhase) || TohnoShikiD.IsVoidTrialActive(caster))
                return false;
            if (!sim.Wtf && BuildingRiftCooldownRemaining > 1e-4f)
                return false;

            var cutDir = dir.LengthSquared() > 1e-6f ? Vector2.Normalize(dir) : Simulation.SafeForward(caster);
            if (!sim.Nav.TryFindBuildingAtOrNear(probePoint, maxDist: 96f, out var building)
                && !sim.Nav.TryFindBuildingAtOrNear(probePoint + cutDir * 72f, maxDist: 96f, out building)
                && !sim.Nav.TryFindBuildingAtOrNear(probePoint + cutDir * 140f, maxDist: 96f, out building))
                return false;

            if (building == null || building.Zone != MapNavGrid.ZoneArena)
                return false;
            if (HasBuildingRift(building.Id))
                return false;
            if (building.ApproxRadius < 150f || building.ApproxRadius > 2000f
                || building.EdgeCellCenters == null || building.EdgeCellCenters.Length < 4
                || building.ExitPoints == null || building.ExitPoints.Length == 0)
                return false;

            // Skip steep multi-terrace/cliff retaining structures whose perimeter ground heights vary dramatically.
            float minExitH = float.PositiveInfinity;
            float maxExitH = float.NegativeInfinity;
            for (int i = 0; i < building.ExitPoints.Length; i++)
            {
                var ep = building.ExitPoints[i];
                float h = sim.Nav.GroundHeight(ep.X, ep.Y);
                if (h < minExitH) minExitH = h;
                if (h > maxExitH) maxExitH = h;
            }
            if (maxExitH - minExitH > 180f)
                return false;

            var right = new Vector2(-cutDir.Y, cutDir.X);
            float minPerp = float.PositiveInfinity;
            float maxPerp = float.NegativeInfinity;
            for (int i = 0; i < building.EdgeCellCenters.Length; i++)
            {
                float p = Vector2.Dot(building.EdgeCellCenters[i] - building.Center, right);
                if (p < minPerp) minPerp = p;
                if (p > maxPerp) maxPerp = p;
            }
            float spanWidth = maxPerp - minPerp;
            float rawPerp = Vector2.Dot(probePoint - building.Center, right);
            float perpOffset;
            if (spanWidth < BuildingRiftHalfWidth * 2.0f)
            {
                perpOffset = 0f;
            }
            else
            {
                float margin = MathF.Min(spanWidth * 0.35f, BuildingRiftHalfWidth * 0.75f);
                perpOffset = Math.Clamp(rawPerp, minPerp + margin, maxPerp - margin);
            }
            if (MathF.Abs(rawPerp - perpOffset) > BuildingRiftHalfWidth + 72f)
                return false;

            var anchor = building.Center + right * perpOffset;
            float scanMax = building.ApproxRadius + 80f;
            const float ScanStep = 16f;
            float firstHitT = float.PositiveInfinity;
            float lastHitT = float.NegativeInfinity;
            for (float t = -scanMax; t <= scanMax; t += ScanStep)
            {
                var pt = anchor + cutDir * t;
                sim.Nav.CellOf(pt.X, pt.Y, out int col, out int row);
                if (sim.Nav.GetBuildingIdAtCell(col, row) == building.Id)
                {
                    if (t < firstHitT) firstHitT = t;
                    if (t > lastHitT) lastHitT = t;
                }
            }
            if (firstHitT > lastHitT)
                return false;

            bool foundEntry = false, foundExit = false;
            Vector2 entryA = default, exitB = default;
            for (float t = firstHitT - ScanStep; t >= firstHitT - 280f; t -= ScanStep)
            {
                var pt = anchor + cutDir * t;
                if (sim.Nav.IsTraversableInZone(pt.X, pt.Y, building.Zone))
                {
                    entryA = pt;
                    var ext = pt - cutDir * 24f;
                    if (sim.Nav.IsTraversableInZone(ext.X, ext.Y, building.Zone))
                        entryA = ext;
                    foundEntry = true;
                    break;
                }
            }
            for (float t = lastHitT + ScanStep; t <= lastHitT + 280f; t += ScanStep)
            {
                var pt = anchor + cutDir * t;
                if (sim.Nav.IsTraversableInZone(pt.X, pt.Y, building.Zone))
                {
                    exitB = pt;
                    var ext = pt + cutDir * 24f;
                    if (sim.Nav.IsTraversableInZone(ext.X, ext.Y, building.Zone))
                        exitB = ext;
                    foundExit = true;
                    break;
                }
            }
            if (!foundEntry || !foundExit)
                return false;

            float chordLen = Vector2.Distance(entryA, exitB);
            if (chordLen < 64f || chordLen > building.ApproxRadius * 2.6f + 420f)
                return false;

            // Both entryA and exitB are verified walkable ZoneArena streets on opposite sides of this building;
            // verify the chord doesn't bridge across a completely different zone or far outside the building footprint.
            int checkSteps = Math.Max(4, (int)MathF.Ceiling(chordLen / 32f));
            float padBounds = 260f;
            float bMinX = building.Min.X - padBounds, bMaxX = building.Max.X + padBounds;
            float bMinY = building.Min.Y - padBounds, bMaxY = building.Max.Y + padBounds;
            for (int s = 1; s < checkSteps; s++)
            {
                var p = Vector2.Lerp(entryA, exitB, s / (float)checkSteps);
                if (p.X < bMinX || p.X > bMaxX || p.Y < bMinY || p.Y > bMaxY)
                    return false;
                byte z = sim.Nav.ZoneId(p.X, p.Y);
                if (z != MapNavGrid.ZoneOutside && z != building.Zone)
                    return false;
            }

            if (buildingRifts.Count >= BuildingRiftMaxCount)
                buildingRifts.RemoveAt(0);

            var cutOrigin = (entryA + exitB) * 0.5f;
            const byte style = 1; // Satsujinki surgical crimson
            int id = nextBuildingRiftId++;
            buildingRifts.Add(new BuildingRiftViewEntry(
                id, building.Id, style, entryA, exitB, cutOrigin, cutDir, BuildingRiftHalfWidth, BuildingRiftDuration, age: 0f));

            BuildingRiftCooldownRemaining = sim.Wtf ? 0f : BuildingRiftCooldown;
            EmitCue(sim, caster, CueBuildingRift, cutOrigin);
            return true;
        }

        // ---- IBuildingRiftAbility (private View snapshot: only Satsujinki with Eyes open sees his cut slits) ----

        bool IBuildingRiftAbility.AreBuildingRiftsVisibleToOwner(Unit owner) =>
            owner != null && owner.IsAlive && TohnoShikiD.IsSatsujinki(owner) && IsActive(owner) && buildingRifts.Count > 0;

        int IBuildingRiftAbility.CopyBuildingRifts(Unit owner, Span<BuildingRiftViewEntry> buffer)
        {
            if (owner == null || !owner.IsAlive || !TohnoShikiD.IsSatsujinki(owner) || !IsActive(owner))
                return 0;
            int n = Math.Min(buffer.Length, buildingRifts.Count);
            for (int i = 0; i < n; i++)
                buffer[i] = buildingRifts[i];
            return n;
        }

        // ---- IDynamicTerrainAbility (only Satsujinki with Mystic Eyes open can walk/dash through cut building slits) ----

        bool IDynamicTerrainAbility.HasDynamicObstacles => false;

        bool IDynamicTerrainAbility.HasTerrainBypassFor(Unit owner, Unit mover) =>
            owner != null && mover == owner && owner.IsAlive
            && TohnoShikiD.IsSatsujinki(owner) && IsActive(owner)
            && buildingRifts.Count > 0;

        bool IsPointInBuildingRiftInternal(Unit owner, Unit mover, Vector2 point)
        {
            if (owner == null || mover != owner || !owner.IsAlive
                || !TohnoShikiD.IsSatsujinki(owner) || !IsActive(owner)
                || buildingRifts.Count == 0)
                return false;
            for (int i = 0; i < buildingRifts.Count; i++)
            {
                var r = buildingRifts[i];
                float effR = r.HalfWidth + 8f;
                if (DistSqPointToSegment(point, r.EntryA, r.ExitB, out _) <= effR * effR)
                    return true;
            }
            return false;
        }

        bool IDynamicTerrainAbility.IsPointInTerrainBypass(Unit owner, Unit mover, Vector2 point) =>
            IsPointInBuildingRiftInternal(owner, mover, point);

        bool IDynamicTerrainAbility.TrySlideAlongTerrainBypass(Unit owner, Unit mover, Vector2 from, Vector2 goal, float budget, out Vector2 next)
        {
            next = from;
            if (owner == null || mover != owner || budget <= 1e-4f || !IsPointInBuildingRiftInternal(owner, mover, from))
                return false;
            var toGoal = goal - from;
            float goalDistSq = toGoal.LengthSquared();
            if (goalDistSq <= 1e-4f) return false;
            var goalDir = toGoal / MathF.Sqrt(goalDistSq);

            Vector2 bestCand = from;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < buildingRifts.Count; i++)
            {
                var r = buildingRifts[i];
                float passR = r.HalfWidth + 8f;
                if (DistSqPointToSegment(from, r.EntryA, r.ExitB, out var closest) > passR * passR)
                    continue;
                var slideDir = Vector2.Dot(goalDir, r.CutDir) >= 0f ? r.CutDir : -r.CutDir;
                var toCenter = closest - from;
                float centerDist = toCenter.Length();
                var moveDir = slideDir;
                if (centerDist > passR * 0.45f)
                    moveDir = Vector2.Normalize(slideDir + (toCenter / centerDist) * 0.55f);
                var cand = from + moveDir * budget;
                if (!IsPointInBuildingRiftInternal(owner, mover, cand)) continue;
                float progress = Vector2.Dot(cand - from, goalDir);
                if (progress > bestScore)
                {
                    bestScore = progress;
                    bestCand = cand;
                }
            }
            if (bestScore <= 1e-3f) return false;
            next = bestCand;
            return true;
        }

        bool IDynamicTerrainAbility.TryBuildTerrainBypassPath(Simulation sim, Unit owner, Unit mover,
            Vector2 from, Vector2 goal, List<Vector2> outWaypoints)
        {
            if (sim == null || owner == null || mover != owner || sim.Nav == null || !sim.Nav.IsLoaded)
                return false;
            if (!owner.IsAlive || !TohnoShikiD.IsSatsujinki(owner) || !IsActive(owner) || buildingRifts.Count == 0)
                return false;

            float directDist = Vector2.Distance(from, goal);
            if (directDist <= 8f) return false;

            int bestIdx = -1;
            float bestTotal = float.PositiveInfinity;
            Vector2 bestEntry = default, bestExit = default;
            bool bestGoalInside = false;

            for (int i = 0; i < buildingRifts.Count; i++)
            {
                var r = buildingRifts[i];
                float passR = r.HalfWidth + 8f;
                float dA = Vector2.Distance(from, r.EntryA);
                float dB = Vector2.Distance(from, r.ExitB);
                Vector2 entry = dA <= dB ? r.EntryA : r.ExitB;
                Vector2 exit = dA <= dB ? r.ExitB : r.EntryA;

                float dFromSegSq = DistSqPointToSegment(from, r.EntryA, r.ExitB, out var fromClosest);
                float dGoalSegSq = DistSqPointToSegment(goal, r.EntryA, r.ExitB, out var goalClosest);
                bool fromInside = dFromSegSq <= passR * passR;
                bool goalInside = dGoalSegSq <= passR * passR;

                if (fromInside) entry = fromClosest;
                if (goalInside) exit = goalClosest;

                float dEntry = Vector2.Distance(from, entry);
                float dThrough = Vector2.Distance(entry, exit);
                float dExit = Vector2.Distance(exit, goal);
                if (dEntry > 750f) continue;

                float total = dEntry + dThrough + dExit;
                if (!fromInside && !goalInside && total > directDist * 1.75f + 260f)
                    continue;

                bool entryOk = fromInside || dEntry <= passR + 24f || sim.Nav.TraceSegment(from, entry, out _);
                if (!entryOk) continue;

                if (total < bestTotal)
                {
                    bestTotal = total;
                    bestIdx = i;
                    bestEntry = entry;
                    bestExit = exit;
                    bestGoalInside = goalInside;
                }
            }

            if (bestIdx < 0) return false;
            outWaypoints.Clear();
            if (Vector2.DistanceSquared(from, bestEntry) > 16f * 16f)
                outWaypoints.Add(bestEntry);
            if (Vector2.DistanceSquared(bestEntry, bestExit) > 16f * 16f)
                outWaypoints.Add(bestExit);
            if (!bestGoalInside && Vector2.DistanceSquared(bestExit, goal) > 16f * 16f)
                outWaypoints.Add(goal);
            return outWaypoints.Count > 0;
        }

        static bool CanDashSliceBuilding(Ability dashAbility) =>
            dashAbility is TohnoShikiQ
            || dashAbility is TohnoShikiE
            || dashAbility is NanayaQ2
            || dashAbility is NanayaE
            || dashAbility is TrueTohnoT;

        bool IDynamicTerrainAbility.TryCarveTerrainBypassOnDash(Simulation sim, Unit owner, Unit mover, Ability dashAbility, Vector2 from, Vector2 wallStop, Vector2 dir)
        {
            if (owner == null || mover != owner || dashAbility == null || !CanDashSliceBuilding(dashAbility))
                return false;
            if (!TohnoShikiD.IsSatsujinki(owner) || !IsActive(owner))
                return false;
            return TrySliceBuilding(sim, owner, wallStop, dir);
        }

        bool IDynamicTerrainAbility.TraceDynamicObstacle(Simulation sim, Unit owner, Unit mover, Vector2 from, Vector2 to, float moverRadius, out Vector2 safe, out Vector2 normal)
        {
            safe = to;
            normal = Vector2.Zero;
            return false;
        }

        static float DistSqPointToSegment(Vector2 p, Vector2 a, Vector2 b, out Vector2 closest)
        {
            var ab = b - a;
            float lenSq = ab.LengthSquared();
            float t = lenSq > 1e-6f ? Math.Clamp(Vector2.Dot(p - a, ab) / lenSq, 0f, 1f) : 0f;
            closest = a + ab * t;
            return Vector2.DistanceSquared(p, closest);
        }

        bool IBarrierBreakerAbility.TryBreakTargetBarrier(
            Simulation sim, Unit owner, Unit hpTarget, Unit source, bool isDamageOverTime, Vector2? attackTravel)
        {
            if (sim == null || !sim.IsAuthority || owner == null || hpTarget == null)
                return false;
            if (!owner.IsAlive || !hpTarget.IsAlive || owner.ArePassivesDisabled)
                return false;
            if (!TohnoShikiD.IsSatsujinki(owner) || !IsActive(owner))
                return false;
            if (BarrierKillCooldownFor(hpTarget.Id) > 1e-4f)
                return false;

            float barrier = hpTarget.BarrierFor(source, isDamageOverTime, attackTravel);
            if (barrier <= 1e-3f)
                return false;

            float broken = hpTarget.AbsorbBarrierDamage(barrier, source, isDamageOverTime, attackTravel, sim);
            if (broken <= 1e-3f)
                return false;

            SetBarrierKillCooldown(hpTarget.Id, SatsujinkiBarrierKillCooldown);
            EmitCue(sim, owner, CueBarrierKill, hpTarget.Position);
            return true;
        }

        bool IEnemyHealInterceptorAbility.TryInterceptEnemyHeal(Simulation sim, Unit owner, Unit target, float effectiveAmount)
        {
            if (sim == null || !sim.IsAuthority || owner == null || target == null || !(effectiveAmount > 0f))
                return false;
            if (!owner.IsAlive || !target.IsAlive || owner.ArePassivesDisabled)
                return false;
            if (owner.IsHiddenFromMap || owner.IsHiddenByItem)
                return false;
            if (!TohnoShikiD.IsSatsujinki(owner) || !IsActive(owner))
                return false;
            if (target.Kind != UnitKind.Hero || !sim.AreHostile(owner, target))
                return false;
            if (target.IsHiddenFromMap || target.IsProtected || target.IsComboProtected)
                return false;
            if (sim.Rounds.Enabled && sim.Rounds.InBuyPhase)
                return false;
            if (TohnoShikiD.IsVoidTrialActive(owner) || sim.IsBenchedInDuel(owner) || sim.IsBenchedInDuel(target))
                return false;

            var vision = sim.GetUnitVision(owner);
            if (vision.MaxRadius <= 0f || !vision.Contains(owner.Position, target.Position))
                return false;
            if (!vision.Unobstructed && sim.Nav != null && sim.Nav.IsLoaded
                && !sim.Nav.HasLineOfSight(owner.Position, target.Position, sim.Rounds.TohnoMansionEvent.BlockedDoorSightMask))
                return false;
            if (target.IsInvisible && !sim.HasTrueSightFor(target, owner))
                return false;

            float missingHp = Math.Max(0f, target.MaxHealth - target.Health);
            float toConvert = Math.Min(effectiveAmount, missingHp);
            if (toConvert > 1e-4f)
            {
                float added = TohnoShikiD.AddDirectDeferredDamage(sim, owner, target, toConvert);
                if (added > 1e-4f)
                    TryEmitHealKilledCue(sim, owner, target, added);
            }
            return true;
        }

        void TryEmitHealKilledCue(Simulation sim, Unit owner, Unit target, float added)
        {
            const int MinCueTickGap = 39; // ~0.65 s at 60 Hz
            bool hasPrev = healKillCueState.TryGetValue(target.Id, out var state);
            float accum = state.PendingAmount + added;
            bool tickReady = !hasPrev || sim.Tick < state.LastCueTick || (sim.Tick - state.LastCueTick) >= MinCueTickGap;
            if (tickReady && (added >= 12f || accum >= 18f))
            {
                healKillCueState[target.Id] = (sim.Tick, 0f);
                EmitCue(sim, owner, CueHealKilled, target.Position);
            }
            else
            {
                healKillCueState[target.Id] = (hasPrev ? state.LastCueTick : 0L, accum);
            }
        }

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (TohnoMysticEyesModifier.Of(caster) is TohnoMysticEyesModifier mod && mod.Active)
            {
                float top = mod.StartVisionRadius;
                float cur = mod.EventVisionRadius > 0f ? mod.EventVisionRadius : mod.CurrentVisionRadius;
                float span = Math.Max(1f, top - mod.MinVisionRadius);
                float left = Math.Max(0f, cur - mod.MinVisionRadius);
                remainingSeconds = mod.VisionDecayPerSecond > 0.01f ? left / mod.VisionDecayPerSecond : 0f;
                return Math.Clamp(left / span, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        internal void LockMysticEyesForMansionEvent(Simulation sim, Unit caster, bool applyMinFloor = true)
        {
            if (sim == null || !sim.IsAuthority || caster == null || !caster.IsAlive) return;
            if (caster.Casting == this) sim.CancelCast(caster, startCooldown: false);
            CooldownRemaining = 0f;

            // Keep Tohno's full current Mystic Eyes vision (not capped to 600 u); only other heroes suffer the 600 u mist cap.
            // If eyes were already exhausted prior to Round 10, grant a minimal 30 s floor so Round 10 never instant-loses on frame 1.
            if (applyMinFloor && PermanentVisionRadius <= MinVisionRadius + 1f)
                PermanentVisionRadius = Math.Min(StartVisionRadius, MinVisionRadius + 180f);
            float startCur = Math.Clamp(PermanentVisionRadius, MinVisionRadius, StartVisionRadius);
            var mod = TohnoMysticEyesModifier.Of(caster)
                ?? sim.ApplyModifier<TohnoMysticEyesModifier>(caster, caster, 9999f, bypassInvulnerability: true);
            if (mod != null)
            {
                mod.Active = true;
                mod.LockedOn = true;
                mod.StartVisionRadius = StartVisionRadius;
                mod.VisionDecayPerSecond = TohnoMansionEventState.MansionEyesDecayPerSecond;
                mod.MinVisionRadius = MinVisionRadius;
                mod.CurrentVisionRadius = startCur;
                mod.EventVisionRadius = -1f;
                mod.OutgoingDamagePct = EffectiveOutgoingDamagePercent(caster);
                mod.MoveSpeedPct = EffectiveMoveSpeedPercent(caster);
            }
            EmitCue(sim, caster, CueGlassesOff, caster.Position);
        }

        internal void UnlockMysticEyesAfterMansionEvent(Simulation sim, Unit caster)
        {
            if (caster == null) return;
            var mod = TohnoMysticEyesModifier.Of(caster);
            if (mod != null)
            {
                mod.LockedOn = false;
                mod.EventVisionRadius = -1f;
            }
            PutGlassesOn(sim, caster, startCooldown: false, forceUnlock: true);
        }

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            bool inVoid = TohnoShikiD.IsVoidTrialActive(caster);
            if (!IsActive(caster) && !inVoid)
            {
                handled = false;
                return false;
            }

            if (caster == null || !caster.IsAlive || caster.IsStunned || caster.HasModifierActionBlocker
                || !IsReadyFor(sim, caster) || !CanCast(sim, caster))
            {
                handled = false;
                return true;
            }

            if (!IsActive(caster))
            {
                // Inside the first-person Void Mansion, slipping glasses off is instant and never stops WASD movement.
                Execute(sim, caster, target);
                handled = true;
                return true;
            }

            PutGlassesOn(sim, caster, startCooldown: !inVoid, customCooldown: inVoid ? VoidGlassesCooldown : -1f);
            handled = true;
            return true;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (caster == null || !caster.IsAlive) return;
            bool inVoid = TohnoShikiD.IsVoidTrialActive(caster);

            if (IsActive(caster))
            {
                PutGlassesOn(sim, caster, startCooldown: !inVoid, customCooldown: inVoid ? VoidGlassesCooldown : -1f);
                return;
            }

            // Override default full cooldown with toggle lockout (1 s for both base & True Tohno) before glasses can be put back on.
            CooldownRemaining = sim.Wtf ? 0f : (inVoid ? 0.35f : RecastCooldown);

            float startCur = Math.Clamp(PermanentVisionRadius, MinVisionRadius, StartVisionRadius);
            var mod = TohnoMysticEyesModifier.Of(caster)
                ?? sim.ApplyModifier<TohnoMysticEyesModifier>(caster, caster, 9999f, bypassInvulnerability: inVoid);
            if (mod != null)
            {
                mod.Active = true;
                mod.StartVisionRadius = StartVisionRadius;
                mod.VisionDecayPerSecond = EffectiveVisionDecayPerSecond(caster);
                mod.MinVisionRadius = MinVisionRadius;
                mod.CurrentVisionRadius = startCur;
                mod.OutgoingDamagePct = EffectiveOutgoingDamagePercent(caster);
                mod.MoveSpeedPct = EffectiveMoveSpeedPercent(caster);
            }

            EmitCue(sim, caster, CueGlassesOff, caster.Position);
        }

        internal void PutGlassesOn(Simulation sim, Unit caster, bool startCooldown, float customCooldown = -1f, bool forceUnlock = false)
        {
            if (caster == null) return;
            var mod = TohnoMysticEyesModifier.Of(caster);
            if (!forceUnlock && mod != null && mod.Active && mod.LockedOn)
                return;
            bool wasActive = mod != null && mod.Active;
            if (mod != null)
            {
                PermanentVisionRadius = Math.Clamp(mod.CurrentVisionRadius, MinVisionRadius, StartVisionRadius);
                mod.CurrentVisionRadius = PermanentVisionRadius;
                mod.Active = false;
                mod.LockedOn = false;
                mod.EventVisionRadius = -1f;
                if (PermanentVisionRadius >= StartVisionRadius - 0.5f)
                    caster.modifiers.Remove(mod);
            }
            if (TohnoShikiD.Of(caster) is TohnoShikiD stance)
                stance.OnMysticEyesEnded();
            if (customCooldown > 0f)
                CooldownRemaining = sim != null && sim.Wtf ? 0f : customCooldown;
            else if (startCooldown)
                ApplyCompleteCooldown(sim, caster);
            if (wasActive && sim != null)
            {
                if (caster.IsAlive && !caster.HasFreePathing && !caster.IsHiddenFromMap
                    && sim.Nav != null && sim.Nav.IsLoaded
                    && !sim.Nav.IsWalkablePoint(caster.Position.X, caster.Position.Y))
                {
                    sim.SettleAfterFreePathing(caster);
                    caster.MoveTarget = null;
                    caster.moveWaypoints.Clear();
                }
                EmitCue(sim, caster, CueGlassesOn, caster.Position);
            }
        }

        static bool IsFinisherCutsceneActive(Unit caster) =>
            TrueTohnoCombo.Of(caster)?.Active == true
            || PureNanayaCombo.Of(caster)?.IsCutsceneStage == true;

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (caster == null || !caster.IsAlive) return;
            var mod = TohnoMysticEyesModifier.Of(caster);
            if (mod != null && mod.Active)
            {
                if (mod.LockedOn)
                {
                    mod.VisionDecayPerSecond = TohnoMansionEventState.MansionEyesDecayPerSecond;
                    mod.OutgoingDamagePct = EffectiveOutgoingDamagePercent(caster);
                    mod.MoveSpeedPct = EffectiveMoveSpeedPercent(caster);
                    bool inBuy = sim != null && sim.Rounds.Enabled && sim.Rounds.InBuyPhase;
                    bool holdEyes = sim != null && (sim.IsMansionFinaleActive || sim.IsMansionTriggerVictoryPending());
                    if (!inBuy && !holdEyes && !IsFinisherCutsceneActive(caster))
                    {
                        mod.StepVision(dt);
                        if (mod.EventVisionRadius > 0f)
                            mod.EventVisionRadius = Math.Max(MinVisionRadius, mod.EventVisionRadius - dt * TohnoMansionEventState.MansionEyesDecayPerSecond);
                    }
                    PermanentVisionRadius = mod.CurrentVisionRadius;
                    return;
                }
                float sprintPenalty = TohnoShikiD.Of(caster)?.VoidTrial.IsSprinting == true
                    ? TohnoVoidTrial.SprintExtraEyesDecay
                    : 0f;
                mod.VisionDecayPerSecond = EffectiveVisionDecayPerSecond(caster) + sprintPenalty;
                mod.OutgoingDamagePct = EffectiveOutgoingDamagePercent(caster);
                mod.MoveSpeedPct = EffectiveMoveSpeedPercent(caster);
                if (!IsFinisherCutsceneActive(caster))
                    mod.StepVision(dt);
                PermanentVisionRadius = mod.CurrentVisionRadius;
            }
            else if (PermanentVisionRadius < StartVisionRadius - 0.5f && mod == null && sim.IsAuthority)
            {
                // Restore passive permanent vision cap if the modifier was cleared outside round reset.
                var restored = sim.ApplyModifier<TohnoMysticEyesModifier>(caster, caster, 9999f);
                if (restored != null)
                {
                    restored.Active = false;
                    restored.StartVisionRadius = StartVisionRadius;
                    restored.VisionDecayPerSecond = EffectiveVisionDecayPerSecond(caster);
                    restored.MinVisionRadius = MinVisionRadius;
                    restored.CurrentVisionRadius = PermanentVisionRadius;
                    restored.OutgoingDamagePct = EffectiveOutgoingDamagePercent(caster);
                    restored.MoveSpeedPct = EffectiveMoveSpeedPercent(caster);
                }
            }
        }

        void ISpatialBarrierAbility.ResolveSpatialBarrier(Simulation sim, Unit owner)
        {
            if (sim == null || owner == null || !owner.IsAlive) return;
            if (!IsActive(owner)) return;
            if (owner.IsStunned || owner.HasModifierActionBlocker || owner.IsHiddenFromMap || owner.IsHiddenByItem) return;

            var facingDir = owner.Facing.LengthSquared() > 1e-6f ? Vector2.Normalize(owner.Facing) : Vector2.UnitX;
            float sliceAngle = EffectiveProjectileSliceAngle(owner);
            int maxSliceLevel = EffectiveProjectileSliceMaxLevel(owner);
            bool unlimitedSlice = maxSliceLevel >= UnlimitedProjectileSliceLevel;
            float halfRad = sliceAngle * 0.5f * (MathF.PI / 180f);
            float cosHalf = MathF.Cos(halfRad);
            int selfIdx = owner.abilities.IndexOf(this);

            for (int i = 0; i < sim.Projectiles.Count; i++)
            {
                var p = sim.Projectiles[i];
                if (p.PendingEnd != null || !sim.IsProjectileHostileTo(p, owner)) continue;
                if (!p.Params.HitUnits || !p.Params.CollideWithAttacks || (!unlimitedSlice && p.Params.Level <= 0)) continue;
                if (p.Params.BypassInvulnerability) continue;

                var source = sim.GetUnit(p.SourceId);
                if (source != null && p.SourceItem == ItemId.None
                    && p.AbilityIndex >= 0 && p.AbilityIndex < source.abilities.Count
                    && source.abilities[p.AbilityIndex].IsCombo)
                    continue;

                if (!unlimitedSlice)
                {
                    var attacker = sim.EffectiveProjectileAttacker(p, source);
                    int effProjLvl = Simulation.BoostLevelAgainst(attacker, owner, p.Params.Level, 0,
                        minLevel: 1, isItem: p.SourceItem != ItemId.None);
                    if (effProjLvl > maxSliceLevel) continue;
                }

                // Evaluate the tick travel segment [p.From, p.Position] so fast LVL 1 projectiles never tunnel past.
                Vector2 seg = p.Position - p.From;
                float segLenSq = seg.LengthSquared();
                float t = segLenSq > 1e-6f
                    ? Math.Clamp(Vector2.Dot(owner.Position - p.From, seg) / segLenSq, 0f, 1f)
                    : 1f;
                Vector2 closest = p.From + seg * t;

                float reach = ProjectileSliceRange + MathF.Min(40f, p.Params.Radius * 0.5f);
                Vector2 toCut = closest - owner.Position;
                float distSq = toCut.LengthSquared();
                if (distSq > reach * reach) continue;

                // Require the projectile intercept point (or its approach origin if sweeping through center) to be in front.
                if (distSq > 1e-4f)
                {
                    float dist = MathF.Sqrt(distSq);
                    if (Vector2.Dot(facingDir, toCut / dist) < cosHalf) continue;
                }
                else
                {
                    Vector2 fromOffset = p.From - owner.Position;
                    float fromLenSq = fromOffset.LengthSquared();
                    if (fromLenSq <= 1e-4f || Vector2.Dot(facingDir, fromOffset / MathF.Sqrt(fromLenSq)) < cosHalf)
                        continue;
                }

                // Place the cut cue cleanly on the incoming segment in front of Tohno.
                Vector2 cutPos = closest;
                if (distSq < 55f * 55f && segLenSq > 1e-4f)
                {
                    Vector2 backDir = -Vector2.Normalize(seg);
                    cutPos = owner.Position + backDir * MathF.Min(70f, ProjectileSliceRange * 0.45f);
                }

                p.Position = cutPos;
                p.PendingEnd = ProjectileEnd.Blocked;
                if (selfIdx >= 0)
                    sim.EmitEvent(owner.Id, SimEventKind.AbilityCue, selfIdx, position: cutPos, secondaryId: CueSliceProjectile);
            }
        }

        internal override void ForceEndCombo(Simulation sim, Unit caster)
        {
            if (caster == null) return;
            if (caster.Casting == this) sim.CancelCast(caster, startCooldown: false);
            PutGlassesOn(sim, caster, startCooldown: false);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            barrierKillCooldowns.Clear();
            healKillCueState.Clear();
            buildingRifts.Clear();
            BuildingRiftCooldownRemaining = 0f;
            nextBuildingRiftId = 1;
            if (caster == null) return;
            if (caster.Casting == this) sim.CancelCast(caster, startCooldown: false);
            PutGlassesOn(sim, caster, startCooldown: false, forceUnlock: true);
            float roundRestore = EffectiveRoundVisionRestore(caster);
            if (roundRestore > 0f && PermanentVisionRadius < StartVisionRadius - 0.5f)
            {
                PermanentVisionRadius = Math.Min(StartVisionRadius, PermanentVisionRadius + roundRestore);
                var mod = TohnoMysticEyesModifier.Of(caster);
                if (mod != null)
                {
                    mod.CurrentVisionRadius = PermanentVisionRadius;
                    if (PermanentVisionRadius >= StartVisionRadius - 0.5f)
                        caster.modifiers.Remove(mod);
                }
            }
        }

        internal void RestoreVisionRadius(Unit caster, float delta, bool clearCooldown)
        {
            if (caster == null) return;
            if (delta > 0f)
            {
                PermanentVisionRadius = Math.Min(StartVisionRadius, PermanentVisionRadius + delta);
                var mod = TohnoMysticEyesModifier.Of(caster);
                if (mod != null)
                {
                    mod.CurrentVisionRadius = Math.Min(StartVisionRadius, Math.Max(mod.CurrentVisionRadius + delta, PermanentVisionRadius));
                    PermanentVisionRadius = mod.CurrentVisionRadius;
                }
            }
            if (clearCooldown)
                CooldownRemaining = 0f;
        }

        internal void ResetVisionDebuff(Unit caster)
        {
            PermanentVisionRadius = StartVisionRadius;
            CooldownRemaining = 0f;
            if (caster == null) return;
            var mod = TohnoMysticEyesModifier.Of(caster);
            if (mod != null)
            {
                mod.CurrentVisionRadius = StartVisionRadius;
                mod.Active = false;
                mod.LockedOn = false;
                mod.EventVisionRadius = -1f;
                caster.modifiers.Remove(mod);
            }
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            if (caster == null) return;
            var mod = TohnoMysticEyesModifier.Of(caster);
            if (mod == null) return;
            PermanentVisionRadius = Math.Clamp(mod.CurrentVisionRadius, MinVisionRadius, StartVisionRadius);
            mod.CurrentVisionRadius = PermanentVisionRadius;
            mod.Active = false;
            mod.LockedOn = false;
            mod.EventVisionRadius = -1f;
            if (PermanentVisionRadius >= StartVisionRadius - 0.5f)
                caster.modifiers.Remove(mod);
        }

    }

    /// <summary>
    /// Mystic Eyes of Death Perception state from <see cref="TohnoShikiCombo"/>:
    /// while <see cref="Active"/> is true (glasses off), isolates Tohno's vision, continuously shrinks his
    /// permanent vision cap every second, and grants bonus outgoing damage and movement speed.
    /// When glasses are put back on (<see cref="Active"/> = false), buffs and vision isolation end,
    /// while the reduced <see cref="VisionRadiusCap"/> persists permanently for the rest of the match.
    /// Must be registered append-only in <see cref="ModifierTypes"/>.
    /// </summary>
    public sealed class TohnoMysticEyesModifier : Modifier
    {
        public bool Active { get; internal set; } = true;
        public bool LockedOn { get; internal set; }
        public float Elapsed { get; internal set; }
        public float StartVisionRadius { get; internal set; } = TohnoShikiD.DefaultBaseVisionRadius;
        public float VisionDecayPerSecond { get; internal set; } = 20f;
        public float MinVisionRadius { get; internal set; } = 180f;
        public float CurrentVisionRadius { get; internal set; } = TohnoShikiD.DefaultBaseVisionRadius;
        public float EventVisionRadius { get; internal set; } = -1f;
        public float OutgoingDamagePct { get; internal set; } = 0f;
        public float MoveSpeedPct { get; internal set; } = 12f;

        public static TohnoMysticEyesModifier Of(Unit unit) => unit?.FindModifier<TohnoMysticEyesModifier>();

        /// <summary>0 = fresh full vision, 1 = vision collapsed to <see cref="MinVisionRadius"/>.</summary>
        public float VisionStrain01
        {
            get
            {
                float top = StartVisionRadius;
                float cur = EventVisionRadius > 0f ? EventVisionRadius : CurrentVisionRadius;
                float span = top - MinVisionRadius;
                if (span <= 1f) return 1f;
                return Math.Clamp((top - cur) / span, 0f, 1f);
            }
        }

        public override bool InfiniteDuration => true;
        public override bool SurvivesDeath => true;
        public override bool SurvivesRoundReset => true;
        public override bool IsolatesOwnerVision => Active;
        public override float VisionRadiusCap =>
            (Active && LockedOn && EventVisionRadius > 0f)
                ? EventVisionRadius
                : (Active || CurrentVisionRadius < StartVisionRadius - 0.5f ? CurrentVisionRadius : -1f);
        public override float OutgoingDamagePercent => Active ? OutgoingDamagePct : 0f;
        public override float MoveSpeedPercent => Active ? MoveSpeedPct : 0f;
        internal override bool RemovedOnCasterLoadoutChange => true;

        internal void StepVision(float dt)
        {
            Elapsed += dt;
            CurrentVisionRadius = Math.Max(MinVisionRadius, CurrentVisionRadius - dt * VisionDecayPerSecond);
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(Active);
            w.Write(LockedOn);
            w.Write(Elapsed);
            w.Write(StartVisionRadius);
            w.Write(VisionDecayPerSecond);
            w.Write(MinVisionRadius);
            w.Write(CurrentVisionRadius);
            w.Write(EventVisionRadius);
            w.Write(OutgoingDamagePct);
            w.Write(MoveSpeedPct);
        }

        internal override void Read(BinaryReader r)
        {
            bool active = r.ReadBoolean();
            bool lockedOn = r.ReadBoolean();
            float elapsed = r.ReadSingle();
            float startVis = r.ReadSingle();
            float decay = r.ReadSingle();
            float minVis = r.ReadSingle();
            float curVis = r.ReadSingle();
            float eventVis = r.ReadSingle();
            float dmgPct = r.ReadSingle();
            float msPct = r.ReadSingle();

            if (!float.IsFinite(elapsed) || elapsed < 0f || elapsed > 3600f
                || !float.IsFinite(startVis) || startVis < 50f || startVis > 10000f
                || !float.IsFinite(decay) || decay < 0f || decay > 5000f
                || !float.IsFinite(minVis) || minVis < 0f || minVis > startVis
                || !float.IsFinite(curVis) || curVis < 0f || curVis > startVis + 1f
                || !float.IsFinite(eventVis) || eventVis < -2f || eventVis > 10000f
                || !float.IsFinite(dmgPct) || dmgPct < 0f || dmgPct > 500f
                || !float.IsFinite(msPct) || msPct < 0f || msPct > 500f)
            {
                throw new InvalidDataException("Bad TohnoMysticEyesModifier.");
            }

            Active = active;
            LockedOn = lockedOn;
            Elapsed = elapsed;
            StartVisionRadius = startVis;
            VisionDecayPerSecond = decay;
            MinVisionRadius = minVis;
            CurrentVisionRadius = curVis;
            EventVisionRadius = eventVis;
            OutgoingDamagePct = dmgPct;
            MoveSpeedPct = msPct;
        }
    }
}
