using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Hassan E — Body Modification: Cursed Transplant («Перестройка тела · Проклятый трансплантат»):
    /// Instant self-modification stance (<see cref="PreservesMoveOnCast"/>) that drops Hassan's cloak onto the ground
    /// as a functional D cloak, cleanses basic debuffs (roots/slows) with stitched tendons, unleashes a LVL 2
    /// circular claw unseal sweep, and enters a 5 s demonic Shaytan assault stance:
    /// +<see cref="MoveSpeedPct"/>% movement speed, extended faster basic claw attacks that carve <see cref="ClawCarvePoisonPct"/>%
    /// of accumulated <see cref="HassanPoisonModifier"/> into lethal pure damage + self-healing, and a left-hand
    /// close-range LVL 2 dirk shotgun on <see cref="HassanQ"/>.
    /// Recast <see cref="HassanERecast"/> («Рваный шов») slashes forward for LVL 2 magical damage, carves
    /// <see cref="FinisherCarvePoisonPct"/>% of accumulated poison into pure damage + heal, heals and refunds 1 Q charge
    /// on hero/active-Master hit, and backhops <see cref="BackhopDistance"/> u out of danger while sealing the arm.
    /// </summary>
    public sealed class HassanE : Ability, IPassiveStatsAbility
    {
        public const string Name = "hassan_e";
        const float UnsealPushDuration = 0.16f;

        // Linked recast ability (wired in Loadouts.cs)
        public HassanERecast Recast { get; internal set; }

        // KV-backed tuning
        public float BaseStanceDuration { get; private set; } = 5.0f;
        public float RecastLockout { get; private set; } = 0.22f;
        public float UnsealRadius { get; private set; } = 265f;
        public float UnsealAgiMult { get; private set; } = 0.85f;
        public float UnsealPoisonAgiMult { get; private set; } = 0.95f;
        public float UnsealPushDistance { get; private set; } = 150f;
        public float MoveSpeedPct { get; private set; } = 18f;
        public float TransplantAttackRange { get; private set; } = 285f;
        public float TransplantAttackRateMult { get; private set; } = 1.35f;
        public float ClawCarvePoisonPct { get; private set; } = 20f;
        public int ShotgunDirkCount { get; private set; } = 3;
        public float ShotgunRange { get; private set; } = 620f;
        public float ShotgunSpreadDeg { get; private set; } = 13f;
        public float ShotgunSpeedMult { get; private set; } = 1.15f;
        public int ShotgunMaxHitsPerTarget { get; private set; } = 2;
        public float FinisherCastTime { get; private set; } = 0.15f;
        public float FinisherRange { get; private set; } = 300f;
        public float FinisherRadius { get; private set; } = 175f;
        public float FinisherAgiMult { get; private set; } = 1.55f;
        public float FinisherCarvePoisonPct { get; private set; } = 38f;
        public float FinisherBaseHealAgiMult { get; private set; } = 0.65f;
        public float BackhopDistance { get; private set; } = 250f;
        public float BackhopDuration { get; private set; } = 0.20f;

        // Snapshot-serialized runtime state
        public float TransplantRemaining { get; private set; }
        public float RecastLockoutRemaining { get; private set; }
        public bool IsBackhopping { get; private set; }
        public float CursedBloodCooldownRemaining { get; private set; }

        public bool IsTransplantActive => TransplantRemaining > Simulation.Epsilon;

        public bool IsShaytanModelActive(Unit caster) =>
            IsTransplantActive
            || IsBackhopping
            || (Recast != null && caster != null && caster.Casting == Recast);

        public bool CanRecast(Unit caster) =>
            IsTransplantActive
            && RecastLockoutRemaining <= Simulation.Epsilon
            && caster != null
            && caster.IsAlive;

        public bool TryGetBackhopProgress(Unit caster, out float progress01)
        {
            progress01 = 0f;
            if (!IsBackhopping || caster?.Dash is not DashState dash)
                return false;
            if ((uint)dash.AbilityIndex >= (uint)caster.Abilities.Count || caster.Abilities[dash.AbilityIndex] != this)
                return false;
            float expectedDur = MathF.Max(0.05f, dash.Params.Duration - Simulation.TickDt);
            progress01 = Math.Clamp(dash.Elapsed / expectedDur, 0f, 1f);
            return true;
        }

        public override int BaseCombatLevel => 2;
        public override int EffectiveCombatLevel(Unit caster) =>
            HassanTalents.Has(caster, HassanTalents.VesselOfShaytan)
                ? Math.Max(BaseCombatLevel, HassanTalents.VesselTransplantCombatLevel)
                : BaseCombatLevel;
        public override DamageKind DamageKind => DamageKind.Magical;
        public override bool AimOnHudClick => false;
        public override float RangeHint => UnsealRadius;
        internal override bool HasActiveForm => true;
        internal override bool BreaksInvisibilityOnCast => true;
        internal override bool PreservesMoveOnCast => true;

        internal override bool HasSnapshotState =>
            TransplantRemaining > 0f || RecastLockoutRemaining > 0f || IsBackhopping || CursedBloodCooldownRemaining > 0f;

        public static HassanE FromData() => new HassanE
        {
            CastTime = HeroData.Value(Name, "custom_cast_time", 0.0f),
            Cooldown = HeroData.Value(Name, "custom_cooldown", 13.5f),
            BaseStanceDuration = HeroData.Value(Name, "stance_duration", 5.0f),
            RecastLockout = HeroData.Value(Name, "recast_lockout", 0.22f),
            UnsealRadius = HeroData.Value(Name, "unseal_radius", 265f),
            UnsealAgiMult = HeroData.Value(Name, "unseal_agi_mult", 0.85f),
            UnsealPoisonAgiMult = HeroData.Value(Name, "unseal_poison_agi_mult", 0.95f),
            UnsealPushDistance = HeroData.Value(Name, "unseal_push_distance", 150f),
            MoveSpeedPct = HeroData.Value(Name, "move_speed_pct", 18f),
            TransplantAttackRange = HeroData.Value(Name, "attack_range", 285f),
            TransplantAttackRateMult = HeroData.Value(Name, "attack_rate_mult", 1.35f),
            ClawCarvePoisonPct = HeroData.Value(Name, "claw_carve_poison_pct", 20f),
            ShotgunDirkCount = Math.Max(1, (int)HeroData.Value(Name, "shotgun_dirk_count", 3f)),
            ShotgunRange = HeroData.Value(Name, "shotgun_range", 620f),
            ShotgunSpreadDeg = HeroData.Value(Name, "shotgun_spread_deg", 13f),
            ShotgunSpeedMult = HeroData.Value(Name, "shotgun_speed_mult", 1.15f),
            ShotgunMaxHitsPerTarget = Math.Max(1, (int)HeroData.Value(Name, "shotgun_max_hits_per_target", 2f)),
            FinisherCastTime = HeroData.Value(Name, "finisher_cast_time", 0.15f),
            FinisherRange = HeroData.Value(Name, "finisher_range", 300f),
            FinisherRadius = HeroData.Value(Name, "finisher_radius", 175f),
            FinisherAgiMult = HeroData.Value(Name, "finisher_agi_mult", 1.55f),
            FinisherCarvePoisonPct = HeroData.Value(Name, "finisher_carve_poison_pct", 38f),
            FinisherBaseHealAgiMult = HeroData.Value(Name, "finisher_base_heal_agi_mult", 0.65f),
            BackhopDistance = HeroData.Value(Name, "backhop_distance", 250f),
            BackhopDuration = HeroData.Value(Name, "backhop_duration", 0.20f),
        };

        public static HassanE Of(Unit u) => u?.FindAbility<HassanE>();

        public override float EffectiveCooldown(Unit caster)
        {
            float baseCd = Math.Max(1.0f, Cooldown
                - (HassanTalents.Has(caster, HassanTalents.SandstormShroud) ? HassanTalents.SandstormShroudCooldownReduction : 0f));
            return caster != null ? baseCd * caster.CooldownMultiplier : baseCd;
        }

        public float EffectiveStanceDuration(Unit caster) =>
            BaseStanceDuration
            + (HassanTalents.Has(caster, HassanTalents.SandstormShroud) ? HassanTalents.SandstormShroudStanceDurationBonus : 0f);

        public float EffectiveFinisherCarvePct(Unit caster) =>
            FinisherCarvePoisonPct
            + (HassanTalents.Has(caster, HassanTalents.SandstormShroud) ? HassanTalents.SandstormShroudFinisherCarveBonusPct : 0f);

        public int EffectiveShotgunDirkCount(Unit caster) =>
            ShotgunDirkCount
            + (HassanTalents.Has(caster, HassanTalents.DjinnGale) ? HassanTalents.DjinnGaleBonusShotgunDirks : 0);

        public int EffectiveShotgunMaxHitsPerTarget(Unit caster) =>
            ShotgunMaxHitsPerTarget
            + (HassanTalents.Has(caster, HassanTalents.DjinnGale) ? HassanTalents.DjinnGaleBonusShotgunHitCap : 0);

        protected internal override Ability ActiveForm(Simulation sim, Unit caster) =>
            IsTransplantActive && Recast != null ? Recast : this;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (IsTransplantActive)
            {
                float dur = Math.Max(0.1f, EffectiveStanceDuration(caster));
                remainingSeconds = TransplantRemaining;
                return Math.Clamp(TransplantRemaining / dur, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        public override bool TryGetOverheadTimer(Unit caster, out string label, out float remaining, out float duration, out bool ownerOnly)
        {
            if (!IsTransplantActive || caster == null || !caster.IsAlive)
            {
                label = null;
                remaining = 0f;
                duration = 0f;
                ownerOnly = false;
                return false;
            }
            label = "ШАЙТАН";
            remaining = TransplantRemaining;
            duration = MathF.Max(0.1f, EffectiveStanceDuration(caster));
            ownerOnly = false;
            return true;
        }

        public override bool TryGetResourceBar(Unit caster, out ResourceBarState state)
        {
            if (IsTransplantActive && caster != null && caster.IsAlive)
            {
                float dur = MathF.Max(0.1f, EffectiveStanceDuration(caster));
                state = new ResourceBarState(ResourceBarStyle.TimedWindow, TransplantRemaining, 0f, dur);
                return true;
            }
            state = default;
            return false;
        }

        internal void EmitClawCarveCue(Simulation sim, Unit caster, Vector2 position) =>
            EmitCue(sim, caster, HassanCues.TransplantClawCarve, position);

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            caster != null && caster.IsAlive && !IsTransplantActive;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (caster == null || !caster.IsAlive) return;

            HassanW.ClearPerchModifier(caster);
            HassanW.Of(caster)?.CloseRecast();

            var hd = HassanD.Of(caster);
            if (hd != null)
            {
                hd.DropCloakOnFormShift(sim, caster);
                hd.BreakStealth(sim, caster);
                hd.ClearStealthDisruption();
            }

            if (sim.IsAuthority)
                sim.Dispel(caster, strong: false, buffs: false, debuffs: true);

            TransplantRemaining = EffectiveStanceDuration(caster);
            RecastLockoutRemaining = Math.Max(0f, RecastLockout);
            IsBackhopping = false;

            Vector2 origin = caster.Position;
            EmitCue(sim, caster, HassanCues.TransplantUnseal, origin);

            if (!sim.IsAuthority) return;

            int selfIdx = caster.abilities.IndexOf(this);
            using (sim.Acting(caster, selfIdx))
            {
                int lvl = Simulation.BoostCombatLevel(caster, EffectiveCombatLevel(caster), out int clampDelta);
                bool hasDjinnGale = HassanTalents.Has(caster, HassanTalents.DjinnGale);

                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var enemy = sim.Units[i];
                    if (!IsSweepTargetEligible(sim, caster, enemy))
                        continue;

                    Vector2 toEnemy = enemy.Position - origin;
                    float dist = toEnemy.Length();
                    if (dist > UnsealRadius + enemy.HullRadius)
                        continue;

                    Vector2 radialDir = dist > 1e-3f ? toEnemy / dist : Simulation.SafeForward(caster);
                    float rawDmg = UnsealAgiMult * caster.Agility;
                    float est = sim.EstimateHitDamage(caster, enemy, rawDmg, magical: true);
                    var def = sim.ResolveDefense(enemy, lvl, radialDir, origin, canParry: false, out _,
                        blockedDamage: est, attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                    if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                        continue;

                    sim.ApplyMagicalDamage(caster, enemy, rawDmg, isDirect: false);
                    if (sim.WasHitIntercepted(caster, enemy) || !enemy.IsAlive)
                        continue;

                    if (hasDjinnGale)
                    {
                        float carved = HassanD.CarvePoison(sim, caster, enemy, HassanTalents.DjinnGaleUnsealCarvePct);
                        if (carved > 0.5f)
                            EmitCue(sim, caster, HassanCues.TransplantClawCarve, enemy.Position);
                        if (!enemy.IsAlive)
                            continue;
                    }

                    HassanD.ApplyPoison(sim, caster, enemy, UnsealPoisonAgiMult * caster.Agility, stacks: 1);

                    if (UnsealPushDistance > 0f
                        && enemy.Kind != UnitKind.Objective
                        && !enemy.IsComboProtected
                        && !enemy.IsComboAnchored
                        && !enemy.IsAnchored
                        && !(enemy.Casting != null && enemy.Casting.IsComboFor(enemy))
                        && !Simulation.IgnoresActiveStun(enemy)
                        && !ReactionCharmModifier.IsStunGuarded(enemy)
                        && !Simulation.IsProtectedByActiveDash(caster, enemy, lvl, clampDelta)
                        && !sim.IsKnockbackBlocked(enemy, caster)
                        && !sim.IsSkillControlIntercepted(caster, enemy, this))
                    {
                        sim.ApplyKnockback(enemy, caster, radialDir, UnsealPushDistance, UnsealPushDuration, isDirect: false, source: this);
                    }
                }
            }
        }

        internal void ExecuteFinisher(Simulation sim, Unit caster, CastTarget target)
        {
            TransplantRemaining = 0f;
            RecastLockoutRemaining = 0f;

            if (caster == null || !caster.IsAlive) return;

            Vector2 origin = caster.Position;
            Vector2 dir = Simulation.SafeDirection(origin, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);

            Vector2 cleaveCenter = origin + dir * (FinisherRange * 0.5f);
            EmitCue(sim, caster, HassanCues.TransplantFinisherSlash, origin + dir * Math.Min(160f, FinisherRange * 0.55f));

            int selfIdx = caster.abilities.IndexOf(this);
            if (sim.IsAuthority)
            {
                using (sim.Acting(caster, selfIdx))
                {
                    int lvl = Simulation.BoostCombatLevel(caster, EffectiveCombatLevel(caster), out int clampDelta);
                    float carvePct = EffectiveFinisherCarvePct(caster);
                    bool hitHeroOrMaster = false;
                    bool hitHero = false;

                    for (int i = 0; i < sim.Units.Count; i++)
                    {
                        var enemy = sim.Units[i];
                        if (!IsSweepTargetEligible(sim, caster, enemy))
                            continue;

                        float circleReach = FinisherRadius + enemy.HullRadius;
                        bool inCircle = Vector2.DistanceSquared(enemy.Position, cleaveCenter) <= circleReach * circleReach;
                        Vector2 toEnemy = enemy.Position - origin;
                        float dist = toEnemy.Length();
                        float dot = dist > 1e-3f ? Vector2.Dot(dir, toEnemy / dist) : 1f;
                        bool inFrontalSweep = dist <= FinisherRange + enemy.HullRadius && dot >= -0.25f;
                        if (!inCircle && !inFrontalSweep)
                            continue;

                        float rawDmg = FinisherAgiMult * caster.Agility;
                        float est = sim.EstimateHitDamage(caster, enemy, rawDmg, magical: true);
                        var def = sim.ResolveDefense(enemy, lvl, dir, origin, canParry: true, out _,
                            blockedDamage: est, attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                        if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                            continue;

                        sim.ApplyMagicalDamage(caster, enemy, rawDmg, isDirect: true);
                        if (sim.WasHitIntercepted(caster, enemy))
                            continue;

                        if (enemy.Kind == UnitKind.Hero)
                            hitHero = true;
                        if (enemy.Kind == UnitKind.Hero || (enemy.Kind == UnitKind.Master && enemy.MasterState == MasterState.Active))
                            hitHeroOrMaster = true;

                        if (enemy.IsAlive)
                        {
                            float carved = HassanD.CarvePoison(sim, caster, enemy, carvePct);
                            if (carved > 0.5f)
                                EmitCue(sim, caster, HassanCues.TransplantClawCarve, enemy.Position);
                        }
                    }

                    if (hitHeroOrMaster && caster.IsAlive)
                    {
                        sim.Heal(caster, FinisherBaseHealAgiMult * caster.Agility);
                        HassanQ.Of(caster)?.GrantCharge(caster);

                        if (hitHero && HassanTalents.Has(caster, HassanTalents.VesselOfShaytan))
                            HassanR.Of(caster)?.RefundCooldownSeconds(HassanTalents.VesselFinisherZabaniyaCdRefund);

                        if (HassanTalents.Has(caster, HassanTalents.DjinnGale))
                        {
                            var wc = sim.ApplyModifier<HassanWindCloakModifier>(caster, caster, HassanTalents.DjinnGaleFinisherCamoDuration, isDirect: true);
                            if (wc != null)
                            {
                                wc.TotalDuration = HassanTalents.DjinnGaleFinisherCamoDuration;
                                wc.BreakOnDamage = true;
                            }
                        }
                    }
                }
            }

            if (!caster.IsAlive)
            {
                IsBackhopping = false;
                return;
            }

            if (!caster.IsRooted
                && !Simulation.IsEffectivelyStunned(caster)
                && !caster.HasActionBlocker
                && !caster.IsAnchored
                && caster.Knockback == null
                && caster.Dash == null
                && BackhopDistance > 0f)
            {
                float dur = Math.Max(0.05f, BackhopDuration);
                float speed = BackhopDistance / dur;
                var dp = DashParams.Default(caster.HullRadius);
                dp.Level = 0;
                dp.NoUnitHits = true;
                dp.KeepFacing = true;
                dp.TerrainMode = DashTerrainMode.Slide;
                dp.Duration = dur + Simulation.TickDt;

                IsBackhopping = true;
                sim.StartDash(caster, this, caster.Position - dir * BackhopDistance, speed, dp);
                if (caster.Dash == null || caster.Dash.AbilityIndex != selfIdx)
                {
                    IsBackhopping = false;
                    EmitCue(sim, caster, HassanCues.TransplantStitchEnd, caster.Position);
                }
            }
            else
            {
                IsBackhopping = false;
                EmitCue(sim, caster, HassanCues.TransplantStitchEnd, caster.Position);
            }
        }

        static bool IsSweepTargetEligible(Simulation sim, Unit caster, Unit enemy)
        {
            if (enemy == null || !enemy.IsAlive) return false;
            if (enemy.Kind == UnitKind.Ward) return false;
            if (enemy.Kind == UnitKind.Objective && enemy.Loadout != Loadouts.KnifeTrap) return false;
            if (enemy.Kind == UnitKind.Master && enemy.MasterState != MasterState.Active) return false;
            return sim.CanHitEnemy(caster, enemy, isDirect: false);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (!IsBackhopping) return;
            IsBackhopping = false;
            if (caster != null && caster.IsAlive)
                EmitCue(sim, caster, HassanCues.TransplantStitchEnd, caster.Position);
        }

        // ── IPassiveStatsAbility ─────────────────────────────────────────────

        public float MoveSpeedBonus(Unit owner) =>
            owner != null && IsTransplantActive && !owner.ArePassivesDisabled
                ? owner.MoveSpeed * (MoveSpeedPct * 0.01f)
                : 0f;

        // ── Step & Lifecycle ─────────────────────────────────────────────────

        internal override void OnOwnerTookDamage(Simulation sim, Unit owner, Unit source, float damage)
        {
            if (sim == null || !sim.IsAuthority || owner == null || !owner.IsAlive || !IsTransplantActive) return;
            if (!HassanTalents.Has(owner, HassanTalents.VesselOfShaytan)) return;
            if (CursedBloodCooldownRemaining > Simulation.Epsilon) return;
            if (source == null || source == owner || sim.IsCurrentDamageOverTime) return;
            if (damage < HassanTalents.VesselCursedBloodMinDamage) return;

            var attacker = source.SharesOwnerHealth ? sim.HealthPoolUnit(source) : source;
            if (attacker == null || attacker == owner || !attacker.IsAlive) return;
            if (attacker.Kind == UnitKind.Ward || attacker.Kind == UnitKind.Objective) return;
            if (attacker.Kind == UnitKind.Master && attacker.MasterState != MasterState.Active) return;
            if (!sim.CanHitEnemy(owner, attacker, isDirect: false)) return;

            float maxDist = HassanTalents.VesselCursedBloodRadius + source.HullRadius;
            if (Vector2.DistanceSquared(owner.Position, source.Position) > maxDist * maxDist) return;

            CursedBloodCooldownRemaining = HassanTalents.VesselCursedBloodCooldown;
            HassanD.ApplyPoison(sim, owner, attacker, HassanTalents.VesselCursedBloodPoisonAgiMult * owner.Agility, stacks: 1);
            EmitCue(sim, owner, HassanCues.TransplantClawCarve, attacker.Position);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (RecastLockoutRemaining > 0f)
                RecastLockoutRemaining = Math.Max(0f, RecastLockoutRemaining - dt);
            if (CursedBloodCooldownRemaining > 0f)
                CursedBloodCooldownRemaining = Math.Max(0f, CursedBloodCooldownRemaining - dt);

            if (IsBackhopping)
            {
                int selfIdx = caster != null ? caster.abilities.IndexOf(this) : -1;
                if (caster == null || !caster.IsAlive || caster.Dash == null || caster.Dash.AbilityIndex != selfIdx)
                {
                    IsBackhopping = false;
                    if (caster != null && caster.IsAlive)
                        EmitCue(sim, caster, HassanCues.TransplantStitchEnd, caster.Position);
                }
            }

            if (TransplantRemaining > 0f)
            {
                TransplantRemaining -= dt;
                if (TransplantRemaining <= Simulation.Epsilon)
                {
                    if (Recast != null && caster != null && caster.IsAlive && caster.Casting == Recast)
                    {
                        TransplantRemaining = Simulation.TickDt;
                    }
                    else
                    {
                        TransplantRemaining = 0f;
                        RecastLockoutRemaining = 0f;
                        if (caster != null && caster.IsAlive)
                            EmitCue(sim, caster, HassanCues.TransplantStitchEnd, caster.Position);
                    }
                }
            }
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt)
        {
            TransplantRemaining = 0f;
            RecastLockoutRemaining = 0f;
            IsBackhopping = false;
            CursedBloodCooldownRemaining = 0f;
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            TransplantRemaining = 0f;
            RecastLockoutRemaining = 0f;
            IsBackhopping = false;
            CursedBloodCooldownRemaining = 0f;
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            CancelActive(sim, caster);
            CooldownRemaining = 0f;
        }

        // ── Snapshot Serialization ───────────────────────────────────────────

        internal override void ResetSnapshotState()
        {
            TransplantRemaining = 0f;
            RecastLockoutRemaining = 0f;
            IsBackhopping = false;
            CursedBloodCooldownRemaining = 0f;
        }

        internal override void WriteState(BinaryWriter w)
        {
            byte flags = 0;
            if (TransplantRemaining > 0f) flags |= 1 << 0;
            if (RecastLockoutRemaining > 0f) flags |= 1 << 1;
            if (IsBackhopping) flags |= 1 << 2;
            if (CursedBloodCooldownRemaining > 0f) flags |= 1 << 3;
            w.Write(flags);
            if (TransplantRemaining > 0f)
                w.Write(TransplantRemaining);
            if (RecastLockoutRemaining > 0f)
                w.Write(RecastLockoutRemaining);
            if (CursedBloodCooldownRemaining > 0f)
                w.Write(CursedBloodCooldownRemaining);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte flags = r.ReadByte();
            if ((flags & ~0x0F) != 0)
                throw new InvalidDataException("Bad HassanE state flags.");

            float transplantRem = 0f;
            if ((flags & (1 << 0)) != 0)
            {
                transplantRem = r.ReadSingle();
                if (!(transplantRem >= 0f && transplantRem <= 30f))
                    throw new InvalidDataException("Bad HassanE TransplantRemaining.");
            }

            float lockoutRem = 0f;
            if ((flags & (1 << 1)) != 0)
            {
                lockoutRem = r.ReadSingle();
                if (!(lockoutRem >= 0f && lockoutRem <= 10f))
                    throw new InvalidDataException("Bad HassanE RecastLockoutRemaining.");
            }

            float cursedBloodCd = 0f;
            if ((flags & (1 << 3)) != 0)
            {
                cursedBloodCd = r.ReadSingle();
                if (!(cursedBloodCd >= 0f && cursedBloodCd <= 10f))
                    throw new InvalidDataException("Bad HassanE CursedBloodCooldownRemaining.");
            }

            TransplantRemaining = transplantRem;
            RecastLockoutRemaining = lockoutRem;
            IsBackhopping = (flags & (1 << 2)) != 0;
            CursedBloodCooldownRemaining = cursedBloodCd;
        }
    }

    /// <summary>
    /// Hassan E2 — Jagged Seam («Рваный шов»): LVL 2 frontal claw cleave finisher during <see cref="HassanE"/>
    /// that carves a large chunk of <see cref="HassanPoisonModifier"/> into lethal pure damage + self-healing,
    /// restores health and 1 <see cref="HassanQ"/> charge on hitting a hero or active Master, and backhops out of danger.
    /// </summary>
    public sealed class HassanERecast : Ability, ISlotHighlightAbility
    {
        public const string Name = "hassan_e_recast";

        public HassanE Primary { get; internal set; }

        public override int BaseCombatLevel => 2;
        public override int EffectiveCombatLevel(Unit caster) =>
            Primary != null
                ? Primary.EffectiveCombatLevel(caster)
                : (HassanTalents.Has(caster, HassanTalents.VesselOfShaytan)
                    ? Math.Max(BaseCombatLevel, HassanTalents.VesselTransplantCombatLevel)
                    : BaseCombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override bool AimOnHudClick => true;
        public override bool AllowsPointTarget(Unit caster) => true;
        public override float RangeHint => Primary?.FinisherRange ?? 300f;
        public override float RangeHintFor(Unit caster) => Primary?.FinisherRange ?? 300f;
        internal override bool IsHiddenSlot(Unit caster) => true;
        internal override bool BreaksInvisibilityOnCast => true;

        public static HassanERecast FromData() => new HassanERecast
        {
            CastTime = HeroData.Value(HassanE.Name, "finisher_cast_time", 0.15f),
            Cooldown = 0f,
        };

        public override bool IsReadyFor(Unit caster) =>
            Primary != null && Primary.CanRecast(caster);

        public bool IsSlotHighlighted(Simulation sim, Unit caster) =>
            Primary != null && Primary.CanRecast(caster);

        public override void GetDisplayedCooldown(Simulation sim, Unit caster, out float remaining, out float total)
        {
            if (Primary != null && Primary.IsTransplantActive && Primary.RecastLockoutRemaining > Simulation.Epsilon)
            {
                remaining = Primary.RecastLockoutRemaining;
                total = Math.Max(0.05f, Primary.RecastLockout);
                return;
            }
            remaining = 0f;
            total = 0f;
        }

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Primary != null && Primary.IsTransplantActive)
            {
                float dur = Math.Max(0.1f, Primary.EffectiveStanceDuration(caster));
                remainingSeconds = Primary.TransplantRemaining;
                return Math.Clamp(Primary.TransplantRemaining / dur, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            Primary != null && Primary.CanRecast(caster);

        protected internal override void PrepareCast(Simulation sim, Unit caster, CastTarget target)
        {
            if (caster == null || !caster.IsAlive) return;
            Vector2 dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) =>
            Primary?.ExecuteFinisher(sim, caster, target);
    }
}
