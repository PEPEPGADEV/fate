using System;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class BillyD
    {
        // Red 1 (First-person) network-synced jump, elevated-surface standing, bunny-hop, and melee knife state.
        public float JumpHeight { get; private set; }
        public float JumpVelocity { get; private set; }
        public bool IsAirborne { get; private set; }
        public float JumpBuffer { get; private set; }
        public float BhopSpeedBonus { get; private set; }
        public float BhopGraceRemaining { get; private set; }
        public bool JumpWasMoving { get; private set; }
        public float JumpStrafeAccum { get; private set; }
        public Vector2 PrevAirFacing { get; private set; } = Vector2.UnitX;
        public bool KnifeEquipped { get; private set; }
        public float KnifeAttackCooldown { get; private set; }

        // Last verified walkable ground point (anchors takeoff zone/component so Billy can never land in isolated pockets)
        // and horizontal carry velocity used only if input stops over a non-standable bare cliff drop.
        Vector2 safeGroundPos;
        Vector2 airCarryVel;

        bool HasElevatedNavState => IsAirborne || JumpHeight > 0f;

        bool HasJumpBhopSnapshotState =>
            IsAirborne || JumpHeight > 0f || JumpVelocity != 0f || JumpBuffer > 0f
            || BhopSpeedBonus > 0f || BhopGraceRemaining > 0f
            || JumpWasMoving || JumpStrafeAccum > 0f;

        static bool IsInFirstPersonLockedStance(Unit caster) =>
            BillyCombo.Of(caster)?.Active == true
            || (BillyR.Of(caster)?.Stage ?? HighnoonStage.None) != HighnoonStage.None
            || (BillyT.Of(caster)?.Stage ?? ThundererStage.None) != ThundererStage.None;

        bool IFirstPersonModeAbility.IsFirstPersonModeActive(Unit caster) => BillyTalents.HasFirstPerson(caster);

        void ResolveSafeAnchor(MapNavGrid nav, Vector2 currentPos, out byte zone, out ushort component)
        {
            if (nav == null || !nav.IsLoaded)
            {
                zone = MapNavGrid.ZoneArena;
                component = 1;
                return;
            }
            if (nav.IsWalkablePoint(currentPos.X, currentPos.Y))
            {
                ushort curComp = nav.ComponentId(currentPos.X, currentPos.Y);
                if (curComp != 0)
                {
                    safeGroundPos = currentPos;
                    zone = nav.ZoneId(currentPos.X, currentPos.Y);
                    component = curComp;
                    return;
                }
            }
            if (Simulation.IsFinite(safeGroundPos) && nav.IsWalkablePoint(safeGroundPos.X, safeGroundPos.Y))
            {
                ushort savedComp = nav.ComponentId(safeGroundPos.X, safeGroundPos.Y);
                if (savedComp != 0)
                {
                    zone = nav.ZoneId(safeGroundPos.X, safeGroundPos.Y);
                    component = savedComp;
                    return;
                }
            }
            nav.ResolveZoneAndComponent(currentPos, out zone, out component);
            if (component != 0)
                safeGroundPos = nav.NearestFreeInComponent(currentPos, component, zone);
        }

        bool IFirstPersonModeAbility.TryStepAirMove(MapNavGrid nav, Unit caster, float distance)
        {
            if (!IsAirborne && JumpHeight <= 0f) return false;
            var from = caster.Position;
            var goal = caster.MoveTarget.Value;
            if (!Simulation.TryDirection(from, goal, out var direction, out double remaining))
            {
                caster.MoveTarget = null;
                return true;
            }

            float budget = (float)Math.Min(remaining, distance);
            if (budget <= 1e-4f)
            {
                caster.MoveTarget = null;
                return true;
            }

            ResolveSafeAnchor(nav, from, out byte zone, out ushort component);
            if (component == 0)
            {
                CancelTerrainJump(null, caster);
                return false;
            }

            float stepUp = IsAirborne ? BillyTalents.FirstPersonJumpStepUp : BillyTalents.FirstPersonPropWalkStepUp;
            float feetZ = nav.GroundHeight(from.X, from.Y) + JumpHeight;

            // If Billy landed or descended inside a taller wall's WallMargin, push his hull cleanly out first
            // so he is never glued to a ledge/wall face.
            if (!nav.TrySampleJumpPoint(from, feetZ, stepUp, zone, component, out _))
            {
                if (nav.TryDepenetrateJumpPoint(from, feetZ, stepUp, zone, component, out var cleanPos))
                {
                    caster.Position = cleanPos;
                    from = cleanPos;
                    feetZ = MathF.Max(nav.GroundHeight(from.X, from.Y), feetZ);
                }
            }

            var target = remaining <= distance ? goal : from + direction * budget;

            if (TryCommitJumpStep(nav, caster, from, target, feetZ, stepUp, zone, component, out var support))
            {
                FinalizeHorizontalStep(nav, caster, from, caster.Position, feetZ, stepUp, support);
            }
            else
            {
                // Advance right up to the obstacle face via binary search, then slide along axes / diagonal wall angles.
                Vector2 pos = from;
                float lo = 0f, hi = 1f;
                JumpSurfaceSample bestSupport = default;
                bool progressed = false;
                for (int i = 0; i < 4; i++)
                {
                    float mid = 0.5f * (lo + hi);
                    var probe = Vector2.Lerp(from, target, mid);
                    if (nav.TryTraceJumpSegment(from, probe, feetZ, stepUp, zone, component, out var s))
                    {
                        lo = mid;
                        bestSupport = s;
                        progressed = true;
                    }
                    else
                    {
                        hi = mid;
                    }
                }
                if (progressed && lo > 1e-3f)
                {
                    pos = Vector2.Lerp(from, target, lo);
                    caster.Position = pos;
                }

                float remBudget = MathF.Max(0f, budget - Vector2.Distance(from, pos));
                if (remBudget > 1e-3f && TrySlideJumpStep(nav, pos, direction, remBudget, feetZ, stepUp, zone, component, out var slid, out var slidSupport))
                {
                    caster.Position = slid;
                    bestSupport = slidSupport;
                    progressed = true;
                }

                if (progressed)
                {
                    FinalizeHorizontalStep(nav, caster, from, caster.Position, feetZ, stepUp, bestSupport);
                }
                else if (!IsAirborne && JumpHeight > 0f && !nav.TrySampleJumpPoint(from, feetZ, stepUp, zone, component, out _))
                {
                    // Boxed inside a non-walkable notch where even depenetration failed: never trap the player.
                    SettleToSafeGround(null, caster, nav, preferForward: false);
                }
            }

            if (Vector2.DistanceSquared(caster.Position, goal) <= 1e-4f)
                caster.MoveTarget = null;
            return true;
        }

        bool TryCommitJumpStep(MapNavGrid nav, Unit caster, Vector2 from, Vector2 target,
            float feetZ, float stepUp, byte zone, ushort component, out JumpSurfaceSample support)
        {
            if (target == from || !nav.TryTraceJumpSegment(from, target, feetZ, stepUp, zone, component, out support))
            {
                support = default;
                return false;
            }
            caster.Position = target;
            return true;
        }

        static bool TrySlideJumpStep(MapNavGrid nav, Vector2 pos, Vector2 dir, float rem,
            float feetZ, float stepUp, byte zone, ushort component,
            out Vector2 slid, out JumpSurfaceSample bestSupport)
        {
            Vector2 bestPos = pos;
            JumpSurfaceSample bestSample = default;
            float bestDistSq = 0f;

            void Probe(Vector2 delta)
            {
                if (delta.LengthSquared() <= 1e-6f) return;
                var cand = pos + delta;
                if (!nav.TryTraceJumpSegment(pos, cand, feetZ, stepUp, zone, component, out var s))
                {
                    float lo = 0f, hi = 1f;
                    JumpSurfaceSample partial = default;
                    bool ok = false;
                    for (int i = 0; i < 3; i++)
                    {
                        float mid = 0.5f * (lo + hi);
                        var p = pos + delta * mid;
                        if (nav.TryTraceJumpSegment(pos, p, feetZ, stepUp, zone, component, out var ps))
                        {
                            lo = mid;
                            partial = ps;
                            ok = true;
                        }
                        else hi = mid;
                    }
                    if (!ok || lo <= 1e-3f) return;
                    cand = pos + delta * lo;
                    s = partial;
                }
                float d2 = Vector2.DistanceSquared(pos, cand);
                if (d2 > bestDistSq)
                {
                    bestDistSq = d2;
                    bestPos = cand;
                    bestSample = s;
                }
            }

            if (MathF.Abs(dir.X) > 1e-4f) Probe(new Vector2(dir.X * rem, 0f));
            if (MathF.Abs(dir.Y) > 1e-4f) Probe(new Vector2(0f, dir.Y * rem));

            if (bestDistSq <= 1e-4f)
            {
                ReadOnlySpan<float> cosVals = stackalloc float[] { 0.8660254f, 0.70710678f, 0.5f, 0.25881905f };
                ReadOnlySpan<float> sinVals = stackalloc float[] { 0.5f, 0.70710678f, 0.8660254f, 0.96592583f };
                for (int i = 0; i < cosVals.Length; i++)
                {
                    float c = cosVals[i], s = sinVals[i];
                    var left = new Vector2(dir.X * c - dir.Y * s, dir.X * s + dir.Y * c);
                    var right = new Vector2(dir.X * c + dir.Y * s, -dir.X * s + dir.Y * c);
                    Probe(left * (rem * c));
                    Probe(right * (rem * c));
                    if (bestDistSq > 1e-4f) break;
                }
            }

            slid = bestPos;
            bestSupport = bestSample;
            return bestDistSq > 1e-4f;
        }

        void FinalizeHorizontalStep(MapNavGrid nav, Unit caster, Vector2 from, Vector2 to,
            float feetZ, float stepUp, JumpSurfaceSample support)
        {
            float groundHere = nav.GroundHeight(to.X, to.Y);
            if (support.HasWalkableGround && !support.HasStandableProp)
                safeGroundPos = to;

            var delta = to - from;
            if (delta.LengthSquared() > 1e-6f)
                airCarryVel = Vector2.Normalize(delta) * caster.CurrentMoveSpeed;

            if (IsAirborne)
            {
                if (support.HasSupport && support.SupportZ > feetZ + 0.01f)
                {
                    // Energy-conserving knee-tuck mantle onto a low prop or stair step within stepUp.
                    float lift = support.SupportZ - feetZ;
                    feetZ = support.SupportZ;
                    if (JumpVelocity > 0f)
                    {
                        float v2 = JumpVelocity * JumpVelocity - 2f * BillyTalents.FirstPersonJumpGravity * lift;
                        JumpVelocity = v2 > 0f ? MathF.Sqrt(v2) : 0f;
                    }
                    else
                    {
                        JumpVelocity = 0f;
                    }

                    if (JumpVelocity <= 0f)
                    {
                        LandOnSurface(caster, groundHere, support, allowBhopGraceOnLand: true);
                        return;
                    }
                }
                JumpHeight = MathF.Max(0.001f, feetZ - groundHere);
                return;
            }

            // Grounded on an elevated prop surface (IsAirborne == false && JumpHeight > 0f).
            if (support.HasSupport && support.SupportZ >= feetZ - stepUp - 0.5f)
            {
                float newH = MathF.Max(0f, support.SupportZ - groundHere);
                if (support.HasWalkableGround && !support.HasStandableProp && newH <= 0.5f)
                {
                    JumpHeight = 0f;
                    JumpVelocity = 0f;
                    airCarryVel = Vector2.Zero;
                }
                else
                {
                    JumpHeight = newH;
                    JumpVelocity = 0f;
                }
            }
            else
            {
                // Walked off the edge of the prop: begin a smooth gravity fall preserving world feetZ.
                IsAirborne = true;
                JumpVelocity = 0f;
                JumpWasMoving = true;
                JumpHeight = MathF.Max(0.001f, feetZ - groundHere);
            }
        }

        void LandOnSurface(Unit caster, float groundHere, JumpSurfaceSample support, bool allowBhopGraceOnLand)
        {
            if (support.HasStandableProp && support.SupportZ > groundHere + 0.5f)
            {
                JumpHeight = support.SupportZ - groundHere;
                JumpVelocity = 0f;
                IsAirborne = false;
                airCarryVel = Vector2.Zero;
            }
            else
            {
                JumpHeight = 0f;
                JumpVelocity = 0f;
                IsAirborne = false;
                airCarryVel = Vector2.Zero;
                safeGroundPos = caster.Position;
            }

            if (allowBhopGraceOnLand && JumpWasMoving)
            {
                BhopGraceRemaining = BillyTalents.FirstPersonBhopWindow;
            }
            else
            {
                BhopGraceRemaining = 0f;
                BhopSpeedBonus = 0f;
            }
        }

        void SettleToSafeGround(Simulation sim, Unit caster, MapNavGrid nav, bool preferForward)
        {
            if (nav?.IsLoaded == true)
            {
                ResolveSafeAnchor(nav, caster.Position, out byte zone, out ushort component);
                if (!nav.IsWalkablePoint(caster.Position.X, caster.Position.Y)
                    || (component != 0 && nav.ComponentId(caster.Position.X, caster.Position.Y) != component))
                {
                    Vector2 query = caster.Position;
                    if (preferForward && airCarryVel.LengthSquared() > 1f)
                        query += Vector2.Normalize(airCarryVel) * (nav.Cell * 0.35f);
                    caster.Position = component != 0
                        ? nav.NearestFreeInComponent(query, component, zone)
                        : nav.NearestFree(query, zone);
                }
                safeGroundPos = caster.Position;
            }
            JumpHeight = 0f;
            JumpVelocity = 0f;
            IsAirborne = false;
            airCarryVel = Vector2.Zero;
            sim?.SettleUnit(caster);
        }

        bool IFirstPersonModeAbility.IsSecondaryWeaponActive(Unit caster) =>
            BillyTalents.HasFirstPerson(caster) && KnifeEquipped;

        float IFirstPersonModeAbility.SecondaryWeaponCooldownRemaining(Unit caster) =>
            BillyTalents.HasFirstPerson(caster) ? KnifeAttackCooldown : 0f;

        void IFirstPersonModeAbility.RequestFirstPersonJump(Simulation sim, Unit caster)
        {
            if (caster == null || !BillyTalents.HasFirstPerson(caster) || !caster.IsAlive) return;
            if (caster.IsStunned || caster.HasActionBlocker || caster.IsHiddenByItem || caster.Dash != null) return;
            if (IsInFirstPersonLockedStance(caster)) return;
            JumpBuffer = BillyTalents.FirstPersonJumpBuffer;
        }

        bool IFirstPersonModeAbility.TrySwitchFirstPersonWeapon(Simulation sim, Unit caster, int mode)
        {
            if (caster == null || !BillyTalents.HasFirstPerson(caster) || !caster.IsAlive) return false;
            if (caster.IsStunned || caster.IsHiddenByItem || caster.HasActionBlocker || caster.Dash != null) return false;
            if (IsInFirstPersonLockedStance(caster)) return false;

            bool target;
            if (mode == 0) target = !KnifeEquipped;
            else if (mode == 1) target = false;
            else if (mode == 2) target = true;
            else return false;

            if (KnifeEquipped && !target && KnifeAttackCooldown > 0f) return false;

            return SetKnifeEquipped(sim, caster, target, emitCue: true);
        }

        bool SetKnifeEquipped(Simulation sim, Unit caster, bool equipped, bool emitCue)
        {
            if (KnifeEquipped == equipped) return false;
            KnifeEquipped = equipped;
            if (!equipped)
                BhopSpeedBonus = MathF.Min(BhopSpeedBonus, BillyTalents.FirstPersonBhopMaxBonus);
            if (emitCue && sim != null && caster != null)
            {
                int idx = caster.abilities.IndexOf(this);
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position,
                    secondaryId: equipped ? CueKnifeSwitch : CueKnifeHolster);
            }
            return true;
        }

        internal override bool AffectsUnitHeight => true;

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit) =>
            unit == owner && BillyTalents.HasFirstPerson(owner) ? JumpHeight : 0f;

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit unit, Ability source)
        {
            if (unit == owner && source != this)
                CancelTerrainJump(sim, owner);
        }

        internal override void OnOwnerTookDamage(Simulation sim, Unit owner, Unit source, float damage)
        {
            if (damage > 0f && BillyTalents.HasFirstPerson(owner))
            {
                BhopSpeedBonus = 0f;
                BhopGraceRemaining = 0f;
                JumpStrafeAccum = 0f;
            }
        }

        void ClearJumpBhopState()
        {
            IsAirborne = false;
            JumpHeight = 0f;
            JumpVelocity = 0f;
            JumpBuffer = 0f;
            BhopSpeedBonus = 0f;
            BhopGraceRemaining = 0f;
            JumpWasMoving = false;
            JumpStrafeAccum = 0f;
            PrevAirFacing = Vector2.UnitX;
            safeGroundPos = default;
            airCarryVel = Vector2.Zero;
        }

        void CancelTerrainJump(Simulation sim, Unit caster)
        {
            var nav = sim?.Nav;
            if (HasElevatedNavState && nav?.IsLoaded == true)
                SettleToSafeGround(sim, caster, nav, preferForward: false);
            ClearJumpBhopState();
        }

        void ClearKnifeState()
        {
            KnifeEquipped = false;
            KnifeAttackCooldown = 0f;
        }

        public override bool CanSteerActive(Unit caster) =>
            BillyTalents.HasFirstPerson(caster)
            && caster != null && caster.IsAlive && !caster.IsStunned
            && caster.Casting == null && caster.Dash == null && caster.LockRemaining <= 0f
            && !IsInFirstPersonLockedStance(caster);

        protected internal override bool OnActiveAim(Simulation sim, Unit caster, Vector2 point)
        {
            if (!CanSteerActive(caster)) return false;
            if (Simulation.TryDirection(caster.Position, point, out var dir, out _))
                Simulation.Face(caster, dir, instant: true);
            return true;
        }

        internal void SyncFirstPersonTalent(Simulation sim, Unit caster, int unlockedNodeIndex)
        {
            if (BillyTalents.HasFirstPerson(caster))
            {
                Armed = true;
            }
            else
            {
                CancelTerrainJump(sim, caster);
                ClearKnifeState();
                if (unlockedNodeIndex < 0)
                    Armed = false;
            }
        }

        internal override bool OnOwnerOrder(Simulation sim, Unit caster, Order order)
        {
            if (caster == null || !BillyTalents.HasFirstPerson(caster) || !KnifeEquipped
                || order.Kind != OrderKind.Cast || IsInFirstPersonLockedStance(caster))
                return false;

            if (order.AbilityIndex == 0 || order.AbilityIndex == 1)
            {
                if (sim.Rounds.InBuyPhase) return true;
                TryKnifeAttack(sim, caster, order.Point, heavy: order.AbilityIndex == 1);
                return true;
            }

            if (KnifeAttackCooldown > 0f && order.AbilityIndex >= 2)
                return true;

            if (order.AbilityIndex >= 2 && order.AbilityIndex < caster.abilities.Count
                && !sim.Rounds.InBuyPhase && !caster.IsSilenced)
            {
                var active = sim.ActiveForm(caster, order.AbilityIndex);
                if (active != null && !active.IsPassiveFor(caster) && active.CooldownRemaining <= 0f
                    && active.CanUseInCurrentState(sim, caster))
                    SetKnifeEquipped(sim, caster, false, emitCue: true);
            }
            return false;
        }

        bool TryKnifeAttack(Simulation sim, Unit caster, Vector2 aimPoint, bool heavy)
        {
            if (caster == null || !caster.IsAlive || caster.IsStunned || caster.HasActionBlocker
                || caster.IsDisarmed || caster.IsHiddenByItem || caster.Dash != null || caster.Casting != null
                || KnifeAttackCooldown > 0f || IsInFirstPersonLockedStance(caster))
                return false;

            if (Simulation.TryDirection(caster.Position, aimPoint, out var aimDir, out _))
                Simulation.Face(caster, aimDir, instant: true);
            var dir = Simulation.SafeForward(caster);

            float baseCd = heavy ? BillyTalents.FirstPersonKnifeHeavyCooldown : BillyTalents.FirstPersonKnifeLightCooldown;
            KnifeAttackCooldown = baseCd * caster.CooldownMultiplier;

            int idx = caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position,
                secondaryId: heavy ? CueKnifeHeavySwing : CueKnifeLightSwing);

            if (!sim.IsAuthority) return true;

            var best = FindKnifeTarget(sim, caster, dir, heavy);
            if (best == null) return true;

            if (best.Kind == UnitKind.Ward)
            {
                for (int i = caster.modifiers.Count - 1; i >= 0; i--)
                    if (caster.modifiers[i] is InvisibleModifier) caster.modifiers.RemoveAt(i);
                sim.DamageWardHit(caster, best);
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: best.Position, secondaryId: CueKnifeHit);
                return true;
            }

            bool heavyBackstab = heavy && best.Facing.LengthSquared() > 1e-6f
                && Vector2.Dot(Vector2.Normalize(best.Facing), dir) >= BillyTalents.FirstPersonKnifeBackstabDotThreshold;
            float raw = heavyBackstab ? BillyTalents.FirstPersonKnifeHeavyBackstabDamage
                : heavy ? BillyTalents.FirstPersonKnifeHeavyDamage
                : BillyTalents.FirstPersonKnifeLightDamage;

            int lvl = Simulation.BoostCombatLevel(caster, 1, out int clampDelta);
            float est = sim.EstimateHitDamage(caster, best, raw, magical: false);
            var def = sim.ResolveDefense(best, lvl, dir, caster.Position, canParry: true, out _,
                isProjectile: false, blockedDamage: est, attackerAbility: this, attacker: caster,
                attackLevelClampDelta: clampDelta);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                return true;

            float dealt;
            var prevSource = sim.activeDamageSource;
            sim.activeDamageSource = DamageSourceKind.BasicAttack;
            try { dealt = sim.ApplyDamage(caster, best, raw, isDirect: true); }
            finally { sim.activeDamageSource = prevSource; }
            if (sim.WasHitCountered(caster, best, dealt)) return true;

            short hitCue = heavyBackstab ? CueKnifeBackstab : (heavy ? CueKnifeHitHeavy : CueKnifeHit);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: best.Position, secondaryId: hitCue);
            return true;
        }

        Unit FindKnifeTarget(Simulation sim, Unit caster, Vector2 dir, bool heavy)
        {
            float range = heavy ? BillyTalents.FirstPersonKnifeHeavyRange : BillyTalents.FirstPersonKnifeLightRange;
            float maxDist = range + Simulation.HullRadius;
            float maxDistSq = maxDist * maxDist;
            float halfAngleRad = (heavy ? BillyTalents.FirstPersonKnifeHeavyHalfAngleDeg : BillyTalents.FirstPersonKnifeLightHalfAngleDeg)
                * (MathF.PI / 180f);
            float minCos = MathF.Cos(halfAngleRad);
            float casterHeight = sim.UnitHeight(caster);

            Unit best = null;
            float bestDistSq = float.PositiveInfinity;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                // Knife swings are basic attacks, even when offensive abilities can hit allies.
                if (!sim.AreHostile(caster, u)) continue;
                if (u.Kind == UnitKind.Ward)
                {
                    if (!u.IsAlive || u.IsHiddenByItem) continue;
                }
                else
                {
                    if (!sim.CanHitEnemy(caster, u, isDirect: true)) continue;
                }

                if (MathF.Abs(sim.UnitHeight(u) - casterHeight) > 180f) continue;

                var targetPos = sim.SeenPosition(caster, u);
                var delta = targetPos - caster.Position;
                float distSq = delta.LengthSquared();
                if (distSq > maxDistSq) continue;
                if (distSq >= 75f * 75f)
                {
                    float dist = MathF.Sqrt(distSq);
                    if (Vector2.Dot(dir, delta / dist) < minCos) continue;
                }

                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    best = u;
                }
            }
            return best;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (caster == null || !BillyTalents.HasFirstPerson(caster) || !caster.IsAlive)
            {
                if (HasJumpBhopSnapshotState) ClearJumpBhopState();
                ClearKnifeState();
                return;
            }

            if (KnifeAttackCooldown > 0f)
                KnifeAttackCooldown = MathF.Max(0f, KnifeAttackCooldown - dt);

            if (caster.Dash != null || caster.IsHiddenByItem)
            {
                if (HasJumpBhopSnapshotState) CancelTerrainJump(sim, caster);
                return;
            }

            if (JumpBuffer > 0f)
                JumpBuffer = MathF.Max(0f, JumpBuffer - dt);

            bool lockedOrDisabled = IsInFirstPersonLockedStance(caster) || caster.IsStunned || caster.HasActionBlocker;
            if (lockedOrDisabled)
            {
                JumpBuffer = 0f;
                BhopGraceRemaining = 0f;
                BhopSpeedBonus = 0f;
                if (IsAirborne)
                    StepJumpGravity(sim, caster, dt, allowBhopGraceOnLand: false);
                else if (JumpHeight > 0f)
                    ValidatePropStanding(sim, caster);
                return;
            }

            if (!IsAirborne && JumpBuffer > 0f && caster.Casting == null)
            {
                var nav = sim.Nav;
                if (nav?.IsLoaded == true)
                    ResolveSafeAnchor(nav, caster.Position, out _, out _);

                bool moving = caster.MoveTarget.HasValue;
                if (moving)
                {
                    if (BhopGraceRemaining > 0f)
                    {
                        float strafeFrac = Math.Clamp(JumpStrafeAccum / 0.45f, 0f, 1f);
                        float gainBase = KnifeEquipped
                            ? BillyTalents.FirstPersonKnifeBhopGainPerHop
                            : BillyTalents.FirstPersonBhopGainPerHop;
                        float strafeGain = KnifeEquipped
                            ? BillyTalents.FirstPersonKnifeBhopStrafeBonus
                            : BillyTalents.FirstPersonBhopStrafeBonus;
                        float maxBonus = KnifeEquipped
                            ? BillyTalents.FirstPersonKnifeBhopMaxBonus
                            : BillyTalents.FirstPersonBhopMaxBonus;
                        float gain = gainBase + strafeGain * strafeFrac;
                        BhopSpeedBonus = MathF.Min(maxBonus, BhopSpeedBonus + gain);
                    }
                    else
                    {
                        BhopSpeedBonus = MathF.Max(BhopSpeedBonus, BillyTalents.FirstPersonBhopStartBonus);
                    }

                    if (Simulation.TryDirection(caster.Position, caster.MoveTarget.Value, out var moveDir, out _))
                        airCarryVel = moveDir * caster.CurrentMoveSpeed;
                }
                else
                {
                    BhopSpeedBonus = 0f;
                    airCarryVel = Vector2.Zero;
                }

                IsAirborne = true;
                JumpVelocity = BillyTalents.FirstPersonJumpVelocity;
                JumpHeight = MathF.Max(JumpHeight, 0.01f);
                JumpBuffer = 0f;
                BhopGraceRemaining = 0f;
                JumpWasMoving = moving;
                JumpStrafeAccum = 0f;
                PrevAirFacing = caster.Facing.LengthSquared() > 1e-6f ? Vector2.Normalize(caster.Facing) : Vector2.UnitX;

                int idx = caster.abilities.IndexOf(this);
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position, secondaryId: CueJump);
            }

            if (IsAirborne)
            {
                if (caster.MoveTarget.HasValue)
                {
                    JumpWasMoving = true;
                    var curFace = caster.Facing.LengthSquared() > 1e-6f ? Vector2.Normalize(caster.Facing) : PrevAirFacing;
                    float dot = Math.Clamp(Vector2.Dot(PrevAirFacing, curFace), -1f, 1f);
                    float ang = MathF.Acos(dot);
                    if (ang > 0.004f && ang < 0.7f)
                        JumpStrafeAccum = MathF.Min(3f, JumpStrafeAccum + ang);
                    PrevAirFacing = curFace;
                }
                StepJumpGravity(sim, caster, dt, allowBhopGraceOnLand: true);
            }
            else
            {
                if (JumpHeight > 0f)
                    ValidatePropStanding(sim, caster);

                if (!caster.MoveTarget.HasValue)
                {
                    BhopGraceRemaining = 0f;
                    if (BhopSpeedBonus > 0f)
                        BhopSpeedBonus = MathF.Max(0f, BhopSpeedBonus - BillyTalents.FirstPersonBhopDecayRate * 2.5f * dt);
                }
                else if (BhopGraceRemaining > 0f)
                {
                    BhopGraceRemaining = MathF.Max(0f, BhopGraceRemaining - dt);
                }
                else if (BhopSpeedBonus > 0f)
                {
                    BhopSpeedBonus = MathF.Max(0f, BhopSpeedBonus - BillyTalents.FirstPersonBhopDecayRate * dt);
                }
            }
        }

        void ValidatePropStanding(Simulation sim, Unit caster)
        {
            var nav = sim?.Nav;
            if (nav == null || !nav.IsLoaded)
            {
                JumpHeight = 0f;
                return;
            }
            ResolveSafeAnchor(nav, caster.Position, out byte zone, out ushort component);
            float groundHere = nav.GroundHeight(caster.Position.X, caster.Position.Y);
            float feetZ = groundHere + JumpHeight;

            if (!nav.TrySampleJumpPoint(caster.Position, feetZ, BillyTalents.FirstPersonPropWalkStepUp, zone, component, out _))
            {
                if (nav.TryDepenetrateJumpPoint(caster.Position, feetZ, BillyTalents.FirstPersonPropWalkStepUp, zone, component, out var pushed))
                {
                    caster.Position = pushed;
                    groundHere = nav.GroundHeight(pushed.X, pushed.Y);
                }
                else
                {
                    SettleToSafeGround(sim, caster, nav, preferForward: false);
                    return;
                }
            }

            var support = nav.SampleJumpSupportAt(caster.Position, feetZ, 2f, zone, component);
            if (!support.HasSupport)
            {
                IsAirborne = true;
                JumpVelocity = 0f;
                JumpHeight = MathF.Max(0.001f, feetZ - groundHere);
                return;
            }
            if (support.HasWalkableGround && !support.HasStandableProp && support.SupportZ <= groundHere + 0.5f)
            {
                if (feetZ > groundHere + 1f)
                {
                    IsAirborne = true;
                    JumpVelocity = 0f;
                    JumpHeight = MathF.Max(0.001f, feetZ - groundHere);
                }
                else
                {
                    JumpHeight = 0f;
                    safeGroundPos = caster.Position;
                }
            }
            else if (feetZ > support.SupportZ + 1f)
            {
                IsAirborne = true;
                JumpVelocity = 0f;
                JumpHeight = MathF.Max(0.001f, feetZ - groundHere);
            }
            else
            {
                JumpHeight = MathF.Max(0f, support.SupportZ - groundHere);
            }
        }

        void StepJumpGravity(Simulation sim, Unit caster, float dt, bool allowBhopGraceOnLand)
        {
            var nav = sim.Nav;
            bool navLoaded = nav != null && nav.IsLoaded;
            byte zone = MapNavGrid.ZoneArena;
            ushort component = 1;
            if (navLoaded)
                ResolveSafeAnchor(nav, caster.Position, out zone, out component);

            float groundBefore = navLoaded ? nav.GroundHeight(caster.Position.X, caster.Position.Y) : 0f;
            float prevFeetZ = groundBefore + JumpHeight;
            JumpVelocity -= BillyTalents.FirstPersonJumpGravity * dt;
            float feetZ = prevFeetZ + JumpVelocity * dt;

            if (!navLoaded)
            {
                if (feetZ <= 0f)
                {
                    JumpHeight = 0f;
                    JumpVelocity = 0f;
                    IsAirborne = false;
                    airCarryVel = Vector2.Zero;
                    sim.SettleUnit(caster);
                    if (allowBhopGraceOnLand && JumpWasMoving)
                        BhopGraceRemaining = BillyTalents.FirstPersonBhopWindow;
                    else
                    {
                        BhopGraceRemaining = 0f;
                        BhopSpeedBonus = 0f;
                    }
                }
                else
                {
                    JumpHeight = feetZ;
                }
                return;
            }

            // When descending past a cliff wall or higher prop edge, smoothly slide the hull outward off the
            // vertical wall face so Billy never sinks inside a wall's WallMargin and gets trapped on touchdown.
            if (JumpVelocity < 0f
                && !nav.TrySampleJumpPoint(caster.Position, feetZ, 0f, zone, component, out _)
                && nav.TryDepenetrateJumpPoint(caster.Position, feetZ, 0f, zone, component, out var clearedPos))
            {
                caster.Position = clearedPos;
            }

            // If Billy is over a bare cliff drop with no active WASD movement, gently glide him forward off
            // the non-standable gap so he lands cleanly on lower playable ground instead of halting over the ledge.
            bool noHorizontalDrive = !caster.MoveTarget.HasValue || !allowBhopGraceOnLand || caster.Casting != null;
            if (noHorizontalDrive)
            {
                var curSupport = nav.SampleJumpSupportAt(caster.Position, prevFeetZ, 0.5f, zone, component);
                if (!curSupport.HasSupport)
                    StepBareCliffCarry(nav, caster, dt, prevFeetZ, zone, component);
            }

            float groundHere = nav.GroundHeight(caster.Position.X, caster.Position.Y);
            if (JumpVelocity <= 0f)
            {
                // Anti-tunnel sweep across this tick's downward travel so fast falls never skip thin prop tops.
                float sweepUp = MathF.Max(0.5f, prevFeetZ - feetZ + 0.5f);
                var landSupport = nav.SampleJumpSupportAt(caster.Position, feetZ, sweepUp, zone, component);

                if (landSupport.HasStandableProp && landSupport.SupportZ > groundHere + 0.5f
                    && feetZ <= landSupport.SupportZ + 0.01f)
                {
                    LandOnSurface(caster, groundHere, landSupport, allowBhopGraceOnLand);
                    return;
                }
                if (feetZ <= groundHere + 0.01f)
                {
                    if (landSupport.HasWalkableGround)
                    {
                        LandOnSurface(caster, groundHere, landSupport, allowBhopGraceOnLand);
                        sim.SettleUnit(caster);
                    }
                    else
                    {
                        SettleToSafeGround(sim, caster, nav, preferForward: true);
                        if (allowBhopGraceOnLand && JumpWasMoving)
                            BhopGraceRemaining = BillyTalents.FirstPersonBhopWindow;
                        else
                        {
                            BhopGraceRemaining = 0f;
                            BhopSpeedBonus = 0f;
                        }
                    }
                    return;
                }
            }

            JumpHeight = MathF.Max(0.001f, feetZ - groundHere);
        }

        void StepBareCliffCarry(MapNavGrid nav, Unit caster, float dt, float feetZ, byte zone, ushort component)
        {
            Vector2 dir;
            float speed;
            if (airCarryVel.LengthSquared() > 100f)
            {
                speed = airCarryVel.Length();
                dir = airCarryVel / speed;
            }
            else
            {
                var nearest = component != 0
                    ? nav.NearestFreeInComponent(caster.Position, component, zone)
                    : nav.NearestFree(caster.Position, zone);
                if (!Simulation.TryDirection(caster.Position, nearest, out dir, out _)) return;
                speed = MathF.Max(220f, caster.CurrentMoveSpeed);
            }

            float step = speed * dt;
            var cand = caster.Position + dir * step;
            if (nav.TryTraceJumpSegment(caster.Position, cand, feetZ, BillyTalents.FirstPersonJumpStepUp, zone, component, out _))
            {
                caster.Position = cand;
            }
            else if (TrySlideJumpStep(nav, caster.Position, dir, step, feetZ, BillyTalents.FirstPersonJumpStepUp, zone, component, out var slid, out _))
            {
                caster.Position = slid;
            }
        }
    }
}
