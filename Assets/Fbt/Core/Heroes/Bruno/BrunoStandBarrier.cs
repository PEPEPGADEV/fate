using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Active barrier modifier carried by Bruno while holding <see cref="BrunoStandBarrier"/> (D).
    /// Exposes the live charge pool to <see cref="Unit.Barrier"/> and absorbs frontal 180-degree incoming damage
    /// (including LVL 2+ piercing attacks and frontal basic attacks) while letting rear/DoT hits bypass.
    /// </summary>
    public sealed class BrunoStandBarrierModifier : Modifier
    {
        public override bool InfiniteDuration => true;

        public override float BarrierAmount
        {
            get
            {
                var barrier = BrunoStandBarrier.Of(Parent);
                return barrier != null && barrier.BarrierActive ? barrier.CurrentCharge(Parent) : 0f;
            }
        }

        public override float BarrierMaxAmount
        {
            get
            {
                var barrier = BrunoStandBarrier.Of(Parent);
                return barrier != null && barrier.BarrierActive ? barrier.MaxBarrier(Parent) : 0f;
            }
        }

        internal override float BarrierAmountFor(Unit target, Unit source, bool isDamageOverTime, Vector2? attackTravel)
        {
            if (isDamageOverTime) return 0f;
            var barrier = BrunoStandBarrier.Of(Parent);
            if (barrier == null || !barrier.BarrierActive || !barrier.IsInsideFrontArc(Parent, source, attackTravel)) return 0f;
            return barrier.CurrentCharge(Parent);
        }

        internal override float AbsorbBarrier(float amount) =>
            AbsorbBarrier(null, amount, Parent, source: null, isDamageOverTime: false, attackTravel: null);

        internal override float AbsorbBarrier(Simulation sim, float amount, Unit target, Unit source, bool isDamageOverTime, Vector2? attackTravel)
        {
            var barrier = BrunoStandBarrier.Of(Parent);
            if (barrier == null || !barrier.BarrierActive) return 0f;
            return barrier.AbsorbFrontalDamage(sim, Parent, source, amount, isDamageOverTime, attackTravel);
        }

        internal override float RefundBarrier(float amount)
        {
            var barrier = BrunoStandBarrier.Of(Parent);
            if (barrier == null || !barrier.BarrierActive) return 0f;
            return barrier.RefundBarrierCharge(Parent, amount);
        }

        public static BrunoStandBarrierModifier Of(Unit unit)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is BrunoStandBarrierModifier m)
                    return m;
            return null;
        }
    }

    /// <summary>
    /// Bruno Bucciarati D — Sticky Fingers (Stand trait &amp; frontal 180-degree Stand Barrier):
    /// Summons Sticky Fingers directly in front of Bruno to project a 180-degree frontal barrier worth 25% of Bruno's Max HP.
    /// - No Defense LVL: all frontal incoming damage hits the barrier pool first (overflow hits Bruno's HP if the barrier shatters).
    /// - While the barrier is active and unbroken, Bruno has stun immunity against frontal non-combo attacks (rear attacks and
    ///   combos bypass stun immunity).
    /// - Rear (&gt; 90 deg) attacks bypass both damage absorption and stun immunity.
    /// - Not cancelled by Stand stun. While holding the barrier Bruno cannot move, attack, cast other skills, or use items;
    ///   press D again or Stop (S) to lower it. Slowly regenerates after 4.0 s without taking damage.
    /// </summary>
    public sealed class BrunoStandBarrier : Ability, ISameTickStunGuardAbility
    {
        public const string Name = "bruno_stand_barrier";
        public override bool IsDefensiveAbility(Unit caster) => true;

        public const int CueBarrierRaise = 1;
        public const int CueBarrierLower = 2;
        public const int CueBarrierHit = 3;
        public const int CueBarrierBreak = 4;
        public const int CueBarrierPierced = 5;

        const float DefenseDuration = 999f;

        public int DefenseLevel { get; set; } = 0;
        public float DefenseAngle { get; set; } = 180f;
        public float BarrierHpPercent { get; set; } = 25f;
        public float RegenDelay { get; set; } = 4.0f;
        public float RegenPercentPerSec { get; set; } = 6.0f;
        public float MinActivatePercent { get; set; } = 10f;
        public float BreakCooldown { get; set; } = 2.5f;
        public float StandGuardOffset { get; set; } = 92f;

        /// <summary>Current barrier charge as a fraction [0..1] of <see cref="MaxBarrier"/>.</summary>
        public float ChargeFraction { get; internal set; } = 1f;
        /// <summary>Seconds remaining before barrier regeneration can resume after taking any damage.</summary>
        public float RegenDelayRemaining { get; internal set; }
        public bool BarrierActive { get; internal set; }
        public bool BrokenLockout { get; internal set; }
        public Vector2 BarrierFacing { get; internal set; } = Vector2.UnitX;
        public long SeenDamageTick { get; internal set; } = -1;

        // Transient same-tick coordination (barrier hit cue throttle).
        long lastHitCueTick = -1;

        public static BrunoStandBarrier Of(Unit unit) => unit?.FindAbility<BrunoStandBarrier>();
        public static bool IsHolding(Unit unit) => Of(unit)?.BarrierActive == true;

        public static BrunoStandBarrier FromData()
        {
            var raw = HeroData.HasAbility(Name) ? HeroData.Ability(Name) : null;
            var values = raw != null ? Kv1.Block(raw, "AbilityValues") : null;
            float F(string key, float def) => values != null ? Kv1.Float(values, key, def) : def;
            return new BrunoStandBarrier
            {
                DefenseLevel = 0,
                CastTime = Math.Max(0f, F("custom_cast_time", 0f)),
                Cooldown = Math.Max(0f, F("custom_cooldown", 0.5f)),
                BreakCooldown = Math.Max(0.5f, F("break_cooldown", 2.5f)),
                BarrierHpPercent = Math.Clamp(F("barrier_hp_percent", 25f), 5f, 100f),
                DefenseAngle = Math.Clamp(F("defense_angle", 180f), 30f, 360f),
                RegenDelay = Math.Max(0.5f, F("regen_delay", 4.0f)),
                RegenPercentPerSec = Math.Clamp(F("regen_percent_per_sec", 6.0f), 0.5f, 50f),
                MinActivatePercent = Math.Clamp(F("min_activate_percent", 10f), 1f, 50f),
                StandGuardOffset = Math.Clamp(F("stand_guard_offset", 92f), 40f, 180f),
            };
        }

        public float EffectiveBarrierHpPercent(Unit owner) =>
            BarrierHpPercent + (BrunoTalents.HasSteadfastBarrier(owner) ? BrunoTalents.SteadfastBarrierHpPctBonus : 0f);

        public float EffectiveRegenPercentPerSec(Unit owner) =>
            RegenPercentPerSec + (BrunoTalents.HasSteadfastBarrier(owner) ? BrunoTalents.SteadfastBarrierRegenPctBonus : 0f);

        public float MaxBarrier(Unit owner) =>
            owner != null ? Math.Max(1f, owner.MaxHealth * (EffectiveBarrierHpPercent(owner) / 100f)) : 500f;

        public float CurrentCharge(Unit owner) =>
            Math.Clamp(ChargeFraction, 0f, 1f) * MaxBarrier(owner);

        public int EffectiveDefenseLevel(Unit caster) => 0;

        public override int BaseCombatLevel => 0;
        public override int EffectiveCombatLevel(Unit caster) => 0;

        bool ISameTickStunGuardAbility.BlocksSameTickStun(Simulation sim, Unit target, Modifier stun)
        {
            if (!BarrierActive || ChargeFraction <= 1e-4f || target == null) return false;
            if (sim != null && sim.IsComboStun(stun?.Caster, stun)) return false;
            return IsInsideFrontArc(target, stun?.Caster, sim?.activeDamageTravelDir);
        }
        public override DamageKind DamageKind => DamageKind.None;
        public override bool AimOnHudClick => true;
        public override bool AimOnHudClickFor(Unit caster) => !BarrierActive;
        public override bool IsInstantToggle => BarrierActive;
        public override bool CanBypassCooldown(Unit caster) => BarrierActive;
        internal override bool BlocksActions(Unit caster) => BarrierActive;
        internal override bool AllowsOrderBuffering(Unit caster) => !BarrierActive;
        internal override bool BypassesOrderBuffer => BarrierActive;

        public override bool CanUseInCurrentState(Simulation sim, Unit caster)
        {
            if (BarrierActive)
                return caster != null && caster.IsAlive && !Simulation.IsEffectivelyStunned(caster);
            return base.CanUseInCurrentState(sim, caster) && CanCast(sim, caster);
        }

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            remainingSeconds = 0f;
            if (!BarrierActive) return -1f;
            return Math.Clamp(ChargeFraction, 0f, 1f);
        }

        public override bool TryGetResourceBar(Unit caster, out ResourceBarState state)
        {
            if (caster != null && caster.IsAlive)
            {
                float max = MaxBarrier(caster);
                float cur = CurrentCharge(caster);
                float minUnlock = BrokenLockout ? max * (MinActivatePercent / 100f) : 0f;
                state = new ResourceBarState(ResourceBarStyle.Barrier, cur, 0f, max, t1: minUnlock);
                return true;
            }
            state = default;
            return false;
        }

        public bool CanActivateBarrier(Simulation sim, Unit caster)
        {
            if (caster == null || !caster.IsAlive || caster.IsHiddenFromMap || caster.IsHiddenByItem) return false;
            if (BarrierActive) return false;
            if (BrokenLockout || ChargeFraction <= 1e-4f) return false;
            var q = BrunoQ.Of(caster);
            if (q != null && q.Phase != BrunoQPhase.None) return false;
            var d = BrunoD.Of(caster);
            if (d != null && d.Phase != BrunoZipperPhase.None && d.Phase != BrunoZipperPhase.Approaching) return false;
            var w = BrunoW.Of(caster);
            if (w != null && w.Phase != BrunoWPhase.None && w.Phase != BrunoWPhase.Approaching) return false;
            var r = BrunoR.Of(caster);
            if (r != null && r.Phase != BrunoRPhase.None) return false;
            var t = BrunoT.Of(caster);
            if (t != null && t.Phase != BrunoTPhase.None) return false;
            var arr = BrunoTArrivederci.Of(caster);
            if (arr != null && arr.Phase != BrunoArrivederciPhase.None) return false;
            if (BrunoE.Of(caster)?.IsDashing == true) return false;
            if (BrunoCombo.Of(caster)?.IsControllingStand == true) return false;
            var standCtrl = BrunoStandController.Of(caster);
            if (standCtrl != null && standCtrl.IsStandStunned(sim)) return false;
            return true;
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            CanActivateBarrier(sim, caster);

        internal override bool BlocksOrder(Unit caster, Order order)
        {
            if (!BarrierActive) return false;
            if (order.Kind == OrderKind.Aim) return true;
            int myIndex = caster.abilities.IndexOf(this);
            return !(order.Kind == OrderKind.Cast && order.AbilityIndex == myIndex);
        }

        protected internal override bool TryInterceptOrder(Simulation sim, Unit caster, Order order)
        {
            if (!BarrierActive) return false;
            if (order.Kind == OrderKind.Stop)
            {
                EndBarrier(sim, caster, broken: false);
                return true;
            }
            int myIndex = caster.abilities.IndexOf(this);
            if (order.Kind == OrderKind.Cast && order.AbilityIndex == myIndex)
            {
                EndBarrier(sim, caster, broken: false);
                return true;
            }
            return false;
        }

        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster)
        {
            // Cooldown starts when the barrier is lowered or shattered, not on raise.
            CooldownRemaining = 0f;
        }

        public Vector2 ComputeGuardStandPosition(Simulation sim, Unit owner, Vector2 facing)
        {
            var fwd = Simulation.SafeForwardOr(facing, owner != null ? owner.Facing : Vector2.UnitX);
            if (owner == null) return default;
            var desired = owner.Position + fwd * StandGuardOffset;
            return sim != null && sim.Nav != null && sim.Nav.IsLoaded
                ? sim.ClampBlink(owner.Position, desired)
                : desired;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (!CanActivateBarrier(sim, caster)) return;

            var dir = Simulation.TryDirection(caster.Position, target.Point, out var aimDir, out _)
                ? aimDir
                : Simulation.SafeForward(caster);
            BarrierFacing = dir;
            Simulation.Face(caster, dir, instant: true);

            caster.MoveTarget = null;
            caster.AttackWardId = -1;
            caster.AttackSwingRemaining = 0f;
            caster.ClearPendingCast();
            caster.ClearPendingItem();
            caster.ClearBufferedOrders();

            BarrierActive = true;

            if (sim.IsAuthority && BrunoStandBarrierModifier.Of(caster) == null)
                sim.ApplyModifier<BrunoStandBarrierModifier>(caster, caster, DefenseDuration);

            var standCtrl = BrunoStandController.Of(caster);
            if (standCtrl != null)
            {
                var guardPos = ComputeGuardStandPosition(sim, caster, dir);
                standCtrl.SummonOrCommandStand(
                    sim, caster, guardPos, dir,
                    BrunoStandAction.Guard, actionDuration: 0.6f, holdDuration: 0.4f);
            }

            EmitCue(sim, caster, CueBarrierRaise, caster.Position);
        }

        internal void EndBarrier(Simulation sim, Unit owner, bool broken, bool pierced = false)
        {
            bool wasActive = BarrierActive;
            BarrierActive = false;

            if (owner != null)
            {
                for (int i = owner.modifiers.Count - 1; i >= 0; i--)
                    if (owner.modifiers[i] is BrunoStandBarrierModifier)
                        owner.modifiers.RemoveAt(i);

                var stand = BrunoStandController.Of(owner)?.GetActiveStand(sim);
                if (stand != null)
                {
                    var standCore = BrunoStandCore.Of(stand);
                    if (standCore != null && standCore.Action == BrunoStandAction.Guard)
                        standCore.SetAction(BrunoStandAction.Idle, 0f, default);
                }

                if (wasActive && sim != null)
                {
                    if (broken)
                    {
                        ChargeFraction = 0f;
                        BrokenLockout = true;
                        float breakCd = sim.Wtf ? 0f : BreakCooldown * owner.CooldownMultiplier;
                        CooldownRemaining = Math.Max(CooldownRemaining, breakCd);
                        EmitCue(sim, owner, CueBarrierBreak, owner.Position);
                    }
                    else
                    {
                        float relCd = sim.Wtf ? 0f : EffectiveCooldown(owner);
                        CooldownRemaining = Math.Max(CooldownRemaining, relCd);
                        EmitCue(sim, owner, pierced ? CueBarrierPierced : CueBarrierLower, owner.Position);
                    }
                }
            }
        }

        internal bool IsInsideFrontArc(Unit owner, Unit source, Vector2? attackTravel)
        {
            var fwd = Simulation.SafeForwardOr(BarrierFacing, owner != null ? owner.Facing : Vector2.UnitX);
            float cosHalf = MathF.Cos(DefenseAngle * MathF.PI / 360f) - 1e-4f;

            if (attackTravel.HasValue && attackTravel.Value.LengthSquared() > 1e-6f)
            {
                var tr = Vector2.Normalize(attackTravel.Value);
                return -Vector2.Dot(fwd, tr) >= cosHalf;
            }
            if (source != null && owner != null)
            {
                var toSource = source.Position - owner.Position;
                if (toSource.LengthSquared() > 1e-4f)
                    return Vector2.Dot(fwd, Vector2.Normalize(toSource)) >= cosHalf;
            }
            // No directional vector (point-blank / direct self-position hit): treat as frontal.
            return true;
        }

        internal float AbsorbFrontalDamage(Simulation sim, Unit owner, Unit source, float amount, bool isDamageOverTime, Vector2? attackTravel)
        {
            if (!BarrierActive || owner == null || !(amount > 0f)) return 0f;
            if (isDamageOverTime) return 0f;

            if (!IsInsideFrontArc(owner, source, attackTravel))
                return 0f;

            float max = MaxBarrier(owner);
            float cur = CurrentCharge(owner);
            if (cur <= 1e-4f) return 0f;

            float absorbed = Math.Min(cur, amount);
            ChargeFraction = Math.Max(0f, (cur - absorbed) / max);
            RegenDelayRemaining = RegenDelay;
            if (sim != null) SeenDamageTick = Math.Max(SeenDamageTick, sim.Tick);

            if (ChargeFraction <= 1e-4f)
            {
                ChargeFraction = 0f;
                BrokenLockout = true;
                if (sim != null)
                    EndBarrier(sim, owner, broken: true);
            }
            else if (sim != null && lastHitCueTick != sim.Tick)
            {
                lastHitCueTick = sim.Tick;
                EmitCue(sim, owner, CueBarrierHit, owner.Position + BarrierFacing * (StandGuardOffset * 0.65f));
            }
            return absorbed;
        }

        internal override float RefundBarrierCharge(Unit owner, float amount)
        {
            if (owner == null || !(amount > 0f)) return 0f;
            float max = MaxBarrier(owner);
            float cur = CurrentCharge(owner);
            float room = Math.Max(0f, max - cur);
            float refunded = Math.Min(room, amount);
            if (refunded > 1e-4f)
            {
                ChargeFraction = Math.Clamp((cur + refunded) / max, 0f, 1f);
                if (BrokenLockout && ChargeFraction > 1e-4f) BrokenLockout = false;
            }
            return refunded;
        }

        /// <summary>Restores a fraction of max Stand Barrier and clears regen delay after a clutch split-evade.</summary>
        internal void RestoreFromEvade(float fraction)
        {
            if (!(fraction > 0f)) return;
            ChargeFraction = Math.Clamp(ChargeFraction + fraction, 0f, 1f);
            RegenDelayRemaining = 0f;
            if (BrokenLockout && ChargeFraction >= MinActivatePercent / 100f - 1e-4f)
                BrokenLockout = false;
        }

        internal override void OnOwnerTookDamage(Simulation sim, Unit owner, Unit source, float dealtDamage)
        {
            if (dealtDamage > 1e-4f)
            {
                RegenDelayRemaining = RegenDelay;
                if (sim != null) SeenDamageTick = Math.Max(SeenDamageTick, sim.Tick);
            }
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (caster == null || !caster.IsAlive) return;

            var standCtrl = BrunoStandController.Of(caster);
            var stand = standCtrl?.GetActiveStand(sim);

            long latestDmgTick = caster.LastDamagedTick;
            if (stand != null && stand.LastDamagedTick > latestDmgTick)
                latestDmgTick = stand.LastDamagedTick;
            if (latestDmgTick < SeenDamageTick) SeenDamageTick = latestDmgTick;
            if (latestDmgTick > SeenDamageTick)
            {
                SeenDamageTick = latestDmgTick;
                RegenDelayRemaining = RegenDelay;
            }

            if (RegenDelayRemaining > 0f)
            {
                RegenDelayRemaining = Math.Max(0f, RegenDelayRemaining - dt);
            }
            else if (ChargeFraction < 1f)
            {
                ChargeFraction = Math.Min(1f, ChargeFraction + (EffectiveRegenPercentPerSec(caster) / 100f) * dt);
                if (BrokenLockout && ChargeFraction >= MinActivatePercent / 100f - 1e-4f)
                    BrokenLockout = false;
            }

            if (!BarrierActive) return;

            if (caster.IsHiddenFromMap || caster.IsHiddenByItem || Simulation.IsEffectivelyStunned(caster))
            {
                EndBarrier(sim, caster, broken: false);
                return;
            }

            if (ChargeFraction <= 1e-4f)
            {
                EndBarrier(sim, caster, broken: true);
                return;
            }

            // Lock Bruno facing the barrier direction while holding guard.
            Simulation.Face(caster, BarrierFacing, instant: true);
            caster.MoveTarget = null;

            if (sim.IsAuthority && BrunoStandBarrierModifier.Of(caster) == null)
                sim.ApplyModifier<BrunoStandBarrierModifier>(caster, caster, DefenseDuration);

            if (standCtrl != null && stand != null)
            {
                standCtrl.ActiveRemaining = Math.Max(standCtrl.ActiveRemaining, 1.0f);
                bool standStunned = Simulation.IsEffectivelyStunned(stand);
                if (!standStunned && stand.Knockback == null)
                {
                    var guardPos = ComputeGuardStandPosition(sim, caster, BarrierFacing);
                    standCtrl.Returning = false;
                    standCtrl.AnchorPosition = guardPos;
                    standCtrl.AnchorFacing = BarrierFacing;
                    standCtrl.AnchorOverrideRemaining = Math.Max(standCtrl.AnchorOverrideRemaining, 0.25f);
                    if (BrunoStandCore.Of(stand) is BrunoStandCore core)
                        core.SetAction(BrunoStandAction.Guard, 0.35f, guardPos);
                }
                // If Sticky Fingers IS stunned: do NOT cancel the barrier ("не снимается оглушением стенда")!
            }
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (!BarrierActive) return;
            EndBarrier(sim, caster, broken: false);
        }

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (!BarrierActive || displaced != owner || source == this) return;
            bool isCombo = (sim != null && sim.IsCurrentActionCombo) || (source != null && source.IsCombo);
            bool isOwnSkill = source != null && owner.abilities.Contains(source);
            if (!isCombo && !isOwnSkill) return;
            EndBarrier(sim, owner, broken: false);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) =>
            EndBarrier(sim, caster, broken: false);

        internal override void CancelActive(Simulation sim, Unit caster) =>
            EndBarrier(sim, caster, broken: false);

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            EndBarrier(sim, caster, broken: false);
            ResetSnapshotState();
        }

        internal override bool HasSnapshotState =>
            BarrierActive || BrokenLockout || ChargeFraction < 1f - 1e-5f || RegenDelayRemaining > 0f || SeenDamageTick >= 0;

        internal override void WriteState(BinaryWriter w)
        {
            byte flags = 0;
            if (BarrierActive) flags |= 1 << 0;
            if (BrokenLockout) flags |= 1 << 1;
            w.Write(flags);
            w.Write(ChargeFraction);
            w.Write(RegenDelayRemaining);
            if (BarrierActive)
            {
                w.Write(BarrierFacing.X);
                w.Write(BarrierFacing.Y);
            }
            w.Write(SeenDamageTick);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte flags = r.ReadByte();
            float charge = r.ReadSingle();
            float regenDelay = r.ReadSingle();
            if ((flags & ~0x03) != 0
                || !(charge >= 0f && charge <= 1f) || float.IsNaN(charge)
                || !(regenDelay >= 0f && regenDelay <= 60f) || float.IsNaN(regenDelay))
                throw new InvalidDataException("Bad BrunoStandBarrier state.");

            bool active = (flags & (1 << 0)) != 0;
            Vector2 face = Vector2.UnitX;
            if (active)
            {
                float fx = r.ReadSingle(), fy = r.ReadSingle();
                if (!float.IsFinite(fx) || !float.IsFinite(fy))
                    throw new InvalidDataException("Bad BrunoStandBarrier facing.");
                face = Simulation.SafeForwardOr(new Vector2(fx, fy), Vector2.UnitX);
            }
            long seenDmg = r.ReadInt64();
            if (seenDmg < -1 || seenDmg > sim.Tick)
                throw new InvalidDataException("Bad BrunoStandBarrier damage tick.");

            BarrierActive = active;
            BrokenLockout = (flags & (1 << 1)) != 0;
            ChargeFraction = charge;
            RegenDelayRemaining = regenDelay;
            BarrierFacing = face;
            SeenDamageTick = seenDmg;
            lastHitCueTick = -1;
        }

        internal override void ResetSnapshotState()
        {
            ChargeFraction = 1f;
            RegenDelayRemaining = 0f;
            BarrierActive = false;
            BrokenLockout = false;
            BarrierFacing = Vector2.UnitX;
            SeenDamageTick = -1;
            lastHitCueTick = -1;
        }
    }
}
