using System;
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

        public const int CueLunge = 1;
        public const int CueGrabStart = 2;
        public const int CueGrabStartConductive = 3;
        public const int CueHoldPulse = 4;
        public const int CueDetonate = 5;
        public const int CueDetonateConductive = 6;
        public const int CueDetonateExecute = 7;
        public const int CueBarrierBreak = 8;
        public const int CueWebRip = 9;

        public const float WebRipDamageMultiplier = 1.50f;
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
        public float MaxExecuteAgiMult { get; set; } = 2.55f;
        public float ExecuteCapMissingHp { get; set; } = 0.75f;
        public float ConductiveBonusAgiMult { get; set; } = 0.55f;
        public float DetonationStun { get; set; } = 0.45f;
        public float KnockbackDistance { get; set; } = 240f;
        public float KnockbackDuration { get; set; } = 0.22f;
        public float FinishLock { get; set; } = 0.10f;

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
                Cooldown = Kv1.Float(v, "custom_cooldown", 40.0f),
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
                MaxExecuteAgiMult = Math.Max(0f, Kv1.Float(v, "max_execute_agi_mult", 2.55f)),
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
                if (u.Team == caster.Team || !sim.CanAffect(caster, u, isDirect: true)) continue;
                if (!IsConductiveTarget(u)) continue;

                var rel = u.Position - caster.Position;
                float along = Vector2.Dot(rel, dir);
                if (along < -Simulation.HullRadius - 24f || along > maxAlong + Simulation.HullRadius) continue;
                float lat = MathF.Abs(rel.X * dir.Y - rel.Y * dir.X);
                if (lat <= maxLat + Simulation.HullRadius)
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
                if (u.Team == caster.Team || !sim.CanAffect(caster, u, isDirect: true)) return false;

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

            BeginContactHold(sim, caster, best);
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
            BeginContactHold(sim, caster, target);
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

        void BeginContactHold(Simulation sim, Unit caster, Unit victim)
        {
            LaunchHeight = 0f;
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
                if (victim.Dash != null)
                    sim.EndDash(victim, DashEnd.Interrupted);
                victim.MoveTarget = null;

                float contactDmg = RawContactDamage(caster) * (DaggerBoosted ? HeiTalents.DaggerConsumeDamageMultiplier : 1f);
                float dealt = 0f;
                if (contactDmg > 0f)
                {
                    var prevSource = sim.activeDamageSource;
                    sim.activeDamageSource = DamageSourceKind.Ability;
                    try { dealt = sim.ApplyMagicalDamage(caster, victim, contactDmg, isDirect: true); }
                    finally { sim.activeDamageSource = prevSource; }
                }

                if (sim.WasHitCountered(caster, victim, dealt))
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
                    for (int i = 0; i < victim.modifiers.Count; i++)
                        if (victim.modifiers[i] is HeiWebTrapModifier webTrap)
                            webTrap.Remaining = MathF.Max(webTrap.Remaining, totalDur + 0.06f);
                    sim.ApplyModifier<StunModifier>(victim, caster, totalDur + 0.04f, isDirect: true);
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
}
