using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum OkadaComboStage : byte
    {
        None = 0,
        Arming = 1,
        Stalking = 2,
        Executing = 3,
    }

    /// <summary>
    /// Okada G — Shimatsuken: Calm («Симацукэн: Затишье»).
    /// Requires <see cref="ItemId.OkadaRelic"/> and is once per round in round matches (240 s CD, LVL 3).
    /// 1) Arming (3 s): True Invisibility (immune to True Sight), immobilized/silenced, anchored, -50% incoming damage.
    /// 2) Stalking (up to 7 s, 10 s total): switches to regular invisibility at 275 u/s; any attack, item, or skill (except D Manslayer) cancels stealth.
    ///    When an enemy hero enters 550 u, immediately triggers the cinematic combo finisher.
    /// 3) Executing (1.9 s): force-ends enemy combos, performs 4 rapid Pure slashes from different angles (t = 0, 0.3, 0.5, 0.7 s),
    ///    undispellably stuns the target for 1.3 s at t = 0.5 s, and finishes with a 4-tick Pure blood burst (t = 1.3..1.6 s) + Tier 3 Heal Reduction (-60%, 2 s).
    /// </summary>
    public sealed class OkadaCombo : Ability
    {
        public const string Name = "okada_combo";

        public float MaxInvisDuration { get; private set; } = 10.0f;
        public float ActivationDelay { get; private set; } = 3.0f;
        public float ActivationRadius { get; private set; } = 550f;
        public float DamageReductionPercent { get; private set; } = 50f;
        public float StalkMoveSpeed { get; private set; } = 275f;
        public float SlashAgiMult { get; private set; } = 2.20f;
        public float LastTotalAgiMult { get; private set; } = 7.20f;
        public int LastTicks { get; private set; } = 4;
        public float LastTickInterval { get; private set; } = 0.10f;
        public float HoldStunDuration { get; private set; } = 1.30f;
        public float ExecuteDuration { get; private set; } = 1.90f;

        // Snapshot-serialized runtime state
        public OkadaComboStage Stage { get; private set; }
        public float StageElapsed { get; private set; }
        public int TargetId { get; private set; } = -1;
        public byte ExecStep { get; private set; }
        public bool UsedThisRound { get; private set; }

        public bool Active => Stage != OkadaComboStage.None;
        public int CombatLevel { get; private set; } = 3;
        public override int BaseCombatLevel => CombatLevel;
        public override bool IsCombo => true;
        public override DamageKind DamageKind => DamageKind.Pure;
        public override bool HasCombatLevel => true;
        internal override bool HasSnapshotState => true;
        internal override bool BreaksInvisibilityOnCast => false;
        internal override bool IsComboAnchoredActive(Unit caster) =>
            Stage == OkadaComboStage.Arming || Stage == OkadaComboStage.Executing;
        internal override bool IgnoresStunDuringActive(Unit caster) =>
            Stage == OkadaComboStage.Arming || Stage == OkadaComboStage.Executing;

        public override float AmbientRangeHintFor(Unit caster) =>
            Stage == OkadaComboStage.Arming || Stage == OkadaComboStage.Stalking ? ActivationRadius : 0f;

        public override bool IsLocked(Simulation sim, Unit caster) =>
            sim != null && sim.Rounds.Enabled && (caster == null || !caster.HasItem(ItemId.OkadaRelic));

        public override bool IsExhausted(Simulation sim, Unit caster) =>
            sim != null && sim.Rounds.Enabled && !sim.Wtf && UsedThisRound;

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            !Active && (!sim.Rounds.Enabled || (caster.HasItem(ItemId.OkadaRelic) && (!UsedThisRound || sim.Wtf)));

        public static OkadaCombo FromData() => new OkadaCombo
        {
            CombatLevel = (int)Kv1.Float(HeroData.Ability(Name), "CombatLevel", 3f),
            CastTime = HeroData.Value(Name, "custom_cast_time"),
            Cooldown = HeroData.Value(Name, "custom_cooldown"),
            MaxInvisDuration = HeroData.Value(Name, "max_invis_duration"),
            ActivationDelay = HeroData.Value(Name, "invis_activation_delay"),
            ActivationRadius = HeroData.Value(Name, "invis_activation_radius"),
            DamageReductionPercent = HeroData.Value(Name, "dmg_reduct"),
            StalkMoveSpeed = HeroData.Value(Name, "movespeed"),
            SlashAgiMult = HeroData.Value(Name, "slash_agi_mult"),
            LastTotalAgiMult = HeroData.Value(Name, "last_total_agi_mult"),
            LastTicks = Math.Max(1, (int)HeroData.Value(Name, "last_ticks")),
            LastTickInterval = HeroData.Value(Name, "last_tick_interval"),
            HoldStunDuration = HeroData.Value(Name, "hold_stun_duration"),
            ExecuteDuration = HeroData.Value(Name, "execute_duration"),
        };

        public static OkadaCombo Of(Unit u) => u?.FindAbility<OkadaCombo>();

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Stage == OkadaComboStage.Arming || Stage == OkadaComboStage.Stalking)
            {
                remainingSeconds = MathF.Max(0f, MaxInvisDuration - StageElapsed);
                return MaxInvisDuration > 0f ? Math.Clamp(remainingSeconds / MaxInvisDuration, 0f, 1f) : 0f;
            }
            if (Stage == OkadaComboStage.Executing)
            {
                remainingSeconds = MathF.Max(0f, ExecuteDuration - StageElapsed);
                return ExecuteDuration > 0f ? Math.Clamp(remainingSeconds / ExecuteDuration, 0f, 1f) : 0f;
            }
            remainingSeconds = 0f;
            return 0f;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (!CanCast(sim, caster)) return;
            if (sim.Rounds.Enabled && !sim.Wtf) UsedThisRound = true;

            Stage = OkadaComboStage.Arming;
            StageElapsed = 0f;
            TargetId = -1;
            ExecStep = 0;

            var invis = sim.ApplyModifier<OkadaComboInvisModifier>(caster, caster, MaxInvisDuration, isDirect: true);
            if (invis != null)
            {
                invis.IsArming = true;
                invis.MoveSpeedOverride = StalkMoveSpeed;
                invis.DamageReduction = DamageReductionPercent;
                invis.TotalDuration = MaxInvisDuration;
            }

            EmitCue(sim, caster, OkadaCues.GArmStart, caster.Position);
        }

        internal override void OnOwnerOtherCastStart(Simulation sim, Unit caster, Ability other)
        {
            if (Stage == OkadaComboStage.Stalking && other != null && !(other is OkadaD) && other != this)
                CancelStealth(caster);
        }

        internal override void OnOwnerDealtDamage(Simulation sim, Unit owner, Unit target, float damage)
        {
            if (Stage == OkadaComboStage.Stalking && damage > 0f)
                CancelStealth(owner);
        }

        internal override bool OnOwnerOrder(Simulation sim, Unit caster, Order order)
        {
            if (Stage == OkadaComboStage.Stalking
                && (order.Kind == OrderKind.UseItem || order.Kind == OrderKind.AttackMove))
                CancelStealth(caster);
            return false;
        }

        void CancelStealth(Unit caster)
        {
            if (Stage != OkadaComboStage.Arming && Stage != OkadaComboStage.Stalking) return;
            Stage = OkadaComboStage.None;
            StageElapsed = 0f;
            TargetId = -1;
            ExecStep = 0;
            OkadaCommon.RemoveModifiers<OkadaComboInvisModifier>(caster);
        }

        void StartExecution(Simulation sim, Unit caster, Unit target)
        {
            OkadaCommon.RemoveModifiers<OkadaComboInvisModifier>(caster);

            if (sim.IsAuthority)
            {
                var dir = OkadaCommon.SafeDir(target.Position - caster.Position, caster.Facing);
                int lvl = Simulation.BoostCombatLevel(caster, BaseCombatLevel, out int clampDelta);
                float estTotal = caster.Agility * (4f * SlashAgiMult + LastTotalAgiMult);
                var def = sim.ResolveDefense(target, lvl, dir, caster.Position, canParry: false, out _,
                    target.Position, blockedDamage: estTotal, attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                {
                    Stage = OkadaComboStage.None;
                    StageElapsed = 0f;
                    TargetId = -1;
                    ExecStep = 0;
                    return;
                }

                sim.ForceEndHeroCombos(target);
                target.MoveTarget = null;
                target.Knockback = null;
                sim.CancelCast(target, startCooldown: false);
                sim.EndDash(target, DashEnd.Interrupted);
            }

            caster.MoveTarget = null;
            caster.Knockback = null;
            sim.EndDash(caster, DashEnd.Interrupted);

            Stage = OkadaComboStage.Executing;
            StageElapsed = 0f;
            TargetId = target.Id;
            ExecStep = 0;

            var prot = sim.ApplyModifier<OkadaComboProtectModifier>(caster, caster, ExecuteDuration, isDirect: true);
            if (prot != null)
            {
                prot.DamageReduction = DamageReductionPercent;
                prot.TotalDuration = ExecuteDuration;
            }

            // Step 0 (t = 0.0 s): teleport in front of target + slash 1
            TeleportAround(sim, caster, target, OkadaCommon.SafeDir(target.Facing, Vector2.UnitX) * 200f);
            DealComboSlash(sim, caster, target, SlashAgiMult);
            EmitCue(sim, caster, OkadaCues.GSlash1, target.Position);
            ExecStep = 1;
        }

        void TeleportAround(Simulation sim, Unit caster, Unit target, Vector2 offset)
        {
            Vector2 pos = sim.ClampBlink(caster.Position, target.Position + offset);
            caster.SnapPosition(pos, sim.Tick);
            Simulation.Face(caster, OkadaCommon.SafeDir(target.Position - pos, caster.Facing), instant: true);
        }

        void DealComboSlash(Simulation sim, Unit caster, Unit target, float agiMult)
        {
            if (!sim.IsAuthority || target == null || !target.IsAlive) return;
            float raw = OkadaCommon.ApplyPreyBonus(caster, target, caster.Agility * agiMult);
            sim.ApplyDamage(caster, target, raw, bypassInvulnerability: true, isDirect: true);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (Stage == OkadaComboStage.None) return;
            if (!caster.IsAlive)
            {
                ForceEndCombo(sim, caster);
                return;
            }

            StageElapsed += dt;

            if (Stage == OkadaComboStage.Arming)
            {
                if (StageElapsed >= ActivationDelay)
                {
                    Stage = OkadaComboStage.Stalking;
                    var invis = caster.FindModifier<OkadaComboInvisModifier>();
                    if (invis != null) invis.IsArming = false;
                    EmitCue(sim, caster, OkadaCues.GStalkReady, caster.Position);
                }
                else return;
            }

            if (Stage == OkadaComboStage.Stalking)
            {
                if (StageElapsed >= MaxInvisDuration || caster.FindModifier<OkadaComboInvisModifier>() == null)
                {
                    CancelStealth(caster);
                    return;
                }

                // Auto-trigger on closest living enemy hero within ActivationRadius
                Unit closest = null;
                float bestDistSq = ActivationRadius * ActivationRadius;
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var u = sim.Units[i];
                    if (!u.IsAlive || u.Kind != UnitKind.Hero || u.Team == caster.Team || u.IsHiddenByItem) continue;
                    if (!sim.CanHitEnemy(caster, u, isDirect: true)) continue;
                    float dSq = Vector2.DistanceSquared(caster.Position, u.Position);
                    if (dSq <= bestDistSq)
                    {
                        bestDistSq = dSq;
                        closest = u;
                    }
                }
                if (closest != null)
                    StartExecution(sim, caster, closest);
                return;
            }

            if (Stage == OkadaComboStage.Executing)
            {
                var target = sim.GetUnit(TargetId);
                if (ExecStep == 1 && StageElapsed >= 0.30f)
                {
                    if (target != null && target.IsAlive)
                    {
                        Vector2 right = OkadaCommon.RightOf(OkadaCommon.SafeDir(target.Facing, Vector2.UnitX));
                        TeleportAround(sim, caster, target, right * 150f);
                        DealComboSlash(sim, caster, target, SlashAgiMult);
                        EmitCue(sim, caster, OkadaCues.GSlash2, target.Position);
                    }
                    ExecStep = 2;
                }
                if (ExecStep == 2 && StageElapsed >= 0.50f)
                {
                    if (target != null && target.IsAlive)
                    {
                        Vector2 back = -OkadaCommon.SafeDir(target.Facing, Vector2.UnitX) * 200f;
                        TeleportAround(sim, caster, target, back);
                        if (sim.IsAuthority)
                        {
                            var hold = sim.ApplyModifier<OkadaComboHoldModifier>(target, caster, HoldStunDuration, isDirect: true, bypassInvulnerability: true);
                            if (hold != null) hold.TotalDuration = HoldStunDuration;
                        }
                        DealComboSlash(sim, caster, target, SlashAgiMult);
                        EmitCue(sim, caster, OkadaCues.GSlash3, target.Position);
                    }
                    ExecStep = 3;
                }
                if (ExecStep == 3 && StageElapsed >= 0.70f)
                {
                    if (target != null && target.IsAlive)
                    {
                        Simulation.Face(caster, OkadaCommon.SafeDir(target.Position - caster.Position, caster.Facing), instant: true);
                        DealComboSlash(sim, caster, target, SlashAgiMult);
                        EmitCue(sim, caster, OkadaCues.GPierce4, caster.Position);
                    }
                    ExecStep = 4;
                }
                if (ExecStep == 4 && StageElapsed >= 1.10f)
                {
                    if (target != null && target.IsAlive)
                    {
                        Simulation.Face(caster, OkadaCommon.SafeDir(target.Position - caster.Position, caster.Facing), instant: true);
                        EmitCue(sim, caster, OkadaCues.GFinisherWindup, target.Position);
                    }
                    ExecStep = 5;
                }

                // Final 4-tick blood burst starting at t = 1.30 s (steps 5..5+LastTicks-1)
                int maxBurstStep = 5 + LastTicks;
                while (ExecStep >= 5 && ExecStep < maxBurstStep)
                {
                    int tickIdx = ExecStep - 5;
                    float tickTime = 1.30f + tickIdx * LastTickInterval;
                    if (StageElapsed < tickTime) break;

                    if (target != null && target.IsAlive)
                    {
                        if (tickIdx == 0)
                            EmitCue(sim, caster, OkadaCues.GBloodFinisher, target.Position);
                        DealComboSlash(sim, caster, target, LastTotalAgiMult / LastTicks);
                    }
                    ExecStep++;
                }

                if (StageElapsed >= ExecuteDuration)
                {
                    Stage = OkadaComboStage.None;
                    StageElapsed = 0f;
                    TargetId = -1;
                    ExecStep = 0;
                    OkadaCommon.RemoveModifiers<OkadaComboProtectModifier>(caster);
                    if (caster.IsAlive)
                    {
                        Vector2 settled = sim.FindClearSpace(caster, caster.Position);
                        if (settled != caster.Position) caster.SnapPosition(settled, sim.Tick);
                    }
                }
            }
        }

        internal override void ForceEndCombo(Simulation sim, Unit caster)
        {
            Stage = OkadaComboStage.None;
            StageElapsed = 0f;
            TargetId = -1;
            ExecStep = 0;
            OkadaCommon.RemoveModifiers<OkadaComboInvisModifier>(caster);
            OkadaCommon.RemoveModifiers<OkadaComboProtectModifier>(caster);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ForceEndCombo(sim, caster);

        internal override void ResetRoundUsage() => UsedThisRound = false;

        internal override void ResetSnapshotState()
        {
            Stage = OkadaComboStage.None;
            StageElapsed = 0f;
            TargetId = -1;
            ExecStep = 0;
            UsedThisRound = false;
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(UsedThisRound);
            if (Stage == OkadaComboStage.None) return;
            w.Write(StageElapsed);
            w.Write(TargetId);
            w.Write(ExecStep);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            ResetSnapshotState();
            byte raw = r.ReadByte();
            if (raw > (byte)OkadaComboStage.Executing) throw new InvalidDataException("Bad OkadaCombo stage.");
            Stage = (OkadaComboStage)raw;
            UsedThisRound = r.ReadBoolean();
            if (Stage == OkadaComboStage.None) return;
            StageElapsed = r.ReadSingle();
            TargetId = r.ReadInt32();
            ExecStep = r.ReadByte();
            if (!(StageElapsed >= 0f && StageElapsed <= 30f)) throw new InvalidDataException("Bad OkadaCombo elapsed.");
        }
    }
}
