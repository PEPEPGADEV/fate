using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Hassan R — Zabaniya: Delusional Heartbeat («Забания: Обманчивое сердцебиение»):
    /// Hassan unwraps his cursed Shaytan right arm during a steerable cast windup (<see cref="CanSteerCast"/>),
    /// then hurls his stretching arm forward as a linear LVL 2 projectile (LVL 3 with <see cref="HassanTalents.VesselOfShaytan"/>).
    /// Touching an enemy deals ZERO damage and applies ZERO slow/CC on its own, instead molding an Ethereal
    /// Mirror-Heart and opening the unlimited-range recast <see cref="HassanRRecast"/> («Взорвать сердце»),
    /// which unlocks strictly <see cref="ArmDelay"/> (1.0 s) after contact.
    /// Crushing the heart deals Pure damage (Agility scaling + % of enemy Max Health + 100% accumulated
    /// <see cref="HassanPoisonModifier"/>) bypassing late directional shields, inflicts the severe
    /// <see cref="HassanZabaniyaCurseModifier"/> debuff, heals Hassan, and resets W + stealth on kill.
    /// </summary>
    public sealed class HassanR : Ability
    {
        public const string Name = "hassan_r";
        public const float ArmRetractDuration = 0.24f;
        public const float CrushPoseDuration = 0.85f;
        public const float UnwrapShaytanCastFrac = 0.30f;

        // KV-backed tuning
        public float BaseRange { get; private set; } = 950f;
        public float ProjectileSpeed { get; private set; } = 2200f;
        public float ProjectileRadius { get; private set; } = 85f;
        public float ArmDelay { get; private set; } = 1.0f;
        public float RecastWindow { get; private set; } = 6.0f;
        public float CrushWindup { get; private set; } = 1.25f;
        public float CrushAgiMult { get; private set; } = 1.90f;
        public float CrushMaxHpPct { get; private set; } = 13f;
        public float PoisonDetonatePct { get; private set; } = 100f;
        public float CrushStun { get; private set; } = 0.35f;
        public float DevourHealPct { get; private set; } = 10f;
        public float CurseDuration { get; private set; } = 4.0f;
        public float CurseSlowPct { get; private set; } = 35f;
        public float CurseOutgoingDmgPct { get; private set; } = -25f;
        public float CurseIncomingAmpPct { get; private set; } = 20f;
        public float CurseHealReductionPct { get; private set; } = 75f;

        // Linked recast ability (wired in Loadouts.cs)
        public HassanRRecast Recast { get; internal set; }

        // Snapshot-serialized runtime state
        public int ActiveProjectileId { get; private set; } = -1;
        public int MarkedTargetId { get; private set; } = -1;
        public float ArmingRemaining { get; private set; }
        public float RecastRemaining { get; private set; }
        public bool Detonating { get; private set; }
        public float DetonateRemaining { get; private set; }
        public bool ArmRetracting { get; private set; }
        public Vector2 ArmRetractOrigin { get; private set; }
        public float ArmRetractRemaining { get; private set; }
        public bool ArmRetractStoleHeart { get; private set; }
        public float CrushPoseRemaining { get; private set; }
        bool castStartedFromStealth;
        bool shedCloakThisCast;

        public bool HasHeldHeart => !Detonating && MarkedTargetId >= 0 && (ArmingRemaining > 0f || RecastRemaining > 0f);
        public bool IsArmingHeart => HasHeldHeart && ArmingRemaining > Simulation.Epsilon;
        public bool IsRecastReady => !Detonating && MarkedTargetId >= 0 && ArmingRemaining <= Simulation.Epsilon && RecastRemaining > 0f;
        public float DetonateProgress01 => Detonating && CrushWindup > 1e-4f
            ? Math.Clamp(1f - DetonateRemaining / CrushWindup, 0f, 1f)
            : 0f;

        public override int EffectiveCombatLevel(Unit caster) =>
            EffectiveArmCombatLevel(caster);

        public override int BaseCombatLevel => 2;
        public override DamageKind DamageKind => DamageKind.Pure;
        public override bool AllowsPointTarget(Unit caster) => true;
        public override bool AimOnHudClick => true;
        public override bool CanSteerCast => true;
        internal override bool HasActiveForm => true;
        internal override bool BreaksInvisibilityOnCast => true;
        public override float RangeHint => BaseRange;
        public override float RangeHintFor(Unit caster) => EffectiveRange(caster);

        internal override bool HasSnapshotState =>
            ActiveProjectileId >= 0
            || MarkedTargetId >= 0
            || ArmingRemaining > 0f
            || RecastRemaining > 0f
            || Detonating
            || ArmRetracting
            || CrushPoseRemaining > 0f
            || castStartedFromStealth
            || shedCloakThisCast;

        public static HassanR FromData() => new HassanR
        {
            CastTime = HeroData.Value(Name, "custom_cast_time", 0.50f),
            Cooldown = HeroData.Value(Name, "custom_cooldown", 26.0f),
            BaseRange = HeroData.Value(Name, "range", 950f),
            ProjectileSpeed = HeroData.Value(Name, "projectile_speed", 2200f),
            ProjectileRadius = HeroData.Value(Name, "projectile_radius", 85f),
            ArmDelay = HeroData.Value(Name, "arm_delay", 1.0f),
            RecastWindow = HeroData.Value(Name, "recast_window", 6.0f),
            CrushWindup = HeroData.Value(Name, "crush_windup", 1.25f),
            CrushAgiMult = HeroData.Value(Name, "crush_agi_mult", 1.90f),
            CrushMaxHpPct = HeroData.Value(Name, "crush_max_hp_pct", 13f),
            PoisonDetonatePct = HeroData.Value(Name, "poison_detonate_pct", 100f),
            CrushStun = HeroData.Value(Name, "crush_stun", 0.35f),
            DevourHealPct = HeroData.Value(Name, "devour_heal_pct", 10f),
            CurseDuration = HeroData.Value(Name, "curse_duration", 4.0f),
            CurseSlowPct = HeroData.Value(Name, "curse_slow_pct", 35f),
            CurseOutgoingDmgPct = HeroData.Value(Name, "curse_outgoing_dmg_pct", -25f),
            CurseIncomingAmpPct = HeroData.Value(Name, "curse_incoming_amp_pct", 20f),
            CurseHealReductionPct = HeroData.Value(Name, "curse_heal_reduction_pct", 75f),
        };

        public static HassanR Of(Unit u) => u?.FindAbility<HassanR>();

        public float EffectiveRange(Unit caster) =>
            BaseRange + (HassanTalents.Has(caster, HassanTalents.ArteryPulse) ? HassanTalents.ArteryPulseZabaniyaRangeBonus : 0f);

        public float EffectiveCrushMaxHpPct(Unit caster) =>
            CrushMaxHpPct
            + (HassanTalents.Has(caster, HassanTalents.VesselOfShaytan) ? HassanTalents.VesselZabaniyaMaxHpPctBonus : 0f);

        public float EffectiveArmDelay(Unit caster) =>
            Math.Max(0.20f, ArmDelay
                - (HassanTalents.Has(caster, HassanTalents.ArteryPulse) ? HassanTalents.ArteryPulseArmDelayReduction : 0f));

        public float EffectiveCrushWindup(Unit caster) =>
            HassanTalents.Has(caster, HassanTalents.VesselOfShaytan)
                ? Math.Min(CrushWindup, HassanTalents.VesselZabaniyaCrushWindup)
                : CrushWindup;

        public float EffectiveProjectileSpeed(Unit caster) =>
            ProjectileSpeed
            * (HassanTalents.Has(caster, HassanTalents.VesselOfShaytan) ? HassanTalents.VesselZabaniyaSpeedMult : 1f);

        public int EffectiveArmCombatLevel(Unit caster) =>
            HassanTalents.Has(caster, HassanTalents.VesselOfShaytan)
                ? Math.Max(BaseCombatLevel, HassanTalents.VesselZabaniyaCombatLevel)
                : BaseCombatLevel;

        public void RefundCooldownSeconds(float seconds)
        {
            if (seconds > 0f && CooldownRemaining > 0f)
                CooldownRemaining = Math.Max(0f, CooldownRemaining - seconds);
        }

        /// <summary>
        /// True while Hassan's unwrapped demonic Shaytan right arm should be displayed (<c>hassan_s03.fbx</c>):
        /// after the initial bandage-unwrap beat of cast windup, throughout arm flight/retraction, while holding
        /// the molded Ethereal Mirror-Heart, and through the post-crush follow-through.
        /// </summary>
        public bool IsShaytanFormActive(Unit caster)
        {
            if (ActiveProjectileId >= 0 || ArmRetracting || HasHeldHeart || Detonating || CrushPoseRemaining > 0f)
                return true;
            if (caster != null && caster.Casting == Recast && Recast != null)
                return true;
            if (caster != null && caster.Casting == this)
                return CastFraction(caster) >= UnwrapShaytanCastFrac;
            return false;
        }

        protected internal override Ability ActiveForm(Simulation sim, Unit caster) =>
            (HasHeldHeart || Detonating) && Recast != null ? Recast : this;

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            caster != null && caster.IsAlive && ActiveProjectileId < 0 && !HasHeldHeart && !Detonating;

        public override bool HasTargetMark(Unit owner, int targetId, out float remainingSeconds)
        {
            if (Detonating && MarkedTargetId == targetId)
            {
                remainingSeconds = DetonateRemaining;
                return true;
            }
            if (HasHeldHeart && MarkedTargetId == targetId)
            {
                remainingSeconds = ArmingRemaining > Simulation.Epsilon ? ArmingRemaining : RecastRemaining;
                return true;
            }
            remainingSeconds = 0f;
            return false;
        }

        public override string TargetMarkLabel => IsRecastReady ? "ЗАБАНИЯ" : "СЕРДЦЕ";

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            if (caster == null) return;
            castStartedFromStealth = HassanD.Of(caster)?.IsStealthed(caster) == true;
            shedCloakThisCast = false;
            Vector2 dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            EmitCue(sim, caster, HassanCues.ZabaniyaCastStart, caster.Position + dir * 240f);
        }

        protected internal override bool OnCastAim(Simulation sim, Unit caster, Vector2 point)
        {
            if (caster == null || !Simulation.IsFinite(point)) return false;
            caster.CastTarget = CastTarget.At(point);
            Vector2 dir = Simulation.SafeDirection(caster.Position, point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: false);
            return true;
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            castStartedFromStealth = false;
            shedCloakThisCast = false;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (caster == null || !caster.IsAlive) return;

            castStartedFromStealth = false;
            if (!shedCloakThisCast)
                HassanD.Of(caster)?.DropCloakOnFormShift(sim, caster);
            shedCloakThisCast = false;
            HassanD.Of(caster)?.BreakStealth(sim, caster);

            if (MarkedTargetId >= 0)
                ClearLink(sim.GetUnit(MarkedTargetId));

            Vector2 origin = caster.Position;
            Vector2 dir = Simulation.SafeDirection(origin, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);

            float maxRange = EffectiveRange(caster);
            float projSpeed = EffectiveProjectileSpeed(caster);
            int lvl = Simulation.BoostCombatLevel(caster, EffectiveArmCombatLevel(caster), out _);

            var pp = ProjectileParams.Linear(ProjectileRadius, lvl, destroyOnHit: true, dieWithSource: true);
            pp.StopOnTerrain = false;
            float projDur = maxRange / Math.Max(1f, projSpeed) + 0.35f;

            var proj = sim.LaunchProjectile(caster, this, dir, projSpeed, maxRange, projDur, pp, origin: origin + dir * 40f);
            if (proj != null)
            {
                ActiveProjectileId = proj.Id;
                ArmRetracting = false;
                ArmRetractRemaining = 0f;
                ArmRetractStoleHeart = false;
            }

            EmitCue(sim, caster, HassanCues.ZabaniyaLash, origin + dir * maxRange);
        }

        internal override bool CanProjectileHitTarget(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (projectile == null || projectile.Id != ActiveProjectileId) return false;
            return IsEligibleVictim(sim, source, target);
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (source == null || projectile == null || target == null) return;
            if (projectile.Id != ActiveProjectileId) return;
            if (!IsEligibleVictim(sim, source, target)) return;

            ActiveProjectileId = -1;
            ArmRetracting = true;
            ArmRetractOrigin = target.Position;
            ArmRetractRemaining = ArmRetractDuration;
            ArmRetractStoleHeart = true;

            // Touching the enemy deals ZERO damage and applies ZERO slow/CC — it only molds the Ethereal Mirror-Heart
            // and opens the unlimited-range "Detonate Heart" recast after ArmDelay (1.0 s).
            if (MarkedTargetId >= 0 && MarkedTargetId != target.Id)
                ClearLink(sim.GetUnit(MarkedTargetId));

            float arm = EffectiveArmDelay(source);
            float win = Math.Max(0.5f, RecastWindow);
            MarkedTargetId = target.Id;
            ArmingRemaining = arm;
            RecastRemaining = win;

            if (sim.IsAuthority)
            {
                float totalDur = arm + win;
                var linkMod = sim.ApplyModifier<HassanZabaniyaLinkModifier>(target, source, totalDur + 0.25f, isDirect: true);
                if (linkMod != null)
                {
                    linkMod.TotalDuration = totalDur;
                    linkMod.ArmingRemaining = arm;
                }
            }

            EmitCue(sim, source, HassanCues.ZabaniyaLinkMolded, target.Position);
        }

        protected internal override bool OnProjectileParried(Simulation sim, Unit source, Projectile projectile, Unit parrier)
        {
            // A parried stretching arm snaps back cleanly to Hassan instead of flying back as an enemy projectile.
            return true;
        }

        protected internal override void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason)
        {
            if (projectile == null || projectile.Id != ActiveProjectileId) return;
            ActiveProjectileId = -1;

            if (reason != ProjectileEnd.Hit && source != null && source.IsAlive)
            {
                ArmRetracting = true;
                ArmRetractOrigin = projectile.Position;
                ArmRetractRemaining = ArmRetractDuration * 0.85f;
                ArmRetractStoleHeart = false;
                EmitCue(sim, source, HassanCues.ZabaniyaArmMiss, projectile.Position);
            }
        }

        static bool IsEligibleVictim(Simulation sim, Unit caster, Unit u)
        {
            if (u == null || !u.IsAlive) return false;
            bool validKind = u.Kind == UnitKind.Hero
                || (u.Kind == UnitKind.Master && u.MasterState == MasterState.Active);
            return validKind && sim.CanHitEnemy(caster, u, isDirect: true);
        }

        internal bool CanDetonateHeart(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null || !caster.IsAlive || !IsRecastReady)
                return false;
            var target = sim.GetUnit(MarkedTargetId);
            if (target == null || !target.IsAlive)
                return false;
            if (target.Kind == UnitKind.Master && target.MasterState != MasterState.Active)
                return false;
            return true;
        }

        internal bool CanCompleteDetonateCast(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null || !caster.IsAlive || MarkedTargetId < 0)
                return false;
            var target = sim.GetUnit(MarkedTargetId);
            if (target == null || !target.IsAlive)
                return false;
            if (target.Kind == UnitKind.Master && target.MasterState != MasterState.Active)
                return false;
            return true;
        }

        internal void BeginDetonateCast(Simulation sim, Unit caster)
        {
            if (!CanCompleteDetonateCast(sim, caster)) return;

            var target = sim.GetUnit(MarkedTargetId);
            if (target == null) return;

            Vector2 toTarget = target.Position - caster.Position;
            if (toTarget.LengthSquared() > 1e-3f)
                Simulation.Face(caster, Vector2.Normalize(toTarget), instant: true);

            float windup = Math.Max(0f, EffectiveCrushWindup(caster));
            Detonating = true;
            DetonateRemaining = windup;
            ArmingRemaining = 0f;
            CrushPoseRemaining = windup + CrushPoseDuration;

            EmitCue(sim, caster, HassanCues.ZabaniyaCrushStart, target.Position);
        }

        internal void CancelDetonateCast()
        {
            Detonating = false;
            DetonateRemaining = 0f;
            CrushPoseRemaining = 0f;
        }

        internal void LoseHeartOnInterrupt(Simulation sim, Unit caster)
        {
            if (MarkedTargetId < 0)
            {
                CancelDetonateCast();
                return;
            }
            var target = sim?.GetUnit(MarkedTargetId);
            Vector2 cuePos = target != null ? target.Position : (caster?.Position ?? default);
            ClearLink(target);
            CrushPoseRemaining = 0f;
            if (sim != null && caster != null)
                EmitCue(sim, caster, HassanCues.ZabaniyaLinkBroken, cuePos);
        }

        internal void CompleteDetonateHeart(Simulation sim, Unit caster)
        {
            if (!CanCompleteDetonateCast(sim, caster))
            {
                CancelDetonateCast();
                return;
            }

            var target = sim.GetUnit(MarkedTargetId);
            if (target == null)
            {
                CancelDetonateCast();
                return;
            }

            Vector2 toTarget = target.Position - caster.Position;
            if (toTarget.LengthSquared() > 1e-3f)
                Simulation.Face(caster, Vector2.Normalize(toTarget), instant: true);

            ResolveHeartExplosion(sim, caster, target);
        }

        void ResolveHeartExplosion(Simulation sim, Unit caster, Unit target)
        {
            if (sim == null || caster == null || target == null) return;

            ClearLink(target);
            CrushPoseRemaining = CrushPoseDuration;

            if (!sim.IsAuthority) return;

            int selfIdx = caster.abilities.IndexOf(this);
            using (sim.Acting(caster, selfIdx))
            {
                // Directional shields raised AFTER the arm molded the heart do NOT block internal heart detonation;
                // full invulnerability / combo protection is still respected and blocks damage, poison consume, and devour heal.
                if (!sim.CanHitEnemy(caster, target, isDirect: true))
                {
                    EmitCue(sim, caster, HassanCues.ZabaniyaLinkBroken, target.Position);
                    return;
                }

                var pm = HassanPoisonModifier.Of(target);
                float poisoned = pm != null ? pm.EffectivePoisonedHp : 0f;

                float basePure = CrushAgiMult * caster.Agility;
                float hpPctPure = target.MaxHealth * (EffectiveCrushMaxHpPct(caster) * 0.01f);
                float poisonPure = poisoned * (PoisonDetonatePct * 0.01f);
                float totalPure = basePure + hpPctPure + poisonPure;

                sim.ApplyDamage(caster, target, totalPure, isDirect: true);
                if (sim.WasHitIntercepted(caster, target))
                {
                    EmitCue(sim, caster, HassanCues.ZabaniyaLinkBroken, target.Position);
                    return;
                }

                if (pm != null && target.IsAlive && sim.CanAffect(caster, target, isDirect: true))
                {
                    pm.PoisonedHp = 0f;
                    pm.Stacks = 0;
                    pm.Remaining = 0f;
                    target.modifiers.Remove(pm);
                }

                if (target.IsAlive && sim.CanAffect(caster, target, isDirect: true))
                {
                    if (CurseDuration > 0f)
                    {
                        var curse = sim.ApplyModifier<HassanZabaniyaCurseModifier>(target, caster, CurseDuration, isDirect: true);
                        if (curse != null)
                        {
                            curse.TotalDuration = CurseDuration;
                            curse.SlowPercent = CurseSlowPct;
                            curse.OutgoingDamagePenaltyPercent = CurseOutgoingDmgPct;
                            curse.IncomingDamageAmp = CurseIncomingAmpPct;
                            curse.HealReductionPercent = CurseHealReductionPct;
                        }
                    }

                    // Mandatory interrupt-safety checklist (.agents/rules/core.md): never interrupt combos or stun-immune targets.
                    if (CrushStun > 0f
                        && !target.IsComboProtected
                        && !target.IsComboAnchored
                        && !(target.Casting != null && target.Casting.IsComboFor(target))
                        && !Simulation.IgnoresActiveStun(target)
                        && !ReactionCharmModifier.IsStunGuarded(target)
                        && !sim.IsSkillControlIntercepted(caster, target, this))
                    {
                        sim.ApplyModifier<StunModifier>(target, caster, CrushStun, isDirect: true);
                    }
                }

                bool executed = !target.IsAlive
                    || (target.Kind == UnitKind.Master && target.MasterState != MasterState.Active);
                GrantHeartDevourReward(sim, caster, target, executed);
            }
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (caster == null) return;

            if (caster.Casting == this && !shedCloakThisCast && CastFraction(caster) >= UnwrapShaytanCastFrac)
            {
                shedCloakThisCast = true;
                HassanD.Of(caster)?.DropCloakOnFormShift(sim, caster);
            }

            if (ActiveProjectileId >= 0 && !HasLiveProjectile(sim, ActiveProjectileId))
                ActiveProjectileId = -1;

            if (ArmRetracting)
            {
                ArmRetractRemaining -= dt;
                if (ArmRetractRemaining <= 0f)
                {
                    ArmRetracting = false;
                    ArmRetractRemaining = 0f;
                    ArmRetractStoleHeart = false;
                }
            }

            if (CrushPoseRemaining > 0f)
                CrushPoseRemaining = Math.Max(0f, CrushPoseRemaining - dt);

            if (MarkedTargetId < 0) return;

            var target = sim.GetUnit(MarkedTargetId);
            bool masterDowned = target != null && target.Kind == UnitKind.Master && target.MasterState != MasterState.Active;
            if (!caster.IsAlive || target == null || !target.IsAlive || masterDowned)
            {
                Vector2 cuePos = target != null ? target.Position : caster.Position;
                ClearLink(target);
                EmitCue(sim, caster, HassanCues.ZabaniyaLinkBroken, cuePos);
                return;
            }

            if (Detonating)
            {
                if (Recast != null && caster.Casting == Recast)
                {
                    DetonateRemaining = Math.Max(0f, caster.CastRemaining);
                    return;
                }
                CancelDetonateCast();
                return;
            }

            if (ArmingRemaining > 0f)
            {
                ArmingRemaining -= dt;
                var linkMod = HassanZabaniyaLinkModifier.Of(target);
                if (linkMod != null)
                    linkMod.ArmingRemaining = Math.Max(0f, ArmingRemaining);

                if (ArmingRemaining <= Simulation.Epsilon)
                {
                    ArmingRemaining = 0f;
                    if (linkMod != null) linkMod.ArmingRemaining = 0f;
                    EmitCue(sim, caster, HassanCues.ZabaniyaHeartReady, caster.Position);
                }
                return;
            }

            RecastRemaining -= dt;
            if (RecastRemaining <= Simulation.Epsilon)
            {
                Vector2 cuePos = target.Position;
                ClearLink(target);
                EmitCue(sim, caster, HassanCues.ZabaniyaLinkBroken, cuePos);
            }
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt)
        {
            if (MarkedTargetId >= 0)
                ClearLink(sim?.GetUnit(MarkedTargetId));
            ActiveProjectileId = -1;
            ArmRetracting = false;
            ArmRetractRemaining = 0f;
            ArmRetractStoleHeart = false;
            CrushPoseRemaining = 0f;
            castStartedFromStealth = false;
            shedCloakThisCast = false;
        }

        static bool HasLiveProjectile(Simulation sim, int projId)
        {
            if (sim == null || projId < 0) return false;
            var projs = sim.Projectiles;
            for (int i = 0; i < projs.Count; i++)
                if (projs[i].Id == projId)
                    return true;
            return false;
        }

        void GrantHeartDevourReward(Simulation sim, Unit caster, Unit target, bool executed)
        {
            if (DevourHealPct > 0f && caster.IsAlive)
                sim.Heal(caster, caster.MaxHealth * (DevourHealPct * 0.01f));

            if (executed)
            {
                EmitCue(sim, caster, HassanCues.ZabaniyaExecute, target.Position);
                HassanW.Of(caster)?.GrantCharge(caster);
                if (HassanD.Of(caster) is HassanD hd)
                    hd.GrantCombatCamouflage(sim, caster, hd.EffectiveStealthLingerDuration(caster));
            }
            else
            {
                EmitCue(sim, caster, HassanCues.ZabaniyaCrush, target.Position);
            }
        }

        void ClearLink(Unit target)
        {
            MarkedTargetId = -1;
            ArmingRemaining = 0f;
            RecastRemaining = 0f;
            Detonating = false;
            DetonateRemaining = 0f;
            if (target != null)
            {
                for (int i = target.modifiers.Count - 1; i >= 0; i--)
                    if (target.modifiers[i] is HassanZabaniyaLinkModifier)
                        target.modifiers.RemoveAt(i);
            }
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (MarkedTargetId >= 0)
                ClearLink(sim?.GetUnit(MarkedTargetId));
            else
                ClearLink(null);
            ActiveProjectileId = -1;
            ArmRetracting = false;
            ArmRetractRemaining = 0f;
            ArmRetractStoleHeart = false;
            CrushPoseRemaining = 0f;
            castStartedFromStealth = false;
            shedCloakThisCast = false;
        }

        // ── Snapshot Serialization ───────────────────────────────────────────

        internal override void ResetSnapshotState()
        {
            ActiveProjectileId = -1;
            MarkedTargetId = -1;
            ArmingRemaining = 0f;
            RecastRemaining = 0f;
            Detonating = false;
            DetonateRemaining = 0f;
            ArmRetracting = false;
            ArmRetractOrigin = default;
            ArmRetractRemaining = 0f;
            ArmRetractStoleHeart = false;
            CrushPoseRemaining = 0f;
            castStartedFromStealth = false;
            shedCloakThisCast = false;
        }

        internal override void WriteState(BinaryWriter w)
        {
            byte flags = 0;
            if (ActiveProjectileId >= 0) flags |= 1 << 0;
            if (MarkedTargetId >= 0) flags |= 1 << 1;
            if (ArmRetracting) flags |= 1 << 2;
            if (ArmRetractStoleHeart) flags |= 1 << 3;
            if (CrushPoseRemaining > 0f) flags |= 1 << 4;
            if (castStartedFromStealth) flags |= 1 << 5;
            if (shedCloakThisCast) flags |= 1 << 6;
            if (Detonating) flags |= 1 << 7;
            w.Write(flags);

            if (ActiveProjectileId >= 0)
                w.Write(ActiveProjectileId);

            if (MarkedTargetId >= 0)
            {
                w.Write((short)MarkedTargetId);
                w.Write(ArmingRemaining);
                w.Write(RecastRemaining);
            }

            if (Detonating)
                w.Write(DetonateRemaining);

            if (ArmRetracting)
            {
                w.Write(ArmRetractOrigin.X);
                w.Write(ArmRetractOrigin.Y);
                w.Write(ArmRetractRemaining);
            }

            if (CrushPoseRemaining > 0f)
                w.Write(CrushPoseRemaining);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte flags = r.ReadByte();

            bool hasProj = (flags & (1 << 0)) != 0;
            bool hasMark = (flags & (1 << 1)) != 0;
            bool retract = (flags & (1 << 2)) != 0;
            bool stoleHeart = (flags & (1 << 3)) != 0;
            bool hasCrush = (flags & (1 << 4)) != 0;
            bool fromStealth = (flags & (1 << 5)) != 0;
            bool shedCloak = (flags & (1 << 6)) != 0;
            bool detonating = (flags & (1 << 7)) != 0;

            int projId = -1;
            if (hasProj)
            {
                projId = r.ReadInt32();
                if (projId < 0)
                    throw new InvalidDataException("Bad HassanR projectile id.");
            }

            int markId = -1;
            float armRem = 0f;
            float recRem = 0f;
            if (hasMark)
            {
                markId = r.ReadInt16();
                armRem = r.ReadSingle();
                recRem = r.ReadSingle();
                if (markId < 0 || !(armRem >= 0f && armRem <= 15f) || !(recRem >= 0f && recRem <= 30f))
                    throw new InvalidDataException("Bad HassanR mark state.");
            }

            float detRem = 0f;
            if (detonating)
            {
                detRem = r.ReadSingle();
                if (!(detRem >= 0f && detRem <= 5f))
                    throw new InvalidDataException("Bad HassanR detonate timer.");
            }

            Vector2 retractOrigin = default;
            float retractRem = 0f;
            if (retract)
            {
                retractOrigin = new Vector2(r.ReadSingle(), r.ReadSingle());
                retractRem = r.ReadSingle();
                if (!Simulation.IsFinite(retractOrigin) || !(retractRem >= 0f && retractRem <= 5f))
                    throw new InvalidDataException("Bad HassanR retract state.");
            }

            float crushRem = 0f;
            if (hasCrush)
            {
                crushRem = r.ReadSingle();
                if (!(crushRem >= 0f && crushRem <= 5f))
                    throw new InvalidDataException("Bad HassanR crush timer.");
            }

            ActiveProjectileId = projId;
            MarkedTargetId = markId;
            ArmingRemaining = armRem;
            RecastRemaining = recRem;
            Detonating = detonating;
            DetonateRemaining = detRem;
            ArmRetracting = retract;
            ArmRetractOrigin = retractOrigin;
            ArmRetractRemaining = retractRem;
            ArmRetractStoleHeart = retract && stoleHeart;
            CrushPoseRemaining = crushRem;
            castStartedFromStealth = fromStealth;
            shedCloakThisCast = shedCloak;
        }
    }

    /// <summary>
    /// Hassan R2 — Detonate Heart («Забания: Взорвать сердце»): unlimited-range recast that unlocks
    /// 1.0 s after Hassan's stretching cursed arm touches an enemy hero or active Master.
    /// Crushes the molded Ethereal Mirror-Heart for Pure + % Max HP + Poison detonation damage and
    /// inflicts <see cref="HassanZabaniyaCurseModifier"/>.
    /// </summary>
    public sealed class HassanRRecast : Ability, ISlotHighlightAbility
    {
        public const string Name = "hassan_r_recast";

        public HassanR Primary { get; internal set; }

        public override DamageKind DamageKind => DamageKind.Pure;
        public override bool AimOnHudClick => false;
        internal override bool IsHiddenSlot(Unit caster) => true;
        internal override bool BreaksInvisibilityOnCast => false;
        public override bool SuppressesDefaultCastClip(Unit caster) => true;
        protected override float MinCastTime => 0f;

        public override float CastTimeFor(Unit caster) =>
            Primary != null ? Math.Max(0f, Primary.EffectiveCrushWindup(caster)) : 1.25f;

        public static HassanRRecast FromData() => new HassanRRecast
        {
            CastTime = HeroData.Value(HassanR.Name, "crush_windup", 1.25f),
            Cooldown = 0f,
        };

        public override bool IsReadyFor(Unit caster) =>
            Primary != null && Primary.IsRecastReady;

        public bool IsSlotHighlighted(Simulation sim, Unit caster) =>
            Primary != null && Primary.IsRecastReady;

        public override void GetDisplayedCooldown(Simulation sim, Unit caster, out float remaining, out float total)
        {
            if (Primary != null && Primary.IsArmingHeart)
            {
                remaining = Primary.ArmingRemaining;
                total = Math.Max(0.05f, Primary.EffectiveArmDelay(caster));
                return;
            }
            remaining = 0f;
            total = 0f;
        }

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Primary != null && Primary.IsRecastReady && Primary.RecastWindow > 1e-4f)
            {
                remainingSeconds = Primary.RecastRemaining;
                return Math.Clamp(Primary.RecastRemaining / Primary.RecastWindow, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        public override bool HasTargetMark(Unit owner, int targetId, out float remainingSeconds)
        {
            if (Primary != null)
                return Primary.HasTargetMark(owner, targetId, out remainingSeconds);
            remainingSeconds = 0f;
            return false;
        }

        public override string TargetMarkLabel => Primary?.TargetMarkLabel ?? "ЗАБАНИЯ";

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            Primary != null && Primary.CanDetonateHeart(sim, caster);

        protected internal override void OnCastStart(Simulation sim, Unit caster) =>
            Primary?.BeginDetonateCast(sim, caster);

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target) =>
            Primary != null && Primary.CanCompleteDetonateCast(sim, caster);

        protected internal override void ApplyInterruptCooldown(Simulation sim, Unit caster, bool startCooldown, bool beforeCastStart = false)
        {
            // Enemy hard-CC / stun interrupt or voluntary cancel during the heart-crush cast shatters the link and loses the heart.
            if (startCooldown)
                Primary?.LoseHeartOnInterrupt(sim, caster);
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            if (Primary != null && Primary.Detonating)
                Primary.LoseHeartOnInterrupt(sim, caster);
            else
                Primary?.CancelDetonateCast();
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) =>
            Primary?.CompleteDetonateHeart(sim, caster);
    }
}
