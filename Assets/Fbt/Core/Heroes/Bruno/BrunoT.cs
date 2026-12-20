using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum BrunoTPhase : byte
    {
        None = 0,
        SlamWindup = 1,
        SlamDrop = 2,
    }

    /// <summary>
    /// Normal dispellable stun hold while Sticky Fingers leaps above an airborne enemy and slams them straight into the ground (Bruno T).
    /// Respects all non-combo interrupt-safety rules: dispellable by basic/strong debuff dispels and released cleanly on displace/interrupt.
    /// </summary>
    public sealed class BrunoSlamHoldModifier : Modifier
    {
        public override bool Stuns => true;
        public override bool BlocksActions => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;
        internal override bool RemovedOnDisplace(Ability source) => !(source is BrunoT);

        public static BrunoSlamHoldModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is BrunoSlamHoldModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }

        internal override void OnDispelled(Simulation sim, Unit target)
        {
            if (sim != null && target != null && target.IsAlive)
            {
                var settled = sim.Nav != null && sim.Nav.IsLoaded
                    ? sim.FindClearSpace(target, sim.SettleOnNav(target.Position))
                    : sim.FindClearSpace(target, target.Position);
                target.Position = settled;
            }
        }
    }

    /// <summary>
    /// Bruno Bucciarati T — Zipper Slam:
    /// Castable whenever an enemy within radius is airborne (knocked up by Bruno or any other logical launch/juggle).
    /// Automatically locks onto the nearest airborne enemy in range: Sticky Fingers strikes from above and drives
    /// them straight into the ground on the same spot, dealing magical damage and stunning them.
    /// Each cast grants 1 permanent round stack (resets at round start); at 3 stacks T is replaced by Arrivederci.
    /// </summary>
    public sealed class BrunoT : Ability
    {
        public const string Name = "bruno_t";

        public const int CueSlamStart = 1;
        public const int CueSlamStrike = 2;
        public const int CueSlamImpact = 3;

        /// <summary>Minimum KnockbackState arc peak height (game units) that counts as a real knockup rather than a low ground skid.</summary>
        public const float MinAirborneKnockupHeight = 60f;
        const float MinVerticalModifierHeight = 20f;
        const float MinStunnedUnitHeight = 40f;

        public int CombatLevel { get; set; } = 2;
        public float CastRadius { get; set; } = 550f;
        public float SlamWindup { get; set; } = 0.16f;
        public float SlamDropDuration { get; set; } = 0.12f;
        public float SlamDamageMultiplier { get; set; } = 2.20f;
        public float SlamStunDuration { get; set; } = 0.70f;
        public int MaxStacks { get; set; } = 3;

        public BrunoTArrivederci ArrivederciForm { get; internal set; }

        public int Stacks { get; internal set; }
        public BrunoTPhase Phase { get; internal set; }
        public int VictimId { get; internal set; } = -1;
        public int PendingTargetId { get; internal set; } = -1;
        public float PhaseElapsed { get; internal set; }
        public float StartHeight { get; internal set; }
        public Vector2 SlamSpot { get; internal set; }

        public static BrunoT Of(Unit unit) => unit?.FindAbility<BrunoT>();

        public static BrunoT FromData()
        {
            var raw = HeroData.Ability(Name);
            var v = Kv1.Block(raw, "AbilityValues");
            float F(string key, float def) => Kv1.Float(v, key, def);
            return new BrunoT
            {
                CombatLevel = Math.Clamp((int)Kv1.Float(raw, "CombatLevel", F("combat_level", 2f)), 0, 5),
                CastTime = Math.Max(0f, F("custom_cast_time", 0f)),
                Cooldown = Math.Max(0.5f, F("custom_cooldown", 3.0f)),
                CastRadius = Math.Max(150f, F("cast_radius", 550f)),
                SlamWindup = Math.Clamp(F("slam_windup", 0.16f), 0.05f, 0.60f),
                SlamDropDuration = Math.Clamp(F("slam_drop_duration", 0.12f), 0.05f, 0.50f),
                SlamDamageMultiplier = Math.Max(0f, F("slam_damage_multiplier", 2.20f)),
                SlamStunDuration = Math.Max(0f, F("slam_stun_duration", 0.70f)),
                MaxStacks = Math.Clamp((int)F("max_stacks", 3f), 1, 10),
            };
        }

        public float EffectiveCastRadius(Unit caster) =>
            CastRadius + (BrunoTalents.HasRelentlessAri(caster) ? BrunoTalents.RelentlessAriTSearchRadiusBonus : 0f);

        public float EffectiveSlamDamageMultiplier(Unit caster) =>
            SlamDamageMultiplier + (BrunoTalents.HasRelentlessAri(caster) ? BrunoTalents.RelentlessAriTDamageAgiBonus : 0f);

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => CastRadius;
        public override float RangeHintFor(Unit caster) => EffectiveCastRadius(caster);
        public override bool TryGetRangeOrigin(Simulation sim, Unit caster, out Vector2 origin)
        {
            if (caster == null) { origin = default; return false; }
            origin = SearchOrigin(sim, caster);
            return true;
        }
        internal override bool WouldThreatenProtectedUnit(Simulation sim, Unit caster, CastTarget target, Unit protectedUnit)
        {
            if (sim == null || caster == null || protectedUnit == null || !protectedUnit.IsAlive) return false;
            float r = EffectiveCastRadius(caster) + Simulation.HullRadius;
            return Vector2.DistanceSquared(SearchOrigin(sim, caster), protectedUnit.Position) <= r * r;
        }
        public override bool AimOnHudClick => false;
        internal override bool HasActiveForm => ArrivederciForm != null;
        internal override bool AffectsUnitHeight => true;
        public override (int current, int max) SlotCounter(Unit caster) => (Stacks, MaxStacks);

        protected internal override Ability ActiveForm(Simulation sim, Unit caster)
        {
            if (ArrivederciForm != null && ArrivederciForm.Phase != BrunoArrivederciPhase.None)
                return ArrivederciForm;
            if (Phase != BrunoTPhase.None)
                return this;
            if (ArrivederciForm != null && Stacks >= MaxStacks)
                return ArrivederciForm;
            return this;
        }

        internal override bool BlocksActions(Unit caster) => Phase != BrunoTPhase.None;

        internal override bool BlocksOrder(Unit caster, Order order) =>
            Phase != BrunoTPhase.None && order.Kind != OrderKind.Aim;

        internal override bool BlocksTargetKnockback(Unit owner, Unit target) =>
            Phase != BrunoTPhase.None && target != null && target.Id == VictimId;

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit)
        {
            if (Phase == BrunoTPhase.None || unit == null || unit.Id != VictimId) return 0f;
            if (Phase == BrunoTPhase.SlamWindup)
                return StartHeight;
            float p = Math.Clamp(PhaseElapsed / Math.Max(0.04f, SlamDropDuration), 0f, 1f);
            return StartHeight * Math.Max(0f, 1f - p * p);
        }

        /// <summary>True when <paramref name="target"/> is currently knocked up / airborne in a logical punishable launch state.</summary>
        public static bool IsAirborneTarget(Simulation sim, Unit target)
        {
            if (sim == null || target == null || !target.IsAlive) return false;

            if (target.Knockback is KnockbackState kb
                && kb.Height >= MinAirborneKnockupHeight
                && kb.Duration > 1e-4f
                && kb.Elapsed < kb.Duration - 1e-4f
                && kb.ClockOwnerId != target.Id)
            {
                return true;
            }

            for (int i = 0; i < target.modifiers.Count; i++)
            {
                if (target.modifiers[i].VerticalOffset >= MinVerticalModifierHeight)
                    return true;
            }

            if ((target.IsStunned || target.IsRooted) && sim.UnitHeight(target) >= MinStunnedUnitHeight)
                return true;

            return false;
        }

        /// <summary>
        /// Center of Bruno T / Arrivederci airborne-target search: Sticky Fingers while active and not returning,
        /// falling back to Bruno when the Stand is recalled or flying back.
        /// </summary>
        public static Vector2 SearchOrigin(Simulation sim, Unit caster)
        {
            if (caster == null) return default;
            var standCtrl = BrunoStandController.Of(caster);
            var stand = standCtrl?.GetActiveStand(sim);
            if (stand != null && !standCtrl.Returning)
                return stand.Position;
            return caster.Position;
        }

        /// <summary>Interrupt-safe filter checking whether <paramref name="target"/> is an eligible airborne target for Bruno T / Arrivederci.</summary>
        public static bool IsValidAirborneVictim(Simulation sim, Unit caster, Unit target, int combatLevel)
        {
            if (sim == null || caster == null || target == null) return false;
            if (target.Kind != UnitKind.Hero && target.Kind != UnitKind.Master) return false;
            if (!sim.CanHitEnemy(caster, target, isDirect: true)) return false;
            if (!sim.IsVisibleTo(target, caster)) return false;
            if (target.IsComboProtected || target.IsComboAnchored || target.IsAnchored || target.IsProtected || target.IsHiddenFromMap)
                return false;
            if (target.Casting != null && target.Casting.IsCombo)
                return false;
            if (Simulation.IgnoresActiveStun(target) || ReactionCharmModifier.IsStunGuarded(target))
                return false;
            if (sim.IsKnockbackBlocked(target, caster))
                return false;
            if (target.Dash != null)
            {
                var d = target.Dash;
                if (d.AbilityIndex >= 0 && d.AbilityIndex < target.abilities.Count)
                {
                    var dashAb = target.abilities[d.AbilityIndex];
                    if (dashAb.IsCombo || dashAb.IgnoresStunDuringDash(target, d) || dashAb.DeflectsClashingAttacks(target, d))
                        return false;
                }
                if (d.Params.Level > combatLevel)
                    return false;
            }
            return IsAirborneTarget(sim, target);
        }

        /// <summary>Finds the nearest eligible airborne enemy within <paramref name="radius"/> of Sticky Fingers (or Bruno when recalled), preferring Heroes over Masters.</summary>
        public static Unit FindNearestAirborneEnemy(Simulation sim, Unit caster, float radius, int combatLevel)
        {
            if (sim == null || caster == null || !caster.IsAlive) return null;
            var origin = SearchOrigin(sim, caster);
            float r2 = radius * radius;
            Unit best = null;
            bool bestIsHero = false;
            float bestDistSq = float.PositiveInfinity;

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!IsValidAirborneVictim(sim, caster, u, combatLevel)) continue;
                float dSq = Vector2.DistanceSquared(origin, u.Position);
                if (dSq > r2) continue;

                bool isHero = u.Kind == UnitKind.Hero;
                if (best == null || (isHero && !bestIsHero) || (isHero == bestIsHero && dSq < bestDistSq))
                {
                    best = u;
                    bestIsHero = isHero;
                    bestDistSq = dSq;
                }
            }
            return best;
        }

        protected internal override bool CanCast(Simulation sim, Unit caster)
        {
            if (Phase != BrunoTPhase.None) return false;
            if (ArrivederciForm != null && ArrivederciForm.Phase != BrunoArrivederciPhase.None) return false;
            var q = BrunoQ.Of(caster);
            if (q != null && q.Phase != BrunoQPhase.None) return false;
            var r = BrunoR.Of(caster);
            if (r != null && r.Phase != BrunoRPhase.None) return false;
            var d = BrunoD.Of(caster);
            if (d != null && d.Phase != BrunoZipperPhase.None && d.Phase != BrunoZipperPhase.Approaching) return false;
            var w = BrunoW.Of(caster);
            if (w != null && w.Phase != BrunoWPhase.None && w.Phase != BrunoWPhase.Approaching) return false;
            if (BrunoE.Of(caster)?.IsDashing == true) return false;
            if (BrunoStandBarrier.IsHolding(caster)) return false;
            if (BrunoCombo.Of(caster)?.IsControllingStand == true) return false;
            var standCtrl = BrunoStandController.Of(caster);
            if (standCtrl != null && standCtrl.IsStandStunned(sim)) return false;
            return FindNearestAirborneEnemy(sim, caster, EffectiveCastRadius(caster), EffectiveCombatLevel(caster)) != null;
        }

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target)
        {
            var standCtrl = BrunoStandController.Of(caster);
            if (standCtrl != null && standCtrl.IsStandStunned(sim)) return false;
            return ResolveExecutionTarget(sim, caster) != null;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var victim = FindNearestAirborneEnemy(sim, caster, EffectiveCastRadius(caster), EffectiveCombatLevel(caster));
            PendingTargetId = victim != null ? victim.Id : -1;
            if (victim == null) return;

            var dir = Simulation.SafeDirection(caster.Position, victim.Position, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            caster.MoveTarget = null;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var victim = ResolveExecutionTarget(sim, caster);
            PendingTargetId = -1;
            if (victim == null)
            {
                CooldownRemaining = 0f;
                return;
            }

            var dir = Simulation.SafeDirection(caster.Position, victim.Position, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);

            int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            float rawDmg = caster.Agility * EffectiveSlamDamageMultiplier(caster);
            var seen = sim.SeenPosition(caster, victim);
            var def = sim.ResolveDefense(victim, lvl, dir, caster.Position,
                canParry: false, out _, seen,
                blockedDamage: sim.EstimateHitDamage(caster, victim, rawDmg, magical: true),
                attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                return;

            // Each successful press of T grants 1 round stack (replaces T with Arrivederci at MaxStacks = 3).
            if (Stacks < MaxStacks)
                Stacks++;

            float currentH = sim.UnitHeight(victim);
            StartHeight = Math.Clamp(currentH > 10f ? currentH : 180f, 110f, 480f);
            SlamSpot = sim.Nav != null && sim.Nav.IsLoaded
                ? sim.SettleOnNav(victim.Position)
                : victim.Position;

            if (sim.IsAuthority)
            {
                sim.DisplaceUnit(victim, this);
                victim.Position = SlamSpot;
                victim.MoveTarget = null;
                victim.Knockback = null;
                victim.AttackWardId = -1;
                victim.AttackSwingRemaining = 0f;
                float holdDur = SlamWindup + SlamDropDuration + 0.14f;
                sim.ApplyModifier<BrunoSlamHoldModifier>(victim, caster, holdDur, isDirect: true);
            }
            else
            {
                victim.MoveTarget = null;
                victim.Knockback = null;
            }

            VictimId = victim.Id;
            Phase = BrunoTPhase.SlamWindup;
            PhaseElapsed = 0f;

            var standCtrl = BrunoStandController.Of(caster);
            if (standCtrl != null)
            {
                float slamHold = SlamWindup + SlamDropDuration + 0.30f;
                standCtrl.LeashGraceRemaining = Math.Max(standCtrl.LeashGraceRemaining, slamHold + 0.12f);
                var standSpot = ComputeStandSlamSpot(sim, caster, standCtrl, SlamSpot);
                var standFace = Simulation.SafeDirection(standSpot, SlamSpot, dir, out _);
                float totalDur = SlamWindup + SlamDropDuration + 0.34f;
                var stand = standCtrl.SummonOrCommandStand(sim, caster, standSpot, standFace,
                    BrunoStandAction.OverheadSlam, actionDuration: totalDur, holdDuration: slamHold, respectLeash: false);
                if (stand != null && !Simulation.IsEffectivelyStunned(stand))
                {
                    stand.Position = standSpot;
                    for (int h = 0; h < stand.history.Length; h++) stand.history[h] = standSpot;
                    stand.LastTeleportTick = sim.Tick;
                }
            }

            EmitCue(sim, caster, CueSlamStart, SlamSpot, victim.Id);
        }

        Unit ResolveExecutionTarget(Simulation sim, Unit caster)
        {
            int lvl = EffectiveCombatLevel(caster);
            float radius = EffectiveCastRadius(caster);
            if (PendingTargetId >= 0)
            {
                var pending = sim.GetUnit(PendingTargetId);
                var origin = SearchOrigin(sim, caster);
                if (pending != null
                    && Vector2.DistanceSquared(origin, pending.Position) <= (radius + 160f) * (radius + 160f)
                    && IsValidAirborneVictim(sim, caster, pending, lvl))
                    return pending;
            }
            return FindNearestAirborneEnemy(sim, caster, radius + 100f, lvl);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (Phase == BrunoTPhase.None) return;

            if (caster == null || !caster.IsAlive || caster.IsHiddenFromMap || Simulation.IsEffectivelyStunned(caster))
            {
                AbortSlam(sim, caster, settleVictim: true);
                return;
            }

            var standCtrl = BrunoStandController.Of(caster);
            var stand = standCtrl?.GetActiveStand(sim);
            bool standBroken = stand != null && (Simulation.IsEffectivelyStunned(stand) || stand.Knockback != null);

            var victim = VictimId >= 0 ? sim.GetUnit(VictimId) : null;
            bool victimValid = victim != null && victim.IsAlive
                && !victim.IsProtected && !victim.IsComboProtected && !victim.IsAnchored
                && (!sim.IsAuthority || BrunoSlamHoldModifier.Of(victim, caster) != null);

            if (standBroken || !victimValid)
            {
                AbortSlam(sim, caster, settleVictim: true);
                return;
            }

            victim.Position = SlamSpot;
            victim.MoveTarget = null;
            victim.Knockback = null;

            if (stand != null && standCtrl != null)
            {
                standCtrl.AnchorOverrideRemaining = Math.Max(standCtrl.AnchorOverrideRemaining, 0.16f);
                standCtrl.ActiveRemaining = Math.Max(standCtrl.ActiveRemaining, 1.0f);
            }

            PhaseElapsed += dt;

            if (Phase == BrunoTPhase.SlamWindup)
            {
                if (PhaseElapsed >= SlamWindup)
                {
                    Phase = BrunoTPhase.SlamDrop;
                    PhaseElapsed = 0f;
                    EmitCue(sim, caster, CueSlamStrike, SlamSpot, victim.Id);
                }
                return;
            }

            if (Phase == BrunoTPhase.SlamDrop && PhaseElapsed >= SlamDropDuration)
            {
                CompleteSlamImpact(sim, caster, victim);
            }
        }

        void CompleteSlamImpact(Simulation sim, Unit caster, Unit victim)
        {
            RemoveHoldModifier(victim, caster);
            if (sim.IsAuthority && victim.IsAlive)
            {
                var settled = sim.Nav != null && sim.Nav.IsLoaded
                    ? sim.FindClearSpace(victim, sim.SettleOnNav(SlamSpot))
                    : sim.FindClearSpace(victim, SlamSpot);
                victim.Position = settled;
                victim.MoveTarget = null;
                victim.Knockback = null;

                float dmg = caster.Agility * EffectiveSlamDamageMultiplier(caster);
                float dealt = dmg > 0f ? sim.ApplyMagicalDamage(caster, victim, dmg, isDirect: true) : 0f;
                if (victim.IsAlive && (dmg <= 0f || !sim.WasHitCountered(caster, victim, dealt)))
                {
                    BrunoZipperMarkModifier.ApplyMarks(sim, caster, victim, 1);
                    if (SlamStunDuration > 0f && !Simulation.IgnoresActiveStun(victim) && !ReactionCharmModifier.IsStunGuarded(victim))
                        sim.ApplyModifier<StunModifier>(victim, caster, SlamStunDuration, isDirect: true);
                }
            }

            EmitCue(sim, caster, CueSlamImpact, SlamSpot, victim.Id);
            ClearActivePhase();
        }

        void AbortSlam(Simulation sim, Unit caster, bool settleVictim)
        {
            if (VictimId >= 0)
            {
                var victim = sim.GetUnit(VictimId);
                if (victim != null)
                {
                    RemoveHoldModifier(victim, caster);
                    if (settleVictim && sim.IsAuthority && victim.IsAlive)
                    {
                        var settled = sim.Nav != null && sim.Nav.IsLoaded
                            ? sim.FindClearSpace(victim, sim.SettleOnNav(victim.Position))
                            : sim.FindClearSpace(victim, victim.Position);
                        victim.Position = settled;
                    }
                }
            }
            if (sim != null && caster != null)
            {
                var standCtrl = BrunoStandController.Of(caster);
                if (standCtrl != null)
                {
                    var stand = standCtrl.GetActiveStand(sim);
                    var core = BrunoStandCore.Of(stand);
                    bool wasSlamAction = core != null && core.Action == BrunoStandAction.OverheadSlam;
                    if (wasSlamAction)
                        core.SetAction(BrunoStandAction.Idle, 0f, default);
                    if (Phase != BrunoTPhase.None || wasSlamAction)
                        standCtrl.AnchorOverrideRemaining = 0f;
                }
            }
            ClearActivePhase();
        }

        void ClearActivePhase()
        {
            Phase = BrunoTPhase.None;
            VictimId = -1;
            PendingTargetId = -1;
            PhaseElapsed = 0f;
            StartHeight = 0f;
        }

        static void RemoveHoldModifier(Unit victim, Unit caster)
        {
            if (victim == null) return;
            for (int i = victim.modifiers.Count - 1; i >= 0; i--)
                if (victim.modifiers[i] is BrunoSlamHoldModifier m && (caster == null || m.Caster == caster))
                    victim.modifiers.RemoveAt(i);
        }

        static Vector2 ComputeStandSlamSpot(Simulation sim, Unit caster, BrunoStandController ctrl, Vector2 slamSpot)
        {
            var stand = ctrl?.GetActiveStand(sim);
            var refPos = stand != null && !ctrl.Returning ? stand.Position : caster.Position;
            var toRef = Simulation.SafeDirection(slamSpot, refPos, -caster.Facing, out double dist);
            var desired = dist > 55.0 ? slamSpot + toRef * 52f : slamSpot;
            if (sim.Nav != null && sim.Nav.IsLoaded)
                desired = sim.ClampBlink(refPos, desired);
            return desired;
        }

        void EmitCue(Simulation sim, Unit caster, int cue, Vector2 pos, int victimId)
        {
            int idx = caster.abilities.IndexOf(this);
            if (idx < 0) return;
            int packed = (cue << 12) | (Math.Max(0, victimId) & 0xFFF);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: pos, secondaryId: packed);
        }

        public static void UnpackCue(int secondaryId, out int cue, out int victimId)
        {
            cue = (secondaryId >> 12) & 0x1F;
            victimId = secondaryId & 0xFFF;
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (Phase != BrunoTPhase.None) AbortSlam(sim, caster, settleVictim: true);
        }

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (Phase == BrunoTPhase.None || source == this) return;
            if (displaced == owner || (displaced != null && displaced.Id == VictimId))
                AbortSlam(sim, owner, settleVictim: true);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => AbortSlam(sim, caster, settleVictim: true);
        internal override void CancelActive(Simulation sim, Unit caster) => AbortSlam(sim, caster, settleVictim: true);

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            AbortSlam(sim, caster, settleVictim: false);
            Stacks = 0;
        }

        internal override bool HasSnapshotState =>
            Stacks > 0 || Phase != BrunoTPhase.None || VictimId >= 0 || PendingTargetId >= 0;

        internal override void ResetSnapshotState()
        {
            Stacks = 0;
            ClearActivePhase();
            SlamSpot = default;
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stacks);
            w.Write((byte)Phase);
            w.Write(VictimId);
            w.Write(PendingTargetId);
            if (Phase != BrunoTPhase.None)
            {
                w.Write(PhaseElapsed);
                w.Write(StartHeight);
                w.Write(SlamSpot.X);
                w.Write(SlamSpot.Y);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte stacks = r.ReadByte();
            byte phase = r.ReadByte();
            int vid = r.ReadInt32();
            int pid = r.ReadInt32();
            if (stacks > MaxStacks || phase > (byte)BrunoTPhase.SlamDrop
                || vid < -1 || vid >= sim.Units.Count
                || pid < -1 || pid >= sim.Units.Count)
                throw new InvalidDataException("Bad BrunoT state.");

            float elapsed = 0f, startH = 0f;
            Vector2 spot = default;
            if (phase != (byte)BrunoTPhase.None)
            {
                elapsed = r.ReadSingle();
                startH = r.ReadSingle();
                float sx = r.ReadSingle(), sy = r.ReadSingle();
                if (!(elapsed >= 0f && elapsed <= 10f)
                    || !(startH >= 0f && startH <= 1500f)
                    || !float.IsFinite(sx) || !float.IsFinite(sy))
                    throw new InvalidDataException("Bad BrunoT active state.");
                spot = new Vector2(sx, sy);
            }

            Stacks = stacks;
            Phase = (BrunoTPhase)phase;
            VictimId = vid;
            PendingTargetId = pid;
            PhaseElapsed = elapsed;
            StartHeight = startH;
            SlamSpot = spot;
        }
    }
}
