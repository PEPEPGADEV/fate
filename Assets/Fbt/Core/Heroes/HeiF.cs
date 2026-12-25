using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Hei F («Стальная паутина»): throws a skillshot steel dagger toward the cursor. On hitting an enemy, Hei
    /// immediately performs 5 ultra-fast blinks in a star pattern around the victim (vulnerable to damage and stuns
    /// while weaving), driving daggers into nearby walls, street props, or asphalt to weave a 3D braided steel-wire
    /// web that snaps taut and immobilizes the target in the center.
    /// </summary>
    public sealed class HeiF : Ability
    {
        public const string Name = "hei_f";
        public const int StakeCount = HeiWebTrapModifier.MaxAnchors;
        public const byte VariantDaggerBoosted = 1;

        public const int CueHitUnit = 1;
        public const int CueHitTerrain = 2;
        // Cue IDs 10..14 encode stake index 0..4 so View knows the exact 3D anchor immediately; 20 = final web lock.
        public const int CueBlinkStakeBase = 10;
        public const int CueWebLock = 20;

        static readonly int[] StarOrder = { 0, 2, 4, 1, 3 };

        public int CombatLevel { get; set; } = 2;
        public float Range { get; set; } = 760f;
        public float Speed { get; set; } = 1950f;
        public float HitRadius { get; set; } = 72f;
        public float CollisionRadius { get; set; } = 55f;
        public float HitDamageAgiMult { get; set; } = 0.30f;
        public float AnchorRadius { get; set; } = 235f;
        public float WallSearchRadius { get; set; } = 380f;
        public float BlinkInterval { get; set; } = 0.085f;
        public float FinalSnapDelay { get; set; } = 0.095f;
        public float RootDuration { get; set; } = 1.25f;
        public float StakeAgiMult { get; set; } = 0.19f;
        public float LockAgiMult { get; set; } = 1.15f;
        public float FinishLock { get; set; } = 0.08f;

        public HeiFAirVolley AirVolley { get; internal set; }

        public int ActiveProjectileId { get; private set; } = -1;
        public bool Weaving { get; private set; }
        public bool WeaveDaggerBoosted { get; private set; }
        public int TargetId { get; private set; } = -1;
        public Vector2 WebCenter { get; private set; }
        public int BlinksDone { get; private set; }
        public float NextBlinkIn { get; private set; }

        readonly Vector2[] blinkSpots = new Vector2[StakeCount];
        readonly Vector2[] anchorXY = new Vector2[StakeCount];
        readonly float[] anchorZ = new float[StakeCount];
        readonly bool[] anchorIsWall = new bool[StakeCount];

        static bool CanAirVolleyFromW(Unit caster) =>
            HeiW.Of(caster) is HeiW w
            && w.IsAirborne
            && !w.IsGroundPulling
            && !w.IsAirComboActive
            && !w.TowSpinActive
            && !w.DaggerDiveActive
            && !w.AirTDropActive
            && w.DaggerDiveCount <= 0
            && HeiTalents.HasAirVolley(caster)
            && HeiDaggerNetwork.Of(caster)?.Charges > 0;

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.WindBlade;
        public override float RangeHint => Range;
        public override float RangeHintFor(Unit caster) =>
            CanAirVolleyFromW(caster) && HeiDaggerNetwork.Of(caster) is HeiDaggerNetwork net
                ? net.EffectiveRange(caster)
                : EffectiveRange(caster);
        public override bool CanBypassCooldown(Unit caster) =>
            CanAirVolleyFromW(caster) && (AirVolley == null || AirVolley.IsReady);
        public override bool AimOnHudClick => true;

        protected internal override Ability ActiveForm(Simulation sim, Unit caster) =>
            AirVolley != null
            && HeiTalents.HasAirVolley(caster)
            && HeiW.Of(caster) is HeiW w
            && w.IsAirborne
            && !w.IsGroundPulling
                ? (Ability)AirVolley
                : this;

        public override Ability AltSlotAbility(Simulation sim, Unit caster) =>
            AirVolley != null && HeiTalents.HasAirVolley(caster) ? AirVolley : null;

        internal override bool BlocksActions(Unit caster) => Weaving;
        internal override bool HasSnapshotState => Weaving || ActiveProjectileId >= 0;

        public static HeiF FromData()
        {
            var data = HeroData.Ability(Name);
            var v = Kv1.Block(data, "AbilityValues");
            return new HeiF
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(data, "CombatLevel", 2f)),
                CastTime = Kv1.Float(v, "custom_cast_time", 0.20f),
                Cooldown = Kv1.Float(v, "custom_cooldown", 30.0f),
                Range = Math.Max(180f, Kv1.Float(v, "range", 760f)),
                Speed = Math.Max(400f, Kv1.Float(v, "speed", 1950f)),
                HitRadius = Math.Max(24f, Kv1.Float(v, "radius", 72f)),
                CollisionRadius = Math.Max(16f, Kv1.Float(v, "collision_radius", 55f)),
                HitDamageAgiMult = Math.Max(0f, Kv1.Float(v, "hit_damage_agi_mult", 0.30f)),
                AnchorRadius = Math.Max(120f, Kv1.Float(v, "anchor_radius", 235f)),
                WallSearchRadius = Math.Max(180f, Kv1.Float(v, "wall_search_radius", 380f)),
                BlinkInterval = Math.Max(0.03f, Kv1.Float(v, "blink_interval", 0.085f)),
                FinalSnapDelay = Math.Max(0.03f, Kv1.Float(v, "final_snap_delay", 0.095f)),
                RootDuration = Math.Max(0.5f, Kv1.Float(v, "root_duration", 1.25f)),
                StakeAgiMult = Math.Max(0f, Kv1.Float(v, "stake_agi_mult", 0.19f)),
                LockAgiMult = Math.Max(0f, Kv1.Float(v, "lock_agi_mult", 1.15f)),
                FinishLock = Math.Max(0f, Kv1.Float(v, "finish_lock", 0.08f)),
            };
        }

        public static HeiF Of(Unit unit) => unit?.FindAbility<HeiF>();

        public float EffectiveRange(Unit caster) =>
            HeiTalents.HasDaggerNetwork(caster) ? Range + HeiTalents.DaggerNetworkFRangeBonus : Range;
        public float EffectiveSpeed(Unit caster) =>
            HeiTalents.HasDaggerNetwork(caster) ? Speed * HeiTalents.DaggerNetworkFSpeedMultiplier : Speed;
        public float EffectiveRootDuration(Unit caster) =>
            HeiTalents.HasDaggerNetwork(caster) ? HeiTalents.DaggerNetworkFWebDuration : RootDuration;

        public float RawHitDamage(Unit caster) => (caster?.Agility ?? 0f) * HitDamageAgiMult;
        public float RawStakeDamage(Unit caster) => (caster?.Agility ?? 0f) * StakeAgiMult;
        public float RawLockDamage(Unit caster) =>
            (caster?.Agility ?? 0f) * (LockAgiMult + (HeiTalents.HasSteelThreadMastery(caster) ? HeiTalents.SteelThreadFLockBonusAgiMult : 0f));
        public float RawTotalDamage(Unit caster) =>
            RawHitDamage(caster) + RawStakeDamage(caster) * StakeCount + RawLockDamage(caster);
        public float TotalWeaveDuration => (StakeCount - 1) * BlinkInterval + FinalSnapDelay;

        public Vector2 GetAnchorXY(int index) => (uint)index < StakeCount ? anchorXY[index] : WebCenter;
        public float GetAnchorZ(int index) => (uint)index < StakeCount ? anchorZ[index] : 0f;
        public bool IsAnchorWall(int index) => (uint)index < StakeCount && anchorIsWall[index];

        public override bool CanUseInCurrentState(Simulation sim, Unit caster)
        {
            if (HeiW.Of(caster) is HeiW w && w.IsAirborne && !w.IsGroundPulling)
            {
                if (AirVolley != null && HeiTalents.HasAirVolley(caster))
                    return AirVolley.CanUseInCurrentState(sim, caster);
                return false;
            }
            return base.CanUseInCurrentState(sim, caster);
        }

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            if (HeiW.Of(caster) is HeiW w && w.IsAirborne && !w.IsGroundPulling)
            {
                if (AirVolley != null && HeiTalents.HasAirVolley(caster))
                    return AirVolley.TryInterceptCast(sim, caster, target, out handled);
                handled = false;
                return true;
            }
            handled = false;
            return false;
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) => !Weaving;

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            float mult = projectile?.Variant == VariantDaggerBoosted ? HeiTalents.DaggerConsumeDamageMultiplier : 1f;
            return sim.EstimateHitDamage(source, target, RawTotalDamage(source) * mult, magical: true);
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            if (HeiW.Of(caster) is HeiW w && w.State != HeiGrappleState.Idle)
                w.CancelActive(sim, caster);

            var aimPt = caster.CastTarget.Unit is Unit u && u.IsAlive ? u.Position : caster.CastTarget.Point;
            var dir = Simulation.SafeDirection(caster.Position, aimPt, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var aimPt = target.Unit is Unit u && u.IsAlive ? u.Position : target.Point;
            var dir = Simulation.SafeDirection(caster.Position, aimPt, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);

            float range = EffectiveRange(caster);
            float speed = EffectiveSpeed(caster);
            float duration = speed > 1e-3f ? range / speed + 0.1f : 0.45f;
            int level = EffectiveCombatLevel(caster);
            var p = ProjectileParams.Linear(HitRadius, level, destroyOnHit: true, dieWithSource: false);
            p.CollisionRadius = CollisionRadius;
            p.StopOnTerrain = !HeiTalents.HasFakeDeath(caster);
            var proj = sim.LaunchProjectile(caster, this, dir, speed, range, duration, p);
            ActiveProjectileId = proj?.Id ?? -1;
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (projectile != null && projectile.Id == ActiveProjectileId) ActiveProjectileId = -1;
            int idx = source.abilities.IndexOf(this);
            var hitPos = target != null ? target.Position : (projectile != null ? projectile.Position : source.Position);
            if (idx >= 0)
                sim.EmitEvent(source.Id, SimEventKind.AbilityCue, idx, position: hitPos, secondaryId: CueHitUnit);

            if (target == null || !sim.CanAffect(source, target, isDirect: true))
                return;

            bool boosted = projectile != null && projectile.Variant == VariantDaggerBoosted;
            if (source.IsAlive && target.Kind != UnitKind.Ward && projectile != null && !projectile.Parried
                && HeiDaggerNetwork.Of(source) is HeiDaggerNetwork net)
            {
                float hitR = MathF.Max(HitRadius, 82f);
                int guard = 0;
                while (guard++ < 32 && net.TryConsumeDaggerOnSegment(sim, source, projectile.From, hitPos, hitR, out _))
                {
                    projectile.Variant = VariantDaggerBoosted;
                    boosted = true;
                }
            }

            float preHp = target.Health;
            float rawHit = RawHitDamage(source) * (boosted ? HeiTalents.DaggerConsumeDamageMultiplier : 1f);
            float estHit = sim.EstimateHitDamage(source, target, rawHit, magical: true);
            float dealt = 0f;
            if (sim.IsAuthority && rawHit > 0f)
            {
                var prevSource = sim.activeDamageSource;
                sim.activeDamageSource = DamageSourceKind.Ability;
                try { dealt = sim.ApplyMagicalDamage(source, target, rawHit, isDirect: true); }
                finally { sim.activeDamageSource = prevSource; }
            }

            if (sim.WasHitCountered(source, target, dealt) || !sim.SurvivedHit(source, target, preHp, estHit))
                return;
            if (target.Kind == UnitKind.Ward)
                return;

            // Hei is vulnerable and needs to be able to blink to weave the steel web around the hit victim.
            if (target == source || !source.IsAlive || source.IsStunned || source.IsTeleportLocked || source.IsAnchored)
                return;
            int lvl = Simulation.BoostCombatLevel(source, CombatLevel, out int clampDelta);
            if (sim.WasHitIntercepted(source, target) || !Simulation.CanGrabEnemy(sim, source, target, lvl, clampDelta))
                return;

            BeginWeaveOnTarget(sim, source, target, projectile != null ? projectile.Direction : source.Facing, boosted);
        }

        protected internal override void OnProjectileStep(Simulation sim, Unit source, Projectile projectile, Vector2 fromPos, Vector2 toPos)
        {
            if (sim == null || source == null || !source.IsAlive || projectile == null
                || projectile.Id != ActiveProjectileId || projectile.PendingEnd != null || projectile.Parried)
                return;
            var net = HeiDaggerNetwork.Of(source);
            if (net == null) return;
            float hitR = MathF.Max(HitRadius, 82f);
            bool consumedAny = false;
            float furthestTraveledAtDagger = 0f;
            int guard = 0;
            while (guard++ < 32 && net.TryConsumeDaggerOnSegment(sim, source, fromPos, toPos, hitR, out var consumedPos))
            {
                consumedAny = true;
                float along = Vector2.Dot(consumedPos - toPos, projectile.Direction);
                float traveledAtDagger = MathF.Max(0f, projectile.Traveled + along);
                if (traveledAtDagger > furthestTraveledAtDagger)
                    furthestTraveledAtDagger = traveledAtDagger;
            }
            if (!consumedAny) return;

            projectile.Variant = VariantDaggerBoosted;
            float baseRange = EffectiveRange(source);
            float refreshedDist = furthestTraveledAtDagger + baseRange;
            if (refreshedDist > projectile.Distance)
                projectile.Distance = refreshedDist;
            float speed = projectile.Speed > 1e-3f ? projectile.Speed : EffectiveSpeed(source);
            float remDist = MathF.Max(0f, projectile.Distance - projectile.Traveled);
            float baseDur = speed > 1e-3f ? baseRange / speed + 0.1f : 0.45f;
            float minRemDur = speed > 1e-3f ? remDist / speed + 0.1f : 0.45f;
            float refreshedDur = projectile.Elapsed + MathF.Max(baseDur, minRemDur);
            if (refreshedDur > projectile.Duration)
                projectile.Duration = refreshedDur;
        }

        protected internal override bool OnProjectileTerrainHit(Simulation sim, Unit source, Projectile projectile, Vector2 hitPos, Vector2 hitNormal)
        {
            if (projectile != null && projectile.Id == ActiveProjectileId) ActiveProjectileId = -1;
            int idx = source.abilities.IndexOf(this);
            if (idx >= 0)
                sim.EmitEvent(source.Id, SimEventKind.AbilityCue, idx, position: hitPos, secondaryId: CueHitTerrain);
            return false;
        }

        protected internal override bool OnProjectileParried(Simulation sim, Unit source, Projectile projectile, Unit parrier)
        {
            if (projectile != null && projectile.Id == ActiveProjectileId) ActiveProjectileId = -1;
            return false;
        }

        protected internal override void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason)
        {
            if (projectile != null && projectile.Id == ActiveProjectileId) ActiveProjectileId = -1;
        }

        void BeginWeaveOnTarget(Simulation sim, Unit caster, Unit victim, Vector2 shotDir, bool daggerBoosted)
        {
            Vector2 center = victim.Position;
            var approachDir = Simulation.SafeDirection(caster.Position, center, shotDir, out _);
            float baseAngle = MathF.Atan2(-approachDir.Y, -approachDir.X);
            BuildAnchors(sim, center, baseAngle);

            if (sim.IsAuthority)
            {
                float rootDur = EffectiveRootDuration(caster);
                float initialDur = TotalWeaveDuration + rootDur + 0.10f;
                var trap = sim.ApplyModifier<HeiWebTrapModifier>(victim, caster, initialDur, isDirect: true);
                if (trap == null)
                    return;

                trap.TotalDuration = rootDur;
                trap.Center = center;
                trap.ActiveStakes = 0;
                trap.IsLocked = false;
                for (int i = 0; i < StakeCount; i++)
                {
                    trap.AnchorXY[i] = anchorXY[i];
                    trap.AnchorZ[i] = anchorZ[i];
                    trap.AnchorIsWall[i] = anchorIsWall[i];
                }

                if (victim.Dash is DashState vd)
                {
                    var dashAb = vd.AbilityIndex >= 0 && vd.AbilityIndex < victim.abilities.Count
                        ? victim.abilities[vd.AbilityIndex]
                        : null;
                    bool dashProtected = victim.IsComboAnchored || victim.IsComboProtected
                        || (dashAb != null && (dashAb.IsCombo || dashAb.IgnoresStunDuringDash(victim, vd) || dashAb.DeflectsClashingAttacks(victim, vd)));
                    if (!dashProtected)
                        sim.EndDash(victim, DashEnd.Interrupted);
                }
                victim.MoveTarget = null;
                victim.Knockback = null;

                if (HeiTalents.HasSteelThreadMastery(caster))
                    sim.ApplyDefense(caster, caster, level: Simulation.BoostDefenseLevel(caster, 1),
                        duration: TotalWeaveDuration + 0.05f, angle: 360f, parry: ParryKind.None, source: this);
            }

            if (HeiW.Of(caster) is HeiW w && w.State != HeiGrappleState.Idle)
                w.CancelActive(sim, caster);
            if (caster.Dash != null)
                sim.EndDash(caster, DashEnd.Interrupted);

            caster.Knockback = null;
            caster.MoveTarget = null;
            caster.AttackWardId = -1;
            caster.AttackSwingRemaining = 0f;
            caster.ClearPendingCast();
            caster.ClearPendingItem();
            caster.ClearBufferedOrders();
            caster.modifiers.RemoveAll(m => m is InvisibleModifier);
            Simulation.Face(caster, approachDir, instant: true);

            Weaving = true;
            WeaveDaggerBoosted = daggerBoosted;
            TargetId = victim.Id;
            WebCenter = center;
            BlinksDone = 0;
            NextBlinkIn = 0f;

            ExecuteNextStakeBlink(sim, caster, victim);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!Weaving)
            {
                if (caster != null && caster.IsAlive && caster.Casting == this)
                {
                    var aimPt = caster.CastTarget.Unit is Unit u && u.IsAlive ? u.Position : caster.CastTarget.Point;
                    var dir = Simulation.SafeDirection(caster.Position, aimPt, caster.Facing, out _);
                    Simulation.Face(caster, dir, instant: true);
                }
                return;
            }

            if (caster == null || !caster.IsAlive || caster.IsStunned
                || caster.IsTeleportLocked || caster.IsAnchored)
            {
                AbortWeave(sim, caster);
                return;
            }

            var victim = TargetId >= 0 ? sim.GetUnit(TargetId) : null;
            if (victim == null || !victim.IsAlive || victim.IsHiddenFromMap || !victim.IsTargetable
                || (sim.IsAuthority && HeiWebTrapModifier.Of(victim) == null))
            {
                AbortWeave(sim, caster);
                return;
            }

            NextBlinkIn -= dt;
            int guard = 0;
            while (Weaving && NextBlinkIn <= 1e-4f && guard++ < StakeCount + 2)
            {
                if (BlinksDone < StakeCount)
                {
                    ExecuteNextStakeBlink(sim, caster, victim);
                }
                else
                {
                    CompleteWebLock(sim, caster, victim);
                    break;
                }
            }
        }

        void ExecuteNextStakeBlink(Simulation sim, Unit caster, Unit victim)
        {
            int step = BlinksDone;
            BlinksDone++;
            NextBlinkIn += BlinksDone < StakeCount ? BlinkInterval : FinalSnapDelay;

            caster.Position = blinkSpots[step];
            var faceDir = Simulation.SafeDirection(caster.Position, WebCenter, caster.Facing, out _);
            Simulation.Face(caster, faceDir, instant: true);
            caster.LastTeleportTick = sim.Tick;

            if (sim.IsAuthority && victim != null && victim.IsAlive)
            {
                var trap = HeiWebTrapModifier.Of(victim);
                if (trap != null)
                    trap.ActiveStakes = Math.Max(trap.ActiveStakes, BlinksDone);

                float stakeDmg = RawStakeDamage(caster) * (WeaveDaggerBoosted ? HeiTalents.DaggerConsumeDamageMultiplier : 1f);
                if (stakeDmg > 0f && victim.IsTargetable && sim.CanAffect(caster, victim, isDirect: true))
                {
                    var prevSource = sim.activeDamageSource;
                    sim.activeDamageSource = DamageSourceKind.Ability;
                    try { sim.ApplyMagicalDamage(caster, victim, stakeDmg, isDirect: true); }
                    finally { sim.activeDamageSource = prevSource; }
                }
            }

            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: anchorXY[step], secondaryId: CueBlinkStakeBase + step);

            if (victim == null || !victim.IsAlive)
            {
                if (sim.IsAuthority && caster != null)
                    sim.RemoveDefense(caster, this);
                ClearWeave();
            }
        }

        void CompleteWebLock(Simulation sim, Unit caster, Unit victim)
        {
            Vector2 center = WebCenter;
            bool boosted = WeaveDaggerBoosted;
            if (sim.IsAuthority && caster != null)
                sim.RemoveDefense(caster, this);
            ClearWeave();

            if (FinishLock > 0f)
                caster.LockRemaining = MathF.Max(caster.LockRemaining, FinishLock);

            if (victim != null && victim.IsAlive && victim.IsTargetable)
            {
                if (sim.IsAuthority)
                {
                    var trap = HeiWebTrapModifier.Of(victim);
                    if (trap != null)
                    {
                        float rootDur = EffectiveRootDuration(caster);
                        trap.ActiveStakes = StakeCount;
                        trap.IsLocked = true;
                        trap.TotalDuration = rootDur;
                        trap.Remaining = rootDur;
                    }

                    float lockDmg = RawLockDamage(caster) * (boosted ? HeiTalents.DaggerConsumeDamageMultiplier : 1f);
                    if (lockDmg > 0f && sim.CanAffect(caster, victim, isDirect: true))
                    {
                        var prevSource = sim.activeDamageSource;
                        sim.activeDamageSource = DamageSourceKind.Ability;
                        try { sim.ApplyMagicalDamage(caster, victim, lockDmg, isDirect: true); }
                        finally { sim.activeDamageSource = prevSource; }
                    }
                }
            }

            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: center, secondaryId: CueWebLock);
        }

        void BuildAnchors(Simulation sim, Vector2 center, float baseAngle)
        {
            var nav = sim.Nav;
            bool hasNav = nav != null && nav.IsLoaded;

            for (int step = 0; step < StakeCount; step++)
            {
                float ang = baseAngle + StarOrder[step] * (MathF.PI * 2f / StakeCount);
                var dir = new Vector2(MathF.Cos(ang), MathF.Sin(ang));

                if (!hasNav)
                {
                    var pt = center + dir * AnchorRadius;
                    anchorXY[step] = pt;
                    anchorZ[step] = 16f;
                    anchorIsWall[step] = false;
                    blinkSpots[step] = pt;
                    continue;
                }

                // 1) Prefer a real nearby building/wall surface along this ray for elevated 3D wall daggers.
                var wallProbe = center + dir * WallSearchRadius;
                if (!nav.TraceSegment(center, wallProbe, out var wallHit))
                {
                    float hitDist = Vector2.Distance(center, wallHit);
                    if (hitDist >= 85f)
                    {
                        float gZ = nav.GroundHeight(wallHit.X, wallHit.Y);
                        anchorXY[step] = wallHit + dir * 20f;
                        anchorZ[step] = gZ + 175f + ((step * 47) % 90);
                        anchorIsWall[step] = true;
                        float inset = MathF.Min(36f, hitDist * 0.25f);
                        var spot = wallHit - dir * inset;
                        blinkSpots[step] = nav.TraceSegment(center, spot, out var clampedSpot) ? spot : clampedSpot;
                        continue;
                    }
                }

                // 2) Otherwise check for a nearby intact street pole/prop along the ray (using live DynamicProp positions).
                if (TryFindRayProp(sim, nav, center, dir, 110f, WallSearchRadius, 95f, out var propPos, out var propGroundZ, out var propHeight))
                {
                    anchorXY[step] = propPos;
                    anchorZ[step] = propGroundZ + Math.Clamp(propHeight * 0.65f, 155f, 250f);
                    anchorIsWall[step] = true;
                    var toCenter = Simulation.SafeDirection(propPos, center, -dir, out double propDist);
                    var spot = propPos + toCenter * MathF.Min(56f, (float)propDist * 0.35f);
                    blinkSpots[step] = nav.TraceSegment(center, spot, out var clampedSpot) ? spot : clampedSpot;
                    continue;
                }

                // 3) Open street: drive the dagger straight into the asphalt around the victim.
                var groundTarget = center + dir * AnchorRadius;
                var stakePos = nav.TraceSegment(center, groundTarget, out var clampedGround) ? groundTarget : clampedGround;
                anchorXY[step] = stakePos;
                anchorZ[step] = nav.GroundHeight(stakePos.X, stakePos.Y) + 16f;
                anchorIsWall[step] = false;
                blinkSpots[step] = stakePos;
            }
        }

        static bool TryFindRayProp(
            Simulation sim,
            MapNavGrid nav,
            Vector2 origin,
            Vector2 dir,
            float minAlong,
            float maxAlong,
            float maxLateral,
            out Vector2 bestPos,
            out float bestGroundZ,
            out float bestHeight)
        {
            bestPos = default;
            bestGroundZ = 0f;
            bestHeight = 0f;
            bool found = false;
            float bestScore = float.PositiveInfinity;

            var dynProps = sim?.DynamicProps;
            if (dynProps != null)
            {
                for (int i = 0; i < dynProps.Count; i++)
                {
                    var dp = dynProps[i];
                    if (dp.State != DynamicPropState.Resting) continue;
                    var rel = dp.Position - origin;
                    float along = Vector2.Dot(rel, dir);
                    if (along < minAlong || along > maxAlong) continue;
                    float lat = MathF.Abs(rel.X * dir.Y - rel.Y * dir.X);
                    if (lat > maxLateral) continue;
                    float score = lat * 2.2f + MathF.Abs(along - 245f);
                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestPos = dp.Position;
                        bestGroundZ = nav.GroundHeight(dp.Position.X, dp.Position.Y);
                        bestHeight = MapPropDef.DefaultHeight(dp.Kind);
                        found = true;
                    }
                }
            }

            if (nav.PropCount > 0)
            {
                float x0 = origin.X + dir.X * minAlong, x1 = origin.X + dir.X * maxAlong;
                float y0 = origin.Y + dir.Y * minAlong, y1 = origin.Y + dir.Y * maxAlong;
                float padX = MathF.Abs(dir.Y) * maxLateral;
                float padY = MathF.Abs(dir.X) * maxLateral;
                float minX = MathF.Min(x0, x1) - padX;
                float maxX = MathF.Max(x0, x1) + padX;
                float minY = MathF.Min(y0, y1) - padY;
                float maxY = MathF.Max(y0, y1) + padY;

                bool allowClutter = sim == null || sim.HasInteractivePropBatter();
                int bestStaticIndex = found ? -1 : int.MaxValue;
                var props = nav.Props;
                foreach (int i in nav.QueryPropsInBounds(minX, minY, maxX, maxY))
                {
                    var p = props[i];
                    var rel = p.Position - origin;
                    float along = Vector2.Dot(rel, dir);
                    if (along < minAlong || along > maxAlong) continue;
                    float lat = MathF.Abs(rel.X * dir.Y - rel.Y * dir.X);
                    if (lat > maxLateral) continue;
                    float score = lat * 2.2f + MathF.Abs(along - 245f);
                    if (score > bestScore || (score == bestScore && i >= bestStaticIndex)) continue;
                    if (MapPropDef.IsProceduralClutterKind(p.Kind) && !allowClutter) continue;
                    if (sim != null && sim.FindDynamicProp(p.Id) != null) continue;
                    bestScore = score;
                    bestStaticIndex = i;
                    bestPos = p.Position;
                    bestGroundZ = p.GroundZ;
                    bestHeight = p.Height;
                    found = true;
                }
            }
            return found;
        }

        internal void AbortWeaveIfTargeting(Simulation sim, int victimId)
        {
            if (Weaving && TargetId == victimId)
                AbortWeave(sim);
        }

        void AbortWeave(Simulation sim, Unit caster = null)
        {
            if (sim != null && sim.IsAuthority)
            {
                if (caster != null)
                {
                    sim.RemoveDefense(caster, this);
                }
                else if (Weaving)
                {
                    var trapCaster = TargetId >= 0 ? HeiWebTrapModifier.Of(sim.GetUnit(TargetId))?.Caster : null;
                    if (trapCaster != null)
                    {
                        sim.RemoveDefense(trapCaster, this);
                    }
                    else
                    {
                        for (int i = 0; i < sim.Units.Count; i++)
                        {
                            var u = sim.Units[i];
                            if (u.abilities.IndexOf(this) >= 0)
                            {
                                sim.RemoveDefense(u, this);
                                break;
                            }
                        }
                    }
                }
                if (Weaving && TargetId >= 0)
                {
                    var victim = sim.GetUnit(TargetId);
                    var trap = HeiWebTrapModifier.Of(victim);
                    if (trap != null && !trap.IsLocked)
                        victim.modifiers.Remove(trap);
                }
            }
            ClearWeave();
        }

        void ClearWeave()
        {
            Weaving = false;
            WeaveDaggerBoosted = false;
            TargetId = -1;
            WebCenter = default;
            BlinksDone = 0;
            NextBlinkIn = 0f;
        }

        void ClearAll()
        {
            ActiveProjectileId = -1;
            ClearWeave();
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (Weaving) AbortWeave(sim, caster);
        }

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (displaced == null || source == this) return;
            if (Weaving && TargetId == displaced.Id)
                AbortWeave(sim, owner);
            if (sim != null && sim.IsAuthority)
            {
                for (int i = displaced.modifiers.Count - 1; i >= 0; i--)
                    if (displaced.modifiers[i] is HeiWebTrapModifier trap && trap.Caster == owner)
                        displaced.modifiers.RemoveAt(i);
            }
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            if (Weaving) AbortWeave(sim, caster);
        }

        internal override void CancelActive(Simulation sim, Unit caster) => AbortWeave(sim, caster);

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            AbortWeave(sim, caster);
            ActiveProjectileId = -1;
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(ActiveProjectileId);
            w.Write(Weaving);
            if (!Weaving) return;
            w.Write(WeaveDaggerBoosted);
            w.Write(TargetId);
            w.Write(WebCenter.X);
            w.Write(WebCenter.Y);
            w.Write((byte)Math.Clamp(BlinksDone, 0, StakeCount));
            w.Write(NextBlinkIn);
            for (int i = 0; i < StakeCount; i++)
            {
                w.Write(blinkSpots[i].X);
                w.Write(blinkSpots[i].Y);
                w.Write(anchorXY[i].X);
                w.Write(anchorXY[i].Y);
                w.Write(anchorZ[i]);
                w.Write(anchorIsWall[i]);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            ActiveProjectileId = r.ReadInt32();
            Weaving = r.ReadBoolean();
            if (ActiveProjectileId < -1)
                throw new InvalidDataException("Bad HeiF projectile snapshot state.");
            if (!Weaving)
            {
                ClearWeave();
                return;
            }
            WeaveDaggerBoosted = r.ReadBoolean();
            TargetId = r.ReadInt32();
            WebCenter = new Vector2(r.ReadSingle(), r.ReadSingle());
            BlinksDone = r.ReadByte();
            NextBlinkIn = r.ReadSingle();
            if (TargetId < -1 || !Simulation.IsFinite(WebCenter)
                || BlinksDone > StakeCount || !(NextBlinkIn >= -1f && NextBlinkIn <= 10f))
                throw new InvalidDataException("Bad HeiF snapshot state.");

            for (int i = 0; i < StakeCount; i++)
            {
                blinkSpots[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                anchorXY[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                anchorZ[i] = r.ReadSingle();
                anchorIsWall[i] = r.ReadBoolean();
                if (!Simulation.IsFinite(blinkSpots[i]) || !Simulation.IsFinite(anchorXY[i])
                    || !float.IsFinite(anchorZ[i]) || anchorZ[i] < -2000f || anchorZ[i] > 10000f)
                    throw new InvalidDataException("Bad HeiF snapshot anchor.");
            }
        }

        internal override void ResetSnapshotState() => ClearAll();
    }

    /// <summary>
    /// Separate airborne W + F skill unlocked by Yellow 3 (<see cref="HeiTalents.AirVolley"/>):
    /// drops all remaining electric daggers into a ring around the cursor, then teleports Hei above the center for
    /// an empowered LVL 2 electric SS slam. Carries its own independent cooldown separate from ground <see cref="HeiF"/>.
    /// </summary>
    public sealed class HeiFAirVolley : Ability
    {
        public const string Name = "hei_f_air_volley";

        public HeiF Primary { get; internal set; }

        public override int BaseCombatLevel => HeiTalents.DaggerVolleySlamCombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, BaseCombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override bool AimOnHudClick => true;
        internal override bool IsHiddenSlot(Unit caster) => true;

        public override float RangeHint => HeiTalents.DaggerThrowRange;
        public override float RangeHintFor(Unit caster) =>
            HeiDaggerNetwork.Of(caster) is HeiDaggerNetwork net ? net.EffectiveRange(caster) : RangeHint;

        public override Ability AltSlotAbility(Simulation sim, Unit caster) => Primary;

        public static HeiFAirVolley FromData()
        {
            var data = HeroData.Ability(Name);
            var v = Kv1.Block(data, "AbilityValues");
            return new HeiFAirVolley
            {
                CastTime = Math.Max(0f, Kv1.Float(v, "custom_cast_time", 0f)),
                Cooldown = Math.Max(0f, Kv1.Float(v, "custom_cooldown", HeiTalents.DaggerVolleyCooldown)),
            };
        }

        public static HeiFAirVolley Of(Unit unit) => unit?.FindAbility<HeiFAirVolley>();

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            IsReady
            && (Primary == null || !Primary.Weaving)
            && HeiW.Of(caster) is HeiW w
            && w.CanStartDaggerVolleyDive(sim, caster);

        public override bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            sim != null && caster != null && caster.IsAlive
            && !caster.IsSilenced && !caster.HasModifierActionBlocker
            && CanCast(sim, caster);

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            if (sim != null && caster != null && IsReady
                && (Primary == null || !Primary.Weaving)
                && !caster.IsSilenced && !caster.HasModifierActionBlocker
                && HeiW.Of(caster) is HeiW w && w.CanStartDaggerVolleyDive(sim, caster))
            {
                var aimPt = target.Unit is Unit u && u.IsAlive ? u.Position : target.Point;
                handled = w.TryStartDaggerVolleyDive(sim, caster, aimPt);
                if (handled)
                    CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
                return true;
            }
            handled = false;
            return true;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }
    }
}
