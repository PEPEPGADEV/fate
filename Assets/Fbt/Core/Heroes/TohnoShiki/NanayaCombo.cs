using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum NanayaComboStage : byte
    {
        None = 0,
        Act1Opener = 1,        // 0.00 -> 1.60 s
        Act1SoloSlashes = 2,   // 1.60 -> 8.30 s
        Act1DualOrbit = 3,     // 8.30 -> 11.40 s (WC3 raw 8.30 -> 11.40, skips 11.40 -> 14.00)
        Act1LeapAndCross = 4,  // 11.40 -> 16.00 s (WC3 raw 14.00 -> 18.60)
        Act2AerialBarrage = 5, // 16.00 -> 20.00 s (WC3 Act 2 0.00 -> 4.00)
        Act2Execution = 6,     // 20.00 -> 23.00 s (WC3 Act 2 4.00 -> 7.00)
    }

    /// <summary>
    /// Nanaya Shiki G4 combo (<c>nanaya_combo</c>, WC3 <c>A0EF</c> — Nanaya·Somyungcham / Sword of Shadows):
    /// exact 1-to-1 <c>23.00 s</c> (<c>16.00 s</c> Act 1 + <c>7.00 s</c> Act 2) unit-targeted LVL 4 cinematic
    /// execution unlocked in Nanaya stance (slot G via <see cref="TohnoShikiD"/>). Once per round in round matches
    /// (bypassed in WTF). All hits before the <c>22.10 s</c> ground impact are non-lethal; the <c>22.10 s</c> slam
    /// is lethal and applies <see cref="PostStunDuration"/> (<c>2.0 s</c>) on survival.
    /// </summary>
    public sealed class NanayaCombo : Ability
    {
        public const string AbilityName = "nanaya_combo";
        public const float Wc3ToSim = 0.65f;

        public const int CueStart = 1;             // 0.00 s
        public const int CueCloneSpawn = 2;        // 1.60, 2.70, 3.70, 4.70, 5.40, 6.20, 6.90, 7.60 s
        public const int CueSoloStrike = 3;        // 2.10, 3.10, 4.10, 5.10, 5.80, 6.60, 7.30, 8.00 s
        public const int CueOrbitStart = 4;        // 8.30 s
        public const int CueOrbitTick = 5;         // 8.30 -> 11.34 s (20 ticks, every 0.16 s)
        public const int CueConvergeBackstep = 6;  // 11.40 s (raw 14.00)
        public const int CueConvergeLeap = 7;      // 12.70 s (raw 15.30)
        public const int CueCrossSlash = 8;        // 15.10 s (raw 17.70)
        public const int CueAct1BloodLaunch = 9;   // 16.00 s (raw 18.60)
        public const int CueAct2Peak = 10;         // 17.00 s (Act 2 1.00)
        public const int CueAerialTick = 11;       // 16.90 -> 19.94 s (20 ticks, every 0.16 s)
        public const int CueFinalSlash = 12;       // 20.00 s (Act 2 4.00)
        public const int CueFinalBlood = 13;       // 21.00 s (Act 2 5.00)
        public const int CueGroundSlamStart = 14;  // 21.90 s (Act 2 5.90)
        public const int CueGroundImpact = 15;     // 22.10 s (Act 2 6.10)
        public const int CueEnd = 16;              // 23.00 s (Act 2 7.00)
        public const int CueBlocked = 17;

        public const int SoloCount = 8;
        public const int OrbitTickCount = 20;
        public const int AerialTickCount = 20;

        public const uint FlagConvergeLeap = 1u << 0;
        public const uint FlagCrossSlash = 1u << 1;
        public const uint FlagAct2Peak = 1u << 2;
        public const uint FlagFinalBlood = 1u << 3;
        public const uint FlagGroundSlamStart = 1u << 4;
        public const uint FlagGroundImpact = 1u << 5;

        // Exact WC3 Act 1 timings relative to stage start (1.60 s wall).
        static readonly float[] CloneSpawnTimes = { 0.00f, 1.10f, 2.10f, 3.10f, 3.80f, 4.60f, 5.30f, 6.00f };
        static readonly float[] SoloStrikeTimes = { 0.50f, 1.50f, 2.50f, 3.50f, 4.20f, 5.00f, 5.70f, 6.40f };

        const float Act1OpenerDuration = 1.60f;
        const float Act1SoloDuration = 6.70f;       // 1.60 -> 8.30 s
        const float Act1OrbitDuration = 3.10f;      // 8.30 -> 11.40 s
        const float Act1LeapCrossDuration = 4.60f;  // 11.40 -> 16.00 s
        const float Act2AerialDuration = 4.00f;     // 16.00 -> 20.00 s
        const float Act2ExecutionDuration = 3.00f;  // 20.00 -> 23.00 s

        const float OrbitTickInterval = 0.16f;
        const float AerialTickStart = 0.90f;        // 16.90 s wall
        const float AerialTickInterval = 0.16f;

        const float ConvergeLeapTime = 1.30f;       // 12.70 s wall (raw 15.30)
        const float CrossSlashTime = 3.70f;         // 15.10 s wall (raw 17.70)
        const float Act2PeakTime = 1.00f;           // 17.00 s wall (Act 2 1.00)
        const float FinalBloodTime = 1.00f;         // 21.00 s wall (Act 2 5.00)
        const float GroundSlamStartTime = 1.90f;    // 21.90 s wall (Act 2 5.90)
        const float GroundImpactTime = 2.10f;       // 22.10 s wall (Act 2 6.10)

        const float AnchorOffsetFromVictimWc3 = 175f;
        const float RevealOffsetBehindVictimWc3 = 200f;
        const float LaunchHeight1Wc3 = 1000f;
        const float LaunchTime1 = 2.00f;
        const float LinearRisePerSecWc3 = 150f;     // +3.00 WC3 u per 0.02 s (post Break_Pak at Act 2 t=1.00)
        const float LaunchPeakHeightWc3 = 1000f;    // Parabolic_Strike_System overwrites FlyHeight until Break_Pak at Act 2 t=1.00
        const float BaseHeightAtExecWc3 = 1450f;    // 1000 + 150*3.0 at Act 2 t=4.00
        const float LaunchHeight2Wc3 = 300f;
        const float LaunchTime2 = 0.80f;
        const float GroundSlamDuration = 0.20f;

        public int CombatLevel { get; private set; } = 4;
        public float CastRange { get; private set; } = 220f;
        public float SoloStrikeAgiMult { get; private set; } = 0.25f;
        public float OrbitTickAgiMult { get; private set; } = 0.10f;
        public float CrossBurstAgiMult { get; private set; } = 1.50f;
        public float AerialTickAgiMult { get; private set; } = 0.10f;
        public float Act2SlashAgiMult { get; private set; } = 0.60f;
        public float Act2BloodBurstAgiMult { get; private set; } = 1.00f;
        public float FinalAgiMult { get; private set; } = 4.00f;
        public float PostStunDuration { get; private set; } = 2.00f;

        public NanayaComboStage Stage { get; private set; }
        public int VictimId { get; private set; } = -1;
        public float StageElapsed { get; private set; }
        public float TotalElapsed { get; private set; }
        public Vector2 CasterAnchorPos { get; private set; }
        public Vector2 VictimPos { get; private set; }
        public Vector2 FacingDir { get; private set; } = Vector2.UnitX;
        public int HitsDone { get; private set; }
        public int CloneSpawnIndex { get; private set; }
        public int OrbitTicksDone { get; private set; }
        public int AerialTicksDone { get; private set; }
        public uint PhaseFlags { get; private set; }
        public bool UsedThisRound { get; private set; }

        public bool Active => Stage != NanayaComboStage.None;
        public bool IsCutsceneStage => Stage >= NanayaComboStage.Act1Opener && Stage <= NanayaComboStage.Act2Execution;
        public bool IsVictimHeld => VictimId >= 0 && IsCutsceneStage;

        public float PeakHeight => (BaseHeightAtExecWc3 + LaunchHeight2Wc3) * Wc3ToSim; // 1750 * 0.65 = 1137.5 sim u
        public float TotalDuration =>
            Act1OpenerDuration + Act1SoloDuration + Act1OrbitDuration + Act1LeapCrossDuration
            + Act2AerialDuration + Act2ExecutionDuration; // 23.00 s

        public float TotalAgiMult =>
            SoloCount * SoloStrikeAgiMult
            + OrbitTickCount * OrbitTickAgiMult
            + CrossBurstAgiMult
            + AerialTickCount * AerialTickAgiMult
            + Act2SlashAgiMult
            + Act2BloodBurstAgiMult
            + FinalAgiMult;

        public static NanayaCombo Of(Unit unit) => unit?.FindAbility<NanayaCombo>();

        public static NanayaCombo FromData()
        {
            var kv = HeroData.Ability(AbilityName);
            var v = Kv1.Block(kv, "AbilityValues");
            float F(string key, float def) => Kv1.Float(v, key, def);
            return new NanayaCombo
            {
                CombatLevel = Math.Max(1, (int)MathF.Round(Kv1.Float(kv, "CombatLevel", 4f))),
                CastTime = Math.Max(0.02f, F("custom_cast_time", 0.14f)),
                Cooldown = Math.Max(1f, F("custom_cooldown", 320.0f)),
                CastRange = Math.Max(80f, F("cast_range", 220f)),
                SoloStrikeAgiMult = Math.Max(0f, F("solo_strike_agi_mult", 0.25f)),
                OrbitTickAgiMult = Math.Max(0f, F("orbit_tick_agi_mult", 0.10f)),
                CrossBurstAgiMult = Math.Max(0f, F("cross_burst_agi_mult", 1.50f)),
                AerialTickAgiMult = Math.Max(0f, F("aerial_tick_agi_mult", 0.10f)),
                Act2SlashAgiMult = Math.Max(0f, F("act2_slash_agi_mult", 0.60f)),
                Act2BloodBurstAgiMult = Math.Max(0f, F("act2_blood_burst_agi_mult", 1.00f)),
                FinalAgiMult = Math.Max(0f, F("final_agi_mult", 4.00f)),
                PostStunDuration = Math.Max(0f, F("post_stun_duration", 2.00f)),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override bool IsCombo => true;
        public override bool RequiresUnitTarget => true;
        public override float UnitCastRange => CastRange;
        public override float RangeHint => CastRange;
        public override Ability AltSlotAbility(Simulation sim, Unit caster) => null;
        internal override bool AffectsUnitHeight => true;
        internal override bool CanElevateOtherUnits => true;

        public override bool IsExhausted(Simulation sim, Unit caster) =>
            UsedThisRound && !Active && (sim == null || !sim.Wtf);

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (IsCutsceneStage)
            {
                float total = Math.Max(0.01f, TotalDuration);
                remainingSeconds = Math.Max(0f, total - TotalElapsed);
                return Math.Clamp(remainingSeconds / total, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
            IsValidVictim(caster, target.Unit) && (sim == null || sim.CanAffect(caster, target.Unit, isDirect: true));

        protected internal override bool CanCast(Simulation sim, Unit caster)
        {
            if (caster == null || !caster.IsAlive || Active || caster.IsHiddenFromMap) return false;
            if (TohnoShikiD.IsPureNanaya(caster)) return false;
            if (sim != null && sim.Rounds.Enabled && UsedThisRound && !sim.Wtf) return false;
            return true;
        }

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target) =>
            IsValidVictim(caster, target.Unit) && (sim == null || sim.CanAffect(caster, target.Unit, isDirect: true));

        internal override bool BlocksActions(Unit caster) => IsCutsceneStage;
        internal override bool BlocksOrder(Unit caster, Order order) =>
            IsCutsceneStage && order.Kind != OrderKind.Aim;
        internal override bool IsComboProtectedActive(Unit caster) => IsCutsceneStage;
        internal override bool IgnoresStunDuringActive(Unit caster) => IsCutsceneStage;
        internal override bool IsComboAnchoredActive(Unit caster) =>
            (caster != null && caster.IsAlive && caster.Casting == this) || IsCutsceneStage;
        internal override bool BlocksTargetKnockback(Unit owner, Unit target) =>
            IsVictimHeld && target != null && target.Id == VictimId;

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit)
        {
            if (unit == null || unit.Id != VictimId) return 0f;

            if (Stage == NanayaComboStage.Act2AerialBarrage)
            {
                float t2 = Math.Clamp(StageElapsed, 0f, Act2AerialDuration);
                if (t2 < Act2PeakTime)
                {
                    float u = t2 / LaunchTime1;
                    return (4f * LaunchHeight1Wc3 * u * (1f - u)) * Wc3ToSim;
                }
                return (LaunchPeakHeightWc3 + LinearRisePerSecWc3 * (t2 - Act2PeakTime)) * Wc3ToSim;
            }

            if (Stage == NanayaComboStage.Act2Execution)
            {
                float tExec = Math.Clamp(StageElapsed, 0f, Act2ExecutionDuration);
                if (tExec < FinalBloodTime)
                    return BaseHeightAtExecWc3 * Wc3ToSim;
                if (tExec < GroundSlamStartTime)
                {
                    float u2 = Math.Clamp((tExec - FinalBloodTime) / LaunchTime2, 0f, 1f);
                    return (BaseHeightAtExecWc3 + 4f * LaunchHeight2Wc3 * u2 * (1f - u2)) * Wc3ToSim;
                }
                if (tExec < GroundImpactTime)
                {
                    float dropT = Math.Clamp((tExec - GroundSlamStartTime) / GroundSlamDuration, 0f, 1f);
                    return BaseHeightAtExecWc3 * (1f - dropT) * Wc3ToSim;
                }
                return 0f;
            }

            return 0f;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var aimPt = caster.CastTarget.Unit != null ? caster.CastTarget.Unit.Position : caster.CastTarget.Point;
            var dir = Simulation.SafeDirection(caster.Position, aimPt, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            caster.MoveTarget = null;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var victim = target.Unit;
            if (sim == null || caster == null || !caster.IsAlive || !IsValidVictim(caster, victim)
                || !sim.CanAffect(caster, victim, isDirect: true))
            {
                return;
            }

            var dir = Simulation.SafeDirection(caster.Position, victim.Position, caster.Facing, out _);
            int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            float estTotal = sim.EstimateHitDamage(caster, victim, caster.Agility * TotalAgiMult, magical: true);
            var def = sim.ResolveDefense(victim, lvl, dir, caster.Position, canParry: false, out _, victim.Position,
                blockedDamage: estTotal, attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
            {
                EmitCue(sim, caster, CueBlocked, victim.Position);
                return;
            }

            StartCombo(sim, caster, victim, dir);
        }

        void StartCombo(Simulation sim, Unit caster, Unit victim, Vector2 dir)
        {
            if (sim.Rounds.Enabled && !sim.Wtf) UsedThisRound = true;

            // Put Mystic Eyes glasses back on cleanly so G4 runs without a hidden +30% amp from Tohno G.
            if (TohnoShikiCombo.IsActive(caster))
                TohnoShikiCombo.Of(caster)?.PutGlassesOn(sim, caster, startCooldown: true);

            // G combo privilege: end enemy active combos cleanly before locking both units.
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
            float anchorDist = AnchorOffsetFromVictimWc3 * Wc3ToSim;
            var desiredAnchor = victimPos - dir * anchorDist;
            var anchorPos = sim.Nav != null && sim.Nav.IsLoaded
                ? sim.ClampBlink(victimPos, desiredAnchor)
                : desiredAnchor;

            victim.Position = victimPos;
            caster.Position = anchorPos;
            for (int h = 0; h < caster.history.Length; h++) caster.history[h] = anchorPos;
            for (int h = 0; h < victim.history.Length; h++) victim.history[h] = victimPos;
            Simulation.Face(caster, dir, instant: true);
            Simulation.Face(victim, -dir, instant: true);

            Stage = NanayaComboStage.Act1Opener;
            VictimId = victim.Id;
            StageElapsed = 0f;
            TotalElapsed = 0f;
            CasterAnchorPos = anchorPos;
            VictimPos = victimPos;
            FacingDir = dir;
            HitsDone = 0;
            CloneSpawnIndex = 0;
            OrbitTicksDone = 0;
            AerialTicksDone = 0;
            PhaseFlags = 0u;

            if (sim.IsAuthority)
            {
                using (sim.BeginAbilityDamageScope(caster, this))
                    sim.ApplyModifier<StunModifier>(victim, caster, TotalDuration + PostStunDuration, isDirect: true);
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

            StageElapsed += dt;
            TotalElapsed += dt;

            if (caster == null || !caster.IsAlive)
            {
                End(sim, caster);
                return;
            }

            var victim = VictimId >= 0 ? sim.GetUnit(VictimId) : null;
            bool afterImpact = Stage == NanayaComboStage.Act2Execution && (PhaseFlags & FlagGroundImpact) != 0;
            if (victim == null || (!victim.IsAlive && !afterImpact))
            {
                End(sim, caster);
                return;
            }

            KeepUnitsAnchored(caster, victim);

            switch (Stage)
            {
                case NanayaComboStage.Act1Opener:
                    if (StageElapsed >= Act1OpenerDuration)
                    {
                        Stage = NanayaComboStage.Act1SoloSlashes;
                        StageElapsed -= Act1OpenerDuration;
                        EmitPendingSoloEvents(sim, caster, victim);
                    }
                    break;
                case NanayaComboStage.Act1SoloSlashes:
                    StepAct1SoloSlashes(sim, caster, victim);
                    break;
                case NanayaComboStage.Act1DualOrbit:
                    StepAct1DualOrbit(sim, caster, victim);
                    break;
                case NanayaComboStage.Act1LeapAndCross:
                    StepAct1LeapAndCross(sim, caster, victim);
                    break;
                case NanayaComboStage.Act2AerialBarrage:
                    StepAct2AerialBarrage(sim, caster, victim);
                    break;
                case NanayaComboStage.Act2Execution:
                    StepAct2Execution(sim, caster, victim);
                    break;
            }
        }

        void KeepUnitsAnchored(Unit caster, Unit victim)
        {
            caster.Position = CasterAnchorPos;
            caster.MoveTarget = null;
            caster.Knockback = null;
            Simulation.Face(caster, FacingDir, instant: true);

            if (victim.IsAlive)
            {
                victim.Position = VictimPos;
                victim.MoveTarget = null;
                victim.Knockback = null;
                Simulation.Face(victim, -FacingDir, instant: true);
            }
        }

        void StepAct1SoloSlashes(Simulation sim, Unit caster, Unit victim)
        {
            EmitPendingSoloEvents(sim, caster, victim);
            if (StageElapsed >= Act1SoloDuration)
            {
                Stage = NanayaComboStage.Act1DualOrbit;
                StageElapsed -= Act1SoloDuration;
                EmitCue(sim, caster, CueOrbitStart, VictimPos);
                StepAct1DualOrbit(sim, caster, victim);
            }
        }

        void EmitPendingSoloEvents(Simulation sim, Unit caster, Unit victim)
        {
            while (CloneSpawnIndex < SoloCount && StageElapsed >= CloneSpawnTimes[CloneSpawnIndex])
            {
                int idx = CloneSpawnIndex++;
                EmitCue(sim, caster, CueCloneSpawn, VictimPos);
                _ = idx;
            }
            while (HitsDone < SoloCount && StageElapsed >= SoloStrikeTimes[HitsDone])
            {
                HitsDone++;
                ApplyNonLethalStageDamage(sim, caster, victim, caster.Agility * SoloStrikeAgiMult);
                EmitCue(sim, caster, CueSoloStrike, VictimPos);
            }
        }

        void StepAct1DualOrbit(Simulation sim, Unit caster, Unit victim)
        {
            while (OrbitTicksDone < OrbitTickCount && StageElapsed >= OrbitTicksDone * OrbitTickInterval)
            {
                OrbitTicksDone++;
                ApplyNonLethalStageDamage(sim, caster, victim, caster.Agility * OrbitTickAgiMult);
                EmitCue(sim, caster, CueOrbitTick, VictimPos);
            }

            if (StageElapsed >= Act1OrbitDuration)
            {
                Stage = NanayaComboStage.Act1LeapAndCross;
                StageElapsed -= Act1OrbitDuration;
                EmitCue(sim, caster, CueConvergeBackstep, VictimPos);
            }
        }

        void StepAct1LeapAndCross(Simulation sim, Unit caster, Unit victim)
        {
            if ((PhaseFlags & FlagConvergeLeap) == 0 && StageElapsed >= ConvergeLeapTime)
            {
                PhaseFlags |= FlagConvergeLeap;
                EmitCue(sim, caster, CueConvergeLeap, VictimPos);
            }
            if ((PhaseFlags & FlagCrossSlash) == 0 && StageElapsed >= CrossSlashTime)
            {
                PhaseFlags |= FlagCrossSlash;
                EmitCue(sim, caster, CueCrossSlash, VictimPos);
            }
            if (StageElapsed >= Act1LeapCrossDuration)
            {
                ApplyNonLethalStageDamage(sim, caster, victim, caster.Agility * CrossBurstAgiMult);
                Stage = NanayaComboStage.Act2AerialBarrage;
                StageElapsed -= Act1LeapCrossDuration;
                EmitCue(sim, caster, CueAct1BloodLaunch, VictimPos);
            }
        }

        void StepAct2AerialBarrage(Simulation sim, Unit caster, Unit victim)
        {
            while (AerialTicksDone < AerialTickCount && StageElapsed >= AerialTickStart + AerialTicksDone * AerialTickInterval)
            {
                AerialTicksDone++;
                ApplyNonLethalStageDamage(sim, caster, victim, caster.Agility * AerialTickAgiMult);
                EmitCue(sim, caster, CueAerialTick, VictimPos);
            }
            if ((PhaseFlags & FlagAct2Peak) == 0 && StageElapsed >= Act2PeakTime)
            {
                PhaseFlags |= FlagAct2Peak;
                EmitCue(sim, caster, CueAct2Peak, VictimPos);
            }
            if (StageElapsed >= Act2AerialDuration)
            {
                ApplyNonLethalStageDamage(sim, caster, victim, caster.Agility * Act2SlashAgiMult);
                // Exact jo_fbt Act 2 t=4.00 (war3map.j:140834-140837): teleport caster +200 WC3 u past victim
                // so caster remains behind victim at 23.00 s end without snapping back.
                var desiredReveal = VictimPos + FacingDir * (RevealOffsetBehindVictimWc3 * Wc3ToSim);
                var revealPos = sim.Nav != null && sim.Nav.IsLoaded
                    ? sim.ClampBlink(VictimPos, desiredReveal)
                    : desiredReveal;
                CasterAnchorPos = revealPos;
                caster.Position = revealPos;
                for (int h = 0; h < caster.history.Length; h++) caster.history[h] = revealPos;

                Stage = NanayaComboStage.Act2Execution;
                StageElapsed -= Act2AerialDuration;
                EmitCue(sim, caster, CueFinalSlash, VictimPos);
            }
        }

        void StepAct2Execution(Simulation sim, Unit caster, Unit victim)
        {
            if ((PhaseFlags & FlagFinalBlood) == 0 && StageElapsed >= FinalBloodTime)
            {
                PhaseFlags |= FlagFinalBlood;
                ApplyNonLethalStageDamage(sim, caster, victim, caster.Agility * Act2BloodBurstAgiMult);
                EmitCue(sim, caster, CueFinalBlood, VictimPos);
            }
            if ((PhaseFlags & FlagGroundSlamStart) == 0 && StageElapsed >= GroundSlamStartTime)
            {
                PhaseFlags |= FlagGroundSlamStart;
                EmitCue(sim, caster, CueGroundSlamStart, VictimPos);
            }
            if ((PhaseFlags & FlagGroundImpact) == 0 && StageElapsed >= GroundImpactTime)
            {
                PhaseFlags |= FlagGroundImpact;
                if (sim.IsAuthority && victim.IsAlive)
                {
                    using (sim.BeginAbilityDamageScope(caster, this))
                    {
                        float finDmg = caster.Agility * FinalAgiMult;
                        if (finDmg > 0f)
                        {
                            float dealt = sim.ApplyMagicalDamage(caster, victim, finDmg, isDirect: true);
                            if (dealt > 0f)
                                TohnoShikiD.NotifySkillHit(sim, caster, victim, this);
                        }
                        float remainHold = Math.Max(0f, Act2ExecutionDuration - GroundImpactTime) + PostStunDuration;
                        if (victim.IsAlive && remainHold > 0f)
                            sim.ApplyModifier<StunModifier>(victim, caster, remainHold, isDirect: true);
                    }
                }
                EmitCue(sim, caster, CueGroundImpact, VictimPos);
            }
            if (StageElapsed >= Act2ExecutionDuration)
                End(sim, caster, completedNormally: true);
        }

        void ApplyNonLethalStageDamage(Simulation sim, Unit caster, Unit victim, float rawDmg)
        {
            if (!sim.IsAuthority || !victim.IsAlive || rawDmg <= 0f || victim.Health <= 1.5f) return;
            using (sim.BeginAbilityDamageScope(caster, this))
            {
                float est = sim.EstimateHitDamage(caster, victim, rawDmg, magical: true);
                float maxSafe = Math.Max(0f, victim.Health - 2f);
                if (est > maxSafe && est > 1e-4f)
                    rawDmg *= (maxSafe / est) * 0.95f;
                if (rawDmg > 1e-3f)
                {
                    float dealt = sim.ApplyMagicalDamage(caster, victim, rawDmg, isDirect: true);
                    if (dealt > 0f)
                        TohnoShikiD.NotifySkillHit(sim, caster, victim, this);
                }
            }
        }

        void End(Simulation sim, Unit caster, bool completedNormally = false)
        {
            var prevStage = Stage;
            int prevVictimId = VictimId;
            var prevVictimPos = VictimPos;

            Stage = NanayaComboStage.None;
            VictimId = -1;
            StageElapsed = 0f;
            TotalElapsed = 0f;
            HitsDone = 0;
            CloneSpawnIndex = 0;
            OrbitTicksDone = 0;
            AerialTicksDone = 0;
            PhaseFlags = 0u;

            if (sim != null && prevVictimId >= 0 && prevStage != NanayaComboStage.None)
            {
                var victim = sim.GetUnit(prevVictimId);
                if (victim != null && victim.IsAlive)
                {
                    if (!completedNormally && sim.IsAuthority)
                    {
                        for (int i = victim.modifiers.Count - 1; i >= 0; i--)
                        {
                            if (victim.modifiers[i] is StunModifier sm && (caster == null || sm.Caster == caster))
                                victim.modifiers.RemoveAt(i);
                        }
                    }
                    if (prevStage == NanayaComboStage.Act2AerialBarrage || prevStage == NanayaComboStage.Act2Execution)
                    {
                        victim.Position = sim.Nav != null && sim.Nav.IsLoaded
                            ? sim.FindClearSpace(victim, sim.SettleOnNav(victim.Position))
                            : sim.FindClearSpace(victim, victim.Position);
                    }
                }
            }

            if (sim != null && caster != null && caster.IsAlive && prevStage == NanayaComboStage.Act2Execution)
            {
                caster.Position = sim.Nav != null && sim.Nav.IsLoaded
                    ? sim.FindClearSpace(caster, sim.SettleOnNav(caster.Position))
                    : sim.FindClearSpace(caster, caster.Position);
            }

            if (sim != null && caster != null && prevStage != NanayaComboStage.None)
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

        internal override bool HasSnapshotState => Stage != NanayaComboStage.None || UsedThisRound;

        internal override void ResetSnapshotState()
        {
            Stage = NanayaComboStage.None;
            VictimId = -1;
            StageElapsed = 0f;
            TotalElapsed = 0f;
            CasterAnchorPos = default;
            VictimPos = default;
            FacingDir = Vector2.UnitX;
            HitsDone = 0;
            CloneSpawnIndex = 0;
            OrbitTicksDone = 0;
            AerialTicksDone = 0;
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
            w.Write(HitsDone);
            w.Write(CloneSpawnIndex);
            w.Write(OrbitTicksDone);
            w.Write(AerialTicksDone);
            w.Write(PhaseFlags);
            w.Write(UsedThisRound);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            Stage = (NanayaComboStage)r.ReadByte();
            VictimId = r.ReadInt32();
            StageElapsed = r.ReadSingle();
            TotalElapsed = r.ReadSingle();
            CasterAnchorPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            VictimPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            FacingDir = new Vector2(r.ReadSingle(), r.ReadSingle());
            HitsDone = r.ReadInt32();
            CloneSpawnIndex = r.ReadInt32();
            OrbitTicksDone = r.ReadInt32();
            AerialTicksDone = r.ReadInt32();
            PhaseFlags = r.ReadUInt32();
            UsedThisRound = r.ReadBoolean();

            if ((byte)Stage > (byte)NanayaComboStage.Act2Execution
                || VictimId < -1 || VictimId >= sim.Units.Count
                || !(StageElapsed >= 0f && StageElapsed <= 15f)
                || !(TotalElapsed >= 0f && TotalElapsed <= 30f)
                || HitsDone < 0 || HitsDone > 64
                || CloneSpawnIndex < 0 || CloneSpawnIndex > SoloCount
                || OrbitTicksDone < 0 || OrbitTicksDone > OrbitTickCount
                || AerialTicksDone < 0 || AerialTicksDone > AerialTickCount
                || !Simulation.IsFinite(CasterAnchorPos)
                || !Simulation.IsFinite(VictimPos)
                || !Simulation.IsFinite(FacingDir))
            {
                throw new InvalidDataException("Bad NanayaCombo state.");
            }
        }
    }
}
