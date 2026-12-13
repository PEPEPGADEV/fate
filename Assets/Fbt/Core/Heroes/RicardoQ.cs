using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Ricardo Q (ricardo_q — Brawler Chain / «Серия ударов»): LVL 1 point-directional recast melee chain
    /// (2 base hits, 3 at 5+ stacks; with "Don't Resist" 3/4/5 hits at 0/5/10 stacks). Each cast lunges forward,
    /// deals punch damage + short push + stun + Bleed; the final hit is a heavy finishing kick that knocks enemies
    /// back and triggers a wall-slam bonus on terrain impact.
    /// </summary>
    public sealed class RicardoQ : Ability
    {
        public const string Name = "ricardo_q";

        public const int CuePunchBase = 10; // 10 + stepIdx (1..4)
        public const int CueKick = 20;
        public const int CueHitBase = 100;  // 100 + ((stepIdx & 7) << 6) + (victimId & 63)

        public int CombatLevel { get; set; } = 1;
        public float RecastWindow { get; private set; } = 1.20f;
        public float StepLock { get; private set; } = 0.22f;
        public float LungeDistance { get; private set; } = 135f;
        public float LungeDurationConfig { get; private set; } = 0.14f;
        public float HitRange { get; private set; } = 195f;
        public float HitWidth { get; private set; } = 135f;
        public float PunchDamageMultiplier { get; private set; } = 0.90f;
        public float KickDamageMultiplier { get; private set; } = 1.45f;
        public float MarkedBonusMultiplier { get; private set; } = 0.45f;
        public float PunchPushDistance { get; private set; } = 145f;
        public float PunchPushDuration { get; private set; } = 0.16f;
        public float KickPushDistance { get; private set; } = 420f;
        public float KickPushDuration { get; private set; } = 0.30f;
        public float PunchStun { get; private set; } = 0f;
        public float KickStun { get; private set; } = 0.45f;
        public float WallSlamDamageMultiplier { get; private set; } = 1.30f;
        public float WallSlamStun { get; private set; } = 0.75f;

        public int ChainStep { get; private set; }
        public int ChainMaxHits { get; private set; }
        public float RecastRemaining { get; private set; }
        public float LungeRemaining { get; private set; }
        public float LungeDuration { get; private set; }
        public Vector2 LungeDir { get; private set; } = Vector2.UnitX;
        public bool ChainEmpowered { get; private set; }
        public bool ChainHadMark { get; private set; }
        public bool ChainHitFinal { get; private set; }

        public bool Active => LungeRemaining > 1e-4f;
        public bool InRecastWindow => ChainStep > 0 && RecastRemaining > 1e-4f;

        public static RicardoQ Of(Unit unit) => unit?.FindAbility<RicardoQ>();

        public static RicardoQ FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            return new RicardoQ
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 1f)),
                CastTime = Math.Max(0.02f, Kv1.Float(v, "custom_cast_time", 0.06f)),
                Cooldown = Math.Max(1f, Kv1.Float(v, "custom_cooldown", 7.5f)),
                RecastWindow = Math.Max(0.3f, Kv1.Float(v, "recast_window", 1.20f)),
                StepLock = Math.Max(0.05f, Kv1.Float(v, "step_lock", 0.22f)),
                LungeDistance = Math.Max(0f, Kv1.Float(v, "lunge_distance", 135f)),
                LungeDurationConfig = Math.Clamp(Kv1.Float(v, "lunge_duration", 0.14f), 0.04f, 0.50f),
                HitRange = Math.Max(80f, Kv1.Float(v, "hit_range", 195f)),
                HitWidth = Math.Max(40f, Kv1.Float(v, "hit_width", 135f)),
                PunchDamageMultiplier = Math.Max(0f, Kv1.Float(v, "punch_damage_multiplier", 0.90f)),
                KickDamageMultiplier = Math.Max(0f, Kv1.Float(v, "kick_damage_multiplier", 1.45f)),
                MarkedBonusMultiplier = Math.Max(0f, Kv1.Float(v, "marked_bonus_multiplier", 0.45f)),
                PunchPushDistance = Math.Max(0f, Kv1.Float(v, "punch_push_distance", 145f)),
                PunchPushDuration = Math.Max(0.05f, Kv1.Float(v, "punch_push_duration", 0.16f)),
                KickPushDistance = Math.Max(0f, Kv1.Float(v, "kick_push_distance", 420f)),
                KickPushDuration = Math.Max(0.05f, Kv1.Float(v, "kick_push_duration", 0.30f)),
                PunchStun = Math.Max(0f, Kv1.Float(v, "punch_stun", 0f)),
                KickStun = Math.Max(0f, Kv1.Float(v, "kick_stun", 0.45f)),
                WallSlamDamageMultiplier = Math.Max(0f, Kv1.Float(v, "wall_slam_damage_multiplier", 1.30f)),
                WallSlamStun = Math.Max(0f, Kv1.Float(v, "wall_slam_stun", 0.75f)),
            };
        }

        public static int EncodePunchCue(int stepIdx) => CuePunchBase + Math.Clamp(stepIdx, 1, 7);

        public static int EncodeHitCue(int stepIdx, int victimUnitId) =>
            CueHitBase + ((stepIdx & 7) << 6) + (victimUnitId & 63);

        public static bool TryDecodeHitCue(int secondaryId, out int stepIdx, out int victimUnitId)
        {
            if (secondaryId >= CueHitBase && secondaryId < CueHitBase + 512)
            {
                int raw = secondaryId - CueHitBase;
                stepIdx = raw >> 6;
                victimUnitId = raw & 63;
                return true;
            }
            stepIdx = 0;
            victimUnitId = -1;
            return false;
        }

        public int MaxHitsFor(Unit caster)
        {
            int stacks = RicardoD.Of(caster)?.Stacks ?? 0;
            if (RicardoTalents.HasDontResist(caster))
                return stacks >= 10
                    ? RicardoTalents.DontResistMaxHits
                    : stacks >= 5
                        ? RicardoTalents.DontResistMidHits
                        : RicardoTalents.DontResistBaseHits;
            return stacks >= 5 ? 3 : 2;
        }

        int EffectiveChainMaxHits(Unit caster) =>
            Math.Max(ChainStep, MaxHitsFor(caster));

        public bool IsFinalKickNext(Unit caster) =>
            ChainStep > 0 && ChainStep + 1 >= EffectiveChainMaxHits(caster);

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override bool AimOnHudClick => true;
        public override float RangeHint => HitRange;
        public override float AreaHint => HitWidth * 0.5f;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (ChainStep > 0 && RecastRemaining > 1e-4f && RecastWindow > 1e-4f)
            {
                remainingSeconds = RecastRemaining;
                return Math.Clamp(RecastRemaining / RecastWindow, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        public override (int current, int max) SlotCounter(Unit caster) =>
            ChainStep > 0 ? (ChainStep, EffectiveChainMaxHits(caster)) : (0, 0);

        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster)
        {
            // Managed in Execute: stays 0 during recast chain and starts full cooldown on final kick or expiry.
        }

        protected internal override void ApplyInterruptCooldown(Simulation sim, Unit caster, bool startCooldown, bool beforeCastStart = false)
        {
            if (!startCooldown) return;
            ClearChainOnly();
            CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            caster.MoveTarget = null;
            caster.Knockback = null;

            if (ChainStep <= 0)
            {
                ChainStep = 1;
                ChainEmpowered = false;
                ChainHadMark = false;
            }
            else
            {
                ChainStep++;
            }

            int maxHits = MaxHitsFor(caster);
            ChainMaxHits = maxHits;
            int stepIdx = ChainStep;
            bool isFinal = ChainStep >= maxHits;
            ChainHitFinal = isFinal;

            int selfIdx = caster.abilities.IndexOf(this);
            if (selfIdx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, selfIdx, position: caster.Position,
                    secondaryId: isFinal ? CueKick : EncodePunchCue(stepIdx));

            ResolveBoxHits(sim, caster, dir, stepIdx, isFinal, selfIdx);

            // Smooth forward lunge following the pushed enemy + brief StepLock (allows Unit.BufferedOrders).
            LungeDir = dir;
            LungeDuration = Math.Clamp(LungeDurationConfig, 0.04f, Math.Max(0.04f, StepLock));
            LungeRemaining = LungeDistance > 1e-3f ? LungeDuration : 0f;
            caster.LockRemaining = Math.Max(caster.LockRemaining, StepLock);

            if (isFinal)
            {
                // Preserve ChainEmpowered / ChainHadMark until next chain for in-flight OnKnockbackWallHit.
                ChainStep = 0;
                ChainMaxHits = 0;
                RecastRemaining = 0f;
                CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
            }
            else
            {
                RecastRemaining = RecastWindow;
                CooldownRemaining = 0f;
            }
        }

        void ResolveBoxHits(Simulation sim, Unit caster, Vector2 forward, int stepIdx, bool isFinal, int selfIdx)
        {
            var d = RicardoD.Of(caster);
            var origin = caster.Position;
            var right = new Vector2(-forward.Y, forward.X);
            float maxAlong = HitRange + Simulation.HullRadius;
            float maxPerp = HitWidth * 0.5f + Simulation.HullRadius;
            float baseMult = (isFinal ? KickDamageMultiplier : PunchDamageMultiplier)
                + (RicardoTalents.HasRelentlessBrawler(caster) ? RicardoTalents.RelentlessBrawlerStrMult : 0f);
            int attackLvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);

            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var enemy = units[i];
                if (!sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;

                var seen = sim.SeenPosition(caster, enemy);
                var delta = seen - origin;
                float along = Vector2.Dot(delta, forward);
                if (along < -Simulation.HullRadius || along > maxAlong) continue;
                float perp = MathF.Abs(Vector2.Dot(delta, right));
                if (perp > maxPerp) continue;

                bool previewEmp = ChainEmpowered || (d != null && d.IsEmpoweredTarget(caster, enemy));
                bool previewMarked = ChainHadMark || (d != null && d.HasMark(caster, enemy));
                float estRaw = caster.Strength * (baseMult + (previewEmp ? MarkedBonusMultiplier : 0f));
                float estScaled = d != null ? d.ScaleSkillDamage(caster, enemy, estRaw, previewMarked) : estRaw;

                var def = sim.ResolveDefense(enemy, attackLvl, forward, origin, canParry: false, out _, seen,
                    blockedDamage: sim.EstimateHitDamage(caster, enemy, estScaled, magical: true),
                    attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                if (!ChainEmpowered && d != null && d.TryConsumeEmpowered(sim, caster, enemy, out bool actualMark))
                {
                    ChainEmpowered = true;
                    if (actualMark) ChainHadMark = true;
                }

                bool empForHit = ChainEmpowered;
                bool hadMarkForHit = ChainHadMark || (d != null && d.HasMark(caster, enemy));
                if (hadMarkForHit) ChainHadMark = true;
                float rawDmg = caster.Strength * (baseMult + (empForHit ? MarkedBonusMultiplier : 0f));
                float scaledDmg = d != null ? d.ScaleSkillDamage(caster, enemy, rawDmg, hadMarkForHit) : rawDmg;

                if (selfIdx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, selfIdx, position: seen,
                        secondaryId: EncodeHitCue(stepIdx, enemy.Id));

                float preHp = enemy.Health;
                float dealt = sim.ApplyMagicalDamage(caster, enemy, scaledDmg, isDirect: false);
                bool lethalSaved = dealt <= 0f && enemy.IsAlive && preHp <= 1.001f && !sim.IsCounterBlocked(caster, enemy);
                if (!lethalSaved && sim.WasHitCountered(caster, enemy, dealt)) continue;

                if (enemy.IsAlive)
                {
                    float stunDur = isFinal ? KickStun : PunchStun;
                    if (stunDur > 0f)
                        sim.ApplyModifier<StunModifier>(enemy, caster, stunDur, isDirect: isFinal);
                    d?.ApplyBleed(sim, caster, enemy, isFinal ? 2 : 1, hadMarkForHit);
                }

                float pushDist = isFinal ? KickPushDistance : PunchPushDistance;
                float pushDur = isFinal ? KickPushDuration : PunchPushDuration;
                if (pushDist > 0f && pushDur > 0f && sim.CanDisplaceAfterHit(caster, enemy, preHp, dealt))
                {
                    sim.ApplyKnockback(enemy, caster, forward, pushDist, pushDur,
                        height: isFinal ? 42f : 18f,
                        isDirect: isFinal,
                        source: isFinal ? this : null);
                }
            }
        }

        protected internal override void OnKnockbackWallHit(Simulation sim, Unit caster, Unit target) =>
            RicardoD.Of(caster)?.ApplyWallSlamBonus(sim, caster, target, WallSlamDamageMultiplier, WallSlamStun, ChainHadMark);

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (LungeRemaining > 0f)
            {
                if (!caster.IsAlive || caster.IsStunned || caster.Knockback != null || caster.Dash != null)
                {
                    StopLunge(sim, caster);
                }
                else
                {
                    float stepDt = Math.Min(dt, LungeRemaining);
                    float speed = LungeDuration > 1e-4f ? LungeDistance / LungeDuration : 0f;
                    float move = speed * stepDt;
                    if (move > 1e-4f)
                    {
                        if (sim.Nav != null && sim.Nav.IsLoaded)
                            caster.Position = Simulation.SlideStep(sim.Nav, caster.Position, LungeDir, move);
                        else
                            caster.Position += LungeDir * move;
                    }
                    LungeRemaining = Math.Max(0f, LungeRemaining - stepDt);
                    if (LungeRemaining <= 1e-4f)
                        StopLunge(sim, caster);
                }
            }

            if (ChainStep > 0 && RecastRemaining > 0f && caster.Casting != this)
            {
                RecastRemaining = Math.Max(0f, RecastRemaining - dt);
                if (RecastRemaining <= 1e-4f)
                {
                    ClearChainOnly();
                    CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
                }
            }
        }

        void StopLunge(Simulation sim, Unit caster)
        {
            LungeRemaining = 0f;
            if (caster != null && caster.IsAlive && sim?.Nav != null && sim.Nav.IsLoaded
                && !sim.Nav.IsWalkablePoint(caster.Position.X, caster.Position.Y))
                caster.Position = sim.SettleOnNav(caster.Position);
            if (caster != null && caster.IsAlive)
                sim?.SettleUnit(caster);
        }

        void ClearChainOnly()
        {
            ChainStep = 0;
            ChainMaxHits = 0;
            RecastRemaining = 0f;
            ChainEmpowered = false;
            ChainHadMark = false;
            ChainHitFinal = false;
        }

        internal override void OnOwnerStunned(Simulation sim, Unit owner, bool subTick)
        {
            if (LungeRemaining > 0f) StopLunge(sim, owner);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit owner)
        {
            if (ChainStep > 0)
                CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(owner);
            ResetSnapshotState();
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (LungeRemaining > 0f) StopLunge(sim, caster);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetSnapshotState();

        internal override bool HasSnapshotState =>
            ChainStep != 0 || ChainMaxHits != 0 || RecastRemaining > 0f || LungeRemaining > 0f
            || ChainEmpowered || ChainHadMark || ChainHitFinal;

        internal override void ResetSnapshotState()
        {
            ChainStep = 0;
            ChainMaxHits = 0;
            RecastRemaining = 0f;
            LungeRemaining = 0f;
            LungeDuration = 0f;
            LungeDir = Vector2.UnitX;
            ChainEmpowered = false;
            ChainHadMark = false;
            ChainHitFinal = false;
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Math.Clamp(ChainStep, 0, 8));
            w.Write((byte)Math.Clamp(ChainMaxHits, 0, 8));
            w.Write(RecastRemaining);
            w.Write(LungeRemaining);
            w.Write(LungeDuration);
            w.Write(LungeDir.X);
            w.Write(LungeDir.Y);
            w.Write(ChainEmpowered);
            w.Write(ChainHadMark);
            w.Write(ChainHitFinal);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            ChainStep = r.ReadByte();
            ChainMaxHits = r.ReadByte();
            RecastRemaining = r.ReadSingle();
            LungeRemaining = r.ReadSingle();
            LungeDuration = r.ReadSingle();
            LungeDir = new Vector2(r.ReadSingle(), r.ReadSingle());
            ChainEmpowered = r.ReadBoolean();
            ChainHadMark = r.ReadBoolean();
            ChainHitFinal = r.ReadBoolean();
            if (ChainStep > 8 || ChainMaxHits > 8
                || !(RecastRemaining >= 0f && RecastRemaining <= 10f)
                || !(LungeRemaining >= 0f && LungeRemaining <= 5f)
                || !(LungeDuration >= 0f && LungeDuration <= 5f)
                || !Simulation.IsFinite(LungeDir))
                throw new InvalidDataException("Bad Ricardo Q state.");
        }
    }
}
