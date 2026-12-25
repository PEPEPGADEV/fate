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
    ///   LVL-2 piercing iaido lunge through them, dealing heavy damage and rooting for 0.85 s (never stuns).
    /// - Manual recast E (0 s cast): lunges immediately toward the cursor, slicing through enemies and rooting for 0.70 s.
    /// - Moving, stopping, or casting another ability (such as D parry) cancels the stance cleanly at 50% cooldown
    ///   (with Yellow 10 SheathPoise, also stores the accumulated charge for 1.5 s to empower the next Q/W/F/R).
    /// </summary>
    public sealed class OkadaE : Ability, ISlotHighlightAbility, ISpatialBarrierAbility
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
        public float TrapRootDuration { get; private set; } = 0.85f;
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
        public Vector2 LastDashPos { get; private set; }

        public float ChargeFraction => ChargeFractionFor(null);

        public float ChargeFractionFor(Unit caster)
        {
            if (!StanceActive || StanceDuration <= 1e-4f) return 0f;
            float elapsed = MathF.Max(0f, StanceDuration - StanceRemaining);
            if (OkadaTalents.HasSheathPoise(caster))
                elapsed *= OkadaTalents.SheathPoiseChargeRateMult;
            return Math.Clamp(elapsed / StanceDuration, 0f, 1f);
        }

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
            TrapRootDuration = Kv1.Float(Kv1.Block(HeroData.Ability(Name), "AbilityValues"), "trap_root_duration", 0.85f),
            DamageReductionPercent = HeroData.Value(Name, "dmg_reduct"),
        };

        public static OkadaE Of(Unit u) => u?.FindAbility<OkadaE>();

        public float EffectiveDashDistance(Unit caster, bool empowered) =>
            (empowered ? ManslayerDashDistance : DashDistance)
            + (OkadaTalents.HasColdSheath(caster) ? OkadaTalents.ColdSheathBonusEDashDist : 0f);

        public float EffectiveAgiMultiplier(Unit caster) => AgiMultiplier;

        public float EffectiveCounterAgiMultiplier(Unit caster) =>
            AgiMultiplier + (OkadaTalents.HasColdSheath(caster) ? OkadaTalents.ColdSheathCounterBonusAgiMult : 0f);

        public float EffectiveCancelRefundFraction(Unit caster) =>
            OkadaTalents.HasColdSheath(caster) ? OkadaTalents.ColdSheathCancelRefundFraction : 0.50f;

        public float EffectiveManualRoot(Unit caster) => RootDuration;

        public float EffectiveCounterRoot(Unit caster) => TrapRootDuration;

        public override DamageKind DamageKindFor(Unit caster) => DamageKind.Magical;

        public override float RangeHintFor(Unit caster) =>
            EffectiveDashDistance(caster, OkadaCommon.HasManslayer(caster));

        public override float CastTimeFor(Unit caster) => StanceActive ? 0f : base.CastTimeFor(caster);

        public override int EffectiveCombatLevel(Unit caster) =>
            Simulation.BoostCombatLevel(caster, BaseCombatLevel);

        public bool IsSlotHighlighted(Simulation sim, Unit caster) => StanceActive;

        public override string SlotBadgeText(Unit caster) =>
            StanceActive ? $"×{ChargeDamageMultiplier(ChargeFractionFor(caster)):0.#}" : null;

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

            Vector2 origin = caster.Position;
            Vector2 dir = OkadaCommon.SafeDir(target.Point - origin, caster.Facing);
            caster.MoveTarget = null;
            caster.ClearBufferedOrders();
            Simulation.Face(caster, dir, instant: true);

            bool manslayer = OkadaCommon.HasManslayer(caster);
            // Red 12 (PhantomIaido): split into an identical decoy at origin and sidestep Okada 160 u sideways into stance!
            if (OkadaTalents.HasPhantomIaido(caster) && !caster.IsRooted)
            {
                OkadaW.Of(caster)?.PlantDecoy(sim, caster, origin, dir, manslayer);
                Vector2 side = OkadaCommon.RightOf(dir);
                Vector2 shifted = sim.FindClearSpace(caster, sim.ClampBlink(origin, origin + side * OkadaTalents.PhantomIaidoESidestepDistance));
                if (Vector2.DistanceSquared(shifted, origin) < 60f * 60f)
                    shifted = sim.FindClearSpace(caster, sim.ClampBlink(origin, origin - side * OkadaTalents.PhantomIaidoESidestepDistance));
                caster.SnapPosition(shifted, sim.Tick);
                sim.EmitEvent(caster.Id, SimEventKind.Blink, caster.abilities.IndexOf(this), position: shifted);
            }

            StanceActive = true;
            StanceRemaining = StanceDuration;
            StanceArmRemaining = StanceArmDelay;
            StanceFacing = dir;
            StanceManslayer = manslayer;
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
            bool manslayer = StanceManslayer || OkadaCommon.HasManslayer(caster);
            float chargeFrac = ChargeFractionFor(caster);
            Vector2 dir = OkadaCommon.SafeDir(aimPoint - caster.Position, StanceFacing);

            ExitStance(sim, caster, refundHalfCooldown: false);
            if (caster.IsRooted) return;

            // Red 12 (PhantomIaido): all active W iaido clones simultaneously lunge toward the same point!
            if (OkadaTalents.HasPhantomIaido(caster))
                OkadaW.Of(caster)?.TriggerAllDecoysSyncLunge(sim, caster, aimPoint, isAutoCounter);

            float dist = EffectiveDashDistance(caster, manslayer);
            Vector2 dest = caster.Position + dir * dist;
            Simulation.Face(caster, dir, instant: true);

            DashActive = true;
            DashManslayer = manslayer;
            DashWasCounter = isAutoCounter;
            DashChargeFraction = chargeFrac;
            DashDirection = dir;
            LastDashPos = caster.Position;
            hitIds.Clear();

            int lvl = Simulation.BoostCombatLevel(caster, BaseCombatLevel, out int clampDelta);
            float width = manslayer ? StrikeWidth + 45f : StrikeWidth;
            var dp = DashParams.Default(width * 0.5f);
            dp.Level = lvl;
            dp.LevelClampDelta = (sbyte)clampDelta;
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
            float storedCharge = ChargeFractionFor(caster);
            StanceActive = false;
            StanceRemaining = 0f;
            StanceArmRemaining = 0f;
            OkadaCommon.RemoveModifiers<OkadaIaidoStanceModifier>(caster);
            float fullCd = sim.Wtf ? 0f : EffectiveCooldown(caster);
            float keptFrac = Math.Clamp(1f - EffectiveCancelRefundFraction(caster), 0f, 1f);
            CooldownRemaining = refundHalfCooldown ? fullCd * keptFrac : fullCd;

            // Yellow 10 (SheathPoise): cancelling E stance retains its accumulated charge for 1.5 s to empower the next Q/W/F/R!
            if (refundHalfCooldown && sim.IsAuthority && OkadaTalents.HasSheathPoise(caster)
                && storedCharge > 0.05f && caster != null && caster.IsAlive && !caster.IsStunned)
            {
                var carry = sim.ApplyModifier<OkadaSheathChargeModifier>(caster, caster, OkadaTalents.SheathPoiseCarryDuration, isDirect: true);
                if (carry != null)
                {
                    carry.ChargeFraction = storedCharge;
                    carry.TotalDuration = OkadaTalents.SheathPoiseCarryDuration;
                }
            }
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target)
        {
            if (sim == null || caster == null || target == null) return 0f;
            float baseMult = DashWasCounter ? EffectiveCounterAgiMultiplier(caster) : EffectiveAgiMultiplier(caster);
            float mult = baseMult * ChargeDamageMultiplier(DashChargeFraction);
            if (DashManslayer) mult *= 1.15f;
            if (OkadaTalents.HasSheathPoise(caster) && DashChargeFraction >= OkadaTalents.SheathPoiseFullChargeThreshold)
                mult *= 1f + OkadaTalents.SheathPoiseFullChargeDamageBonus;
            float raw = caster.Agility * mult;
            return sim.EstimateHitDamage(caster, target, raw, magical: true);
        }

        void ISpatialBarrierAbility.ResolveSpatialBarrier(Simulation sim, Unit owner)
        {
            if (sim == null || !sim.IsAuthority || owner == null || !owner.IsAlive) return;
            if (!DashActive || owner.Dash == null) return;
            if (!OkadaTalents.HasSheathPoise(owner) || DashChargeFraction < OkadaTalents.SheathPoiseSliceMinCharge)
                return;
            float halfW = (DashManslayer ? StrikeWidth + 45f : StrikeWidth) * 0.5f;
            int maxLvl = DashChargeFraction >= OkadaTalents.SheathPoiseFullChargeThreshold ? 2 : 1;
            OkadaCommon.SliceEnemyProjectilesAlongSegment(sim, owner, owner.Dash.From, owner.Position, halfW, maxLvl, this);
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (!DashActive || target == null || !sim.IsAuthority) return;
            if (!hitIds.Add(target.Id)) return;
            if (!sim.CanHitEnemy(caster, target, isDirect: false)) return;

            float baseMult = DashWasCounter ? EffectiveCounterAgiMultiplier(caster) : EffectiveAgiMultiplier(caster);
            float mult = baseMult * ChargeDamageMultiplier(DashChargeFraction);
            if (DashManslayer)
                mult *= 1.15f;
            if (OkadaTalents.HasSheathPoise(caster) && DashChargeFraction >= OkadaTalents.SheathPoiseFullChargeThreshold)
                mult *= 1f + OkadaTalents.SheathPoiseFullChargeDamageBonus;
            float raw = caster.Agility * mult;

            float dealt = sim.ApplyMagicalDamage(caster, target, raw, isDirect: false);
            if (dealt > 0f)
            {
                if (!target.IsComboProtected && !sim.IsSkillControlIntercepted(caster, target, this))
                {
                    float rootDur = DashWasCounter ? EffectiveCounterRoot(caster) : EffectiveManualRoot(caster);
                    sim.ApplyModifier<RootModifier>(target, caster, rootDur, isDirect: false);
                }
                EmitCue(sim, caster, OkadaCues.EIaidoHit, target.Position);
                OkadaCommon.TryConsumeDeathblowProc(sim, caster, target, this);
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
            if (DashActive)
            {
                if (caster.Dash == null)
                {
                    DashActive = false;
                    DashWasCounter = false;
                    DashChargeFraction = 0f;
                }
                else
                {
                    Vector2 prevPos = LastDashPos;
                    LastDashPos = caster.Position;
                    float halfW = (DashManslayer ? StrikeWidth + 45f : StrikeWidth) * 0.5f;
                    if (OkadaTalents.HasCompressedStep(caster))
                        OkadaF.Of(caster)?.TrySnapFromDash(sim, caster, prevPos, caster.Position, halfW);
                }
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
                    using (sim.Acting(caster, this))
                        LaunchIaidoLunge(sim, caster, intruder.Position, isAutoCounter: true);
                    return;
                }
            }

            if (StanceRemaining <= 0f)
            {
                if (!caster.IsStunned && !caster.IsRooted)
                {
                    using (sim.Acting(caster, this))
                        LaunchIaidoLunge(sim, caster, caster.Position + StanceFacing * 600f, isAutoCounter: false);
                }
                else
                {
                    ExitStance(sim, caster, refundHalfCooldown: true);
                }
            }
        }

        static Unit FindNearestIntruder(Simulation sim, Unit caster, float radius)
        {
            Unit best = null;
            float bestSq = float.MaxValue;
            bool bestIsHero = false;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!OkadaCommon.IsHeroOrSharedStand(u) || !sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                float reach = radius + u.HullRadius;
                float dSq = Vector2.DistanceSquared(caster.Position, u.Position);
                if (dSq > reach * reach) continue;
                bool isHero = u.Kind == UnitKind.Hero;
                if (best == null || (isHero && !bestIsHero) || (isHero == bestIsHero && dSq < bestSq))
                {
                    bestSq = dSq;
                    best = u;
                    bestIsHero = isHero;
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
                w.Write(LastDashPos.X); w.Write(LastDashPos.Y);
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
                LastDashPos = new Vector2(r.ReadSingle(), r.ReadSingle());
                if (!(DashChargeFraction >= 0f && DashChargeFraction <= 1.5f))
                    throw new InvalidDataException("Bad OkadaE charge.");
            }
            else
            {
                DashWasCounter = false;
                DashChargeFraction = 0f;
                LastDashPos = Vector2.Zero;
            }
        }

        internal override void ResetSnapshotState()
        {
            StanceActive = false;
            StanceRemaining = 0f;
            StanceArmRemaining = 0f;
            StanceFacing = Vector2.UnitX;
            StanceManslayer = false;
            DashActive = false;
            DashManslayer = false;
            DashWasCounter = false;
            DashChargeFraction = 0f;
            DashDirection = Vector2.UnitX;
            LastDashPos = Vector2.Zero;
            hitIds.Clear();
        }
    }
}
