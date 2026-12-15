using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Spatial containment aura maintained by <see cref="RinBoundedField"/> on enemy heroes and active Masters
    /// inside the crystal barrier: slows movement, prevents walking out through intact wall sections, and (when
    /// upgraded) reveals through fog and invisibility with True Sight. Teleports and blinks remain allowed.
    /// </summary>
    public sealed class RinFieldLockModifier : Modifier
    {
        public float MoveSlowPercent { get; internal set; } = 15f;
        public bool RevealsTrueSight { get; internal set; }
        public sbyte ViewerTeam { get; internal set; } = -1;
        public float TotalDuration { get; internal set; } = 3.5f;

        public override float MoveSpeedPercent => -MoveSlowPercent;
        public override bool RevealsParentWithTrueSightToTeam(int viewerTeam) =>
            RevealsTrueSight && ViewerTeam >= 0 && viewerTeam == ViewerTeam;
        public override bool RevealsParentThroughFogToTeam(int viewerTeam) =>
            RevealsTrueSight && ViewerTeam >= 0 && viewerTeam == ViewerTeam;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;
        internal override bool RemovedOnCasterLoadoutChange => true;

        public static RinFieldLockModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
            {
                if (unit.modifiers[i] is RinFieldLockModifier m && (caster == null || m.Caster == caster))
                    return m;
            }
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(MoveSlowPercent);
            w.Write(RevealsTrueSight);
            w.Write(ViewerTeam);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            MoveSlowPercent = r.ReadSingle();
            RevealsTrueSight = r.ReadBoolean();
            ViewerTeam = r.ReadSByte();
            TotalDuration = r.ReadSingle();
            if (!(MoveSlowPercent >= 0f && MoveSlowPercent <= 100f) || float.IsNaN(MoveSlowPercent)
                || ViewerTeam < -1 || ViewerTeam > 1
                || !(TotalDuration >= 0f && TotalDuration <= 60f) || float.IsNaN(TotalDuration))
                throw new InvalidDataException("Bad Rin field lock modifier.");
        }
    }

    /// <summary>
    /// Rin F: Tohsaka's Bounded Field (player_support_rin_master_ability) — deploys a crystal anti-mobility cage
    /// at the aimed point after a 0.45 s cast. Enemies inside cannot walk out through intact walls and are slowed
    /// (teleports and blinks can still escape); enemy dashes crossing intact perimeter up to LVL 2 (LVL 3 upgraded)
    /// detonate a gem barrier for magical damage, stun, and recoil; superior-LVL dashes or projectiles shatter a
    /// 45° wall section. Upgraded field lasts longer, reveals invisible/fogged enemies inside with True Sight, and
    /// destroys incoming exterior enemy projectiles up to LVL 2 on intact wall sections.
    /// </summary>
    public sealed class RinBoundedField : MasterCastAbility, ISpatialBarrierAbility
    {
        public const string Name = "player_support_rin_master_ability";
        public const float ManifestBackOffset = 180f;
        public const float ContainmentMargin = 12f;
        public const float RimBounceOffset = 28f;

        public const int CueCastStart = 1;
        public const int CueFieldDeploy = 2;
        public const int CueBoundaryBlast = 3;
        public const int CueBoundaryBreak = 4;
        public const int CueProjectileBlocked = 5;

        public int CombatLevel { get; set; } = 2;
        public int UpgradedCombatLevel { get; set; } = 3;
        public int UpgradedProjectileBlockLevel { get; set; } = 2;
        public float LingerDuration { get; set; } = 0.4f;
        public float UpgradedCooldown { get; set; } = 60f;
        public float CastRange { get; set; } = 675f;
        public float FieldRadius { get; set; } = 360f;
        public float Duration { get; set; } = 3.5f;
        public float UpgradedDuration { get; set; } = 4.5f;
        public float MoveSlowPct { get; set; } = 15f;
        public float UpgradedMoveSlowPct { get; set; } = 20f;
        public float BoundaryIntMultiplier { get; set; } = 2.5f;
        public float UpgradedBoundaryIntMultiplier { get; set; } = 3.5f;
        public float BoundaryStunDuration { get; set; } = 0.7f;
        public float BoundaryKnockbackDistance { get; set; } = 150f;
        public float BoundaryKnockbackDuration { get; set; } = 0.18f;

        /// <summary>Number of angular wall panels aligned with BaseZoneBarrier's 16 vertical ribs.</summary>
        public const int BreachSectorCount = 16;

        /// <summary>Adjacent panels shattered per superior-LVL breach (2 × 22.5° = 45°, ~334 u opening).</summary>
        public const int BreachSpanSectors = 2;

        public Vector2 AimCenter { get; private set; }
        public bool FieldActive { get; private set; }
        public Vector2 FieldCenter { get; private set; }
        public float FieldRemaining { get; private set; }
        public float FieldTotalDuration { get; private set; }
        public bool FieldUpgraded { get; private set; }
        /// <summary>16-bit bitmask of shattered angular wall panels; sector k spans [k·2π/16, (k+1)·2π/16).</summary>
        public ushort BreachedSectors { get; private set; }

        public int ActiveFieldLevel => FieldUpgraded ? UpgradedCombatLevel : CombatLevel;
        public float ActiveSlowPct => FieldUpgraded ? UpgradedMoveSlowPct : MoveSlowPct;
        public float ActiveBoundaryIntMult => FieldUpgraded ? UpgradedBoundaryIntMultiplier : BoundaryIntMultiplier;

        public override bool RequiresHeroUnstunned => true;
        public override bool AimOnHudClick => true;
        public override bool CenterRangeOnOwnerHero => true;
        public override bool AllowsPointTarget(Unit caster) => true;
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) =>
            caster != null && caster.MasterUpgraded ? UpgradedCombatLevel : CombatLevel;
        public override float EffectiveCooldown(Unit master)
        {
            float cd = master != null && master.MasterUpgraded ? UpgradedCooldown : Cooldown;
            return master != null ? cd * master.CooldownMultiplier : cd;
        }
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => CastRange;
        public override float AreaHint => FieldRadius;

        public override Vector2 ClampAreaCenter(Simulation sim, Unit caster, Vector2 point)
        {
            var hero = sim?.GetMasterTargetHero(caster);
            var anchorUnit = hero ?? caster;
            if (anchorUnit == null) return point;
            var clamped = MasterCore.ClampTeleportLocation(anchorUnit, point, CastRange);
            if (sim != null)
            {
                sim.GetArenaBounds(anchorUnit.Position, out var min, out var max);
                clamped = new Vector2(Math.Clamp(clamped.X, min.X, max.X), Math.Clamp(clamped.Y, min.Y, max.Y));
            }
            return clamped;
        }

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (FieldActive && FieldTotalDuration > 0f && FieldRemaining > 0f)
            {
                remainingSeconds = FieldRemaining;
                return Math.Clamp(FieldRemaining / FieldTotalDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return 0f;
        }

        public static RinBoundedField FromData()
        {
            float Val(string key, float fallback) =>
                HeroData.HasAbility(Name)
                    ? Kv1.Float(Kv1.Block(HeroData.Ability(Name), "AbilityValues"), key, fallback)
                    : fallback;

            var kv = HeroData.HasAbility(Name) ? HeroData.Ability(Name) : null;
            return new RinBoundedField
            {
                CombatLevel = kv != null ? (int)Kv1.Float(kv, "CombatLevel", 2f) : 2,
                CastTime = Val("custom_cast_time", 0.45f),
                LingerDuration = Val("linger_duration", 0.4f),
                Cooldown = Val("custom_cooldown", 70f),
                UpgradedCooldown = Val("upgraded_cooldown", 60f),
                CastRange = Val("cast_range", 675f),
                FieldRadius = Val("field_radius", 360f),
                Duration = Val("duration", 3.5f),
                UpgradedDuration = Val("upgraded_duration", 4.5f),
                UpgradedCombatLevel = (int)Val("upgraded_combat_level", 3f),
                UpgradedProjectileBlockLevel = (int)Val("upgraded_projectile_block_level", 2f),
                MoveSlowPct = Val("move_slow_pct", 15f),
                UpgradedMoveSlowPct = Val("upgraded_move_slow_pct", 20f),
                BoundaryIntMultiplier = Val("boundary_int_multiplier", 2.5f),
                UpgradedBoundaryIntMultiplier = Val("upgraded_boundary_int_multiplier", 3.5f),
                BoundaryStunDuration = Val("boundary_stun_duration", 0.7f),
                BoundaryKnockbackDistance = Val("boundary_knockback_distance", 150f),
                BoundaryKnockbackDuration = Val("boundary_knockback_duration", 0.18f),
            };
        }

        public static RinBoundedField Of(Unit master)
        {
            if (master != null)
                for (int i = 0; i < master.Abilities.Count; i++)
                    if (master.Abilities[i] is RinBoundedField f) return f;
            return null;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            base.OnCastStart(sim, caster);
            var hero = sim.GetMasterTargetHero(caster);
            if (hero == null || !hero.IsAlive) return;

            AimCenter = ClampAreaCenter(sim, caster, caster.CastTarget.Point);
            var aimDir = MasterCore.SafeDirection(hero.Position, AimCenter, MasterCore.SafeForward(hero));
            var spawnPos = sim.ClampBlink(hero.Position, hero.Position - aimDir * ManifestBackOffset);
            MasterCore.Manifest(sim, caster, CastTime + LingerDuration, spawnPos);
            Simulation.Face(caster, aimDir, instant: true);
            caster.MasterCastFacingLocked = true;

            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this), position: AimCenter, secondaryId: CueCastStart);
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            if (caster != null) caster.MasterCastFacingLocked = false;
            base.OnCastInterrupted(sim, caster);
        }

        internal override void CancelActive(Simulation sim, Unit owner)
        {
            if (owner != null) owner.MasterCastFacingLocked = false;
            ClearField(sim, owner);
        }

        internal override void OnRoundStarted(Simulation sim, Unit owner) => ClearField(sim, owner);

        internal override void StepAbility(Simulation sim, Unit master, float masterDt, float heroDt)
        {
            if (master.Casting != this) return;
            var hero = sim.GetMasterTargetHero(master);
            if (hero == null || !hero.IsAlive)
                sim.CancelCast(master, startCooldown: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            caster.MasterCastFacingLocked = false;
            StartMasterCooldown(sim, caster, CastTime);

            var hero = sim.GetMasterTargetHero(caster);
            if (hero == null || !hero.IsAlive)
            {
                MasterCore.ReturnWhenFree(caster);
                return;
            }

            FieldActive = true;
            FieldCenter = AimCenter;
            FieldUpgraded = caster.MasterUpgraded;
            FieldTotalDuration = FieldUpgraded ? UpgradedDuration : Duration;
            FieldRemaining = FieldTotalDuration;
            BreachedSectors = 0;

            SyncFieldModifiers(sim, caster, clampInside: false);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this), position: FieldCenter, secondaryId: CueFieldDeploy);
        }

        internal override void StepAlways(Simulation sim, Unit owner)
        {
            if (!FieldActive) return;
            var hero = sim.GetMasterTargetHero(owner);
            float dt = Simulation.TickDt * (hero != null && hero.IsAlive ? hero.TimeScale : owner.TimeScale);
            FieldRemaining -= dt;
            if (FieldRemaining <= Simulation.Epsilon)
                ClearField(sim, owner);
        }

        void ISpatialBarrierAbility.ResolveSpatialBarrier(Simulation sim, Unit owner)
        {
            if (!FieldActive || owner == null) return;
            var hero = sim.GetMasterTargetHero(owner);
            var attackerRef = hero ?? owner;
            int abilityIdx = owner.abilities.IndexOf(this);
            float r = FieldRadius;
            float rSq = r * r;
            float exitThresholdSq = MathF.Max(0f, r - 8f) * MathF.Max(0f, r - 8f);

            // 1. Intercept enemy dashes crossing the crystal perimeter (both escaping outward and diving inward).
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!enemy.IsAlive || enemy.Team == owner.Team) continue;
                if (enemy.Kind != UnitKind.Hero && enemy.Kind != UnitKind.Master) continue;
                if (enemy.Kind == UnitKind.Master && enemy.MasterState != MasterState.Active) continue;
                if (enemy.IsHiddenFromMap || enemy.IsHiddenByItem) continue;

                var dash = enemy.Dash;
                if (dash == null || dash.PendingEnd != null) continue;

                var existingLock = RinFieldLockModifier.Of(enemy, owner);
                bool wasInside = existingLock != null || Vector2.DistanceSquared(dash.From, FieldCenter) <= rSq;
                float endDistSq = Vector2.DistanceSquared(enemy.Position, FieldCenter);

                if (wasInside && endDistSq > exitThresholdSq)
                {
                    // Escaping outward across the perimeter.
                    var outDir = MasterCore.SafeDirection(FieldCenter, enemy.Position, MasterCore.SafeDirection(dash.From, enemy.Position, Vector2.UnitX));
                    var rimPos = TryIntersectSegmentCircleExit(dash.From, enemy.Position, FieldCenter, r, out var hit)
                        ? hit
                        : FieldCenter + outDir * r;

                    if (IsPointOnRimBreached(rimPos))
                    {
                        if (existingLock != null) enemy.modifiers.Remove(existingLock);
                    }
                    else
                    {
                        int effDashLvl = EffectiveDashLevel(enemy, attackerRef, dash);
                        if (enemy.IsComboProtected || effDashLvl > ActiveFieldLevel)
                        {
                            BreachAtRim(rimPos);
                            if (existingLock != null) enemy.modifiers.Remove(existingLock);
                            sim.EmitEvent(enemy.Id, SimEventKind.DefensePierced, position: rimPos);
                            sim.EmitEvent(owner.Id, SimEventKind.AbilityCue, abilityIdx, position: rimPos, secondaryId: CueBoundaryBreak);
                        }
                        else
                        {
                            var safeAnchor = Vector2.DistanceSquared(dash.From, FieldCenter) <= r * r ? dash.From : FieldCenter;
                            var safeInside = sim.ClampBlink(safeAnchor, FieldCenter + outDir * MathF.Max(0f, r - RimBounceOffset));
                            enemy.Position = safeInside;
                            sim.EndDash(enemy, DashEnd.Collide);
                            if (effDashLvl == ActiveFieldLevel)
                                sim.EmitEvent(enemy.Id, SimEventKind.AttackClash, position: rimPos);
                            sim.EmitEvent(owner.Id, SimEventKind.AbilityCue, abilityIdx, position: rimPos, secondaryId: CueBoundaryBlast);
                            ApplyBoundaryDetonation(sim, owner, hero, enemy, knockDir: -outDir);
                        }
                    }
                }
                else if (!wasInside && TryIntersectSegmentCircleEntry(dash.From, enemy.Position, FieldCenter, r, out var entryRimPos))
                {
                    // Diving inward from outside across the perimeter.
                    if (!IsPointOnRimBreached(entryRimPos))
                    {
                        int effDashLvl = EffectiveDashLevel(enemy, attackerRef, dash);
                        if (enemy.IsComboProtected || effDashLvl > ActiveFieldLevel)
                        {
                            BreachAtRim(entryRimPos);
                            sim.EmitEvent(enemy.Id, SimEventKind.DefensePierced, position: entryRimPos);
                            sim.EmitEvent(owner.Id, SimEventKind.AbilityCue, abilityIdx, position: entryRimPos, secondaryId: CueBoundaryBreak);
                        }
                        else
                        {
                            var outDir = MasterCore.SafeDirection(FieldCenter, entryRimPos, MasterCore.SafeDirection(FieldCenter, dash.From, Vector2.UnitX));
                            var safeOutside = sim.ClampBlink(dash.From, FieldCenter + outDir * (r + RimBounceOffset));
                            enemy.Position = safeOutside;
                            sim.EndDash(enemy, DashEnd.Collide);
                            if (effDashLvl == ActiveFieldLevel)
                                sim.EmitEvent(enemy.Id, SimEventKind.AttackClash, position: entryRimPos);
                            sim.EmitEvent(owner.Id, SimEventKind.AbilityCue, abilityIdx, position: entryRimPos, secondaryId: CueBoundaryBlast);
                            ApplyBoundaryDetonation(sim, owner, hero, enemy, knockDir: outDir);
                        }
                    }
                }
            }

            // 2. Enemy projectiles crossing the rim:
            //    - Superior-LVL projectiles (> ActiveFieldLevel) shatter that section of the barrier (inward or outward).
            //    - Upgraded field destroys incoming exterior enemy projectiles <= UpgradedProjectileBlockLevel on intact sections.
            for (int i = 0; i < sim.Projectiles.Count; i++)
            {
                var p = sim.Projectiles[i];
                if (p.PendingEnd != null || p.Team == owner.Team) continue;
                if (!p.Params.HitUnits || !p.Params.CollideWithAttacks || p.Params.Level <= 0) continue;

                float fromDistSq = Vector2.DistanceSquared(p.From, FieldCenter);
                bool fromOutside = fromDistSq > rSq;
                Vector2 rimHit;
                if (fromOutside)
                {
                    float hitR = r + MathF.Min(24f, p.Params.Radius * 0.35f);
                    if (fromDistSq <= hitR * hitR)
                    {
                        // Spawned just outside the crystal rim within projectile radius: interact only if travelling inward.
                        if (Vector2.Dot(p.Position - p.From, FieldCenter - p.From) <= 0f) continue;
                        rimHit = FieldCenter + MasterCore.SafeDirection(FieldCenter, p.From, Vector2.UnitX) * r;
                    }
                    else if (!TryIntersectSegmentCircleEntry(p.From, p.Position, FieldCenter, hitR, out rimHit))
                    {
                        continue;
                    }
                }
                else
                {
                    if (!TryIntersectSegmentCircleExit(p.From, p.Position, FieldCenter, r, out rimHit))
                        continue;
                }

                if (IsPointOnRimBreached(rimHit)) continue;

                var source = sim.GetUnit(p.SourceId);
                var attacker = sim.EffectiveProjectileAttacker(p, source);
                int effProjLvl = Simulation.BoostLevelAgainst(attacker, attackerRef, p.Params.Level, 0,
                    minLevel: 1, isItem: p.SourceItem != ItemId.None);

                if (effProjLvl > ActiveFieldLevel)
                {
                    BreachAtRim(rimHit);
                    sim.EmitEvent(p.SourceId >= 0 ? p.SourceId : owner.Id, SimEventKind.DefensePierced, position: rimHit);
                    sim.EmitEvent(owner.Id, SimEventKind.AbilityCue, abilityIdx, position: rimHit, secondaryId: CueBoundaryBreak);
                    continue;
                }

                if (!FieldUpgraded || !fromOutside || p.Params.BypassInvulnerability) continue;
                if (effProjLvl > UpgradedProjectileBlockLevel) continue;

                p.Position = rimHit;
                p.PendingEnd = ProjectileEnd.Blocked;
                sim.EmitEvent(owner.Id, SimEventKind.AttackClash, position: rimHit);
                sim.EmitEvent(owner.Id, SimEventKind.AbilityCue, abilityIdx, position: rimHit, secondaryId: CueProjectileBlocked);
            }
        }

        internal override void FollowAfterDashes(Simulation sim, Unit owner)
        {
            if (!FieldActive) return;
            SyncFieldModifiers(sim, owner, clampInside: true);
        }

        void SyncFieldModifiers(Simulation sim, Unit owner, bool clampInside)
        {
            if (sim == null || owner == null) return;
            float r = FieldRadius;
            float rSq = r * r;
            float maxWalkR = MathF.Max(0f, r - ContainmentMargin);
            float maxWalkRSq = maxWalkR * maxWalkR;

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.Team == owner.Team) continue;
                if (u.Kind != UnitKind.Hero && u.Kind != UnitKind.Master) continue;

                var existing = RinFieldLockModifier.Of(u, owner);
                bool eligible = u.IsAlive && u.IsTargetable && !u.IsHiddenByItem && !u.IsComboProtected
                    && (u.Kind != UnitKind.Master || u.MasterState == MasterState.Active);

                if (!eligible)
                {
                    if (existing != null) u.modifiers.Remove(existing);
                    continue;
                }

                float distSq = Vector2.DistanceSquared(u.Position, FieldCenter);
                bool teleportedOut = (u.LastTeleportTick >= 0 && (u.LastTeleportTick == sim.Tick || u.LastTeleportTick == sim.Tick - 1))
                    || (u.LastBlinkTick >= 0 && (u.LastBlinkTick == sim.Tick || u.LastBlinkTick == sim.Tick - 1));
                if (clampInside && existing != null && !teleportedOut && u.Dash == null && distSq > maxWalkRSq)
                {
                    var outDir = MasterCore.SafeDirection(FieldCenter, u.Position, Vector2.UnitX);
                    if (!IsDirectionBreached(outDir))
                    {
                        var clamped = FieldCenter + outDir * maxWalkR;
                        var prevPos = PreviousPosition(sim, u);
                        var anchor = Vector2.DistanceSquared(prevPos, FieldCenter) <= rSq ? prevPos : FieldCenter;
                        u.Position = sim.ClampBlink(anchor, clamped);
                        if (u.Knockback is KnockbackState kb && Vector2.DistanceSquared(kb.End, FieldCenter) > maxWalkRSq)
                            u.Knockback = null;
                        distSq = Vector2.DistanceSquared(u.Position, FieldCenter);
                    }
                }

                if (distSq <= rSq)
                {
                    if (sim.IsAuthority)
                    {
                        var mod = existing ?? sim.ApplyModifier<RinFieldLockModifier>(u, owner, FieldRemaining);
                        if (mod != null)
                        {
                            mod.Remaining = MathF.Max(Simulation.TickDt * 2f, FieldRemaining);
                            mod.TotalDuration = FieldTotalDuration;
                            mod.MoveSlowPercent = ActiveSlowPct;
                            mod.RevealsTrueSight = FieldUpgraded;
                            mod.ViewerTeam = (sbyte)owner.Team;
                        }
                    }
                }
                else if (existing != null)
                {
                    u.modifiers.Remove(existing);
                }
            }
        }

        void ApplyBoundaryDetonation(Simulation sim, Unit owner, Unit hero, Unit enemy, Vector2 knockDir)
        {
            if (!sim.IsAuthority || enemy == null || !enemy.IsAlive) return;
            var attackerHero = hero ?? owner;
            float dmg = (hero != null ? hero.Intelligence : 0f) * ActiveBoundaryIntMult;
            var prevSource = sim.activeDamageSource;
            sim.activeDamageSource = DamageSourceKind.Master;
            try
            {
                if (dmg > 0f) sim.ApplyMagicalDamage(attackerHero, enemy, dmg);
            }
            finally { sim.activeDamageSource = prevSource; }

            if (!enemy.IsAlive || !enemy.IsTargetable || enemy.IsComboProtected) return;
            sim.ApplyModifier<StunModifier>(enemy, attackerHero, BoundaryStunDuration);
            sim.ApplyKnockback(enemy, attackerHero, knockDir, BoundaryKnockbackDistance, BoundaryKnockbackDuration);
        }

        public static int DirectionToSector(Vector2 dir)
        {
            float ang = MathF.Atan2(dir.Y, dir.X);
            if (ang < 0f) ang += MathF.PI * 2f;
            int sector = (int)MathF.Floor(ang * (BreachSectorCount / (MathF.PI * 2f)));
            return sector & (BreachSectorCount - 1);
        }

        public bool IsDirectionBreached(Vector2 dir) =>
            BreachedSectors != 0 && (BreachedSectors & (1 << DirectionToSector(dir))) != 0;

        public bool IsPointOnRimBreached(Vector2 rimPos) =>
            IsDirectionBreached(rimPos - FieldCenter);

        bool BreachAtRim(Vector2 rimPos)
        {
            var dir = rimPos - FieldCenter;
            if (dir.LengthSquared() <= 1e-6f) dir = Vector2.UnitX;
            float ang = MathF.Atan2(dir.Y, dir.X);
            if (ang < 0f) ang += MathF.PI * 2f;
            // Snap symmetrically onto the nearest vertical rib so the 2-sector (45°) gap straddles the impact point.
            int nearestRib = ((int)MathF.Floor(ang * (BreachSectorCount / (MathF.PI * 2f)) + 0.5f)) & (BreachSectorCount - 1);
            int leftSec = (nearestRib + BreachSectorCount - 1) & (BreachSectorCount - 1);
            ushort addMask = (ushort)((1 << leftSec) | (1 << nearestRib));
            ushort prev = BreachedSectors;
            BreachedSectors = (ushort)(prev | addMask);
            return BreachedSectors != prev;
        }

        void ClearField(Simulation sim, Unit owner)
        {
            FieldActive = false;
            FieldRemaining = 0f;
            FieldTotalDuration = 0f;
            FieldUpgraded = false;
            BreachedSectors = 0;
            if (sim == null || owner == null) return;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                for (int m = u.modifiers.Count - 1; m >= 0; m--)
                    if (u.modifiers[m] is RinFieldLockModifier lockMod && lockMod.Caster == owner)
                        u.modifiers.RemoveAt(m);
            }
        }

        static int EffectiveDashLevel(Unit dasher, Unit opponent, DashState dash) =>
            dash.Params.Level <= 0 && !dash.Params.ClashesAtZeroLevel
                ? 0
                : Simulation.BoostLevelAgainst(dasher, opponent, dash.Params.Level, dash.Params.LevelClampDelta,
                    minLevel: dash.Params.ClashesAtZeroLevel ? 0 : 1);

        static Vector2 PreviousPosition(Simulation sim, Unit u)
        {
            long prevTick = Math.Max(0, sim.Tick - 1);
            int slot = (int)(((prevTick % Simulation.HistoryLength) + Simulation.HistoryLength) % Simulation.HistoryLength);
            return u.history[slot];
        }

        static bool TryIntersectSegmentCircleEntry(Vector2 a, Vector2 b, Vector2 center, float radius, out Vector2 hit)
        {
            hit = b;
            var d = b - a;
            var f = a - center;
            float qa = Vector2.Dot(d, d);
            if (qa < 1e-6f)
                return Vector2.Dot(f, f) <= radius * radius;
            float qb = 2f * Vector2.Dot(f, d);
            float qc = Vector2.Dot(f, f) - radius * radius;
            float disc = qb * qb - 4f * qa * qc;
            if (disc < 0f) return false;
            float sqrtDisc = MathF.Sqrt(disc);
            float t = (-qb - sqrtDisc) / (2f * qa);
            if (t >= 0f && t <= 1f)
            {
                hit = a + d * t;
                return true;
            }
            return false;
        }

        static bool TryIntersectSegmentCircleExit(Vector2 a, Vector2 b, Vector2 center, float radius, out Vector2 hit)
        {
            hit = b;
            var d = b - a;
            var f = a - center;
            float qa = Vector2.Dot(d, d);
            if (qa < 1e-6f) return false;
            float qb = 2f * Vector2.Dot(f, d);
            float qc = Vector2.Dot(f, f) - radius * radius;
            float disc = qb * qb - 4f * qa * qc;
            if (disc < 0f) return false;
            float sqrtDisc = MathF.Sqrt(disc);
            float t = (-qb + sqrtDisc) / (2f * qa);
            if (t >= 0f && t <= 1f)
            {
                hit = a + d * t;
                return true;
            }
            return false;
        }

        internal override bool HasSnapshotState => AimCenter != default || FieldActive
            || FieldCenter != default || FieldRemaining > 0f || FieldTotalDuration > 0f || FieldUpgraded
            || BreachedSectors != 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(AimCenter.X);
            w.Write(AimCenter.Y);
            w.Write(FieldActive);
            w.Write(FieldCenter.X);
            w.Write(FieldCenter.Y);
            w.Write(FieldRemaining);
            w.Write(FieldTotalDuration);
            w.Write(FieldUpgraded);
            w.Write(BreachedSectors);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            AimCenter = new Vector2(r.ReadSingle(), r.ReadSingle());
            FieldActive = r.ReadBoolean();
            FieldCenter = new Vector2(r.ReadSingle(), r.ReadSingle());
            FieldRemaining = r.ReadSingle();
            FieldTotalDuration = r.ReadSingle();
            FieldUpgraded = r.ReadBoolean();
            BreachedSectors = r.ReadUInt16();
            if (!Simulation.IsFinite(AimCenter) || !Simulation.IsFinite(FieldCenter)
                || !(FieldRemaining >= 0f && FieldRemaining <= 60f) || float.IsNaN(FieldRemaining)
                || !(FieldTotalDuration >= 0f && FieldTotalDuration <= 60f) || float.IsNaN(FieldTotalDuration))
                throw new InvalidDataException("Bad Rin bounded field state.");
        }

        internal override void ResetSnapshotState()
        {
            AimCenter = default;
            FieldActive = false;
            FieldCenter = default;
            FieldRemaining = 0f;
            FieldTotalDuration = 0f;
            FieldUpgraded = false;
            BreachedSectors = 0;
        }
    }
}
