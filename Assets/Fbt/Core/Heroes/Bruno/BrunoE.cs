using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Live golden zippers (3 rifts) attached across an enemy's torso by Bruno's E («Zipper Split»):
    /// slows movement while armed, then sequentially rips open 3 times (0.20 s apart) for LVL 2 burst damage,
    /// heavy move/dash slow, and 1 separate <see cref="BrunoZipperMarkModifier"/> per rip (3 total with «Unzip your ass»),
    /// triggered either on manual E2 recast or automatically when its timer expires. Dispellable by basic debuff dispels.
    /// </summary>
    public sealed class BrunoBodyZipperModifier : Modifier
    {
        public float TotalDuration { get; internal set; } = 2.4f;
        public float ArmElapsed { get; internal set; }
        public float SlowPercent { get; internal set; } = 25f;
        public int TotalRips { get; internal set; } = 3;
        public int RemainingRips { get; internal set; } = 3;
        public float RipInterval { get; internal set; } = 0.20f;
        public float NextRipDelay { get; internal set; }
        public bool IsDetonating { get; internal set; }
        public bool ManualDetonation { get; internal set; }

        public override float MoveSpeedPercent => IsDetonating ? 0f : -SlowPercent;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;
        internal override bool RemovedOnCasterLoadoutChange => true;
        internal override int DamageRecapAbilityIndex(Unit caster) =>
            caster != null && BrunoE.Of(caster) is Ability e ? caster.abilities.IndexOf(e) : -1;

        public static BrunoBodyZipperModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is BrunoBodyZipperModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (!IsDetonating)
            {
                ArmElapsed += dt;
                Remaining -= dt;
                if (Remaining <= 1e-4f)
                {
                    if (sim != null && unit != null && unit.IsAlive && Caster != null && Caster.IsAlive)
                    {
                        var e = BrunoE.Of(Caster);
                        if (e != null)
                        {
                            e.BeginDetonationSequence(sim, Caster, unit, this, manual: false, removeIfFinished: false);
                            return RemainingRips <= 0 || !unit.IsAlive || !unit.modifiers.Contains(this);
                        }
                    }
                    return true;
                }
                return false;
            }

            if (sim == null || unit == null || !unit.IsAlive || Caster == null || !Caster.IsAlive || RemainingRips <= 0)
                return true;

            float interval = Math.Max(0.02f, RipInterval);
            NextRipDelay -= dt;
            var ownerE = BrunoE.Of(Caster);
            while (NextRipDelay <= 1e-4f && RemainingRips > 0)
            {
                int ripIndex = Math.Max(0, TotalRips - RemainingRips);
                RemainingRips--;
                NextRipDelay += interval;
                ownerE?.DetonateSingleRip(sim, Caster, unit, ripIndex, ManualDetonation);
                if (!unit.IsAlive || !unit.modifiers.Contains(this))
                    return true;
            }

            if (RemainingRips <= 0)
                return true;

            Remaining = Math.Max(0.05f, (RemainingRips - 1) * interval + Math.Max(0f, NextRipDelay));
            return false;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(TotalDuration);
            w.Write(ArmElapsed);
            w.Write(SlowPercent);
            byte flags = 0;
            if (IsDetonating) flags |= 1 << 0;
            if (ManualDetonation) flags |= 1 << 1;
            w.Write(flags);
            w.Write((byte)Math.Clamp(TotalRips, 1, 16));
            w.Write((byte)Math.Clamp(RemainingRips, 0, 16));
            w.Write(RipInterval);
            w.Write(NextRipDelay);
        }

        internal override void Read(BinaryReader r)
        {
            float total = r.ReadSingle();
            float elapsed = r.ReadSingle();
            float slow = r.ReadSingle();
            byte flags = r.ReadByte();
            byte totalRips = r.ReadByte();
            byte remRips = r.ReadByte();
            float interval = r.ReadSingle();
            float nextDelay = r.ReadSingle();
            if (!(total > 0f && total <= 30f)
                || !(elapsed >= 0f && elapsed <= 30f)
                || !(slow >= 0f && slow <= 95f)
                || (flags & ~0x03) != 0
                || totalRips < 1 || totalRips > 16
                || remRips > totalRips
                || !(interval >= 0.01f && interval <= 5f)
                || !(nextDelay >= 0f && nextDelay <= 5f))
                throw new InvalidDataException("Bad BrunoBodyZipperModifier.");
            TotalDuration = total;
            ArmElapsed = elapsed;
            SlowPercent = slow;
            IsDetonating = (flags & (1 << 0)) != 0;
            ManualDetonation = (flags & (1 << 1)) != 0;
            TotalRips = totalRips;
            RemainingRips = remRips;
            RipInterval = interval;
            NextRipDelay = nextDelay;
        }
    }

    /// <summary>
    /// Heavy move-speed and dash-speed slow applied when a <see cref="BrunoBodyZipperModifier"/> rips open.
    /// Dispellable by basic debuff dispels.
    /// </summary>
    public sealed class BrunoZipperRipSlowModifier : Modifier
    {
        public float TotalDuration { get; internal set; } = 1.6f;
        public float MoveSlowPercent { get; internal set; } = 40f;
        public float DashSlowPercent { get; internal set; } = 45f;

        public override float MoveSpeedPercent => -MoveSlowPercent;
        public override float DashSpeedPercent => -DashSlowPercent;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        public static BrunoZipperRipSlowModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is BrunoZipperRipSlowModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(TotalDuration);
            w.Write(MoveSlowPercent);
            w.Write(DashSlowPercent);
        }

        internal override void Read(BinaryReader r)
        {
            float total = r.ReadSingle();
            float moveSlow = r.ReadSingle();
            float dashSlow = r.ReadSingle();
            if (!(total > 0f && total <= 30f)
                || !(moveSlow >= 0f && moveSlow <= 95f)
                || !(dashSlow >= 0f && dashSlow <= 95f))
                throw new InvalidDataException("Bad BrunoZipperRipSlowModifier.");
            TotalDuration = total;
            MoveSlowPercent = moveSlow;
            DashSlowPercent = dashSlow;
        }
    }

    /// <summary>
    /// Recast sub-form on slot E («Расстегнуть!») while an enemy carries Bruno's <see cref="BrunoBodyZipperModifier"/>:
    /// snaps open every marked zipper within range immediately, working even while Sticky Fingers is stunned.
    /// </summary>
    public sealed class BrunoEUnzip : Ability
    {
        public BrunoE Source { get; internal set; }

        public override int BaseCombatLevel => Source != null ? Source.CombatLevel : 2;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, BaseCombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => Source != null ? Source.UnzipRange : 1050f;
        public override bool AimOnHudClick => false;
        public override bool CanBypassCooldown(Unit caster) => true;
        internal override bool IsHiddenSlot(Unit caster) => true;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Source != null && Source.TryGetMarkWindow(sim, caster, out remainingSeconds, out float maxDur) && maxDur > 0f)
                return Math.Clamp(remainingSeconds / maxDur, 0f, 1f);
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster)
        {
            // Base E keeps its own cooldown; snapping E2 does not overwrite it.
            CooldownRemaining = 0f;
        }

        protected internal override bool CanCast(Simulation sim, Unit caster)
        {
            var src = Source ?? BrunoE.Of(caster);
            if (src == null || src.IsDashing) return false;
            if (!BrunoE.CanUseInCurrentBrunoState(caster)) return false;
            return src.HasDetonatableMarkInRange(sim, caster, requireMinDelay: true);
        }

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target)
        {
            var src = Source ?? BrunoE.Of(caster);
            return src != null && src.HasDetonatableMarkInRange(sim, caster, requireMinDelay: false);
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var src = Source ?? BrunoE.Of(caster);
            if (src != null && src.TryGetNearestDetonatableMarkPosition(sim, caster, out var markPos))
            {
                var dir = Simulation.SafeDirection(caster.Position, markPos, caster.Facing, out _);
                Simulation.Face(caster, dir, instant: true);
            }
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var src = Source ?? BrunoE.Of(caster);
            if (src == null || sim == null || caster == null || !caster.IsAlive) return;
            src.DetonateAllInRange(sim, caster, manual: true);
        }
    }

    /// <summary>
    /// Bruno Bucciarati E — Zipper Split («Сквозной разрез»):
    /// Bruno unzips his own torso in half and swiftly glides 600 u toward the cursor (usable even while Sticky Fingers
    /// is stunned), passing through walls and unit bodies under a 360-degree LVL 2 evasive defense.
    /// - Passing through an enemy hero/master deals light LVL 2 magic damage and attaches 3 live 3D golden zippers
    ///   (<see cref="BrunoBodyZipperModifier"/>) across their torso for 2.4 s (-25% move speed).
    /// - Evading an incoming LVL &lt;= 2 attack while split refunds 2.5 s of E cooldown, restores 20% of Bruno's Stand
    ///   Barrier (and resets its regen delay), and if the attacker is within 320 u attaches the 3 body zippers to them too.
    /// - Pressing E again («Расстегнуть!») within 1050 u — or letting the 2.4 s timer expire — sequentially detonates all
    ///   3 zippers with a 0.20 s delay between rips for LVL 2 magic damage (3 × 0.60 = 1.80 × AGI total), a 1.6 s move/dash
    ///   slow (-40% move, -45% dash), and (with «Unzip your ass») 1 separate <see cref="BrunoZipperMarkModifier"/> stack per rip (3 total).
    /// </summary>
    public sealed class BrunoE : Ability
    {
        public const string Name = "bruno_e";

        public const int CueSplitStart = 1;
        public const int CueSplitEnd = 2;
        public const int CueEvadeSuccess = 3;
        public const int CueMarkApplied = 4;
        public const int CueMarkDetonated = 5;
        public const int CueSplitPierced = 6;

        public int CombatLevel { get; set; } = 2;
        public float DashDistance { get; set; } = 600f;
        public float DashSpeed { get; set; } = 1350f;
        public float HitRadius { get; set; } = 82f;
        public float DefenseDuration { get; set; } = 0.30f;
        public float PassDamageMultiplier { get; set; } = 1.00f;
        public float EvadeMarkRadius { get; set; } = 320f;
        public float EvadeCooldownRefund { get; set; } = 2.5f;
        public float EvadeBarrierRestorePercent { get; set; } = 20f;
        public float MarkDuration { get; set; } = 2.4f;
        public float MarkSlowPercent { get; set; } = 25f;
        public float UnzipCastTime { get; set; } = 0.06f;
        public float UnzipMinDelay { get; set; } = 0.18f;
        public float UnzipRange { get; set; } = 1050f;
        public int RipCount { get; set; } = 3;
        public float RipInterval { get; set; } = 0.20f;
        public float RipDamageMultiplier { get; set; } = 1.80f;
        public float RipSlowDuration { get; set; } = 1.6f;
        public float RipMoveSlowPercent { get; set; } = 40f;
        public float RipDashSlowPercent { get; set; } = 45f;

        public BrunoEUnzip UnzipForm { get; internal set; }

        public bool IsDashing { get; internal set; }
        public float DashElapsed { get; internal set; }
        public float DashTotalDuration { get; internal set; }
        public Vector2 DashDirection { get; internal set; } = Vector2.UnitX;
        public bool EvadedThisDash { get; internal set; }
        public bool EvadeRewardGranted { get; internal set; }
        public bool ReplacedBrunoRShield { get; internal set; }

        public static BrunoE Of(Unit unit) => unit?.FindAbility<BrunoE>();

        public static BrunoE FromData()
        {
            var raw = HeroData.HasAbility(Name) ? HeroData.Ability(Name) : null;
            var v = raw != null ? Kv1.Block(raw, "AbilityValues") : null;
            float F(string key, float def) => v != null ? Kv1.Float(v, key, def) : def;
            int lvl = raw != null ? (int)Kv1.Float(raw, "CombatLevel", F("combat_level", 2f)) : 2;
            return new BrunoE
            {
                CombatLevel = Math.Clamp(lvl, 1, 5),
                CastTime = Math.Max(0.01f, F("custom_cast_time", 0.06f)),
                Cooldown = Math.Max(1.0f, F("custom_cooldown", 12.0f)),
                DashDistance = Math.Clamp(F("dash_distance", 600f), 120f, 800f),
                DashSpeed = Math.Clamp(F("dash_speed", 1350f), 500f, 3500f),
                HitRadius = Math.Clamp(F("hit_radius", 82f), 40f, 180f),
                DefenseDuration = Math.Clamp(F("defense_duration", 0.30f), 0.10f, 1.00f),
                PassDamageMultiplier = Math.Max(0f, F("pass_damage_multiplier", 1.00f)),
                EvadeMarkRadius = Math.Clamp(F("evade_mark_radius", 320f), 100f, 700f),
                EvadeCooldownRefund = Math.Max(0f, F("evade_cooldown_refund", 2.5f)),
                EvadeBarrierRestorePercent = Math.Clamp(F("evade_barrier_restore_percent", 20f), 0f, 100f),
                MarkDuration = Math.Clamp(F("mark_duration", 2.4f), 0.5f, 10.0f),
                MarkSlowPercent = Math.Clamp(F("mark_slow_percent", 25f), 0f, 90f),
                UnzipCastTime = Math.Max(0.01f, F("unzip_cast_time", 0.06f)),
                UnzipMinDelay = Math.Clamp(F("unzip_min_delay", 0.18f), 0f, 1.0f),
                UnzipRange = Math.Clamp(F("unzip_range", 1050f), 250f, 2500f),
                RipCount = Math.Clamp((int)MathF.Round(F("rip_count", 3f)), 1, 8),
                RipInterval = Math.Clamp(F("rip_interval", 0.20f), 0.02f, 0.50f),
                RipDamageMultiplier = Math.Max(0f, F("rip_damage_multiplier", 1.80f)),
                RipSlowDuration = Math.Clamp(F("rip_slow_duration", 1.6f), 0.2f, 6.0f),
                RipMoveSlowPercent = Math.Clamp(F("rip_move_slow_percent", 40f), 0f, 90f),
                RipDashSlowPercent = Math.Clamp(F("rip_dash_slow_percent", 45f), 0f, 90f),
            };
        }

        public float EffectiveDashDistance(Unit caster) =>
            DashDistance + (BrunoTalents.HasCleanSplit(caster) ? BrunoTalents.CleanSplitEDashDistanceBonus : 0f);

        public float EffectiveRipDamageMultiplier(Unit caster) =>
            RipDamageMultiplier + (BrunoTalents.HasCleanSplit(caster) ? BrunoTalents.CleanSplitE2RipAgiBonus : 0f);

        public float EffectivePerRipDamageMultiplier(Unit caster) =>
            EffectiveRipDamageMultiplier(caster) / Math.Max(1, RipCount);

        public float EffectiveRipSlowDuration(Unit caster) =>
            RipSlowDuration + (BrunoTalents.HasCleanSplit(caster) ? BrunoTalents.CleanSplitE2SlowDurationBonus : 0f);

        public int EffectiveDefenseLevel(Unit caster) =>
            Simulation.BoostDefenseLevel(caster, CombatLevel);

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => DashDistance;
        public override float RangeHintFor(Unit caster) => EffectiveDashDistance(caster);
        public override bool AimOnHudClick => true;
        internal override bool HasActiveForm => UnzipForm != null;

        internal static bool CanUseInCurrentBrunoState(Unit caster)
        {
            if (caster == null || !caster.IsAlive || caster.IsHiddenFromMap || caster.IsHiddenByItem) return false;
            if (BrunoStandBarrier.IsHolding(caster)) return false;
            var d = BrunoD.Of(caster);
            if (d != null && d.Phase != BrunoZipperPhase.None && d.Phase != BrunoZipperPhase.Approaching) return false;
            var w = BrunoW.Of(caster);
            if (w != null && w.Phase != BrunoWPhase.None && w.Phase != BrunoWPhase.Approaching) return false;
            var t = BrunoT.Of(caster);
            if (t != null && t.Phase != BrunoTPhase.None) return false;
            var arr = BrunoTArrivederci.Of(caster);
            if (arr != null && arr.Phase != BrunoArrivederciPhase.None) return false;
            if (BrunoCombo.Of(caster)?.IsControllingStand == true) return false;
            return true;
        }

        public bool TryGetMarkWindow(Simulation sim, Unit caster, out float maxRemaining, out float totalDuration)
        {
            maxRemaining = 0f;
            totalDuration = MarkDuration;
            if (sim == null || caster == null || !caster.IsAlive) return false;
            bool found = false;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!u.IsAlive || u.Team == caster.Team) continue;
                var m = BrunoBodyZipperModifier.Of(u, caster);
                if (m == null || m.IsDetonating) continue;
                found = true;
                if (m.Remaining > maxRemaining)
                {
                    maxRemaining = m.Remaining;
                    totalDuration = m.TotalDuration;
                }
            }
            return found;
        }

        public bool TryGetNearestDetonatableMarkPosition(Simulation sim, Unit caster, out Vector2 position)
        {
            position = default;
            if (sim == null || caster == null || !caster.IsAlive) return false;
            float rangeSq = UnzipRange * UnzipRange;
            float bestDistSq = float.PositiveInfinity;
            bool found = false;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!u.IsAlive || u.Team == caster.Team || u.IsHiddenFromMap || u.IsHiddenByItem) continue;
                var m = BrunoBodyZipperModifier.Of(u, caster);
                if (m == null || m.IsDetonating) continue;
                float dSq = Vector2.DistanceSquared(caster.Position, u.Position);
                if (dSq <= rangeSq && dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    position = u.Position;
                    found = true;
                }
            }
            return found;
        }

        public bool HasDetonatableMarkInRange(Simulation sim, Unit caster, bool requireMinDelay)
        {
            if (sim == null || caster == null || !caster.IsAlive) return false;
            float rangeSq = UnzipRange * UnzipRange;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!u.IsAlive || u.Team == caster.Team || u.IsHiddenFromMap || u.IsHiddenByItem) continue;
                var m = BrunoBodyZipperModifier.Of(u, caster);
                if (m == null || m.IsDetonating) continue;
                if (requireMinDelay && m.ArmElapsed < UnzipMinDelay - 1e-4f) continue;
                if (Vector2.DistanceSquared(caster.Position, u.Position) <= rangeSq)
                    return true;
            }
            return false;
        }

        protected internal override Ability ActiveForm(Simulation sim, Unit caster)
        {
            if (!IsDashing && UnzipForm != null && TryGetMarkWindow(sim, caster, out _, out _))
                return UnzipForm;
            return this;
        }

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (IsDashing && DashTotalDuration > 0f)
            {
                remainingSeconds = Math.Max(0f, DashTotalDuration - DashElapsed);
                return Math.Clamp(remainingSeconds / DashTotalDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        // Works even while Sticky Fingers is stunned: Bruno unzips his own body.
        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            !IsDashing && CanUseInCurrentBrunoState(caster);

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var d = BrunoD.Of(caster);
            if (d != null && d.Phase == BrunoZipperPhase.Approaching)
                d.CancelActive(sim, caster);
            var w = BrunoW.Of(caster);
            if (w != null && w.Phase == BrunoWPhase.Approaching)
                w.CancelActive(sim, caster);

            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            caster.MoveTarget = null;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var d = BrunoD.Of(caster);
            if (d != null && d.Phase == BrunoZipperPhase.Approaching)
                d.CancelActive(sim, caster);
            var w = BrunoW.Of(caster);
            if (w != null && w.Phase == BrunoWPhase.Approaching)
                w.CancelActive(sim, caster);

            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            caster.MoveTarget = null;
            caster.AttackWardId = -1;
            caster.AttackSwingRemaining = 0f;

            float dashDist = EffectiveDashDistance(caster);
            float dashDur = dashDist / Math.Max(200f, DashSpeed);
            var dest = caster.Position + dir * dashDist;

            IsDashing = true;
            DashElapsed = 0f;
            DashTotalDuration = dashDur;
            DashDirection = dir;
            EvadedThisDash = false;
            EvadeRewardGranted = false;
            ReplacedBrunoRShield = BrunoR.Of(caster)?.HasOwnerDefense(caster) == true;

            if (sim.IsAuthority)
            {
                int defLvl = EffectiveDefenseLevel(caster);
                float defDur = Math.Max(DefenseDuration, dashDur + 0.05f);
                sim.ApplyDefense(caster, caster, defLvl, defDur, 360f, ParryKind.None, source: this);
            }

            // Level = 0 keeps the split-step out of head-on dash/projectile clash cancellations while the
            // 360-degree LVL 2 DefenseModifier absorbs incoming LVL <= 2 hits and LVL 3+ pierces cleanly.
            var dp = DashParams.Default(HitRadius);
            dp.Level = 0;
            dp.CollisionRadius = 48f;
            dp.StopOnHit = false;
            dp.NoUnitHits = false;
            dp.KeepFacing = true;
            dp.Duration = dashDur + 0.08f;
            dp.TerrainMode = DashTerrainMode.PassThroughAndSettle;
            sim.StartDash(caster, this, dest, DashSpeed, dp);

            if (!IsOwnDash(caster))
            {
                EndSplitDash(sim, caster, emitEndCue: false);
                return;
            }

            EmitCue(sim, caster, CueSplitStart, caster.Position, 0);
        }

        protected internal override void OnDefenseBlocked(Simulation sim, Unit caster, Unit attacker, bool parried)
        {
            if (!IsDashing || sim == null || !sim.IsAuthority || caster == null || !caster.IsAlive) return;

            EvadedThisDash = true;
            if (!EvadeRewardGranted)
            {
                EvadeRewardGranted = true;
                if (EvadeCooldownRefund > 0f && CooldownRemaining > 0f)
                    CooldownRemaining = Math.Max(0f, CooldownRemaining - EvadeCooldownRefund);
                if (EvadeBarrierRestorePercent > 0f)
                    BrunoStandBarrier.Of(caster)?.RestoreFromEvade(EvadeBarrierRestorePercent / 100f);
                EmitCue(sim, caster, CueEvadeSuccess, caster.Position, attacker != null ? attacker.Id : 0);
            }

            if (attacker == null || !attacker.IsAlive || attacker.Team == caster.Team) return;
            var markTarget = attacker.SharesOwnerHealth ? sim.GetHero(attacker) : attacker;
            if (markTarget == null || !markTarget.IsAlive || markTarget.Team == caster.Team) return;
            if (markTarget.Kind != UnitKind.Hero && markTarget.Kind != UnitKind.Master) return;
            if (Vector2.DistanceSquared(caster.Position, markTarget.Position) > EvadeMarkRadius * EvadeMarkRadius) return;
            if (!sim.CanHitEnemy(caster, markTarget, isDirect: true)) return;
            if (markTarget.IsComboProtected || markTarget.IsProtected || markTarget.IsHiddenFromMap) return;
            if (BrunoBodyZipperModifier.Of(markTarget, caster) != null) return;

            int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            var dir = Simulation.SafeDirection(caster.Position, markTarget.Position, DashDirection, out _);
            var def = sim.ResolveDefense(markTarget, lvl, dir, caster.Position, canParry: false, out _,
                blockedDamage: 0f, attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried) return;

            ApplyBodyZipperMark(sim, caster, markTarget);
        }

        protected internal override void OnDefensePierced(Simulation sim, Unit caster)
        {
            if (!IsDashing) return;
            EmitCue(sim, caster, CueSplitPierced, caster != null ? caster.Position : default, 0);
            if (sim != null && caster != null && IsOwnDash(caster))
                sim.EndDash(caster, DashEnd.Interrupted);
            else
                EndSplitDash(sim, caster, emitEndCue: false);
        }

        protected internal override void OnDefenseEnded(Simulation sim, Unit caster)
        {
            if (!IsDashing) return;
            if (sim != null && caster != null && IsOwnDash(caster))
                sim.EndDash(caster, DashEnd.Interrupted);
            else
                EndSplitDash(sim, caster, emitEndCue: false);
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            IsDashing && caster != null && target != null
                ? sim.EstimateHitDamage(caster, target, caster.Agility * PassDamageMultiplier, magical: true)
                : 0f;

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (!IsDashing || sim == null || caster == null || !caster.IsAlive || target == null || !target.IsAlive)
                return;
            if (target.Kind == UnitKind.Ward) return;
            if (!sim.CanHitEnemy(caster, target, isDirect: false)) return;

            int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            float rawDmg = caster.Agility * PassDamageMultiplier;
            float estDmg = sim.EstimateHitDamage(caster, target, rawDmg, magical: true);
            var attackDir = Simulation.SafeDirection(caster.Position, target.Position, DashDirection, out _);
            var def = sim.ResolveDefense(target, lvl, attackDir, caster.Position, canParry: false, out _,
                blockedDamage: estDmg, attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried) return;

            if (sim.IsAuthority)
            {
                float dealt = rawDmg > 0f ? sim.ApplyMagicalDamage(caster, target, rawDmg, isDirect: false) : 0f;
                if (rawDmg > 0f && sim.WasHitCountered(caster, target, dealt)) return;
            }

            var markTarget = target.SharesOwnerHealth ? sim.GetHero(target) : target;
            if (markTarget == null || !markTarget.IsAlive || markTarget.Team == caster.Team) return;
            if (markTarget.Kind != UnitKind.Hero && markTarget.Kind != UnitKind.Master) return;
            if (markTarget.IsComboProtected || markTarget.IsProtected || markTarget.IsHiddenFromMap) return;

            if (sim.IsAuthority)
                ApplyBodyZipperMark(sim, caster, markTarget);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (!IsDashing) return;
            bool cleanEnd = reason == DashEnd.Completed || reason == DashEnd.Duration;
            EndSplitDash(sim, caster, emitEndCue: cleanEnd, restoreRShield: cleanEnd);
        }

        void ApplyBodyZipperMark(Simulation sim, Unit caster, Unit victim)
        {
            if (!sim.IsAuthority || victim == null || !victim.IsAlive) return;
            int rips = Math.Clamp(RipCount, 1, 8);
            float interval = Math.Max(0.02f, RipInterval);
            var mod = BrunoBodyZipperModifier.Of(victim, caster);
            if (mod != null)
            {
                mod.Remaining = MarkDuration;
                mod.TotalDuration = MarkDuration;
                mod.ArmElapsed = 0f;
                mod.SlowPercent = MarkSlowPercent;
                mod.TotalRips = rips;
                mod.RemainingRips = rips;
                mod.RipInterval = interval;
                mod.NextRipDelay = 0f;
                mod.IsDetonating = false;
                mod.ManualDetonation = false;
            }
            else
            {
                mod = sim.ApplyModifier<BrunoBodyZipperModifier>(victim, caster, MarkDuration, isDirect: true);
                if (mod == null) return;
                mod.TotalDuration = MarkDuration;
                mod.ArmElapsed = 0f;
                mod.SlowPercent = MarkSlowPercent;
                mod.TotalRips = rips;
                mod.RemainingRips = rips;
                mod.RipInterval = interval;
                mod.NextRipDelay = 0f;
                mod.IsDetonating = false;
                mod.ManualDetonation = false;
            }
            EmitCue(sim, caster, CueMarkApplied, victim.Position, victim.Id);
        }

        internal void DetonateAllInRange(Simulation sim, Unit caster, bool manual)
        {
            if (sim == null || caster == null || !caster.IsAlive) return;
            float rangeSq = UnzipRange * UnzipRange;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!u.IsAlive || u.Team == caster.Team || u.IsHiddenFromMap || u.IsHiddenByItem) continue;
                var m = BrunoBodyZipperModifier.Of(u, caster);
                if (m == null || m.IsDetonating) continue;
                if (Vector2.DistanceSquared(caster.Position, u.Position) > rangeSq) continue;
                BeginDetonationSequence(sim, caster, u, m, manual, removeIfFinished: true);
            }
        }

        internal void BeginDetonationSequence(
            Simulation sim, Unit caster, Unit victim, BrunoBodyZipperModifier mod, bool manual, bool removeIfFinished)
        {
            if (sim == null || caster == null || victim == null || mod == null || mod.IsDetonating) return;

            float interval = Math.Max(0.02f, mod.RipInterval > 0f ? mod.RipInterval : RipInterval);
            mod.IsDetonating = true;
            mod.ManualDetonation = manual;
            mod.RipInterval = interval;
            if (mod.TotalRips < 1) mod.TotalRips = Math.Clamp(RipCount, 1, 8);
            if (mod.RemainingRips <= 0) mod.RemainingRips = mod.TotalRips;

            int ripIndex = Math.Max(0, mod.TotalRips - mod.RemainingRips);
            mod.RemainingRips--;
            mod.NextRipDelay = interval;

            DetonateSingleRip(sim, caster, victim, ripIndex, manual);

            bool finished = mod.RemainingRips <= 0 || !victim.IsAlive || !victim.modifiers.Contains(mod);
            if (finished)
            {
                if (removeIfFinished)
                    victim.modifiers.Remove(mod);
            }
            else
            {
                mod.Remaining = Math.Max(0.05f, mod.RemainingRips * interval + 0.10f);
            }
        }

        internal void DetonateSingleRip(Simulation sim, Unit caster, Unit victim, int ripIndex, bool manual)
        {
            if (sim == null || caster == null || victim == null) return;
            if (!sim.IsAuthority || !victim.IsAlive || victim.IsProtected || victim.IsComboProtected
                || victim.IsHiddenFromMap || victim.IsHiddenByItem || !sim.CanHitEnemy(caster, victim, isDirect: true))
                return;

            int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            float rawDmg = caster.Agility * EffectivePerRipDamageMultiplier(caster);
            float estDmg = sim.EstimateHitDamage(caster, victim, rawDmg, magical: true);
            var dir = Simulation.SafeDirection(caster.Position, victim.Position, caster.Facing, out _);
            var def = sim.ResolveDefense(victim, lvl, dir, caster.Position, canParry: false, out _,
                blockedDamage: estDmg, attackerAbility: manual ? (Ability)UnzipForm ?? this : this, attacker: caster, attackLevelClampDelta: clampDelta);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                return;

            float dealt = rawDmg > 0f ? sim.ApplyMagicalDamage(caster, victim, rawDmg, isDirect: true) : 0f;
            if (victim.IsAlive && (rawDmg <= 0f || !sim.WasHitCountered(caster, victim, dealt)))
            {
                float slowDur = EffectiveRipSlowDuration(caster);
                if (slowDur > 0f)
                {
                    var slow = BrunoZipperRipSlowModifier.Of(victim, caster);
                    if (slow != null)
                    {
                        slow.Remaining = Math.Max(slow.Remaining, slowDur);
                        slow.TotalDuration = Math.Max(slow.TotalDuration, slowDur);
                        slow.MoveSlowPercent = RipMoveSlowPercent;
                        slow.DashSlowPercent = RipDashSlowPercent;
                    }
                    else
                    {
                        slow = sim.ApplyModifier<BrunoZipperRipSlowModifier>(victim, caster, slowDur, isDirect: true);
                        if (slow != null)
                        {
                            slow.TotalDuration = slowDur;
                            slow.MoveSlowPercent = RipMoveSlowPercent;
                            slow.DashSlowPercent = RipDashSlowPercent;
                        }
                    }
                }
                BrunoZipperMarkModifier.ApplyMarks(sim, caster, victim, 1);
            }

            EmitCue(sim, caster, CueMarkDetonated, victim.Position, victim.Id, ripIndex);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (UnzipForm != null && UnzipForm.CastTime != UnzipCastTime)
                UnzipForm.CastTime = UnzipCastTime;

            if (!IsDashing) return;

            if (caster == null || !caster.IsAlive || caster.IsHiddenFromMap || Simulation.IsEffectivelyStunned(caster))
            {
                if (IsOwnDash(caster))
                {
                    if (sim != null) sim.EndDash(caster, DashEnd.Interrupted);
                    else caster.Dash = null;
                }
                EndSplitDash(sim, caster, emitEndCue: false);
                return;
            }

            DashElapsed += dt;
            if (sim.IsAuthority)
                sim.SyncAbilityDefense(caster, this, EffectiveDefenseLevel(caster), 360f);

            if (!IsOwnDash(caster))
                EndSplitDash(sim, caster, emitEndCue: true, restoreRShield: true);
        }

        bool IsOwnDash(Unit caster) =>
            caster != null && caster.Dash != null && caster.Dash.AbilityIndex == caster.abilities.IndexOf(this);

        void EndSplitDash(Simulation sim, Unit caster, bool emitEndCue, bool restoreRShield = false)
        {
            bool wasDashing = IsDashing;
            bool shouldRestoreR = restoreRShield && ReplacedBrunoRShield;
            IsDashing = false;
            DashElapsed = 0f;
            DashTotalDuration = 0f;
            EvadedThisDash = false;
            EvadeRewardGranted = false;
            ReplacedBrunoRShield = false;

            if (caster != null)
            {
                sim?.RemoveDefense(caster, this);
                if (shouldRestoreR && sim != null && caster.IsAlive)
                    BrunoR.Of(caster)?.RestoreOwnerShieldAfterSplit(sim, caster);
            }

            if (wasDashing && emitEndCue && sim != null && caster != null && caster.IsAlive)
                EmitCue(sim, caster, CueSplitEnd, caster.Position, 0);
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (!IsDashing) return;
            if (IsOwnDash(caster))
            {
                if (sim != null) sim.EndDash(caster, DashEnd.Stunned);
                else caster.Dash = null;
            }
            EndSplitDash(sim, caster, emitEndCue: false);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            if (IsOwnDash(caster))
            {
                if (sim != null) sim.EndDash(caster, DashEnd.Interrupted);
                else caster.Dash = null;
            }
            EndSplitDash(sim, caster, emitEndCue: false);
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (IsOwnDash(caster))
            {
                if (sim != null) sim.EndDash(caster, DashEnd.Interrupted);
                else caster.Dash = null;
            }
            EndSplitDash(sim, caster, emitEndCue: false);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            if (IsOwnDash(caster)) caster.Dash = null;
            EndSplitDash(sim, caster, emitEndCue: false);
            ResetSnapshotState();
        }

        void EmitCue(Simulation sim, Unit caster, int cue, Vector2 pos, int victimId, int subIndex = 0)
        {
            if (sim == null || caster == null) return;
            int idx = caster.abilities.IndexOf(this);
            if (idx < 0) return;
            int packed = ((Math.Clamp(subIndex, 0, 15) & 0xF) << 17)
                | ((cue & 0x1F) << 12)
                | (Math.Max(0, victimId) & 0xFFF);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: pos, secondaryId: packed);
        }

        public static void UnpackCue(int secondaryId, out int cue, out int victimId)
        {
            cue = (secondaryId >> 12) & 0x1F;
            victimId = secondaryId & 0xFFF;
        }

        public static void UnpackCue(int secondaryId, out int cue, out int victimId, out int subIndex)
        {
            subIndex = (secondaryId >> 17) & 0xF;
            cue = (secondaryId >> 12) & 0x1F;
            victimId = secondaryId & 0xFFF;
        }

        internal override bool HasSnapshotState => IsDashing;

        internal override void WriteState(BinaryWriter w)
        {
            byte flags = 0;
            if (IsDashing) flags |= 1 << 0;
            if (EvadedThisDash) flags |= 1 << 1;
            if (EvadeRewardGranted) flags |= 1 << 2;
            if (ReplacedBrunoRShield) flags |= 1 << 3;
            w.Write(flags);
            if (IsDashing)
            {
                w.Write(DashElapsed);
                w.Write(DashTotalDuration);
                w.Write(DashDirection.X);
                w.Write(DashDirection.Y);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte flags = r.ReadByte();
            if ((flags & ~0x0F) != 0) throw new InvalidDataException("Bad BrunoE state.");
            bool dashing = (flags & (1 << 0)) != 0;
            float elapsed = 0f, total = 0f;
            Vector2 dir = Vector2.UnitX;
            if (dashing)
            {
                elapsed = r.ReadSingle();
                total = r.ReadSingle();
                float dx = r.ReadSingle(), dy = r.ReadSingle();
                if (!(elapsed >= 0f && elapsed <= 5f)
                    || !(total >= 0f && total <= 5f)
                    || !float.IsFinite(dx) || !float.IsFinite(dy))
                    throw new InvalidDataException("Bad BrunoE dash state.");
                dir = Simulation.SafeForwardOr(new Vector2(dx, dy), Vector2.UnitX);
            }
            IsDashing = dashing;
            EvadedThisDash = (flags & (1 << 1)) != 0;
            EvadeRewardGranted = (flags & (1 << 2)) != 0;
            ReplacedBrunoRShield = (flags & (1 << 3)) != 0;
            DashElapsed = elapsed;
            DashTotalDuration = total;
            DashDirection = dir;
        }

        internal override void ResetSnapshotState()
        {
            IsDashing = false;
            DashElapsed = 0f;
            DashTotalDuration = 0f;
            DashDirection = Vector2.UnitX;
            EvadedThisDash = false;
            EvadeRewardGranted = false;
            ReplacedBrunoRShield = false;
        }
    }
}
