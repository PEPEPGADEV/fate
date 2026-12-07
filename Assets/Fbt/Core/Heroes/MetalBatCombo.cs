using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum MetalBatComboStage : byte
    {
        None = 0,
        Slamming = 1,
        FinisherHold = 2,
    }

    public struct MetalBatComboVictim
    {
        public int UnitId;
        public float CameraRemaining;
    }

    /// <summary>
    /// Metal Bat G combo (metal_bat_combo — Brutal Dragon Pounding / «Жестокий Натиск»):
    /// Requires <see cref="ItemId.MetalBatRelic"/> and is once per round in round matches (240 s CD, LVL 3).
    /// Globally revealed 1.0 s windup, then unleashes a 6.0 s mobile ground-pounding rampage (<c>spell_channel</c>):
    /// Metal Bat trudges slowly (-60% Move Speed, ~40% normal speed) while hammering the pavement every 0.25 s
    /// (24 slams total, 420 u AoE around himself) for 0.55 × STR magical damage and 0.28 s stun (filling Fighting Spirit
    /// to max on hitting an enemy), culminating in a Final Cataclysm Smash (2.2 × STR, 0.85 s stun, 550 u radial bowling
    /// knockback, launching up to 3 props) and a 0.42 s crater follow-through hold. Grants 360° LVL 3
    /// <see cref="DefenseModifier"/> (pierced by LVL 4+ skills), dispellable-stun immunity, and knockback immunity;
    /// interrupted only by death or an undispellable stun. Tracks every recently struck enemy in <see cref="HitVictims"/>
    /// so all caught targets share the cinematic camera, heavy shake, and anime impact frames across multiplayer clients.
    /// </summary>
    public sealed class MetalBatCombo : Ability
    {
        public const string Name = "metal_bat_combo";
        public const int CueRampageStart = 1;
        public const int CueSlamMissBase = 100;
        public const int CueSlamHitBase = 200;
        public const int CueFinisherMiss = 300;
        public const int CueFinisherHit = 301;
        public const int CueVictimHitBase = 1000;
        public const int CueVictimFinisherBase = 3000;
        public const int MaxFinisherProps = 3;

        const int MaxTrackedVictims = 16;

        readonly List<MetalBatComboVictim> hitVictims = new List<MetalBatComboVictim>(8);

        public int CombatLevel { get; set; } = 3;
        public int DefenseLevel { get; private set; } = 3;
        public float SlamDuration { get; private set; } = 6.0f;
        public float SlamInterval { get; private set; } = 0.25f;
        public float FirstSlamDelay { get; private set; } = 0.125f;
        public float SlamRadius { get; private set; } = 420f;
        public float SlamMoveSpeedPct { get; private set; } = -60f;
        public float SlamDamageMultiplier { get; private set; } = 0.41f;
        public float SlamStunDuration { get; private set; } = 0.28f;
        public float FinalDamageMultiplier { get; private set; } = 1.65f;
        public float FinalStunDuration { get; private set; } = 0.85f;
        public float FinalKnockbackDistance { get; private set; } = 550f;
        public float FinalKnockbackDuration { get; private set; } = 0.38f;
        public float FinalKnockbackHeight { get; private set; } = 150f;
        public float FinisherHoldDuration { get; private set; } = 0.42f;
        public float CameraHoldAfterHit { get; private set; } = 1.15f;

        public MetalBatComboStage Stage { get; private set; } = MetalBatComboStage.None;
        public float StageRemaining { get; private set; }
        public float StageDuration { get; private set; }
        public float SlamElapsed { get; private set; }
        public float SlamTimer { get; private set; }
        public int SlamsDone { get; private set; }
        public bool UsedThisRound { get; internal set; }

        public bool Active => Stage != MetalBatComboStage.None;
        public bool IsSlamming => Stage == MetalBatComboStage.Slamming;
        public float StageProgress => StageDuration > 1e-4f ? Math.Clamp(1f - StageRemaining / StageDuration, 0f, 1f) : 1f;
        public IReadOnlyList<MetalBatComboVictim> HitVictims => hitVictims;

        public static MetalBatCombo Of(Unit unit) => unit?.FindAbility<MetalBatCombo>();

        public static MetalBatCombo FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            return new MetalBatCombo
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 3f)),
                DefenseLevel = Math.Clamp((int)Kv1.Float(v, "defense_level", 3f), 1, 5),
                CastTime = Math.Max(0.1f, Kv1.Float(v, "custom_cast_time", 1.0f)),
                Cooldown = Kv1.Float(v, "custom_cooldown", 240.0f),
                SlamDuration = Math.Max(0.5f, Kv1.Float(v, "slam_duration", 6.0f)),
                SlamInterval = Math.Max(0.08f, Kv1.Float(v, "slam_interval", 0.25f)),
                FirstSlamDelay = Math.Max(0.02f, Kv1.Float(v, "first_slam_delay", 0.125f)),
                SlamRadius = Math.Max(100f, Kv1.Float(v, "slam_radius", 420f)),
                SlamMoveSpeedPct = Math.Clamp(Kv1.Float(v, "slam_move_speed_pct", -60f), -90f, 0f),
                SlamDamageMultiplier = Math.Max(0f, Kv1.Float(v, "slam_damage_multiplier", 0.41f)),
                SlamStunDuration = Math.Max(0f, Kv1.Float(v, "slam_stun_duration", 0.28f)),
                FinalDamageMultiplier = Math.Max(0f, Kv1.Float(v, "final_damage_multiplier", 1.65f)),
                FinalStunDuration = Math.Max(0f, Kv1.Float(v, "final_stun_duration", 0.85f)),
                FinalKnockbackDistance = Math.Max(0f, Kv1.Float(v, "final_knockback_distance", 550f)),
                FinalKnockbackDuration = Math.Max(0.05f, Kv1.Float(v, "final_knockback_duration", 0.38f)),
                FinalKnockbackHeight = Math.Max(0f, Kv1.Float(v, "final_knockback_height", 150f)),
                FinisherHoldDuration = Math.Max(0.05f, Kv1.Float(v, "finisher_hold_duration", 0.42f)),
                CameraHoldAfterHit = Math.Max(0.25f, Kv1.Float(v, "camera_hold_after_hit", 1.15f)),
            };
        }

        public int EffectiveDefenseLevel(Unit caster) => Simulation.BoostDefenseLevel(caster, DefenseLevel);

        public bool IsVictimCameraActive(int unitId)
        {
            if (!Active || unitId < 0) return false;
            for (int i = 0; i < hitVictims.Count; i++)
                if (hitVictims[i].UnitId == unitId && hitVictims[i].CameraRemaining > 1e-4f)
                    return true;
            return false;
        }

        public static int EncodeVictimHitCue(int slamIndex, int victimUnitId, bool isFinal)
        {
            int baseId = isFinal ? CueVictimFinisherBase : CueVictimHitBase;
            return baseId + ((Math.Clamp(slamIndex, 0, 63) & 63) << 5) + (victimUnitId & 31);
        }

        public static bool TryDecodeVictimHitCue(int secondaryId, out int victimUnitId, out int slamIndex, out bool isFinal)
        {
            if (secondaryId >= CueVictimFinisherBase && secondaryId < CueVictimFinisherBase + 2048)
            {
                int raw = secondaryId - CueVictimFinisherBase;
                victimUnitId = raw & 31;
                slamIndex = raw >> 5;
                isFinal = true;
                return true;
            }
            if (secondaryId >= CueVictimHitBase && secondaryId < CueVictimHitBase + 2048)
            {
                int raw = secondaryId - CueVictimHitBase;
                victimUnitId = raw & 31;
                slamIndex = raw >> 5;
                isFinal = false;
                return true;
            }
            victimUnitId = -1;
            slamIndex = 0;
            isFinal = false;
            return false;
        }

        public static bool TryDecodeSlamCue(int secondaryId, out int slamIndex, out bool hitEnemy, out bool isFinal)
        {
            if (secondaryId == CueFinisherHit || secondaryId == CueFinisherMiss)
            {
                slamIndex = 24;
                hitEnemy = secondaryId == CueFinisherHit;
                isFinal = true;
                return true;
            }
            if (secondaryId > CueSlamHitBase && secondaryId < CueFinisherMiss)
            {
                slamIndex = secondaryId - CueSlamHitBase;
                hitEnemy = true;
                isFinal = false;
                return true;
            }
            if (secondaryId > CueSlamMissBase && secondaryId < CueSlamHitBase)
            {
                slamIndex = secondaryId - CueSlamMissBase;
                hitEnemy = false;
                isFinal = false;
                return true;
            }
            slamIndex = 0;
            hitEnemy = false;
            isFinal = false;
            return false;
        }

        // Keep exact 1.0 s windup delay unaffected by Spirit cast-speed scaling so the dramatic buildup stays crisp.
        protected override float MinCastTime => CastTime;
        public override float CastTimeFor(Unit caster) => CastTime;
        public override float CastAnimationRateScale(Unit caster) => 1f;

        public override bool IsCombo => true;
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => SlamRadius;
        public override float AreaHint => SlamRadius;
        internal override bool CollidesKnockbackWithUnits => true;

        public override bool IsLocked(Simulation sim, Unit caster) =>
            sim != null && sim.Rounds.Enabled && (caster == null || !caster.HasItem(ItemId.MetalBatRelic));
        public override bool IsExhausted(Simulation sim, Unit caster) =>
            sim != null && sim.Rounds.Enabled && !sim.Wtf && UsedThisRound;
        internal override void ResetRoundUsage() => UsedThisRound = false;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Stage == MetalBatComboStage.Slamming && SlamDuration > 1e-4f)
            {
                remainingSeconds = Math.Max(0f, StageRemaining);
                return Math.Clamp(StageRemaining / SlamDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            !Active && (!sim.Rounds.Enabled || (caster.HasItem(ItemId.MetalBatRelic) && (!UsedThisRound || sim.Wtf)));

        internal override bool BlocksActions(Unit caster) => Stage == MetalBatComboStage.FinisherHold;

        internal override bool BlocksOrder(Unit caster, Order order)
        {
            if (caster != null && caster.IsAlive && caster.Casting == this) return true;
            if (Stage == MetalBatComboStage.FinisherHold) return true;
            if (Stage == MetalBatComboStage.Slamming)
                return order.Kind != OrderKind.Move && order.Kind != OrderKind.Stop;
            return false;
        }

        internal override bool AllowsOrderBuffering(Unit caster) =>
            !Active && caster?.Casting != this;

        internal override bool IgnoresStunDuringActive(Unit caster) => Active;
        internal override bool BlocksTargetKnockback(Unit owner, Unit target) => Active && owner == target;
        internal override bool RevealsOwnerToEnemiesActive(Unit caster) =>
            Active || (caster != null && caster.IsAlive && caster.Casting == this);

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            if (Simulation.TryDirection(caster.Position, caster.CastTarget.Point, out var dir, out double d) && d > 10.0)
                Simulation.Face(caster, dir, instant: true);
            caster.Knockback = null;
            caster.MoveTarget = null;
            CooldownRemaining = sim.Wtf ? 0f : Cooldown;
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster) => EndCombo(sim, caster);
        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster) { }

        protected internal override void ApplyInterruptCooldown(Simulation sim, Unit caster, bool startCooldown, bool beforeCastStart = false)
        {
            if (!startCooldown) CooldownRemaining = 0f;
            else if (beforeCastStart) CooldownRemaining = sim.Wtf ? 0f : Cooldown;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (sim.Rounds.Enabled && !sim.Wtf) UsedThisRound = true;
            CooldownRemaining = sim.Wtf ? 0f : Math.Max(0f, Cooldown - CastTimeFor(caster));

            hitVictims.Clear();
            SlamElapsed = 0f;
            SlamsDone = 0;
            SlamTimer = Math.Min(FirstSlamDelay, SlamInterval);
            caster.Knockback = null;

            EnterStage(MetalBatComboStage.Slamming, SlamDuration);

            sim.ApplyDefense(caster, caster, EffectiveDefenseLevel(caster), SlamDuration + FinisherHoldDuration + 0.12f,
                360f, ParryKind.None, source: this, persistent: false, projectilesOnly: false, bypassedByUnitTarget: false);

            MetalBatD.Of(caster)?.SyncSpiritAura(sim, caster);

            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this),
                position: caster.Position, secondaryId: CueRampageStart);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!Active) return;
            if (!caster.IsAlive || Simulation.HasUndispellableStun(caster))
            {
                EndCombo(sim, caster);
                return;
            }

            caster.Knockback = null;
            TickHitVictims(sim, dt);

            StageRemaining = Math.Max(0f, StageRemaining - dt);

            if (Stage == MetalBatComboStage.Slamming)
            {
                SlamElapsed += dt;
                SlamTimer -= dt;

                if (StageRemaining <= 1e-4f)
                {
                    DeliverSlam(sim, caster, isFinal: true);
                    caster.MoveTarget = null;
                    EnterStage(MetalBatComboStage.FinisherHold, FinisherHoldDuration);
                    MetalBatD.Of(caster)?.SyncSpiritAura(sim, caster);
                    return;
                }

                while (SlamTimer <= 1e-4f)
                {
                    bool finalBeat = StageRemaining <= SlamInterval * 0.65f;
                    SlamTimer += SlamInterval;
                    DeliverSlam(sim, caster, isFinal: finalBeat);
                    if (finalBeat)
                    {
                        caster.MoveTarget = null;
                        EnterStage(MetalBatComboStage.FinisherHold, FinisherHoldDuration);
                        MetalBatD.Of(caster)?.SyncSpiritAura(sim, caster);
                        return;
                    }
                    if (!Active || Stage != MetalBatComboStage.Slamming) return;
                }
                return;
            }

            if (Stage == MetalBatComboStage.FinisherHold)
            {
                caster.MoveTarget = null;
                if (StageRemaining <= 1e-4f)
                    EndCombo(sim, caster);
            }
        }

        void DeliverSlam(Simulation sim, Unit caster, bool isFinal)
        {
            SlamsDone++;
            int abilityIdx = caster.abilities.IndexOf(this);
            int attackLvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            float mult = isFinal ? FinalDamageMultiplier : SlamDamageMultiplier;
            float rawDmg = MetalBatD.AttackPower(caster) * mult;
            float stunDur = isFinal ? FinalStunDuration : SlamStunDuration;
            float maxReach = SlamRadius + Simulation.HullRadius;
            var fallbackDir = Simulation.SafeForward(caster);
            var d = isFinal ? MetalBatD.Of(caster) : null;
            uint castGroup = d != null ? d.BeginCastKnockbackGroup() : 0;

            bool anyHit = false;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var enemy = units[i];
                if (!sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;
                var seen = sim.SeenPosition(caster, enemy);
                var offset = seen - caster.Position;
                float dist = offset.Length();
                if (dist > maxReach) continue;

                var outDir = dist > 1e-4f ? offset / dist : fallbackDir;
                var def = sim.ResolveDefense(enemy, attackLvl, outDir, caster.Position, canParry: false, out _, seen,
                    blockedDamage: sim.EstimateHitDamage(caster, enemy, rawDmg, magical: true),
                    attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                float preHp = enemy.Health;
                float dealt = ApplyRampageDamage(sim, caster, enemy, rawDmg, abilityIdx);
                if (sim.WasHitCountered(caster, enemy, dealt)) continue;

                anyHit = true;
                if (enemy.Kind != UnitKind.Ward)
                    MetalBatD.Of(caster)?.FillMaxSpirit(sim, caster);
                RecordHitVictim(enemy.Id, isFinal ? Math.Max(CameraHoldAfterHit, FinisherHoldDuration + 0.15f) : CameraHoldAfterHit);
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abilityIdx,
                    position: seen, secondaryId: EncodeVictimHitCue(SlamsDone, enemy.Id, isFinal));

                if (enemy.IsAlive && stunDur > 0f)
                    sim.ApplyModifier<StunModifier>(enemy, caster, stunDur, isDirect: false);

                if (isFinal && enemy.IsAlive && (FinalKnockbackDistance > 1f || FinalKnockbackHeight > 1f)
                    && FinalKnockbackDuration > 0.01f && sim.CanDisplaceAfterHit(caster, enemy, preHp, dealt))
                {
                    sim.ApplyKnockback(enemy, caster, outDir, FinalKnockbackDistance, FinalKnockbackDuration,
                        height: FinalKnockbackHeight, isDirect: false, source: this);
                    d?.MarkCastKnockback(enemy.Id, castGroup);
                }
            }

            if (isFinal)
                d?.LaunchPropsInRadius(sim, caster, caster.Position, SlamRadius, fallbackDir, maxProps: MaxFinisherProps, castGroup: castGroup);

            int mainCue = isFinal
                ? (anyHit ? CueFinisherHit : CueFinisherMiss)
                : (anyHit ? CueSlamHitBase + Math.Min(SlamsDone, 95) : CueSlamMissBase + Math.Min(SlamsDone, 95));
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abilityIdx,
                position: caster.Position + fallbackDir * 125f, secondaryId: mainCue);
        }

        static float ApplyRampageDamage(Simulation sim, Unit caster, Unit target, float rawAmount, int abilityIdx)
        {
            if (!sim.IsAuthority || target == null || !target.IsAlive || !(rawAmount > 0f)) return 0f;
            sim.activeDamageAbilityCode = abilityIdx;
            try
            {
                return sim.ApplyMagicalDamage(caster, target, rawAmount, isDirect: false);
            }
            finally { sim.activeDamageAbilityCode = int.MinValue; }
        }

        void RecordHitVictim(int unitId, float duration)
        {
            if (unitId < 0 || !(duration > 0f)) return;
            for (int i = 0; i < hitVictims.Count; i++)
            {
                if (hitVictims[i].UnitId != unitId) continue;
                var entry = hitVictims[i];
                entry.CameraRemaining = Math.Max(entry.CameraRemaining, duration);
                hitVictims[i] = entry;
                return;
            }
            if (hitVictims.Count >= MaxTrackedVictims) hitVictims.RemoveAt(0);
            hitVictims.Add(new MetalBatComboVictim { UnitId = unitId, CameraRemaining = duration });
        }

        void TickHitVictims(Simulation sim, float dt)
        {
            for (int i = hitVictims.Count - 1; i >= 0; i--)
            {
                var v = hitVictims[i];
                v.CameraRemaining -= dt;
                var u = sim.GetUnit(v.UnitId);
                if (v.CameraRemaining <= 1e-4f || u == null || (!u.IsAlive && Stage != MetalBatComboStage.FinisherHold))
                    hitVictims.RemoveAt(i);
                else
                    hitVictims[i] = v;
            }
        }

        protected internal override void OnKnockbackWallHit(Simulation sim, Unit caster, Unit target) =>
            MetalBatD.Of(caster)?.HandleWallSlam(sim, caster, this, target);
        protected internal override void OnKnockbackUnitHit(Simulation sim, Unit caster, Unit knocked, Unit hitUnit) =>
            MetalBatD.Of(caster)?.HandleUnitCollision(sim, caster, this, knocked, hitUnit);
        protected internal override void OnKnockbackPropHit(Simulation sim, Unit caster, Unit knocked, int propId) =>
            MetalBatD.Of(caster)?.HandlePropCollision(sim, caster, this, knocked, propId);

        internal void EndCombo(Simulation sim, Unit caster)
        {
            Stage = MetalBatComboStage.None;
            StageRemaining = StageDuration = 0f;
            SlamElapsed = 0f;
            SlamTimer = 0f;
            SlamsDone = 0;
            hitVictims.Clear();

            if (sim != null && caster != null)
            {
                sim.RemoveDefense(caster, this);
                MetalBatD.Of(caster)?.SyncSpiritAura(sim, caster);
            }
            if (caster != null && caster.Casting == this)
                caster.Casting = null;
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (Active && Simulation.HasUndispellableStun(caster))
                EndCombo(sim, caster);
        }

        internal override void ForceEndCombo(Simulation sim, Unit caster)
        {
            if (caster?.Casting == this) sim.CancelCast(caster, startCooldown: false);
            else EndCombo(sim, caster);
        }

        internal override void CancelActive(Simulation sim, Unit caster) => EndCombo(sim, caster);
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => EndCombo(sim, caster);
        internal override void OnRoundReset(Simulation sim, Unit caster) => ForceEndCombo(sim, caster);

        void EnterStage(MetalBatComboStage next, float duration)
        {
            Stage = next;
            StageDuration = Math.Max(0f, duration);
            StageRemaining = StageDuration;
        }

        internal override bool HasSnapshotState =>
            Stage != MetalBatComboStage.None || StageRemaining != 0f || StageDuration != 0f
            || SlamElapsed != 0f || SlamTimer != 0f || SlamsDone != 0
            || hitVictims.Count > 0 || UsedThisRound;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(StageRemaining);
            w.Write(StageDuration);
            w.Write(SlamElapsed);
            w.Write(SlamTimer);
            w.Write((byte)Math.Clamp(SlamsDone, 0, 255));
            w.Write(UsedThisRound);
            byte count = (byte)Math.Min(hitVictims.Count, MaxTrackedVictims);
            w.Write(count);
            for (int i = 0; i < count; i++)
            {
                w.Write(hitVictims[i].UnitId);
                w.Write(hitVictims[i].CameraRemaining);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte stageByte = r.ReadByte();
            StageRemaining = r.ReadSingle();
            StageDuration = r.ReadSingle();
            SlamElapsed = r.ReadSingle();
            SlamTimer = r.ReadSingle();
            byte slams = r.ReadByte();
            UsedThisRound = r.ReadBoolean();
            byte count = r.ReadByte();

            if (stageByte > (byte)MetalBatComboStage.FinisherHold
                || !(StageRemaining >= 0f && StageRemaining <= 30f)
                || !(StageDuration >= 0f && StageDuration <= 30f)
                || !(SlamElapsed >= 0f && SlamElapsed <= 30f)
                || !(SlamTimer >= -5f && SlamTimer <= 10f)
                || count > MaxTrackedVictims)
                throw new InvalidDataException("Bad MetalBatCombo snapshot state.");

            hitVictims.Clear();
            for (int i = 0; i < count; i++)
            {
                int uid = r.ReadInt32();
                float rem = r.ReadSingle();
                if (uid < 0 || sim.GetUnit(uid) == null || !(rem >= 0f && rem <= 30f))
                    throw new InvalidDataException("Bad MetalBatCombo victim snapshot state.");
                hitVictims.Add(new MetalBatComboVictim { UnitId = uid, CameraRemaining = rem });
            }

            Stage = (MetalBatComboStage)stageByte;
            SlamsDone = slams;
        }

        internal override void ResetSnapshotState()
        {
            Stage = MetalBatComboStage.None;
            StageRemaining = StageDuration = 0f;
            SlamElapsed = 0f;
            SlamTimer = 0f;
            SlamsDone = 0;
            hitVictims.Clear();
            UsedThisRound = false;
        }
    }
}
