using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Hei T («Прикосновение Контрактора»): short close-range bare-palm lunge (grounded; chainable right after
    /// Q2/E/F). Grabbing an enemy holds them in electric palm contact
    /// before unleashing a high-voltage execution discharge that shatters all-damage barriers and scales sharply
    /// with the target's missing HP. Against a conductive target afflicted by Q wire (<see cref="HeiWireTetherModifier"/>),
    /// F steel web (<see cref="HeiWebTrapModifier"/>), or dagger network slow (<see cref="HeiDaggerWireSlowModifier"/>),
    /// upgrades from LVL 2 to LVL 3, surges faster with bonus damage, and immediately restores +1 <see cref="HeiW"/>
    /// charge (also granted on lethal execution). Against a target trapped in F's steel web, deals +50% detonation
    /// damage, rips them out of the web, and launches them with heavier knockback.
    /// </summary>
    public sealed class HeiT : Ability
    {
        public const string Name = "hei_t";
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.DelayedCut;

        public const int CueLunge = 1;
        public const int CueGrabStart = 2;
        public const int CueGrabStartConductive = 3;
        public const int CueHoldPulse = 4;
        public const int CueDetonate = 5;
        public const int CueDetonateConductive = 6;
        public const int CueDetonateExecute = 7;
        public const int CueBarrierBreak = 8;
        public const int CueWebRip = 9;

        public const float WebRipDamageMultiplier = 1.25f;
        public const float WebRipKnockbackDistance = 440f;
        public const float WebRipKnockbackDuration = 0.28f;
        public const float WebRipKnockbackHeight = 36f;

        public int CombatLevel { get; set; } = 2;
        public float LungeDistance { get; set; } = 420f;
        public float LungeSpeed { get; set; } = 2200f;
        public float HitRadius { get; set; } = 105f;
        public float ForwardRadius { get; set; } = 85f;
        public float CollisionRadius { get; set; } = 90f;
        public float ContactOffset { get; set; } = 130f;
        public float ContactAgiMult { get; set; } = 0.38f;
        public float HoldDuration { get; set; } = 0.38f;
        public float ConductiveHoldDuration { get; set; } = 0.26f;
        public float BreakRange { get; set; } = 340f;
        public float BaseAgiMult { get; set; } = 2.00f;
        public float MaxExecuteAgiMult { get; set; } = 2.15f;
        public float ExecuteCapMissingHp { get; set; } = 0.75f;
        public float ConductiveBonusAgiMult { get; set; } = 0.55f;
        public float DetonationStun { get; set; } = 0.45f;
        public float KnockbackDistance { get; set; } = 240f;
        public float KnockbackDuration { get; set; } = 0.22f;
        public float FinishLock { get; set; } = 0.10f;

        public HeiTAirDrop AirDrop { get; internal set; }

        public float LaunchHeight { get; private set; }
        public bool CastIsCloseRange { get; private set; }
        public bool DaggerBoosted { get; private set; }
        public bool Holding { get; private set; }
        public int TargetId { get; private set; } = -1;
        public bool Conductive { get; private set; }
        public bool PulseSent { get; private set; }
        public float HoldRemaining { get; private set; }
        public float HoldTotalDuration { get; private set; }

        public float HoldProgress =>
            Holding && HoldTotalDuration > 1e-4f
                ? Math.Clamp(1f - HoldRemaining / HoldTotalDuration, 0f, 1f)
                : 0f;

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => LungeDistance;
        public override bool AimOnHudClick => true;
        public override bool SuppressesDefaultCastClip(Unit caster) => CastIsCloseRange;
        public override bool CanBypassCooldown(Unit caster) =>
            AirDrop != null
            && HeiTalents.HasAirVolley(caster)
            && HeiW.Of(caster) is HeiW w
            && w.CanStartAirTDrop(caster)
            && AirDrop.IsReady;

        protected internal override Ability ActiveForm(Simulation sim, Unit caster) =>
            AirDrop != null
            && HeiTalents.HasAirVolley(caster)
            && HeiW.Of(caster) is HeiW w
            && w.IsAirborne
            && !w.IsGroundPulling
                ? (Ability)AirDrop
                : this;

        public override Ability AltSlotAbility(Simulation sim, Unit caster) =>
            AirDrop != null && HeiTalents.HasAirVolley(caster) ? AirDrop : null;

        internal override bool AffectsUnitHeight => true;
        internal override bool BlocksActions(Unit caster) => Holding;
        internal override bool HasSnapshotState => Holding || LaunchHeight > 0.5f || CastIsCloseRange || DaggerBoosted;

        public static HeiT FromData()
        {
            var data = HeroData.Ability(Name);
            var v = Kv1.Block(data, "AbilityValues");
            return new HeiT
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(data, "CombatLevel", 2f)),
                CastTime = Kv1.Float(v, "custom_cast_time", 0.08f),
                Cooldown = Kv1.Float(v, "custom_cooldown", 30.0f),
                LungeDistance = Math.Max(120f, Kv1.Float(v, "lunge_distance", 420f)),
                LungeSpeed = Math.Max(400f, Kv1.Float(v, "lunge_speed", 2200f)),
                HitRadius = Math.Max(40f, Kv1.Float(v, "hit_radius", 105f)),
                ForwardRadius = Math.Max(30f, Kv1.Float(v, "forward_radius", 85f)),
                CollisionRadius = Math.Max(30f, Kv1.Float(v, "collision_radius", 90f)),
                ContactOffset = Math.Clamp(Kv1.Float(v, "contact_offset", 130f), 80f, 200f),
                ContactAgiMult = Math.Max(0f, Kv1.Float(v, "contact_agi_mult", 0.38f)),
                HoldDuration = Math.Max(0.10f, Kv1.Float(v, "hold_duration", 0.38f)),
                ConductiveHoldDuration = Math.Max(0.08f, Kv1.Float(v, "conductive_hold_duration", 0.26f)),
                BreakRange = Math.Max(160f, Kv1.Float(v, "break_range", 340f)),
                BaseAgiMult = Math.Max(0f, Kv1.Float(v, "base_agi_mult", 2.00f)),
                MaxExecuteAgiMult = Math.Max(0f, Kv1.Float(v, "max_execute_agi_mult", 2.15f)),
                ExecuteCapMissingHp = Math.Clamp(Kv1.Float(v, "execute_cap_missing_hp", 0.75f), 0.10f, 1.0f),
                ConductiveBonusAgiMult = Math.Max(0f, Kv1.Float(v, "conductive_bonus_agi_mult", 0.55f)),
                DetonationStun = Math.Max(0f, Kv1.Float(v, "detonation_stun", 0.45f)),
                KnockbackDistance = Math.Max(0f, Kv1.Float(v, "knockback_distance", 240f)),
                KnockbackDuration = Math.Max(0.05f, Kv1.Float(v, "knockback_duration", 0.22f)),
                FinishLock = Math.Max(0f, Kv1.Float(v, "finish_lock", 0.10f)),
            };
        }

        public static HeiT Of(Unit unit) => unit?.FindAbility<HeiT>();

        public static bool HasWebTrap(Unit target) => HeiWebTrapModifier.Of(target) != null;

        public static bool IsConductiveTarget(Unit target) =>
            target != null && (HeiWireTetherModifier.Of(target) != null
                || HeiWebTrapModifier.Of(target) != null
                || HeiDaggerWireSlowModifier.Of(target) != null);

        public float EffectiveConductiveBonusAgiMult(Unit caster) =>
            ConductiveBonusAgiMult + (HeiTalents.HasConductiveOverload(caster) ? HeiTalents.ConductiveOverloadTBonusAgiMult : 0f);

        public float RawContactDamage(Unit caster) => (caster?.Agility ?? 0f) * ContactAgiMult;
        public float RawBaseDetonationDamage(Unit caster) => (caster?.Agility ?? 0f) * BaseAgiMult;
        public float RawMaxDetonationDamage(Unit caster) => (caster?.Agility ?? 0f) * (BaseAgiMult + MaxExecuteAgiMult);
        public float RawConductiveBonusDamage(Unit caster) => (caster?.Agility ?? 0f) * EffectiveConductiveBonusAgiMult(caster);

        public float MissingHpExecuteRatio(Unit victim)
        {
            if (victim == null || victim.MaxHealth <= 1e-3f) return 0f;
            float missingFrac = Math.Clamp(1f - victim.Health / victim.MaxHealth, 0f, 1f);
            return Math.Clamp(missingFrac / MathF.Max(0.10f, ExecuteCapMissingHp), 0f, 1f);
        }

        public float RawDetonationDamage(Unit caster, Unit victim, bool conductive) =>
            RawDetonationDamage(caster, victim, conductive, webRip: false);

        public float RawDetonationDamage(Unit caster, Unit victim, bool conductive, bool webRip)
        {
            float agi = caster?.Agility ?? 0f;
            float mult = BaseAgiMult
                + MaxExecuteAgiMult * MissingHpExecuteRatio(victim)
                + (conductive ? EffectiveConductiveBonusAgiMult(caster) : 0f);
            float dmg = agi * mult;
            return webRip ? dmg * WebRipDamageMultiplier : dmg;
        }

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Holding && HoldTotalDuration > 1e-4f && HoldRemaining > 0f)
            {
                remainingSeconds = HoldRemaining;
                return Math.Clamp(HoldRemaining / HoldTotalDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        public override bool CanUseInCurrentState(Simulation sim, Unit caster)
        {
            if (HeiW.Of(caster) is HeiW w && w.IsAirborne && !w.IsGroundPulling)
            {
                if (AirDrop != null && HeiTalents.HasAirVolley(caster))
                    return AirDrop.CanUseInCurrentState(sim, caster);
                return false;
            }
            return base.CanUseInCurrentState(sim, caster);
        }

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            if (HeiW.Of(caster) is HeiW w && w.IsAirborne && !w.IsGroundPulling)
            {
                if (AirDrop != null && HeiTalents.HasAirVolley(caster))
                    return AirDrop.TryInterceptCast(sim, caster, target, out handled);
                handled = false;
                return true;
            }
            handled = false;
            return false;
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) => !Holding;

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target)
        {
            bool conductive = IsConductiveTarget(target);
            bool hasWeb = HasWebTrap(target);
            float totalRaw = (RawContactDamage(caster) + RawDetonationDamage(caster, target, conductive, hasWeb))
                * (DaggerBoosted ? HeiTalents.DaggerConsumeDamageMultiplier : 1f);
            return sim.EstimateHitDamage(caster, target, totalRaw, magical: true);
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            LaunchHeight = 0f;
            if (HeiW.Of(caster) is HeiW w && (w.State == HeiGrappleState.Sliding || w.State == HeiGrappleState.GroundSpin))
                w.CancelActive(sim, caster);

            var aimPt = caster.CastTarget.Unit is Unit u && u.IsAlive ? u.Position : caster.CastTarget.Point;
            var dir = Simulation.SafeDirection(caster.Position, aimPt, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            CastIsCloseRange = HasClosePointBlankTarget(sim, caster, caster.CastTarget, dir);
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster) => CastIsCloseRange = false;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            CastIsCloseRange = false;
            LaunchHeight = 0f;
            DaggerBoosted = false;
            if (HeiW.Of(caster) is HeiW w && (w.State == HeiGrappleState.Sliding || w.State == HeiGrappleState.GroundSpin))
                w.CancelActive(sim, caster);

            var aimPt = target.Unit is Unit u && u.IsAlive ? u.Position : target.Point;
            var dir = Simulation.SafeDirection(caster.Position, aimPt, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);

            bool hasConductiveAhead = HasConductiveEnemyInCorridor(sim, caster, dir);
            int level = Simulation.BoostCombatLevel(caster, CombatLevel + (hasConductiveAhead ? 1 : 0), out int clampDelta);

            // When grounded and already at close range to an unobstructed enemy ahead, skip the lunge dash
            // and transition straight into the bare-palm charge & strike phase.
            if (LaunchHeight <= 25f && TryPointBlankContact(sim, caster, target, dir, level, clampDelta, allowWideCone: false))
            {
                LaunchHeight = 0f;
                return;
            }

            var dash = new DashParams
            {
                Duration = LungeSpeed > 1f ? LungeDistance / LungeSpeed + 0.04f : 0.20f,
                HitRadius = HitRadius,
                ForwardRadius = ForwardRadius,
                CollisionRadius = CollisionRadius,
                Level = level,
                LevelClampDelta = (sbyte)clampDelta,
                StopOnHit = true,
                KeepFacing = true,
                TerrainMode = DashTerrainMode.Stop,
            };
            caster.Knockback = null;
            sim.StartDash(caster, this, caster.Position + dir * LungeDistance, LungeSpeed, dash);

            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position, secondaryId: CueLunge);

            if (caster.Dash == null)
            {
                LaunchHeight = 0f;
                TryPointBlankContact(sim, caster, target, dir, level, clampDelta, allowWideCone: true);
            }
        }

        bool HasConductiveEnemyInCorridor(Simulation sim, Unit caster, Vector2 dir)
        {
            float maxAlong = LungeDistance + ForwardRadius + 72f;
            float maxLat = HitRadius + 72f;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || u == caster || u.Kind == UnitKind.Ward || !u.IsAlive || !u.IsTargetable) continue;
                if (!sim.CanHitEnemy(caster, u, isDirect: true)) continue;
                if (!IsConductiveTarget(u)) continue;

                var rel = u.Position - caster.Position;
                float along = Vector2.Dot(rel, dir);
                float hull = u.HullRadius;
                if (along < -hull - 24f || along > maxAlong + hull) continue;
                float lat = MathF.Abs(rel.X * dir.Y - rel.Y * dir.X);
                if (lat <= maxLat + hull)
                    return true;
            }
            return false;
        }

        Unit FindPointBlankCandidate(Simulation sim, Unit caster, CastTarget target, Vector2 dir, bool allowWideCone)
        {
            if (sim == null || caster == null) return null;

            float reach = HitRadius + ForwardRadius + Simulation.HullRadius;
            float reachSq = reach * reach;
            float hugSq = ContactOffset * ContactOffset;
            float maxLat = HitRadius + Simulation.HullRadius;

            bool IsCloseCandidate(Unit u, out float distSq)
            {
                distSq = float.PositiveInfinity;
                if (u == null || u == caster || u.Kind == UnitKind.Ward || !u.IsAlive || !u.IsTargetable) return false;
                if (!sim.CanHitEnemy(caster, u, isDirect: true)) return false;

                var rel = u.Position - caster.Position;
                distSq = rel.LengthSquared();
                if (distSq > reachSq) return false;
                if (distSq > 1e-2f)
                {
                    float invDist = 1f / MathF.Sqrt(distSq);
                    float dot = Vector2.Dot(rel, dir) * invDist;
                    if (allowWideCone || distSq <= hugSq)
                    {
                        if (dot < -0.15f) return false;
                    }
                    else
                    {
                        float lat = MathF.Abs(rel.X * dir.Y - rel.Y * dir.X);
                        if (dot < 0.35f || lat > maxLat) return false;
                    }
                }
                if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceSegment(caster.Position, u.Position, out _))
                    return false;
                return true;
            }

            if (target.Unit != null && IsCloseCandidate(target.Unit, out _))
                return target.Unit;

            Unit best = null;
            float bestDistSq = float.PositiveInfinity;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsCloseCandidate(u, out float d2)) continue;
                if (d2 < bestDistSq)
                {
                    bestDistSq = d2;
                    best = u;
                }
            }
            return best;
        }

        bool HasClosePointBlankTarget(Simulation sim, Unit caster, CastTarget target, Vector2 dir) =>
            FindPointBlankCandidate(sim, caster, target, dir, allowWideCone: false) != null;

        bool TryPointBlankContact(
            Simulation sim,
            Unit caster,
            CastTarget target,
            Vector2 dir,
            int level,
            int clampDelta,
            bool allowWideCone)
        {
            var best = FindPointBlankCandidate(sim, caster, target, dir, allowWideCone);
            if (best == null) return false;

            bool conductive = IsConductiveTarget(best);
            bool hasWeb = HasWebTrap(best);
            int effLevel = conductive
                ? Simulation.BoostCombatLevel(caster, CombatLevel + 1, out clampDelta)
                : level;
            float estDmg = sim.EstimateHitDamage(caster, best, RawContactDamage(caster) + RawDetonationDamage(caster, best, conductive, hasWeb), magical: true);
            var strikeDir = Simulation.SafeDirection(caster.Position, best.Position, dir, out _);
            Simulation.Face(caster, strikeDir, instant: true);
            var def = sim.ResolveDefense(
                best, effLevel, strikeDir, caster.Position,
                canParry: true, out _, isProjectile: false, blockedDamage: estDmg,
                attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta,
                isUnitTargeted: false);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
            {
                if (FinishLock > 0f)
                    caster.LockRemaining = MathF.Max(caster.LockRemaining, FinishLock * 0.6f);
                return true;
            }

            if (HeiDaggerNetwork.Of(caster) is HeiDaggerNetwork net)
            {
                float hitR = MathF.Max(HitRadius, 105f);
                int guard = 0;
                while (guard++ < 32 && net.TryConsumeDaggerOnSegment(sim, caster, caster.Position, best.Position, hitR, out _))
                    DaggerBoosted = true;
            }

            BeginContactHold(sim, caster, best, effLevel, clampDelta);
            return true;
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            LaunchHeight = 0f;
            if (target == null || target.Kind == UnitKind.Ward || !target.IsAlive || !target.IsTargetable)
                return;
            if (!sim.CanAffect(caster, target, isDirect: true))
                return;
            var fromPos = caster.Dash is DashState d ? d.From : caster.Position;
            if (caster.Dash?.Parried != true && HeiDaggerNetwork.Of(caster) is HeiDaggerNetwork net)
            {
                float hitR = MathF.Max(HitRadius, 105f);
                int guard = 0;
                while (guard++ < 32 && net.TryConsumeDaggerOnSegment(sim, caster, fromPos, target.Position, hitR, out _))
                    DaggerBoosted = true;
            }
            var dash = caster.Dash;
            BeginContactHold(sim, caster, target, dash?.Params.Level ?? EffectiveCombatLevel(caster),
                dash?.Params.LevelClampDelta ?? 0);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            LaunchHeight = 0f;
            if (reason != DashEnd.Hit && !Holding)
            {
                DaggerBoosted = false;
                if (caster != null && caster.IsAlive && FinishLock > 0f)
                    caster.LockRemaining = MathF.Max(caster.LockRemaining, FinishLock * 0.6f);
            }
        }

        protected internal override void OnDashStep(Simulation sim, Unit caster, DashState dash, Vector2 fromPos, Vector2 toPos)
        {
            if (sim == null || caster == null || !caster.IsAlive || Holding || dash == null
                || !dash.Moved || dash.Parried || dash.PendingEnd != null || dash.HitTerrain)
                return;
            var net = HeiDaggerNetwork.Of(caster);
            if (net == null) return;

            var dir = Simulation.SafeDirection(fromPos, toPos, caster.Facing, out _);
            float hitR = MathF.Max(HitRadius, 105f);
            bool consumedAny = false;
            float furthestAlong = float.NegativeInfinity;
            int guard = 0;
            while (guard++ < 32 && net.TryConsumeDaggerOnSegment(sim, caster, fromPos, toPos, hitR, out var consumedPos))
            {
                consumedAny = true;
                float along = Vector2.Dot(consumedPos - toPos, dir);
                if (along > furthestAlong)
                    furthestAlong = along;
            }
            if (!consumedAny) return;

            DaggerBoosted = true;
            Vector2 anchorPos = toPos + dir * furthestAlong;
            Vector2 candidateDest = anchorPos + dir * LungeDistance;
            Vector2 newDest = Vector2.Dot(candidateDest - dash.Destination, dir) > 0f
                ? candidateDest
                : dash.Destination;
            float remDist = MathF.Max(0f, Vector2.Dot(newDest - toPos, dir));
            float speed = dash.Speed > 1f ? dash.Speed : LungeSpeed;
            float baseDur = speed > 1f ? LungeDistance / speed + 0.04f : 0.20f;
            float minRemDur = speed > 1f ? remDist / speed + 0.04f : 0.20f;
            float refreshedDur = dash.Elapsed + MathF.Max(baseDur, minRemDur);
            dash.RefreshLinear(newDest, refreshedDur, clearArrived: remDist > 1f);

            if (HasConductiveEnemyInCorridor(sim, caster, dir))
            {
                int boostedLvl = Simulation.BoostCombatLevel(caster, CombatLevel + 1, out int clampDelta);
                dash.UpgradeLevel(boostedLvl, (sbyte)clampDelta);
            }
        }

        float DealContactDamage(Simulation sim, Unit caster, Unit victim)
        {
            float contactDmg = RawContactDamage(caster) * (DaggerBoosted ? HeiTalents.DaggerConsumeDamageMultiplier : 1f);
            if (contactDmg <= 0f) return 0f;
            var prevSource = sim.activeDamageSource;
            sim.activeDamageSource = DamageSourceKind.Ability;
            try { return sim.ApplyMagicalDamage(caster, victim, contactDmg, isDirect: true); }
            finally { sim.activeDamageSource = prevSource; }
        }

        void BeginContactHold(Simulation sim, Unit caster, Unit victim, int level, int clampDelta)
        {
            LaunchHeight = 0f;
            if (!Simulation.CanGrabEnemy(sim, caster, victim, level, clampDelta))
            {
                if (sim.IsAuthority) DealContactDamage(sim, caster, victim);
                return;
            }
            caster.Knockback = null;
            caster.MoveTarget = null;
            caster.AttackWardId = -1;
            caster.AttackSwingRemaining = 0f;
            caster.ClearPendingCast();
            caster.ClearPendingItem();
            caster.ClearBufferedOrders();
            caster.modifiers.RemoveAll(m => m is InvisibleModifier);

            var toVictim = Simulation.SafeDirection(caster.Position, victim.Position, caster.Facing, out _);
            var desired = victim.Position - toVictim * ContactOffset;
            if (sim.Nav == null || !sim.Nav.IsLoaded)
                caster.Position = desired;
            else if (sim.Nav.TraceSegment(victim.Position, desired, out var clamped))
                caster.Position = desired;
            else
                caster.Position = clamped;
            var faceDir = Simulation.SafeDirection(caster.Position, victim.Position, toVictim, out _);
            Simulation.Face(caster, faceDir, instant: true);

            bool conductive = IsConductiveTarget(victim);
            float totalDur = conductive ? ConductiveHoldDuration : HoldDuration;

            Holding = true;
            TargetId = victim.Id;
            Conductive = conductive;
            PulseSent = false;
            HoldTotalDuration = totalDur;
            HoldRemaining = totalDur;

            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0)
            {
                sim.EmitEvent(
                    caster.Id,
                    SimEventKind.AbilityCue,
                    idx,
                    position: victim.Position,
                    secondaryId: conductive ? CueGrabStartConductive : CueGrabStart);
            }

            if (sim.IsAuthority)
            {
                float dealt = DealContactDamage(sim, caster, victim);
                if (sim.WasHitCountered(caster, victim, dealt) || sim.WasHitIntercepted(caster, victim))
                {
                    ClearHold();
                    return;
                }

                if (!victim.IsAlive)
                {
                    ClearHold();
                    HeiW.Of(caster)?.RestoreOneCharge(caster);
                    if (FinishLock > 0f)
                        caster.LockRemaining = MathF.Max(caster.LockRemaining, FinishLock);
                    if (idx >= 0)
                        sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: victim.Position, secondaryId: CueDetonateExecute);
                    return;
                }

                if (victim.IsTargetable)
                {
                    var stun = sim.ApplyModifier<StunModifier>(victim, caster, totalDur + 0.04f, isDirect: true);
                    if (stun == null)
                    {
                        ClearHold();
                        return;
                    }
                    if (victim.Dash != null)
                        sim.EndDash(victim, DashEnd.Interrupted);
                    victim.MoveTarget = null;
                    for (int i = 0; i < victim.modifiers.Count; i++)
                        if (victim.modifiers[i] is HeiWebTrapModifier webTrap)
                            webTrap.Remaining = MathF.Max(webTrap.Remaining, totalDur + 0.06f);
                }
            }
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (caster == null || !caster.IsAlive)
            {
                ClearAll();
                return;
            }

            if (!Holding)
            {
                if (caster.Casting != this)
                    CastIsCloseRange = false;
                int myIdx = caster.abilities.IndexOf(this);
                if (caster.Casting != this && (caster.Dash == null || caster.Dash.AbilityIndex != myIdx))
                {
                    LaunchHeight = 0f;
                    DaggerBoosted = false;
                }
                return;
            }

            if (caster.IsStunned || caster.IsSilenced || caster.IsAnchored)
            {
                ClearHold();
                return;
            }

            var victim = TargetId >= 0 ? sim.GetUnit(TargetId) : null;
            if (victim == null || !victim.IsAlive || !victim.IsTargetable
                || Vector2.DistanceSquared(caster.Position, victim.Position) > BreakRange * BreakRange)
            {
                ClearHold();
                return;
            }

            var faceDir = Simulation.SafeDirection(caster.Position, victim.Position, caster.Facing, out _);
            Simulation.Face(caster, faceDir, instant: true);
            caster.MoveTarget = null;
            caster.Knockback = null;

            HoldRemaining = MathF.Max(0f, HoldRemaining - dt);
            if (!PulseSent && HoldRemaining <= HoldTotalDuration * 0.5f)
            {
                PulseSent = true;
                int idx = caster.abilities.IndexOf(this);
                if (idx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: victim.Position, secondaryId: CueHoldPulse);
            }

            if (HoldRemaining <= 1e-4f)
                CompleteDischarge(sim, caster, victim);
        }

        void CompleteDischarge(Simulation sim, Unit caster, Unit victim)
        {
            bool conductive = Conductive || IsConductiveTarget(victim);
            bool daggerBoosted = DaggerBoosted;
            ClearHold();

            if (FinishLock > 0f)
                caster.LockRemaining = MathF.Max(caster.LockRemaining, FinishLock);

            if (victim == null || !victim.IsAlive || !victim.IsTargetable || !sim.CanAffect(caster, victim, isDirect: true))
                return;

            var blastDir = Simulation.SafeDirection(caster.Position, victim.Position, caster.Facing, out _);
            Simulation.Face(caster, blastDir, instant: true);

            bool hasWeb = HasWebTrap(victim);
            int level = Simulation.BoostCombatLevel(caster, CombatLevel + (conductive ? 1 : 0), out int clampDelta);
            float rawDmg = RawDetonationDamage(caster, victim, conductive, hasWeb)
                * (daggerBoosted ? HeiTalents.DaggerConsumeDamageMultiplier : 1f);
            float estDmg = sim.EstimateHitDamage(caster, victim, rawDmg, magical: true);
            var def = sim.ResolveDefense(
                victim, level, blastDir, caster.Position,
                canParry: true, out _, isProjectile: false, blockedDamage: estDmg,
                attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta,
                isUnitTargeted: true);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                return;

            bool brokeBarrier = false;
            bool killed = false;
            bool countered = false;
            if (sim.IsAuthority)
            {
                if (victim.Barrier > 1e-3f)
                    brokeBarrier = victim.AbsorbBarrierDamage(victim.Barrier) > 1e-3f;

                float dealt = 0f;
                if (rawDmg > 0f)
                {
                    var prevSource = sim.activeDamageSource;
                    sim.activeDamageSource = DamageSourceKind.Ability;
                    try { dealt = sim.ApplyMagicalDamage(caster, victim, rawDmg, isDirect: true); }
                    finally { sim.activeDamageSource = prevSource; }
                }

                countered = sim.WasHitCountered(caster, victim, dealt);
                killed = !countered && !victim.IsAlive;
                if (!countered)
                {
                    if (hasWeb)
                    {
                        for (int i = victim.modifiers.Count - 1; i >= 0; i--)
                        {
                            if (victim.modifiers[i] is HeiWebTrapModifier webTrap)
                            {
                                victim.modifiers.RemoveAt(i);
                                HeiF.Of(webTrap.Caster)?.AbortWeaveIfTargeting(sim, victim.Id);
                            }
                        }
                    }
                    if (!killed && victim.IsTargetable)
                    {
                        if (DetonationStun > 0f)
                            sim.ApplyModifier<StunModifier>(victim, caster, DetonationStun, isDirect: true);
                        if (hasWeb)
                            sim.ApplyKnockback(victim, caster, blastDir, WebRipKnockbackDistance, WebRipKnockbackDuration,
                                height: WebRipKnockbackHeight, isDirect: true);
                        else if (KnockbackDistance > 0f && KnockbackDuration > 0f)
                            sim.ApplyKnockback(victim, caster, blastDir, KnockbackDistance, KnockbackDuration, isDirect: true);
                    }
                }
            }

            if (countered) return;

            if (conductive || killed)
                HeiW.Of(caster)?.RestoreOneCharge(caster);

            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0)
            {
                if (hasWeb)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: victim.Position, secondaryId: CueWebRip);
                if (brokeBarrier)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: victim.Position, secondaryId: CueBarrierBreak);

                int cueId = killed
                    ? CueDetonateExecute
                    : (conductive ? CueDetonateConductive : CueDetonate);
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: victim.Position, secondaryId: cueId);
            }
        }

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit)
        {
            if (unit != owner || LaunchHeight <= 0.5f) return 0f;
            if (owner.Casting == this) return LaunchHeight;
            if (owner.Dash is DashState d && d.AbilityIndex >= 0
                && d.AbilityIndex < owner.abilities.Count && owner.abilities[d.AbilityIndex] == this)
            {
                float lungeDur = LungeSpeed > 1f ? LungeDistance / LungeSpeed : 0.16f;
                float progress = Math.Clamp(d.Elapsed / MathF.Max(0.05f, lungeDur), 0f, 1f);
                return LaunchHeight * (1f - progress);
            }
            return 0f;
        }

        void ClearHold()
        {
            Holding = false;
            DaggerBoosted = false;
            TargetId = -1;
            Conductive = false;
            PulseSent = false;
            HoldRemaining = 0f;
            HoldTotalDuration = 0f;
        }

        void ClearAll()
        {
            LaunchHeight = 0f;
            CastIsCloseRange = false;
            DaggerBoosted = false;
            ClearHold();
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) => ClearAll();
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ClearAll();
        internal override void CancelActive(Simulation sim, Unit caster) => ClearAll();
        internal override void OnRoundReset(Simulation sim, Unit caster) => ClearAll();

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(LaunchHeight);
            w.Write(CastIsCloseRange);
            w.Write(Holding);
            w.Write(DaggerBoosted);
            if (!Holding) return;
            w.Write(TargetId);
            w.Write(Conductive);
            w.Write(PulseSent);
            w.Write(HoldRemaining);
            w.Write(HoldTotalDuration);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            LaunchHeight = r.ReadSingle();
            CastIsCloseRange = r.ReadBoolean();
            Holding = r.ReadBoolean();
            bool daggerBoosted = r.ReadBoolean();
            if (!float.IsFinite(LaunchHeight) || LaunchHeight < 0f || LaunchHeight > 2000f)
                throw new InvalidDataException("Bad HeiT launch height snapshot state.");
            if (!Holding)
            {
                ClearHold();
                DaggerBoosted = daggerBoosted;
                return;
            }
            DaggerBoosted = daggerBoosted;
            TargetId = r.ReadInt32();
            Conductive = r.ReadBoolean();
            PulseSent = r.ReadBoolean();
            HoldRemaining = r.ReadSingle();
            HoldTotalDuration = r.ReadSingle();
            if (TargetId < -1
                || !(HoldRemaining >= 0f && HoldRemaining <= 10f)
                || !(HoldTotalDuration > 0f && HoldTotalDuration <= 10f))
                throw new InvalidDataException("Bad HeiT hold snapshot state.");
        }

        internal override void ResetSnapshotState() => ClearAll();
    }

    /// <summary>
    /// Separate airborne W + T skill unlocked by Yellow 3 (<see cref="HeiTalents.AirVolley"/>):
    /// plunges Hei straight down to the ground, dealing LVL 2 AoE damage and stun around impact,
    /// electrifying all conductive map props within 2000 u, and extinguishing arena night lighting
    /// when used at night. Carries its own independent cooldown separate from ground <see cref="HeiT"/>.
    /// </summary>
    public sealed class HeiTAirDrop : Ability
    {
        public const string Name = "hei_t_air_drop";

        public const int CueDropLand = 1;
        public const int CueDropLandLightsOut = 2;
        public const int CueDropStart = 3;
        public const int CueDropPlunge = 4;
        public const int CueWaveShock = 5;
        public const int CueWaveProp = 6;

        const int MaxWaveHitEntries = 16;

        struct WaveShockTarget
        {
            public int UnitId;
            public byte HitsRemaining;
            public float NextHitIn;
        }

        readonly List<WaveShockTarget> waveHits = new List<WaveShockTarget>(8);

        public HeiT Primary { get; internal set; }

        public int CombatLevel { get; set; } = HeiTalents.AirTDropSlamCombatLevel;
        public float SlamRadius { get; set; } = HeiTalents.AirTDropSlamRadius;
        public float SlamDamageAgiMult { get; set; } = HeiTalents.AirTDropSlamAgiMult;
        public float SlamStunDuration { get; set; } = HeiTalents.AirTDropSlamStunDuration;
        public float ElectrifyRadius { get; set; } = HeiTalents.AirTDropElectrifyRadius;
        public float WaveSpeed { get; set; } = HeiTalents.AirTDropWaveSpeed;
        public float WaveShockAgiMult { get; set; } = HeiTalents.AirTDropWaveShockAgiMult;
        public int WaveShockHits { get; set; } = HeiTalents.AirTDropWaveShockHits;
        public float WaveShockInterval { get; set; } = HeiTalents.AirTDropWaveShockInterval;
        public float LightsOutDuration { get; set; } = HeiTalents.AirTDropLightsOutDuration;

        public float LightsOutRemaining { get; internal set; }
        public bool WaveActive { get; private set; }
        public Vector2 WaveCenter { get; private set; }
        public float WavePrevRadius { get; private set; }
        public float WaveRadius { get; private set; }
        public float WaveElapsed { get; private set; }
        public float WaveTotalDuration => MathF.Max(0.1f, ElectrifyRadius / MathF.Max(100f, WaveSpeed));

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override bool AimOnHudClick => false;
        public override float RangeHint => SlamRadius;
        public override float AreaHint => SlamRadius;
        internal override bool IsHiddenSlot(Unit caster) => true;
        public override bool DisablesNightLightsActive(Unit owner) => LightsOutRemaining > 1e-4f;
        internal override bool HasSnapshotState => LightsOutRemaining > 1e-4f || WaveActive || waveHits.Count > 0;

        public override Ability AltSlotAbility(Simulation sim, Unit caster) => Primary;

        public float RawSlamDamage(Unit caster) => (caster?.Agility ?? 0f) * SlamDamageAgiMult;
        public float RawWaveShockDamage(Unit caster) => (caster?.Agility ?? 0f) * WaveShockAgiMult;

        public static HeiTAirDrop FromData()
        {
            var data = HeroData.Ability(Name);
            var v = Kv1.Block(data, "AbilityValues");
            return new HeiTAirDrop
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(data, "CombatLevel", HeiTalents.AirTDropSlamCombatLevel)),
                CastTime = Math.Max(0f, Kv1.Float(v, "custom_cast_time", 0f)),
                Cooldown = Math.Max(0f, Kv1.Float(v, "custom_cooldown", HeiTalents.AirTDropCooldown)),
                SlamRadius = Math.Max(80f, Kv1.Float(v, "slam_radius", HeiTalents.AirTDropSlamRadius)),
                SlamDamageAgiMult = Math.Max(0f, Kv1.Float(v, "slam_damage_agi_mult", HeiTalents.AirTDropSlamAgiMult)),
                SlamStunDuration = Math.Max(0f, Kv1.Float(v, "slam_stun_duration", HeiTalents.AirTDropSlamStunDuration)),
                ElectrifyRadius = Math.Max(200f, Kv1.Float(v, "electrify_radius", HeiTalents.AirTDropElectrifyRadius)),
                WaveSpeed = Math.Max(200f, Kv1.Float(v, "wave_speed", HeiTalents.AirTDropWaveSpeed)),
                WaveShockAgiMult = Math.Max(0f, Kv1.Float(v, "wave_shock_agi_mult", HeiTalents.AirTDropWaveShockAgiMult)),
                WaveShockHits = Math.Clamp((int)Kv1.Float(v, "wave_shock_hits", HeiTalents.AirTDropWaveShockHits), 1, 8),
                WaveShockInterval = Math.Max(0.03f, Kv1.Float(v, "wave_shock_interval", HeiTalents.AirTDropWaveShockInterval)),
                LightsOutDuration = Math.Max(1f, Kv1.Float(v, "lights_out_duration", HeiTalents.AirTDropLightsOutDuration)),
            };
        }

        public static HeiTAirDrop Of(Unit unit) => unit?.FindAbility<HeiTAirDrop>();

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (LightsOutRemaining > 1e-4f && LightsOutDuration > 1e-4f)
            {
                remainingSeconds = LightsOutRemaining;
                return Math.Clamp(LightsOutRemaining / LightsOutDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            IsReady
            && (Primary == null || !Primary.Holding)
            && HeiW.Of(caster) is HeiW w
            && w.CanStartAirTDrop(caster);

        public override bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            sim != null && caster != null && caster.IsAlive
            && !caster.IsSilenced && !caster.HasModifierActionBlocker
            && CanCast(sim, caster);

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            if (sim != null && caster != null && IsReady
                && (Primary == null || !Primary.Holding)
                && !caster.IsSilenced && !caster.HasModifierActionBlocker
                && HeiW.Of(caster) is HeiW w && w.CanStartAirTDrop(caster))
            {
                handled = w.TryStartAirTDrop(sim, caster);
                if (handled)
                    CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
                return true;
            }
            handled = false;
            return true;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }

        bool HasWaveHitUnit(int unitId)
        {
            for (int i = 0; i < waveHits.Count; i++)
                if (waveHits[i].UnitId == unitId)
                    return true;
            return false;
        }

        internal void OnAirDropLanded(Simulation sim, Unit caster, Vector2 center)
        {
            if (sim == null || caster == null || !caster.IsAlive)
                return;

            // 1. Launch expanding electric shockwave across ElectrifyRadius (2000 u): electrifies props & multi-shocks enemies as the front passes!
            WaveActive = true;
            WaveCenter = center;
            WavePrevRadius = 0f;
            WaveRadius = 0f;
            WaveElapsed = 0f;
            waveHits.Clear();

            // 2. If it is night, extinguish all arena streetlights and lit building windows.
            bool turnedOffLights = false;
            if (sim.IsNight)
            {
                LightsOutRemaining = LightsOutDuration;
                turnedOffLights = true;
            }

            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: center,
                    secondaryId: turnedOffLights ? CueDropLandLightsOut : CueDropLand);

            // 3. Heavy charged-palm impact damage and stun right around the epicenter.
            if (!(SlamRadius > 1f)) return;
            float rSq = SlamRadius * SlamRadius;
            int level = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            float rawDmg = RawSlamDamage(caster);
            var fallbackDir = Simulation.SafeForward(caster);

            using (sim.BeginAbilityDamageScope(caster, this))
            {
                var all = sim.Units;
                for (int i = 0; i < all.Count; i++)
                {
                    var u = all[i];
                    if (u == null || u == caster || !u.IsAlive || !sim.AreHostile(caster, u) || u.Kind == UnitKind.Ward)
                        continue;
                    if (Vector2.DistanceSquared(center, u.Position) > rSq)
                        continue;
                    if (!sim.CanAffect(caster, u, isDirect: false))
                        continue;

                    var hitDir = Simulation.SafeDirection(center, u.Position, fallbackDir, out _);
                    float estDmg = sim.EstimateHitDamage(caster, u, rawDmg, magical: true);
                    var def = sim.ResolveDefense(u, level, hitDir, center,
                        canParry: false, out _, isProjectile: false, blockedDamage: estDmg,
                        attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta, isUnitTargeted: false);
                    if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                        continue;

                    if (sim.IsAuthority)
                    {
                        float dealt = 0f;
                        if (rawDmg > 0f)
                        {
                            var prevSource = sim.activeDamageSource;
                            sim.activeDamageSource = DamageSourceKind.Ability;
                            try { dealt = sim.ApplyMagicalDamage(caster, u, rawDmg, isDirect: false); }
                            finally { sim.activeDamageSource = prevSource; }
                        }
                        if (!sim.WasHitCountered(caster, u, dealt) && u.IsAlive && u.IsTargetable && SlamStunDuration > 0f)
                            sim.ApplyModifier<StunModifier>(u, caster, SlamStunDuration, isDirect: false);
                    }
                }
            }
        }

        void StepWave(Simulation sim, Unit caster, float dt)
        {
            if (sim == null || caster == null || dt <= 0f) return;

            int selfIdx = caster.abilities.IndexOf(this);

            if (WaveActive)
            {
                float prevR = WaveRadius;
                WavePrevRadius = prevR;
                WaveElapsed += dt;
                float nextR = MathF.Min(ElectrifyRadius, prevR + WaveSpeed * dt);
                WaveRadius = nextR;
                bool finalStep = nextR >= ElectrifyRadius - 1e-3f;

                // 1. Progressively electrify conductive props as the wave crest sweeps over them.
                if (!sim.Rounds.InBuyPhase)
                {
                    float shockDmg = caster.Agility * HeiTalents.AirTDropElectrifyAgiMult;
                    bool firstStep = prevR <= 1e-4f;
                    int propCues = 0;

                    var dyn = sim.DynamicProps;
                    for (int i = 0; i < dyn.Count; i++)
                    {
                        var dp = dyn[i];
                        if (dp.State != DynamicPropState.Resting && dp.State != DynamicPropState.Airborne) continue;
                        if (!MapPropDef.IsConductiveKind(dp.Kind)) continue;
                        float dist = Vector2.Distance(WaveCenter, dp.Position);
                        if (dist > ElectrifyRadius) continue;
                        float triggerR = MathF.Max(0f, dist - dp.Radius);
                        bool entered = firstStep ? triggerR <= nextR : (triggerR > prevR && (triggerR <= nextR || finalStep));
                        if (!entered) continue;
                        sim.ElectrifyMapProp(
                            dp.Id, caster, HeiTalents.AirTDropElectrifyDuration, HeiTalents.AirTDropElectrifyShockRange,
                            shockDmg, HeiTalents.AirTDropElectrifyStun,
                            shockSlowPercent: HeiTalents.ElectrifiedPropSlowPercent,
                            shockSlowDuration: HeiTalents.ElectrifiedPropSlowDuration);
                        if (selfIdx >= 0 && propCues < 6)
                        {
                            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, selfIdx, position: dp.Position, secondaryId: CueWaveProp);
                            propCues++;
                        }
                    }

                    var nav = sim.Nav;
                    if (nav != null && nav.PropCount > 0)
                    {
                        bool allowClutter = sim.HasInteractivePropBatter();
                        var staticProps = nav.Props;
                        float queryR = finalStep ? ElectrifyRadius : nextR;
                        foreach (int i in nav.QueryPropsInRadius(WaveCenter, queryR))
                        {
                            var pr = staticProps[i];
                            if (!MapPropDef.IsConductiveKind(pr.Kind)) continue;
                            float dist = Vector2.Distance(WaveCenter, pr.Position);
                            if (dist > ElectrifyRadius) continue;
                            float triggerR = MathF.Max(0f, dist - pr.Radius);
                            bool entered = firstStep ? triggerR <= nextR : (triggerR > prevR && (triggerR <= nextR || finalStep));
                            if (!entered) continue;
                            if (MapPropDef.IsProceduralClutterKind(pr.Kind) && !allowClutter) continue;
                            if (sim.FindDynamicProp(pr.Id) != null) continue;
                            sim.ElectrifyMapProp(
                                pr.Id, caster, HeiTalents.AirTDropElectrifyDuration, HeiTalents.AirTDropElectrifyShockRange,
                                shockDmg, HeiTalents.AirTDropElectrifyStun,
                                shockSlowPercent: HeiTalents.ElectrifiedPropSlowPercent,
                                shockSlowDuration: HeiTalents.ElectrifiedPropSlowDuration);
                            if (selfIdx >= 0 && propCues < 6)
                            {
                                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, selfIdx, position: pr.Position, secondaryId: CueWaveProp);
                                propCues++;
                            }
                        }
                    }
                }

                // 2. Catch enemies swept by the advancing wave crest and trigger rapid multi-shock hits.
                if (!sim.Rounds.InBuyPhase)
                {
                    float minCatchR = MathF.Max(0f, prevR - 90f);
                    var units = sim.Units;
                    for (int i = 0; i < units.Count; i++)
                    {
                        var u = units[i];
                        if (u == null || u == caster || !u.IsAlive || u.IsHiddenFromMap || !sim.AreHostile(caster, u) || u.Kind == UnitKind.Ward)
                            continue;
                        if (HasWaveHitUnit(u.Id))
                            continue;
                        float dist = Vector2.Distance(WaveCenter, u.Position);
                        const float unitPad = 45f;
                        if (dist > ElectrifyRadius + unitPad)
                            continue;
                        if (dist < minCatchR || dist > nextR + unitPad)
                            continue;

                        DeliverWaveShock(sim, caster, u, selfIdx);
                        if (waveHits.Count < MaxWaveHitEntries)
                        {
                            byte remHits = (byte)Math.Max(0, WaveShockHits - 1);
                            waveHits.Add(new WaveShockTarget
                            {
                                UnitId = u.Id,
                                HitsRemaining = remHits,
                                NextHitIn = WaveShockInterval,
                            });
                        }
                    }
                }

                if (finalStep)
                    WaveActive = false;
            }

            // 3. Deliver follow-up shock ticks to enemies currently enveloped by the passing wave.
            for (int i = waveHits.Count - 1; i >= 0; i--)
            {
                var entry = waveHits[i];
                if (entry.HitsRemaining == 0)
                {
                    if (!WaveActive)
                        waveHits.RemoveAt(i);
                    continue;
                }
                entry.NextHitIn -= dt;
                int guard = 0;
                while (entry.HitsRemaining > 0 && entry.NextHitIn <= 1e-4f && guard++ < 4)
                {
                    var u = sim.GetUnit(entry.UnitId);
                    if (u == null || !u.IsAlive || u.IsHiddenFromMap || !sim.AreHostile(caster, u))
                    {
                        entry.HitsRemaining = 0;
                        break;
                    }
                    DeliverWaveShock(sim, caster, u, selfIdx);
                    entry.HitsRemaining--;
                    entry.NextHitIn += WaveShockInterval;
                }
                if (entry.HitsRemaining == 0 && !WaveActive)
                    waveHits.RemoveAt(i);
                else
                    waveHits[i] = entry;
            }
        }

        void DeliverWaveShock(Simulation sim, Unit caster, Unit target, int selfIdx)
        {
            if (sim == null || caster == null || target == null || !target.IsAlive || !sim.CanAffect(caster, target, isDirect: false))
                return;

            int level = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            float rawDmg = RawWaveShockDamage(caster);
            var hitDir = Simulation.SafeDirection(WaveCenter, target.Position, Simulation.SafeForward(caster), out _);
            float estDmg = sim.EstimateHitDamage(caster, target, rawDmg, magical: true);

            using (sim.BeginAbilityDamageScope(caster, this))
            {
                var def = sim.ResolveDefense(target, level, hitDir, WaveCenter,
                    canParry: false, out _, isProjectile: false, blockedDamage: estDmg,
                    attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta, isUnitTargeted: false);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                    return;

                if (sim.IsAuthority)
                {
                    float dealt = 0f;
                    if (rawDmg > 0f)
                    {
                        var prevSource = sim.activeDamageSource;
                        sim.activeDamageSource = DamageSourceKind.Ability;
                        try { dealt = sim.ApplyMagicalDamage(caster, target, rawDmg, isDirect: false); }
                        finally { sim.activeDamageSource = prevSource; }
                    }
                    if (!sim.WasHitCountered(caster, target, dealt) && target.IsAlive && target.IsTargetable
                        && HeiTalents.AirTDropWaveSlowDuration > 0f)
                    {
                        var slow = sim.ApplyModifier<ElectrifiedPropSlowModifier>(target, caster, HeiTalents.AirTDropWaveSlowDuration, isDirect: false);
                        if (slow != null)
                        {
                            slow.TotalDuration = HeiTalents.AirTDropWaveSlowDuration;
                            slow.SlowPercent = HeiTalents.AirTDropWaveSlowPercent;
                        }
                    }
                }
            }

            if (selfIdx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, selfIdx, position: target.Position, secondaryId: CueWaveShock);
        }

        void ClearWaveState()
        {
            WaveActive = false;
            WaveCenter = default;
            WavePrevRadius = 0f;
            WaveRadius = 0f;
            WaveElapsed = 0f;
            waveHits.Clear();
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (LightsOutRemaining > 0f)
                LightsOutRemaining = MathF.Max(0f, LightsOutRemaining - dt);
            StepWave(sim, caster, dt);
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt)
        {
            if (LightsOutRemaining > 0f)
                LightsOutRemaining = MathF.Max(0f, LightsOutRemaining - dt);
            StepWave(sim, caster, dt);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            LightsOutRemaining = 0f;
            ClearWaveState();
        }

        internal override void ResetSnapshotState()
        {
            LightsOutRemaining = 0f;
            ClearWaveState();
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(LightsOutRemaining);
            int cnt = Math.Min(waveHits.Count, MaxWaveHitEntries);
            bool hasWave = WaveActive || cnt > 0;
            w.Write(WaveActive);
            w.Write((byte)cnt);
            if (hasWave)
            {
                w.Write(WaveCenter.X);
                w.Write(WaveCenter.Y);
            }
            if (WaveActive)
            {
                w.Write(WavePrevRadius);
                w.Write(WaveRadius);
                w.Write(WaveElapsed);
            }
            for (int i = 0; i < cnt; i++)
            {
                var h = waveHits[i];
                w.Write(h.UnitId);
                w.Write(h.HitsRemaining);
                w.Write(h.NextHitIn);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            float rem = r.ReadSingle();
            if (!float.IsFinite(rem) || rem < 0f || rem > 120f)
                throw new InvalidDataException("Bad HeiTAirDrop lightsOut snapshot state.");
            LightsOutRemaining = rem;

            bool active = r.ReadBoolean();
            int cnt = r.ReadByte();
            if (cnt > MaxWaveHitEntries)
                throw new InvalidDataException("Bad HeiTAirDrop wave hit count.");

            WaveActive = active;
            if (active || cnt > 0)
            {
                var center = new Vector2(r.ReadSingle(), r.ReadSingle());
                if (!Simulation.IsFinite(center))
                    throw new InvalidDataException("Bad HeiTAirDrop wave center snapshot state.");
                WaveCenter = center;
            }
            else
            {
                WaveCenter = default;
            }

            if (active)
            {
                float prevR = r.ReadSingle();
                float curR = r.ReadSingle();
                float elapsed = r.ReadSingle();
                if (!float.IsFinite(prevR) || prevR < 0f || prevR > 10000f
                    || !float.IsFinite(curR) || curR < 0f || curR > 10000f
                    || !float.IsFinite(elapsed) || elapsed < 0f || elapsed > 30f)
                    throw new InvalidDataException("Bad HeiTAirDrop wave snapshot state.");
                WavePrevRadius = prevR;
                WaveRadius = curR;
                WaveElapsed = elapsed;
            }
            else
            {
                WavePrevRadius = 0f;
                WaveRadius = 0f;
                WaveElapsed = 0f;
            }

            waveHits.Clear();
            for (int i = 0; i < cnt; i++)
            {
                int uid = r.ReadInt32();
                byte hitsRem = r.ReadByte();
                float nextIn = r.ReadSingle();
                if (uid < 0 || hitsRem > 12 || !float.IsFinite(nextIn) || nextIn < -1f || nextIn > 10f)
                    throw new InvalidDataException("Bad HeiTAirDrop wave hit entry.");
                waveHits.Add(new WaveShockTarget { UnitId = uid, HitsRemaining = hitsRem, NextHitIn = nextIn });
            }
        }
    }
}
