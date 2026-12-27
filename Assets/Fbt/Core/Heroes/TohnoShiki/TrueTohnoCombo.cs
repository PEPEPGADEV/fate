using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum TrueTohnoComboStage : byte
    {
        None = 0,
        Opener = 1,             // 0.00 -> 1.00 s (sequence_39 + orgia mode6)
        RushAndSlash1 = 2,      // 1.00 -> 1.84 s (+150u rush, 1.20 Slash #1, 1.42 freeze, 1.74 cam cut 2)
        Slash2AndKnockdown = 3, // 1.84 -> 2.30 s (Slash #2, knock victim flat, 1.90 freeze, 2.14 resume)
        CloseupRaise = 4,       // 2.30 -> 3.20 s ("This is--", 2.60 knife glint freeze, 3.00 "kills" resume)
        PlungeAndKill = 5,      // 3.20 -> 4.20 s (plunge shatter DeathAnimVE + kuriyamaq -> 4.20 instant kill)
    }

    /// <summary>
    /// True Tohno Shiki G ultimate (<c>true_tohno_combo</c>, WC3 <c>A04R</c> / <c>Trig_YY_GYC</c> —
    /// Direct Strike of the Divine Eye · Fatal Strike): exact 1-to-1 <c>4.20 s</c> unit-targeted no-LVL
    /// finisher available in <see cref="TohnoEvolution.TrueTohno"/> on any valid enemy.
    /// Instantly executes targets whose effective health (<c>Health - DeferredDamage</c>) is below
    /// <see cref="ExecuteHpPercent"/> (<c>35%</c>); above the threshold deals pure damage
    /// (<see cref="DamageAgiMult"/> × AGI) and detonates the target's entire accumulated deferred-damage pool.
    /// Once per round in round matches (bypassed in WTF).
    /// </summary>
    public sealed class TrueTohnoCombo : Ability, ISlotHighlightAbility
    {
        public const string AbilityName = "true_tohno_combo";
        public const float Wc3ToSim = 0.65f;

        public const int CueStart = 1;       // 0.00 s
        public const int CueRushStart = 2;   // 1.00 s
        public const int CueSlash1 = 3;      // 1.20 s
        public const int CueSlash2 = 4;      // 1.84 s
        public const int CueCloseup = 5;     // 2.30 s
        public const int CueKnifeGlint = 6;  // 2.60 s
        public const int CueVoiceKills = 7;  // 3.00 s
        public const int CuePlunge = 8;      // 3.20 s
        public const int CueEnd = 9;         // 4.20 s
        public const int CueBlocked = 10;

        public const uint FlagSlash1 = 1u << 0;         // 1.20 s
        public const uint FlagCut2 = 1u << 1;           // 1.74 s
        public const uint FlagKnifeGlint = 1u << 2;     // 2.60 s
        public const uint FlagVoiceKills = 1u << 3;     // 3.00 s
        public const uint FlagPlungeExecute = 1u << 4;  // 3.20 s: target met execute threshold at plunge
        public const uint FlagMasterExecution = 1u << 5; // Scripted Satsujinki awakening execution of own Master (free, no CD/round usage, permanent Master death)
        public const uint FlagLinkedOtherGWasReady = 1u << 6; // Satsujinki: PureNanayaCombo had no CD when this G was pressed; refund it if this G kills

        public const float OpenerDuration = 1.00f;           // 0.00 -> 1.00 s
        public const float RushAndSlash1Duration = 0.84f;    // 1.00 -> 1.84 s
        public const float Slash2Duration = 0.46f;           // 1.84 -> 2.30 s
        public const float CloseupRaiseDuration = 0.90f;     // 2.30 -> 3.20 s
        public const float PlungeDuration = 1.00f;           // 3.20 -> 4.20 s

        const float Slash1RelTime = 0.20f;      // 1.20 s wall
        const float Cut2RelTime = 0.74f;        // 1.74 s wall
        const float KnifeGlintRelTime = 0.30f;  // 2.60 s wall
        const float VoiceKillsRelTime = 0.70f;  // 3.00 s wall

        public const float SeparationWc3 = 325f;         // WC3 L60911: victim 325u ahead of caster
        // WC3 L60341 YDWETimerPatternRushSlide(150, 0.10, 0.03): discrete Deceleration steps 90+63+36+9 = 198u over 0.12 s.
        public const float RushDistWc3 = 198f;
        public const float RushDuration = 0.12f;
        const float VictimFinalBackWc3 = 140f;           // WC3 L60628: final victim landing offset behind facing

        public int CombatLevel { get; private set; } = 0;
        public float CastRange { get; private set; } = 220f;
        public float DamageAgiMult { get; private set; } = 5.0f;
        public float ExecuteHpPercent { get; private set; } = 30f;

        public TrueTohnoComboStage Stage { get; private set; }
        public int VictimId { get; private set; } = -1;
        public float StageElapsed { get; private set; }
        public float TotalElapsed { get; private set; }
        public Vector2 CasterAnchorPos { get; private set; }
        public Vector2 VictimPos { get; private set; }
        public Vector2 FacingDir { get; private set; } = Vector2.UnitX;
        public uint PhaseFlags { get; private set; }
        public bool UsedThisRound { get; internal set; }

        public bool Active => Stage != TrueTohnoComboStage.None;
        public bool IsMasterExecution => Active && (PhaseFlags & FlagMasterExecution) != 0;
        public bool IsVictimHeld => VictimId >= 0 && Active;
        public float TotalDuration =>
            OpenerDuration + RushAndSlash1Duration + Slash2Duration + CloseupRaiseDuration + PlungeDuration; // 4.20 s

        public float RawDamage(Unit caster) => caster != null ? caster.Agility * DamageAgiMult : 0f;

        public static TrueTohnoCombo Of(Unit unit) => unit?.FindAbility<TrueTohnoCombo>();

        public static TrueTohnoCombo FromData()
        {
            var kv = HeroData.Ability(AbilityName);
            var v = Kv1.Block(kv, "AbilityValues");
            float F(string key, float def) => Kv1.Float(v, key, def);
            return new TrueTohnoCombo
            {
                CombatLevel = Math.Max(0, (int)MathF.Round(Kv1.Float(kv, "CombatLevel", 0f))),
                CastTime = Math.Max(0.02f, F("custom_cast_time", 0.10f)),
                Cooldown = Math.Max(1f, F("custom_cooldown", 260.0f)),
                CastRange = Math.Max(80f, F("cast_range", 220f)),
                DamageAgiMult = Math.Max(0f, F("damage_agi_mult", 5.0f)),
                ExecuteHpPercent = Math.Clamp(F("execute_hp_percent", 30f), 5f, 95f),
            };
        }

        public static bool IsExecuteThresholdMet(Unit caster, Unit target, float executeHpPercent = 30f)
        {
            if (caster == null || target == null || !target.IsAlive || target.MaxHealth <= 1e-3f)
                return false;
            float deferred = TohnoDeferredDamageModifier.TotalOn(target, caster);
            float effectiveHp = target.Health - deferred;
            return effectiveHp < target.MaxHealth * (executeHpPercent * 0.01f);
        }

        internal static float EstimateDirectPureDamage(Simulation sim, Unit caster, Unit victim, float rawBaseDamage)
        {
            if (!(rawBaseDamage > 0f) || caster == null || victim == null) return 0f;
            float mult = caster.OutgoingDamageMultiplierFor(victim, isDamageOverTime: false, isItem: false);
            float overtimeMult = sim != null ? sim.Rounds.OvertimeDamageMultiplier : 1f;
            if (overtimeMult > 1f) mult *= overtimeMult;
            float dmg = rawBaseDamage * mult;
            float dr = victim.IncomingDamageReduction;
            if (dr > 0f) dmg *= 1f - dr;
            float amp = victim.IncomingDamageMultiplierFor(caster, caster);
            if (amp != 1f) dmg *= amp;
            return MathF.Max(0f, dmg);
        }

        public bool WillKillVictim(Simulation sim, Unit caster, Unit victim)
        {
            if (caster == null || victim == null || !victim.IsAlive) return false;
            if (IsExecuteThresholdMet(caster, victim, ExecuteHpPercent)) return true;
            float baseFinal = EstimateDirectPureDamage(sim, caster, victim, RawDamage(caster));
            float deferredPool = TohnoDeferredDamageModifier.TotalOn(victim, caster);
            var hpUnit = victim.SharesOwnerHealth ? (sim?.HealthPoolUnit(victim) ?? victim) : victim;
            float hpAndBarrier = hpUnit.Health + hpUnit.BarrierFor(caster, isDamageOverTime: false);
            return baseFinal + deferredPool >= hpAndBarrier - 1e-3f;
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) =>
            CombatLevel > 0 ? Simulation.BoostCombatLevel(caster, CombatLevel) : 0;
        public override DamageKind DamageKind => DamageKind.Pure;
        public override bool IsCombo => true;
        public override bool RequiresUnitTarget => true;
        public override float UnitCastRange => CastRange;
        public override float RangeHint => CastRange;
        public override Ability AltSlotAbility(Simulation sim, Unit caster) =>
            TohnoShikiD.IsSatsujinki(caster) ? PureNanayaCombo.Of(caster) : null;
        internal override bool IsHiddenSlot(Unit caster) =>
            !(TohnoShikiD.HasTrueTohnoPowers(caster) || TohnoShikiD.IsPureNanaya(caster));

        public override bool IsExhausted(Simulation sim, Unit caster) =>
            UsedThisRound && !Active && (sim == null || !sim.Wtf);

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Active)
            {
                float total = Math.Max(0.01f, TotalDuration);
                remainingSeconds = Math.Max(0f, total - TotalElapsed);
                return Math.Clamp(remainingSeconds / total, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        bool ISlotHighlightAbility.IsSlotHighlighted(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null || !CanCast(sim, caster) || !IsReadyFor(sim, caster))
                return false;
            if (sim.IsAbilityBlockedInDuel(caster, this)) return false;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind != UnitKind.Hero || !IsValidVictim(caster, u)) continue;
                if (!sim.CanAffect(caster, u, isDirect: true)) continue;
                if (!sim.IsVisibleTo(caster, u)) continue;
                if (IsExecuteThresholdMet(caster, u, ExecuteHpPercent))
                    return true;
            }
            return false;
        }

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
            IsValidVictim(caster, target.Unit)
            && (sim == null || sim.CanAffect(caster, target.Unit, isDirect: true));

        protected internal override bool CanCast(Simulation sim, Unit caster)
        {
            if (caster == null || !caster.IsAlive || Active || caster.IsHiddenFromMap) return false;
            bool allowedForm = TohnoShikiD.IsTrueTohno(caster)
                || (TohnoShikiD.IsSatsujinki(caster) && !TohnoShikiD.IsNanayaStance(caster));
            if (!allowedForm) return false;
            if (PureNanayaCombo.Of(caster)?.Active == true) return false;
            if (sim != null && sim.Rounds.Enabled && UsedThisRound && !sim.Wtf) return false;
            return true;
        }

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target) =>
            IsValidVictim(caster, target.Unit)
            && (sim == null || sim.CanAffect(caster, target.Unit, isDirect: true));

        internal override bool BlocksActions(Unit caster) => Active;
        internal override bool BlocksOrder(Unit caster, Order order) =>
            Active && order.Kind != OrderKind.Aim;
        internal override bool IsComboProtectedActive(Unit caster) => Active;
        internal override bool IgnoresStunDuringActive(Unit caster) => Active;
        internal override bool IsComboAnchoredActive(Unit caster) =>
            (caster != null && caster.IsAlive && caster.Casting == this) || Active;
        internal override bool BlocksTargetKnockback(Unit owner, Unit target) =>
            IsVictimHeld && target != null && target.Id == VictimId;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var victim = caster.CastTarget.Unit;
            var dir = victim != null
                ? Simulation.SafeDirection(caster.Position, victim.Position, caster.Facing, out _)
                : Simulation.SafeForward(caster);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster)
        {
            base.ApplyCompleteCooldown(sim, caster);
            if (caster == null || !TohnoShikiD.IsSatsujinki(caster) || (sim != null && sim.Wtf))
                return;
            var other = PureNanayaCombo.Of(caster);
            if (other != null && other.CooldownRemaining <= 1e-4f)
            {
                other.CooldownRemaining = other.EffectiveCooldown(caster);
                PhaseFlags |= FlagLinkedOtherGWasReady;
            }
            else
            {
                PhaseFlags &= ~FlagLinkedOtherGWasReady;
            }
        }

        protected internal override void ApplyInterruptCooldown(Simulation sim, Unit caster, bool startCooldown, bool beforeCastStart = false)
        {
            base.ApplyInterruptCooldown(sim, caster, startCooldown, beforeCastStart);
            PhaseFlags &= ~FlagLinkedOtherGWasReady;
            if (!startCooldown || caster == null || !TohnoShikiD.IsSatsujinki(caster) || (sim != null && sim.Wtf))
                return;
            var other = PureNanayaCombo.Of(caster);
            if (other != null && other.CooldownRemaining <= 1e-4f)
                other.CooldownRemaining = other.EffectiveCooldown(caster);
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            PhaseFlags &= ~FlagLinkedOtherGWasReady;
            base.OnCastInterrupted(sim, caster);
        }

        void TryRefundLinkedSatsujinkiOtherG(Simulation sim, Unit caster)
        {
            if (caster == null || !TohnoShikiD.IsSatsujinki(caster)) return;
            if ((PhaseFlags & FlagLinkedOtherGWasReady) == 0) return;
            PhaseFlags &= ~FlagLinkedOtherGWasReady;
            var other = PureNanayaCombo.Of(caster);
            if (other != null)
                other.CooldownRemaining = 0f;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var victim = target.Unit;
            if (sim == null || caster == null || !caster.IsAlive || !IsValidVictim(caster, victim)
                || !sim.CanAffect(caster, victim, isDirect: true))
            {
                PhaseFlags &= ~FlagLinkedOtherGWasReady;
                return;
            }

            var dir = Simulation.SafeDirection(caster.Position, victim.Position, caster.Facing, out _);
            if (CombatLevel > 0)
            {
                int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
                float deferredNow = TohnoDeferredDamageModifier.TotalOn(victim, caster);
                float estDmg = IsExecuteThresholdMet(caster, victim, ExecuteHpPercent)
                    ? MathF.Max(1f, victim.Health)
                    : MathF.Max(1f, RawDamage(caster) + deferredNow);
                var def = sim.ResolveDefense(victim, lvl, dir, caster.Position, canParry: false, out _, victim.Position,
                    blockedDamage: estDmg, attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta,
                    isUnitTargeted: true);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                {
                    PhaseFlags &= ~FlagLinkedOtherGWasReady;
                    EmitCue(sim, caster, CueBlocked, victim.Position);
                    return;
                }
            }

            StartCombo(sim, caster, victim, dir);
        }

        void StartCombo(Simulation sim, Unit caster, Unit victim, Vector2 dir)
        {
            if (sim.Rounds.Enabled && !sim.Wtf)
                UsedThisRound = true;

            // G combo privilege: cleanly end enemy active combos before locking both units.
            sim.ForceEndHeroCombos(victim);
            victim.MoveTarget = null;
            victim.Knockback = null;
            victim.AttackWardId = -1;
            victim.AttackSwingRemaining = 0f;
            sim.CancelCast(victim, startCooldown: false);
            sim.EndDash(victim, DashEnd.Interrupted);

            caster.MoveTarget = null;
            caster.Knockback = null;
            sim.EndDash(caster, DashEnd.Interrupted);

            var victimPos = sim.Nav != null && sim.Nav.IsLoaded ? sim.SettleOnNav(victim.Position) : victim.Position;
            float sep = SeparationWc3 * Wc3ToSim;
            var desiredAnchor = victimPos - dir * sep;
            var anchorPos = sim.Nav != null && sim.Nav.IsLoaded
                ? sim.ClampBlink(victimPos, desiredAnchor)
                : desiredAnchor;

            victim.Position = victimPos;
            caster.Position = anchorPos;
            for (int h = 0; h < caster.history.Length; h++) caster.history[h] = anchorPos;
            for (int h = 0; h < victim.history.Length; h++) victim.history[h] = victimPos;
            Simulation.Face(caster, dir, instant: true);
            Simulation.Face(victim, -dir, instant: true);

            Stage = TrueTohnoComboStage.Opener;
            VictimId = victim.Id;
            StageElapsed = 0f;
            TotalElapsed = 0f;
            CasterAnchorPos = anchorPos;
            VictimPos = victimPos;
            FacingDir = dir;
            PhaseFlags &= FlagLinkedOtherGWasReady;

            if (sim.IsAuthority)
            {
                // Preserve deferred Death-Line pool across the 4.20 s cutscene so it cannot decay before the finisher.
                float holdDur = TotalDuration + 0.50f;
                for (int i = 0; i < victim.modifiers.Count; i++)
                {
                    if (victim.modifiers[i] is TohnoDeferredDamageModifier dm && (dm.Caster == null || dm.Caster == caster))
                        dm.DecayDelayRemaining = MathF.Max(dm.DecayDelayRemaining, MathF.Max(dm.DecayDelay, holdDur));
                }

                bool lethal = victim.Kind == UnitKind.Hero && WillKillVictim(sim, caster, victim);
                using (sim.BeginAbilityDamageScope(caster, this))
                {
                    sim.ApplyModifier<StunModifier>(victim, caster, holdDur, isDirect: true);
                    if (lethal)
                    {
                        var revoke = sim.ApplyModifier<RevokeModifier>(victim, caster, holdDur, isDirect: true);
                        if (revoke != null)
                        {
                            revoke.BlocksMasterAbilities = true;
                            revoke.TotalDuration = holdDur;
                        }
                    }
                }
            }

            EmitCue(sim, caster, CueStart, victimPos);
        }

        internal static void ResolveMasterExecutionPlacement(
            Simulation sim,
            Vector2 casterPos,
            Vector2 preferredFacing,
            out Vector2 dir,
            out Vector2 anchorPos,
            out Vector2 victimPos)
        {
            float sep = SeparationWc3 * Wc3ToSim;
            Vector2 baseDir = Simulation.SafeForwardOr(preferredFacing, Vector2.UnitX);
            anchorPos = sim?.Nav != null && sim.Nav.IsLoaded ? sim.SettleOnNav(casterPos) : casterPos;
            dir = baseDir;
            victimPos = anchorPos + dir * sep;

            if (sim?.Nav == null || !sim.Nav.IsLoaded)
                return;

            // Prefer the caster's current facing if the full separation segment is cleanly walkable;
            // otherwise probe 8 compass offsets so the Master never spawns clipped inside a wall/building.
            byte anchorZone = sim.Nav.ZoneId(anchorPos.X, anchorPos.Y);
            float baseAngle = MathF.Atan2(baseDir.Y, baseDir.X);
            float bestDistSq = -1f;
            Vector2 bestDir = baseDir;
            Vector2 bestVictim = sim.ClampBlink(anchorPos, victimPos);
            for (int i = 0; i < 8; i++)
            {
                float ang = baseAngle + i * (MathF.PI * 0.25f);
                var candDir = new Vector2(MathF.Cos(ang), MathF.Sin(ang));
                var desired = anchorPos + candDir * sep;
                var clamped = sim.ClampBlink(anchorPos, desired);
                bool sameZone = sim.Nav.IsWalkablePoint(clamped.X, clamped.Y)
                    && sim.Nav.ZoneId(clamped.X, clamped.Y) == anchorZone;
                float distSq = Vector2.DistanceSquared(anchorPos, clamped);
                if (sameZone && distSq >= (sep * 0.90f) * (sep * 0.90f))
                {
                    dir = Simulation.SafeDirection(anchorPos, clamped, candDir, out _);
                    victimPos = clamped;
                    return;
                }
                if (sameZone && distSq > bestDistSq)
                {
                    bestDistSq = distSq;
                    bestDir = Simulation.SafeDirection(anchorPos, clamped, candDir, out _);
                    bestVictim = clamped;
                }
            }
            dir = bestDir;
            victimPos = bestVictim;
        }

        internal bool StartMasterExecution(Simulation sim, Unit caster, Unit master)
        {
            if (sim == null || caster == null || !caster.IsAlive
                || master == null || master.Kind != UnitKind.Master || MasterCore.IsPermanentlyDead(master))
            {
                return false;
            }

            if (caster.Casting != null) sim.CancelCast(caster, startCooldown: false);
            if (caster.Dash != null) sim.EndDash(caster, DashEnd.Interrupted);
            caster.MoveTarget = null;
            caster.Knockback = null;
            caster.AttackWardId = -1;
            caster.AttackSwingRemaining = 0f;
            caster.ClearPendingItem();
            caster.ClearPendingCast();
            caster.ClearBufferedOrders();

            float sep = SeparationWc3 * Wc3ToSim;
            Vector2 dir;
            Vector2 anchorPos;
            Vector2 victimPos;
            if (MasterCore.IsExecutionLocked(master) && master.MasterState == MasterState.Active
                && Vector2.Distance(caster.Position, master.Position) >= sep * 0.55f)
            {
                anchorPos = caster.Position;
                victimPos = master.Position;
                dir = Simulation.SafeDirection(anchorPos, victimPos, caster.Facing, out _);
            }
            else
            {
                ResolveMasterExecutionPlacement(sim, caster.Position, caster.Facing, out dir, out anchorPos, out victimPos);
                if (!MasterCore.PrepareForExecution(sim, master, victimPos, -dir))
                    return false;
            }

            caster.Position = anchorPos;
            master.Position = victimPos;
            for (int h = 0; h < caster.history.Length; h++) caster.history[h] = anchorPos;
            for (int h = 0; h < master.history.Length; h++) master.history[h] = victimPos;
            Simulation.Face(caster, dir, instant: true);
            Simulation.Face(master, -dir, instant: true);

            Stage = TrueTohnoComboStage.Opener;
            VictimId = master.Id;
            StageElapsed = 0f;
            TotalElapsed = 0f;
            CasterAnchorPos = anchorPos;
            VictimPos = victimPos;
            FacingDir = dir;
            PhaseFlags = FlagMasterExecution | FlagPlungeExecute;

            EmitCue(sim, caster, CueStart, victimPos);
            return true;
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt)
        {
            if (Active) End(sim, caster);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!Active) return;

            StageElapsed += dt;
            TotalElapsed += dt;

            if (caster == null || !caster.IsAlive)
            {
                End(sim, caster);
                return;
            }

            var victim = VictimId >= 0 ? sim.GetUnit(VictimId) : null;
            if (victim == null || !victim.IsAlive)
            {
                End(sim, caster);
                return;
            }

            KeepUnitsAnchored(caster, victim);

            switch (Stage)
            {
                case TrueTohnoComboStage.Opener:
                    if (StageElapsed >= OpenerDuration - 1e-5f)
                    {
                        Stage = TrueTohnoComboStage.RushAndSlash1;
                        StageElapsed = MathF.Max(0f, StageElapsed - OpenerDuration);
                        EmitCue(sim, caster, CueRushStart, CasterAnchorPos);
                    }
                    break;

                case TrueTohnoComboStage.RushAndSlash1:
                    if ((PhaseFlags & FlagSlash1) == 0 && StageElapsed >= Slash1RelTime - 1e-5f)
                    {
                        PhaseFlags |= FlagSlash1;
                        EmitCue(sim, caster, CueSlash1, VictimPos);
                    }
                    if ((PhaseFlags & FlagCut2) == 0 && StageElapsed >= Cut2RelTime - 1e-5f)
                    {
                        PhaseFlags |= FlagCut2;
                    }
                    if (StageElapsed >= RushAndSlash1Duration - 1e-5f)
                    {
                        Stage = TrueTohnoComboStage.Slash2AndKnockdown;
                        StageElapsed = MathF.Max(0f, StageElapsed - RushAndSlash1Duration);
                        EmitCue(sim, caster, CueSlash2, VictimPos);
                    }
                    break;

                case TrueTohnoComboStage.Slash2AndKnockdown:
                    if (StageElapsed >= Slash2Duration - 1e-5f)
                    {
                        Stage = TrueTohnoComboStage.CloseupRaise;
                        StageElapsed = MathF.Max(0f, StageElapsed - Slash2Duration);
                        EmitCue(sim, caster, CueCloseup, CasterAnchorPos);
                    }
                    break;

                case TrueTohnoComboStage.CloseupRaise:
                    if ((PhaseFlags & FlagKnifeGlint) == 0 && StageElapsed >= KnifeGlintRelTime - 1e-5f)
                    {
                        PhaseFlags |= FlagKnifeGlint;
                        EmitCue(sim, caster, CueKnifeGlint, CasterAnchorPos);
                    }
                    if ((PhaseFlags & FlagVoiceKills) == 0 && StageElapsed >= VoiceKillsRelTime - 1e-5f)
                    {
                        PhaseFlags |= FlagVoiceKills;
                        EmitCue(sim, caster, CueVoiceKills, CasterAnchorPos);
                    }
                    if (StageElapsed >= CloseupRaiseDuration - 1e-5f)
                    {
                        Stage = TrueTohnoComboStage.PlungeAndKill;
                        StageElapsed = MathF.Max(0f, StageElapsed - CloseupRaiseDuration);
                        if (IsExecuteThresholdMet(caster, victim, ExecuteHpPercent))
                            PhaseFlags |= FlagPlungeExecute;
                        EmitCue(sim, caster, CuePlunge, VictimPos);
                    }
                    break;

                case TrueTohnoComboStage.PlungeAndKill:
                    if (StageElapsed >= PlungeDuration - 1e-5f)
                    {
                        ExecuteFatalStrike(sim, caster, victim);
                        End(sim, caster, completedNormally: true);
                    }
                    break;
            }
        }

        void KeepUnitsAnchored(Unit caster, Unit victim)
        {
            var dir = Simulation.SafeForwardOr(FacingDir, caster.Facing);
            FacingDir = dir;

            // Keep real caster aligned with the decelerating rush advance from t = 1.00 s onward (198u over 0.12 s).
            float rushT = Stage == TrueTohnoComboStage.Opener
                ? 0f
                : (Stage == TrueTohnoComboStage.RushAndSlash1 ? Math.Clamp(StageElapsed / RushDuration, 0f, 1f) : 1f);
            float rushU = 1f - (1f - rushT) * (1f - rushT);
            var casterPos = CasterAnchorPos + dir * (RushDistWc3 * Wc3ToSim * rushU);

            caster.Position = casterPos;
            caster.MoveTarget = null;
            caster.Knockback = null;
            Simulation.Face(caster, dir, instant: true);

            victim.Position = VictimPos;
            victim.MoveTarget = null;
            victim.Knockback = null;
            Simulation.Face(victim, -dir, instant: true);
        }

        void ExecuteFatalStrike(Simulation sim, Unit caster, Unit victim)
        {
            if (sim == null || caster == null || victim == null)
                return;

            if ((PhaseFlags & FlagMasterExecution) != 0)
            {
                if (victim.Kind == UnitKind.Master)
                    MasterCore.KillMasterPermanently(sim, victim);
                return;
            }

            if (!sim.IsAuthority || !victim.IsAlive)
                return;

            bool wasHeroAlive = victim.Kind == UnitKind.Hero && victim.IsAlive;
            bool execute = (PhaseFlags & FlagPlungeExecute) != 0
                || IsExecuteThresholdMet(caster, victim, ExecuteHpPercent);

            // Consume and clear deferred Death-Line pools belonging to caster before applying the finisher.
            float deferredPool = 0f;
            for (int i = victim.modifiers.Count - 1; i >= 0; i--)
            {
                if (victim.modifiers[i] is TohnoDeferredDamageModifier dm && (dm.Caster == null || dm.Caster == caster))
                {
                    deferredPool += dm.TotalDeferredDamage;
                    victim.modifiers.RemoveAt(i);
                }
            }

            if (execute)
            {
                float executeDmg = sim.Dummy.IsInfiniteHpTarget(sim, victim)
                    ? MathF.Max(1f, victim.MaxHealth)
                    : MathF.Max(99999f, victim.MaxHealth * 10f);

                using (sim.BeginAbilityDamageScope(caster, this))
                    sim.ApplyStoredDamage(caster, victim, executeDmg, bypassInvulnerability: true, isDirect: true);
                if (wasHeroAlive && !victim.IsAlive)
                    TryRefundLinkedSatsujinkiOtherG(sim, caster);
                return;
            }

            float baseDmg = RawDamage(caster);
            if (baseDmg > 0f)
            {
                using (sim.BeginAbilityDamageScope(caster, this))
                    sim.ApplyDamage(caster, victim, baseDmg, isDirect: true, triggerReactions: false);
            }

            if (deferredPool > 0.5f && victim.IsAlive)
            {
                var d = TohnoShikiD.Of(caster);
                using (sim.BeginAbilityDamageScope(caster, d != null ? (Ability)d : this))
                    sim.ApplyStoredDamage(caster, victim, deferredPool, isDirect: false, breaksInvisibility: false);
                TohnoShikiD.EmitDeferredPopCue(sim, caster, victim.Position);
            }

            if (wasHeroAlive && !victim.IsAlive)
                TryRefundLinkedSatsujinkiOtherG(sim, caster);
        }

        void End(Simulation sim, Unit caster, bool completedNormally = false)
        {
            var prevStage = Stage;
            int prevVictimId = VictimId;
            var prevAnchorPos = CasterAnchorPos;
            var prevVictimPos = VictimPos;
            var prevDir = FacingDir;
            bool wasMasterExecution = (PhaseFlags & FlagMasterExecution) != 0;

            Stage = TrueTohnoComboStage.None;
            VictimId = -1;
            StageElapsed = 0f;
            TotalElapsed = 0f;
            PhaseFlags = 0u;

            if (sim != null && prevVictimId >= 0 && prevStage != TrueTohnoComboStage.None)
            {
                var victim = sim.GetUnit(prevVictimId);
                if (wasMasterExecution)
                {
                    if (victim != null && victim.Kind == UnitKind.Master)
                    {
                        if (!MasterCore.IsPermanentlyDead(victim))
                            MasterCore.KillMasterPermanently(sim, victim);
                        else
                            MasterCore.ReleaseExecutionLock(victim);
                    }
                }
                else if (victim != null && victim.IsAlive)
                {
                    if (sim.IsAuthority)
                    {
                        for (int i = victim.modifiers.Count - 1; i >= 0; i--)
                        {
                            var m = victim.modifiers[i];
                            if ((m is StunModifier || m is RevokeModifier) && (caster == null || m.Caster == caster))
                                victim.modifiers.RemoveAt(i);
                        }
                    }
                    // Exact WC3 L60603-60630: plunge anchor at casterRushed + 85*left, then -140*fwd behind facing.
                    var prevLeft = new Vector2(-prevDir.Y, prevDir.X);
                    var casterRushed = prevAnchorPos + prevDir * (RushDistWc3 * Wc3ToSim);
                    var desiredVictim = completedNormally
                        ? casterRushed + prevLeft * (85f * Wc3ToSim) - prevDir * (VictimFinalBackWc3 * Wc3ToSim)
                        : victim.Position;
                    var landedVictim = sim.Nav != null && sim.Nav.IsLoaded
                        ? sim.FindClearSpace(victim, sim.SettleOnNav(desiredVictim))
                        : sim.FindClearSpace(victim, desiredVictim);
                    victim.Position = landedVictim;
                }
            }

            if (sim != null && caster != null && caster.IsAlive && prevStage != TrueTohnoComboStage.None)
            {
                caster.Position = sim.Nav != null && sim.Nav.IsLoaded
                    ? sim.FindClearSpace(caster, sim.SettleOnNav(caster.Position))
                    : sim.FindClearSpace(caster, caster.Position);
            }

            if (sim != null && caster != null && prevStage != TrueTohnoComboStage.None)
                EmitCue(sim, caster, CueEnd, prevVictimPos);
        }

        static bool IsValidVictim(Unit caster, Unit u) =>
            caster != null && u != null && u.IsAlive && caster.IsSkillOpponent(u)
            && (u.Kind == UnitKind.Hero || (u.Kind == UnitKind.Master && u.MasterState == MasterState.Active))
            && !u.IsProtected && !u.IsHiddenFromMap && !u.IsComboProtected;

        internal override void CancelActive(Simulation sim, Unit caster) => End(sim, caster);

        internal override void ForceEndCombo(Simulation sim, Unit caster)
        {
            if (caster != null && caster.Casting == this) sim.CancelCast(caster, startCooldown: false);
            else End(sim, caster);
        }

        internal override void ResetRoundUsage() => UsedThisRound = false;

        internal override void OnOwnerKilled(Simulation sim, Unit owner)
        {
            if (Active) End(sim, owner);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            ForceEndCombo(sim, caster);
            UsedThisRound = false;
        }

        internal override bool HasSnapshotState => Stage != TrueTohnoComboStage.None || UsedThisRound || PhaseFlags != 0u;

        internal override void ResetSnapshotState()
        {
            Stage = TrueTohnoComboStage.None;
            VictimId = -1;
            StageElapsed = 0f;
            TotalElapsed = 0f;
            CasterAnchorPos = default;
            VictimPos = default;
            FacingDir = Vector2.UnitX;
            PhaseFlags = 0u;
            UsedThisRound = false;
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(VictimId);
            w.Write(StageElapsed);
            w.Write(TotalElapsed);
            w.Write(CasterAnchorPos.X); w.Write(CasterAnchorPos.Y);
            w.Write(VictimPos.X); w.Write(VictimPos.Y);
            w.Write(FacingDir.X); w.Write(FacingDir.Y);
            w.Write(PhaseFlags);
            w.Write(UsedThisRound);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            Stage = (TrueTohnoComboStage)r.ReadByte();
            VictimId = r.ReadInt32();
            StageElapsed = r.ReadSingle();
            TotalElapsed = r.ReadSingle();
            CasterAnchorPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            VictimPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            FacingDir = new Vector2(r.ReadSingle(), r.ReadSingle());
            PhaseFlags = r.ReadUInt32();
            UsedThisRound = r.ReadBoolean();

            if ((byte)Stage > (byte)TrueTohnoComboStage.PlungeAndKill
                || VictimId < -1 || VictimId >= sim.Units.Count
                || !(StageElapsed >= 0f && StageElapsed <= 10f)
                || !(TotalElapsed >= 0f && TotalElapsed <= 10f)
                || !Simulation.IsFinite(CasterAnchorPos)
                || !Simulation.IsFinite(VictimPos)
                || !Simulation.IsFinite(FacingDir))
            {
                throw new InvalidDataException("Bad TrueTohnoCombo state.");
            }
        }
    }
}
