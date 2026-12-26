using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum PureNanayaComboStage : byte
    {
        None = 0,
        Stance = 1,      // 0.00 -> 1.00 s active counter window (free movement, intercepts single hit >= CounterMinDamage or accumulated >= CounterAccumulatedDamage)
        Opener = 2,      // 0.00 -> 0.52 s wall (WC3 0.00 -> 0.52: e01N backstep-spin-raise knife, QY-G3, Cam Cut 0)
        ThrowSetup = 3,  // 0.52 -> 1.03 s wall (WC3 1.00 -> 1.52: 0.82s Cam Cut 1 + Clone 2 spell_slam_three + e01N fade)
        AerialHold = 4,  // 1.03 -> 1.72 s wall (WC3 1.52 -> 2.20: purple slash VFX, QQQQQ sparks, aerial upside-down shoulder press Z=230, Cam Cut 2)
        NeckSnap = 5,    // 1.72 -> 2.12 s wall (WC3 2.20 -> 2.60: upside-down neck snap, QY-G4, blood/star burst, victim death, 2.02s YY-EXG)
        LandFinish = 6,  // 2.12 -> 2.72 s wall (WC3 2.60 -> 3.20: aerial fading ghost, land +200u past victim with bbb.mdx, Cam Cut 4 -> damage)
    }

    /// <summary>
    /// Pure Nanaya Shiki G ultimate (<c>pure_nanaya_combo</c>, WC3 <c>A0AW</c> / <c>Trig_QY_G2</c> + <c>Trig_QY_G2_Duang</c> —
    /// Kyokushi·Nanaya / 极死·七夜): instant <c>1.00 s</c> no-LVL counter stance unlocked in <see cref="TohnoEvolution.PureNanaya"/>.
    /// Taking a non-DoT enemy hit of at least <see cref="CounterMinDamage"/> or accumulating at least
    /// <see cref="CounterAccumulatedDamage"/> non-DoT damage during the stance negates the decisive hit and launches the exact
    /// <c>2.72 s</c> WC3 counter-finisher (with WC3's <c>0.52 → 1.00</c> timer jump preserved, no black backdrop),
    /// dealing <see cref="DamageAgiMult"/> × AGI + <see cref="MissingHpDamagePercent"/>% of Nanaya's missing HP as pure damage
    /// (no instant execute). Once per round in round matches (bypassed in WTF).
    /// </summary>
    public sealed class PureNanayaCombo : Ability
    {
        public const string AbilityName = "pure_nanaya_combo";
        public const float Wc3ToSim = 0.65f;

        public const int CueStanceStart = 1; // Counter stance armed
        public const int CueStart = 2;       // 0.00 s wall (WC3 0.00)
        public const int CueThrowSetup = 3;  // 0.82 s wall (WC3 1.30)
        public const int CueAerialCatch = 4; // 1.03 s wall (WC3 1.52)
        public const int CueNeckSnap = 5;    // 1.72 s wall (WC3 2.20)
        public const int CueFlashSfx = 6;    // 2.02 s wall (WC3 2.50)
        public const int CueLand = 7;        // 2.12 s wall (WC3 2.60)
        public const int CueEnd = 8;         // 2.72 s wall (WC3 3.20)
        public const int CueBlocked = 9;     // Attacker had >= LVL 4 defense blocking the counter lock

        public const uint FlagThrowCut = 1u << 0;   // 0.82 s wall (ThrowSetup rel 0.30 s / WC3 1.30)
        public const uint FlagClone2Fade = 1u << 1; // 1.02 s wall (ThrowSetup rel 0.50 s / WC3 1.50)
        public const uint FlagFlashSfx = 1u << 2;   // 2.02 s wall (NeckSnap rel 0.30 s / WC3 2.50)
        public const uint FlagLinkedOtherGWasReady = 1u << 3; // Satsujinki: TrueTohnoCombo had no CD when this G was pressed; refund it if this G kills

        // Exact integer 60 Hz ticks matching WC3 war3map.j:134838-135269 wall-clock timings
        // (0.00->0.52, jump 0.52->1.00, 1.00->1.52, 1.52->2.20, 2.20->2.60, 2.60->3.20 -> 2.72 s total).
        public const int OpenerTicks = 31;          // 0.517 s (WC3 0.52 s)
        public const int ThrowSetupTicks = 31;      // 0.517 s (WC3 1.00 -> 1.52 s)
        public const int ThrowCutRelTicks = 18;     // 0.300 s (WC3 1.30 s)
        public const int Clone2FadeRelTicks = 30;   // 0.500 s (WC3 1.50 s)
        public const int AerialHoldTicks = 41;      // 0.683 s (WC3 1.52 -> 2.20 s)
        public const int NeckSnapTicks = 24;        // 0.400 s (WC3 2.20 -> 2.60 s)
        public const int FlashSfxRelTicks = 18;     // 0.300 s (WC3 2.50 s)
        public const int LandFinishTicks = 36;      // 0.600 s (WC3 2.60 -> 3.20 s)
        public const int TotalCutsceneTicks =
            OpenerTicks + ThrowSetupTicks + AerialHoldTicks + NeckSnapTicks + LandFinishTicks; // 163 ticks = 2.717 s

        public const float AerialHeightWc3 = 230f;          // WC3 L134950: SetUnitFlyHeight(..., 230.00, 0)
        public const float LandingPastVictimWc3 = 200f;     // WC3 L135147: victim + 200 * facing

        public const float DefaultCounterMinDamage = 75f;
        public const float DefaultCounterAccumulatedDamage = 150f;

        public int CombatLevel { get; private set; } = 0;
        public float StanceDuration { get; private set; } = 1.00f;
        public float CounterMinDamage { get; private set; } = DefaultCounterMinDamage;
        public float CounterAccumulatedDamage { get; private set; } = DefaultCounterAccumulatedDamage;
        public float DamageAgiMult { get; private set; } = 5.0f;
        public float MissingHpDamagePercent { get; private set; } = 50f;
        public float PostStunDuration { get; private set; } = 0.0f;

        public PureNanayaComboStage Stage { get; private set; }
        public float StanceRemaining { get; private set; }
        public float AccumulatedDamage { get; private set; }
        public int VictimId { get; private set; } = -1;
        public int StageTicks { get; private set; }
        public int TotalTicks { get; private set; }
        public Vector2 CasterAnchorPos { get; private set; }
        public Vector2 VictimPos { get; private set; }
        public Vector2 LandingPos { get; private set; }
        public Vector2 FacingDir { get; private set; } = Vector2.UnitX;
        public uint PhaseFlags { get; private set; }
        public bool UsedThisRound { get; internal set; }

        long counterBlockTick = -1;
        int counterTargetId = -1;

        public bool Active => Stage != PureNanayaComboStage.None;
        public bool IsStanceActive => Stage == PureNanayaComboStage.Stance;
        public bool IsCutsceneStage => Stage >= PureNanayaComboStage.Opener && Stage <= PureNanayaComboStage.LandFinish;
        public bool IsVictimHeld => VictimId >= 0 && IsCutsceneStage;
        public float StageElapsed => StageTicks * Simulation.TickDt;
        public float TotalElapsed => TotalTicks * Simulation.TickDt;
        public float TotalDuration => TotalCutsceneTicks * Simulation.TickDt;

        public float BaseAgiDamage(Unit caster) => caster != null ? caster.Agility * DamageAgiMult : 0f;
        public float MissingHpDamage(Unit caster) =>
            caster != null ? Math.Max(0f, caster.MaxHealth - caster.Health) * (MissingHpDamagePercent * 0.01f) : 0f;
        public float RawDamage(Unit caster) => BaseAgiDamage(caster) + MissingHpDamage(caster);

        public bool WillKillVictim(Simulation sim, Unit caster, Unit victim)
        {
            if (caster == null || victim == null || !victim.IsAlive) return false;
            float finalDmg = TrueTohnoCombo.EstimateDirectPureDamage(sim, caster, victim, RawDamage(caster));
            var hpUnit = victim.SharesOwnerHealth ? (sim?.HealthPoolUnit(victim) ?? victim) : victim;
            float hpAndBarrier = hpUnit.Health + hpUnit.BarrierFor(caster, isDamageOverTime: false);
            return finalDmg >= hpAndBarrier - 1e-3f;
        }

        public static PureNanayaCombo Of(Unit unit) => unit?.FindAbility<PureNanayaCombo>();

        public static PureNanayaCombo FromData()
        {
            var kv = HeroData.Ability(AbilityName);
            var v = Kv1.Block(kv, "AbilityValues");
            float F(string key, float def) => Kv1.Float(v, key, def);
            return new PureNanayaCombo
            {
                CombatLevel = Math.Max(0, (int)MathF.Round(Kv1.Float(kv, "CombatLevel", 0f))),
                CastTime = Math.Max(0f, F("custom_cast_time", 0.0f)),
                Cooldown = Math.Max(1f, F("custom_cooldown", 240.0f)),
                StanceDuration = Math.Clamp(F("stance_duration", 1.00f), 0.20f, 5.00f),
                CounterMinDamage = Math.Max(0f, F("counter_min_damage", DefaultCounterMinDamage)),
                CounterAccumulatedDamage = Math.Max(0f, F("counter_accumulated_damage", DefaultCounterAccumulatedDamage)),
                DamageAgiMult = Math.Max(0f, F("damage_agi_mult", 5.0f)),
                MissingHpDamagePercent = Math.Max(0f, F("missing_hp_damage_percent", 50f)),
                PostStunDuration = Math.Max(0f, F("post_stun_duration", 0.0f)),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) =>
            CombatLevel > 0 ? Simulation.BoostCombatLevel(caster, CombatLevel) : 0;
        public override DamageKind DamageKind => DamageKind.Pure;
        public override bool IsCombo => true;
        public override bool IsCounterAbility(Unit caster) => true;
        public override Ability AltSlotAbility(Simulation sim, Unit caster) =>
            TohnoShikiD.IsSatsujinki(caster) ? TrueTohnoCombo.Of(caster) : null;

        public override bool IsExhausted(Simulation sim, Unit caster) =>
            UsedThisRound && !Active && (sim == null || !sim.Wtf);

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (IsStanceActive && StanceDuration > 1e-4f)
            {
                remainingSeconds = Math.Max(0f, StanceRemaining);
                return Math.Clamp(remainingSeconds / StanceDuration, 0f, 1f);
            }
            if (IsCutsceneStage)
            {
                float total = Math.Max(0.01f, TotalDuration);
                remainingSeconds = Math.Max(0f, total - TotalElapsed);
                return Math.Clamp(remainingSeconds / total, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override bool CanCast(Simulation sim, Unit caster)
        {
            if (caster == null || !caster.IsAlive || Active || caster.IsHiddenFromMap) return false;
            bool allowedForm = TohnoShikiD.IsPureNanaya(caster)
                || (TohnoShikiD.IsSatsujinki(caster) && TohnoShikiD.IsNanayaStance(caster));
            if (!allowedForm) return false;
            if (TrueTohnoCombo.Of(caster)?.Active == true) return false;
            if (sim != null && sim.Rounds.Enabled && UsedThisRound && !sim.Wtf) return false;
            return true;
        }

        internal override bool BlocksActions(Unit caster) => IsCutsceneStage;
        internal override bool BlocksOrder(Unit caster, Order order) =>
            IsCutsceneStage && order.Kind != OrderKind.Aim;
        internal override bool IsComboProtectedActive(Unit caster) => IsCutsceneStage;
        internal override bool IgnoresStunDuringActive(Unit caster) => IsCutsceneStage;
        internal override bool IsComboAnchoredActive(Unit caster) => IsCutsceneStage;
        internal override bool BlocksTargetKnockback(Unit owner, Unit target) =>
            IsVictimHeld && target != null && target.Id == VictimId;

        internal override bool BlocksSameTickCounterHit(Simulation sim, Unit owner) =>
            sim != null && counterBlockTick == sim.Tick;
        internal override bool BlocksSameTickCounterHit(Simulation sim, Unit owner, Unit attacker) =>
            sim != null && counterBlockTick == sim.Tick && (attacker == null || attacker.Id == counterTargetId);

        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster)
        {
            base.ApplyCompleteCooldown(sim, caster);
            if (caster == null || !TohnoShikiD.IsSatsujinki(caster) || (sim != null && sim.Wtf))
                return;
            var other = TrueTohnoCombo.Of(caster);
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
            var other = TrueTohnoCombo.Of(caster);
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
            var other = TrueTohnoCombo.Of(caster);
            if (other != null)
                other.CooldownRemaining = 0f;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (sim == null || caster == null || !caster.IsAlive
                || !TohnoShikiD.HasPureNanayaPowers(caster) || !TohnoShikiD.IsNanayaStance(caster))
            {
                PhaseFlags &= ~FlagLinkedOtherGWasReady;
                return;
            }

            Stage = PureNanayaComboStage.Stance;
            StanceRemaining = StanceDuration;
            AccumulatedDamage = 0f;
            VictimId = -1;
            StageTicks = 0;
            TotalTicks = 0;
            PhaseFlags &= FlagLinkedOtherGWasReady;
            EmitCue(sim, caster, CueStanceStart, caster.Position);
        }

        bool IsEligibleCounterHit(Simulation sim, Unit owner, Unit source, float amount, out Unit attacker)
        {
            attacker = null;
            if (sim == null || owner == null || !owner.IsAlive || Stage != PureNanayaComboStage.Stance)
                return false;
            if (owner.IsHiddenFromMap || owner.IsComboProtected)
                return false;
            if (source == null || source == owner || !sim.AreHostile(owner, source))
                return false;
            if (sim.activeDamageSource == DamageSourceKind.DamageOverTime)
                return false;
            if (!(amount > 0f))
                return false;

            Unit candidate = IsValidVictim(owner, source) ? source : null;
            if (candidate == null)
            {
                var hero = sim.GetHero(source);
                if (IsValidVictim(owner, hero))
                    candidate = hero;
            }
            if (candidate == null || !sim.CanAffect(owner, candidate, isDirect: true))
                return false;

            attacker = candidate;
            return true;
        }

        bool MeetsCounterDamageThreshold(float amount)
        {
            if (!(amount > 0f)) return false;
            if (CounterMinDamage <= 0f || amount >= CounterMinDamage - 1e-4f) return true;
            return CounterAccumulatedDamage > 0f && AccumulatedDamage + amount >= CounterAccumulatedDamage - 1e-4f;
        }

        internal override bool WillInterceptDamage(Simulation sim, Unit owner, Unit source, float expectedDamage = float.PositiveInfinity) =>
            IsEligibleCounterHit(sim, owner, source, expectedDamage, out _)
            && MeetsCounterDamageThreshold(expectedDamage);

        internal override bool TryInterceptDamage(Simulation sim, Unit owner, Unit source, float amount)
        {
            if (!IsEligibleCounterHit(sim, owner, source, amount, out var attacker))
                return false;
            if (!MeetsCounterDamageThreshold(amount))
            {
                if (CounterAccumulatedDamage > 0f)
                    AccumulatedDamage = Math.Min(CounterAccumulatedDamage, AccumulatedDamage + amount);
                return false;
            }

            AccumulatedDamage = 0f;
            counterBlockTick = sim.Tick;
            counterTargetId = attacker.Id;

            Stage = PureNanayaComboStage.None;
            StanceRemaining = 0f;

            var dir = Simulation.SafeDirection(owner.Position, attacker.Position, owner.Facing, out _);
            if (CombatLevel > 0)
            {
                int lvl = Simulation.BoostCombatLevel(owner, CombatLevel, out int clampDelta);
                float estDmg = MathF.Max(1f, RawDamage(owner));
                var def = sim.ResolveDefense(attacker, lvl, dir, owner.Position, canParry: false, out _, attacker.Position,
                    blockedDamage: estDmg, attackerAbility: this, attacker: owner, attackLevelClampDelta: clampDelta,
                    isUnitTargeted: true);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                {
                    PhaseFlags = 0u;
                    EmitCue(sim, owner, CueBlocked, attacker.Position);
                    return true;
                }
            }

            StartCombo(sim, owner, attacker, dir);
            return true;
        }

        void StartCombo(Simulation sim, Unit caster, Unit victim, Vector2 dir)
        {
            if (sim.Rounds.Enabled && !sim.Wtf)
                UsedThisRound = true;

            // Cancel any in-flight Nanaya/Tohno skills / casts / dashes / stuns on caster before locking into cutscene.
            if (caster.Casting != null)
                sim.CancelCast(caster, startCooldown: false);
            if (caster.Dash != null)
                sim.EndDash(caster, DashEnd.Interrupted);
            caster.MoveTarget = null;
            caster.Knockback = null;
            caster.LockRemaining = 0f;
            caster.AttackWardId = -1;
            caster.AttackSwingRemaining = 0f;
            caster.ClearPendingItem();
            caster.ClearPendingCast();
            caster.ClearBufferedOrders();
            NanayaW.Of(caster)?.CancelActive(sim, caster);
            NanayaE.Of(caster)?.CancelActive(sim, caster);
            NanayaR.Of(caster)?.CancelActive(sim, caster);
            NanayaF.Of(caster)?.CancelActive(sim, caster);
            NanayaQ2.Of(caster)?.CancelActive(sim, caster);
            NanayaE2.Of(caster)?.CancelActive(sim, caster);
            TrueTohnoT.Of(caster)?.CancelActive(sim, caster);
            TohnoShikiW.Of(caster)?.CancelActive(sim, caster);
            TohnoShikiE.Of(caster)?.CancelActive(sim, caster);
            TohnoShikiR.Of(caster)?.CancelActive(sim, caster);
            SatsujinkiF.Of(caster)?.CancelActive(sim, caster);
            if (sim.IsAuthority)
                caster.modifiers.RemoveAll(m => m is StunModifier);

            // G combo privilege: cleanly end enemy active combos before locking victim.
            sim.ForceEndHeroCombos(victim);
            victim.MoveTarget = null;
            victim.Knockback = null;
            victim.AttackWardId = -1;
            victim.AttackSwingRemaining = 0f;
            sim.CancelCast(victim, startCooldown: false);
            sim.EndDash(victim, DashEnd.Interrupted);

            var casterPos = sim.Nav != null && sim.Nav.IsLoaded ? sim.SettleOnNav(caster.Position) : caster.Position;
            var victimPos = sim.Nav != null && sim.Nav.IsLoaded ? sim.SettleOnNav(victim.Position) : victim.Position;
            dir = Simulation.SafeDirection(casterPos, victimPos, dir, out _);

            var desiredLand = victimPos + dir * (LandingPastVictimWc3 * Wc3ToSim);
            var landPos = sim.Nav != null && sim.Nav.IsLoaded
                ? sim.ClampBlink(victimPos, desiredLand)
                : desiredLand;
            if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.IsWalkablePoint(landPos.X, landPos.Y))
                landPos = sim.SettleOnNav(landPos);

            caster.Position = casterPos;
            victim.Position = victimPos;
            for (int h = 0; h < caster.history.Length; h++) caster.history[h] = casterPos;
            for (int h = 0; h < victim.history.Length; h++) victim.history[h] = victimPos;
            Simulation.Face(caster, dir, instant: true);
            Simulation.Face(victim, -dir, instant: true);

            Stage = PureNanayaComboStage.Opener;
            StanceRemaining = 0f;
            VictimId = victim.Id;
            StageTicks = 0;
            TotalTicks = 0;
            CasterAnchorPos = casterPos;
            VictimPos = victimPos;
            LandingPos = landPos;
            FacingDir = dir;
            PhaseFlags &= FlagLinkedOtherGWasReady;

            if (sim.IsAuthority)
            {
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

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt)
        {
            if (Active) End(sim, caster);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!Active) return;

            if (caster == null || !caster.IsAlive)
            {
                End(sim, caster);
                return;
            }

            if (Stage == PureNanayaComboStage.Stance)
            {
                if (!TohnoShikiD.HasPureNanayaPowers(caster) || !TohnoShikiD.IsNanayaStance(caster) || caster.IsHiddenFromMap)
                {
                    End(sim, caster);
                    return;
                }
                StanceRemaining = Math.Max(0f, StanceRemaining - dt);
                if (StanceRemaining <= 1e-5f)
                {
                    Stage = PureNanayaComboStage.None;
                    AccumulatedDamage = 0f;
                    PhaseFlags = 0u;
                }
                return;
            }

            var victim = VictimId >= 0 ? sim.GetUnit(VictimId) : null;
            if (victim == null || !victim.IsAlive)
            {
                End(sim, caster);
                return;
            }

            if (dt > 0f)
            {
                StageTicks++;
                TotalTicks++;
            }

            KeepUnitsAnchored(caster, victim);

            switch (Stage)
            {
                case PureNanayaComboStage.Opener:
                    if (StageTicks >= OpenerTicks)
                    {
                        Stage = PureNanayaComboStage.ThrowSetup;
                        StageTicks = 0;
                    }
                    break;

                case PureNanayaComboStage.ThrowSetup:
                    if ((PhaseFlags & FlagThrowCut) == 0 && StageTicks >= ThrowCutRelTicks)
                    {
                        PhaseFlags |= FlagThrowCut;
                        EmitCue(sim, caster, CueThrowSetup, CasterAnchorPos);
                    }
                    if ((PhaseFlags & FlagClone2Fade) == 0 && StageTicks >= Clone2FadeRelTicks)
                    {
                        PhaseFlags |= FlagClone2Fade;
                    }
                    if (StageTicks >= ThrowSetupTicks)
                    {
                        Stage = PureNanayaComboStage.AerialHold;
                        StageTicks = 0;
                        KeepUnitsAnchored(caster, victim);
                        EmitCue(sim, caster, CueAerialCatch, VictimPos);
                    }
                    break;

                case PureNanayaComboStage.AerialHold:
                    if (StageTicks >= AerialHoldTicks)
                    {
                        Stage = PureNanayaComboStage.NeckSnap;
                        StageTicks = 0;
                        EmitCue(sim, caster, CueNeckSnap, VictimPos);
                    }
                    break;

                case PureNanayaComboStage.NeckSnap:
                    if ((PhaseFlags & FlagFlashSfx) == 0 && StageTicks >= FlashSfxRelTicks)
                    {
                        PhaseFlags |= FlagFlashSfx;
                        EmitCue(sim, caster, CueFlashSfx, VictimPos);
                    }
                    if (StageTicks >= NeckSnapTicks)
                    {
                        Stage = PureNanayaComboStage.LandFinish;
                        StageTicks = 0;
                        KeepUnitsAnchored(caster, victim);
                        EmitCue(sim, caster, CueLand, LandingPos);
                    }
                    break;

                case PureNanayaComboStage.LandFinish:
                    if (StageTicks >= LandFinishTicks)
                    {
                        ApplyFinishImpact(sim, caster, victim);
                        End(sim, caster, completedNormally: true);
                    }
                    break;
            }
        }

        void KeepUnitsAnchored(Unit caster, Unit victim)
        {
            var dir = Simulation.SafeForwardOr(FacingDir, caster.Facing);
            FacingDir = dir;

            Vector2 casterPos = Stage switch
            {
                PureNanayaComboStage.Opener or PureNanayaComboStage.ThrowSetup => CasterAnchorPos,
                PureNanayaComboStage.AerialHold or PureNanayaComboStage.NeckSnap => VictimPos,
                PureNanayaComboStage.LandFinish => LandingPos,
                _ => caster.Position,
            };

            caster.Position = casterPos;
            caster.MoveTarget = null;
            caster.Knockback = null;
            Simulation.Face(caster, dir, instant: true);

            victim.Position = VictimPos;
            victim.MoveTarget = null;
            victim.Knockback = null;
            Simulation.Face(victim, -dir, instant: true);
        }

        void ApplyFinishImpact(Simulation sim, Unit caster, Unit victim)
        {
            if (sim == null || !sim.IsAuthority || caster == null || victim == null || !victim.IsAlive)
                return;

            bool wasHeroAlive = victim.Kind == UnitKind.Hero && victim.IsAlive;
            using (sim.BeginAbilityDamageScope(caster, this))
            {
                float dmg = RawDamage(caster);
                if (dmg > 0f)
                    sim.ApplyDamage(caster, victim, dmg, isDirect: true, triggerReactions: false);
            }
            if (wasHeroAlive && !victim.IsAlive)
                TryRefundLinkedSatsujinkiOtherG(sim, caster);
        }

        void End(Simulation sim, Unit caster, bool completedNormally = false)
        {
            var prevStage = Stage;
            bool wasCutscene = IsCutsceneStage;
            int prevVictimId = VictimId;
            var prevVictimPos = VictimPos;
            var prevLandingPos = LandingPos;

            Stage = PureNanayaComboStage.None;
            StanceRemaining = 0f;
            AccumulatedDamage = 0f;
            VictimId = -1;
            StageTicks = 0;
            TotalTicks = 0;
            PhaseFlags = 0u;

            if (!wasCutscene)
                return;

            if (sim != null && prevVictimId >= 0)
            {
                var victim = sim.GetUnit(prevVictimId);
                if (victim != null && victim.IsAlive)
                {
                    if (sim.IsAuthority)
                    {
                        for (int i = victim.modifiers.Count - 1; i >= 0; i--)
                        {
                            var m = victim.modifiers[i];
                            if ((m is StunModifier || m is RevokeModifier) && (caster == null || m.Caster == caster))
                                victim.modifiers.RemoveAt(i);
                        }
                        if (completedNormally && PostStunDuration > 0f && caster != null)
                        {
                            using (sim.BeginAbilityDamageScope(caster, this))
                                sim.ApplyModifier<StunModifier>(victim, caster, PostStunDuration, isDirect: true);
                        }
                    }
                    var landedVictim = sim.Nav != null && sim.Nav.IsLoaded
                        ? sim.FindClearSpace(victim, sim.SettleOnNav(prevVictimPos))
                        : sim.FindClearSpace(victim, prevVictimPos);
                    victim.Position = landedVictim;
                }
            }

            if (sim != null && caster != null && caster.IsAlive)
            {
                var targetPos = completedNormally ? prevLandingPos : caster.Position;
                caster.Position = sim.Nav != null && sim.Nav.IsLoaded
                    ? sim.FindClearSpace(caster, sim.SettleOnNav(targetPos))
                    : sim.FindClearSpace(caster, targetPos);
                for (int h = 0; h < caster.history.Length; h++) caster.history[h] = caster.Position;
            }

            if (sim != null && caster != null && prevStage != PureNanayaComboStage.None)
                EmitCue(sim, caster, CueEnd, prevVictimPos);
        }

        static bool IsValidVictim(Unit caster, Unit u) =>
            caster != null && u != null && u.IsAlive && u.Id != caster.Id && caster.IsHostile(u)
            && (u.Kind == UnitKind.Hero || (u.Kind == UnitKind.Master && u.MasterState == MasterState.Active))
            && !u.IsProtected && !u.IsHiddenFromMap && !u.IsComboProtected && !u.IsComboAnchored;

        internal override void CancelActive(Simulation sim, Unit caster) => End(sim, caster);

        internal override void ForceEndCombo(Simulation sim, Unit caster)
        {
            if (caster != null && caster.Casting == this) sim.CancelCast(caster, startCooldown: false);
            End(sim, caster);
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
            counterBlockTick = -1;
            counterTargetId = -1;
        }

        internal override bool HasSnapshotState => Stage != PureNanayaComboStage.None || AccumulatedDamage > 0f || UsedThisRound || PhaseFlags != 0u;

        internal override void ResetSnapshotState()
        {
            Stage = PureNanayaComboStage.None;
            StanceRemaining = 0f;
            AccumulatedDamage = 0f;
            VictimId = -1;
            StageTicks = 0;
            TotalTicks = 0;
            CasterAnchorPos = default;
            VictimPos = default;
            LandingPos = default;
            FacingDir = Vector2.UnitX;
            PhaseFlags = 0u;
            UsedThisRound = false;
            counterBlockTick = -1;
            counterTargetId = -1;
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(StanceRemaining);
            w.Write(AccumulatedDamage);
            w.Write(VictimId);
            w.Write(StageTicks);
            w.Write(TotalTicks);
            w.Write(CasterAnchorPos.X); w.Write(CasterAnchorPos.Y);
            w.Write(VictimPos.X); w.Write(VictimPos.Y);
            w.Write(LandingPos.X); w.Write(LandingPos.Y);
            w.Write(FacingDir.X); w.Write(FacingDir.Y);
            w.Write(PhaseFlags);
            w.Write(UsedThisRound);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            Stage = (PureNanayaComboStage)r.ReadByte();
            StanceRemaining = r.ReadSingle();
            AccumulatedDamage = r.ReadSingle();
            VictimId = r.ReadInt32();
            StageTicks = r.ReadInt32();
            TotalTicks = r.ReadInt32();
            CasterAnchorPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            VictimPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            LandingPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            FacingDir = new Vector2(r.ReadSingle(), r.ReadSingle());
            PhaseFlags = r.ReadUInt32();
            UsedThisRound = r.ReadBoolean();
            counterBlockTick = -1;
            counterTargetId = -1;

            if ((byte)Stage > (byte)PureNanayaComboStage.LandFinish
                || !float.IsFinite(StanceRemaining) || StanceRemaining < 0f || StanceRemaining > 10f
                || !float.IsFinite(AccumulatedDamage) || AccumulatedDamage < 0f || AccumulatedDamage > 10000f
                || VictimId < -1 || VictimId >= sim.Units.Count
                || StageTicks < 0 || StageTicks > 600
                || TotalTicks < 0 || TotalTicks > 600
                || !Simulation.IsFinite(CasterAnchorPos)
                || !Simulation.IsFinite(VictimPos)
                || !Simulation.IsFinite(LandingPos)
                || !Simulation.IsFinite(FacingDir))
            {
                throw new InvalidDataException("Bad PureNanayaCombo state.");
            }
        }
    }
}
