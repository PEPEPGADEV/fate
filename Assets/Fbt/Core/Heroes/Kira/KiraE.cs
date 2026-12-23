using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Yoshikage Kira E (kira_e — Stray Cat: Air Bomb):
    /// Killer Queen opens its abdominal Stray Cat hatch and releases a drifting air bubble (2 charges, 8.5 s restore)
    /// that stops at the target point as a hovering <see cref="KiraMineKind.AirBubble"/> anchor in <see cref="KiraD"/>
    /// (kickable by <see cref="KiraQ"/>, Bubble Billiards, or <see cref="KiraTalents.StrayCatVacuum"/>),
    /// or pops immediately for base mine damage if an enemy walks into its initial flight.
    /// </summary>
    public sealed class KiraE : Ability, IChargeAbility, IPlacementLinkPreviewAbility
    {
        public const string Name = "kira_e";
        public const int MaxDriftingBubbles = 4;

        struct DriftingBubble
        {
            public Vector2 StartPosition;
            public Vector2 Position;
            public Vector2 Direction;
            public float TotalDistance;
            public float RemainingDistance;
        }

        public int CombatLevel { get; set; } = 1;
        public int MaxCharges { get; set; } = 2;
        public float ChargeRestoreTime { get; set; } = 8.5f;
        public float CastRange { get; set; } = 900f;
        public float DriftSpeed { get; set; } = 680f;
        public float HoverDuration { get; set; } = 12.0f;
        public float BubbleRadius { get; set; } = 74f;
        public float RevealRadius { get; set; } = 320f;
        public float PushedSpeed { get; set; } = 1480f;
        public float PushedDistance { get; set; } = 920f;

        ChargePool charges = new ChargePool(2, 8.5f);
        readonly List<DriftingBubble> drifting = new List<DriftingBubble>(MaxDriftingBubbles);
        Vector2 steerPoint;
        bool hasSteerPoint;

        public int Charges => charges.Charges;
        public float ChargeRestoreRemaining => charges.RestoreRemaining;
        public float AirShieldCooldownRemaining { get; internal set; }
        public int DriftingCount => drifting.Count;

        public float EffectiveAirShieldCooldown(Unit caster) =>
            KiraTalents.AirShieldCooldown * (caster?.CooldownMultiplier ?? 1f);

        public bool CanCastAirShield(Unit caster) =>
            caster != null && caster.IsAlive
            && caster.HasTalent(KiraTalents.StrayCatMath)
            && AirShieldCooldownRemaining <= Simulation.Epsilon;
        public bool TryGetSteerPoint(out Vector2 point)
        {
            point = steerPoint;
            return hasSteerPoint;
        }

        public int CopyDriftingBubbles(Span<KiraDriftingBubbleView> buffer)
        {
            int count = Math.Min(drifting.Count, buffer.Length);
            for (int i = 0; i < count; i++)
            {
                var b = drifting[i];
                buffer[i] = new KiraDriftingBubbleView
                {
                    StartPosition = b.StartPosition,
                    Position = b.Position,
                    Direction = b.Direction,
                    TotalDistance = b.TotalDistance,
                    RemainingDistance = b.RemainingDistance,
                };
            }
            return count;
        }

        public static KiraE Of(Unit owner) => owner?.FindAbility<KiraE>();

        public static KiraE FromData()
        {
            int maxCharges = 2;
            float restore = 8.5f;
            var e = new KiraE
            {
                CombatLevel = 1,
                CastTime = 0.12f,
                Cooldown = 0.40f,
            };
            if (HeroData.HasAbility(Name))
            {
                var kv = HeroData.Ability(Name);
                var v = Kv1.Block(kv, "AbilityValues");
                maxCharges = Math.Clamp((int)Kv1.Float(v, "max_charges", 2f), 1, 8);
                restore = Math.Max(0.5f, Kv1.Float(v, "charge_restore_time", 8.5f));
                e.CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 1f);
                e.CastTime = Kv1.Float(v, "custom_cast_time", 0.12f);
                e.Cooldown = Kv1.Float(v, "custom_cooldown", 0.40f);
                e.CastRange = Math.Max(150f, Kv1.Float(v, "cast_range", 900f));
                e.DriftSpeed = Math.Max(150f, Kv1.Float(v, "drift_speed", 680f));
                e.HoverDuration = Math.Max(1f, Kv1.Float(v, "hover_duration", 12.0f));
                e.BubbleRadius = Math.Max(24f, Kv1.Float(v, "bubble_radius", 74f));
                e.RevealRadius = Math.Max(50f, Kv1.Float(v, "reveal_radius", 320f));
                e.PushedSpeed = Math.Max(300f, Kv1.Float(v, "pushed_speed", 1480f));
                e.PushedDistance = Math.Max(200f, Kv1.Float(v, "pushed_distance", 920f));
            }
            e.MaxCharges = maxCharges;
            e.ChargeRestoreTime = restore;
            e.charges = new ChargePool(maxCharges, restore);
            return e;
        }

        public float EffectiveChargeRestoreTime(Unit caster) =>
            Math.Max(0.5f, ChargeRestoreTime) * (caster?.CooldownMultiplier ?? 1f);

        public float EffectiveCastRange(Unit caster) =>
            CastRange + (caster != null && caster.HasTalent(KiraTalents.CompressedAir) ? KiraTalents.CompressedAirBonusRange : 0f);

        public float EffectiveDriftSpeed(Unit caster) =>
            DriftSpeed + (caster != null && caster.HasTalent(KiraTalents.CompressedAir) ? KiraTalents.CompressedAirBonusDriftSpeed : 0f);

        public float EffectiveHoverDuration(Unit caster) => HoverDuration;

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostWeakCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => CastRange;
        public override float RangeHintFor(Unit caster) => EffectiveCastRange(caster);
        public override bool AimOnHudClick => true;
        public override bool AllowsOptionalUnitTarget(Unit caster) => caster != null && caster.HasTalent(KiraTalents.StrayCatMath);
        public override bool AllowsPointTarget(Unit caster) => true;
        public override bool AllowsSelfTarget(Unit caster) => caster != null && caster.HasTalent(KiraTalents.StrayCatMath);
        public override bool CanSteerActive(Unit caster) =>
            caster != null && caster.HasTalent(KiraTalents.StrayCatMath)
            && (drifting.Count > 0 || KiraD.Of(caster)?.HasLaunchedAirBubble == true);
        internal override bool PreservesMoveOnCast => true;
        internal override bool AllowsMovementDuringCast => true;
        public override bool SuppressesDefaultCastClip(Unit caster) => caster != null && caster.MoveTarget.HasValue;

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
            target.Unit == null || (caster != null && target.Unit == caster && caster.HasTalent(KiraTalents.StrayCatMath));

        protected internal override bool OnActiveAim(Simulation sim, Unit caster, Vector2 point)
        {
            if (caster == null || !caster.HasTalent(KiraTalents.StrayCatMath) || !Simulation.IsFinite(point))
                return false;
            steerPoint = point;
            hasSteerPoint = true;
            return true;
        }

        public static Vector2 SteerBubbleDirection(
            Simulation sim,
            Unit caster,
            Vector2 pos,
            Vector2 dir,
            float dt,
            Vector2? cursorPoint)
        {
            var curDir = Simulation.SafeForwardOr(dir, Vector2.UnitX);
            if (sim == null || caster == null || !(dt > 0f)) return curDir;

            if (cursorPoint.HasValue && Simulation.IsFinite(cursorPoint.Value))
            {
                var toCursor = cursorPoint.Value - pos;
                if (toCursor.LengthSquared() > 40f * 40f)
                {
                    var desired = Vector2.Normalize(toCursor);
                    float maxRad = (KiraTalents.MathBubbleCursorTurnDegPerSec * (MathF.PI / 180f)) * dt;
                    curDir = RotateToward(curDir, desired, maxRad);
                }
            }

            // Soft homing pull toward the nearest visible Heat-Marked enemy ahead of the bubble.
            float homeSq = KiraTalents.MathBubbleHeatHomeRadius * KiraTalents.MathBubbleHeatHomeRadius;
            Unit bestMarked = null;
            float bestDistSq = float.PositiveInfinity;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!sim.CanHitEnemy(caster, u, isDirect: false) || !sim.IsVisibleTo(u, caster)) continue;
                if (u.IsProtected || u.IsComboProtected || KiraHeatMarkModifier.Of(u) == null) continue;
                var delta = u.Position - pos;
                float dSq = delta.LengthSquared();
                if (dSq < 16f * 16f || dSq > homeSq || dSq >= bestDistSq) continue;
                var toU = delta / MathF.Sqrt(dSq);
                if (Vector2.Dot(curDir, toU) < 0.30f) continue;
                bestDistSq = dSq;
                bestMarked = u;
            }
            if (bestMarked != null)
            {
                var desired = Simulation.SafeDirection(pos, bestMarked.Position, curDir, out _);
                float maxRad = (KiraTalents.MathBubbleHeatHomeTurnDegPerSec * (MathF.PI / 180f)) * dt;
                curDir = RotateToward(curDir, desired, maxRad);
            }
            return curDir;
        }

        static Vector2 RotateToward(Vector2 from, Vector2 to, float maxAngleRad)
        {
            float cross = from.X * to.Y - from.Y * to.X;
            float dot = Math.Clamp(Vector2.Dot(from, to), -1f, 1f);
            float ang = MathF.Atan2(cross, dot);
            if (MathF.Abs(ang) <= maxAngleRad) return to;
            float step = MathF.Sign(ang) * maxAngleRad;
            float c = MathF.Cos(step);
            float s = MathF.Sin(step);
            return Simulation.SafeForwardOr(new Vector2(from.X * c - from.Y * s, from.X * s + from.Y * c), from);
        }

        public override (int current, int max) SlotCounter(Unit caster) =>
            charges.SlotCounter(MaxCharges);

        public override (float remaining, float total) ChargeCooldown =>
            charges.ChargeCooldown(MaxCharges);

        static bool IsStandBlocked(Simulation sim, Unit caster) =>
            KiraCombo.Of(caster)?.LocksStand == true
            || KiraStandController.Of(caster)?.IsStandStunned(sim ?? caster?.ownerSim) == true;

        public override bool IsLocked(Simulation sim, Unit caster) =>
            KiraCombo.Of(caster)?.LocksStand == true;

        public override bool IsReadyFor(Unit caster) =>
            IsReady && !IsStandBlocked(caster?.ownerSim, caster);

        public override bool IsReadyFor(Simulation sim, Unit caster) =>
            IsReady && !IsStandBlocked(sim ?? caster?.ownerSim, caster);

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            charges.Charges > 0 && !IsStandBlocked(sim, caster);

        public override bool CanBypassCooldownForSelfCast(Unit caster) =>
            CanCastAirShield(caster) && !IsStandBlocked(caster?.ownerSim, caster);

        internal override bool CanInterceptCast(Simulation sim, Unit caster) =>
            CanCastAirShield(caster) && !IsStandBlocked(sim, caster);

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            handled = false;
            if (caster == null || target.Unit != caster)
                return false;
            if (!caster.HasTalent(KiraTalents.StrayCatMath))
                return false;

            // Consume invalid self-cast attempts cleanly so Alt+E on cooldown never falls back to tossing a bubble at Kira's feet.
            if (!CanCastAirShield(caster)
                || IsStandBlocked(sim, caster)
                || Simulation.IsEffectivelyStunned(caster)
                || caster.IsSilenced
                || caster.HasActionBlocker
                || caster.IsComboAnchored
                || caster.IsComboProtected
                || (caster.Casting != null && caster.Casting.IsComboFor(caster))
                || caster.LockRemaining > 0f)
            {
                handled = false;
                return true;
            }

            if (sim.IsAuthority)
            {
                sim.RemoveDefense(caster, this);
                int defLvl = Simulation.BoostDefenseLevel(caster, KiraTalents.AirShieldDefenseLevel);
                if (defLvl > 0)
                    sim.ApplyDefense(caster, caster, defLvl, KiraTalents.AirShieldDuration, 360f, ParryKind.None, source: this);
                sim.ApplyModifier<KiraAirShieldModifier>(caster, caster, KiraTalents.AirShieldDuration, isDirect: true);
            }
            AirShieldCooldownRemaining = sim.Wtf ? 0f : EffectiveAirShieldCooldown(caster);
            EmitCue(sim, caster, KiraCue.AirShieldCast, caster.Position);
            handled = true;
            return true;
        }

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target) =>
            !IsStandBlocked(sim, caster);

        public float RefillCharges(Unit caster = null) =>
            charges.Refill(MaxCharges, MaxCharges, EffectiveChargeRestoreTime(caster));

        public int GetPlacementLinkAnchors(Unit caster, Span<PlacementLinkAnchor> anchors) =>
            KiraD.Of(caster)?.GetPlacementLinkAnchors(caster, anchors) ?? 0;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            if (caster != null && !caster.MoveTarget.HasValue && Simulation.TryDirection(caster.Position, caster.CastTarget.Point, out var dir, out _))
                Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (sim == null || caster == null || !caster.IsAlive || IsStandBlocked(sim, caster)) return;

            charges.SpendCharge(MaxCharges, EffectiveChargeRestoreTime(caster), sim.Wtf);

            float maxRange = EffectiveCastRange(caster);
            var dir = Simulation.SafeDirection(caster.Position, target.Point, Simulation.SafeForward(caster), out double rawDist);
            if (!caster.MoveTarget.HasValue)
                Simulation.Face(caster, dir, instant: true);

            if (caster.HasTalent(KiraTalents.StrayCatMath) && Simulation.IsFinite(target.Point))
            {
                steerPoint = target.Point;
                hasSteerPoint = true;
            }

            var standPos = caster.Position + dir * 95f;
            if (sim.Nav != null && sim.Nav.IsLoaded)
                standPos = sim.ClampBlink(caster.Position, standPos);
            var stand = KiraStandController.Of(caster)?.CommandStand(
                sim,
                caster,
                standPos,
                dir,
                KiraStandAction.BubbleRelease,
                holdDuration: 0.80f);

            var spawnOrigin = stand != null ? stand.Position : caster.Position + dir * 64f;
            if (sim.Nav != null && sim.Nav.IsLoaded && !caster.HasTalent(KiraTalents.StrayCatMath))
                spawnOrigin = sim.ClampBlink(caster.Position, spawnOrigin);

            var clampedGoal = rawDist <= 1e-3
                ? caster.Position + dir * Math.Min(220f, maxRange)
                : Simulation.ClampPointInRange(caster.Position, target.Point, dir, maxRange);
            var driftDir = Simulation.SafeDirection(spawnOrigin, clampedGoal, dir, out double driftDist);
            float travelDist = Math.Clamp((float)driftDist, 0f, maxRange);

            EmitCue(sim, caster, KiraD.PackDirectionalCue(KiraCue.BubbleSpawn, driftDir), spawnOrigin);

            if (travelDist <= 12f)
            {
                SettleHoveringBubble(sim, caster, spawnOrigin);
                return;
            }

            if (drifting.Count >= MaxDriftingBubbles)
            {
                var oldest = drifting[0];
                drifting.RemoveAt(0);
                SettleHoveringBubble(sim, caster, oldest.Position);
            }

            drifting.Add(new DriftingBubble
            {
                StartPosition = spawnOrigin,
                Position = spawnOrigin,
                Direction = driftDir,
                TotalDistance = travelDist,
                RemainingDistance = travelDist,
            });
        }

        protected internal override void OnDefenseBlocked(Simulation sim, Unit caster, Unit attacker, bool parried)
        {
            if (sim == null || !sim.IsAuthority || caster == null || !caster.IsAlive) return;
            if (KiraAirShieldModifier.Of(caster) == null) return;
            var leapDir = attacker != null
                ? Simulation.SafeDirection(attacker.Position, caster.Position, -Simulation.SafeForward(caster), out _)
                : Simulation.SafeForward(caster);
            TryDetonateAirShield(sim, caster, leapDir);
        }

        protected internal override void OnDefensePierced(Simulation sim, Unit caster)
        {
            if (sim == null || !sim.IsAuthority || caster == null || !caster.IsAlive) return;
            if (KiraAirShieldModifier.Of(caster) == null) return;
            TryDetonateAirShield(sim, caster, Simulation.SafeForward(caster));
        }

        public bool TryDetonateAirShield(Simulation sim, Unit caster, Vector2 leapDir)
        {
            if (sim == null || caster == null || !caster.IsAlive) return false;
            if (KiraAirShieldModifier.Of(caster) == null) return false;

            if (sim.IsAuthority)
            {
                sim.RemoveDefense(caster, this);
                for (int i = caster.modifiers.Count - 1; i >= 0; i--)
                    if (caster.modifiers[i] is KiraAirShieldModifier)
                        caster.modifiers.RemoveAt(i);
            }

            var safeLeapDir = Simulation.SafeForwardOr(leapDir, Simulation.SafeForward(caster));
            EmitCue(sim, caster, KiraD.PackDirectionalCue(KiraCue.AirShieldBurst, safeLeapDir), caster.Position);

            var kiraD = KiraD.Of(caster);
            if (sim.IsAuthority)
            {
                int lvl = EffectiveCombatLevel(caster);
                float rawDmg = KiraTalents.AirShieldBurstDamageMult * caster.Intelligence;
                using (sim.Acting(caster, this))
                {
                    for (int i = 0; i < sim.Units.Count; i++)
                    {
                        var enemy = sim.Units[i];
                        if (!sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;
                        if (enemy.IsProtected || enemy.IsComboProtected) continue;
                        float reach = KiraTalents.AirShieldBurstRadius + enemy.HullRadius;
                        if (Vector2.DistanceSquared(caster.Position, enemy.Position) > reach * reach) continue;

                        var pushDir = Simulation.SafeDirection(caster.Position, enemy.Position, safeLeapDir, out _);
                        var def = sim.ResolveDefense(
                            enemy, lvl, pushDir, caster.Position, canParry: false, out _, enemy.Position,
                            blockedDamage: sim.EstimateHitDamage(caster, enemy, rawDmg, magical: true),
                            attackerAbility: this, attacker: caster);
                        if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                        float dealt = sim.ApplyMagicalDamage(caster, enemy, rawDmg, isDirect: false);
                        if (sim.WasHitCountered(caster, enemy, dealt) || sim.WasHitIntercepted(caster, enemy)) continue;

                        kiraD?.ApplyHeatMark(sim, caster, enemy);
                        if (enemy.IsAlive && KiraD.CanInterruptOrPushEnemy(sim, caster, enemy, lvl, this)
                            && !sim.IsKnockbackBlocked(enemy, caster))
                        {
                            sim.ApplyKnockback(enemy, caster, pushDir, KiraTalents.AirShieldEnemyKnockback, 0.34f, height: 105f, isDirect: false, source: this);
                        }
                    }
                }
                KiraF.Of(caster)?.NotifyKiraExplosionNearSha(sim, caster, caster.Position);
            }

            // Self blast-leap away (predictable for owner).
            if (!caster.IsAnchored && !caster.IsComboAnchored && !caster.IsRooted
                && !Simulation.IsEffectivelyStunned(caster) && !sim.IsKnockbackBlocked(caster, caster))
            {
                sim.ApplyKnockback(caster, caster, safeLeapDir, KiraTalents.AirShieldSelfLeapDistance, 0.22f, height: 95f, isDirect: true, source: this);
            }
            return true;
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt)
        {
            drifting.Clear();
            float cdDt = Simulation.TickDt * (caster != null ? caster.TimeScaleFor(TimeChannel.Cooldown) : 1f);
            charges.Step(MaxCharges, MaxCharges, EffectiveChargeRestoreTime(caster), cdDt, sim != null && sim.Wtf);
            if (AirShieldCooldownRemaining > 0f)
                AirShieldCooldownRemaining = sim != null && sim.Wtf ? 0f : Math.Max(0f, AirShieldCooldownRemaining - cdDt);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            charges.Step(MaxCharges, MaxCharges, EffectiveChargeRestoreTime(caster), cdDt, sim != null && sim.Wtf);
            if (AirShieldCooldownRemaining > 0f)
                AirShieldCooldownRemaining = sim != null && sim.Wtf ? 0f : Math.Max(0f, AirShieldCooldownRemaining - cdDt);
        }

        internal override void StepAlways(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null || drifting.Count == 0) return;
            if (!caster.IsAlive)
            {
                drifting.Clear();
                return;
            }

            float dt = Simulation.TickDt * caster.TimeScaleFor(TimeChannel.Projectile);
            float driftSpeed = EffectiveDriftSpeed(caster);
            bool mathMode = caster.HasTalent(KiraTalents.StrayCatMath);
            Vector2? cursorAim = mathMode && hasSteerPoint ? steerPoint : (Vector2?)null;
            for (int i = 0; i < drifting.Count;)
            {
                var b = drifting[i];
                if (mathMode)
                    b.Direction = SteerBubbleDirection(sim, caster, b.Position, b.Direction, dt, cursorAim);
                float step = Math.Min(b.RemainingDistance, driftSpeed * dt);
                var from = b.Position;
                var desired = from + b.Direction * step;

                Vector2 safePos = desired;
                bool hitWall = !mathMode && sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceDashSegment(from, desired, out safePos);
                var to = hitWall ? safePos : desired;

                Unit hitEnemy = FindEnemyWalkingIntoBubble(sim, caster, from, to);
                if (hitEnemy != null)
                {
                    drifting.RemoveAt(i);
                    using (sim.Acting(caster, this))
                    {
                        KiraD.Of(caster)?.DetonateDriftingBubbleImpact(sim, caster, hitEnemy.Position, b.Direction, sourceAbility: this);
                    }
                    continue;
                }

                float moved = Vector2.Distance(from, to);
                b.Position = to;
                b.RemainingDistance = hitWall ? 0f : Math.Max(0f, b.RemainingDistance - Math.Max(step, moved));

                if (b.RemainingDistance <= 1e-3f)
                {
                    drifting.RemoveAt(i);
                    SettleHoveringBubble(sim, caster, to);
                }
                else
                {
                    drifting[i] = b;
                    i++;
                }
            }
        }

        Unit FindEnemyWalkingIntoBubble(Simulation sim, Unit caster, Vector2 from, Vector2 to)
        {
            Unit best = null;
            float bestDistSq = float.PositiveInfinity;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                if (u.IsProtected || u.IsComboProtected) continue;
                if (Simulation.DistanceToSegment(u.Position, from, to) > BubbleRadius + u.HullRadius) continue;
                float dSq = Vector2.DistanceSquared(from, u.Position);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = u;
                }
            }
            return best;
        }

        void SettleHoveringBubble(Simulation sim, Unit caster, Vector2 pos)
        {
            var hoverPos = sim.Nav != null && sim.Nav.IsLoaded ? sim.SettleOnNav(pos) : pos;
            var kiraD = KiraD.Of(caster);
            if (kiraD != null && kiraD.TryAddMine(sim, caster, KiraMineKind.AirBubble, hoverPos, EffectiveHoverDuration(caster), out var placedPos, armDelay: 0f) >= 0)
                EmitCue(sim, caster, KiraCue.BubbleHover, placedPos);
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            drifting.Clear();
            hasSteerPoint = false;
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            drifting.Clear();
            hasSteerPoint = false;
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            drifting.Clear();
            ResetSnapshotState();
            RefillCharges(caster);
        }

        internal override bool HasSnapshotState =>
            charges.HasNonDefaultState(MaxCharges) || drifting.Count > 0 || hasSteerPoint || AirShieldCooldownRemaining > 0f;

        internal override void WriteState(BinaryWriter w)
        {
            charges.WriteState(w);
            w.Write(AirShieldCooldownRemaining);
            w.Write(hasSteerPoint);
            if (hasSteerPoint)
            {
                w.Write(steerPoint.X);
                w.Write(steerPoint.Y);
            }
            w.Write((byte)drifting.Count);
            for (int i = 0; i < drifting.Count; i++)
            {
                var b = drifting[i];
                w.Write(b.StartPosition.X);
                w.Write(b.StartPosition.Y);
                w.Write(b.Position.X);
                w.Write(b.Position.Y);
                w.Write(b.Direction.X);
                w.Write(b.Direction.Y);
                w.Write(b.TotalDistance);
                w.Write(b.RemainingDistance);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            var nextCharges = charges;
            nextCharges.ReadState(r, MaxCharges, nameof(KiraE));
            float nextAirShieldCd = r.ReadSingle();
            if (!float.IsFinite(nextAirShieldCd) || nextAirShieldCd < 0f || nextAirShieldCd > 120f)
                throw new InvalidDataException("Bad KiraE air-shield cooldown.");
            bool nextHasSteer = r.ReadBoolean();
            Vector2 nextSteer = default;
            if (nextHasSteer)
                nextSteer = Simulation.ReadFiniteVector(r, "KiraE steer");
            byte count = r.ReadByte();
            if (nextCharges.RestoreRemaining > 60f || count > MaxDriftingBubbles)
                throw new InvalidDataException("Bad KiraE header.");

            var nextDrifting = new List<DriftingBubble>(count);
            for (int i = 0; i < count; i++)
            {
                float sx = r.ReadSingle();
                float sy = r.ReadSingle();
                float px = r.ReadSingle();
                float py = r.ReadSingle();
                float dx = r.ReadSingle();
                float dy = r.ReadSingle();
                float tot = r.ReadSingle();
                float rem = r.ReadSingle();
                if (!float.IsFinite(sx) || !float.IsFinite(sy)
                    || !float.IsFinite(px) || !float.IsFinite(py)
                    || !float.IsFinite(dx) || !float.IsFinite(dy)
                    || !(tot >= 0f && tot <= 5000f)
                    || !(rem >= 0f && rem <= 5000f))
                    throw new InvalidDataException("Bad KiraE drifting bubble.");
                var rawDir = new Vector2(dx, dy);
                float dirLenSq = rawDir.LengthSquared();
                var dir = MathF.Abs(dirLenSq - 1f) <= 1e-4f
                    ? rawDir
                    : Simulation.SafeForwardOr(rawDir, Vector2.UnitX);
                nextDrifting.Add(new DriftingBubble
                {
                    StartPosition = new Vector2(sx, sy),
                    Position = new Vector2(px, py),
                    Direction = dir,
                    TotalDistance = tot,
                    RemainingDistance = rem,
                });
            }

            nextCharges.LastRestoreTotal = EffectiveChargeRestoreTime(caster);
            charges = nextCharges;
            AirShieldCooldownRemaining = nextAirShieldCd;
            hasSteerPoint = nextHasSteer;
            steerPoint = nextSteer;
            drifting.Clear();
            drifting.AddRange(nextDrifting);
        }

        internal override void ResetSnapshotState()
        {
            charges.Reset(MaxCharges, ChargeRestoreTime);
            AirShieldCooldownRemaining = 0f;
            drifting.Clear();
            hasSteerPoint = false;
            steerPoint = default;
        }
    }
}
