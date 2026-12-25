using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum RicardoRStage : byte
    {
        None = 0,
        Dashing = 1,
        SkyCarry = 2,
        Dive = 3,
        Recovery = 4,
    }

    internal enum RicardoGrabClash : byte
    {
        Proceed = 0,
        Abort = 1,
    }

    /// <summary>
    /// Ricardo R (ricardo_r — Big Brother's Reprisal / «Небесное взыскание»): LVL 2 steerable
    /// dash-grab into cursor-steerable Sky-Carry and Meteor Dive slam. During Sky-Carry and Dive
    /// Ricardo holds a 360-degree LVL 2 defense bypassed by unit-targeted abilities and shattered by
    /// higher-LVL attacks (neither Ricardo nor the carried victim is invulnerable). Empowered when
    /// grabbing a marked enemy or at full passive stacks, dealing bonus primary/splash damage, longer
    /// stun, and bleed stacks.
    /// </summary>
    public sealed class RicardoR : Ability, ICaptureZoneExcludedAbility
    {
        public const string Name = "ricardo_r";
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.CrossCleaver;

        public const int CueDashStart = 1;
        public const int CueGrab = 2;
        public const int CueSkyBolt = 3;
        public const int CueMidVoice = 4;
        public const int CueDiveStart = 5;
        public const int CueImpact = 6;
        const float MaxCarryTetherDistance = 280f;

        public int CombatLevel { get; set; } = 2;
        public float DashDistance { get; private set; } = 720f;
        public float DashSpeed { get; private set; } = 2200f;
        public float CatchRadius { get; private set; } = 130f;
        public float CarryDuration { get; private set; } = 0.65f;
        public float CarryHeight { get; private set; } = 360f;
        public float CarrySpeed { get; private set; } = 900f;
        public float ThrowRange { get; private set; } = 420f;
        public float DiveDuration { get; private set; } = 0.28f;
        public float RecoveryDuration { get; private set; } = 0.42f;
        public float PrimaryDamageMultiplier { get; private set; } = 3.00f;
        public float SplashDamageMultiplier { get; private set; } = 1.75f;
        public float MarkedPrimaryBonusMultiplier { get; private set; } = 0.75f;
        public float MarkedSplashBonusMultiplier { get; private set; } = 0.45f;
        public float SplashRadius { get; private set; } = 260f;
        public float PrimaryStun { get; private set; } = 0.45f;
        public float SplashStun { get; private set; } = 0.40f;
        public float MarkedBonusStun { get; private set; } = 0.15f;

        public RicardoRStage Stage { get; private set; }
        public int VictimId { get; private set; } = -1;
        public float Elapsed { get; private set; }
        public float Traveled { get; private set; }
        public Vector2 MoveDir { get; private set; } = Vector2.UnitX;
        public Vector2 AimPoint { get; private set; }
        public Vector2 LandingPoint { get; private set; }
        public Vector2 DiveStartPos { get; private set; }
        public byte CarryMask { get; private set; }
        public bool GrabEmpowered { get; private set; }
        public bool GrabHadMark { get; private set; }

        public bool Active => Stage != RicardoRStage.None;
        public bool Carrying => Stage == RicardoRStage.SkyCarry || Stage == RicardoRStage.Dive;

        public static RicardoR Of(Unit unit) => unit?.FindAbility<RicardoR>();

        public static RicardoR FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            return new RicardoR
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 2f)),
                CastTime = Math.Max(0.02f, Kv1.Float(v, "custom_cast_time", 0.20f)),
                Cooldown = Math.Max(1f, Kv1.Float(v, "custom_cooldown", 30.0f)),
                DashDistance = Math.Max(200f, Kv1.Float(v, "dash_distance", 720f)),
                DashSpeed = Math.Max(600f, Kv1.Float(v, "dash_speed", 2200f)),
                CatchRadius = Math.Max(60f, Kv1.Float(v, "catch_radius", 130f)),
                CarryDuration = Math.Max(0.3f, Kv1.Float(v, "carry_duration", 0.65f)),
                CarryHeight = Math.Max(120f, Kv1.Float(v, "carry_height", 360f)),
                CarrySpeed = Math.Max(200f, Kv1.Float(v, "carry_speed", 900f)),
                ThrowRange = Math.Max(120f, Kv1.Float(v, "throw_range", 420f)),
                DiveDuration = Math.Max(0.10f, Kv1.Float(v, "dive_duration", 0.28f)),
                RecoveryDuration = Math.Max(0.05f, Kv1.Float(v, "recovery_duration", 0.42f)),
                PrimaryDamageMultiplier = Math.Max(0f, Kv1.Float(v, "primary_damage_multiplier", 3.00f)),
                SplashDamageMultiplier = Math.Max(0f, Kv1.Float(v, "splash_damage_multiplier", 1.75f)),
                MarkedPrimaryBonusMultiplier = Math.Max(0f, Kv1.Float(v, "marked_primary_bonus_multiplier", 0.75f)),
                MarkedSplashBonusMultiplier = Math.Max(0f, Kv1.Float(v, "marked_splash_bonus_multiplier", 0.45f)),
                SplashRadius = Math.Max(80f, Kv1.Float(v, "splash_radius", 260f)),
                PrimaryStun = Math.Max(0f, Kv1.Float(v, "primary_stun", 0.45f)),
                SplashStun = Math.Max(0f, Kv1.Float(v, "splash_stun", 0.40f)),
                MarkedBonusStun = Math.Max(0f, Kv1.Float(v, "marked_bonus_stun", 0.15f)),
            };
        }

        public bool IsExcludedFromCaptureZone(Unit caster) => Carrying;

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public int EffectiveDefenseLevel(Unit caster) => Simulation.BoostDefenseLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override bool AimOnHudClick => true;
        public override float RangeHint => DashDistance;
        public override float AreaHint => SplashRadius;
        public override bool CanSteerActive(Unit caster) =>
            Stage == RicardoRStage.Dashing || Stage == RicardoRStage.SkyCarry;
        internal override bool AffectsUnitHeight => true;
        internal override bool CanElevateOtherUnits => true;

        protected internal override bool CanCast(Simulation sim, Unit caster) => !Active;
        internal override bool BlocksActions(Unit caster) => Active;
        internal override bool BlocksOrder(Unit caster, Order order) =>
            Active && !(CanSteerActive(caster) && order.Kind == OrderKind.Aim);
        internal override bool AllowsOrderBuffering(Unit caster) => !Active && caster?.Casting != this;
        internal override bool GrantsFreePathingActive(Unit caster) => Carrying;
        internal override bool RevealsOwnerToEnemiesActive(Unit caster) => Active || (caster != null && caster.Casting == this);
        internal override bool BlocksTargetKnockback(Unit owner, Unit target) =>
            Carrying && VictimId >= 0 && target != null && target.Id == VictimId;

        protected internal override bool OnActiveAim(Simulation sim, Unit caster, Vector2 point)
        {
            if (!CanSteerActive(caster) || !Simulation.IsFinite(point)) return false;
            AimPoint = point;
            return true;
        }

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit)
        {
            if (Stage == RicardoRStage.SkyCarry)
            {
                float p = Math.Clamp(Elapsed / Math.Max(0.1f, CarryDuration), 0f, 1f);
                float h = CarryHeight * MathF.Sin(Math.Min(1f, p * 1.45f) * MathF.PI * 0.5f);
                if (unit == owner) return h;
                if (unit != null && unit.Id == VictimId) return h + 65f;
            }
            else if (Stage == RicardoRStage.Dive)
            {
                float p = Math.Clamp(Elapsed / Math.Max(0.05f, DiveDuration), 0f, 1f);
                float h = CarryHeight * (1f - p * p);
                if (unit == owner) return h;
                if (unit != null && unit.Id == VictimId) return h + 45f * (1f - p);
            }
            return 0f;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            AimPoint = caster.CastTarget.Point;
            caster.MoveTarget = null;
            caster.Knockback = null;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            MoveDir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            AimPoint = target.Point;
            Simulation.Face(caster, MoveDir, instant: true);
            Stage = RicardoRStage.Dashing;
            VictimId = -1;
            Elapsed = 0f;
            Traveled = 0f;
            CarryMask = 0;
            GrabEmpowered = false;
            GrabHadMark = false;
            LandingPoint = caster.Position;
            caster.MoveTarget = null;
            caster.Knockback = null;

            EmitCue(sim, caster, CueDashStart, caster.Position);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!Active) return;
            if (!caster.IsAlive || Simulation.IsEffectivelyStunned(caster))
            {
                End(sim, caster);
                return;
            }

            Elapsed += dt;
            switch (Stage)
            {
                case RicardoRStage.Dashing: StepDash(sim, caster, dt); break;
                case RicardoRStage.SkyCarry: StepSkyCarry(sim, caster, dt); break;
                case RicardoRStage.Dive: StepDive(sim, caster); break;
                case RicardoRStage.Recovery:
                    if (Elapsed >= RecoveryDuration) End(sim, caster);
                    break;
            }
        }

        void StepDash(Simulation sim, Unit caster, float dt)
        {
            MoveDir = SteerDirection(caster, MoveDir, AimPoint, 3.2f, dt);
            float step = Math.Min(DashSpeed * dt, Math.Max(0f, DashDistance - Traveled));
            var start = caster.Position;
            bool hitWall = StepDashSlide(sim, caster, MoveDir, step);
            Traveled += step;

            var caught = FindCatchTarget(sim, caster, start, caster.Position, CatchRadius);
            if (caught != null)
            {
                int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
                if (ResolveGrabDashClash(sim, caster, caught, lvl, clampDelta, MoveDir, isComboGrab: false) == RicardoGrabClash.Abort)
                {
                    End(sim, caster);
                    return;
                }

                var passive = RicardoD.Of(caster);
                bool previewEmp = passive != null && passive.IsEmpoweredTarget(caster, caught);
                bool previewMark = passive != null && passive.HasMark(caster, caught);
                float rawEst = caster.Strength * (PrimaryDamageMultiplier + (previewEmp ? MarkedPrimaryBonusMultiplier : 0f));
                float estDmg = passive != null ? passive.ScaleSkillDamage(caster, caught, rawEst, previewMark) : rawEst;

                var seen = sim.SeenPosition(caster, caught);
                var def = sim.ResolveDefense(caught, lvl, MoveDir, caster.Position,
                    canParry: false, out _, seen,
                    blockedDamage: sim.EstimateHitDamage(caster, caught, estDmg, magical: true),
                    attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried
                    || !Simulation.CanGrabEnemy(sim, caster, caught, lvl, clampDelta) || sim.IsSkillControlIntercepted(caster, caught, this))
                {
                    End(sim, caster);
                    return;
                }

                bool grabEmp = previewEmp, grabMark = previewMark;
                if (passive != null && sim.IsAuthority)
                    grabEmp = passive.TryConsumeEmpowered(sim, caster, caught, out grabMark);

                VictimId = caught.Id;
                GrabEmpowered = grabEmp;
                GrabHadMark = grabMark;
                Stage = RicardoRStage.SkyCarry;
                Elapsed = 0f;
                CarryMask = 0;
                LandingPoint = ResolveLandingPoint(sim, caster, caster.Position, AimPoint);
                caught.MoveTarget = null;
                caught.Knockback = null;
                if (sim.IsAuthority)
                {
                    float holdDur = CarryDuration + DiveDuration + 0.15f;
                    ApplyRGrabHold(sim, caster, caught, holdDur, this, allowSupportTeleport: true);
                    sim.ApplyDefense(caster, caster, EffectiveDefenseLevel(caster), holdDur, 360f, ParryKind.None,
                        source: this, persistent: false, projectilesOnly: false, bypassedByUnitTarget: true);
                }
                EmitCue(sim, caster, CueGrab, caught.Position);
                return;
            }

            if (hitWall || Traveled >= DashDistance - 1f)
            {
                End(sim, caster);
            }
        }

        bool HasValidCarriedVictim(Simulation sim, Unit caster, out Unit victim)
        {
            victim = VictimId >= 0 ? sim.GetUnit(VictimId) : null;
            if (victim == null || !victim.IsAlive || !CanCarry(victim) || victim.IsHiddenFromMap || victim.IsComboProtected)
                return false;
            if (sim.IsAuthority && RicardoGrabHoldModifier.Of(victim, caster) == null)
                return false;
            if (Vector2.DistanceSquared(caster.Position, victim.Position) > MaxCarryTetherDistance * MaxCarryTetherDistance)
                return false;
            return true;
        }

        void StepSkyCarry(Simulation sim, Unit caster, float dt)
        {
            if (!HasValidCarriedVictim(sim, caster, out var victim))
            {
                End(sim, caster);
                return;
            }

            bool blockedByBuildings = sim.AreDashesBlockedByBuildings(caster) && sim.Nav != null && sim.Nav.IsLoaded;
            if (Simulation.TryDirection(caster.Position, AimPoint, out var toAim, out double dist) && dist > 16.0)
            {
                float move = (float)Math.Min(CarrySpeed * dt, dist);
                caster.Position = blockedByBuildings
                    ? sim.SlideStep(caster, caster.Position, toAim, move)
                    : ClampToArena(sim, caster.Position, caster.Position + toAim * move);
                MoveDir = toAim;
            }

            if (Elapsed < 0.30f)
            {
                float angle = MathF.Atan2(MoveDir.Y, MoveDir.X) + (Elapsed / 0.30f) * MathF.PI * 2f;
                Simulation.Face(caster, new Vector2(MathF.Cos(angle), MathF.Sin(angle)), instant: true);
            }
            else
            {
                Simulation.Face(caster, MoveDir, instant: true);
            }

            if (victim != null)
            {
                var desiredVictim = caster.Position + caster.Facing * 35f;
                victim.Position = blockedByBuildings && !sim.Nav.TraceDashSegment(caster.Position, desiredVictim, out var vSafe)
                    ? vSafe
                    : desiredVictim;
            }
            LandingPoint = ResolveLandingPoint(sim, caster, caster.Position, AimPoint);

            int boltIdx = (int)(Elapsed / 0.22f);
            if (boltIdx >= 1 && boltIdx <= 4)
            {
                byte bit = (byte)(1 << (boltIdx - 1));
                if ((CarryMask & bit) == 0)
                {
                    CarryMask |= bit;
                    EmitCue(sim, caster, CueSkyBolt, caster.Position);
                }
            }
            if ((CarryMask & 16) == 0 && Elapsed >= CarryDuration * 0.5f)
            {
                CarryMask |= 16;
                EmitCue(sim, caster, CueMidVoice, caster.Position);
            }

            if (Elapsed >= CarryDuration)
            {
                DiveStartPos = caster.Position;
                Stage = RicardoRStage.Dive;
                Elapsed = 0f;
                EmitCue(sim, caster, CueDiveStart, LandingPoint);
            }
        }

        void StepDive(Simulation sim, Unit caster)
        {
            if (!HasValidCarriedVictim(sim, caster, out var victim))
            {
                End(sim, caster);
                return;
            }
            float p = Math.Clamp(Elapsed / Math.Max(0.05f, DiveDuration), 0f, 1f);
            caster.Position = Vector2.Lerp(DiveStartPos, LandingPoint, p);
            if (victim != null)
                victim.Position = caster.Position;
            if (Simulation.TryDirection(DiveStartPos, LandingPoint, out var dir, out _))
                Simulation.Face(caster, dir, instant: true);

            if (Elapsed >= DiveDuration)
            {
                caster.Position = sim.FindClearSpace(caster, LandingPoint);
                if (victim != null)
                {
                    ReleaseVictim(victim, caster);
                    if (CanCarry(victim))
                        victim.Position = sim.FindClearSpace(victim, LandingPoint);
                }

                EmitCue(sim, caster, CueImpact, LandingPoint);

                if (sim.IsAuthority)
                {
                    sim.RemoveDefense(caster, this);
                    var d = RicardoD.Of(caster);
                    int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);

                    if (CanCarry(victim) && sim.CanHitEnemy(caster, victim, isDirect: true))
                    {
                        float rawPrimary = caster.Strength * (PrimaryDamageMultiplier + (GrabEmpowered ? MarkedPrimaryBonusMultiplier : 0f));
                        float primaryDmg = d != null ? d.ScaleSkillDamage(caster, victim, rawPrimary, GrabHadMark) : rawPrimary;
                        float preHp = victim.Health;
                        float dealt = sim.ApplyMagicalDamage(caster, victim, primaryDmg, isDirect: true);
                        bool lethalSaved = dealt <= 0f && victim.IsAlive && preHp <= 1.001f && !sim.IsCounterBlocked(caster, victim);
                        if (victim.IsAlive && (lethalSaved || !sim.WasHitCountered(caster, victim, dealt)))
                        {
                            float stun = PrimaryStun + (GrabEmpowered ? MarkedBonusStun : 0f);
                            if (stun > 0f) sim.ApplyModifier<StunModifier>(victim, caster, stun, isDirect: true);
                            d?.ApplyBleed(sim, caster, victim, 3, GrabHadMark);
                        }
                    }

                    float radSq = SplashRadius * SplashRadius;
                    var victimPartner = sim.GetSharedHealthPartner(victim);
                    var units = sim.Units;
                    for (int i = 0; i < units.Count; i++)
                    {
                        var u = units[i];
                        if (u == victim || u == victimPartner || !sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                        var seen = sim.SeenPosition(caster, u);
                        if (Vector2.DistanceSquared(LandingPoint, seen) > radSq) continue;

                        bool uHadMark = d != null && d.HasMark(caster, u);
                        bool splashEmp = GrabEmpowered || uHadMark;
                        float rawSplash = caster.Strength * (SplashDamageMultiplier + (splashEmp ? MarkedSplashBonusMultiplier : 0f));
                        float splashDmg = d != null ? d.ScaleSkillDamage(caster, u, rawSplash, uHadMark) : rawSplash;
                        var splashDir = Simulation.SafeDirection(LandingPoint, seen, MoveDir, out _);
                        var def = sim.ResolveDefense(u, lvl, splashDir, LandingPoint, canParry: false, out _, seen,
                            blockedDamage: sim.EstimateHitDamage(caster, u, splashDmg, magical: true),
                            attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                        if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                        float preHp = u.Health;
                        float dealt = sim.ApplyMagicalDamage(caster, u, splashDmg, isDirect: false);
                        bool lethalSaved = dealt <= 0f && u.IsAlive && preHp <= 1.001f && !sim.IsCounterBlocked(caster, u);
                        if (u.IsAlive && (lethalSaved || !sim.WasHitCountered(caster, u, dealt)))
                        {
                            if (SplashStun > 0f) sim.ApplyModifier<StunModifier>(u, caster, SplashStun, isDirect: false);
                            d?.ApplyBleed(sim, caster, u, 1, uHadMark);
                        }
                    }
                }

                Stage = RicardoRStage.Recovery;
                Elapsed = 0f;
            }
        }

        Vector2 ResolveLandingPoint(Simulation sim, Unit caster, Vector2 origin, Vector2 desired)
        {
            var delta = desired - origin;
            float dist = delta.Length();
            var clamped = dist > ThrowRange && dist > 1e-3f ? origin + delta * (ThrowRange / dist) : desired;
            if (sim.AreDashesBlockedByBuildings(caster) && sim.Nav != null && sim.Nav.IsLoaded)
            {
                var safe = sim.Nav.TraceDashSegment(origin, clamped, out var wallSafe) ? clamped : wallSafe;
                return sim.Nav.SettleDashPosition(safe, origin);
            }
            return ResolveWalkable(sim, clamped);
        }

        internal static Vector2 SteerDirection(Unit caster, Vector2 currentDir, Vector2 aimPoint, float turnRate, float dt)
        {
            if (!Simulation.TryDirection(caster.Position, aimPoint, out var desired, out double dist) || dist < 12.0)
                return currentDir;
            float cur = MathF.Atan2(currentDir.Y, currentDir.X);
            float goal = MathF.Atan2(desired.Y, desired.X);
            float delta = goal - cur;
            while (delta > MathF.PI) delta -= 2f * MathF.PI;
            while (delta < -MathF.PI) delta += 2f * MathF.PI;
            float maxStep = turnRate * dt;
            float next = MathF.Abs(delta) <= maxStep ? goal : cur + MathF.Sign(delta) * maxStep;
            var dir = new Vector2(MathF.Cos(next), MathF.Sin(next));
            Simulation.Face(caster, dir, instant: true);
            return dir;
        }

        internal static Vector2 ResolveWalkable(Simulation sim, Vector2 pos)
        {
            if (sim.Nav == null || !sim.Nav.IsLoaded) return pos;
            if (sim.Rounds.Duel.IsActive)
                return sim.Nav.ZoneId(pos.X, pos.Y) == MapNavGrid.ZoneDuel && sim.Nav.IsWalkablePoint(pos.X, pos.Y)
                    ? pos
                    : sim.SettleOnNav(pos, MapNavGrid.ZoneDuel);
            return !sim.Nav.IsWalkablePoint(pos.X, pos.Y) ? sim.SettleOnNav(pos) : pos;
        }

        internal static Vector2 ClampToArena(Simulation sim, Vector2 referencePos, Vector2 pos)
        {
            if (sim.Rounds.Duel.IsActive || (sim.Nav != null && sim.Nav.IsLoaded && sim.Nav.ZoneId(referencePos.X, referencePos.Y) == MapNavGrid.ZoneDuel))
            {
                var c = MapNavGrid.DuelArenaCenter;
                float rx = MapNavGrid.DuelArenaWalkRadiusX - 64f;
                float ry = MapNavGrid.DuelArenaWalkRadiusY - 64f;
                float nx = (pos.X - c.X) / rx;
                float ny = (pos.Y - c.Y) / ry;
                float norm = MathF.Sqrt(nx * nx + ny * ny);
                if (norm > 1f)
                    pos = new Vector2(c.X + (nx / norm) * rx, c.Y + (ny / norm) * ry);
                return sim.Nav != null && sim.Nav.IsLoaded ? sim.Nav.NearestFree(pos, MapNavGrid.ZoneDuel) : pos;
            }
            if (sim.Nav == null || !sim.Nav.IsLoaded) return pos;
            sim.GetArenaBounds(referencePos, out var min, out var max);
            return new Vector2(Math.Clamp(pos.X, min.X, max.X), Math.Clamp(pos.Y, min.Y, max.Y));
        }

        internal static RicardoGrabClash ResolveGrabDashClash(Simulation sim, Unit caster, Unit target,
            int grabLevel, int grabClampDelta, Vector2 moveDir, bool isComboGrab)
        {
            var dash = target?.Dash;
            if (dash == null || dash.PendingEnd != null) return RicardoGrabClash.Proceed;

            var dashAbility = dash.AbilityIndex >= 0 && dash.AbilityIndex < target.abilities.Count
                ? target.abilities[dash.AbilityIndex]
                : null;
            int ourLevel = Simulation.BoostLevelAgainst(caster, target, grabLevel, grabClampDelta);
            int enemyLevel = Simulation.BoostLevelAgainst(target, caster, dash.Params.Level, dash.Params.LevelClampDelta,
                minLevel: dash.Params.ClashesAtZeroLevel ? 0 : 1);
            int ownAbilityIdx = sim.AttackingAbilityIndex(caster, null);
            var ownCast = sim.CurrentCast(caster, ownAbilityIdx);
            if (sim.EvadesClash(caster, ourLevel, target, dash.AbilityIndex, dash.Cast, dash.Clock.Id, enemyLevel)
                || sim.EvadesClash(target, enemyLevel, caster, ownAbilityIdx, ownCast, -1, ourLevel))
                return RicardoGrabClash.Proceed;

            bool enemyUnstoppable = !isComboGrab && (target.IsComboProtected || target.IsComboAnchored || target.IsAnchored
                || (dashAbility != null && (dashAbility.IsCombo
                    || dashAbility.IgnoresStunDuringDash(target, dash)
                    || dashAbility.IgnoresStunDuringActive(target))));

            if (enemyLevel > ourLevel)
            {
                sim.QueueClashOutcome(caster, ownAbilityIdx, ownCast, ClashOutcome.Lost, target, dash.AbilityIndex, dash.Cast, viaDefense: false);
                sim.EmitEvent(caster.Id, SimEventKind.DefensePierced);
                sim.FlushClashOutcomes();
                return RicardoGrabClash.Abort;
            }
            if (enemyLevel == ourLevel)
            {
                if (dashAbility != null && dashAbility.DeflectsClashingAttacks(target, dash))
                {
                    sim.QueueClashOutcome(target, dash.AbilityIndex, dash.Cast, ClashOutcome.Won, caster, ownAbilityIdx, ownCast, viaDefense: true, enemyLevel);
                    if (!sim.KeepsUnbreakableDash(target, lost: false, -1, opponentIsCombo: isComboGrab))
                        sim.EndDash(target, DashEnd.Parried);
                    sim.EmitEvent(target.Id, SimEventKind.DefenseParried);
                    dashAbility.OnDefenseParried(sim, target, moveDir);
                    sim.FlushClashOutcomes();
                    return RicardoGrabClash.Abort;
                }
                sim.QueueClashOutcome(caster, ownAbilityIdx, ownCast, ClashOutcome.Tied, target, dash.AbilityIndex, dash.Cast, viaDefense: false);
                if (enemyUnstoppable)
                {
                    sim.EmitEvent(caster.Id, SimEventKind.AttackClash);
                    sim.FlushClashOutcomes();
                    return RicardoGrabClash.Abort;
                }
                if (!sim.KeepsUnbreakableDash(target, lost: false, -1, opponentIsCombo: isComboGrab))
                    sim.EndDash(target, DashEnd.Collide);
                sim.EmitEvent(caster.Id, SimEventKind.AttackClash);
                sim.EmitEvent(target.Id, SimEventKind.AttackClash);
                sim.FlushClashOutcomes();
                return RicardoGrabClash.Abort;
            }
            if (enemyUnstoppable)
                return RicardoGrabClash.Abort;
            sim.QueueClashOutcome(caster, ownAbilityIdx, ownCast, ClashOutcome.Won, target, dash.AbilityIndex, dash.Cast, viaDefense: false);
            sim.KeepsUnbreakableDash(target, lost: true, -1, opponentIsCombo: isComboGrab);
            sim.FlushClashOutcomes();
            return RicardoGrabClash.Proceed;
        }

        internal static void ApplyRGrabHold(Simulation sim, Unit caster, Unit target, float duration, Ability source = null,
            bool allowSupportTeleport = true)
        {
            if (target.Casting != null && !target.Casting.IsCombo && !target.Casting.IgnoresStunDuringCast(target))
                sim.CancelCast(target, startCooldown: true);
            if (target.Dash != null)
            {
                var d = target.Dash;
                var dashAb = d.AbilityIndex >= 0 && d.AbilityIndex < target.abilities.Count
                    ? target.abilities[d.AbilityIndex]
                    : null;
                if (dashAb == null || (!dashAb.IsCombo && !dashAb.IgnoresStunDuringDash(target, d)
                    && !dashAb.IgnoresStunDuringActive(target) && !dashAb.DeflectsClashingAttacks(target, d)))
                    sim.EndDash(target, DashEnd.Stunned);
            }
            ApplyGrabHoldCommon(sim, caster, target, duration, source, allowSupportTeleport);
        }

        internal static void ApplyComboGrabHold(Simulation sim, Unit caster, Unit target, float duration, Ability source = null,
            bool allowSupportTeleport = false)
        {
            sim.ForceEndHeroCombos(target);
            if (target.Casting != null) sim.CancelCast(target, startCooldown: true);
            if (target.Dash != null) sim.EndDash(target, DashEnd.Stunned);
            ApplyGrabHoldCommon(sim, caster, target, duration, source, allowSupportTeleport);
        }

        static void ApplyGrabHoldCommon(Simulation sim, Unit caster, Unit target, float duration, Ability source,
            bool allowSupportTeleport)
        {
            target.MoveTarget = null;
            target.Knockback = null;
            target.ClearPendingCast();
            target.ClearPendingItem();
            target.ClearBufferedOrders();
            sim.DisplaceUnit(target, source);
            for (int i = target.modifiers.Count - 1; i >= 0; i--)
                if (target.modifiers[i] is VanishStepModifier v && !v.Hidden) target.modifiers.RemoveAt(i);

            var existing = RicardoGrabHoldModifier.Of(target, caster);
            if (existing != null)
            {
                existing.AllowKnockback = false;
                existing.AllowSupportTeleport = allowSupportTeleport;
                existing.Remaining = Math.Max(existing.Remaining, duration);
            }
            else
            {
                target.modifiers.Add(new RicardoGrabHoldModifier
                {
                    Parent = target,
                    Caster = caster,
                    AllowKnockback = false,
                    AllowSupportTeleport = allowSupportTeleport,
                    Remaining = duration,
                });
                for (int i = 0; i < target.abilities.Count; i++)
                    target.abilities[i].OnOwnerStunned(sim, target, subTick: true);
            }
        }

        internal static bool StepDashSlide(Simulation sim, Unit caster, Vector2 moveDir, float step, int attackLevel = 2, int attackLevelClampDelta = 0)
        {
            var start = caster.Position;
            caster.Position = sim.SlideStep(caster, start, moveDir, step, attackLevel, attackLevelClampDelta);
            return step > 1e-3f && Vector2.Distance(start, caster.Position) < Math.Min(step * 0.15f, 1.5f);
        }

        // A downed Master and Len in her last stand still have HP, but cannot be carried.
        internal static bool CanCarry(Unit unit) =>
            unit != null && unit.IsTargetable && (unit.Kind == UnitKind.Hero
                || (unit.Kind == UnitKind.Master && unit.MasterState == MasterState.Active));

        internal static Unit FindCatchTarget(Simulation sim, Unit caster, Vector2 start, Vector2 end, float radius)
        {
            Unit caught = null;
            float bestDist = radius;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!CanCarry(u) || !sim.CanHitEnemy(caster, u, isDirect: false)
                    || RicardoGrabHoldModifier.Of(u) != null) continue;
                var seen = sim.SeenPosition(caster, u);
                float d = Simulation.DistanceToSegment(seen, start, end);
                if (d <= bestDist) { bestDist = d; caught = u; }
            }
            return caught;
        }

        internal static void WriteVec(BinaryWriter w, Vector2 v) { w.Write(v.X); w.Write(v.Y); }
        internal static Vector2 ReadVec(BinaryReader r) => new Vector2(r.ReadSingle(), r.ReadSingle());

        static void ReleaseVictim(Unit victim, Unit caster)
        {
            if (victim == null) return;
            for (int i = victim.modifiers.Count - 1; i >= 0; i--)
            {
                var m = victim.modifiers[i];
                if (m is RicardoGrabHoldModifier && (m.Caster == null || m.Caster == caster))
                    victim.modifiers.RemoveAt(i);
            }
        }

        void End(Simulation sim, Unit caster)
        {
            if (sim != null && caster != null && sim.IsAuthority)
                sim.RemoveDefense(caster, this);
            if (VictimId >= 0 && sim != null)
            {
                var victim = sim.GetUnit(VictimId);
                ReleaseVictim(victim, caster);
                if (CanCarry(victim) && sim.Nav != null && sim.Nav.IsLoaded
                    && !sim.Nav.IsWalkablePoint(victim.Position.X, victim.Position.Y))
                    victim.Position = sim.SettleOnNav(victim.Position);
            }
            Stage = RicardoRStage.None;
            VictimId = -1;
            Elapsed = 0f;
            Traveled = 0f;
            CarryMask = 0;
            GrabEmpowered = false;
            GrabHadMark = false;
            if (sim != null && caster != null && sim.Nav != null && sim.Nav.IsLoaded
                && !sim.Nav.IsWalkablePoint(caster.Position.X, caster.Position.Y))
                caster.Position = sim.SettleOnNav(caster.Position);
        }

        protected internal override void OnDefensePierced(Simulation sim, Unit caster)
        {
            if (Carrying) End(sim, caster);
        }

        protected internal override void OnDefenseEnded(Simulation sim, Unit caster)
        {
            if (Carrying) End(sim, caster);
        }

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (Active && displaced == owner && source != this)
            {
                End(sim, owner);
                return;
            }
            if (Carrying && displaced != null && displaced.Id == VictimId && source != this)
            {
                End(sim, owner);
            }
        }

        internal override void OnOwnerStunned(Simulation sim, Unit owner, bool subTick)
        {
            if (Active && Simulation.IsEffectivelyStunned(owner)) End(sim, owner);
        }

        internal override void CancelActive(Simulation sim, Unit caster) => End(sim, caster);
        internal override void ForceEndCombo(Simulation sim, Unit caster)
        {
            if (caster != null && caster.Casting == this) sim.CancelCast(caster, startCooldown: false);
            else End(sim, caster);
        }
        internal override void OnOwnerKilled(Simulation sim, Unit owner) => End(sim, owner);
        internal override void OnRoundReset(Simulation sim, Unit caster) => End(sim, caster);

        internal override bool HasSnapshotState => Stage != RicardoRStage.None;
        internal override void ResetSnapshotState()
        {
            Stage = RicardoRStage.None;
            VictimId = -1;
            Elapsed = 0f;
            Traveled = 0f;
            MoveDir = Vector2.UnitX;
            AimPoint = default;
            LandingPoint = default;
            DiveStartPos = default;
            CarryMask = 0;
            GrabEmpowered = false;
            GrabHadMark = false;
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(VictimId);
            w.Write(Elapsed);
            w.Write(Traveled);
            WriteVec(w, MoveDir);
            WriteVec(w, AimPoint);
            WriteVec(w, LandingPoint);
            WriteVec(w, DiveStartPos);
            w.Write(CarryMask);
            w.Write(GrabEmpowered);
            w.Write(GrabHadMark);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            Stage = (RicardoRStage)r.ReadByte();
            VictimId = r.ReadInt32();
            Elapsed = r.ReadSingle();
            Traveled = r.ReadSingle();
            MoveDir = ReadVec(r);
            AimPoint = ReadVec(r);
            LandingPoint = ReadVec(r);
            DiveStartPos = ReadVec(r);
            CarryMask = r.ReadByte();
            GrabEmpowered = r.ReadBoolean();
            GrabHadMark = r.ReadBoolean();
            if ((byte)Stage > (byte)RicardoRStage.Recovery || VictimId < -1
                || !(Elapsed >= 0f && Elapsed <= 10f)
                || !(Traveled >= 0f && Traveled <= 5000f)
                || !Simulation.IsFinite(MoveDir) || !Simulation.IsFinite(AimPoint)
                || !Simulation.IsFinite(LandingPoint) || !Simulation.IsFinite(DiveStartPos))
                throw new InvalidDataException("Bad Ricardo R state.");
        }
    }
}
