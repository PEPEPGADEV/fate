using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum HighnoonStage : byte { None, Channeling, Firing }

    public struct HighnoonMark
    {
        public int UnitId;
        public byte Count;
        public bool InCone;
    }

    /// <summary>
    /// Billy R — Highnoon (LVL 2, Magical + 15% Pure split under D): 2 s narrowing cone channel (150° → 30°,
    /// 2000 u vision cone) marking visible enemies every 0.1 s. Own order after 0.3 s grace releases volley
    /// early, locking targets currently inside the cone at release; stun/silence/death cancels with no shots.
    /// Volley scales 1× → 3× damage left-to-right.
    /// </summary>
    public sealed class BillyR : Ability
    {
        public const string Name = "billy_highnoon";
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.WindBlade;
        public const int CueChannelStart = 1;
        public const int CueChannelCancel = 2;
        public const int CueFireStart = 3;
        public const int CueShot = 4;
        public const int CueShotD = 5;

        public static short EncodeCue(int kind, int targetId = -1) =>
            (short)((kind << 10) | (targetId >= 0 ? (targetId & 0x3FF) : 0x3FF));

        public static void DecodeCue(int secondaryId, out int kind, out int targetId)
        {
            kind = (secondaryId >> 10) & 0x1F;
            int raw = secondaryId & 0x3FF;
            targetId = raw == 0x3FF ? -1 : raw;
        }

        public int CombatLevel { get; set; } = 2;
        public float ChannelDuration { get; set; } = 2f;
        public float CancelGrace { get; set; } = 0.3f;
        public float Radius { get; set; } = 2000f;
        public float MaxRange { get; set; } = 3000f;
        public float StartAngle { get; set; } = 150f;
        public float EndAngle { get; set; } = 30f;
        public float MarkInterval { get; set; } = 0.1f;
        public float FireDelay { get; set; } = 0.25f;
        public float ShotInterval { get; set; } = 0.03f;
        public float FireAnimTime { get; set; } = 0.55f;
        public float AgiMult { get; set; } = 2.40f;
        public float MaxDamageMult { get; set; } = 3f;
        public float DSlowPct { get; set; } = 30f;
        public float DSlowDuration { get; set; } = 3f;
        public float DPurePct { get; set; } = 15f;

        public HighnoonStage Stage { get; private set; }
        public float StageElapsed { get; private set; }
        public Vector2 AimDir { get; private set; } = Vector2.UnitX;
        public float MarkAccum { get; private set; }
        public int NextShotIndex { get; private set; }
        public float NextShotTime { get; private set; }

        readonly List<HighnoonMark> marks = new List<HighnoonMark>(8);
        public IReadOnlyList<HighnoonMark> Marks => marks;

        public float MaxMarks => MarkInterval > 1e-4f ? MathF.Max(1f, MathF.Round(ChannelDuration / MarkInterval)) : 20f;
        public float ChannelFraction => Stage == HighnoonStage.Channeling && ChannelDuration > 1e-4f
            ? Math.Clamp(StageElapsed / ChannelDuration, 0f, 1f) : 0f;
        public float CurrentConeAngle => StartAngle + (EndAngle - StartAngle) * ChannelFraction;

        /// <summary>
        /// Flat-tipped triangle matching both the rendered standoff cone and Dota's billy_highnoon:InCone:
        /// 0 <= forward <= Radius and |side| <= forward * tan(angle / 2) + targetRadius.
        /// </summary>
        public bool IsInCone(Vector2 origin, Vector2 targetPos, float targetRadius, float angleDeg)
        {
            var to = targetPos - origin;
            float forward = Vector2.Dot(to, AimDir);
            if (forward < 0f || forward > Radius) return false;
            float halfRad = Math.Clamp(angleDeg, 2f, 170f) * 0.5f * (MathF.PI / 180f);
            float side = MathF.Abs(to.X * AimDir.Y - to.Y * AimDir.X);
            return side <= forward * MathF.Tan(halfRad) + targetRadius;
        }

        public bool IsInCurrentCone(Unit caster, Unit target) =>
            caster != null && target != null && Stage == HighnoonStage.Channeling
            && IsInCone(caster.Position, target.Position, target.HullRadius, CurrentConeAngle)
            && Vector2.DistanceSquared(caster.Position, target.Position) <= MaxRange * MaxRange;

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public float EffectiveAgiMult(Unit caster) =>
            AgiMult + (BillyTalents.HasDeadeye(caster) ? BillyTalents.DeadeyeRAgiMultBonus : 0f);
        public float EffectiveDPurePct(Unit caster) =>
            DPurePct + (BillyTalents.HasDeadeye(caster) ? BillyTalents.DeadeyeRPurePctBonus : 0f);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => Radius;
        public override float ConeAngleHintFor(Unit caster) => StartAngle;
        public override bool AimOnHudClick => true;

        internal override bool BlocksActions(Unit caster) => Stage != HighnoonStage.None;
        internal override bool IgnoresStunDuringCast(Unit caster) => BillyTalents.HasQuickdraw(caster);
        internal override bool IgnoresStunDuringActive(Unit caster) => Stage != HighnoonStage.None && BillyTalents.HasQuickdraw(caster);

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Stage == HighnoonStage.Channeling && ChannelDuration > 1e-4f)
            {
                remainingSeconds = Math.Max(0f, ChannelDuration - StageElapsed);
                return Math.Clamp(remainingSeconds / ChannelDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        public override bool HasTargetMark(Unit owner, int targetId, out float remainingSeconds)
        {
            if (Stage != HighnoonStage.None)
            {
                int start = Stage == HighnoonStage.Firing ? Math.Max(0, NextShotIndex) : 0;
                for (int i = start; i < marks.Count; i++)
                {
                    if (marks[i].UnitId != targetId) continue;
                    if (Stage == HighnoonStage.Channeling && !marks[i].InCone) continue;
                    remainingSeconds = Stage == HighnoonStage.Channeling
                        ? Math.Max(0f, ChannelDuration - StageElapsed)
                        : Math.Max(0f, NextShotTime + (i - start) * ShotInterval - StageElapsed);
                    return true;
                }
            }
            remainingSeconds = 0f;
            return false;
        }

        public static BillyR FromData() => new BillyR
        {
            CombatLevel = (int)Kv1.Float(HeroData.Ability(Name), "CombatLevel", 2f),
            CastTime = HeroData.Value(Name, "custom_cast_time"),
            Cooldown = HeroData.Value(Name, "custom_cooldown"),
            ChannelDuration = HeroData.Value(Name, "channel_duration"),
            CancelGrace = HeroData.Value(Name, "cancel_grace"),
            Radius = HeroData.Value(Name, "radius"),
            MaxRange = HeroData.Value(Name, "max_range"),
            StartAngle = HeroData.Value(Name, "start_angle"),
            EndAngle = HeroData.Value(Name, "end_angle"),
            MarkInterval = HeroData.Value(Name, "mark_interval"),
            FireDelay = HeroData.Value(Name, "fire_delay"),
            ShotInterval = HeroData.Value(Name, "shot_interval"),
            FireAnimTime = HeroData.Value(Name, "fire_anim_time"),
            AgiMult = HeroData.Value(Name, "agi_mult"),
            MaxDamageMult = HeroData.Value(Name, "max_damage_mult"),
            DSlowPct = HeroData.Value(Name, "d_slow_pct"),
            DSlowDuration = HeroData.Value(Name, "d_slow_duration"),
            DPurePct = HeroData.Value(Name, "d_pure_pct"),
        };

        public static BillyR Of(Unit unit)
        {
            if (unit == null) return null;
            var list = unit.Abilities;
            if (unit.Loadout == Loadouts.Billy)
                return list.Count > 5 ? list[5] as BillyR : null;
            for (int i = 0; i < list.Count; i++)
                if (list[i] is BillyR r) return r;
            return null;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            AimDir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, AimDir, instant: true);
            caster.MoveTarget = null;
            Stage = HighnoonStage.Channeling;
            StageElapsed = 0f;
            MarkAccum = 0f;
            NextShotIndex = 0;
            NextShotTime = 0f;
            marks.Clear();
            SampleMarks(sim, caster);

            int abIdx = caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abIdx, position: caster.Position,
                secondaryId: EncodeCue(CueChannelStart));
        }

        internal override bool TryModifyVision(Unit owner, float baseRadius, out VisionProfile profile)
        {
            if (owner == null || !owner.IsAlive || Stage != HighnoonStage.Channeling || baseRadius <= 0f)
            {
                profile = default;
                return false;
            }
            float cosHalf = MathF.Cos(CurrentConeAngle * 0.5f * (MathF.PI / 180f));
            profile = VisionProfile.Directional(baseRadius, Math.Max(baseRadius, Radius), AimDir, cosHalf, cosHalf, unobstructed: true, hideEnemyCone: true);
            return true;
        }

        internal override bool OnOwnerOrder(Simulation sim, Unit caster, Order order)
        {
            if (Stage != HighnoonStage.Channeling) return false;
            if (StageElapsed < CancelGrace || caster.IsStunned) return true;
            BeginFiring(sim, caster, fullChannel: false);
            return true;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (Stage == HighnoonStage.None) return;
            if (!caster.IsAlive || Simulation.IsEffectivelyStunned(caster) || (Stage == HighnoonStage.Channeling && caster.IsSilenced))
            {
                Cancel(sim, caster, emitCancel: true);
                return;
            }

            StageElapsed += dt;
            if (Stage == HighnoonStage.Channeling)
            {
                Simulation.Face(caster, AimDir, instant: true);
                MarkAccum += dt;
                float interval = Math.Max(0.02f, MarkInterval);
                while (MarkAccum >= interval - 1e-4f)
                {
                    MarkAccum = MathF.Max(0f, MarkAccum - interval);
                    SampleMarks(sim, caster);
                }
                RefreshMarksInCone(sim, caster);
                if (StageElapsed >= ChannelDuration - 1e-4f)
                    BeginFiring(sim, caster, fullChannel: true);
                return;
            }

            if (Stage == HighnoonStage.Firing)
            {
                while (NextShotIndex < marks.Count && StageElapsed >= NextShotTime - 1e-4f)
                {
                    FireShot(sim, caster, marks[NextShotIndex]);
                    NextShotIndex++;
                    NextShotTime += ShotInterval;
                }
                float totalTime = Math.Max(FireAnimTime, FireDelay + Math.Max(0, marks.Count - 1) * ShotInterval + 0.1f);
                caster.LockRemaining = Math.Max(0f, totalTime - StageElapsed);
                if (NextShotIndex >= marks.Count && StageElapsed >= totalTime - 1e-4f)
                {
                    Stage = HighnoonStage.None;
                    StageElapsed = 0f;
                    caster.LockRemaining = 0f;
                    marks.Clear();
                }
            }
        }

        void SampleMarks(Simulation sim, Unit caster)
        {
            float angle = CurrentConeAngle;
            float maxRangeSq = MaxRange * MaxRange;
            byte cap = (byte)Math.Clamp((int)MathF.Ceiling(MaxMarks) + 2, 1, 250);

            bool IsTargetInCone(Unit unit)
            {
                if (unit == null || !unit.IsAlive)
                    return false;
                var s = sim.SeenPosition(caster, unit);
                if (Vector2.DistanceSquared(caster.Position, s) > maxRangeSq
                    || !IsInCone(caster.Position, s, Simulation.HullRadius, angle))
                    return false;
                return sim.CanHitEnemy(caster, unit, isDirect: true) && sim.IsVisibleTo(unit, caster);
            }

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!IsTargetInCone(u)) continue;
                var partner = sim.GetSharedHealthPartner(u);
                // If both a hero and its shared-health companion are inside the cone, track a single mark on the hero.
                if (u.SharesOwnerHealth && partner != null && IsTargetInCone(partner)) continue;

                int partnerId = partner?.Id ?? -1;
                int existingIdx = -1;
                for (int m = 0; m < marks.Count; m++)
                    if (marks[m].UnitId == u.Id || (partnerId >= 0 && marks[m].UnitId == partnerId)) { existingIdx = m; break; }
                if (existingIdx >= 0)
                {
                    var mk = marks[existingIdx];
                    mk.UnitId = u.Id;
                    if (mk.Count < cap) mk.Count++;
                    mk.InCone = true;
                    marks[existingIdx] = mk;
                }
                else
                {
                    marks.Add(new HighnoonMark { UnitId = u.Id, Count = 1, InCone = true });
                }
            }
        }

        void RefreshMarksInCone(Simulation sim, Unit caster)
        {
            float angle = CurrentConeAngle;
            float maxRangeSq = MaxRange * MaxRange;
            for (int i = 0; i < marks.Count; i++)
            {
                var mk = marks[i];
                var u = sim.GetUnit(mk.UnitId);
                bool inCone = false;
                if (u != null && u.IsAlive)
                {
                    var seen = sim.SeenPosition(caster, u);
                    if (Vector2.DistanceSquared(caster.Position, seen) <= maxRangeSq
                        && IsInCone(caster.Position, seen, Simulation.HullRadius, angle))
                        inCone = sim.CanHitEnemy(caster, u, isDirect: true) && sim.IsVisibleTo(u, caster);
                }
                mk.InCone = inCone;
                marks[i] = mk;
            }
        }

        void BeginFiring(Simulation sim, Unit caster, bool fullChannel)
        {
            if (fullChannel)
            {
                float interval = Math.Max(0.02f, MarkInterval);
                if (MarkAccum >= interval * 0.5f)
                {
                    MarkAccum = 0f;
                    SampleMarks(sim, caster);
                }
            }

            // Lock targets strictly inside the current cone at the exact moment of release.
            // Once locked, the volley fires at them left-to-right even if they step out during FireDelay (up to MaxRange).
            float releaseAngle = CurrentConeAngle;
            float maxRangeSq = MaxRange * MaxRange;
            for (int i = marks.Count - 1; i >= 0; i--)
            {
                var u = sim.GetUnit(marks[i].UnitId);
                if (u == null || !u.IsAlive)
                {
                    marks.RemoveAt(i);
                    continue;
                }
                var seen = sim.SeenPosition(caster, u);
                if (Vector2.DistanceSquared(caster.Position, seen) > maxRangeSq
                    || !IsInCone(caster.Position, seen, Simulation.HullRadius, releaseAngle)
                    || !sim.CanHitEnemy(caster, u, isDirect: true)
                    || !sim.IsVisibleTo(u, caster))
                {
                    marks.RemoveAt(i);
                    continue;
                }
                var mk = marks[i];
                mk.InCone = true;
                marks[i] = mk;
            }

            // Also lock visible enemies that stepped into the cone between the last MarkInterval tick and release.
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!u.IsAlive) continue;
                var seen = sim.SeenPosition(caster, u);
                if (Vector2.DistanceSquared(caster.Position, seen) > maxRangeSq
                    || !IsInCone(caster.Position, seen, Simulation.HullRadius, releaseAngle))
                    continue;
                if (!sim.CanHitEnemy(caster, u, isDirect: true) || !sim.IsVisibleTo(u, caster)) continue;
                int partnerId = sim.GetSharedHealthPartner(u)?.Id ?? -1;
                bool exists = false;
                for (int m = 0; m < marks.Count; m++)
                    if (marks[m].UnitId == u.Id || (partnerId >= 0 && marks[m].UnitId == partnerId)) { exists = true; break; }
                if (!exists)
                    marks.Add(new HighnoonMark { UnitId = u.Id, Count = 1, InCone = true });
            }

            if (marks.Count == 0)
            {
                Cancel(sim, caster, emitCancel: true);
                return;
            }

            var left = new Vector2(-AimDir.Y, AimDir.X);
            var origin = caster.Position;
            for (int i = 1; i < marks.Count; i++)
            {
                var key = marks[i];
                var uKey = sim.GetUnit(key.UnitId);
                float keyScore = uKey != null ? Vector2.Dot(uKey.Position - origin, left) : 0f;
                int j = i - 1;
                while (j >= 0)
                {
                    var uj = sim.GetUnit(marks[j].UnitId);
                    float jScore = uj != null ? Vector2.Dot(uj.Position - origin, left) : 0f;
                    if (keyScore.CompareTo(jScore) <= 0) break;
                    marks[j + 1] = marks[j];
                    j--;
                }
                marks[j + 1] = key;
            }

            Stage = HighnoonStage.Firing;
            StageElapsed = 0f;
            NextShotIndex = 0;
            NextShotTime = FireDelay;
            float totalTime = Math.Max(FireAnimTime, FireDelay + Math.Max(0, marks.Count - 1) * ShotInterval + 0.1f);
            caster.LockRemaining = totalTime;

            int abIdx = caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abIdx, position: caster.Position,
                secondaryId: EncodeCue(CueFireStart));
        }

        void FireShot(Simulation sim, Unit caster, HighnoonMark mark)
        {
            var target = sim.GetUnit(mark.UnitId);
            if (target == null || !sim.CanHitEnemy(caster, target, isDirect: true)
                || Vector2.DistanceSquared(caster.Position, target.Position) > MaxRange * MaxRange)
                return;

            var dir = Simulation.SafeDirection(caster.Position, target.Position, AimDir, out _);
            Simulation.Face(caster, dir, instant: true);

            float chargeFrac = Math.Clamp((mark.Count - 1f) / Math.Max(1f, MaxMarks - 1f), 0f, 1f);
            float mult = 1f + (MaxDamageMult - 1f) * chargeFrac;
            float raw = caster.Agility * EffectiveAgiMult(caster) * mult;

            bool dUsed = BillyD.Of(caster)?.TrySpend(sim, caster, 1, requireArmed: true) ?? false;
            int abIdx = caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abIdx, position: target.Position,
                secondaryId: EncodeCue(dUsed ? CueShotD : CueShot, target.Id));

            float pureFrac = dUsed ? Math.Clamp(EffectiveDPurePct(caster) / 100f, 0f, 1f) : 0f;
            float est = sim.EstimateHitDamage(caster, target, raw * (1f - pureFrac), magical: true)
                + (pureFrac > 0f ? sim.EstimateHitDamage(caster, target, raw * pureFrac, magical: false) : 0f);
            var def = sim.ResolveDefense(target, EffectiveCombatLevel(caster), dir, caster.Position,
                canParry: false, out _, isProjectile: true, blockedDamage: est, attackerAbility: this, attacker: caster,
                isUnitTargeted: true);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                return;

            if (pureFrac > 0f)
            {
                float mr = target.MagicResistance;
                float effective = raw * (1f - pureFrac) * (1f - mr) + raw * pureFrac;
                float dealt = sim.ApplyDamage(caster, target, effective, preResistanceAmount: raw, isDirect: true);
                if (sim.WasHitCountered(caster, target, dealt)) return;
                if (target.IsAlive)
                {
                    var slow = sim.ApplyModifier<BillyHighnoonSlowModifier>(target, caster, DSlowDuration);
                    if (slow != null)
                    {
                        slow.SlowPercent = DSlowPct;
                        slow.TotalDuration = DSlowDuration;
                    }
                }
            }
            else
            {
                sim.ApplyMagicalDamage(caster, target, raw, isDirect: true);
            }
        }

        void Cancel(Simulation sim, Unit caster, bool emitCancel)
        {
            if (Stage == HighnoonStage.None) return;
            Stage = HighnoonStage.None;
            StageElapsed = 0f;
            MarkAccum = 0f;
            NextShotIndex = 0;
            NextShotTime = 0f;
            caster.LockRemaining = 0f;
            marks.Clear();
            if (emitCancel)
            {
                int abIdx = caster.abilities.IndexOf(this);
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abIdx, position: caster.Position,
                    secondaryId: EncodeCue(CueChannelCancel));
            }
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (BillyTalents.HasQuickdraw(caster) && !Simulation.HasUndispellableStun(caster))
                return;
            Cancel(sim, caster, emitCancel: true);
        }
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => Cancel(sim, caster, emitCancel: false);
        internal override void CancelActive(Simulation sim, Unit caster) => Cancel(sim, caster, emitCancel: false);

        internal override bool HasSnapshotState =>
            Stage != HighnoonStage.None || StageElapsed != 0f || MarkAccum != 0f
            || NextShotIndex != 0 || NextShotTime != 0f || marks.Count > 0;

        internal override void ResetSnapshotState()
        {
            Stage = HighnoonStage.None;
            StageElapsed = MarkAccum = NextShotTime = 0f;
            NextShotIndex = 0;
            AimDir = Vector2.UnitX;
            marks.Clear();
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(StageElapsed);
            w.Write(AimDir.X);
            w.Write(AimDir.Y);
            w.Write(MarkAccum);
            w.Write((byte)Math.Clamp(NextShotIndex, 0, 255));
            w.Write(NextShotTime);
            w.Write((byte)marks.Count);
            for (int i = 0; i < marks.Count; i++)
            {
                w.Write(marks[i].UnitId);
                w.Write(marks[i].Count);
                w.Write((byte)(marks[i].InCone ? 1 : 0));
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte st = r.ReadByte();
            float elapsed = r.ReadSingle();
            var dir = new Vector2(r.ReadSingle(), r.ReadSingle());
            float accum = r.ReadSingle();
            int nextIdx = r.ReadByte();
            float nextTime = r.ReadSingle();
            int count = r.ReadByte();
            if (st > (byte)HighnoonStage.Firing || !(elapsed >= 0f && elapsed <= 30f)
                || !Simulation.IsFinite(dir) || dir.LengthSquared() < 1e-6f
                || !(accum >= 0f && accum <= 10f) || !(nextTime >= 0f && nextTime <= 30f) || count > 32)
                throw new InvalidDataException("Bad BillyR state.");
            Stage = (HighnoonStage)st;
            StageElapsed = elapsed;
            AimDir = Vector2.Normalize(dir);
            MarkAccum = accum;
            NextShotIndex = nextIdx;
            NextShotTime = nextTime;
            marks.Clear();
            for (int i = 0; i < count; i++)
            {
                int uid = r.ReadInt32();
                byte cnt = r.ReadByte();
                byte inCone = r.ReadByte();
                if (sim.GetUnit(uid) == null || cnt < 1 || inCone > 1)
                    throw new InvalidDataException("Bad BillyR mark.");
                marks.Add(new HighnoonMark { UnitId = uid, Count = cnt, InCone = inCone != 0 });
            }
        }
    }
}
