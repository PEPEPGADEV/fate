using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Okada E — Iaido Stance: Lethal Draw («Иайдо-стойка»).
    /// Okada enters the exact same crouched iaido stance and 280 u trigger ring as his W decoy clone for up to 2.4 s
    /// (creating a genuine samurai mindgame where enemies cannot tell the real stance from the W decoy).
    /// - Proximity auto-draw: any enemy hero stepping within 280 u after the 0.20 s arm delay triggers an instant
    ///   LVL-2 piercing iaido lunge through them, dealing heavy magical damage and stunning for 0.55 s.
    /// - Manual recast E (0 s cast): lunges immediately toward the cursor, slicing through enemies and rooting for 0.70 s.
    /// - Moving, stopping, or casting another ability (such as D parry) cancels the stance cleanly at 50% cooldown.
    /// </summary>
    public sealed class OkadaE : Ability, ISlotHighlightAbility
    {
        public const string Name = "okada_chest";

        public float StanceDuration { get; private set; } = 2.40f;
        public float StanceArmDelay { get; private set; } = 0.20f;
        public float TriggerRadius { get; private set; } = 280f;
        public float DashDistance { get; private set; } = 620f;
        public float ManslayerDashDistance { get; private set; } = 740f;
        public float DashSpeed { get; private set; } = 2850f;
        public float StrikeWidth { get; private set; } = 195f;
        public float AgiMultiplier { get; private set; } = 3.20f;
        public float MaxChargeBonusPercent { get; private set; } = 75f;
        public float RootDuration { get; private set; } = 0.70f;
        public float TrapStunDuration { get; private set; } = 0.55f;
        public float DamageReductionPercent { get; private set; } = 35f;

        // Snapshot-serialized stance & lunge state
        public bool StanceActive { get; private set; }
        public float StanceRemaining { get; private set; }
        public float StanceArmRemaining { get; private set; }
        public Vector2 StanceFacing { get; private set; } = Vector2.UnitX;
        public bool StanceManslayer { get; private set; }

        public bool DashActive { get; private set; }
        public bool DashManslayer { get; private set; }
        public bool DashWasCounter { get; private set; }
        public float DashChargeFraction { get; private set; }
        public Vector2 DashDirection { get; private set; } = Vector2.UnitX;

        public float ChargeFraction =>
            StanceActive && StanceDuration > 1e-4f
                ? Math.Clamp((StanceDuration - StanceRemaining) / StanceDuration, 0f, 1f)
                : 0f;

        public float ChargeDamageMultiplier(float chargeFrac) =>
            1f + Math.Clamp(chargeFrac, 0f, 1f) * (MathF.Max(0f, MaxChargeBonusPercent) / 100f);

        readonly HashSet<int> hitIds = new HashSet<int>();

        public int CombatLevel { get; private set; } = 2;
        public override int BaseCombatLevel => CombatLevel;
        public override DamageKind DamageKind => DamageKind.Magical;
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.DashSlash;
        public override float RangeHint => DashDistance;
        public override bool HasCombatLevel => true;
        internal override bool HasSnapshotState => true;

        public static OkadaE FromData() => new OkadaE
        {
            CombatLevel = (int)Kv1.Float(HeroData.Ability(Name), "CombatLevel", 2f),
            CastTime = HeroData.Value(Name, "custom_cast_time"),
            Cooldown = HeroData.Value(Name, "custom_cooldown"),
            StanceDuration = HeroData.Value(Name, "stance_duration"),
            StanceArmDelay = HeroData.Value(Name, "stance_arm_delay"),
            TriggerRadius = HeroData.Value(Name, "trigger_radius"),
            DashDistance = HeroData.Value(Name, "dash_distance"),
            ManslayerDashDistance = HeroData.Value(Name, "manslayer_dash_distance"),
            DashSpeed = HeroData.Value(Name, "dash_speed"),
            StrikeWidth = HeroData.Value(Name, "strike_width"),
            AgiMultiplier = HeroData.Value(Name, "agi_mult"),
            MaxChargeBonusPercent = Kv1.Float(Kv1.Block(HeroData.Ability(Name), "AbilityValues"), "max_charge_bonus_pct", 75f),
            RootDuration = HeroData.Value(Name, "root_duration"),
            TrapStunDuration = HeroData.Value(Name, "trap_stun_duration"),
            DamageReductionPercent = HeroData.Value(Name, "dmg_reduct"),
        };

        public static OkadaE Of(Unit u) => u?.FindAbility<OkadaE>();

        public float EffectiveDashDistance(Unit caster, bool empowered) =>
            (empowered ? ManslayerDashDistance : DashDistance)
            + (OkadaTalents.HasDeepCut(caster) ? OkadaTalents.DeepCutBonusEDashDist : 0f);

        public float EffectiveAgiMultiplier(Unit caster) =>
            AgiMultiplier
            + (OkadaTalents.HasDeepCut(caster) ? OkadaTalents.DeepCutBonusEAgiMult : 0f)
            + (OkadaTalents.HasFalconSwordplay(caster) ? OkadaTalents.FalconBonusEAgiMult : 0f);

        public float EffectiveCounterStun(Unit caster) =>
            TrapStunDuration + (OkadaTalents.HasDeepCut(caster) ? OkadaTalents.DeepCutBonusEStun : 0f);

        public override float RangeHintFor(Unit caster) =>
            EffectiveDashDistance(caster, OkadaCommon.HasManslayer(caster));

        public override float CastTimeFor(Unit caster) => StanceActive ? 0f : base.CastTimeFor(caster);

        public override int EffectiveCombatLevel(Unit caster)
        {
            int lvl = BaseCombatLevel;
            if ((OkadaTalents.HasSwordGenius(caster) || OkadaTalents.HasHitokiriOfTosa(caster)) && OkadaCommon.HasManslayer(caster))
                lvl = Math.Min(3, lvl + 1);
            return Simulation.BoostCombatLevel(caster, lvl);
        }

        public bool IsSlotHighlighted(Simulation sim, Unit caster) => StanceActive;

        public override string SlotBadgeText(Unit caster) =>
            StanceActive ? $"×{ChargeDamageMultiplier(ChargeFraction):0.#}" : null;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (StanceActive && StanceDuration > 1e-4f)
            {
                remainingSeconds = StanceRemaining;
                return Math.Clamp(StanceRemaining / StanceDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            StanceActive ? (!caster.IsStunned && !caster.IsRooted) : !caster.IsStunned;

        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster)
        {
            if (StanceActive)
            {
                CooldownRemaining = 0f;
                return;
            }
            CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
        }

        protected internal override bool TryInterceptOrder(Simulation sim, Unit caster, Order order)
        {
            if (!StanceActive) return false;
            if (order.Kind == OrderKind.Cast && order.AbilityIndex == caster.abilities.IndexOf(this))
                return false; // Let recast Execute handle the iaido draw!

            // Moving, stopping, or casting any other skill (e.g. D parry or W swap) exits stance cleanly at 50% CD.
            if (order.Kind == OrderKind.Move || order.Kind == OrderKind.Stop || order.Kind == OrderKind.Cast
                || order.Kind == OrderKind.AttackMove)
            {
                ExitStance(sim, caster, refundHalfCooldown: true);
                return false;
            }
            return false;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (StanceActive)
            {
                LaunchIaidoLunge(sim, caster, target.Point, isAutoCounter: false);
                return;
            }

            Vector2 dir = OkadaCommon.SafeDir(target.Point - caster.Position, caster.Facing);
            caster.MoveTarget = null;
            caster.ClearBufferedOrders();
            Simulation.Face(caster, dir, instant: true);

            StanceActive = true;
            StanceRemaining = StanceDuration;
            StanceArmRemaining = StanceArmDelay;
            StanceFacing = dir;
            StanceManslayer = OkadaCommon.HasManslayer(caster);
            CooldownRemaining = 0f;

            var mod = sim.ApplyModifier<OkadaIaidoStanceModifier>(caster, caster, StanceDuration + 0.1f, isDirect: false);
            if (mod != null)
            {
                mod.DamageReduction = DamageReductionPercent;
                mod.TotalDuration = StanceDuration;
            }

            EmitCue(sim, caster, OkadaCues.EIaidoStance, caster.Position);
        }

        void LaunchIaidoLunge(Simulation sim, Unit caster, Vector2 aimPoint, bool isAutoCounter)
        {
            bool empowered = StanceManslayer || OkadaCommon.HasManslayer(caster) || OkadaTalents.HasSwordGenius(caster);
            bool manslayer = StanceManslayer || OkadaCommon.HasManslayer(caster);
            float chargeFrac = ChargeFraction;
            Vector2 dir = OkadaCommon.SafeDir(aimPoint - caster.Position, StanceFacing);

            ExitStance(sim, caster, refundHalfCooldown: false);
            if (caster.IsRooted) return;

            float dist = EffectiveDashDistance(caster, manslayer);
            Vector2 dest = caster.Position + dir * dist;
            Simulation.Face(caster, dir, instant: true);

            DashActive = true;
            DashManslayer = manslayer;
            DashWasCounter = isAutoCounter;
            DashChargeFraction = chargeFrac;
            DashDirection = dir;
            hitIds.Clear();

            int lvl = EffectiveCombatLevel(caster);
            float width = empowered ? StrikeWidth + 70f : StrikeWidth;
            var dp = DashParams.Default(width * 0.5f);
            dp.Level = lvl;
            dp.NoUnitHits = false;
            dp.CollisionRadius = 115f;
            dp.TerrainMode = DashTerrainMode.PassThroughAndSettle;
            dp.Duration = dist / MathF.Max(1f, DashSpeed) + Simulation.TickDt;
            sim.StartDash(caster, this, dest, DashSpeed, dp);
            EmitCue(sim, caster, OkadaCues.EIaidoDash, caster.Position);
        }

        void ExitStance(Simulation sim, Unit caster, bool refundHalfCooldown)
        {
            if (!StanceActive) return;
            StanceActive = false;
            StanceRemaining = 0f;
            StanceArmRemaining = 0f;
            OkadaCommon.RemoveModifiers<OkadaIaidoStanceModifier>(caster);
            float fullCd = sim.Wtf ? 0f : EffectiveCooldown(caster);
            CooldownRemaining = refundHalfCooldown ? fullCd * 0.5f : fullCd;
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (!DashActive || target == null || !sim.IsAuthority) return;
            if (!hitIds.Add(target.Id)) return;
            if (!sim.CanHitEnemy(caster, target, isDirect: false)) return;

            int lvl = EffectiveCombatLevel(caster);
            float mult = EffectiveAgiMultiplier(caster) * ChargeDamageMultiplier(DashChargeFraction);
            if (DashManslayer || OkadaTalents.HasSwordGenius(caster))
                mult *= 1.15f;
            float raw = OkadaCommon.ApplyPreyBonus(caster, target, caster.Agility * mult);
            var def = sim.ResolveDefense(target, lvl, DashDirection, caster.Position, canParry: true, out _,
                blockedDamage: raw, attackerAbility: this, attacker: caster);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried) return;

            float dealt = sim.ApplyMagicalDamage(caster, target, raw, isDirect: false);
            if (dealt > 0f)
            {
                if (!target.IsComboProtected)
                {
                    if (DashWasCounter)
                        sim.ApplyModifier<StunModifier>(target, caster, EffectiveCounterStun(caster), isDirect: false);
                    else
                        sim.ApplyModifier<RootModifier>(target, caster, RootDuration, isDirect: false);
                }
                EmitCue(sim, caster, OkadaCues.EIaidoHit, target.Position);
            }
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            DashActive = false;
            DashWasCounter = false;
            DashChargeFraction = 0f;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (DashActive && caster.Dash == null)
            {
                DashActive = false;
                DashWasCounter = false;
                DashChargeFraction = 0f;
            }

            if (!StanceActive) return;
            if (!caster.IsAlive || caster.IsStunned)
            {
                ExitStance(sim, caster, refundHalfCooldown: false);
                return;
            }

            StanceRemaining -= dt;
            if (StanceArmRemaining > 0f) StanceArmRemaining = MathF.Max(0f, StanceArmRemaining - dt);

            if (sim.IsAuthority && StanceArmRemaining <= 0f)
            {
                Unit intruder = FindNearestIntruder(sim, caster, TriggerRadius);
                if (intruder != null)
                {
                    LaunchIaidoLunge(sim, caster, intruder.Position, isAutoCounter: true);
                    return;
                }
            }

            if (StanceRemaining <= 0f)
                ExitStance(sim, caster, refundHalfCooldown: true);
        }

        static Unit FindNearestIntruder(Simulation sim, Unit caster, float radius)
        {
            Unit best = null;
            float bestSq = float.MaxValue;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.Kind != UnitKind.Hero || !sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                float reach = radius + u.HullRadius;
                float dSq = Vector2.DistanceSquared(caster.Position, u.Position);
                if (dSq <= reach * reach && dSq < bestSq)
                {
                    bestSq = dSq;
                    best = u;
                }
            }
            return best;
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (StanceActive) ExitStance(sim, caster, refundHalfCooldown: false);
            DashActive = false;
            DashWasCounter = false;
            DashChargeFraction = 0f;
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => CancelActive(sim, caster);

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            StanceActive = false;
            StanceRemaining = 0f;
            StanceArmRemaining = 0f;
            DashActive = false;
            DashWasCounter = false;
            DashChargeFraction = 0f;
            hitIds.Clear();
            OkadaCommon.RemoveModifiers<OkadaIaidoStanceModifier>(caster);
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(StanceActive);
            if (StanceActive)
            {
                w.Write(StanceRemaining);
                w.Write(StanceArmRemaining);
                w.Write(StanceFacing.X); w.Write(StanceFacing.Y);
                w.Write(StanceManslayer);
            }
            w.Write(DashActive);
            if (DashActive)
            {
                w.Write(DashManslayer);
                w.Write(DashWasCounter);
                w.Write(DashChargeFraction);
                w.Write(DashDirection.X); w.Write(DashDirection.Y);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            StanceActive = r.ReadBoolean();
            if (StanceActive)
            {
                StanceRemaining = r.ReadSingle();
                StanceArmRemaining = r.ReadSingle();
                StanceFacing = OkadaCommon.ReadFiniteDir(r);
                StanceManslayer = r.ReadBoolean();
                if (!(StanceRemaining >= -1f && StanceRemaining <= 20f)
                    || !(StanceArmRemaining >= -1f && StanceArmRemaining <= 10f))
                    throw new InvalidDataException("Bad OkadaE stance state.");
            }
            else
            {
                StanceRemaining = 0f;
                StanceArmRemaining = 0f;
            }

            DashActive = r.ReadBoolean();
            if (DashActive)
            {
                DashManslayer = r.ReadBoolean();
                DashWasCounter = r.ReadBoolean();
                DashChargeFraction = r.ReadSingle();
                DashDirection = OkadaCommon.ReadFiniteDir(r);
                if (!(DashChargeFraction >= 0f && DashChargeFraction <= 1.5f))
                    throw new InvalidDataException("Bad OkadaE charge.");
            }
            else
            {
                DashWasCounter = false;
                DashChargeFraction = 0f;
            }
        }
    }
}
