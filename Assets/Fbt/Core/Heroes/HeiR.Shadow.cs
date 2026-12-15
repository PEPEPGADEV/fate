using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class HeiR
    {
        const int MaxShadowBurstAccum = 32;

        struct ShadowBurstHit
        {
            public int UnitId;
            public byte Hits;
        }

        struct ShadowPropCandidate
        {
            public int PropId;
            public float DistSq;
        }

        readonly List<ShadowBurstHit> shadowBurstAccum = new List<ShadowBurstHit>(8);
        readonly List<ShadowBurstHit> scratchBurstAccum = new List<ShadowBurstHit>(8);
        readonly List<ShadowPropCandidate> scratchShadowProps = new List<ShadowPropCandidate>(24);

        public bool CanShadowEnterFromW(Unit caster) =>
            HeiTalents.HasShadowInfiltration(caster)
            && HeiW.Of(caster) is HeiW w
            && w.IsAirborne
            && w.State != HeiGrappleState.StunFall
            && !w.IsAirComboActive
            && !w.TowSpinActive
            && !w.DaggerDiveActive;

        public bool ShouldRouteToShadowInfiltration(Simulation sim, Unit caster, Unit targetUnit)
        {
            if (sim == null || caster == null || targetUnit == null || targetUnit == caster)
                return false;
            if (!HeiTalents.HasShadowInfiltration(caster))
                return false;
            if (CanShadowEnterFromW(caster))
                return true;
            if (!HeiTalents.HasPhantomStorm(caster))
                return true;
            float dist = Vector2.Distance(caster.Position, sim.SeenPosition(caster, targetUnit));
            return dist > TargetCastRange + 15f;
        }

        Unit FindNearestVisibleEnemyHero(Simulation sim, Unit caster, Vector2 refPoint)
        {
            if (sim == null || caster == null) return null;
            Unit best = null;
            float bestDistSq = float.PositiveInfinity;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!CanPickEnemyHero(sim, caster, u)) continue;
                if (u.IsHiddenFromMap || u.IsComboProtected || u.IsProtected) continue;
                if (sim.IsCamouflagedFrom(u, caster) || !sim.IsVisibleTo(u, caster)) continue;
                float dSq = Vector2.DistanceSquared(refPoint, u.Position);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = u;
                }
            }
            return best;
        }

        bool TryStartShadowEnter(Simulation sim, Unit caster, Unit host, bool fromAirborneW = false)
        {
            if (sim == null || !IsReady || !CanCast(sim, caster) || !caster.IsAlive
                || Simulation.IsEffectivelyStunned(caster) || caster.IsSilenced
                || caster.HasModifierActionBlocker || caster.Casting != null || caster.LockRemaining > 0f
                || !CanPickEnemyHero(sim, caster, host))
                return false;

            if (fromAirborneW)
            {
                if (HeiQ.HasNonGrappleActionBlocker(caster, HeiW.Of(caster)))
                    return false;
            }
            else
            {
                if (caster.HasActionBlocker)
                    return false;
                if (sim.IsVisibleToAnyEnemy(caster))
                    return false;
            }

            float startHeight = fromAirborneW ? MathF.Max(0f, sim.UnitHeight(caster)) : 0f;
            ClearCasterTransientActions(sim, caster);
            HeiDaggerNetwork.Of(caster)?.RefillCharges(caster);

            if (Simulation.TryDirection(caster.Position, host.Position, out var toHost, out _))
                Simulation.Face(caster, toHost, instant: true);

            ShadowEntering = true;
            ShadowHostId = host.Id;
            ShadowEnterRemaining = HeiTalents.ShadowEnterDuration;
            ShadowFromW = fromAirborneW;
            ShadowEnterHeight = startHeight;
            ShadowChargeElapsed = 0f;
            EmitCue(sim, caster, caster.Position, CueShadowEnterStart);
            return true;
        }

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            if (sim != null && caster != null && UsesEnemyHeroPicker(sim, caster)
                && target.Unit != null && CanPickEnemyHero(sim, caster, target.Unit))
            {
                handled = TryStartShadowEnter(sim, caster, target.Unit);
                return true;
            }

            if (sim != null && caster != null
                && !ShadowActive && !ShadowEntering && !ShadowBursting && !Vanished
                && CanShadowEnterFromW(caster))
            {
                Unit host = target.Unit != null && CanPickEnemyHero(sim, caster, target.Unit)
                    ? target.Unit
                    : FindNearestVisibleEnemyHero(sim, caster, Simulation.IsFinite(target.Point) ? target.Point : caster.Position);
                handled = host != null && TryStartShadowEnter(sim, caster, host, fromAirborneW: true);
                return true;
            }

            if (sim != null && caster != null
                && !ShadowActive && !ShadowEntering && !ShadowBursting && !Vanished
                && target.Unit != null && target.Unit != caster
                && ShouldRouteToShadowInfiltration(sim, caster, target.Unit))
            {
                handled = TryStartShadowEnter(sim, caster, target.Unit);
                return true;
            }

            if (ShadowActive)
            {
                if (sim == null || caster == null || sim.Rounds.InBuyPhase || !caster.IsAlive || caster.IsStunned || caster.IsSilenced)
                {
                    handled = false;
                    return true;
                }

                HeiDaggerNetwork.Of(caster)?.RefillCharges(caster);
                var host = sim.GetUnit(ShadowHostId);
                var aimPt = target.Unit != null && target.Unit.IsAlive ? target.Unit.Position : target.Point;
                if (host == null || !host.IsAlive || host.IsHiddenFromMap)
                {
                    StormCenter = caster.Position;
                    ShadowExitDir = Simulation.SafeDirection(StormCenter, aimPt, Simulation.SafeForward(caster), out _);
                    CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
                    if (HeiTalents.HasShadowInfiltration(caster))
                        HeiDaggerNetwork.Of(caster)?.ScatterRingFromAoER(sim, caster, StormCenter, HeiTalents.AoERDaggerRingRadius, HeiTalents.AoERDaggerRingCount);
                    CompleteShadowBurstExit(sim, caster);
                    handled = true;
                    return true;
                }

                var hostPos = host.Position;
                var exitDir = Simulation.SafeDirection(hostPos, aimPt, Simulation.SafeForward(caster), out _);
                float chargeRadius = CurrentShadowChargeRadius;

                float burstSpeed = EffectiveStormSpeed(caster);
                float firstDelay = FirstStrikeDelay / burstSpeed;
                float strikeInterval = StrikeInterval / burstSpeed;
                float totalBurst = firstDelay + Math.Max(0, HeiTalents.ShadowExitStrikeCount - 1) * strikeInterval + (0.10f / burstSpeed);

                shadowBurstAccum.Clear();
                ShadowActive = false;
                ShadowRemaining = 0f;
                ShadowFromW = false;
                ShadowChargeElapsed = 0f;
                ShadowBursting = true;
                ShadowExitDir = exitDir;
                ShadowBurstTotalDuration = totalBurst;
                ShadowBurstRemaining = totalBurst;
                StormCenter = hostPos;
                StrikesFired = 0;
                NextEventIn = firstDelay;
                StormSeed = unchecked((int)(sim.Tick * 2654435761u) ^ (caster.Id * 73856093));
                CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
                caster.Position = hostPos;
                EmitCue(sim, caster, StormCenter, CueVanish);
                LaunchShadowChargedConductiveProps(sim, caster, host, chargeRadius);
                if (HeiTalents.HasShadowInfiltration(caster))
                    HeiDaggerNetwork.Of(caster)?.ScatterRingFromAoER(sim, caster, StormCenter, HeiTalents.AoERDaggerRingRadius, HeiTalents.AoERDaggerRingCount);

                handled = true;
                return true;
            }

            handled = false;
            return false;
        }

        void StepShadowEntering(Simulation sim, Unit caster, float dt)
        {
            if (caster == null || !caster.IsAlive)
            {
                ClearShadow();
                return;
            }
            var enterHost = sim.GetUnit(ShadowHostId);
            if (enterHost == null || !enterHost.IsAlive || enterHost.IsHiddenFromMap
                || enterHost.Team == caster.Team || !HeiTalents.HasShadowInfiltration(caster))
            {
                AbortShadowEnter(sim, caster);
                return;
            }
            caster.MoveTarget = null;
            caster.AttackWardId = -1;
            caster.AttackSwingRemaining = 0f;
            if (ShadowFromW)
            {
                float progress = HeiTalents.ShadowEnterDuration > 1e-4f
                    ? Math.Clamp(1f - ShadowEnterRemaining / HeiTalents.ShadowEnterDuration, 0f, 1f)
                    : 1f;
                ShadowEnterHeight = MathF.Min(2500f, ShadowEnterHeight + 65f * dt * (1f - progress));
            }
            ShadowEnterRemaining = MathF.Max(0f, ShadowEnterRemaining - dt);
            if (ShadowEnterRemaining <= 1e-4f)
            {
                var departPos = caster.Position;
                ShadowEntering = false;
                ShadowEnterRemaining = 0f;
                ShadowActive = true;
                ShadowRemaining = ShadowFromW ? HeiTalents.ShadowFromWMaxDuration : HeiTalents.ShadowFollowMaxDuration;
                ShadowChargeElapsed = 0f;

                var hostFwd = Simulation.SafeForward(enterHost);
                caster.Position = enterHost.Position;
                Simulation.Face(caster, hostFwd, instant: true);
                caster.LastTeleportTick = sim.Tick;
                EmitCue(sim, caster, departPos, CueShadowEnter);
            }
        }

        void AbortShadowEnter(Simulation sim, Unit caster)
        {
            bool settleAir = ShadowEntering && ShadowFromW;
            ClearShadow();
            if (settleAir && sim != null && caster != null && caster.IsAlive
                && sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.IsWalkablePoint(caster.Position.X, caster.Position.Y))
            {
                caster.Position = sim.FindClearSpace(caster, caster.Position);
                caster.LastTeleportTick = sim.Tick;
            }
        }

        void StepShadowBursting(Simulation sim, Unit caster, float dt)
        {
            if (caster == null || !caster.IsAlive)
            {
                ClearShadow();
                return;
            }
            var host = sim.GetUnit(ShadowHostId);
            if (host == null || !host.IsAlive || host.IsHiddenFromMap || !HeiTalents.HasShadowInfiltration(caster))
            {
                CompleteShadowBurstExit(sim, caster);
                return;
            }

            StormCenter = host.Position;
            caster.Position = StormCenter;
            caster.MoveTarget = null;
            caster.AttackWardId = -1;
            caster.Knockback = null;

            float burstSpeed = EffectiveStormSpeed(caster);
            float strikeInterval = StrikeInterval / burstSpeed;
            ShadowBurstRemaining = MathF.Max(0f, ShadowBurstRemaining - dt);
            NextEventIn -= dt;

            int burstGuard = 0;
            while (ShadowBursting && StrikesFired < HeiTalents.ShadowExitStrikeCount && NextEventIn <= 1e-4f && burstGuard++ < 8)
            {
                int strikeIndex = StrikesFired;
                StrikesFired++;
                FireShadowBurstStrike(sim, caster, strikeIndex);
                if (!ShadowBursting) return;
                if (StrikesFired < HeiTalents.ShadowExitStrikeCount)
                    NextEventIn += strikeInterval;
                else
                    NextEventIn = float.PositiveInfinity;

                if (!host.IsAlive || host.IsHiddenFromMap)
                {
                    CompleteShadowBurstExit(sim, caster);
                    return;
                }
            }

            if (ShadowBursting && StrikesFired >= HeiTalents.ShadowExitStrikeCount && ShadowBurstRemaining <= 1e-4f)
                CompleteShadowBurstExit(sim, caster);
        }

        void StepShadowActive(Simulation sim, Unit caster, float dt)
        {
            if (caster == null || !caster.IsAlive)
            {
                ClearShadow();
                return;
            }
            var host = sim.GetUnit(ShadowHostId);
            if (host == null || !host.IsAlive || host.IsHiddenFromMap || host.Team == caster.Team || !HeiTalents.HasShadowInfiltration(caster))
            {
                BreakShadow(sim, caster, startCooldown: !sim.Rounds.InBuyPhase);
                return;
            }
            caster.MoveTarget = null;
            caster.AttackWardId = -1;
            caster.AttackSwingRemaining = 0f;
            if (!sim.Rounds.InBuyPhase)
            {
                ShadowChargeElapsed = MathF.Min(HeiTalents.ShadowChargeDuration, ShadowChargeElapsed + dt);
                ShadowRemaining = MathF.Max(0f, ShadowRemaining - dt);
                if (ShadowRemaining <= 1e-4f)
                    BreakShadow(sim, caster, startCooldown: true);
            }
        }

        internal override bool StepPostTurn(Simulation sim, Unit caster, float dt) =>
            ShadowActive || ShadowEntering || ShadowBursting;

        internal override void FollowAfterDashes(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null || !caster.IsAlive)
                return;
            if (ShadowBursting)
            {
                var burstHost = sim.GetUnit(ShadowHostId);
                if (burstHost != null && burstHost.IsAlive && !burstHost.IsHiddenFromMap)
                {
                    StormCenter = burstHost.Position;
                    caster.Position = StormCenter;
                }
                return;
            }
            if (!ShadowActive)
                return;
            var host = sim.GetUnit(ShadowHostId);
            if (host == null || !host.IsAlive || host.IsHiddenFromMap || host.Team == caster.Team || !HeiTalents.HasShadowInfiltration(caster))
            {
                BreakShadow(sim, caster, startCooldown: !sim.Rounds.InBuyPhase);
                return;
            }

            var hostPos = host.Position;
            var hostFwd = Simulation.SafeForward(host);
            if (Vector2.DistanceSquared(caster.Position, hostPos) > 400f * 400f)
                caster.LastTeleportTick = sim.Tick;
            caster.Position = hostPos;
            Simulation.Face(caster, hostFwd, instant: true);
        }

        void AddShadowBurstHit(int unitId)
        {
            if (unitId < 0) return;
            for (int i = 0; i < shadowBurstAccum.Count; i++)
            {
                if (shadowBurstAccum[i].UnitId == unitId)
                {
                    byte next = shadowBurstAccum[i].Hits < 64 ? (byte)(shadowBurstAccum[i].Hits + 1) : (byte)64;
                    shadowBurstAccum[i] = new ShadowBurstHit { UnitId = unitId, Hits = next };
                    return;
                }
            }
            if (shadowBurstAccum.Count < MaxShadowBurstAccum)
                shadowBurstAccum.Add(new ShadowBurstHit { UnitId = unitId, Hits = 1 });
        }

        static int GetAccumulatedHits(List<ShadowBurstHit> list, int unitId)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i].UnitId == unitId)
                    return list[i].Hits;
            return 0;
        }

        void FireShadowBurstStrike(Simulation sim, Unit caster, int strikeIndex)
        {
            float r = HeiTalents.ShadowExitOriginRadius;
            CollectCombatEnemiesInRadius(sim, caster, StormCenter, r);
            EmitCue(sim, caster, ComputeStrikeVisualPosition(strikeIndex, r), CueStrike);

            for (int i = 0; i < scratchTargets.Count; i++)
            {
                var target = scratchTargets[i];
                if (target == null || !target.IsAlive || !target.IsTargetable) continue;
                if (!sim.CanAffect(caster, target, isDirect: true)) continue;

                AddShadowBurstHit(target.Id);
                EmitCue(sim, caster, target.Position, CueStrikeHit);
            }

            scratchTargets.Clear();
        }

        void CompleteShadowBurstExit(Simulation sim, Unit caster)
        {
            Vector2 emergeOrigin = StormCenter;
            Vector2 exitDir = ShadowExitDir.LengthSquared() > 1e-4f
                ? Vector2.Normalize(ShadowExitDir)
                : Simulation.SafeForward(caster);

            scratchBurstAccum.Clear();
            for (int i = 0; i < shadowBurstAccum.Count; i++)
                scratchBurstAccum.Add(shadowBurstAccum[i]);

            ClearShadow();

            if (sim == null || caster == null || !caster.IsAlive)
            {
                scratchBurstAccum.Clear();
                return;
            }

            var emergePos = sim.FindClearSpace(caster, emergeOrigin);
            caster.Position = emergePos;
            caster.LastTeleportTick = sim.Tick;
            Simulation.Face(caster, exitDir, instant: true);

            int level = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            var dash = new DashParams
            {
                Duration = HeiTalents.ShadowExitDashSpeed > 1f
                    ? HeiTalents.ShadowExitDashDistance / HeiTalents.ShadowExitDashSpeed + 0.04f
                    : 0.25f,
                HitRadius = HeiTalents.ShadowExitHitRadius,
                ForwardRadius = 110f,
                CollisionRadius = 60f,
                Level = level,
                LevelClampDelta = (sbyte)clampDelta,
                StopOnHit = false,
                KeepFacing = true,
                TerrainMode = DashTerrainMode.Stop,
            };
            caster.Knockback = null;
            caster.MoveTarget = null;
            sim.StartDash(caster, this, emergePos + exitDir * HeiTalents.ShadowExitDashDistance, HeiTalents.ShadowExitDashSpeed, dash);
            EmitCue(sim, caster, emergePos, CueShadowExitSlash);
            ExecuteShadowExitOriginBurst(sim, caster, emergePos, caster.Dash, scratchBurstAccum);
            scratchBurstAccum.Clear();

            if (sim.IsAuthority && caster.IsAlive)
            {
                var haste = sim.ApplyModifier<HeiShadowExitHasteModifier>(caster, caster, HeiTalents.ShadowExitHasteDuration, isDirect: true);
                if (haste != null)
                {
                    haste.TotalDuration = HeiTalents.ShadowExitHasteDuration;
                    haste.SpeedAbsolute = HeiTalents.ShadowExitMoveSpeed;
                }
            }
        }

        void ExecuteShadowExitOriginBurst(Simulation sim, Unit caster, Vector2 origin, DashState dash, List<ShadowBurstHit> accumulated)
        {
            CollectCombatEnemiesInRadius(sim, caster, origin, HeiTalents.ShadowExitOriginRadius + Simulation.HullRadius);
            int originCount = scratchTargets.Count;

            for (int i = 0; i < accumulated.Count; i++)
            {
                if (accumulated[i].Hits == 0) continue;
                var u = sim.GetUnit(accumulated[i].UnitId);
                if (u == null || u == caster || !u.IsAlive || !u.IsTargetable || u.Team == caster.Team)
                    continue;
                bool alreadyIn = false;
                for (int j = 0; j < scratchTargets.Count; j++)
                {
                    if (scratchTargets[j].Id == u.Id)
                    {
                        alreadyIn = true;
                        break;
                    }
                }
                if (!alreadyIn)
                    scratchTargets.Add(u);
            }

            if (scratchTargets.Count == 0) return;

            int level = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            float strikeDmg = RawShadowExitStrikeDamage(caster);
            float exitDmg = RawShadowExitDamage(caster);

            for (int i = 0; i < scratchTargets.Count; i++)
            {
                if (!caster.IsAlive) break;
                bool inOrigin = i < originCount;
                var enemy = scratchTargets[i];
                if (enemy == null || !enemy.IsAlive || !enemy.IsTargetable) continue;
                if (!sim.CanAffect(caster, enemy, isDirect: true)) continue;

                int hits = GetAccumulatedHits(accumulated, enemy.Id);
                float totalRaw = hits * strikeDmg + (inOrigin ? exitDmg : 0f);
                if (!(totalRaw > 0f)) continue;

                if (inOrigin && dash != null)
                {
                    dash.hitIds.Add(enemy.Id);
                    if (sim.GetSharedHealthPartner(enemy) is Unit sharedPartner)
                        dash.hitIds.Add(sharedPartner.Id);
                }

                var hitDir = Simulation.SafeDirection(origin, enemy.Position, caster.Facing, out _);
                float estDmg = sim.EstimateHitDamage(caster, enemy, totalRaw, magical: true);
                var def = sim.ResolveDefense(
                    enemy, level, hitDir, origin,
                    canParry: true, out _, isProjectile: false, blockedDamage: estDmg,
                    attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta,
                    isUnitTargeted: false);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                    continue;

                float dealt = ApplyAbilityMagicalDamage(sim, caster, enemy, totalRaw);
                if (sim.WasHitCountered(caster, enemy, dealt))
                    continue;

                if (inOrigin && sim.IsAuthority && enemy.IsAlive && enemy.IsTargetable && HeiTalents.ShadowExitStun > 0f)
                    sim.ApplyModifier<StunModifier>(enemy, caster, HeiTalents.ShadowExitStun, isDirect: true);

                EmitCue(sim, caster, enemy.Position, CueStrikeHit);
            }

            scratchTargets.Clear();
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim != null && caster != null && target != null
                ? sim.EstimateHitDamage(caster, target, RawShadowExitDamage(caster), magical: true)
                : 0f;

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (sim == null || caster == null || target == null || !caster.IsAlive || !target.IsAlive || !target.IsTargetable)
                return;
            if (target.Team == caster.Team || target.Kind == UnitKind.Ward)
                return;
            if (!sim.CanAffect(caster, target, isDirect: true))
                return;

            float rawDmg = RawShadowExitDamage(caster);
            float dealt = ApplyAbilityMagicalDamage(sim, caster, target, rawDmg);

            if (rawDmg > 0f && sim.WasHitCountered(caster, target, dealt))
                return;

            if (sim.IsAuthority && target.IsAlive && target.IsTargetable && HeiTalents.ShadowExitStun > 0f)
                sim.ApplyModifier<StunModifier>(target, caster, HeiTalents.ShadowExitStun, isDirect: true);

            EmitCue(sim, caster, target.Position, CueStrikeHit);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (caster != null && caster.IsAlive)
                caster.LockRemaining = MathF.Max(caster.LockRemaining, 0.05f);
        }

        void BreakShadow(Simulation sim, Unit caster, bool startCooldown)
        {
            if (!ShadowActive) return;
            ClearShadow();
            if (sim != null && caster != null)
            {
                caster.Position = sim.FindClearSpace(caster, caster.Position);
                caster.LastTeleportTick = sim.Tick;
                if (startCooldown)
                    CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
                EmitCue(sim, caster, caster.Position, CueShadowBroken);
            }
        }

        public static bool CanShadowPullProp(Simulation sim, int propId, Vector2 hostPos, Vector2 propPos, float chargeRadius, out float distSq)
        {
            distSq = Vector2.DistanceSquared(hostPos, propPos);
            if (sim == null || propId < 0 || chargeRadius <= 1f || distSq > chargeRadius * chargeRadius)
                return false;
            float autoR = MathF.Min(chargeRadius, HeiTalents.ShadowAutoElectrifyRadius);
            if (distSq <= autoR * autoR)
                return true;
            return sim.IsPropElectrified(propId) || sim.AreConductivePropsElectrified;
        }

        void LaunchShadowChargedConductiveProps(Simulation sim, Unit caster, Unit host, float chargeRadius)
        {
            if (sim == null || caster == null || host == null || !host.IsAlive || chargeRadius <= 1f)
                return;

            var origin = host.Position;
            scratchShadowProps.Clear();

            var dyn = sim.DynamicProps;
            for (int i = 0; i < dyn.Count; i++)
            {
                var dp = dyn[i];
                if (dp.State != DynamicPropState.Resting && dp.State != DynamicPropState.Airborne) continue;
                if (!MapPropDef.IsConductiveKind(dp.Kind)) continue;
                if (CanShadowPullProp(sim, dp.Id, origin, dp.Position, chargeRadius, out float dSq))
                    scratchShadowProps.Add(new ShadowPropCandidate { PropId = dp.Id, DistSq = dSq });
            }

            if (sim.Nav != null)
            {
                var staticProps = sim.Nav.Props;
                for (int i = 0; i < staticProps.Length; i++)
                {
                    var def = staticProps[i];
                    if (!MapPropDef.IsConductiveKind(def.Kind)) continue;
                    if (sim.FindDynamicProp(def.Id) != null || !sim.IsMapPropAvailable(def.Id)) continue;
                    if (CanShadowPullProp(sim, def.Id, origin, def.Position, chargeRadius, out float dSq))
                        scratchShadowProps.Add(new ShadowPropCandidate { PropId = def.Id, DistSq = dSq });
                }
            }

            if (scratchShadowProps.Count == 0)
                return;

            // Deterministic nearest-first order (tie-break by PropId).
            scratchShadowProps.Sort((a, b) =>
            {
                int cmp = a.DistSq.CompareTo(b.DistSq);
                return cmp != 0 ? cmp : a.PropId.CompareTo(b.PropId);
            });

            int limit = Math.Min(scratchShadowProps.Count, HeiTalents.ShadowPropMaxLaunchCount);
            int level = Simulation.BoostCombatLevel(caster, CombatLevel);
            float shockDmg = (caster.Agility) * HeiTalents.ShadowPropShockAgiMult;
            int launched = 0;

            for (int i = 0; i < limit; i++)
            {
                int propId = scratchShadowProps[i].PropId;
                var dp = sim.TakeMapPropForLaunch(propId, out _);
                if (dp == null) continue;

                var propPos = dp.Position;
                var dir = Simulation.SafeDirection(propPos, origin, Simulation.SafeForward(caster), out double rawDist);
                float dist = (float)rawDist;
                float speed = Math.Clamp(
                    HeiTalents.ShadowPropSpeedMin + dist * 0.45f,
                    HeiTalents.ShadowPropSpeedMin,
                    HeiTalents.ShadowPropSpeedMax);
                float travelDist = MathF.Max(dist, 24f);
                float maxDur = MathF.Max(travelDist / speed + 0.25f, 0.35f);
                bool heavy = IsHeavyConductiveProp(dp.Kind);

                sim.ElectrifyMapProp(
                    propId, caster,
                    HeiTalents.ShadowPropElectrifyDuration,
                    HeiTalents.ShadowPropShockRange,
                    shockDmg,
                    HeiTalents.ShadowPropShockStun);

                var pp = ProjectileParams.Linear(
                    radius: heavy ? 72f : 54f,
                    level: level,
                    destroyOnHit: true,
                    dieWithSource: false);
                pp.CollisionRadius = heavy ? 56f : 42f;
                pp.CollideWithAttacks = true;
                pp.StopOnTerrain = false;

                var proj = sim.LaunchProjectile(caster, this, dir, speed, travelDist, maxDur, pp, origin: propPos);
                if (proj != null)
                {
                    proj.MapPropId = propId;
                    proj.Variant = 0;
                    launched++;
                }
                else
                {
                    sim.LandMapProp(propId, propPos, dp.YawRad);
                }
            }

            scratchShadowProps.Clear();
            if (launched > 0)
                EmitCue(sim, caster, origin, CueShadowPropsLaunch);
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (sim == null || source == null || target == null || projectile.MapPropId < 0)
                return 0f;
            var kind = sim.GetMapPropKind(projectile.MapPropId);
            return sim.EstimateHitDamage(source, target, RawShadowPropDamage(source, kind) * projectile.DamageScale, magical: true);
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (sim == null || source == null || target == null || projectile.MapPropId < 0)
                return;
            if (!target.IsAlive || !target.IsTargetable) return;

            var kind = sim.GetMapPropKind(projectile.MapPropId);
            float rawDmg = RawShadowPropDamage(source, kind) * projectile.DamageScale;
            float dealt = ApplyAbilityMagicalDamage(sim, source, target, rawDmg);
            if (rawDmg > 0f && sim.WasHitCountered(source, target, dealt))
                return;

            float stun = IsHeavyConductiveProp(kind) ? HeiTalents.ShadowPropHeavyStun : HeiTalents.ShadowPropLightStun;
            if (sim.IsAuthority && target.IsAlive && target.IsTargetable && stun > 0f)
                sim.ApplyModifier<StunModifier>(target, source, stun, isDirect: true);

            EmitCue(sim, source, target.Position, CueShadowPropImpact);
        }

        protected internal override void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason)
        {
            if (sim == null || projectile.MapPropId < 0) return;
            float yaw = projectile.Direction.LengthSquared() > 1e-4f
                ? MathF.Atan2(projectile.Direction.Y, projectile.Direction.X)
                : 0f;
            sim.LandMapProp(projectile.MapPropId, projectile.Position, yaw);
            if (source != null)
            {
                sim.ElectrifyMapProp(
                    projectile.MapPropId, source,
                    HeiTalents.ShadowPropElectrifyDuration,
                    HeiTalents.ShadowPropShockRange,
                    source.Agility * HeiTalents.ShadowPropShockAgiMult,
                    HeiTalents.ShadowPropShockStun);
            }
        }

        void ClearShadow()
        {
            ShadowEntering = false;
            ShadowEnterRemaining = 0f;
            ShadowActive = false;
            ShadowBursting = false;
            ShadowBurstRemaining = 0f;
            ShadowBurstTotalDuration = 0f;
            ShadowExitDir = default;
            ShadowHostId = -1;
            ShadowRemaining = 0f;
            ShadowFromW = false;
            ShadowEnterHeight = 0f;
            ShadowChargeElapsed = 0f;
            shadowBurstAccum.Clear();
            scratchShadowProps.Clear();
            if (!Vanished)
            {
                StormCenter = default;
                NextEventIn = 0f;
                StrikesFired = 0;
                StormSeed = 0;
                scratchTargets.Clear();
            }
        }

        void WriteShadowBurstAccum(BinaryWriter w)
        {
            int count = Math.Min(shadowBurstAccum.Count, MaxShadowBurstAccum);
            w.Write((byte)count);
            for (int i = 0; i < count; i++)
            {
                w.Write(shadowBurstAccum[i].UnitId);
                w.Write(shadowBurstAccum[i].Hits);
            }
        }

        void ReadShadowBurstAccum(BinaryReader r)
        {
            int count = r.ReadByte();
            if (count > MaxShadowBurstAccum)
                throw new InvalidDataException("Bad HeiR shadow burst accum count.");
            scratchBurstAccum.Clear();
            for (int i = 0; i < count; i++)
            {
                int uid = r.ReadInt32();
                byte hits = r.ReadByte();
                if (uid < 0 || hits > 64)
                {
                    scratchBurstAccum.Clear();
                    throw new InvalidDataException("Bad HeiR shadow burst accum entry.");
                }
                scratchBurstAccum.Add(new ShadowBurstHit { UnitId = uid, Hits = hits });
            }
        }

        void CommitScratchBurstAccum()
        {
            shadowBurstAccum.Clear();
            for (int i = 0; i < scratchBurstAccum.Count; i++)
                shadowBurstAccum.Add(scratchBurstAccum[i]);
            scratchBurstAccum.Clear();
        }
    }
}
