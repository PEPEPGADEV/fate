using System;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class BillyD
    {
        // Red 1 (First-person) network-synced jump, bunny-hop, and melee knife state
        public float JumpHeight { get; private set; }
        public float JumpVelocity { get; private set; }
        public float JumpBuffer { get; private set; }
        public float BhopSpeedBonus { get; private set; }
        public float BhopGraceRemaining { get; private set; }
        public bool JumpWasMoving { get; private set; }
        public float JumpStrafeAccum { get; private set; }
        public Vector2 PrevAirFacing { get; private set; } = Vector2.UnitX;
        public bool KnifeEquipped { get; private set; }
        public float KnifeAttackCooldown { get; private set; }

        bool HasJumpBhopSnapshotState =>
            JumpHeight > 0f || JumpVelocity != 0f || JumpBuffer > 0f
            || BhopSpeedBonus > 0f || BhopGraceRemaining > 0f
            || JumpWasMoving || JumpStrafeAccum > 0f;

        static bool IsInFirstPersonLockedStance(Unit caster) =>
            BillyCombo.Of(caster)?.Active == true
            || (BillyR.Of(caster)?.Stage ?? HighnoonStage.None) != HighnoonStage.None
            || (BillyT.Of(caster)?.Stage ?? ThundererStage.None) != ThundererStage.None;

        bool IFirstPersonModeAbility.IsFirstPersonModeActive(Unit caster) => BillyTalents.HasFirstPerson(caster);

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
                ClearJumpBhopState();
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
            JumpHeight = 0f;
            JumpVelocity = 0f;
            JumpBuffer = 0f;
            BhopSpeedBonus = 0f;
            BhopGraceRemaining = 0f;
            JumpWasMoving = false;
            JumpStrafeAccum = 0f;
            PrevAirFacing = Vector2.UnitX;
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

        internal void SyncFirstPersonTalent(Unit caster, int unlockedNodeIndex)
        {
            if (BillyTalents.HasFirstPerson(caster))
            {
                Armed = true;
            }
            else
            {
                ClearJumpBhopState();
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
                if (u.Kind == UnitKind.Ward)
                {
                    if (!u.IsAlive || u.Team == caster.Team || u.IsHiddenByItem) continue;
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

            bool forcedStance = caster.Dash != null || caster.IsHiddenByItem || IsInFirstPersonLockedStance(caster);
            if (forcedStance)
            {
                if (HasJumpBhopSnapshotState) ClearJumpBhopState();
                return;
            }

            if (JumpBuffer > 0f)
                JumpBuffer = MathF.Max(0f, JumpBuffer - dt);

            if (caster.IsStunned || caster.HasActionBlocker)
            {
                JumpBuffer = 0f;
                BhopGraceRemaining = 0f;
                BhopSpeedBonus = 0f;
                if (JumpHeight > 0f || JumpVelocity > 0f)
                    StepJumpGravity(sim, caster, dt, allowBhopGraceOnLand: false);
                return;
            }

            if (JumpHeight <= 0f && JumpBuffer > 0f && caster.Casting == null)
            {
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
                }
                else
                {
                    BhopSpeedBonus = 0f;
                }

                JumpVelocity = BillyTalents.FirstPersonJumpVelocity;
                JumpHeight = 0.01f;
                JumpBuffer = 0f;
                BhopGraceRemaining = 0f;
                JumpWasMoving = moving;
                JumpStrafeAccum = 0f;
                PrevAirFacing = caster.Facing.LengthSquared() > 1e-6f ? Vector2.Normalize(caster.Facing) : Vector2.UnitX;

                int idx = caster.abilities.IndexOf(this);
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position, secondaryId: CueJump);
            }

            if (JumpHeight > 0f || JumpVelocity > 0f)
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
            else if (!caster.MoveTarget.HasValue)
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

        void StepJumpGravity(Simulation sim, Unit caster, float dt, bool allowBhopGraceOnLand)
        {
            JumpVelocity -= BillyTalents.FirstPersonJumpGravity * dt;
            JumpHeight += JumpVelocity * dt;
            if (JumpHeight <= 0f)
            {
                JumpHeight = 0f;
                JumpVelocity = 0f;
                sim.SettleUnit(caster);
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
        }
    }
}
