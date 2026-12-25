using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Billy W — Shatter Shot (LVL 1, Magical): vector-targeted primary big bullet that shatters at the
    /// chosen ground anchor OR early on solid walls/buildings/intact map props into 6 visible LVL 1 pellets
    /// across a widened 65° cone. Max 3 pellet hits per target per cast, stacking slow, D adds %maxHP + per-pellet stun.
    /// </summary>
    public sealed class BillyW : Ability, IVectorBounceAbility
    {
        public const string Name = "billy_triple_shot";
        public const short CueShoot = 1;
        public const short CueShootD = 2;
        public const short CueShatter = 3;
        public const short CueShatterD = 4;
        public const short CuePrimaryHit = 5;
        public const short CuePelletHit = 6;
        public const short CuePelletHitD = 7;

        public const byte VariantPrimary = 0;
        public const byte VariantPrimaryD = 1;
        public const byte VariantPellet = 2;
        public const byte VariantPelletD = 3;

        const float MinAnchorDistance = 60f;
        const int MaxActivePrimaries = 12;
        const int MaxActiveBursts = 12;

        public int CombatLevel { get; set; } = 1;
        public float Range { get; set; } = 1000f;
        public float Width { get; set; } = 100f;
        public float Speed { get; set; } = 2000f;
        public int PelletCount { get; set; } = 6;
        public float PelletRange { get; set; } = 600f;
        public float PelletWidth { get; set; } = 55f;
        public float PelletSpeed { get; set; } = 2800f;
        public float SpreadAngle { get; set; } = 65f;
        public int MaxHits { get; set; } = 3;
        public float AgiMult { get; set; } = 1.85f;
        public float PelletAgiMult { get; set; } = 1.30f;
        public float SlowPct { get; set; } = 8f;
        public int SlowMaxStacks { get; set; } = 6;
        public float SlowDuration { get; set; } = 2f;
        public float DMaxHpPct { get; set; } = 2.5f;
        public float DStunPerPellet { get; set; } = 0.30f;
        public float QuickTurnDuration { get; set; } = 1.5f;
        public float QuickTurnPct { get; set; } = 300f;

        struct PrimaryEntry
        {
            public int ProjectileId;
            public bool Empowered;
            public bool HasVectorAngle;
            public bool ShatterOnUnitHit;
            public float VectorAngle;
        }

        sealed class PelletBurst
        {
            public bool Empowered;
            public readonly List<int> ProjectileIds = new List<int>(8);
            public readonly List<int> HitUnitIds = new List<int>(4);
            public readonly List<byte> HitCounts = new List<byte>(4);
        }

        readonly List<PrimaryEntry> primaries = new List<PrimaryEntry>(4);
        readonly List<PelletBurst> bursts = new List<PelletBurst>(4);
        readonly List<PelletBurst> burstPool = new List<PelletBurst>(4);

        PelletBurst RentBurst()
        {
            if (burstPool.Count > 0)
            {
                int last = burstPool.Count - 1;
                var b = burstPool[last];
                burstPool.RemoveAt(last);
                b.ProjectileIds.Clear();
                b.HitUnitIds.Clear();
                b.HitCounts.Clear();
                return b;
            }
            return new PelletBurst();
        }

        void ReturnBurst(PelletBurst b)
        {
            if (b == null) return;
            b.ProjectileIds.Clear();
            b.HitUnitIds.Clear();
            b.HitCounts.Clear();
            if (burstPool.Count < MaxActiveBursts)
                burstPool.Add(b);
        }

        void RemoveBurstAt(int index)
        {
            var b = bursts[index];
            bursts.RemoveAt(index);
            ReturnBurst(b);
        }

        void ClearBursts()
        {
            for (int i = 0; i < bursts.Count; i++)
                ReturnBurst(bursts[i]);
            bursts.Clear();
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.WindBlade;
        public override float RangeHint => Range;
        public override float RangeHintFor(Unit caster) => EffectiveRange(caster);
        public override bool AimOnHudClick => true;

        public bool AlwaysEngagesVector => true;
        public bool CanVectorCast(Unit caster) => !BillyTalents.HasFirstPerson(caster);

        public override float CastTimeFor(Unit caster) =>
            BillyTalents.HasFirstPerson(caster) ? BillyTalents.FirstPersonWCastTime
            : BillyTalents.HasQuickdraw(caster) ? BillyTalents.QuickdrawWCastTime
            : CastTime;

        protected override float MinCastTime =>
            MathF.Min(CastTime, MathF.Min(BillyTalents.FirstPersonWCastTime, BillyTalents.QuickdrawWCastTime));

        public override float CastAnimationRateScale(Unit caster) =>
            CastTime > 0f && BillyTalents.HasFirstPerson(caster) && BillyTalents.FirstPersonWCastTime > 0f
                ? CastTime / BillyTalents.FirstPersonWCastTime
                : 1f;

        static float TalentDamageMult(Unit caster) =>
            BillyTalents.HasFirstPerson(caster) ? BillyTalents.FirstPersonWDamageMult
            : BillyTalents.HasQuickdraw(caster) ? BillyTalents.QuickdrawWDamageMult
            : 1f;

        static float TalentDamageMult(Unit attacker, Unit source) =>
            BillyTalents.HasFirstPerson(attacker) || (attacker != source && BillyTalents.HasFirstPerson(source))
                ? BillyTalents.FirstPersonWDamageMult
            : BillyTalents.HasQuickdraw(attacker) || (attacker != source && BillyTalents.HasQuickdraw(source))
                ? BillyTalents.QuickdrawWDamageMult
            : 1f;

        public float EffectiveAgiMult(Unit caster) =>
            AgiMult * TalentDamageMult(caster);

        public float EffectivePelletAgiMult(Unit caster) =>
            PelletAgiMult * TalentDamageMult(caster);

        public float EffectiveDMaxHpPct(Unit caster) =>
            DMaxHpPct * TalentDamageMult(caster);

        public float EffectiveDStunPerPellet(Unit caster) =>
            BillyTalents.HasQuickdraw(caster) ? BillyTalents.QuickdrawWDStunPerPellet : DStunPerPellet;

        public float EffectiveSpeed(Unit caster) =>
            Speed * (BillyTalents.HasQuickdraw(caster) ? BillyTalents.QuickdrawWSpeedMult : 1f);

        public float EffectiveRange(Unit caster)
        {
            if (BillyTalents.HasFirstPerson(caster) && BillyQ.Of(caster) is BillyQ q)
                return q.EffectiveRange(caster);
            return Range + (BillySkedaddleBuffModifier.Of(caster)?.BonusRange ?? 0f)
                + (BillyTalents.HasLongBarrel(caster) ? BillyTalents.LongBarrelRangeBonus : 0f);
        }

        public bool TryGetVectorFanPreview(Unit caster, out int rayCount, out float spreadDegrees, out float rayLength)
        {
            rayCount = PelletCount;
            spreadDegrees = SpreadAngle;
            rayLength = PelletRange;
            return true;
        }

        public bool ComputeVectorRoute(Simulation sim, Unit caster, Vector2 aimPoint, float? bounceAngle,
            out Vector2 firstHit, out Vector2 hitNormal, out Vector2 secondEnd)
        {
            float maxRange = EffectiveRange(caster);
            var start = caster.Position;
            var dir1 = Simulation.SafeDirection(start, aimPoint, caster.Facing, out double rawDist);
            float dist = Math.Clamp((float)rawDist, MinAnchorDistance, Math.Max(MinAnchorDistance, maxRange));
            var anchor = start + dir1 * dist;

            Vector2 wallPos = default, wallNorm = default, propPos = default, propNorm = default;
            bool hitWall = sim?.Nav != null && sim.Nav.IsLoaded
                && !sim.Nav.TraceDashSegmentWithNormal(start, anchor, out wallPos, out wallNorm);
            bool hitProp = sim != null
                && sim.TryFindPropSegmentHit(start, anchor, Math.Max(16f, Width * 0.25f), out _, out propPos, out propNorm);

            if (hitWall || hitProp)
            {
                float wallD2 = hitWall ? Vector2.DistanceSquared(start, wallPos) : float.PositiveInfinity;
                float propD2 = hitProp ? Vector2.DistanceSquared(start, propPos) : float.PositiveInfinity;
                if (propD2 < wallD2)
                {
                    firstHit = propPos;
                    hitNormal = propNorm;
                }
                else
                {
                    firstHit = wallPos;
                    hitNormal = wallNorm;
                }
            }
            else
            {
                firstHit = anchor;
                hitNormal = Vector2.Zero;
            }

            Vector2 dir2 = ResolveShatterDirection(dir1, hitNormal, bounceAngle);
            secondEnd = firstHit + dir2 * PelletRange;
            return true;
        }

        static Vector2 ResolveShatterDirection(Vector2 travelDir, Vector2 obstacleNormal, float? vectorAngle)
        {
            bool hasNormal = obstacleNormal.LengthSquared() > 1e-4f;
            var n = hasNormal ? Vector2.Normalize(obstacleNormal) : Vector2.Zero;
            if (vectorAngle.HasValue && float.IsFinite(vectorAngle.Value))
            {
                var desired = new Vector2(MathF.Cos(vectorAngle.Value), MathF.Sin(vectorAngle.Value));
                return hasNormal ? ClampOutward(desired, n) : desired;
            }
            if (hasNormal)
            {
                float dot = Vector2.Dot(travelDir, n);
                var reflected = dot < 0f ? travelDir - n * (2f * dot) : travelDir;
                return reflected.LengthSquared() > 1e-6f ? Vector2.Normalize(reflected) : n;
            }
            return travelDir;
        }

        static Vector2 ClampOutward(Vector2 desired, Vector2 normal)
        {
            float dot = Vector2.Dot(desired, normal);
            if (dot >= 0.12f) return desired;
            var tangent = desired - normal * dot;
            var clamped = tangent.LengthSquared() > 1e-6f
                ? Vector2.Normalize(tangent) * 0.99f + normal * 0.14f
                : normal;
            return Vector2.Normalize(clamped);
        }

        public static BillyW FromData() => new BillyW
        {
            CombatLevel = (int)Kv1.Float(HeroData.Ability(Name), "CombatLevel", 1f),
            CastTime = HeroData.Value(Name, "custom_cast_time"),
            Cooldown = HeroData.Value(Name, "custom_cooldown"),
            Range = HeroData.Value(Name, "range"),
            Width = HeroData.Value(Name, "width"),
            Speed = HeroData.Value(Name, "speed"),
            PelletCount = Math.Max(1, (int)HeroData.Value(Name, "pellet_count")),
            PelletRange = HeroData.Value(Name, "pellet_range"),
            PelletWidth = HeroData.Value(Name, "pellet_width"),
            PelletSpeed = HeroData.Value(Name, "pellet_speed"),
            SpreadAngle = HeroData.Value(Name, "spread_angle"),
            MaxHits = Math.Max(1, (int)HeroData.Value(Name, "max_hits")),
            AgiMult = HeroData.Value(Name, "agi_mult"),
            PelletAgiMult = HeroData.Value(Name, "pellet_agi_mult"),
            SlowPct = HeroData.Value(Name, "slow_pct"),
            SlowMaxStacks = Math.Max(1, (int)HeroData.Value(Name, "slow_max_stacks")),
            SlowDuration = HeroData.Value(Name, "slow_duration"),
            DMaxHpPct = HeroData.Value(Name, "d_max_hp_pct"),
            DStunPerPellet = HeroData.Value(Name, "d_stun_per_pellet"),
            QuickTurnDuration = HeroData.Value(Name, "quick_turn_duration"),
            QuickTurnPct = HeroData.Value(Name, "quick_turn_pct"),
        };

        public static BillyW Of(Unit unit)
        {
            if (unit == null) return null;
            var list = unit.Abilities;
            if (unit.Loadout == Loadouts.Billy)
                return list.Count > 1 ? list[1] as BillyW : null;
            for (int i = 0; i < list.Count; i++)
                if (list[i] is BillyW w) return w;
            return null;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            float maxRange = EffectiveRange(caster);
            var dir1 = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out double rawDist);
            float dist = Math.Clamp((float)rawDist, MinAnchorDistance, Math.Max(MinAnchorDistance, maxRange));
            Simulation.Face(caster, dir1, instant: true);

            var qt = sim.ApplyModifier<BillyQuickTurnModifier>(caster, caster, QuickTurnDuration);
            if (qt != null)
            {
                qt.TurnPercent = QuickTurnPct;
                qt.TotalDuration = QuickTurnDuration;
            }

            bool fp = BillyTalents.HasFirstPerson(caster);
            bool dUsed = fp || (BillyD.Of(caster)?.TrySpend(sim, caster, 1, requireArmed: true) ?? false);
            int idx = caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position,
                secondaryId: dUsed ? CueShootD : CueShoot);

            float speed = EffectiveSpeed(caster);
            float dur = speed > 1f ? dist / speed + 0.1f : 0.6f;
            var pp = ProjectileParams.Linear(radius: Width * 0.5f, level: EffectiveCombatLevel(caster), destroyOnHit: false);
            pp.StopOnTerrain = true;
            pp.StopOnProps = true;
            var proj = sim.LaunchProjectile(caster, this, dir1, speed, dist, dur, pp);
            if (proj == null) return;
            proj.Variant = dUsed ? VariantPrimaryD : VariantPrimary;

            if (primaries.Count >= MaxActivePrimaries) primaries.RemoveAt(0);
            primaries.Add(new PrimaryEntry
            {
                ProjectileId = proj.Id,
                Empowered = dUsed,
                HasVectorAngle = !fp && target.IsVector && float.IsFinite(target.Angle),
                ShatterOnUnitHit = fp,
                VectorAngle = !fp && target.IsVector && float.IsFinite(target.Angle) ? target.Angle : 0f,
            });
        }

        bool TryFindPrimary(int projectileId, out int index, out PrimaryEntry entry)
        {
            for (int i = 0; i < primaries.Count; i++)
            {
                if (primaries[i].ProjectileId == projectileId)
                {
                    index = i;
                    entry = primaries[i];
                    return true;
                }
            }
            index = -1;
            entry = default;
            return false;
        }

        PelletBurst FindBurst(int projectileId, out int index)
        {
            for (int i = 0; i < bursts.Count; i++)
            {
                if (bursts[i].ProjectileIds.Contains(projectileId))
                {
                    index = i;
                    return bursts[i];
                }
            }
            index = -1;
            return null;
        }

        protected internal override bool OnProjectileTerrainHit(Simulation sim, Unit source, Projectile projectile, Vector2 hitPos, Vector2 hitNormal)
        {
            if (!TryFindPrimary(projectile.Id, out int idx, out var entry)) return false;
            primaries.RemoveAt(idx);
            if (projectile.Parried) return false;

            var dir = ResolveShatterDirection(projectile.Direction, hitNormal,
                entry.HasVectorAngle ? entry.VectorAngle : (float?)null);
            var n = hitNormal.LengthSquared() > 1e-4f ? Vector2.Normalize(hitNormal) : dir;
            Shatter(sim, source, entry.Empowered, hitPos + n * 4f, dir);
            return false;
        }

        protected internal override void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason)
        {
            if (TryFindPrimary(projectile.Id, out int pIdx, out var entry))
            {
                primaries.RemoveAt(pIdx);
                if (!projectile.Parried && (reason == ProjectileEnd.Distance || reason == ProjectileEnd.Duration))
                {
                    var dir = ResolveShatterDirection(projectile.Direction, Vector2.Zero,
                        entry.HasVectorAngle ? entry.VectorAngle : (float?)null);
                    Shatter(sim, source, entry.Empowered, projectile.Position, dir);
                }
                return;
            }

            var burst = FindBurst(projectile.Id, out int bIdx);
            if (burst != null)
            {
                burst.ProjectileIds.Remove(projectile.Id);
                if (burst.ProjectileIds.Count == 0)
                    RemoveBurstAt(bIdx);
            }
        }

        void Shatter(Simulation sim, Unit source, bool empowered, Vector2 origin, Vector2 centerDir)
        {
            int abIdx = source.abilities.IndexOf(this);
            sim.EmitEvent(source.Id, SimEventKind.AbilityCue, abIdx, position: origin,
                secondaryId: empowered ? CueShatterD : CueShatter);

            if (bursts.Count >= MaxActiveBursts) RemoveBurstAt(0);
            var burst = RentBurst();
            burst.Empowered = empowered;

            int count = Math.Max(1, PelletCount);
            float halfRad = SpreadAngle * 0.5f * (MathF.PI / 180f);
            float baseAngle = MathF.Atan2(centerDir.Y, centerDir.X);
            float dur = PelletSpeed > 1f ? PelletRange / PelletSpeed + 0.1f : 0.4f;
            var pp = ProjectileParams.Linear(radius: PelletWidth * 0.5f, level: EffectiveCombatLevel(source), destroyOnHit: true);
            pp.StopOnTerrain = true;

            for (int k = 0; k < count; k++)
            {
                // Center-out fan order so if a close target reaches MaxHits (3), outer shrapnel still spreads symmetrically on both sides.
                int i = count > 1
                    ? (k % 2 == 0 ? (count - 1) / 2 - k / 2 : (count + 1) / 2 + k / 2)
                    : 0;
                float t = count > 1 ? (float)i / (count - 1) : 0.5f;
                float ang = baseAngle - halfRad + 2f * halfRad * t;
                var dir = new Vector2(MathF.Cos(ang), MathF.Sin(ang));
                var pellet = sim.LaunchProjectile(source, this, dir, PelletSpeed, PelletRange, dur, pp, origin: origin);
                if (pellet != null)
                {
                    pellet.Variant = empowered ? VariantPelletD : VariantPellet;
                    burst.ProjectileIds.Add(pellet.Id);
                }
            }
            if (burst.ProjectileIds.Count > 0)
                bursts.Add(burst);
            else
                ReturnBurst(burst);
        }

        internal override bool CanProjectileHitTarget(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            bool isPellet = projectile.Variant == VariantPellet || projectile.Variant == VariantPelletD;
            if (!isPellet) return true;
            var burst = FindBurst(projectile.Id, out _);
            if (burst == null) return true;
            int poolId = sim.HealthPoolUnit(target)?.Id ?? target.Id;
            int slot = burst.HitUnitIds.IndexOf(poolId);
            return slot < 0 || burst.HitCounts[slot] < MaxHits;
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            bool isPellet = projectile.Variant == VariantPellet || projectile.Variant == VariantPelletD;
            bool empowered = projectile.Variant == VariantPrimaryD || projectile.Variant == VariantPelletD;
            float dmgMult = TalentDamageMult(attacker, source);
            float raw = isPellet
                ? attacker.Agility * PelletAgiMult * dmgMult + (empowered ? target.MaxHealth * (DMaxHpPct * dmgMult / 100f) : 0f)
                : attacker.Agility * AgiMult * dmgMult;
            return sim.EstimateHitDamage(attacker, target, raw, magical: true);
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            int abIdx = source.abilities.IndexOf(this);
            bool isPellet = projectile.Variant == VariantPellet || projectile.Variant == VariantPelletD;
            bool empowered = projectile.Variant == VariantPrimaryD || projectile.Variant == VariantPelletD;
            float dmgMult = TalentDamageMult(attacker, source);

            if (!isPellet)
            {
                float primaryRaw = attacker.Agility * AgiMult * dmgMult;
                float primaryDealt = sim.ApplyMagicalDamage(attacker, target, primaryRaw);
                if (sim.WasHitCountered(attacker, target, primaryDealt)) return;
                sim.EmitEvent(source.Id, SimEventKind.AbilityCue, abIdx, position: target.Position, secondaryId: CuePrimaryHit);
                if (TryFindPrimary(projectile.Id, out int pIdx, out var primaryEntry) && primaryEntry.ShatterOnUnitHit && !projectile.Parried)
                {
                    primaries.RemoveAt(pIdx);
                    var dir = ResolveShatterDirection(projectile.Direction, Vector2.Zero,
                        primaryEntry.HasVectorAngle ? primaryEntry.VectorAngle : (float?)null);
                    Shatter(sim, source, primaryEntry.Empowered, target.Position, dir);
                    projectile.PendingEnd = ProjectileEnd.Hit;
                }
                return;
            }

            var burst = FindBurst(projectile.Id, out _);
            int poolId = sim.HealthPoolUnit(target)?.Id ?? target.Id;
            int slot = burst != null ? burst.HitUnitIds.IndexOf(poolId) : -1;
            if (slot >= 0 && burst.HitCounts[slot] >= MaxHits) return;

            float raw = attacker.Agility * PelletAgiMult * dmgMult;
            if (empowered && DMaxHpPct > 0f)
                raw += target.MaxHealth * (DMaxHpPct * dmgMult / 100f);
            float dealt = sim.ApplyMagicalDamage(attacker, target, raw);
            if (sim.WasHitCountered(attacker, target, dealt)) return;

            int hitCount = 1;
            if (burst != null)
            {
                if (slot >= 0)
                {
                    hitCount = ++burst.HitCounts[slot];
                }
                else
                {
                    burst.HitUnitIds.Add(poolId);
                    burst.HitCounts.Add(1);
                }
            }

            bool hadSlow = false;
            for (int i = 0; i < target.modifiers.Count; i++)
                if (target.modifiers[i] is BillyTripleShotSlowModifier m && m.Caster == attacker) { hadSlow = true; break; }
            var slow = sim.ApplyModifier<BillyTripleShotSlowModifier>(target, attacker, SlowDuration);
            if (slow != null)
            {
                slow.MaxStacks = SlowMaxStacks;
                slow.SlowPerStack = SlowPct;
                slow.TotalDuration = SlowDuration;
                slow.Stacks = hadSlow ? Math.Min(SlowMaxStacks, slow.Stacks + 1) : 1;
            }

            float stunPerPellet = BillyTalents.HasQuickdraw(attacker) || (attacker != source && BillyTalents.HasQuickdraw(source))
                ? BillyTalents.QuickdrawWDStunPerPellet
                : DStunPerPellet;
            if (empowered && stunPerPellet > 0f && target.IsAlive)
            {
                float prevRem = 0f;
                for (int i = 0; i < target.modifiers.Count; i++)
                    if (target.modifiers[i] is StunModifier sm && sm.Caster == attacker) { prevRem = sm.Remaining; break; }
                float stunDur = hitCount > 1 && prevRem > 0f ? prevRem + stunPerPellet : stunPerPellet;
                sim.ApplyModifier<StunModifier>(target, attacker, stunDur, isDirect: true);
            }

            sim.EmitEvent(source.Id, SimEventKind.AbilityCue, abIdx, position: target.Position,
                secondaryId: empowered ? CuePelletHitD : CuePelletHit);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            primaries.Clear();
            ClearBursts();
        }

        internal override bool HasSnapshotState => primaries.Count > 0 || bursts.Count > 0;
        internal override void ResetSnapshotState() { primaries.Clear(); ClearBursts(); }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)primaries.Count);
            for (int i = 0; i < primaries.Count; i++)
            {
                var p = primaries[i];
                w.Write(p.ProjectileId);
                byte flags = (byte)((p.Empowered ? 1 : 0) | (p.HasVectorAngle ? 2 : 0) | (p.ShatterOnUnitHit ? 4 : 0));
                w.Write(flags);
                if (p.HasVectorAngle) w.Write(p.VectorAngle);
            }
            w.Write((byte)bursts.Count);
            for (int i = 0; i < bursts.Count; i++)
            {
                var b = bursts[i];
                w.Write(b.Empowered);
                w.Write((byte)b.ProjectileIds.Count);
                for (int j = 0; j < b.ProjectileIds.Count; j++) w.Write(b.ProjectileIds[j]);
                w.Write((byte)b.HitUnitIds.Count);
                for (int j = 0; j < b.HitUnitIds.Count; j++)
                {
                    w.Write(b.HitUnitIds[j]);
                    w.Write(b.HitCounts[j]);
                }
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            int pCount = r.ReadByte();
            if (pCount > MaxActivePrimaries) throw new InvalidDataException("Bad BillyW primary count.");
            primaries.Clear();
            for (int i = 0; i < pCount; i++)
            {
                int projId = r.ReadInt32();
                byte flags = r.ReadByte();
                if ((flags & ~0x07) != 0)
                    throw new InvalidDataException("Bad BillyW primary flags.");
                bool hasAngle = (flags & 2) != 0;
                float angle = hasAngle ? r.ReadSingle() : 0f;
                if (projId < 1 || !float.IsFinite(angle))
                    throw new InvalidDataException("Bad BillyW primary entry.");
                primaries.Add(new PrimaryEntry
                {
                    ProjectileId = projId,
                    Empowered = (flags & 1) != 0,
                    HasVectorAngle = hasAngle,
                    ShatterOnUnitHit = (flags & 4) != 0,
                    VectorAngle = angle,
                });
            }

            int bCount = r.ReadByte();
            if (bCount > MaxActiveBursts) throw new InvalidDataException("Bad BillyW burst count.");
            for (int i = 0; i < bCount; i++)
            {
                PelletBurst b;
                if (i < bursts.Count)
                {
                    b = bursts[i];
                    b.ProjectileIds.Clear();
                    b.HitUnitIds.Clear();
                    b.HitCounts.Clear();
                }
                else
                {
                    b = RentBurst();
                    bursts.Add(b);
                }
                b.Empowered = r.ReadBoolean();
                int projCount = r.ReadByte();
                if (projCount > 32) throw new InvalidDataException("Bad BillyW pellet count.");
                for (int j = 0; j < projCount; j++)
                {
                    int pid = r.ReadInt32();
                    if (pid < 1) throw new InvalidDataException("Bad BillyW pellet id.");
                    b.ProjectileIds.Add(pid);
                }
                int hitCount = r.ReadByte();
                if (hitCount > 32) throw new InvalidDataException("Bad BillyW hit count.");
                for (int j = 0; j < hitCount; j++)
                {
                    int uid = r.ReadInt32();
                    byte cnt = r.ReadByte();
                    if (sim.GetUnit(uid) == null || cnt < 1 || cnt > 32)
                        throw new InvalidDataException("Bad BillyW hit record.");
                    b.HitUnitIds.Add(uid);
                    b.HitCounts.Add(cnt);
                }
            }
            if (bursts.Count > bCount)
            {
                for (int i = bCount; i < bursts.Count; i++)
                    ReturnBurst(bursts[i]);
                bursts.RemoveRange(bCount, bursts.Count - bCount);
            }
        }
    }
}
