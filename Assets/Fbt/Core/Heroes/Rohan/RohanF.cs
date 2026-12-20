using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Kishibe Rohan F («Inspiration», rohan_f): ally/self unit-targeted basic debuff dispel + 12 s
    /// movement speed (+50) and all-stats (+20) buff.
    /// With Yellow talent «Zeal» (<see cref="RohanTalents.Zeal"/>): also heals for 6× INT and, when cast on
    /// an allied hero, unlocks a one-time LVL 2 defensive Stand carry dash (<see cref="RohanFZealDash"/>,
    /// range 1500) while Inspiration remains active on that ally.
    /// </summary>
    public sealed class RohanF : Ability
    {
        public const string Name = "rohan_f";

        public const int CueInspiration = 0;
        public const int CueZealHeal = 1;
        public const int CueZealDashStart = 2;
        public const int CueZealDashArrive = 3;

        public static int EncodeCue(int targetUnitId, int cueKind) => (targetUnitId << 4) | (cueKind & 0xF);

        public static void DecodeCue(int secondaryId, out int targetUnitId, out int cueKind)
        {
            targetUnitId = secondaryId >> 4;
            cueKind = secondaryId & 0xF;
        }

        public RohanFZealDash ZealDash { get; private set; }
        public float CastRange { get; private set; } = 600f;
        public float LeashRange { get; private set; } = 800f;
        public float Duration { get; private set; } = 12.0f;
        public float MoveSpeedBonus { get; private set; } = 50f;
        public float AllStatsBonus { get; private set; } = 15f;

        public int ZealTargetId { get; private set; } = -1;
        public bool ZealRecastReady { get; private set; }

        public static RohanF Of(Unit u) => u?.FindAbility<RohanF>();

        public static RohanF FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new RohanF
            {
                ZealDash = new RohanFZealDash(),
                CastTime = Kv1.Float(values, "custom_cast_time", 0.22f),
                Cooldown = Kv1.Float(values, "custom_cooldown", 20.0f),
                CastRange = Kv1.Float(values, "cast_range", 600f),
                LeashRange = Kv1.Float(values, "leash_range", 800f),
                Duration = Kv1.Float(values, "duration", 12.0f),
                MoveSpeedBonus = Kv1.Float(values, "move_speed_bonus", 50f),
                AllStatsBonus = Kv1.Float(values, "all_stats_bonus", 15f),
            };
        }

        public bool IsAreaInspiration(Unit caster) => RohanCombo.IsBeneficialAwakened(caster);

        public override bool RequiresUnitTarget => true;
        public override bool RequiresUnitTargetFor(Unit caster) => !IsAreaInspiration(caster);
        public override bool PrefersAllyTarget(Unit caster) => true;
        public override bool AllowsSelfTarget(Unit caster) => true;
        public override float UnitCastRange => CastRange;
        public override float UnitCastRangeFor(Unit caster) => IsAreaInspiration(caster) ? 0f : CastRange;
        public override float RangeHint => CastRange;
        public override float RangeHintFor(Unit caster) =>
            IsAreaInspiration(caster) ? RohanCombo.BeneficialInspirationRadius : CastRange;
        public override float AreaHintFor(Unit caster) =>
            IsAreaInspiration(caster) ? RohanCombo.BeneficialInspirationRadius : 0f;
        public override Vector2 ClampAreaCenter(Simulation sim, Unit caster, Vector2 point) =>
            IsAreaInspiration(caster) && caster != null ? caster.Position : point;
        public override bool AimOnHudClick => true;
        public override DamageKind DamageKind => DamageKind.None;

        public Unit ResolveZealTarget(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null || !ZealRecastReady || ZealTargetId < 0 || !RohanTalents.HasZeal(caster))
                return null;
            var ally = sim.GetUnit(ZealTargetId);
            if (ally == null || ally == caster || !ally.IsAlive || ally.Team != caster.Team || ally.Kind != UnitKind.Hero || ally.IsHiddenFromMap
                || !LenSnowstorm.AreInSameArena(sim, caster, ally))
                return null;
            if (sim.IsAuthority && RohanInspirationModifier.Of(ally, caster) == null)
                return null;
            return ally;
        }

        public bool IsZealRecastAvailable(Simulation sim, Unit caster) =>
            ZealDash != null && ResolveZealTarget(sim, caster) != null;

        public bool IsZealTargetInRange(Simulation sim, Unit caster)
        {
            var ally = ResolveZealTarget(sim, caster);
            if (ally == null) return false;
            float r = RohanTalents.ZealDashRange;
            return Vector2.DistanceSquared(caster.Position, ally.Position) <= r * r;
        }

        internal void ClearZealRecast()
        {
            ZealTargetId = -1;
            ZealRecastReady = false;
        }

        protected internal override Ability ActiveForm(Simulation sim, Unit caster) =>
            IsZealRecastAvailable(sim, caster) ? ZealDash : this;

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target)
        {
            if (IsAreaInspiration(caster))
                return caster != null && caster.IsAlive;
            return target.Unit != null
                && target.Unit.IsAlive
                && !target.Unit.IsHiddenFromMap
                && target.Unit.Team == caster.Team
                && target.Unit.Kind == UnitKind.Hero
                && LenSnowstorm.AreInSameArena(sim, caster, target.Unit);
        }

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target)
        {
            if (IsAreaInspiration(caster))
                return caster != null && caster.IsAlive;
            return target.Unit != null
                && target.Unit.IsAlive
                && !target.Unit.IsHiddenFromMap
                && target.Unit.Team == caster.Team
                && target.Unit.Kind == UnitKind.Hero
                && LenSnowstorm.AreInSameArena(sim, caster, target.Unit)
                && Vector2.DistanceSquared(caster.Position, target.Unit.Position) <= LeashRange * LeashRange;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var target = caster.CastTarget.Unit;
            if (target != null && target != caster)
            {
                var dir = Simulation.SafeDirection(caster.Position, target.Position, caster.Facing, out _);
                Simulation.Face(caster, dir, instant: true);
            }
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (IsAreaInspiration(caster))
            {
                ExecuteAreaInspiration(sim, caster, target);
                return;
            }

            var ally = target.Unit;
            if (ally == null || !ally.IsAlive || ally.IsHiddenFromMap || ally.Team != caster.Team || ally.Kind != UnitKind.Hero
                || !LenSnowstorm.AreInSameArena(sim, caster, ally)) return;
            if (Vector2.DistanceSquared(caster.Position, ally.Position) > LeashRange * LeashRange) return;

            if (ally != caster)
            {
                var dir = Simulation.SafeDirection(caster.Position, ally.Position, caster.Facing, out _);
                Simulation.Face(caster, dir, instant: true);
            }

            KeepStandReady(sim, caster);

            bool hasZeal = RohanTalents.HasZeal(caster);
            ApplyInspirationToUnit(sim, caster, ally, hasZeal);

            if (hasZeal && ally != caster)
            {
                ZealTargetId = ally.Id;
                ZealRecastReady = true;
            }
            else
            {
                ClearZealRecast();
            }

            int idx = caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: ally.Position,
                secondaryId: EncodeCue(ally.Id, hasZeal ? CueZealHeal : CueInspiration));
        }

        void ExecuteAreaInspiration(Simulation sim, Unit caster, CastTarget target)
        {
            if (sim == null || caster == null || !caster.IsAlive) return;
            KeepStandReady(sim, caster);

            bool hasZeal = RohanTalents.HasZeal(caster);
            int idx = caster.abilities.IndexOf(this);
            float rSq = RohanCombo.BeneficialInspirationRadius * RohanCombo.BeneficialInspirationRadius;
            int cueKind = hasZeal ? CueZealHeal : CueInspiration;

            Unit bestZealAlly = null;
            float bestZealDistSq = float.MaxValue;
            var preferred = target.Unit;

            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || !u.IsAlive || u.IsHiddenFromMap || u.Team != caster.Team || u.Kind != UnitKind.Hero
                    || !LenSnowstorm.AreInSameArena(sim, caster, u))
                    continue;
                float dSq = u == caster ? 0f : Vector2.DistanceSquared(caster.Position, u.Position);
                if (u != caster && dSq > rSq)
                    continue;

                ApplyInspirationToUnit(sim, caster, u, hasZeal);
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: u.Position,
                    secondaryId: EncodeCue(u.Id, cueKind));

                if (hasZeal && u != caster)
                {
                    if (u == preferred)
                    {
                        bestZealAlly = u;
                        bestZealDistSq = -1f;
                    }
                    else if (bestZealDistSq >= 0f && dSq < bestZealDistSq)
                    {
                        bestZealAlly = u;
                        bestZealDistSq = dSq;
                    }
                }
            }

            if (hasZeal && bestZealAlly != null)
            {
                ZealTargetId = bestZealAlly.Id;
                ZealRecastReady = true;
            }
            else
            {
                ClearZealRecast();
            }
        }

        void KeepStandReady(Simulation sim, Unit caster)
        {
            var standCtrl = RohanStandController.Of(caster);
            if (standCtrl == null || standCtrl.IsStandStunned(sim)) return;
            if (standCtrl.GetActiveStand(sim) == null)
            {
                var frontPos = RohanStandController.FrontPositionOf(sim, caster);
                standCtrl.SummonOrCommandStand(
                    sim, caster, frontPos, Simulation.SafeForward(caster),
                    RohanStandAction.Summon, actionDuration: 0.45f, holdDuration: 0f, respectLeash: true);
            }
            else
            {
                standCtrl.ActiveRemaining = Math.Max(standCtrl.ActiveRemaining, standCtrl.LingerDuration);
            }
        }

        void ApplyInspirationToUnit(Simulation sim, Unit caster, Unit ally, bool hasZeal)
        {
            if (!sim.IsAuthority) return;
            float heal = hasZeal ? caster.Intelligence * RohanTalents.ZealHealIntMultiplier : 0f;
            sim.Dispel(ally, strong: false, buffs: false, debuffs: true);
            var buff = sim.ApplyModifier<RohanInspirationModifier>(
                ally, caster, Duration, isDirect: true, bypassInvulnerability: true);
            if (buff != null)
            {
                buff.MoveSpeedBonusValue = MoveSpeedBonus;
                buff.AllStatsBonusValue = AllStatsBonus;
                buff.TotalDuration = Duration;
            }
            if (heal > 0f) sim.Heal(ally, heal);
        }

        internal override void StepAlways(Simulation sim, Unit owner)
        {
            if (!ZealRecastReady) return;
            if (owner == null || !owner.IsAlive || !RohanTalents.HasZeal(owner))
            {
                ClearZealRecast();
                return;
            }
            var ally = sim?.GetUnit(ZealTargetId);
            if (ally == null || ally == owner || !ally.IsAlive || ally.Team != owner.Team)
            {
                ClearZealRecast();
                return;
            }
            if (sim.IsAuthority && RohanInspirationModifier.Of(ally, owner) == null)
                ClearZealRecast();
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ClearZealRecast();

        internal override bool HasSnapshotState => ZealRecastReady || ZealTargetId >= 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(ZealTargetId);
            w.Write(ZealRecastReady);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            int targetId = r.ReadInt32();
            bool ready = r.ReadBoolean();
            if (targetId < -1 || targetId >= sim.Units.Count || (ready && targetId < 0))
                throw new InvalidDataException("Bad RohanF state.");
            ZealTargetId = targetId;
            ZealRecastReady = ready;
        }

        internal override void ResetSnapshotState() => ClearZealRecast();
    }

    /// <summary>
    /// One-time Zeal recast unlocked on F while Inspiration is active on an allied hero:
    /// Heaven's Door rapidly carries Rohan to that ally (range 1500) as a LVL 2 defensive dash.
    /// </summary>
    public sealed class RohanFZealDash : Ability, ISlotHighlightAbility
    {
        public const string Name = "rohan_f_zeal";

        public RohanFZealDash()
        {
            CastTime = 0.06f;
            Cooldown = 0f;
        }

        public override DamageKind DamageKind => DamageKind.None;
        public override bool IsDefensiveAbility(Unit caster) => true;
        public override int BaseCombatLevel => RohanTalents.ZealDashDefenseLevel;
        public override int EffectiveCombatLevel(Unit caster) => EffectiveDefenseLevel(caster);
        public int EffectiveDefenseLevel(Unit caster) =>
            Simulation.BoostDefenseLevel(caster, RohanTalents.ZealDashDefenseLevel);
        public override bool RequiresUnitTarget => false;
        public override bool AimOnHudClick => false;
        public override float RangeHint => RohanTalents.ZealDashRange;
        public override float RangeHintFor(Unit caster) => RohanTalents.ZealDashRange;
        public override float AmbientRangeHintFor(Unit caster) =>
            CastFrom is RohanF f && caster?.ownerSim != null && f.IsZealRecastAvailable(caster.ownerSim, caster)
                ? RohanTalents.ZealDashRange
                : 0f;

        public override Ability AltSlotAbility(Simulation sim, Unit caster) => CastFrom;
        public override bool ShowsDualCooldownSlot(Simulation sim, Unit caster) => CastFrom != null;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            remainingSeconds = 0f;
            if (CastFrom is not RohanF f) return -1f;
            var ally = f.ResolveZealTarget(sim, caster);
            var buff = ally != null ? RohanInspirationModifier.Of(ally, caster) : null;
            if (buff == null || buff.Remaining <= 0f || buff.TotalDuration <= 0f) return -1f;
            remainingSeconds = buff.Remaining;
            return Math.Clamp(buff.Remaining / buff.TotalDuration, 0f, 1f);
        }

        public bool IsSlotHighlighted(Simulation sim, Unit caster) =>
            CastFrom is RohanF f && f.IsZealTargetInRange(sim, caster);

        protected internal override bool CanCast(Simulation sim, Unit caster)
        {
            if (caster == null || !caster.IsAlive || caster.IsRooted) return false;
            if (RohanStandController.Of(caster)?.IsStandStunned(sim) == true) return false;
            return CastFrom is RohanF f && f.IsZealTargetInRange(sim, caster);
        }

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
            CanCast(sim, caster);

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target) =>
            CanCast(sim, caster);

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            if (CastFrom is not RohanF f) return;
            var ally = f.ResolveZealTarget(sim, caster);
            if (ally == null) return;
            var dir = Simulation.SafeDirection(caster.Position, ally.Position, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (CastFrom is not RohanF f) return;
            var ally = f.ResolveZealTarget(sim, caster);
            if (ally == null || caster.IsRooted || RohanStandController.Of(caster)?.IsStandStunned(sim) == true)
                return;

            var dir = Simulation.SafeDirection(caster.Position, ally.Position, caster.Facing, out double dist);
            if (dist > RohanTalents.ZealDashRange + 1e-3f) return;

            f.ClearZealRecast();
            Simulation.Face(caster, dir, instant: true);

            float travelDist = MathF.Max(1f, (float)dist - RohanTalents.ZealDashStopDistance);
            float duration = MathF.Max(RohanTalents.ZealDashMinDuration, travelDist / RohanTalents.ZealDashSpeed);
            Vector2 dest = dist > RohanTalents.ZealDashStopDistance
                ? ally.Position - dir * RohanTalents.ZealDashStopDistance
                : caster.Position;

            int defLevel = EffectiveDefenseLevel(caster);
            float dashMaxDuration = duration + 0.12f;
            sim.ApplyDefense(caster, caster, defLevel, dashMaxDuration + Simulation.TickDt, angle: 360f, ParryKind.None, source: this);

            var dp = new DashParams
            {
                Duration = dashMaxDuration,
                HitRadius = 0f,
                ForwardRadius = -1f,
                CollisionRadius = 0f,
                Level = 0,
                NoUnitHits = true,
                TerrainMode = DashTerrainMode.PassThroughAndSettle,
            };
            caster.Knockback = null;
            sim.StartDash(caster, this, dest, RohanTalents.ZealDashSpeed, dp);
            if (caster.Dash != null)
            {
                caster.Dash.TargetUnitId = ally.Id;
                caster.Dash.TargetStopDistance = RohanTalents.ZealDashStopDistance;
                caster.Dash.MaxTrackDistance = RohanTalents.ZealDashRange + 350f;
            }
            else
            {
                sim.RemoveDefense(caster, this);
                return;
            }

            // Heaven's Door swoops out to carry Rohan through the air.
            var standCtrl = RohanStandController.Of(caster);
            if (standCtrl != null && !standCtrl.IsStandStunned(sim))
            {
                var carryPos = caster.Position + dir * 52f;
                standCtrl.SummonOrCommandStand(
                    sim, caster, carryPos, dir, RohanStandAction.RushToTarget,
                    actionDuration: duration + 0.14f, holdDuration: duration, respectLeash: false, spawnAtOwner: true);
            }

            int fIdx = caster.abilities.IndexOf(f);
            if (fIdx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, fIdx, position: caster.Position,
                    secondaryId: RohanF.EncodeCue(ally.Id, RohanF.CueZealDashStart));
        }

        internal override void FollowAfterDashes(Simulation sim, Unit caster)
        {
            if (caster?.Dash == null || caster.Dash.AbilityIndex != caster.abilities.IndexOf(this)) return;
            var standCtrl = RohanStandController.Of(caster);
            var stand = standCtrl?.GetActiveStand(sim);
            if (stand == null || Simulation.IsEffectivelyStunned(stand)
                || stand.Knockback != null || stand.IsAnchored || RohanThrowCarryModifier.Of(stand) != null) return;
            var fwd = Simulation.SafeForward(caster);
            var right = new Vector2(fwd.Y, -fwd.X);
            stand.Position = caster.Position - fwd * 28f + right * 24f;
            Simulation.Face(stand, fwd, instant: true);
            standCtrl.AnchorPosition = stand.Position;
            standCtrl.AnchorFacing = fwd;
            standCtrl.AnchorOverrideRemaining = Math.Max(standCtrl.AnchorOverrideRemaining, Simulation.TickDt * 2f);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            sim.RemoveDefense(caster, this);
            if (CastFrom is RohanF f)
            {
                int fIdx = caster.abilities.IndexOf(f);
                if (fIdx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, fIdx, position: caster.Position,
                        secondaryId: RohanF.EncodeCue(dash?.TargetUnitId ?? caster.Id, RohanF.CueZealDashArrive));
            }
        }
    }
}
