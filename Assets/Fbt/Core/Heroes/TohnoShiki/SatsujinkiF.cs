using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum SatsujinkiFPhase : byte
    {
        None = 0,
        Windup = 1,
        Ascent = 2,
        Dive = 3,
        LandingFreeze = 4,
    }

    /// <summary>
    /// Satsujinki F (<c>satsujinki_f</c>, Death Fissure / Разлом Смерти — faithful 1-to-1 port of
    /// <c>jo_fbt</c> Tohno 100-mana <c>YY_F2</c> / <c>A04D</c>):
    /// crouches through a 0.42 s windup, launches into a high 0.50 s parabolic arc (<c>Ctf_Pak</c>), then dives
    /// straight down over 0.28 s into the target point. On impact, stuns enemies in a 400 u radius for 1.50 s,
    /// holds the landing pose (0.24 s), and cracks the earth. 1.00 s later the fissure erupts: enemies still
    /// inside are swallowed into the void for 5.00 s (<see cref="TohnoVoidBanishModifier"/>), then dropped from
    /// the sky onto a nearby walkable point over 0.50 s for heavy magical damage and a 2.00 s stun.
    /// Hidden from HUD until evolved to Satsujinki (100 Tohno stacks) and active in Tohno stance.
    /// </summary>
    public sealed class SatsujinkiF : Ability
    {
        public const string Name = "satsujinki_f";
        public const int CueWindup = 1;
        public const int CueWindupFlash = 2;
        public const int CueAscent = 3;
        public const int CueDive = 4;
        public const int CueImpact = 5;
        public const int CueFissureErupt = 6;
        public const int CueSkyReappear = 7;
        public const int CueSkySlam = 8;

        public int CombatLevel { get; set; } = 3;
        public float MaxRange { get; private set; } = 900f;
        public float WindupDuration { get; private set; } = 0.42f;
        public float AscentDuration { get; private set; } = 0.50f;
        public float DiveDuration { get; private set; } = 0.28f;
        public float PeakHeight { get; private set; } = 420f;
        public float LandingFreezeDuration { get; private set; } = 0.24f;
        public float ImpactForwardOffset { get; private set; } = 100f;
        public float ImpactRadius { get; private set; } = 400f;
        public float ImpactStunDuration { get; private set; } = 1.50f;
        public float FissureDelay { get; private set; } = 1.00f;
        public float FissureRadius { get; private set; } = 400f;
        public float BanishDuration { get; private set; } = 5.00f;
        public float DropDuration { get; private set; } = 0.50f;
        public float DropStartHeight { get; private set; } = 1600f;
        public float ScatterMinRadius { get; private set; } = 200f;
        public float ScatterMaxRadius { get; private set; } = 850f;
        public float SlamDamageMult { get; private set; } = 4.80f;
        public float SlamStunDuration { get; private set; } = 2.00f;

        public SatsujinkiFPhase Phase { get; internal set; }
        public float Timer { get; internal set; }
        public bool WindupFlashSent { get; internal set; }
        public Vector2 Direction { get; internal set; } = Vector2.UnitX;
        public Vector2 StartPos { get; internal set; }
        public Vector2 ApexPos { get; internal set; }
        public Vector2 TargetPos { get; internal set; }
        public float CasterHeight { get; internal set; }

        // Independent delayed ground fissure (persists after caster unlocks at LandingFreeze end).
        public bool FissurePending { get; internal set; }
        public float FissureTimer { get; internal set; }
        public Vector2 FissureCenter { get; internal set; }
        public Vector2 FissureDir { get; internal set; } = Vector2.UnitX;

        public static SatsujinkiF Of(Unit unit) => unit?.FindAbility<SatsujinkiF>();

        public static SatsujinkiF FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            float scatterMin = Math.Max(0f, Kv1.Float(values, "scatter_min_radius", 200f));
            float scatterMax = Math.Max(scatterMin, Kv1.Float(values, "scatter_max_radius", 850f));
            return new SatsujinkiF
            {
                CombatLevel = Math.Max(1, (int)MathF.Round(Kv1.Float(kv, "CombatLevel", 3f))),
                CastTime = Math.Max(0f, Kv1.Float(values, "custom_cast_time", 0f)),
                Cooldown = Math.Max(0.5f, Kv1.Float(values, "custom_cooldown", 26.0f)),
                MaxRange = Math.Max(100f, Kv1.Float(values, "max_range", 900f)),
                WindupDuration = Math.Max(0.05f, Kv1.Float(values, "windup_duration", 0.42f)),
                AscentDuration = Math.Max(0.05f, Kv1.Float(values, "ascent_duration", 0.50f)),
                DiveDuration = Math.Max(0.05f, Kv1.Float(values, "dive_duration", 0.28f)),
                PeakHeight = Math.Max(50f, Kv1.Float(values, "peak_height", 420f)),
                LandingFreezeDuration = Math.Max(0f, Kv1.Float(values, "landing_freeze_duration", 0.24f)),
                ImpactForwardOffset = Math.Max(0f, Kv1.Float(values, "impact_forward_offset", 100f)),
                ImpactRadius = Math.Max(60f, Kv1.Float(values, "impact_radius", 400f)),
                ImpactStunDuration = Math.Max(0f, Kv1.Float(values, "impact_stun_duration", 1.50f)),
                FissureDelay = Math.Max(0.10f, Kv1.Float(values, "fissure_delay", 1.00f)),
                FissureRadius = Math.Max(60f, Kv1.Float(values, "fissure_radius", 400f)),
                BanishDuration = Math.Clamp(Kv1.Float(values, "banish_duration", 5.00f), 0.5f, 15f),
                DropDuration = Math.Clamp(Kv1.Float(values, "drop_duration", 0.50f), 0.1f, 3f),
                DropStartHeight = Math.Clamp(Kv1.Float(values, "drop_start_height", 1600f), 200f, 5000f),
                ScatterMinRadius = scatterMin,
                ScatterMaxRadius = scatterMax,
                SlamDamageMult = Math.Max(0f, Kv1.Float(values, "slam_damage_mult", 4.80f)),
                SlamStunDuration = Math.Max(0f, Kv1.Float(values, "slam_stun_duration", 2.00f)),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => MaxRange;
        public override float AreaHint => ImpactRadius;
        public override bool AimOnHudClick => true;
        public override Ability AltSlotAbility(Simulation sim, Unit caster) => null;

        public float RawSlamDamage(Unit caster) => (caster?.Agility ?? 0f) * SlamDamageMult;

        const float AscentHorizontalFrac = 0.50f / 1.40f; // Exact jo_fbt YY_F2 Ctf_Pak parabola (0.50 s of 1.40 s arc)
        const float AscentParabolaPeakFactor = AscentHorizontalFrac * (1f - AscentHorizontalFrac);

        public override bool SuppressesDefaultCastClip(Unit caster) => true;

        // Slot F shows SatsujinkiF in Satsujinki Tohno stance and NanayaF in PureNanaya form (hidden otherwise).
        internal override bool IsHiddenSlot(Unit caster) =>
            !(TohnoShikiD.IsPureNanaya(caster) || (TohnoShikiD.IsSatsujinki(caster) && !TohnoShikiD.IsNanayaStance(caster)));

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            TohnoShikiD.IsSatsujinki(caster) && !TohnoShikiD.IsNanayaStance(caster);

        internal override bool AffectsUnitHeight => true;
        // Exact jo_fbt YY_F2 (L59336..L58750): untargetable / AoE-immune ('A009') from windup start through landing.
        internal override bool IsDirectOnlyActive(Unit caster) =>
            Phase == SatsujinkiFPhase.Windup || Phase == SatsujinkiFPhase.Ascent || Phase == SatsujinkiFPhase.Dive;
        internal override bool BlocksActions(Unit caster) => Phase != SatsujinkiFPhase.None;

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit) =>
            Phase != SatsujinkiFPhase.None && unit == owner ? Math.Max(0f, CasterHeight) : 0f;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var rawDelta = target.Point - caster.Position;
            float dist = rawDelta.Length();
            var dir = dist > 1e-4f ? rawDelta / dist : Simulation.SafeForward(caster);
            float clampedDist = Math.Min(dist, MaxRange);
            var desiredTarget = caster.Position + dir * clampedDist;
            var safeTarget = sim.ClampBlink(caster.Position, desiredTarget);

            Simulation.Face(caster, dir, instant: true);
            caster.MoveTarget = null;
            caster.Knockback = null;

            Phase = SatsujinkiFPhase.Windup;
            Timer = 0f;
            WindupFlashSent = false;
            Direction = dir;
            StartPos = caster.Position;
            TargetPos = safeTarget;
            ApexPos = Vector2.Lerp(StartPos, TargetPos, AscentHorizontalFrac);
            CasterHeight = 0f;

            EmitCue(sim, caster, CueWindup, caster.Position);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            StepPendingFissure(sim, caster, dt);

            if (Phase == SatsujinkiFPhase.None) return;

            if (!caster.IsAlive || caster.IsStunned)
            {
                AbortLeapAndReset(sim, caster);
                return;
            }

            switch (Phase)
            {
                case SatsujinkiFPhase.Windup:
                    StepWindup(sim, caster, dt);
                    break;
                case SatsujinkiFPhase.Ascent:
                    StepAscent(sim, caster, dt);
                    break;
                case SatsujinkiFPhase.Dive:
                    StepDive(sim, caster, dt);
                    break;
                case SatsujinkiFPhase.LandingFreeze:
                    StepLandingFreeze(dt);
                    break;
            }
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt)
        {
            StepPendingFissure(sim, caster, dt);
        }

        void StepWindup(Simulation sim, Unit caster, float dt)
        {
            Timer += dt;
            if (!WindupFlashSent && Timer >= WindupDuration * 0.85f)
            {
                WindupFlashSent = true;
                EmitCue(sim, caster, CueWindupFlash, caster.Position);
            }
            if (Timer < WindupDuration - 1e-5f) return;

            if (caster.IsRooted)
            {
                ResetLeapState();
                return;
            }

            Phase = SatsujinkiFPhase.Ascent;
            Timer = 0f;
            StartPos = caster.Position;
            ApexPos = Vector2.Lerp(StartPos, TargetPos, AscentHorizontalFrac);
            CasterHeight = 0f;
            EmitCue(sim, caster, CueAscent, caster.Position);
        }

        void StepAscent(Simulation sim, Unit caster, float dt)
        {
            if (caster.IsRooted)
            {
                AbortLeapAndReset(sim, caster);
                return;
            }

            Timer += dt;
            float dur = Math.Max(Simulation.TickDt, AscentDuration);
            float u = Math.Clamp(Timer / dur, 0f, 1f);
            var desired = Vector2.Lerp(StartPos, ApexPos, u);
            caster.Position = StepHorizontallySafe(sim, caster.Position, desired);
            // Exact jo_fbt YY_F2 Ctf_Pak parabola (4 * H * p * (1 - p) over p in [0 .. 0.50/1.40]), normalized to PeakHeight.
            float p = u * AscentHorizontalFrac;
            CasterHeight = PeakHeight * ((p * (1f - p)) / AscentParabolaPeakFactor);

            if (Timer >= dur - 1e-5f)
            {
                Phase = SatsujinkiFPhase.Dive;
                Timer = 0f;
                ApexPos = caster.Position;
                CasterHeight = PeakHeight;
                EmitCue(sim, caster, CueDive, caster.Position);
            }
        }

        void StepDive(Simulation sim, Unit caster, float dt)
        {
            Timer += dt;
            float dur = Math.Max(Simulation.TickDt, DiveDuration);
            float u = Math.Clamp(Timer / dur, 0f, 1f);
            // Exact jo_fbt YY_F2 per-0.02s 1/5 remaining exponential dive, normalized to touch down crisply at dur.
            float raw = 1f - MathF.Pow(0.8f, Math.Min(Timer, dur) / 0.02f);
            float norm = 1f - MathF.Pow(0.8f, dur / 0.02f);
            float ease = norm > 1e-4f ? Math.Clamp(raw / norm, 0f, 1f) : u;
            var desired = Vector2.Lerp(ApexPos, TargetPos, ease);
            caster.Position = StepHorizontallySafe(sim, caster.Position, desired);
            CasterHeight = Math.Max(0f, PeakHeight * (1f - ease));

            if (Timer >= dur - 1e-5f)
            {
                caster.Position = SettleLanding(sim, caster.Position, StartPos);
                CasterHeight = 0f;
                ResolveGroundImpact(sim, caster);

                if (LandingFreezeDuration > 1e-5f)
                {
                    Phase = SatsujinkiFPhase.LandingFreeze;
                    Timer = 0f;
                }
                else
                {
                    ResetLeapState();
                }
            }
        }

        void StepLandingFreeze(float dt)
        {
            Timer += dt;
            if (Timer >= LandingFreezeDuration - 1e-5f)
                ResetLeapState();
        }

        void ResolveGroundImpact(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeForwardOr(Direction, caster.Facing);
            var impactCenter = caster.Position + dir * ImpactForwardOffset;
            int attackLvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);

            bool hitAny = false;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind == UnitKind.Ward) continue;
                if (!sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                var seen = sim.SeenPosition(caster, u);
                if (Vector2.Distance(impactCenter, seen) > ImpactRadius + u.ExtraHullRadius) continue;

                var def = sim.ResolveDefense(u, attackLvl, dir, impactCenter, canParry: false, out _, seen,
                    blockedDamage: 0f, attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                hitAny = true;
                if (ImpactStunDuration > 0f && u.IsAlive)
                    sim.ApplyModifier<StunModifier>(u, caster, ImpactStunDuration, isDirect: false);
            }
            if (hitAny)
                TohnoShikiD.Of(caster)?.ArmStanceCancel(caster);

            FissurePending = true;
            FissureTimer = FissureDelay;
            FissureCenter = impactCenter;
            FissureDir = dir;

            EmitCue(sim, caster, CueImpact, impactCenter);
        }

        void StepPendingFissure(Simulation sim, Unit caster, float dt)
        {
            if (!FissurePending) return;
            FissureTimer -= dt;
            if (FissureTimer > 1e-5f) return;

            FissurePending = false;
            FissureTimer = 0f;
            var center = FissureCenter;
            var dir = Simulation.SafeForwardOr(FissureDir, Vector2.UnitX);

            int attackLvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            float slamRaw = RawSlamDamage(caster);

            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind == UnitKind.Ward) continue;
                if (!sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                if (u.IsComboProtected || u.IsComboAnchored || u.IsAnchored) continue;
                if (Simulation.IgnoresActiveStun(u) || ReactionCharmModifier.IsStunGuarded(u)) continue;
                if (IsProtectedByDash(u, caster, attackLvl)) continue;

                var seen = sim.SeenPosition(caster, u);
                if (Vector2.Distance(center, seen) > FissureRadius + u.ExtraHullRadius) continue;

                var def = sim.ResolveDefense(u, attackLvl, dir, center, canParry: false, out _, seen,
                    blockedDamage: sim.EstimateHitDamage(caster, u, slamRaw, magical: true),
                    attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                if (sim.IsAuthority)
                {
                    var dropPos = ComputeDeterministicScatter(sim, center, u.Id);
                    float totalDur = BanishDuration + DropDuration;
                    var banish = sim.ApplyModifier<TohnoVoidBanishModifier>(u, caster, totalDur, isDirect: false);
                    if (banish != null)
                    {
                        banish.Stage = TohnoVoidBanishModifier.StageBanished;
                        banish.BanishDuration = BanishDuration;
                        banish.DropDuration = DropDuration;
                        banish.DropStartHeight = DropStartHeight;
                        banish.SlamDamageRaw = slamRaw;
                        banish.SlamStunDuration = SlamStunDuration;
                        banish.DropPos = dropPos;
                        u.MoveTarget = null;
                        u.Knockback = null;
                        if (u.Casting != null && !u.Casting.IsCombo && !u.Casting.IgnoresStunDuringCast(u))
                            sim.CancelCast(u, startCooldown: true);
                        if (u.Dash != null)
                        {
                            var dashAb = u.Dash.AbilityIndex >= 0 && u.Dash.AbilityIndex < u.abilities.Count
                                ? u.abilities[u.Dash.AbilityIndex]
                                : null;
                            if (dashAb == null || (!dashAb.IsCombo && !dashAb.IgnoresStunDuringDash(u, u.Dash)))
                                sim.EndDash(u, DashEnd.Interrupted);
                        }
                    }
                }
            }

            EmitCue(sim, caster, CueFissureErupt, center);
        }

        static bool IsProtectedByDash(Unit target, Unit attacker, int attackLvl)
        {
            if (target?.Dash == null) return false;
            var dashAb = target.Dash.AbilityIndex >= 0 && target.Dash.AbilityIndex < target.abilities.Count
                ? target.abilities[target.Dash.AbilityIndex]
                : null;
            if (dashAb != null && (dashAb.IsCombo || dashAb.IgnoresStunDuringDash(target, target.Dash)
                || dashAb.DeflectsClashingAttacks(target, target.Dash)))
                return true;
            if (target.Dash.Params.Level > 0)
            {
                int effDashLvl = Simulation.BoostLevelAgainst(target, attacker, target.Dash.Params.Level, 0, minLevel: 1);
                if (effDashLvl > attackLvl)
                    return true;
            }
            return false;
        }

        Vector2 ComputeDeterministicScatter(Simulation sim, Vector2 center, int victimId)
        {
            uint seed = (uint)(sim.Tick * 73856093 ^ victimId * 19349663 ^ 0x5A3F1C9B);
            seed ^= seed >> 16;
            seed *= 0x7FEB352Du;
            seed ^= seed >> 15;
            float angle = (seed & 0xFFFFu) / 65536f * (MathF.PI * 2f);
            float distFrac = ((seed >> 16) & 0xFFFFu) / 65536f;
            float radius = ScatterMinRadius + (ScatterMaxRadius - ScatterMinRadius) * distFrac;
            var desired = center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
            return sim.ClampBlink(center, desired);
        }

        static Vector2 StepHorizontallySafe(Simulation sim, Vector2 from, Vector2 desired)
        {
            if (sim.Nav != null && sim.Nav.IsLoaded)
                return sim.Nav.TraceDashSegment(from, desired, out var safe) ? desired : safe;
            return sim.ClampBlink(from, desired);
        }

        static Vector2 SettleLanding(Simulation sim, Vector2 pos, Vector2 fallback)
        {
            if (sim.Nav != null && sim.Nav.IsLoaded)
                return sim.Nav.IsWalkablePoint(pos.X, pos.Y)
                    ? pos
                    : sim.Nav.SettleDashPosition(pos, fallback);
            return sim.SettleOnNav(pos);
        }

        void AbortLeapAndReset(Simulation sim, Unit caster)
        {
            if (caster != null && sim != null && (Phase == SatsujinkiFPhase.Ascent || Phase == SatsujinkiFPhase.Dive))
                caster.Position = SettleLanding(sim, caster.Position, StartPos);
            ResetLeapState();
        }

        void ResetLeapState()
        {
            Phase = SatsujinkiFPhase.None;
            Timer = 0f;
            WindupFlashSent = false;
            Direction = Vector2.UnitX;
            StartPos = default;
            ApexPos = default;
            TargetPos = default;
            CasterHeight = 0f;
        }

        void ResetAllState()
        {
            ResetLeapState();
            FissurePending = false;
            FissureTimer = 0f;
            FissureCenter = default;
            FissureDir = Vector2.UnitX;
        }

        void EmitCue(Simulation sim, Unit caster, int cueId, Vector2 pos)
        {
            int selfIdx = caster.abilities.IndexOf(this);
            if (selfIdx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, selfIdx, position: pos, secondaryId: cueId);
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) => AbortLeapAndReset(sim, caster);
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ResetLeapState();
        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (Phase != SatsujinkiFPhase.None && displaced == owner && source != this)
                ResetLeapState();
        }
        internal override void CancelActive(Simulation sim, Unit caster) => AbortLeapAndReset(sim, caster);
        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetAllState();

        internal override bool HasSnapshotState => Phase != SatsujinkiFPhase.None || FissurePending;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Phase);
            w.Write(Timer);
            w.Write(WindupFlashSent);
            w.Write(Direction.X);
            w.Write(Direction.Y);
            w.Write(StartPos.X);
            w.Write(StartPos.Y);
            w.Write(ApexPos.X);
            w.Write(ApexPos.Y);
            w.Write(TargetPos.X);
            w.Write(TargetPos.Y);
            w.Write(CasterHeight);
            w.Write(FissurePending);
            w.Write(FissureTimer);
            w.Write(FissureCenter.X);
            w.Write(FissureCenter.Y);
            w.Write(FissureDir.X);
            w.Write(FissureDir.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte phaseRaw = r.ReadByte();
            float timer = r.ReadSingle();
            bool flashSent = r.ReadBoolean();
            var dir = new Vector2(r.ReadSingle(), r.ReadSingle());
            var startPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            var apexPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            var targetPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            float casterH = r.ReadSingle();
            bool fissurePending = r.ReadBoolean();
            float fissureTimer = r.ReadSingle();
            var fissureCenter = new Vector2(r.ReadSingle(), r.ReadSingle());
            var fissureDir = new Vector2(r.ReadSingle(), r.ReadSingle());

            if (phaseRaw > (byte)SatsujinkiFPhase.LandingFreeze
                || !float.IsFinite(timer) || timer < 0f || timer > 60f
                || !Simulation.IsFinite(dir) || dir.LengthSquared() <= 1e-6f
                || !Simulation.IsFinite(startPos) || !Simulation.IsFinite(apexPos) || !Simulation.IsFinite(targetPos)
                || !float.IsFinite(casterH) || casterH < 0f || casterH > 5000f
                || !float.IsFinite(fissureTimer) || fissureTimer < 0f || fissureTimer > 30f
                || !Simulation.IsFinite(fissureCenter)
                || !Simulation.IsFinite(fissureDir) || fissureDir.LengthSquared() <= 1e-6f)
                throw new InvalidDataException("Bad SatsujinkiF state.");

            Phase = (SatsujinkiFPhase)phaseRaw;
            Timer = timer;
            WindupFlashSent = flashSent;
            Direction = Vector2.Normalize(dir);
            StartPos = startPos;
            ApexPos = apexPos;
            TargetPos = targetPos;
            CasterHeight = casterH;
            FissurePending = fissurePending;
            FissureTimer = fissureTimer;
            FissureCenter = fissureCenter;
            FissureDir = Vector2.Normalize(fissureDir);
        }

        internal override void ResetSnapshotState() => ResetAllState();
    }
}
